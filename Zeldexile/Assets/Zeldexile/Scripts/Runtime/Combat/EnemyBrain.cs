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
    public sealed class EnemyBrain : MonoBehaviour, IKnockbackReceiver, IAnimationSource, IAwareness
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
        private float _holdUntil;
        private float _hideAt = -1f;
        private bool _roams;
        private Vector3 _stroll;
        private float _nextStroll;
        private bool _archer, _engaged;
        private float _side, _nextCall;
        private bool _thrower, _throwing;
        private float _strollPace = 0.5f, _backOffUntil;
        private int _swings;
        private float _strollRadius = 4.5f;
        private Vector3 _latchSide;
        private float _drained, _sipClock;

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

        /// <summary>A great creature thinks for itself; null for all the others.</summary>
        internal BossMind Mind { get; set; }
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

        /// <summary>The Bugio's pine cones: thrown from beyond ThrowNear, released ThrowWindup after the arm starts.</summary>
        public const float ThrowWindup = 0.80f;
        private const float ThrowNear = 5f, ThrowRange = 17f;
        /// <summary>Throws things when the target is far (a Bugio Ruivo).</summary>
        public bool IsThrower => _thrower;
        /// <summary>The attack being wound up is a throw, not a blow.</summary>
        public bool IsThrowing => _throwing && IsWindingUp;
        /// <summary>Where a thrown thing leaves from; the body sets it to its hand.</summary>
        public Transform ThrowingHand { get; set; }

        private const float ArcherRange = 14f, ArcherNear = 5.5f, ArcherWindup = 0.95f, CampAlert = 24f;
        /// <summary>How many of a group may press the same target at once; the others wait their turn around it.</summary>
        private const int Pressing = 2;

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

        private bool IsCalm => !IsAware && !IsStunned && !IsWindingUp && !IsLatched && Time.time >= _holdUntil &&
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
            if (goblin) BarHeight = 1.82f;
            if (bugio)
            {
                // The howler: it stands up and roars before anything else (every creature around hears it), throws
                // pine cones from afar, gallops in for two long-armed blows and backs off again.
                _thrower = true;
                _noticeSeconds = 1.45f;
                _recoverSeconds = 0.5f;
                _strollPace = 0.3f;
                moveSpeed = 4.2f;
                aggroRange = 20f;
                attackRange = 2.0f;
                attackCooldown = 1.3f;
                BarHeight = 1.75f;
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
            if (Mind == null) _knockback += impulse;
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
            IsSleeping = false;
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
            Intent = Stride = Velocity = Vector3.zero;
            if (CorpseSeconds > 0f)
            {
                _controller.enabled = false;
                _hideAt = Time.time + CorpseSeconds;
            }
            else SetVisible(false);
            _windupEnds = -1f;
            _awareUntil = 0f;
        }

        /// <summary>Blood moon: back at home, at full health, with a fresh weapon.</summary>
        public void Revive()
        {
            if (!_health.IsDead) return;
            transform.position = _home;
            _health.Revive();
            // The Bugio fights with its arms: it has no weapon to get back.
            if (_thrower || Family == EnemyFamily.Slime || Mind != null) { }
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
            if (!_thrower && Family != EnemyFamily.Slime && Mind == null) Weapon = null;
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
            if (IsLatched)
            {
                Cling(dt);
                return;
            }

            if (Mind != null)
            {
                IsSleeping = false;
                Intent = Stride = Velocity = Mind.Think(dt);
                if (IsFar && Stride == Vector3.zero && _controller.isGrounded) return;
                _verticalSpeed = _controller.isGrounded ? -2f : _verticalSpeed - 22f * dt;
                _controller.Move((Stride + Vector3.up * _verticalSpeed) * dt);
                return;
            }

            var move = Vector3.zero;
            var watch = false;
            var atmosphere = AtmosphereController.Current;
            var night = atmosphere != null && atmosphere.Clock.IsCreatureNight;
            IsSleeping = night && !IsAware && Family != EnemyFamily.Sentinel;

            if (!_health.IsFrozen && !IsStunned && Target != null)
            {
                if (_targetHealth == null)
                {
                    _targetHealth = Target.GetComponent<Health>();
                    _targetShield = Target.GetComponent<IDamageInterceptor>();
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
                if (sameLevel && distance < aggroRange &&
                    (distance < hearing || (view > 0f && Vector3.Angle(transform.forward, toTarget) < view)))
                {
                    if (!IsAware && _noticeSeconds > 0f) Notice();
                    else if (Group != 0 && Time.time >= _nextCall) Call();
                    _awareUntil = Time.time + forgetSeconds;
                    IsSleeping = false;
                }

                if (IsWindingUp)
                {
                    // Committed to the swing: turn toward the target, then strike when the wind-up ends.
                    if (distance > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget), 1f - Mathf.Exp(-6f * dt));
                    if (Time.time >= _windupEnds)
                    {
                        _windupEnds = -1f;
                        _holdUntil = Time.time + _recoverSeconds;
                        if (_throwing) Lob();
                        else if (Ranged) Loose();
                        else
                        {
                            if (distance <= attackRange * 1.25f && sameLevel && _targetHealth != null) Strike();
                            // Two blows and away: the Bugio does not stand and trade.
                            if (_thrower && ++_swings >= 2)
                            {
                                _swings = 0;
                                _backOffUntil = Time.time + _recoverSeconds + 1.5f;
                            }
                        }

                        _throwing = false;
                    }
                }
                else if (Time.time < _holdUntil)
                {
                    // Taunting or recovering: no steps, only a slow turn toward the target.
                    if (distance > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget), 1f - Mathf.Exp(-4f * dt));
                }
                else if (IsAware && Ranged)
                {
                    move = Skirmish(toTarget, distance, out watch);
                }
                else if (IsAware && _thrower && (Time.time < _backOffUntil || distance > ThrowNear))
                {
                    move = Harass(toTarget, distance, out watch);
                }
                else if (IsAware && sameLevel && _roams && !MayPress(distance))
                {
                    move = Circle(toTarget, distance);
                    watch = true;
                }
                else if (IsAware && sameLevel)
                {
                    if (distance > attackRange * 0.8f) move = toTarget / distance * moveSpeed;
                    if (distance <= attackRange && Time.time >= _nextAttack)
                    {
                        _throwing = false;
                        BeginAttack();
                    }
                }
                else
                {
                    if (_roams && !IsSleeping && Time.time >= _nextStroll)
                    {
                        var spot = UnityEngine.Random.insideUnitCircle * _strollRadius;
                        _stroll = _home + new Vector3(spot.x, 0f, spot.y);
                        _nextStroll = Time.time + UnityEngine.Random.Range(7f, 14f);
                    }

                    var toHome = (IsSleeping ? _home : _stroll) - transform.position;
                    if (!_roams) toHome = _home - transform.position;
                    toHome.y = 0f;
                    if (toHome.sqrMagnitude > 1f) move = toHome.normalized * moveSpeed * _strollPace;
                }

                if (watch)
                {
                    if (distance > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget), 1f - Mathf.Exp(-9f * dt));
                }
                else if (move.sqrMagnitude > 0.01f)
                    transform.rotation = _roams
                        ? Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move, Vector3.up), 1f - Mathf.Exp(-9f * dt))
                        : Quaternion.LookRotation(move, Vector3.up);
            }

            // The leap has just stuck: from here on it goes where the target goes.
            if (IsLatched) return;
            Intent = move;
            move *= Gait;
            Stride = move;
            Velocity = move + _knockback;
            // Far away and standing still on the ground: nothing to push against.
            if (IsFar && move == Vector3.zero && _controller.isGrounded) return;
            _verticalSpeed = _controller.isGrounded ? -2f : _verticalSpeed - 22f * dt;
            _controller.Move((move + _knockback + Vector3.up * _verticalSpeed) * dt);
            _knockback = Vector3.Lerp(_knockback, Vector3.zero, 1f - Mathf.Exp(-5f * dt));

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
            _holdUntil = Time.time + _noticeSeconds;
            Noticed?.Invoke();
            Call();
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
                var ear = howl ? BugioSites.Howl : Group != 0 && ally.Group == Group ? CampAlert : 9f;
                if ((ally.transform.position - transform.position).sqrMagnitude > ear * ear) continue;
                var knew = ally.IsAware;
                ally._awareUntil = Time.time + ally.forgetSeconds;
                if (knew) continue;
                ally._holdUntil = Time.time + ally._noticeSeconds;
                ally.Noticed?.Invoke();
            }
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

        /// <summary>The thrower's game: stay out of reach, stop where the line is clear and throw; after its blows, run off.</summary>
        private Vector3 Harass(Vector3 toTarget, float distance, out bool watch)
        {
            watch = true;
            var toward = toTarget / Mathf.Max(0.01f, distance);
            if (Time.time < _backOffUntil && distance < ThrowNear + 3f)
            {
                var home = _home - transform.position;
                home.y = 0f;
                var away = -toward + Vector3.Cross(Vector3.up, toward) * (_side * 0.6f);
                if (home.magnitude > 16f) away = home.normalized - toward * 0.3f;
                watch = false;
                return away.normalized * moveSpeed;
            }

            var clear = distance < ThrowRange && ClearShot();
            if (clear && Time.time >= _nextAttack)
            {
                _throwing = true;
                BeginAttack();
                return Vector3.zero;
            }

            if (clear) return Vector3.zero;
            watch = false;
            return toward * moveSpeed;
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
        private void Strike()
        {
            var attack = _attack;
            if (_targetShield != null && _targetShield.TryIntercept(attack, transform.position, out var through, out var perfect))
            {
                if (perfect)
                {
                    Stun(2f);
                    return;
                }

                attack = through;
            }

            if (attack > 0) _targetHealth.TakeDamage(attack, Element.None,
                direction: _targetHealth.transform.position - transform.position);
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
