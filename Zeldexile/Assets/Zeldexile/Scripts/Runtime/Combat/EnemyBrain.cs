using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Combat
{
    /// <summary>
    /// A creature of one family and tier. It carries a real weapon (its attack is the weapon's attack),
    /// notices the player by sight and sound, sleeps at night, telegraphs its swing (readable, perfectly
    /// dodgeable, blockable), drops its weapon and parts when it dies, and comes back on the Blood Moon.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public sealed partial class EnemyBrain : MonoBehaviour, IKnockbackReceiver, IAnimationSource, IAwareness
    {
        public static readonly List<EnemyBrain> Active = new List<EnemyBrain>();

        public EnemyFamily Family = EnemyFamily.Grunt;
        public EnemyTier Tier = EnemyTier.Red;
        public Transform Target;
        public WeaponInstance Weapon;

        [SerializeField] private float moveSpeed = 3.2f;
        [SerializeField] private float aggroRange = 14f;
        [SerializeField] private float viewAngle = 65f;
        [SerializeField] private float hearingRange = 3.5f;
        [SerializeField] private float forgetSeconds = 8f;
        [SerializeField] private float attackRange = 1.8f;
        [SerializeField] private float attackCooldown = 1.6f;
        [SerializeField] private float windupSeconds = 0.6f;

        /// <summary>Raised on death, before the creature hides itself.</summary>
        public static event Action<EnemyBrain> Killed;

        /// <summary>Raised when the wind-up starts (drives the swing animation).</summary>
        public event Action Attacked;
        /// <summary>Raised when an unaware creature sees or hears the player.</summary>
        public event Action Noticed;
        /// <summary>Raised when the Blood Moon brings the creature back.</summary>
        public event Action Revived;
        /// <summary>Raised when a saved journey finds the creature already defeated: the body is gone, without a fall.</summary>
        public event Action LaidToRest;

        /// <summary>How long the body stays in sight after death; its own visuals play the fall.</summary>
        public float CorpseSeconds { get; set; }
        /// <summary>Height of the life bar above the feet (m).</summary>
        public float BarHeight { get; private set; } = 2.3f;
        /// <summary>The creature's own steps, without the push of a hit.</summary>
        public Vector3 Stride { get; private set; }

        // What a body may say for itself. Only the Troll da Lapa sets any of these: left alone, every creature behaves
        // exactly as it did before.

        /// <summary>
        /// Where the life bar and the warnings hang (world). A body whose head goes far from above its feet (sitting,
        /// bent over a blow) says where; the others keep them <see cref="BarHeight"/> above the feet.
        /// </summary>
        public Func<Vector3> BarAt { get; set; }
        public Vector3 BarPoint => BarAt != null ? BarAt() : transform.position + Vector3.up * BarHeight;
        /// <summary>
        /// What a creature leaves is on the ground as it dies. A body that sets this keeps it until the body is gone:
        /// it is handed the laying, and calls it with the place where it lay.
        /// </summary>
        public Action<Action<Vector3>> Spoils { get; set; }
        /// <summary>
        /// How long it takes to react to the call of one of its own (seconds); it is told who calls. Null: at once.
        /// The caller's body may bring the moment forward with <see cref="Alert"/>, when its cry is heard.
        /// </summary>
        internal Func<EnemyBrain, float> Reaction { get; set; }
        /// <summary>How much longer than the night it sleeps (seconds), asked as the day breaks. Null: not at all.</summary>
        internal Func<float> LieIn { get; set; }
        /// <summary>
        /// Whoever keeps its routine says where a calm one goes, step by step (it is told whether it is going to
        /// sleep). Null: it strolls around its home.
        /// </summary>
        internal Func<bool, Step> Errand { get; set; }
        /// <summary>
        /// Pressing a target it keeps this far from its kin (m), comes round to the side when one of them is already
        /// in front, and goes round where one lies fallen. 0: it presses straight in.
        /// </summary>
        internal float KeepApart { get; set; }
        /// <summary>
        /// A round place it does not walk through (the fire of its den): the middle of it and how far from the middle a
        /// body of its width keeps (m). After somebody who stands beyond it, it goes round; it does not back into it
        /// either. None by default.
        /// </summary>
        internal (Vector3 centre, float radius)? KeepOut { get; set; }
        /// <summary>Of kin with this, only one has a blow on its way at a time; the others wait or find their place.</summary>
        internal bool TakesTurns { get; set; }
        /// <summary>Nearer the target than this (m) it has no room to swing: it steps back first. 0: it swings anyway.</summary>
        internal float BlowRoom { get; set; }
        /// <summary>Where its fallen body lies and how far around (m), said by the body while it is there. 0: nowhere.</summary>
        public Vector3 LiesAt { get; set; }
        public float LiesOver { get; set; }
        /// <summary>Stepping back to make room for a blow.</summary>
        public bool IsBackingOff { get; private set; }
        /// <summary>The blow on its way began with no room: rock behind it, and the target against its belly.</summary>
        public bool BlowCornered { get; private set; }
        /// <summary>The way it faced when it was set down at home.</summary>
        public Quaternion HomeFacing => _homeFacing;

        /// <summary>One step of an errand: the point to walk to and how near counts as there (m).</summary>
        internal struct Step
        {
            internal Vector3 To;
            internal float Within;
            /// <summary>There already: what to turn to. Null leaves it as it stands.</summary>
            internal Vector3? Face;
            /// <summary>The way is shut for now: it stands where it is, and does not take the place for its own.</summary>
            internal bool Waits;
        }

        private CharacterController _controller;
        private Health _health;
        private Health _targetHealth;
        private IDamageInterceptor _targetShield;
        private Vector3 _home;
        private Vector3 _knockback;
        private float _verticalSpeed;
        private float _nextAttack;
        private float _awareUntil;
        private float _stunnedUntil;
        private float _windupEnds = -1f;
        private Renderer[] _renderers;
        private int _attack;
        private float _noticeSeconds;
        private float _recoverSeconds;
        private float _holdUntil, _bodyHold = -1f;
        private float _hideAt = -1f;
        private bool _roams;
        private Vector3 _stroll;
        private float _nextStroll;
        private bool _archer, _engaged;
        private float _side, _nextCall;
        private bool _thrower, _throwing;
        private float _strollPace = 0.5f;
        private float _strollRadius = 4.5f;
        private Vector3 _latchSide;
        private float _drained, _sipClock;
        private Zeldexile.Player.PlayerMotor _targetMotor;
        private Quaternion _homeFacing = Quaternion.identity;
        private float _wakeSeconds, _wakingUntil, _stuck;
        private float _pushTaken = 1f, _shove;
        private bool _heavy, _squaring;
        private float _squareLeft;
        private float _alertAt = -1f, _deafUntil, _lieInUntil = -1f, _blowAt = -100f, _givesUntil = -1f, _yieldUntil = -1f, _cornered, _backed, _standUntil, _flankStuck;
        private bool _leads = true, _backing, _flanking, _kinBehind;
        /// <summary>For this long after one of its own called, at most, its own senses stay shut: two are never startled in the same breath (s).</summary>
        private const float MostDeaf = 0.9f;
        /// <summary>
        /// Making room for a blow: the share of its speed at which it steps back, how much more than the room it
        /// needs it opens (m), and how long it tries with rock behind it before it gives up (s).
        /// </summary>
        private const float BackPace = 0.45f, RoomToSpare = 0.25f, CornerPatience = 0.8f;
        /// <summary>The longest it backs away from somebody who keeps coming, and how long it then stands its ground (s).</summary>
        private const float MostBacking = 1.6f, StandFor = 3f;
        /// <summary>It only steps back from somebody in front of it (degrees from where it faces): otherwise it would back into them.</summary>
        private const float BackFacing = 60f;
        /// <summary>After a blow of its kin lands, how long before the next one may begin (s).</summary>
        private const float TurnGap = 1.3f;
        /// <summary>
        /// One blow each: whoever has just struck leaves the front and the next blow to the other, if it waits no farther
        /// than this beyond its reach (m), for this long at most, and only this long more once rock shuts its way aside (s).
        /// </summary>
        private const float WaitsWithin = 3.5f, GiveFor = 3.6f, GiveShut = 0.9f;
        /// <summary>
        /// Leaving the front it does not turn its back: it steps back, facing the target, until this much is between them
        /// (m), for this long after its blow at most (s); once something behind it stops it for this long, it goes round (s).
        /// </summary>
        private const float YieldTo = 3.1f, YieldFor = 3.3f, YieldPatience = 0.25f;
        /// <summary>How far to the side of the one in front another comes round (degrees, seen from the target), and from how far kin count (m).</summary>
        private const float FlankAngle = 75f, WideFlank = 95f, KinNear = 14f;
        /// <summary>How much of <see cref="KeepApart"/> is almost shoulder to shoulder.</summary>
        private const float KinClose = 0.875f;
        /// <summary>How much further than <see cref="KeepApart"/> behind one that backs off another still makes room for it (m).</summary>
        private const float RoomForKin = 0.6f;
        /// <summary>A heavy body never turns faster than this (degrees a second): chasing or squaring up, and at ease by its fire.</summary>
        private const float HeavyTurn = 150f, HeavyStroll = 100f;
        /// <summary>How nearly a heavy body has to face its target before it starts a blow (degrees).</summary>
        private const float HeavyAim = 35f;
        /// <summary>
        /// With the blow on its way a heavy body follows its target slowly (degrees a second) and, for the last of the
        /// wind-up (seconds), not at all: whoever steps aside in time is not there when the club lands.
        /// </summary>
        private const float HeavyFollow = 45f, HeavyCommit = 0.35f;
        /// <summary>
        /// How nearly a heavy body has to face whoever it noticed before it stops to roar (degrees: near enough for the
        /// turn to have slowed down by itself), and the longest it spends coming round to them (seconds).
        /// </summary>
        private const float HeavyFace = 6f, HeavySquare = 2.5f;

        /// <summary>
        /// How far to either side of straight ahead the blow now on its way reaches (degrees). The body says so when the
        /// blow begins; a creature whose body says nothing strikes all around, as it always did.
        /// </summary>
        public float BlowArc { get; set; } = 180f;

        /// <summary>
        /// A heavy body that noticed someone beside or behind it is still coming round to face them, stepping; the roar
        /// waits for it.
        /// </summary>
        public bool IsSquaring => _squaring && Time.time < _holdUntil;

        /// <summary>Stuck to its target and drinking its life (a Geleca that landed its leap).</summary>
        public bool IsLatched { get; private set; }
        /// <summary>Raised when it lets go of its target and jumps back.</summary>
        public event Action Released;

        /// <summary>
        /// The body's say in the steps: a creature that hops (the Geleca) covers ground only while it is in the air.
        /// 1 is a steady walk.
        /// </summary>
        public float Gait { get; set; } = 1f;
        /// <summary>Where the creature wants to go this frame, before <see cref="Gait"/>.</summary>
        public Vector3 Intent { get; private set; }
        public Vector3 Home => _home;
        /// <summary>Whether the creature can stand at a place; null lets it go anywhere. A wader stops at deep water.</summary>
        public Func<Vector3, bool> Footing { get; set; }
        /// <summary>
        /// Somebody whose home has walls: from where it stands and where it is going, the next spot to walk to (the
        /// goal itself when the way is open). It also needs to see its target past the rock to notice it.
        /// </summary>
        public Func<Vector3, Vector3, Vector3> Way { get; set; }
        /// <summary>Its body is its weapon: there is none to lose or to get back. The Troll's club never leaves its hand.</summary>
        private bool Unarmed => _thrower || Family == EnemyFamily.Slime || Family == EnemyFamily.Flamirubu || Family == EnemyFamily.Troll || Mind != null;

        /// <summary>A great creature thinks for itself; null for all the others.</summary>
        internal BossMind Mind { get; set; }
        /// <summary>Under the ground, or not come yet: nobody faces it nor locks on it.</summary>
        public bool IsBuried => Mind != null && Mind.Buried;
        /// <summary>From how far (m) a dodge at the last moment of its wind-up counts as perfect.</summary>
        public float DodgeReach { get; private set; } = 4.5f;

        /// <summary>The mind keeps it aware.</summary>
        internal void Heed(float seconds) => _awareUntil = Time.time + seconds;
        /// <summary>A blow is on its way: the warning, the perfect dodge and the slow motion read this.</summary>
        internal void WindUp(float seconds) => _windupEnds = Time.time + seconds;
        internal void WindDown() => _windupEnds = -1f;
        internal void Daze(float seconds)
        {
            _stunnedUntil = Time.time + seconds;
            _windupEnds = -1f;
        }

        /// <summary>The Bugio's pine cones: batted with the staff, away ThrowWindup after the arm starts.</summary>
        public const float ThrowWindup = 0.80f;
        private const float ThrowRange = 17f;
        /// <summary>Throws things when the target is far (a Bugio Ruivo).</summary>
        public bool IsThrower => _thrower;
        /// <summary>The attack being wound up is a throw, not a blow.</summary>
        public bool IsThrowing => _throwing && IsWindingUp;
        /// <summary>Where a thrown thing leaves from; the body sets it to its hand.</summary>
        public Transform ThrowingHand { get; set; }

        private const float ArcherRange = 14f, ArcherNear = 5.5f, ArcherWindup = 0.95f, CampAlert = 24f;
        /// <summary>How many of a group may press the same target at once; the others wait their turn around it.</summary>
        private const int Pressing = 2;

        /// <summary>How far the howl of this Bugio is heard (m).</summary>
        internal float HowlReach { get; set; } = BugioSites.Howl;

        /// <summary>Creatures of one camp: what one notices, all know. 0 for none.</summary>
        public int Group { get; set; }
        /// <summary>Came to fight with a bow. It stays an archer after losing it.</summary>
        public bool IsArcher => _archer;
        private bool Ranged => _archer && Weapon != null;
        private float Windup => _throwing ? ThrowWindup : Ranged ? ArcherWindup : windupSeconds;
        /// <summary>The arrow leaves the string.</summary>
        public event Action Loosed;

        /// <summary>Past these distances from the eye and from the target (m) a calm creature lives in slower steps.</summary>
        private const float Distant = 50f, Remote = 110f;
        private const float DistantBeat = 1f / 15f, RemoteBeat = 1f / 5f;
        /// <summary>Off only to measure what the slower steps save.</summary>
        public static bool RestsAfar = true;
        private static int _eyeFrame = -1;
        private static Transform _eye;
        private int _beatFrame = -1;
        private float _owed, _beat;
        private bool _due;

        /// <summary>Nobody is near and nothing troubles it: brain and body move a few times a second.</summary>
        public bool IsFar { get; private set; }
        /// <summary>So far that what it carries is a pixel or two.</summary>
        public bool IsRemote { get; private set; }

        /// <summary>
        /// Whether the creature takes a step in this frame, and how much time the step covers. Brain and body ask the
        /// same question and get the same answer, so the feet keep up with the ground.
        /// </summary>
        public bool Beat(out float dt)
        {
            if (_beatFrame != Time.frameCount)
            {
                _beatFrame = Time.frameCount;
                var wait = RestsAfar && IsCalm ? Pace() : 0f;
                var far = wait > 0f;
                // A different start for each one spreads the camp over the frames.
                if (far && !IsFar) _owed = UnityEngine.Random.value * wait;
                IsFar = far;
                IsRemote = wait >= RemoteBeat;
                _owed = far ? _owed + Time.deltaTime : 0f;
                _due = !far || _owed >= wait;
                _beat = far ? _owed : Time.deltaTime;
                if (_due) _owed = 0f;
            }

            dt = _beat;
            return _due;
        }

        private bool IsCalm => !IsAware && !InForm && !IsStunned && !IsWindingUp && !IsLatched && Time.time >= _holdUntil &&
                               !_health.IsDead && !_health.IsFrozen && !_health.IsBurning && _knockback.sqrMagnitude < 0.01f;

        private float Pace()
        {
            if (_eyeFrame != Time.frameCount)
            {
                _eyeFrame = Time.frameCount;
                var cam = Camera.main;
                _eye = cam != null ? cam.transform : null;
            }

            if (_eye == null && Target == null) return 0f;
            var at = transform.position;
            var gap = Mathf.Min(_eye != null ? (_eye.position - at).sqrMagnitude : float.MaxValue,
                Target != null ? (Target.position - at).sqrMagnitude : float.MaxValue);
            return gap > Remote * Remote ? RemoteBeat : gap > Distant * Distant ? DistantBeat : 0f;
        }

        public Health Health => _health;
        public Vector3 Velocity { get; private set; }
        public float MaxGroundSpeed => moveSpeed * 1.4f;
        public Locomotion Locomotion => _controller.isGrounded ? Locomotion.Grounded : Locomotion.Airborne;
        public bool IsAware => Time.time < _awareUntil;
        public bool IsWindingUp => _windupEnds > 0f;
        public float WindupRemaining => IsWindingUp ? _windupEnds - Time.time : 0f;
        public bool IsStunned => Time.time < _stunnedUntil;
        public bool IsSleeping { get; private set; }
        /// <summary>A heavy sleeper (the Troll) was just woken and is still getting up: it neither turns nor steps yet.</summary>
        public bool IsWaking => Time.time < _wakingUntil;
        /// <summary>Home for the night but not in place yet: a heavy one turns back to the way it was set down before it sits.</summary>
        public bool IsSettling { get; private set; }
        public string DisplayName => _archer ? EnemyStats.ArcherName(Family, Tier) : EnemyStats.DisplayName(Family, Tier);
        public int Attack => _attack;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<Health>();
            _renderers = GetComponentsInChildren<Renderer>();
            _home = transform.position;
            _health.Died += OnDied;
            _health.Damaged += OnDamaged;
        }

        private void Start()
        {
            if (AtmosphereController.Current != null) AtmosphereController.Current.BloodMoonRose += Revive;
        }

        private void OnDestroy()
        {
            if (AtmosphereController.Current != null) AtmosphereController.Current.BloodMoonRose -= Revive;
        }

        /// <summary>Sets family, tier, health and the carried weapon. Call right after creation.</summary>
        public void Setup(EnemyFamily family, EnemyTier tier, WeaponInstance weapon)
        {
            Family = family;
            Tier = tier;
            Weapon = weapon;
            _archer = weapon != null && weapon.Class == WeaponClass.Bow;
            _attack = AttackWith(weapon);
            if (_health == null) _health = GetComponent<Health>();
            _health.SetMax(EnemyStats.HealthOf(family, tier), true);
            if (family == EnemyFamily.Mapinguari)
            {
                var body = transform.Find("Visual");
                if (body != null) body.localScale = Vector3.one * MapinguariFight.Scale;
                BarHeight = 6.7f;
                DodgeReach = 9f;
                return;
            }

            if (family == EnemyFamily.Ipupiara)
            {
                BarHeight = 3.1f;
                DodgeReach = 9f;
                return;
            }

            var goblin = family == EnemyFamily.Goblin;
            var bugio = family == EnemyFamily.Bugio;
            var slime = family == EnemyFamily.Slime;
            var scale = family == EnemyFamily.Brute ? 1.35f : family == EnemyFamily.Agile ? 0.95f : bugio ? 1.2f : slime ? 1f + 0.16f * (int)tier : 1.1f;
            transform.localScale = Vector3.one;
            var visual = transform.Find("Visual");
            if (visual != null) visual.localScale = Vector3.one * scale;
            moveSpeed = family == EnemyFamily.Agile ? 4.6f : family == EnemyFamily.Brute ? 2.6f : 3.2f;
            attackRange = family == EnemyFamily.Brute ? 2.4f : weapon != null && weapon.Class == WeaponClass.Spear ? 2.6f : 1.8f;
            windupSeconds = family == EnemyFamily.Brute ? 0.9f : family == EnemyFamily.Agile ? 0.4f : 0.6f;
            // The goblin jumps and taunts before it charges, catches its breath after a swing and wanders near home:
            // the first creature of the game teaches the rhythm of a fight.
            _noticeSeconds = goblin ? 0.95f : 0f;
            _recoverSeconds = goblin ? 0.55f : 0f;
            _roams = goblin || bugio;
            _stroll = _home = transform.position;
            _homeFacing = transform.rotation;
            if (goblin) BarHeight = 1.82f;
            if (bugio)
            {
                // The howler: it stands up and roars before anything else (every creature around hears it), then fights
                // with its staff.
                SetupStaff();
            }
            if (slime)
            {
                // The Geleca: no eyes to speak of, so it feels the ground all around but only from close; it hops
                // slowly, gathers itself for a long moment and throws its whole body at the target.
                _roams = true;
                _noticeSeconds = 0.5f;
                _recoverSeconds = 0.7f;
                _strollPace = 0.45f;
                _strollRadius = 2.2f;
                moveSpeed = 2.5f;
                aggroRange = 9f;
                viewAngle = 180f;
                attackRange = 1.5f;
                windupSeconds = 0.7f;
                attackCooldown = 1.5f;
                BarHeight = 0.95f + 0.14f * (int)tier;
            }

            if (family == EnemyFamily.Flamirubu)
            {
                // The wader: it spreads its wings and cries (the whole flock hears), sprints in on long legs, faster than
                // the hero's jog but not than a sprint, and pecks again and again with short breaths between.
                if (visual != null) visual.localScale = Vector3.one * 1.05f;
                _roams = true;
                _noticeSeconds = 1.05f;
                _recoverSeconds = 0.45f;
                _strollPace = 0.2f;
                _strollRadius = 3f;
                moveSpeed = 5.4f;
                aggroRange = 13f;
                attackRange = 1.65f;
                windupSeconds = 0.45f;
                attackCooldown = 0.75f;
                BarHeight = 2.05f;
            }

            if (family == EnemyFamily.Troll)
            {
                // The cave troll: big, slow and heavy. Woken, it needs a moment to get up; then it roars for a long while
                // (the other one hears), walks in and brings the club down or across. Each blow takes over a second to
                // arrive and a long breath to recover from, reaches far and shoves the hero back. Its weight halves
                // whatever pushes it. The model is already 2.6 m tall.
                if (visual != null) visual.localScale = Vector3.one;
                _heavy = true;
                _roams = true;
                _noticeSeconds = 2.4f;
                _wakeSeconds = 2.0f;
                _recoverSeconds = 1.2f;
                _strollPace = 0.33f;
                _strollRadius = 3f;
                moveSpeed = 2.7f;
                aggroRange = 16f;
                attackRange = 2.6f;
                windupSeconds = 1.05f;
                attackCooldown = 1.9f;
                _pushTaken = 0.5f;
                _shove = 6f;
                BarHeight = 3.0f;
                // Two share a den: they do not pile up on the hero, strike one at a time and need room for the club.
                KeepApart = 2.4f;
                TakesTurns = true;
                BlowRoom = 1.7f;
            }

            _side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            if (!_archer) return;
            aggroRange = 18f;
            attackCooldown = 2.1f;
            moveSpeed = 2.8f;
        }

        /// <summary>The weapon's attack; a goblin adds its own small strength to it.</summary>
        private int AttackWith(WeaponInstance weapon)
        {
            var own = EnemyStats.AttackOf(Family, Tier);
            return weapon == null ? own : Family == EnemyFamily.Goblin ? weapon.Attack + own : weapon.Attack;
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        public void Knockback(Vector3 impulse)
        {
            if (Mind == null) _knockback += impulse * _pushTaken;
        }

        /// <summary>A perfect guard or a shock leaves the creature open.</summary>
        public void Stun(float seconds)
        {
            if (Mind != null && !Mind.Staggers(ref seconds)) return;
            _stunnedUntil = Mathf.Max(_stunnedUntil, Time.time + seconds);
            _windupEnds = -1f;
        }

        private void OnDamaged(Health _, float amount, Element element)
        {
            _awareUntil = Time.time + forgetSeconds;
            // A blow wakes at once, with no warning cry; a heavy sleeper still has to get up (unless the blow ends it).
            var waking = _health.Current > 0f ? Rouse() : 0f;
            if (waking > 0f) _holdUntil = Mathf.Max(_holdUntil, Time.time + waking);
            IsSleeping = false;
            FeelStaff();
            // Any blow knocks a clinging Geleca off.
            if (IsLatched && !_health.IsDead) Release();
            if (element == Element.Lightning)
            {
                Stun(2f);
                DropWeapon(transform.position + transform.right * 0.8f);
            }
        }

        private void OnDied(Health _)
        {
            Killed?.Invoke(this);
            IsLatched = false;
            IsBackingOff = false;
            _alertAt = -1f;
            Intent = Stride = Velocity = Vector3.zero;
            if (CorpseSeconds > 0f)
            {
                _controller.enabled = false;
                _hideAt = Time.time + CorpseSeconds;
            }
            else SetVisible(false);
            _windupEnds = -1f;
            Form = StaffForm.None;
            _lead = false;
            _awareUntil = 0f;
        }

        /// <summary>Blood moon: back at home, at full health, with a fresh weapon.</summary>
        public void Revive()
        {
            if (!_health.IsDead) return;
            transform.position = _home;
            _health.Revive();
            // The Bugio fights with its arms: it has no weapon to get back.
            if (Unarmed) { }
            else if (Weapon == null) Weapon = new WeaponInstance(WeaponCatalog.ForTier(_archer ? WeaponClass.Bow : WeaponClass.OneHanded,
                _archer ? Mathf.Max(1, EnemyStats.WeaponTierOf(Tier)) : EnemyStats.WeaponTierOf(Tier)));
            else if (Weapon.IsBroken) Weapon = new WeaponInstance(Weapon.Definition);
            _attack = AttackWith(Weapon);
            _hideAt = -1f;
            _knockback = Vector3.zero;
            SetVisible(true);
            Revived?.Invoke();
        }

        /// <summary>Defeated before the journey was saved. It drops nothing again; the Blood Moon still brings it back.</summary>
        internal void StayFallen()
        {
            if (_health.IsDead) return;
            _health.StayDead();
            if (!Unarmed) Weapon = null;
            _hideAt = -1f;
            SetVisible(false);
            LaidToRest?.Invoke();
        }

        /// <summary>Lightning knocks the weapon out of its hand onto the ground.</summary>
        public void DropWeapon(Vector3 where)
        {
            if (Weapon == null) return;
            WeaponPickup.Spawn(Weapon, where);
            Weapon = null;
            _attack = Mathf.Max(1, EnemyStats.AttackOf(Family, Tier) / 4);
        }

        private void SetVisible(bool visible)
        {
            foreach (var r in _renderers) r.enabled = visible;
            _controller.enabled = visible;
        }

        private void Update()
        {
            if (_health.IsDead)
            {
                if (_hideAt > 0f && Time.time >= _hideAt)
                {
                    _hideAt = -1f;
                    SetVisible(false);
                }
                return;
            }

            if (!Beat(out var dt)) return;
            IsBackingOff = false;
            // The call of one of its own reaches it now (only one whose body set Reaction is ever told this way).
            if (_alertAt >= 0f && Time.time >= _alertAt)
            {
                _alertAt = -1f;
                if (!IsAware && Target != null) Hear();
            }

            if (IsLatched)
            {
                Cling(dt);
                return;
            }

            if (Mind != null)
            {
                IsSleeping = false;
                Intent = Stride = Velocity = Mind.Think(dt);
                if (Mind.Carries)
                {
                    _verticalSpeed = 0f;
                    return;
                }

                if (IsFar && Stride == Vector3.zero && _controller.isGrounded) return;
                _verticalSpeed = _controller.isGrounded ? -2f : _verticalSpeed - 22f * dt;
                _controller.Move((Stride + Vector3.up * _verticalSpeed) * dt);
                return;
            }

            KeepForm();
            var move = Vector3.zero;
            var watch = false;
            var posed = false;
            var atmosphere = AtmosphereController.Current;
            var night = atmosphere != null && atmosphere.Clock.IsCreatureNight;
            var slept = IsSleeping;
            IsSleeping = night && !IsAware && Family != EnemyFamily.Sentinel;
            // Morning: a heavy sleeper that sat down at home for the night gets up before anything else, as it does
            // when something wakes it.
            if (slept && !night && !IsAware && _wakeSeconds > 0f && !IsWaking)
            {
                var fromHome = transform.position - _home;
                fromHome.y = 0f;
                if (fromHome.sqrMagnitude <= 1f)
                {
                    IsSleeping = true;
                    // One of two may lie in a little longer than the other: its body says for how long.
                    if (_lieInUntil < 0f) _lieInUntil = Time.time + (LieIn != null ? Mathf.Max(0f, LieIn()) : 0f);
                    if (Time.time >= _lieInUntil) _holdUntil = Mathf.Max(_holdUntil, Time.time + Rouse());
                }
            }

            if (night) _lieInUntil = -1f;

            IsSettling = false;
            _kinBehind = false;
            var strolling = false;
            var homeward = Vector3.zero;

            if (!_health.IsFrozen && !IsStunned && Target != null)
            {
                if (_targetHealth == null)
                {
                    _targetHealth = Target.GetComponent<Health>();
                    _targetShield = Target.GetComponent<IDamageInterceptor>();
                    _targetMotor = Target.GetComponent<Zeldexile.Player.PlayerMotor>();
                }

                var toTarget = Target.position - transform.position;
                toTarget.y = 0f;
                var distance = toTarget.magnitude;
                var hidden = _targetHealth != null && _targetHealth.Untouchable;
                var sameLevel = !hidden && Mathf.Abs(Target.position.y - transform.position.y) < 4f;
                if (hidden)
                {
                    _awareUntil = 0f;
                    _windupEnds = -1f;
                }

                // Senses: a view cone and hearing. Asleep, both shrink; rain halves hearing.
                var view = IsSleeping ? 0f : viewAngle;
                var hearing = hearingRange * (IsSleeping ? 0.5f : 1f) * (atmosphere != null && atmosphere.IsRaining ? 0.5f : 1f)
                    * (_targetHealth != null ? _targetHealth.Loudness : 1f);
                if (sameLevel && distance < aggroRange && Time.time >= _deafUntil &&
                    (distance < hearing || (view > 0f && Vector3.Angle(transform.forward, toTarget) < view && (Way == null || IsAware || ClearShot()))))
                {
                    if (!IsAware && _noticeSeconds > 0f) Notice();
                    else if (Group != 0 && Time.time >= _nextCall) Call();
                    _awareUntil = Time.time + forgetSeconds;
                    IsSleeping = false;
                }

                if (InForm)
                {
                    move = GoOn(toTarget, distance, sameLevel, dt);
                    posed = true;
                }
                else if (IsWindingUp)
                {
                    // Committed to the swing: turn toward the target, then strike when the wind-up ends.
                    if (distance <= 0.01f) { }
                    else if (!_heavy) Turn(toTarget, 6f, dt);
                    else
                    {
                        // Only until the last of the wind-up, to the instant: of a long frame that ends past it, just
                        // the part before counts.
                        var span = Mathf.Min(dt, dt - (Time.time - (_windupEnds - HeavyCommit)));
                        if (span > 0f) Turn(toTarget, 6f, span, HeavyFollow);
                    }
                    if (Time.time >= _windupEnds)
                    {
                        _windupEnds = -1f;
                        _blowAt = Time.time;
                        if (TakesTurns) PassTurn();
                        _holdUntil = Time.time + _recoverSeconds;
                        if (_throwing) Lob();
                        else if (Ranged) Loose();
                        else
                        {
                            // The blow lands where the body sent it: somebody who got beside or behind it is not hit.
                            if (distance <= attackRange * 1.25f && sameLevel && _targetHealth != null &&
                                Vector3.Angle(transform.forward, toTarget) <= BlowArc) Strike();
                        }

                        _throwing = false;
                    }
                }
                else if (Time.time < _holdUntil)
                {
                    // Taunting or recovering: no steps, only a slow turn toward the target. Getting up, not even that.
                    if (distance <= 0.01f || IsWaking) { }
                    else if (!_heavy) Turn(toTarget, 4f, dt);
                    // A heavy body does not turn on planted feet. Noticing someone beside or behind it, it comes round
                    // first, stepping, and the roar waits for that; roaring, or pulling the club back, it stays as it is.
                    else if (_squaring)
                    {
                        _squareLeft -= dt;
                        if (_squareLeft > 0f && Vector3.Angle(transform.forward, toTarget) > HeavyFace)
                        {
                            Turn(toTarget, 6f, dt);
                            _holdUntil += dt;
                        }
                        else _squaring = false;
                    }
                }
                else if (IsAware && Ranged)
                {
                    move = Skirmish(toTarget, distance, out watch);
                }
                else if (IsAware && _staff)
                {
                    move = hidden ? Vector3.zero : Spar(toTarget, distance, sameLevel, out watch);
                }
                else if (IsAware && sameLevel && _roams && !MayPress(distance))
                {
                    move = Circle(toTarget, distance);
                    watch = true;
                }
                else if (IsAware && (sameLevel || !hidden && Way != null && Target.position.y < transform.position.y))
                {
                    // Down from its rock it comes by the ramp, however far below the target is.
                    if (distance > (GivesWay ? YieldTo : attackRange * 0.8f)) move = toTarget / distance * moveSpeed;
                    // Kin whose bodies asked for it share the target: one in front, another to the side, never on top
                    // of each other nor over one that fell.
                    _flanking = false;
                    if (KeepApart > 0f) move = Spread(move, toTarget, distance);
                    if (KeepOut.HasValue) move = Skirt(move, distance);
                    // A heavy body squares up before it swings: it does not start a blow at somebody beside or behind it.
                    var squared = !_heavy || Vector3.Angle(transform.forward, toTarget) < HeavyAim;
                    // With the target against its belly there is no room to swing: a heavy step back comes first.
                    // The same step back makes room for one of its own that is being crowded right in front of it, and
                    // leaves the front to the other once it has struck.
                    IsBackingOff = BlowRoom > 0f && distance > 0.01f && (Crowded(distance) || Yields(distance) || MakesRoom()) &&
                        Vector3.Angle(transform.forward, toTarget) < BackFacing;
                    if (sameLevel && distance <= attackRange && Time.time >= _nextAttack && squared && !IsBackingOff && (!TakesTurns || MyTurn()))
                    {
                        _throwing = false;
                        BlowCornered = BlowRoom > 0f && distance < BlowRoom;
                        BeginAttack();
                    }
                    else if (IsBackingOff)
                    {
                        // Straight back, still facing whoever crowds it.
                        move = -transform.forward * (moveSpeed * BackPace);
                        watch = true;
                    }
                    else if (_heavy && move == Vector3.zero && distance > 0.01f) Turn(toTarget, 6f, dt);
                }
                else
                {
                    var within = 1f;
                    var waits = false;
                    Vector3? face = null;
                    Vector3 toHome;
                    if (Errand != null)
                    {
                        // Somebody keeps its routine: the next point of its way, and what to look at once it is there.
                        var step = Errand(IsSleeping);
                        toHome = step.To - transform.position;
                        within = step.Within;
                        face = step.Face;
                        waits = step.Waits;
                    }
                    else
                    {
                        if (_roams && !IsSleeping && Time.time >= _nextStroll)
                        {
                            var spot = UnityEngine.Random.insideUnitCircle * _strollRadius;
                            _stroll = _home + new Vector3(spot.x, 0f, spot.y);
                            _nextStroll = Time.time + UnityEngine.Random.Range(7f, 14f);
                        }

                        toHome = (IsSleeping ? _home : _stroll) - transform.position;
                        if (!_roams) toHome = _home - transform.position;
                    }

                    toHome.y = 0f;
                    if (waits)
                    {
                        // The way is shut for now: not in its place yet, so it does not sit down where it waits.
                        IsSettling = IsSleeping;
                    }
                    else if (toHome.sqrMagnitude > within * within)
                    {
                        move = toHome.normalized * moveSpeed * _strollPace;
                        strolling = true;
                        homeward = toHome;
                        // Still on its way to where it sleeps: a heavy body does not sit down in the middle of the way,
                        // however slowly it comes round a corner of it.
                        IsSettling = _heavy && IsSleeping;
                    }
                    else if (_heavy && IsSleeping && Quaternion.Angle(transform.rotation, _homeFacing) > 4f)
                    {
                        // Home for the night: it turns to face what it faced when it was set down (its fire), then sits.
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, _homeFacing, 80f * dt);
                        IsSettling = true;
                    }
                    else if (face.HasValue && !IsSleeping)
                    {
                        // At its post: it comes round, stepping, to what it keeps an eye on.
                        var to = face.Value - transform.position;
                        to.y = 0f;
                        if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > 3f)
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to, Vector3.up), 60f * dt);
                    }
                }

                // Out by the mouth of its camp and back by it, instead of pushing against the rock.
                if (Way != null && !watch && !posed && move != Vector3.zero)
                {
                    var goal = strolling ? transform.position + homeward : Target.position;
                    if (Vector3.Dot(move, goal - transform.position) > 0f)
                    {
                        var next = Way(transform.position, goal) - transform.position;
                        next.y = 0f;
                        if (next.sqrMagnitude > 0.04f) move = next.normalized * move.magnitude;
                    }
                }

                // In the middle of a form the body turns and steps as the form says.
                if (posed) { }
                else if (watch)
                {
                    if (distance > 0.01f) Turn(toTarget, 9f, dt);
                    // The step back is straight back from where it faces now, however far this frame turned it.
                    if (IsBackingOff)
                    {
                        move = -transform.forward * move.magnitude;
                        // One of its own behind it is as good as rock: it does not back into it.
                        _kinBehind = (KeepApart > 0f || KeepOut.HasValue) && BacksInto(move);
                        if (_kinBehind) move = Vector3.zero;
                    }
                }
                else if (move.sqrMagnitude > 0.01f)
                {
                    var faced = _heavy ? Mathf.Clamp01(Vector3.Dot(transform.forward, move.normalized)) : 1f;
                    if (_roams) Turn(move, 9f, dt, strolling ? HeavyStroll : HeavyTurn);
                    else transform.rotation = Quaternion.LookRotation(move, Vector3.up);
                    // A heavy body only steps the way it faces: sent somewhere beside or behind it, it comes round in an
                    // arc, almost on the spot at first, instead of sliding sideways while it turns. What holds the step
                    // back is the angle still to come round, taken as the frame began and as it ended: a long frame
                    // turns far in one go, and the step it takes is the one many short frames would have added up to.
                    if (_heavy)
                    {
                        var along = Mathf.Clamp01(Vector3.Dot(transform.forward, move.normalized));
                        move = transform.forward * (move.magnitude * Mathf.Lerp(0.15f, 1f, (faced * faced + along * along) * 0.5f));
                    }
                }
            }

            // The leap has just stuck: from here on it goes where the target goes.
            if (IsLatched) return;
            if (Footing != null && move != Vector3.zero && !Footing(transform.position + move.normalized * 0.8f)) move = Vector3.zero;
            Intent = move;
            move *= Gait;
            Stride = move;
            Velocity = move + _knockback;
            // Far away and standing still on the ground: nothing to push against.
            if (IsFar && move == Vector3.zero && _controller.isGrounded) return;
            _verticalSpeed = _controller.isGrounded ? -2f : _verticalSpeed - 22f * dt;
            var before = transform.position;
            _controller.Move((move + _knockback + Vector3.up * _verticalSpeed) * dt);
            _knockback = Vector3.Lerp(_knockback, Vector3.zero, 1f - Mathf.Exp(-5f * dt));
            if (strolling && _heavy && Errand == null) Headway(before, move, dt);
            if (IsBackingOff || _flanking)
            {
                // Less than four tenths of the step it meant to take: rock, or somebody, is in the way.
                var done = transform.position - before;
                done.y = 0f;
                var held = _kinBehind || done.sqrMagnitude < move.sqrMagnitude * dt * dt * 0.16f;
                if (IsBackingOff)
                {
                    _cornered = held ? _cornered + dt : Mathf.Max(0f, _cornered - dt);
                    _backed += dt;
                }
                else
                {
                    _flankStuck = held ? _flankStuck + dt : 0f;
                    // No way round by this side: it tries the other.
                    if (_flankStuck > 0.8f)
                    {
                        _flankStuck = 0f;
                        _side = -_side;
                        _givesUntil = Mathf.Min(_givesUntil, Time.time + GiveShut);
                    }
                }
            }

            if (!IsBackingOff) _cornered = 0f;

            if (transform.position.y < -30f)
            {
                _controller.enabled = false;
                transform.position = _home;
                _controller.enabled = true;
            }
        }

        /// <summary>The creature spots the player: it stops, shows it, and the others of its kind nearby turn too.</summary>
        private void Notice()
        {
            _holdUntil = Time.time + Rising() + _noticeSeconds;
            Square();
            Noticed?.Invoke();
            Call();
        }

        /// <summary>From here a heavy body has to face its target before it shows that it noticed.</summary>
        private void Square()
        {
            _squaring = _heavy;
            _squareLeft = HeavySquare;
        }

        /// <summary>
        /// A heavy sleeper (the Troll) does not jump to its feet: woken, it spends its waking time getting up before
        /// anything else. Returns that time; zero for one that was awake and for every light sleeper.
        /// </summary>
        private float Rouse()
        {
            if (!IsSleeping || _wakeSeconds <= 0f) return 0f;
            IsSleeping = false;
            _wakingUntil = Time.time + _wakeSeconds;
            return _wakeSeconds;
        }

        /// <summary>
        /// What is left of getting up before it can show that it saw someone: all of it for one that sleeps, the rest
        /// for one that the morning had just woken, nothing for one on its feet.
        /// </summary>
        private float Rising() => Mathf.Max(0f, Mathf.Max(Rouse(), _wakingUntil - Time.time));

        /// <summary>
        /// Turns toward a way as eagerly as asked. A heavy body does the same, only never faster than <paramref name="most"/>
        /// degrees a second: it comes round, it does not spin on its heels.
        /// </summary>
        private void Turn(Vector3 way, float eagerness, float dt, float most = HeavyTurn)
        {
            var eased = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way, Vector3.up), 1f - Mathf.Exp(-eagerness * dt));
            transform.rotation = _heavy ? Quaternion.RotateTowards(transform.rotation, eased, most * dt) : eased;
        }

        /// <summary>
        /// A calm walk that runs into rock ends there: the big one turns back home, and stays where it is if the way
        /// home is the one that is shut, instead of walking against the wall.
        /// </summary>
        private void Headway(Vector3 before, Vector3 move, float dt)
        {
            var done = transform.position - before;
            done.y = 0f;
            // Less than four tenths of the step it meant to take.
            _stuck = done.sqrMagnitude < move.sqrMagnitude * dt * dt * 0.16f ? _stuck + dt : 0f;
            if (_stuck < 0.4f) return;
            _stuck = 0f;
            _stroll = (_stroll - _home).sqrMagnitude < 0.01f ? transform.position : _home;
        }

        /// <summary>Wakes the ones nearby; while any of a camp sees the target, none of the camp forgets it.</summary>
        private void Call()
        {
            _nextCall = Time.time + 0.5f;
            // A Bugio's howl is for everyone: goblins hear it as well as its own band.
            var howl = Family == EnemyFamily.Bugio;
            foreach (var ally in Active)
            {
                if (ally == this || (!howl && ally.Family != Family) || ally._health.IsDead) continue;
                if (ally.IsAware && (Group == 0 || ally.Group != Group)) continue;
                var ear = howl ? HowlReach : Group != 0 && ally.Group == Group ? CampAlert : 9f;
                if ((ally.transform.position - transform.position).sqrMagnitude > ear * ear) continue;
                var knew = ally.IsAware;
                // One whose body takes its own time to react is told later: when its time is up, or at the caller's cry.
                if (!knew && ally.Reaction != null)
                {
                    if (ally._alertAt < 0f)
                    {
                        var lag = Mathf.Max(0f, ally.Reaction(this));
                        ally._alertAt = Time.time + lag;
                        ally._deafUntil = Mathf.Max(ally._deafUntil, Time.time + Mathf.Min(lag, MostDeaf));
                    }

                    continue;
                }

                ally._awareUntil = Time.time + ally.forgetSeconds;
                if (knew) continue;
                ally._holdUntil = Time.time + ally.Rising() + ally._noticeSeconds;
                ally.Square();
                ally.Noticed?.Invoke();
            }
        }

        /// <summary>The cry of one of its own is heard: it notices after this long (s), if nothing told it sooner.</summary>
        internal void Alert(float after)
        {
            if (IsAware || _health.IsDead) return;
            var at = Time.time + Mathf.Max(0f, after);
            if (_alertAt < 0f || at < _alertAt) _alertAt = at;
        }

        /// <summary>Told by one of its own, in its own time: it stops (gets up, if it slept) and shows that it knows.</summary>
        private void Hear()
        {
            _awareUntil = Time.time + forgetSeconds;
            _holdUntil = Time.time + Rising() + _noticeSeconds;
            Square();
            Noticed?.Invoke();
        }

        /// <summary>
        /// The target is too near for the blow: it backs off until there is room and a little to spare. With rock
        /// behind it, or with the target following it step for step, it gives up for a while and swings from where it
        /// stands (<see cref="BlowCornered"/>).
        /// </summary>
        private bool Crowded(float distance)
        {
            _backing = distance < (_backing ? BlowRoom + RoomToSpare : BlowRoom);
            if (!_backing)
            {
                _backed = 0f;
                return false;
            }

            // Rock behind it, or whoever crowds it keeps coming: it stands its ground for a while.
            if (_cornered >= CornerPatience || _backed >= MostBacking)
            {
                _standUntil = Time.time + StandFor;
                _backed = _cornered = 0f;
            }

            return Time.time >= _standUntil;
        }

        /// <summary>
        /// It has just struck and another waits for its turn: it gives ground, still facing the target. With rock, the
        /// fire or one of its own behind it, it goes round instead.
        /// </summary>
        private bool Yields(float distance)
        {
            if (!GivesWay || Time.time >= _yieldUntil) return false;
            if (distance < YieldTo && _cornered < YieldPatience && !BacksInto(-transform.forward)) return true;
            _yieldUntil = -1f;
            return false;
        }

        /// <summary>
        /// One of its own, right in front of it, is stepping back from the target and would back into it: it steps
        /// back too, instead of standing there like rock.
        /// </summary>
        private bool MakesRoom()
        {
            if (KeepApart <= 0f) return false;
            foreach (var ally in Active)
            {
                if (ally == this || ally.Family != Family || ally._health.IsDead || !ally.IsBackingOff) continue;
                var to = transform.position - ally.transform.position;
                to.y = 0f;
                var gap = to.magnitude;
                if (gap < 0.01f || gap > KeepApart + RoomForKin) continue;
                if (Vector3.Dot(-ally.transform.forward, to / gap) > 0.2f) return true;
            }

            return false;
        }

        /// <summary>The same step, round the place it keeps out of when that stands between it and its target.</summary>
        private Vector3 Skirt(Vector3 move, float distance)
        {
            if (move == Vector3.zero) return move;
            var (centre, radius) = KeepOut.Value;
            var to = centre - transform.position;
            to.y = 0f;
            // The target is on this side of it: nothing to go round.
            if (Vector3.Dot(to, move.normalized) >= distance) return move;
            return Around(move, centre, radius);
        }

        /// <summary>
        /// This step takes it nearer one of its own that is already as near as they keep from each other, or into the
        /// place it keeps out of.
        /// </summary>
        private bool BacksInto(Vector3 move)
        {
            if (move == Vector3.zero) return false;
            var way = move.normalized;
            if (KeepOut.HasValue)
            {
                var (centre, radius) = KeepOut.Value;
                var to = centre - transform.position;
                to.y = 0f;
                var gap = to.magnitude;
                if (gap > 0.01f && gap <= radius + 0.1f && Vector3.Dot(way, to / gap) > 0.2f) return true;
            }

            foreach (var ally in Active)
            {
                if (ally == this || ally.Family != Family || ally._health.IsDead) continue;
                var to = ally.transform.position - transform.position;
                to.y = 0f;
                var gap = to.magnitude;
                if (gap < 0.01f || gap > KeepApart + 0.1f) continue;
                if (Vector3.Dot(way, to / gap) > 0.2f) return true;
            }

            return false;
        }

        /// <summary>Its body has something to finish where it stands: not a step before this long (s).</summary>
        internal void Hold(float seconds) => _bodyHold = _holdUntil = Mathf.Max(_holdUntil, Time.time + seconds);

        /// <summary>The body broke off what it asked to be held for; whatever else holds the creature still does.</summary>
        internal void LetGo()
        {
            if (_holdUntil == _bodyHold) _holdUntil = Time.time;
        }

        /// <summary>In a fight shared with its kin, and nothing to do for now: another has a blow on its way, or the next one is another's.</summary>
        internal bool AwaitsTurn
        {
            get
            {
                if (!TakesTurns || !IsAware || IsWindingUp || IsStunned || IsWaking || Time.time < _holdUntil) return false;
                foreach (var ally in Active)
                    if (ally != this && ally.Family == Family && !ally._health.IsDead && ally.Target == Target && ally.IsAware &&
                        (ally.IsWindingUp || GivesWay && Waits(ally))) return true;
                return false;
            }
        }

        /// <summary>It struck last, and the turn is the other's.</summary>
        private bool GivesWay => Time.time < _givesUntil;

        /// <summary>Its blow has landed: the next one belongs to whoever of its kin waits near enough to strike.</summary>
        private void PassTurn()
        {
            _givesUntil = _yieldUntil = -1f;
            foreach (var ally in Active)
            {
                if (ally == this || ally.Family != Family || ally._health.IsDead || ally.Target != Target || !ally.IsAware) continue;
                ally._givesUntil = ally._yieldUntil = -1f;
                if (!Waits(ally)) continue;
                _givesUntil = Time.time + GiveFor;
                _yieldUntil = Time.time + YieldFor;
            }
        }

        private bool Waits(EnemyBrain ally)
        {
            var gap = ally.Target.position - ally.transform.position;
            gap.y = 0f;
            return !ally.IsStunned && !ally.IsWaking && !ally._health.IsFrozen && gap.magnitude < attackRange + WaitsWithin;
        }

        /// <summary>
        /// None of its kin has a blow on its way at the same target, nor has one just landed; and if it struck last itself,
        /// nobody is waiting to.
        /// </summary>
        private bool MyTurn()
        {
            if (GivesWay)
            {
                var waited = false;
                foreach (var ally in Active)
                    waited |= ally != this && ally.Family == Family && !ally._health.IsDead && ally.Target == Target && ally.IsAware && Waits(ally);
                if (waited) return false;
                _givesUntil = -1f;
            }

            foreach (var ally in Active)
            {
                if (ally == this || ally.Family != Family || ally._health.IsDead || ally.Target != Target) continue;
                if ((ally.transform.position - transform.position).sqrMagnitude > KinNear * KinNear) continue;
                if (ally.IsWindingUp || Time.time < ally._blowAt + TurnGap) return false;
            }

            return true;
        }

        /// <summary>
        /// Kin after the same target do not come in a heap: the nearest goes straight in and whoever is behind it comes
        /// round to its side, seen from the target; none walks nearer another than <see cref="KeepApart"/>, nor over
        /// one that lies fallen. Returns the step it takes instead of <paramref name="move"/>.
        /// </summary>
        private Vector3 Spread(Vector3 move, Vector3 toTarget, float distance)
        {
            // Whoever is already in front keeps the place unless another is clearly nearer, or it has just struck and
            // another waits for its turn.
            EnemyBrain lead = null;
            var nearest = distance - (_leads ? 0.8f : 0f) + (GivesWay ? 3f : 0f);
            var here = transform.position;
            foreach (var ally in Active)
            {
                if (ally == this || ally.Family != Family || ally._health.IsDead) continue;
                if (ally.Target != Target || !ally.IsAware || ally.IsStunned) continue;
                var theirs = ally.Target.position - ally.transform.position;
                theirs.y = 0f;
                if (theirs.sqrMagnitude > KinNear * KinNear) continue;
                var far = theirs.magnitude - (ally._leads ? 0.8f : 0f) + (ally.GivesWay ? 3f : 0f);
                if (far >= nearest) continue;
                nearest = far;
                lead = ally;
            }

            _leads = lead == null;
            if (lead != null && distance > 0.01f)
            {
                var leadWay = lead.transform.position - Target.position;
                leadWay.y = 0f;
                var near = leadWay.magnitude;
                if (near > 0.01f)
                {
                    // Its place is beside the one in front, seen from the target: far enough round for the two to
                    // stand apart even when the other is almost on top of the target.
                    var ring = GivesWay ? YieldTo : attackRange * 0.8f;
                    var room = KeepApart + 0.15f;
                    var round = Mathf.Max(GivesWay ? WideFlank : FlankAngle,
                        Mathf.Acos(Mathf.Clamp((near * near + ring * ring - room * room) / (2f * near * ring), -1f, 1f)) * Mathf.Rad2Deg);
                    // Already well to the side, it comes straight in from there. Behind the other, or close beside it,
                    // it goes round by the nearer side and holds that place.
                    if (Vector3.Angle(leadWay, -toTarget) < round - 15f)
                    {
                        var from = leadWay / near * ring;
                        var right = Target.position + Quaternion.Euler(0f, round, 0f) * from - here;
                        var left = Target.position + Quaternion.Euler(0f, -round, 0f) * from - here;
                        right.y = left.y = 0f;
                        if (_side > 0f ? left.magnitude + 1f < right.magnitude : right.magnitude + 1f < left.magnitude) _side = -_side;
                        var toPlace = _side > 0f ? right : left;
                        _flanking = toPlace.magnitude > 0.35f;
                        move = _flanking ? toPlace.normalized * moveSpeed : Vector3.zero;
                    }
                }
            }

            foreach (var ally in Active)
            {
                if (ally == this || ally.Family != Family) continue;
                var to = ally.transform.position - here;
                to.y = 0f;
                var gap = to.magnitude;
                if (gap > KinNear) continue;
                if (ally._health.IsDead)
                {
                    // With the target within reach it has nowhere to go: it only turns and strikes from where it stands.
                    if (ally.LiesOver > 0f && distance > attackRange) move = Past(move, ally.LiesAt, ally.LiesOver + _controller.radius);
                    continue;
                }

                if (gap < 0.01f) continue;
                if (gap >= KeepApart)
                {
                    // Its way passes beside the other, not through it. The one in front goes straight: the other makes way.
                    if (!_leads) move = Around(move, ally.transform.position, KeepApart);
                    continue;
                }

                // Too near already: not a step nearer. Almost shoulder to shoulder, whoever comes behind lets the other
                // go first instead of squeezing past it (it only steps clear away from it), and the one in front, which
                // holds its line until then, does not step nearer either. Inside each other, a step away.
                var close = gap < KeepApart * KinClose;
                var touching = gap < KeepApart * 0.65f;
                if (_leads && !close) continue;
                to /= gap;
                var nearer = Vector3.Dot(move, to);
                if (nearer > 0f) move -= to * nearer;
                if (touching) move -= to * (moveSpeed * 0.5f);
                else if (!_leads && (move.sqrMagnitude < 0.04f || Vector3.Dot(move.normalized, to) > -0.35f)) move = Vector3.zero;
            }

            // Too small a step to turn a body like that for.
            return move.sqrMagnitude < 0.04f ? Vector3.zero : move;
        }

        /// <summary>
        /// The same step, kept off a round place where one of its own lies: beside it instead of through it, and from
        /// inside it (the other fell at its side) not a step further in.
        /// </summary>
        private Vector3 Past(Vector3 move, Vector3 centre, float radius)
        {
            var to = centre - transform.position;
            to.y = 0f;
            var away = to.magnitude;
            if (away > radius || away < 0.01f) return Around(move, centre, radius);
            to /= away;
            var inward = Vector3.Dot(move, to);
            return inward > 0f ? move - to * inward : move;
        }

        /// <summary>The same step, turned to pass beside a round place in its way instead of through it.</summary>
        private Vector3 Around(Vector3 move, Vector3 centre, float radius)
        {
            if (move == Vector3.zero) return move;
            var to = centre - transform.position;
            to.y = 0f;
            var away = to.magnitude;
            if (away < 0.01f) return move;
            var way = move.normalized;
            var along = Vector3.Dot(to, way);
            // Behind it already, or the way passes clear of it.
            if (along <= 0f || (to - way * along).magnitude >= radius) return move;
            // Inside it: out by the shortest way.
            if (away <= radius) return -to / away * move.magnitude;
            var right = Vector3.Cross(Vector3.up, to / away);
            var lean = Vector3.Dot(right, way);
            var side = Mathf.Abs(lean) > 0.02f ? Mathf.Sign(lean) : _side;
            return Quaternion.Euler(0f, side * Mathf.Asin(radius / away) * Mathf.Rad2Deg, 0f) * (to / away) * move.magnitude;
        }

        private void BeginAttack()
        {
            _nextAttack = Time.time + attackCooldown + Windup;
            _windupEnds = Time.time + Windup;
            Attacked?.Invoke();
        }

        /// <summary>The closest ones press the attack. Whoever already does keeps the place unless clearly farther.</summary>
        private bool MayPress(float distance)
        {
            // Both places on the target are taken: wait around it until one lets go.
            if (Family == EnemyFamily.Slime && Clinging() >= GelecaSites.MaxClinging) return _engaged = false;
            var mine = distance - (_engaged ? 0.8f : 0f);
            var ahead = 0;
            var passed = false;
            foreach (var ally in Active)
            {
                passed |= ally == this;
                if (ally == this || ally.Family != Family || ally.Target != Target || ally.Ranged || ally._health.IsDead || !ally.IsAware || ally.IsStunned) continue;
                var gap = ally.Target.position - ally.transform.position;
                gap.y = 0f;
                var theirs = gap.magnitude - (ally._engaged ? 0.8f : 0f);
                if (theirs < mine || theirs == mine && !passed) ahead++;
            }

            return _engaged = ahead < Pressing;
        }

        /// <summary>Waiting a turn: a slow walk around the target, outside its reach.</summary>
        private Vector3 Circle(Vector3 toTarget, float distance)
        {
            if (distance > 5f) return toTarget / distance * moveSpeed;
            var toward = toTarget / Mathf.Max(0.01f, distance);
            var move = Vector3.Cross(Vector3.up, toward) * (_side * 0.75f) + toward * Mathf.Clamp(distance - 3.8f, -1f, 1f);
            foreach (var ally in Active)
            {
                if (ally == this || ally._health.IsDead) continue;
                var apart = transform.position - ally.transform.position;
                apart.y = 0f;
                var gap = apart.magnitude;
                if (gap > 1.3f || gap < 0.01f) continue;
                move += apart / gap * (1.3f - gap) * 2f;
                // Meeting another on the way round: turn back.
                if (Vector3.Dot(move, apart) < 0f) _side = -_side;
            }

            return Vector3.ClampMagnitude(move, 1f) * moveSpeed * 0.5f;
        }

        /// <summary>The archer's dance: keep away, find a clear line, stop and draw.</summary>
        private Vector3 Skirmish(Vector3 toTarget, float distance, out bool watch)
        {
            watch = true;
            var toward = toTarget / Mathf.Max(0.01f, distance);
            var clear = distance < ArcherRange && ClearShot();
            if (clear && Time.time >= _nextAttack && distance > 2.2f)
            {
                BeginAttack();
                return Vector3.zero;
            }

            var home = _home - transform.position;
            home.y = 0f;
            if (distance < ArcherNear)
            {
                // Runs from the target, but not across the valley.
                var away = -toward + Vector3.Cross(Vector3.up, toward) * (_side * 0.5f);
                if (home.magnitude > 13f) away = home.normalized - toward * 0.4f;
                watch = false;
                return away.normalized * moveSpeed;
            }

            if (!clear || distance > ArcherRange)
            {
                watch = false;
                return toward * moveSpeed;
            }

            return Vector3.zero;
        }

        /// <summary>The pine cone leaves the hand, in an arc toward where the target stands now.</summary>
        private void Lob()
        {
            var from = ThrowingHand != null ? ThrowingHand.position : transform.position + Vector3.up * 1.4f + transform.forward * 0.4f;
            EnemyPinecone.Lob(this, from, Target.position + Vector3.up * 0.9f, _attack);
            Loosed?.Invoke();
        }

        private static readonly RaycastHit[] Sight = new RaycastHit[12];

        /// <summary>Nothing solid between the bow and the target's chest. Creatures do not count: their arrows spare them.</summary>
        private bool ClearShot()
        {
            var from = transform.position + Vector3.up * 0.95f;
            var to = Target.position + Vector3.up * 1.0f - from;
            var count = Physics.RaycastNonAlloc(from, to.normalized, Sight, to.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (Sight[i].collider.GetComponentInParent<Health>() == null) return false;
            return true;
        }

        private void Loose()
        {
            var from = transform.position + Vector3.up * 0.95f + transform.forward * 0.45f;
            EnemyArrow.Loose(this, from, Target.position + Vector3.up * 1.0f - from, _attack);
            Loosed?.Invoke();
            Weapon.Wear(1f);
            if (!Weapon.IsBroken) return;
            Weapon = null;
            _attack = Mathf.Max(1, EnemyStats.AttackOf(Family, Tier));
        }

        /// <summary>How many already cling to this creature's target.</summary>
        private int Clinging()
        {
            var count = 0;
            foreach (var other in Active)
                if (other != this && other.IsLatched && other.Target == Target) count++;
            return count;
        }

        private void Latch()
        {
            if (Clinging() >= GelecaSites.MaxClinging)
            {
                Bounce();
                return;
            }

            IsLatched = true;
            _drained = _sipClock = 0f;
            var side = transform.position - Target.position;
            side.y = 0f;
            _latchSide = Target.InverseTransformDirection(side.sqrMagnitude > 0.001f ? side.normalized : -Target.forward);
            // Two of them hold on from opposite sides, not one inside the other.
            foreach (var other in Active)
                if (other != this && other.IsLatched && other.Target == Target && Vector3.Angle(other._latchSide, _latchSide) < 110f) _latchSide = -other._latchSide;
            _controller.enabled = false;
            _knockback = Vector3.zero;
        }

        /// <summary>Stuck to the target: it goes where the target goes and drinks until it has had its fill.</summary>
        private void Cling(float dt)
        {
            Intent = Stride = Velocity = Vector3.zero;
            _awareUntil = Time.time + forgetSeconds;
            if (Target == null || _targetHealth == null || _targetHealth.IsDead || _targetHealth.Untouchable || IsStunned || _health.IsFrozen)
            {
                Release();
                return;
            }

            var side = Target.TransformDirection(_latchSide);
            side.y = 0f;
            side.Normalize();
            transform.position = Target.position + side * 0.34f;
            transform.rotation = Quaternion.LookRotation(-side);
            // One point at the end of each second, so the loss is read on the orb as it happens.
            _sipClock += dt * GelecaSites.DrainPerSecond;
            while (_sipClock >= 1f && _drained < GelecaSites.DrainTotal)
            {
                _sipClock -= 1f;
                _drained += 1f;
                _targetHealth.Drain(1f);
            }

            // Full.
            if (_drained >= GelecaSites.DrainTotal) Release();
        }

        /// <summary>Lets go: a jump backward, a breath, and it is a while before it leaps again.</summary>
        private void Release()
        {
            if (!IsLatched) return;
            IsLatched = false;
            Bounce();
        }

        private void Bounce()
        {
            _controller.enabled = !_health.IsDead;
            _verticalSpeed = 0f;
            _knockback = -transform.forward * 8f;
            _holdUntil = Time.time + 0.9f;
            _nextAttack = Time.time + 2.6f;
            Released?.Invoke();
        }

        /// <summary>The swing lands: the shield may take it first; the weapon wears like the player's.</summary>
        private void Strike(float force = 1f)
        {
            var attack = force == 1f ? _attack : Mathf.Max(1, Mathf.RoundToInt(_attack * force));
            var guarded = false;
            if (_targetShield != null && _targetShield.TryIntercept(attack, transform.position, out var through, out var perfect))
            {
                if (perfect)
                {
                    Stun(2f);
                    return;
                }

                guarded = true;
                attack = through;
            }

            var before = _targetHealth.Current + _targetHealth.Temporary + _targetHealth.Ward.Current;
            if (attack > 0) _targetHealth.TakeDamage(attack, Element.None,
                direction: _targetHealth.transform.position - transform.position);
            // A heavy blow (the Troll's club) throws the hero back; half as far from behind a shield. A dodge takes nothing.
            if (_shove > 0f && _targetMotor != null && (guarded || _targetHealth.Current + _targetHealth.Temporary + _targetHealth.Ward.Current < before))
            {
                var way = _targetHealth.transform.position - transform.position;
                way.y = 0f;
                _targetMotor.AddImpulse((way.sqrMagnitude > 0.01f ? way.normalized : transform.forward) * (guarded ? _shove * 0.5f : _shove));
            }

            // The Geleca's leap that gets through sticks: it stays on the target and drinks.
            if (attack > 0 && Family == EnemyFamily.Slime && !_targetHealth.IsDead) Latch();

            if (Weapon != null)
            {
                var hit = Weapon.Strike();
                if (hit.Broke)
                {
                    Weapon = null;
                    _attack = Mathf.Max(1, EnemyStats.AttackOf(Family, Tier) / 4);
                }
            }
        }
    }
}
