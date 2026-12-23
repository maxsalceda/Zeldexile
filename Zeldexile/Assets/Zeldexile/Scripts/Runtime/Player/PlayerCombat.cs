using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World;

namespace Zeldexile.Player
{
    /// <summary>
    /// Weapons in hand: melee swings that spend durability, throwing, the bow, and the shield
    /// (block and perfect guard). Every rule here is the one creatures follow too.
    /// </summary>
    public sealed class PlayerCombat : MonoBehaviour, IDamageInterceptor
    {
        public PlayerInputReader Input;
        public PlayerCharacter Character;
        public PlayerMotor Motor;
        public PlayerCaster Caster;
        public PlayerTargeting Targeting;

        [SerializeField] private float swingDelay = 0.12f;
        [SerializeField] private float comboResetSeconds = 0.9f;
        [SerializeField] private float parryWindow = 0.25f;
        [SerializeField] private float arrowSpeed = 45f;
        [SerializeField] private float throwSpeed = 22f;
        [SerializeField] private float unarmedAttack = 1f;

        private static readonly Collider[] Buffer = new Collider[32];

        /// <summary>Raised when an action starts, with its kind (drives the matching animation).</summary>
        public event Action<ActionKind> Acted;

        /// <summary>Holding the guard button does raise something: with both hands on a weapon, or none, there is no shield.</summary>
        public bool CanGuard => Character.Shield != null && Character.Shield.IsUsable;
        public bool Guarding => Input.GuardHeld && CanGuard && Motor.IsGrounded;
        /// <summary>A tap of the aim button is a sword attack; held this long with a bow, it draws the bow instead.</summary>
        private const float AimHoldSeconds = 0.22f;

        public bool Aiming => BowUsable && Input.BowAimHeld && _aimHeldSince >= 0f && Time.time - _aimHeldSince >= AimHoldSeconds;
        /// <summary>The blow button is down with a bow at hand: held a little longer, it draws the bow.</summary>
        internal bool DrawingBow => BowUsable && Input.BowAimHeld;
        private bool BowUsable => Character.Bow != null && Character.Bow.IsUsable;

        /// <summary>Seconds after a heavy attack starts at which each of its strikes lands (set by the world from the animator).</summary>
        public System.Func<float[]> HeavyHitTimes;
        /// <summary>How long the heavy attack animation runs, in seconds (set with <see cref="HeavyHitTimes"/>).</summary>
        public System.Func<float> HeavyDuration;
        /// <summary>Length of the animation just started by <see cref="Acted"/>: the next swing waits for it.</summary>
        public System.Func<float> ActionSeconds;
        /// <summary>Seconds after a kick starts at which its foot lands.</summary>
        public System.Func<float> KickHitTime;
        /// <summary>Weapon drawn: a few seconds after an attack, while guarding, or with a target locked.</summary>
        public bool InCombatStance => Time.time < _stanceUntil || Guarding || (Targeting != null && Targeting.Target != null);
        public int Combo { get; private set; }

        // ---------- Sword on the waist and the basic combo (bone-for-bone clips) ----------

        /// <summary>The hero's clips; with a draw clip the sword lives in the waist sheath and is drawn and put away for real.</summary>
        public CharacterRig Rig;
        /// <summary>Seconds into the draw clip when the hand pulls the hilt out of the sheath, and into the sheathe clip when it lets go.</summary>
        public System.Func<float> DrawGrabTime, SheatheReleaseTime;
        /// <summary>Seconds with the sword out and nothing happening before it goes back in the sheath by itself.</summary>
        [SerializeField] private float sheatheAfterSeconds = 6f;

        public enum SwordState { Sheathed, Drawing, Drawn, Sheathing }
        public enum ClipAction { None, Draw, Sheathe, Attack1, Attack2, Heavy }

        public SwordState Sword { get; private set; } = SwordState.Sheathed;
        /// <summary>The full-body clip combat is playing (the presenter shows it), when it started, and a count that changes with each start.</summary>
        public ClipAction CurrentClip { get; private set; }
        public float ClipStart { get; private set; }
        public int ClipSerial { get; private set; }
        public bool ClipRunning => CurrentClip != ClipAction.None && Time.time - ClipStart < _clipLength;
        /// <summary>True while the sword is visibly in the hand (from the grab of a draw to the release of a sheathe).</summary>
        public bool SwordInHand
        {
            get
            {
                switch (Sword)
                {
                    case SwordState.Drawn: return true;
                    case SwordState.Drawing: return Time.time - ClipStart >= (DrawGrabTime?.Invoke() ?? 0f);
                    case SwordState.Sheathing: return Time.time - ClipStart < (SheatheReleaseTime?.Invoke() ?? 0f);
                    default: return false;
                }
            }
        }

        /// <summary>The sword really goes in and out of the sheath (the rig has the draw and sheathe clips).</summary>
        public bool UsesSheath => Rig != null && Rig.DrawSword != null && Rig.SheatheSword != null;

        private float _clipLength;
        private bool _attackQueued, _heavyQueued, _comboQueued;
        private bool _evading, _strikeOnLanding, _heavyOnLanding;
        private float _lastCombat = -100f;

        private float _nextAttack;
        private float _lastSwing = -10f;
        /// <summary>Blows already thrown that have not landed yet.</summary>
        public int PendingHits => _pendingHits.Count;
        private readonly List<(float at, float multiplier, bool last, WeaponInstance with)> _pendingHits = new List<(float, float, bool, WeaponInstance)>();
        private float _kickUntil = -1f;
        private float _aimHeldSince = -1f;
        private float _parryUntil = -1f;
        private float _nextShot;
        private float _stanceUntil = -10f;

        /// <summary>On one foot: the hero stays where he is while a kick goes out and comes back.</summary>
        public bool Kicking => Time.time < _kickUntil && Motor.IsGrounded && !Motor.Dodging;

        /// <summary>A kick that something else took over (a rune, a fall in battle) no longer lands.</summary>
        public void DropKick()
        {
            if (Time.time >= _kickUntil) return;
            _kickUntil = -1f;
            _pendingHits.Clear();
        }

        private void Strike(float delay, float power, bool last) =>
            _pendingHits.Add((Time.time + delay, power, last, Usable(Character.Weapon)));

        /// <summary>Seconds between the blow of the right hand and the one of a second weapon behind it.</summary>
        private const float SecondBlowDelay = 0.1f;

        /// <summary>A blow of the blade in hand, followed by the second weapon when there is one.</summary>
        private void Cut(float delay, float power, bool last)
        {
            Strike(delay, power, last);
            var second = Usable(Character.SecondWeapon);
            if (second != null) _pendingHits.Add((Time.time + delay + SecondBlowDelay, power * DamageRules.SecondWeaponMultiplier, last, second));
        }

        private static WeaponInstance Usable(WeaponInstance weapon) => weapon != null && weapon.IsUsable ? weapon : null;

        private void Act(ActionKind kind)
        {
            if (kind != ActionKind.Shoot) _stanceUntil = Time.time + 4f;
            Acted?.Invoke(kind);
        }

        private void Update()
        {
            if (Character == null || Character.Health.IsDead) return;
            if (Time.time - _lastSwing > comboResetSeconds) Combo = 0;

            if (Guarding && Input.JumpPressed) _parryUntil = Time.time + parryWindow;

            if (Motor.Dodging && !_evading)
            {
                _evading = true;
                _strikeOnLanding = _heavyOnLanding = false;
                _comboQueued = _attackQueued = _heavyQueued = false;
                _kickUntil = -1f;
                _pendingHits.Clear();
                _nextAttack = Time.time;
                Combo = 0;
            }
            // A cancelled clip must not deliver its next strike from the new position.
            if (!Motor.IsGrounded && CurrentClip is ClipAction.Attack1 or ClipAction.Attack2 or ClipAction.Heavy)
                _pendingHits.Clear();
            for (var i = _pendingHits.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pendingHits[i].at) continue;
                var (_, power, last, with) = _pendingHits[i];
                _pendingHits.RemoveAt(i);
                // A blow belongs to what threw it: a sword picked up in the middle of a kick does not land it.
                if (with == Usable(Character.Weapon) || with != null && with == Usable(Character.SecondWeapon)) ResolveSwing(with, power, last);
            }

            UpdateSword();
            if (_evading && !Motor.Dodging)
            {
                _evading = false;
                var swing = _strikeOnLanding;
                var heavy = _heavyOnLanding;
                _strikeOnLanding = _heavyOnLanding = false;
                if (Motor.IsGrounded && !Guarding && !Aiming && (swing || heavy))
                {
                    if (heavy) HeavySwing();
                    else Swing();
                    return;
                }
            }
            if (Motor.Current == PlayerMotor.State.Climbing || Motor.Current == PlayerMotor.State.Swimming)
            {
                _aimHeldSince = -1f;
                return;
            }

            // Aim button: without a bow it attacks at once; with one, a tap attacks and holding it draws the bow.
            if (Input.AimPressed)
            {
                if (BowUsable) _aimHeldSince = Time.time;
                else if (!Guarding) TapSwing();
            }

            if (Input.AimReleased && _aimHeldSince >= 0f)
            {
                if (Time.time - _aimHeldSince < AimHoldSeconds && !Guarding) TapSwing();
                _aimHeldSince = -1f;
            }

            if (Aiming)
            {
                if (Input.ShootPressed) Shoot();
                return;
            }

            if (Input.ThrowPressed) Throw();
            else if (Input.HeavyPressed && !Guarding) HeavySwing();
            else if (Input.AttackPressed && !Guarding) Swing();
        }

        private void TapSwing()
        {
            if (Input.AimTapIsHeavy) HeavySwing();
            else Swing();
        }

        // ---------- Melee ----------

        private void Swing()
        {
            if (Motor.Dodging)
            {
                // One intent, expiring on touchdown or when the hop becomes a fall.
                if (Motor.Velocity.y < 0f) { _strikeOnLanding = true; _heavyOnLanding = false; }
                return;
            }
            var weapon = Character.Weapon;
            if (weapon != null && !weapon.IsUsable) weapon = null;
            if (weapon != null && UsesSheath)
            {
                _lastCombat = Time.time;
                // Sword in the sheath: draw it first; the swing follows the draw.
                if (Sword != SwordState.Drawn)
                {
                    _attackQueued = true;
                    if (Sword == SwordState.Sheathed && Motor.IsGrounded) StartDraw();
                    return;
                }

                if (weapon.Class == WeaponClass.OneHanded && Rig.BasicAttack1 != null && Rig.BasicAttack2 != null)
                {
                    BasicSwing();
                    return;
                }
            }

            if (Time.time < _nextAttack) return;
            var cls = weapon?.Class ?? WeaponClass.OneHanded;
            var cooldown = cls == WeaponClass.TwoHanded ? 0.7f : cls == WeaponClass.Spear ? 0.3f : 0.38f;
            if (Character.CounterActive) cooldown *= 0.3f; // Flurry Rush.
            _nextAttack = Time.time + cooldown;
            _lastSwing = Time.time;
            Combo++;
            // The last swing of a one-handed combo (double damage) is the captured sword kick.
            var last = Combo % (weapon?.Definition.ComboHits ?? 3) == 0;
            // It needs a foot on the ground, the room to stand up and the time to go out and back.
            var finisher = cls == WeaponClass.OneHanded && last && CanKick && !Character.CounterActive;
            // With both hands the whole captured combo plays, so every cut of it lands.
            var cuts = cls == WeaponClass.TwoHanded ? HeavyHitTimes?.Invoke() : null;
            if (cuts != null && cuts.Length > 0)
                for (var i = 0; i < cuts.Length; i++) Strike(cuts[i], 1f, i == cuts.Length - 1);
            else if (!finisher) Cut(swingDelay, 1f, last);
            if (finisher) Kick(weapon == null ? HeavyPower : 1f);
            else
                Act(cls == WeaponClass.TwoHanded ? ActionKind.SlashHeavy : cls == WeaponClass.Spear ? ActionKind.Thrust
                    : weapon == null ? ActionKind.Punch : ActionKind.SlashLight);
            // Let the animation end before the next one starts (a Flurry Rush may still cut the quick ones short).
            if (ActionSeconds != null && (!Character.CounterActive || cls == WeaponClass.TwoHanded))
                _nextAttack = Mathf.Max(_nextAttack, Time.time + ActionSeconds());
            FaceTarget();
        }

        /// <summary>
        /// Heavy attack: two stepping cuts with the whole body behind them (<see cref="CharacterRig.HeavyAttack"/>).
        /// Pressed during a basic swing it follows that swing. A body without the clip keeps the captured combo.
        /// </summary>
        private void HeavySwing()
        {
            if (Motor.Dodging)
            {
                if (Motor.Velocity.y < 0f) { _heavyOnLanding = true; _strikeOnLanding = false; }
                return;
            }
            var weapon = Character.Weapon;
            if (weapon != null && !weapon.IsUsable) weapon = null;
            if (weapon != null && UsesSheath)
            {
                _lastCombat = Time.time;
                if (Sword != SwordState.Drawn)
                {
                    _heavyQueued = true;
                    if (Sword == SwordState.Sheathed && Motor.IsGrounded) StartDraw();
                    return;
                }

                if (ClipRunning)
                {
                    _heavyQueued = CurrentClip is ClipAction.Attack1 or ClipAction.Attack2
                        || CurrentClip == ClipAction.Heavy && _pendingHits.Count == 0;
                    if (_heavyQueued) _comboQueued = false;
                    return;
                }
            }

            if (weapon == null)
            {
                HeavyKick();
                return;
            }

            if (Rig != null && Rig.HeavyAttack != null && weapon.Class != WeaponClass.Spear)
            {
                if (Motor.IsGrounded && !ClipRunning && Time.time >= _nextAttack) StartHeavy();
                return;
            }

            if (Time.time < _nextAttack) return;
            if (weapon != null && weapon.Class == WeaponClass.Spear) return; // no heavy with a spear yet
            var times = HeavyHitTimes?.Invoke();
            if (times == null || times.Length == 0) times = new[] { swingDelay + 0.3f };
            var duration = HeavyDuration?.Invoke() ?? times[times.Length - 1] + 0.3f;
            _nextAttack = Time.time + duration;
            _lastSwing = Time.time;
            Combo = 0;
            for (var i = 0; i < times.Length; i++) Cut(times[i], 1.2f, i == times.Length - 1);
            Act(ActionKind.SlashHeavy);
            FaceTarget();
        }

        private bool CanKick => Motor.IsGrounded && Motor.CrouchWeight < 0.1f;

        /// <summary>The captured kick: it lands when the foot gets there, not when a blade would, and plants the other one.</summary>
        private void Kick(float power)
        {
            Strike(KickHitTime?.Invoke() ?? swingDelay, power, true);
            Act(ActionKind.Kick);
            _kickUntil = Time.time + (ActionSeconds?.Invoke() ?? 1.3f) * 0.86f;
        }

        /// <summary>
        /// With nothing in the hand the heavy attack is the kick that ends the bare-handed combo, with its strength; crouched,
        /// where no leg can go out, a slow punch with the whole back behind it.
        /// </summary>
        private void HeavyKick()
        {
            if (Time.time < _nextAttack || !Motor.IsGrounded) return;
            _nextAttack = Time.time + 0.8f;
            _lastSwing = Time.time;
            Combo = 0;
            if (CanKick) Kick(HeavyPower);
            else
            {
                Strike(swingDelay, HeavyPower, true);
                Act(ActionKind.Punch);
            }

            if (ActionSeconds != null) _nextAttack = Mathf.Max(_nextAttack, Time.time + ActionSeconds());
            FaceTarget();
        }

        /// <summary>
        /// Right mouse button (tap) with a one-handed sword: the first swing of the basic combo; pressing again while a swing plays
        /// chains the next one when it ends (first, second, first...). Each strike of a clip lands at the moment its
        /// right hand moves fastest; the last strike of the second swing is the combo's finisher.
        /// </summary>
        private void BasicSwing()
        {
            if (!Motor.IsGrounded) return;
            if (CurrentClip is ClipAction.Attack1 or ClipAction.Attack2 or ClipAction.Heavy && ClipRunning)
            {
                _comboQueued = true;
                _heavyQueued = false;
                return;
            }

            if (ClipRunning) return;
            StartBasic(ClipAction.Attack1);
        }

        private void StartBasic(ClipAction step)
        {
            var clip = step == ClipAction.Attack1 ? Rig.BasicAttack1 : Rig.BasicAttack2;
            StartClip(step, clip.Duration);
            _comboQueued = false;
            _lastSwing = Time.time;
            _lastCombat = Time.time;
            _stanceUntil = Time.time + 4f;
            Combo = step == ClipAction.Attack1 ? 1 : 2;
            var strikes = clip.Strikes.Count > 0 ? clip.Strikes : new List<float> { clip.Duration * 0.4f };
            for (var i = 0; i < strikes.Count; i++)
                Cut(strikes[i], 1f, step == ClipAction.Attack2 && i == strikes.Count - 1);
            _nextAttack = Time.time + clip.Duration;
            FaceTarget();
        }

        /// <summary>Two full cuts in place of four quick ones: each carries the damage of nearly two.</summary>
        private const float HeavyPower = 2.1f;
        /// <summary>Share of the heavy attack after which the stick walks the hero out of its recovery.</summary>
        private const float HeavyRecovery = 0.92f;
        private float _walked;

        private void StartHeavy()
        {
            var clip = Rig.HeavyAttack;
            StartClip(ClipAction.Heavy, clip.Duration);
            _walked = 0f;
            _comboQueued = _heavyQueued = false;
            _lastSwing = _lastCombat = Time.time;
            _stanceUntil = Time.time + 4f;
            Combo = 0;
            for (var i = 0; i < clip.Strikes.Count; i++)
                Cut(clip.Strikes[i], HeavyPower, i == clip.Strikes.Count - 1);
            _nextAttack = Time.time + clip.Duration;
            FaceTarget();
        }

        /// <summary>What the heavy attack's steps covered since the last call; the motor walks it.</summary>
        public Vector3 RootStep()
        {
            if (CurrentClip != ClipAction.Heavy || Rig == null || Rig.HeavyAttack == null) return Vector3.zero;
            var now = Time.time - ClipStart;
            var step = Rig.HeavyAttack.Travel(now) - Rig.HeavyAttack.Travel(_walked);
            _walked = now;
            return step;
        }

        private void StartClip(ClipAction action, float length)
        {
            CurrentClip = action;
            ClipStart = Time.time;
            _clipLength = length;
            ClipSerial++;
        }

        private void StartDraw()
        {
            Sword = SwordState.Drawing;
            StartClip(ClipAction.Draw, Rig.DrawSword.Duration);
        }

        private void StartSheathe()
        {
            Sword = SwordState.Sheathing;
            _attackQueued = _heavyQueued = false;
            StartClip(ClipAction.Sheathe, Rig.SheatheSword.Duration);
        }

        /// <summary>
        /// The sword's way in and out of the sheath: a target locked draws it; the sheathe button or some quiet seconds
        /// standing put it back; each clip that ends hands over to what was waiting (a swing after a draw, the next
        /// swing of the combo).
        /// </summary>
        private void UpdateSword()
        {
            if (!UsesSheath)
            {
                Sword = InCombatStance ? SwordState.Drawn : SwordState.Sheathed;
                return;
            }

            var weapon = Character.Weapon;
            var hasSword = weapon != null && weapon.IsUsable;
            if (!hasSword && Sword != SwordState.Sheathed)
            {
                Sword = SwordState.Sheathed;
                CurrentClip = ClipAction.None;
                _attackQueued = _heavyQueued = _comboQueued = false;
            }

            var locked = Targeting != null && Targeting.Target != null;
            if (locked || Guarding) _lastCombat = Time.time;

            // Leaving the ground (a jump, a fall) cuts a clip short.
            if (CurrentClip != ClipAction.None && !Motor.IsGrounded) EndClip(true);
            // With another blow waiting, this one plays to its end.
            if (CurrentClip == ClipAction.Heavy && !_heavyQueued && !_comboQueued && Input.Move.sqrMagnitude > 0.1f
                && Time.time - ClipStart > _clipLength * HeavyRecovery)
            {
                _nextAttack = Time.time;
                EndClip(false);
            }
            if (CurrentClip != ClipAction.None && !ClipRunning) EndClip(false);

            if (CurrentClip != ClipAction.None || !hasSword || !Motor.IsGrounded) return;
            if (Sword == SwordState.Sheathed && (locked && !Input.Sprint && !DrawingBow || _attackQueued || _heavyQueued))
            {
                StartDraw();
                return;
            }

            if (Sword != SwordState.Drawn) return;
            var still = new Vector3(Motor.Velocity.x, 0f, Motor.Velocity.z).sqrMagnitude < 0.04f;
            if ((Input.SheathePressed && !locked && !Guarding)
                || (still && !locked && !Guarding && Time.time - _lastCombat > sheatheAfterSeconds))
                StartSheathe();
        }

        private void EndClip(bool cut)
        {
            var action = CurrentClip;
            var inHand = SwordInHand;
            CurrentClip = ClipAction.None;
            switch (action)
            {
                case ClipAction.Draw:
                    Sword = !cut || inHand ? SwordState.Drawn : SwordState.Sheathed;
                    var attack = _attackQueued;
                    var heavy = _heavyQueued;
                    _attackQueued = _heavyQueued = false;
                    if (Sword == SwordState.Drawn && Motor.IsGrounded)
                    {
                        if (attack) Swing();
                        else if (heavy) HeavySwing();
                    }

                    break;
                case ClipAction.Sheathe:
                    Sword = !cut || !inHand ? SwordState.Sheathed : SwordState.Drawn;
                    break;
                case ClipAction.Attack1:
                case ClipAction.Attack2:
                case ClipAction.Heavy:
                    var next = !cut && _comboQueued;
                    var blow = !cut && _heavyQueued;
                    _comboQueued = _heavyQueued = false;
                    if (blow) HeavySwing();
                    else if (next) StartBasic(action == ClipAction.Attack1 ? ClipAction.Attack2 : ClipAction.Attack1);
                    break;
            }
        }

        /// <summary>The chance comes only from gear; with none the dice stay untouched.</summary>
        private bool RollCritical()
        {
            var chance = Character.Stats.Get(StatId.CriticalChance);
            return chance > 0f && UnityEngine.Random.value * 100f < chance;
        }

        private void FaceTarget()
        {
            if (Targeting == null || !Targeting.Faced) return;
            var to = Targeting.Target.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
        }

        internal void ResolveSwing(WeaponInstance weapon, float power, bool lastOfCombo)
        {
            var cls = weapon?.Class ?? WeaponClass.OneHanded;
            var reach = cls == WeaponClass.Spear ? 2.8f : cls == WeaponClass.TwoHanded ? 2.2f : 1.7f;

            var center = transform.position + Vector3.up * 1f + transform.forward * reach * 0.55f;
            var count = Physics.OverlapSphereNonAlloc(center, reach * 0.7f, Buffer, Physics.AllLayers, QueryTriggerInteraction.Collide);
            World.Region.LooseProp.Swing(transform.position + Vector3.up * 1.05f, transform.forward, center, reach * 0.7f, weapon != null, power);
            var targets = new List<Health>();
            for (var i = 0; i < count; i++)
            {
                if (Buffer[i].transform.IsChildOf(transform)) continue;
                var health = Buffer[i].GetComponentInParent<Health>();
                if (health == null || health.IsDead || targets.Contains(health)) continue;
                targets.Add(health);
            }

            if (targets.Count == 0)
            {
                // Swinging at the world: wood and grass still react to the weapon's element later; for now nothing.
                return;
            }

            // One durability per swing that connected, whatever it hit.
            HitResult hit;
            if (weapon != null)
            {
                hit = weapon.Strike(power, Character.AttackPercent(true), lastOfCombo);
            }
            else
            {
                hit = new HitResult { Damage = DamageRules.Dealt((int)(unarmedAttack + Character.Stats.Get(StatId.UnarmedAttack)), power, Character.AttackPercent(false)) };
            }

            var element = weapon != null && Character.Stats.Get(StatId.BurningBlows) > 0f ? Element.Fire : Element.None;
            var fed = false;
            foreach (var target in targets)
            {
                var multiplier = 1f;
                var sneak = target.TryGetComponent<IAwareness>(out var awareness) && !awareness.IsAware;
                if (sneak) multiplier *= DamageRules.SneakMultiplier;
                if (target.IsFrozen) multiplier *= DamageRules.FrozenMultiplier;
                var lucky = RollCritical();
                if (lucky) multiplier *= DamageRules.CriticalMultiplier;
                var damage = Mathf.Max(1f, Mathf.Round(hit.Damage * multiplier));
                var before = target.Current + target.Temporary;
                target.TakeDamage(damage, element, direction: target.transform.position - transform.position);
                var dealt = before - (target.Current + target.Temporary);
                if (dealt > 0f)
                {
                    // Once per swing, however many it found.
                    if (!fed && Character.Health != null && target.TryGetComponent<EnemyBrain>(out _))
                    {
                        fed = true;
                        Character.Health.Heal(Character.Stats.Get(StatId.LifeOnHit));
                    }

                    ImpactResolver.NotifyDamaged(target, dealt, new ElementalImpact { Element = element, Position = center, Owner = gameObject }, sneak || lucky || hit.Critical);
                    if (target.TryGetComponent<IKnockbackReceiver>(out var receiver))
                    {
                        var dir = target.transform.position - transform.position;
                        dir.y = 0f;
                        receiver.Knockback(dir.normalized * (cls == WeaponClass.TwoHanded ? 7f : 3.5f) + Vector3.up * 1f);
                    }
                }
            }

            if (hit.Broke && weapon != null) Character.OnWeaponBroke(weapon);
        }

        // ---------- Throw ----------

        private void Throw()
        {
            var weapon = Character.Weapon;
            if (weapon == null || weapon.Unbreakable || !weapon.IsUsable) return;
            var hit = weapon.Throw(Character.AttackPercent(true));
            Character.RemoveWeapon(weapon);
            Act(ActionKind.Throw);

            var origin = transform.position + Vector3.up * 1.3f;
            var aim = Caster != null ? Caster.AimPoint(18f * weapon.ThrowRangeMultiplier) : origin + transform.forward * 18f;
            var direction = (aim - origin).normalized;
            var flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat, Vector3.up);

            var stats = new SkillStats
            {
                Element = Element.None, Shape = SkillShape.Projectile, Damage = hit.Damage, Radius = 0.7f,
                Speed = throwSpeed, Range = 18f * weapon.ThrowRangeMultiplier, Force = 4f, SneakMultiplier = DamageRules.SneakMultiplier
            };
            var projectile = Projectile.Launch(stats, origin + flat.normalized * 0.6f, direction, gameObject);
            projectile.Visual(Palette.WeaponColor(weapon.Class), new Vector3(0.15f, 0.15f, 0.9f));
            // A thrown weapon that hits nothing alive lands on the ground, slightly worn.
            projectile.Ended += (point, hitCreature) =>
            {
                if (hitCreature) return;
                var dropped = new WeaponInstance(weapon.Definition) { Modifier = weapon.Modifier, ModifierValue = weapon.ModifierValue, Traits = weapon.Traits };
                dropped.Wear(dropped.MaxDurability - Mathf.Max(1f, weapon.MaxDurability * 0.3f));
                WeaponPickup.Spawn(dropped, point + Vector3.up * 0.2f);
            };
        }

        // ---------- Bow ----------

        internal void Shoot()
        {
            var bow = Character.Bow;
            if (bow == null || !bow.IsUsable || Time.time < _nextShot) return;
            if (!Character.SpendArrow())
            {
                Character.AddLog("Sem flechas.");
                return;
            }

            _nextShot = Time.time + (bow.Modifier == WeaponModifier.QuickShot ? 0.25f : 0.5f);
            Act(ActionKind.Shoot);
            var origin = transform.position + Vector3.up * 1.4f;
            var aim = Caster != null ? Caster.AimPoint(60f, sighted: Motor.BowAiming && (Motor.CameraRig == null || Motor.CameraRig.OnTarget)) : origin + transform.forward * 60f;
            var direction = (aim - origin).normalized;
            var flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat, Vector3.up);

            var damage = DamageRules.Dealt(bow.Attack, RollCritical() ? DamageRules.CriticalMultiplier : 1f,
                Character.AttackPercent(true) + Character.Stats.Get(StatId.ArrowDamagePercent));
            var stats = new SkillStats
            {
                Element = Element.None, Shape = SkillShape.Projectile, Damage = damage, Radius = 0.5f,
                Speed = arrowSpeed, Range = 60f, Force = 1f, SneakMultiplier = DamageRules.SneakMultiplier
            };
            var arrows = bow.Projectiles + (int)Character.Stats.Get(StatId.ExtraArrows);
            for (var i = 0; i < arrows; i++)
            {
                var offset = arrows == 1 ? 0f : Mathf.Lerp(-6f, 6f, i / (float)(arrows - 1));
                var dir = Quaternion.AngleAxis(offset, Vector3.up) * direction;
                var arrow = Projectile.Launch(stats, origin + flat.normalized * 0.5f, dir, gameObject);
                HeroBow.Flight(arrow.transform);
            }

            // Bows wear one point per shot and break like any weapon.
            bow.Wear(1f);
            if (bow.IsBroken) Character.OnWeaponBroke(bow);
        }

        // ---------- Shield ----------

        /// <summary>
        /// A creature's hit arrives here first. With the shield up and the attacker in front, a perfect
        /// guard (jump pressed just before) deflects everything and stuns; a normal block absorbs up to
        /// the shield's guard value and costs durability.
        /// </summary>
        public bool TryIntercept(int attack, Vector3 from, out int through, out bool perfect)
        {
            through = attack;
            perfect = false;
            if (!Guarding) return false;
            var to = from - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, to.normalized) < 0.3f) return false;

            if (Time.time <= _parryUntil)
            {
                perfect = true;
                through = 0;
                _parryUntil = -1f;
                GameFeel.HitStop(0.08f);
                GameFeel.AddTrauma(0.15f);
                Character.AddLog("Defesa perfeita!");
                Act(ActionKind.Parry);
                GetComponent<CharacterAnimator>()?.Brace(-to, attack, true, 0);
                return true;
            }

            var shield = Character.Shield;
            through = shield.Block(attack, out var broke);
            GetComponent<CharacterAnimator>()?.Brace(-to, attack, false, through);
            GameFeel.AddTrauma(0.1f);
            if (broke) Character.OnWeaponBroke(shield);
            GiveBack(from, (attack - through) * Character.Stats.Get(StatId.BlockReturn) / 100f);
            return true;
        }

        /// <summary>Part of what the shield held goes back to the creature that struck, if it is close.</summary>
        private void GiveBack(Vector3 from, float damage)
        {
            if (damage < 1f || (from - transform.position).sqrMagnitude > 6f * 6f) return;
            EnemyBrain striker = null;
            var near = 2.5f * 2.5f;
            foreach (var enemy in EnemyBrain.Active)
            {
                if (enemy == null || enemy.Health.IsDead) continue;
                var gap = (enemy.transform.position - from).sqrMagnitude;
                if (gap >= near) continue;
                near = gap;
                striker = enemy;
            }

            if (striker == null) return;
            var life = striker.Health.Current;
            striker.Health.TakeDamage(damage, Element.None, direction: striker.transform.position - transform.position);
            ImpactResolver.NotifyDamaged(striker.Health, life - striker.Health.Current,
                new ElementalImpact { Element = Element.None, Position = striker.transform.position + Vector3.up, Owner = gameObject }, false);
        }
    }
}
