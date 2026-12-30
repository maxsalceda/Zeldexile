using UnityEngine;

namespace Zeldexile.Characters
{
    public enum Locomotion
    {
        Grounded,
        Airborne,
        Climbing,
        Gliding,
        Swimming
    }

    /// <summary>One-shot actions layered over the locomotion pose. Each reads differently at a glance.</summary>
    public enum ActionKind
    {
        None,
        /// <summary>One-handed swing; alternates sideways and overhead along the combo.</summary>
        SlashLight,
        /// <summary>Two-handed overhead chop with the whole body.</summary>
        SlashHeavy,
        /// <summary>Spear thrust from the hip.</summary>
        Thrust,
        Throw,
        Shoot,
        Hurt,
        Pickup,
        Parry,
        Land,
        ClimbJump,
        /// <summary>Combo finisher with a one-handed sword: the captured sword kick.</summary>
        Kick,
        /// <summary>Pulling up over a ledge at the top of a climb.</summary>
        Vault,
        /// <summary>Bare hands: a straight right, then a straight left, then the right again.</summary>
        Punch
    }

    /// <summary>What the animator needs to know about a moving body.</summary>
    public interface IAnimationSource
    {
        Locomotion Locomotion { get; }
        /// <summary>World-space velocity.</summary>
        Vector3 Velocity { get; }
        float MaxGroundSpeed { get; }
    }

    /// <summary>A source whose drawn body sits off its transform (a CharacterController's skin, an eased step).</summary>
    public interface IVisualOffset
    {
        float VisualOffsetY { get; }
    }

    /// <summary>
    /// Procedural poses for the skeleton of <see cref="CharacterRig"/>: walk/run cycle, jump, climb, glide, swim,
    /// held stances (shield up, bow drawn, kneeling) and one-shot actions (each weapon class swings its own
    /// way, throw, shoot, cast, flinch, pick up, parry, hard landing, climb jump).
    /// <para>
    /// Bone convention: +X swings a hanging limb backward, -X forward; +Y turns right; +Z tilts.
    /// Elbows bend with -X (forearm comes forward), knees with +X (shin goes back), ankles +X point the toes
    /// down, toes -X bend up, fingers -X close the hand, the jaw opens with +X.
    /// </para>
    /// <para>
    /// Derived motion, so every pose gets it for free: the spine and neck share the torso and head rotations
    /// between their two bones; the clavicles lift and reach with the arm; on the ground the feet stay flat
    /// (unless a pose frees them) and the hips drop until the lowest heel, toe or knee touches the ground;
    /// the satchel swings on a spring behind the motion.
    /// </para>
    /// </summary>
    public sealed partial class CharacterAnimator : MonoBehaviour
    {
        public CharacterRig Rig;
        public IAnimationSource Source;

        /// <summary>Dev menu: a captured clip played as is, looping, in place of the locomotion pose (null = off).</summary>
        public MotionClip PreviewClip { get; set; }
        /// <summary>Seconds into <see cref="PreviewClip"/>; it loops.</summary>
        public float PreviewTime { get; set; }

        [SerializeField] private float blend = 14f;
        [SerializeField] private float strideLength = 1.5f;

        /// <summary>Held stances, set every frame by the owner.</summary>
        public bool Guarding { get; set; }
        public bool Aiming { get; set; }
        public float AimPitch { get; set; }
        private float _draw, _release;
        public bool Tracking { get; set; }
        private bool FacingTarget => Tracking || Guarding || Aiming;
        private readonly DuelFootwork _duel = new DuelFootwork();
        public bool Kneeling { get; set; }
        internal bool Praying { get; set; }
        private bool _prayer;
        private float _rest;
        internal float KneeLoad => Mathf.SmoothStep(0f, 1f, (_rest - 0.45f) / 0.55f);
        /// <summary>Sword in hand: the right forearm stays raised so the blade never drags on the ground.</summary>
        public bool Armed { get; set; }
        /// <summary>Shield on the left forearm: at rest it hangs at the side, face out, as in the reference.</summary>
        public bool ShieldInHand { get; set; }
        private readonly SneakMotion _sneak = new();
        private static readonly int ExposureId = Shader.PropertyToID("_ZxExposure");
        private static readonly int FlashId = Shader.PropertyToID("_ZxFlash");
        private static readonly int BoltId = Shader.PropertyToID("_ZxBolt");
        private float _gustAge, _coverTime, _coverPause, _armLift;
        private float _thunderAge = 2f;
        private Vector3 _bolt;
        /// <summary>Weight of the free hand shading the eyes in driving rain.</summary>
        public float RainGuard { get; private set; }
        internal readonly GatherMotion Gathering = new();
        internal readonly ImpactMotion Impacts = new();
        private Combat.Health _health;
        private bool ActiveParry => CurrentAction == ActionKind.Parry && Impacts.Parrying;

        private void OnEnable()
        {
            if (TryGetComponent(out _health)) _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (_health != null) _health.Damaged -= OnDamaged;
            Impacts.Clear();
        }

        private void OnDamaged(Combat.Health victim, float damage, Domain.Element element) =>
            Impacts.Hit(this, victim.LastHitDirection, damage, element);

        internal void Brace(Vector3 direction, int attack, bool perfect, int through) =>
            Impacts.Block(this, direction, attack, perfect, through);
        internal Vector3? Hearth;
        internal bool WarmingHands => _sneak.Warmth > 0.75f;
        /// <summary>Low stance, shared with the controller while under cover.</summary>
        public bool Crouching { get; set; }
        /// <summary>A weapon in each hand.</summary>
        internal bool TwoBlades { get; set; }
        /// <summary>
        /// Feet on uneven ground: the hips drop to the lower foot's ground and the other leg bends to reach its own,
        /// with the soles tilted to the slope. Off for bodies that never leave flat ground.
        /// </summary>
        public bool AdaptFeet { get; set; }

        /// <summary>
        /// Left arm brought forward and across the chest. The forearm shield's face (the arm's -X side) then
        /// turns toward the threat, slightly to the left, covering the torso while the face stays visible
        /// (reference pose 3). LookRotation: the arm's local Z goes up, its local Y opposite to the arm.
        /// </summary>
        private static readonly Quaternion ShieldGuardArm =
            Quaternion.LookRotation(Vector3.up, -new Vector3(0.85f, -0.15f, 0.5f));

        /// <summary>Share of the torso rotation taken by the lower spine; the chest takes the rest.</summary>
        private const float LowerSpineShare = 0.45f;
        /// <summary>Share of the head rotation taken by the neck.</summary>
        private const float NeckShare = 0.4f;
        private const float Grip = -75f;
        private const float Relaxed = -18f;

        public ActionKind CurrentAction { get; private set; }
        public float ActionProgress => _actionDuration <= 0f ? 1f : Mathf.Clamp01((Time.time - _actionStart) / _actionDuration);
        public bool ActionPlaying => CurrentAction != ActionKind.None && ActionProgress < 1f;

        private readonly SwimMotion _swim = new();
        private readonly DodgeMotion _dodge = new();
        private readonly ClimbMotion _climb = new();
        private float _phase;
        private float _clipProgress;
        internal float GaitPhase => _clipProgress;
        internal Vector3 TargetL, TargetR;
        // The sprint brings the left foot forward just before 1/3 of the cycle.
        // Account for the procedural pose filter when matching the two gaits.
        public float StrideClock => _clipProgress;
        /// <summary>The share of the stride gone since the left foot landed: where a gait clip takes over.</summary>
        internal float SinceLanding => StepPhase(0f);
        /// <summary>Time into the captured standing loop; it keeps running while moving, so stopping resumes it.</summary>
        private float _idleTime;

        /// <summary>Seconds the captured standing loop has played (<see cref="CharacterRig.Idle"/>).</summary>
        public float IdleTime => _idleTime;
        internal Vector2 EyeLead { get; private set; }
        private float _groundSpeed, _speedChange;
        private float _balanceX;
        private float _rollWeight;
        private float _lastSupport = float.NaN;
        private float _pelvisY = float.NaN;
        private float _pelvisSpeed;
        // The supporting boot's own short step, once the other boot has landed after a stop.
        private const float CatchStart = 0.30f, CatchLength = 0.2f;
        private float _catchTime = 1f;
        private bool _catchReady, _catchLeft, _catchDriving;
        private Vector3 _catchFrom;
        private FootAnchor _plantL, _plantR;

        // Track the part of the sole which is actually bearing weight during the step.
        private struct FootAnchor
        {
            private Vector3 _point, _correction, _releaseVelocity;
            private bool _down;
            private int _contact;
            private Matrix4x4 _ankle, _toes;
            private bool _valid;

            private Transform _surface;
            private Matrix4x4 _surfaceInverse;

            public void FollowSurface(Transform surface)
            {
                if (_surface != null && _surface == surface)
                {
                    // The anchor AND the two poses used for heel-to-toe transfer
                    // must share the deck's coordinate system, even as it turns.
                    var motion = surface.localToWorldMatrix * _surfaceInverse;
                    _point = motion.MultiplyPoint3x4(_point);
                    _ankle = motion * _ankle;
                    _toes = motion * _toes;
                    _correction = motion.MultiplyVector(_correction);
                }
                _surface = surface;
                if (surface != null) _surfaceInverse = surface.worldToLocalMatrix;
            }

            public Vector3 Pivot(CharacterRig rig, Transform ankle, int sensor,
                Vector3 point, Vector3 shift, float load, float weight, float dt)
            {
                if (!_valid || weight <= 0f || sensor < 0) return shift;
                // The support rolls about the ball as the hips turn. The free
                // leg draws a short arc rather than crossing the body at once.
                var (bone, local) = rig.Contacts[sensor];
                var previous = (bone == ankle ? _ankle : _toes).MultiplyPoint3x4(local);
                Vector3 delta = previous - point;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.8f) return shift;
                float limit = Mathf.Lerp(4.2f, 0.09f, Mathf.SmoothStep(0f, 1f, load));
                var follow = Vector3.MoveTowards(delta, shift, dt * limit);
                follow = Vector3.ClampMagnitude(follow, 0.315f);
                shift = Vector3.Lerp(shift, follow, weight);
                _point = point + shift;
                _correction = shift;
                return shift;
            }

            private bool _loaded;

            // Blends, especially a turn after a sprint, can release the planned
            // anchor while the rendered boot is still carrying weight. Keep the
            // same piece of sole at rest until it actually leaves the ground.
            public Vector3 Retain(CharacterRig rig, Transform ankle, int sensor, Vector3 contact,
                Vector3 shift, Quaternion tilt, float clearance, float dt)
            {
                if (!_valid || !_loaded || sensor < 0 || clearance >= 0.035f) return shift;
                var (bone, local) = rig.Contacts[sensor];
                var previous = (bone == ankle ? _ankle : _toes).MultiplyPoint3x4(local);
                var next = ankle.position + tilt * (contact - ankle.position) + shift;
                var drift = Vector3.ProjectOnPlane(previous - next, Vector3.up);
                if (drift.sqrMagnitude > 0.16f) return shift;
                var retain = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.035f, 0.012f, clearance));
                var extra = Vector3.ClampMagnitude(drift, Mathf.Min(0.145f, dt * 4.5f)) * retain;
                // Keep the correction for the easing-out phase. Do not move
                // the physical capsule or push the free foot across the body.
                _correction = Vector3.ClampMagnitude(_correction + extra, 0.38f);
                _point += extra;
                return shift + extra;
            }

            public void ResetOffset()
            {
                _correction = _releaseVelocity = Vector3.zero;
            }

            public void Carry(Vector3 shift, Vector3 contact)
            {
                _correction = shift;
                _point = contact + shift;
            }

            public void Record(Transform ankle, Transform toes, bool loaded)
            {
                _loaded = loaded;
                _ankle = ankle.localToWorldMatrix;
                _toes = toes != null ? toes.localToWorldMatrix : _ankle;
                _valid = true;
            }

            public Vector3 Follow(CharacterRig rig, Transform ankle, Vector3 point, int contact, float load, float dt, float reach, bool rolling, bool easeOff, Vector3 arrive, float inertia, bool hold)
            {
                // The centre of pressure rolls from heel to midsole to the toe.
                // Carry the displacement across that change, not the old contact position.
                if (_down ? _contact != contact : load > 0.74f)
                {
                    _point = point + _correction + (_down ? Vector3.zero : arrive);
                    // When the heel lifts the new pressure point is still part
                    // of the previous pose. Start from where it actually was.
                    if (rolling && _down && _valid && contact >= 0)
                    {
                        var (bone, local) = rig.Contacts[contact];
                        var prev = (bone == ankle ? _ankle : _toes).MultiplyPoint3x4(local);
                        if (Mathf.Abs(prev.y - point.y) < 0.085f) _point = prev;
                    }
                    _down = true;
                    _contact = contact;
                }
                if (load < 0.29f || (point - _point).sqrMagnitude > (reach + 0.23f) * (reach + 0.23f)) _down = false;
                if (_down)
                {
                    var previous = _correction;
                    // During braking the available reach contracts faster than
                    // the boot can unload. Reduce an existing pin gradually.
                    if (hold) reach = Mathf.Max(reach, Mathf.Min(0.38f, _correction.magnitude + dt * 4.5f));
                    else if (easeOff) reach = Mathf.Max(reach, _correction.magnitude - dt * 0.42f);
                    _correction = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_point - point, Vector3.up), reach);
                    _point = point + _correction;
                    // At take-off the animated ankle can still be moving faster
                    // than the toe. Carry the correction velocity through release.
                    _releaseVelocity = dt > 0f
                        ? Vector3.ClampMagnitude((_correction - previous) / dt, 2f) * inertia : Vector3.zero;
                }
                // Ease out of the support constraint. Releasing the entire
                // offset at toe-off snaps the straight knee into flexion.
                else if (easeOff)
                    _correction = Vector3.SmoothDamp(_correction, Vector3.zero, ref _releaseVelocity, 0.072f, 5f, dt);
                else
                {
                    _releaseVelocity = Vector3.zero;
                    _correction *= Mathf.Exp(-26f * dt);
                }
                return _down ? _correction : _correction + arrive;
            }
        }
        private MotionClip _airClip;
        private (float takeoff, float apex, float landing) _airPhases;
        private bool _wasAirborne, _wasGliding, _mirrorJump;
        private float _flightTime, _arrivalSpeed, _recovery = 1f;
        private float _pivot;
        private bool _leavingPivot;
        private bool _pivotLeft;
        private bool _reversing;
        private float _lastYaw = float.NaN;
        private float _yawRate;
        private float _turnWeight;
        private float _crouchWeight;
        private float _stillTime;
        private float _walkTime;
        private float _lastSpeed;
        private MotionClip _oneShot;
        private float _oneShotStart;
        private float _oneShotEnd;
        private float _oneShotTime;
        private float _oneShotLength;
        /// <summary>Weight of the one-shot transition; a cancelled one fades out instead of popping.</summary>
        private float _oneShotFade = 1f;
        private bool _oneShotCancelled;
        /// <summary>Highest ground speed of the last moments, decaying: a stop clip is only for halting from a walk.</summary>
        private float _recentPeak;
        private float _settleTime = 1f;
        private Pose _brakePose;
        private float _settleBend;
        private float _easyStance;
        private bool _standRight;
        private float _opening = 1f;
        private bool _trailLeft;
        private float _actionStart = -10f;
        private float _actionDuration;
        /// <summary>Length in seconds of the action last played.</summary>
        public float ActionSeconds => _actionDuration;
        private int _actionIndex;
        private float _heldProgress = -1f;
        private float _freeHipsY = float.NaN;
        private float _groundWeight = 1f;
        private float _bagAngle;
        private float _bagVelocity;
        private float _lastHipsY = float.NaN;
        private float _lastHipsSpeed;
        private Vector2 _lean;
        private float _leanSpeed = float.NaN;
        private float _accel;
        private float _footLiftL, _footLiftR, _hipsDrop, _sag;
        private Vector2 _soleSlope; // degrees each sole points uphill
        private bool _feetAdapted, _walkPlanted, _walkBrake;
        private Quaternion _legL, _legR, _kneeL, _kneeR, _ankleL, _ankleR;
        private Vector3 _hipsLocal;
        private bool _leftPunch;
        private float _lastPunch = float.NegativeInfinity;

        /// <summary>Plays a one-shot action. Repeated slashes alternate their direction.</summary>
        public void Play(ActionKind kind, float duration = -1f)
        {
            if (kind == ActionKind.None) return;
            if (kind == CurrentAction && ActionPlaying && kind == ActionKind.SlashLight) _actionIndex++;
            else if (kind != CurrentAction) _actionIndex = 0;
            else _actionIndex++;
            if (kind == ActionKind.Punch)
            {
                // Each punch of a combo waits for the one before to end, so the fists alternate by the clock.
                _leftPunch = Time.time - _lastPunch < 1.2f && !_leftPunch;
                _lastPunch = Time.time;
            }

            CurrentAction = kind;
            _actionStart = Time.time;
            _actionDuration = duration > 0f ? duration : DefaultDuration(kind);
            // The heavy attack plays the whole captured combo, so it lasts as long as the clip needs.
            if (duration <= 0f && kind == ActionKind.SlashHeavy && HasCapturedSwings) _actionDuration = HeavyDuration();
            _heldProgress = -1f;
        }

        /// <summary>Previews and tests: freeze an action at a point of its curve (0..1).</summary>
        public void Hold(ActionKind kind, float progress)
        {
            CurrentAction = kind;
            _actionDuration = 1f;
            _heldProgress = Mathf.Clamp01(progress);
        }

        private static float DefaultDuration(ActionKind kind)
        {
            switch (kind)
            {
                case ActionKind.SlashLight: return 0.34f;
                case ActionKind.Punch: return 0.36f;
                case ActionKind.SlashHeavy: return 0.62f;
                case ActionKind.Thrust: return 0.3f;
                case ActionKind.Throw: return 0.42f;
                case ActionKind.Shoot: return 0.22f;
                case ActionKind.Hurt: return 0.32f;
                case ActionKind.Pickup: return 0.55f;
                case ActionKind.Parry: return 0.28f;
                case ActionKind.Land: return 0.35f;
                case ActionKind.ClimbJump: return Player.PlayerMotor.BoostDuration;
                case ActionKind.Kick: return 1.3f;
                case ActionKind.Vault: return Player.PlayerMotor.VaultDuration;
                default: return 0.3f;
            }
        }

        private void LateUpdate()
        {
            if (Rig == null || Source == null) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            var dt = Time.deltaTime;
            if (Rig.Direct != null && Rig.Direct.Driver != null) Rig.Direct.Driver.RestoreJointOffsets();
            Gathering.Restore();
            var climber = Source.Locomotion == Locomotion.Climbing && PreviewClip == null ? Source as Player.PlayerMotor : null;
            _climb.Restore(Rig, climber != null);
            RestoreFeet();
            var swimming = Source.Locomotion == Locomotion.Swimming;
            _swim.Restore(Rig, swimming);
            var swimWater = swimming ? (Source as Player.PlayerMotor)?.SwimWater : null;
            // The swimmer can feel the bottom before the controller leaves the
            // volume. Bring the feet under the hips and catch the first step.
            var shelf = swimWater == null ? 0f : Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(1.19f, 1.00f, swimWater.SurfaceY - transform.position.y));
            var yaw = transform.eulerAngles.y;
            var yawRate = float.IsNaN(_lastYaw) || dt <= 0f ? 0f : Mathf.DeltaAngle(_lastYaw, yaw) / dt;
            if (Source is Player.PlayerMotor carrier && dt > 0f) yawRate -= carrier.CarriedYaw / dt;
            _lastYaw = yaw;
            _yawRate = Mathf.Lerp(_yawRate, yawRate, 1f - Mathf.Exp(-8f * dt));
            var velocity = Source is Player.PlayerMotor walker ? walker.LocomotionVelocity : Source.Velocity;
            var horizontal = new Vector3(velocity.x, 0f, velocity.z);
            var speed = horizontal.magnitude;
            var run = Mathf.Clamp01(speed / Mathf.Max(0.1f, Source.MaxGroundSpeed));
            var grounded = Source.Locomotion == Locomotion.Grounded;
            _speedChange = Mathf.Abs(_groundSpeed - speed);
            _groundSpeed = grounded ? speed : 0f;
            ReadPath(horizontal, dt);
            var stance = Source as Player.PlayerMotor;
            if (!grounded || PreviewClip != null || Rig.KneeL == null || Rig.KneeR == null ||
                Rig.AnkleL == null || Rig.AnkleR == null) _crouchWeight = 0f;
            else if (stance != null && (stance.CrouchWeight > 0f || !Crouching))
                _crouchWeight = Mathf.SmoothStep(0f, 1f, stance.CrouchWeight);
            else _crouchWeight = Mathf.MoveTowards(_crouchWeight, Crouching ? 1f : 0f, dt * 4f);
            if (_crouchWeight <= 0f) _sneak.Reset();
            if (Rig.Direct != null)
            {
                Rig.Direct.LowStance = _crouchWeight;
                Rig.Direct.Impacts = Impacts;
                Rig.Direct.Gesture = RainGuard;
            }

            var airborne = Source.Locomotion == Locomotion.Airborne;
            var gliding = Source.Locomotion == Locomotion.Gliding;
            UpdateFlight(airborne, gliding, grounded, speed, velocity.y, dt);
            Rig.Wing?.Advance(gliding && PreviewClip == null, speed, _yawRate, dt, velocity.y);

            Pose pose;
            EyeLead = Vector2.zero;
            switch (Source.Locomotion)
            {
                case Locomotion.Airborne when stance != null && stance.Sliding: pose = Skid(stance); break;
                case Locomotion.Airborne: pose = _airClip != null ? CapturedAir(velocity.y) : Airborne(velocity.y); break;
                case Locomotion.Climbing:
                    pose = Rig.Climb != null ? CapturedClimb(velocity, dt) : Climbing(velocity, dt);
                    if (climber != null) _climb.Prepare(climber, Rig, ref pose, dt);
                    break;
                case Locomotion.Gliding:
                    pose = Gliding();
                    Rig.Wing?.Swing(ref pose);
                    break;
                case Locomotion.Swimming:
                    if (Source is Player.PlayerMotor diver)
                        _swim.Dive(diver.Diving, diver.Spent ? Vector3.zero : diver.Velocity, diver.DivePitch, diver.DiveSprinting, _yawRate, dt);
                    pose = _swim.Pose(speed, dt);
                    if (shelf > 0f)
                    {
                        var wade = Rig.Walk != null || Rig.Run != null ? CapturedGround(speed, dt) : Ground(speed, run, dt);
                        pose = Mix(pose, wade, shelf);
                    }
                    break;
                default: pose = Rig.Walk != null || Rig.Run != null ? CapturedGround(speed, dt) : Ground(speed, run, dt); break;
            }

            if (PreviewClip != null)
            {
                PreviewTime += dt;
                pose = PreviewClip.Sample(PreviewTime / PreviewClip.Duration);
            }

            if (!grounded) _settleTime = 1f;
            // Only the ground pose follows these shares. Off the ground they fade here, or a run that ended on a wall
            // would come back as a raised forearm on letting go. A running jump keeps them for its landing.
            if (!grounded && !(airborne && speed > 1.68f)) FollowArmShares(false, dt);
            if (grounded && !Kneeling)
            {
                if (Aiming) pose = Mix(pose, Aim(run), 1f);
                else if (Guarding) pose = Mix(pose, Guard(run), 1f);
            }

            var locomoting = grounded && !Kneeling && (!ActionPlaying || ActiveParry) && PreviewClip == null;
            if (locomoting && _recovery < 0.3f) AbsorbLanding(ref pose);
            var twist = locomoting && !FacingTarget && !Crouching && speed < 4.6f
                ? Mathf.InverseLerp(210f, 635f, Mathf.Abs(yawRate)) * Mathf.Sign(yawRate) : 0f;
            // Start turning the shoulders as the leading foot brakes, before
            // the heavier hips have picked up enough angular velocity.
            if (locomoting && !FacingTarget && !Crouching && Source is Player.PlayerMotor mover)
            {
                float lead = Mathf.InverseLerp(108f, 163f, Mathf.Abs(mover.TurnRequest))
                             * Mathf.InverseLerp(2.6f, 4.8f, speed);
                if (lead > Mathf.Abs(twist)) twist = Mathf.Sign(mover.TurnRequest) * lead;
            }
            if (Mathf.Abs(twist) > 0.05f && Mathf.Abs(_pivot) < 0.045f && Rig.AnkleL != null && Rig.AnkleR != null)
            {
                var span = Rig.AnkleL.position - Rig.AnkleR.position;
                // The front foot is already coming down when the trailing heel
                // is high. Use the shorter path to the new pivot.
                _pivotLeft = Vector3.Dot(span, transform.forward) - span.y * 1.6f > 0f;
                // Out of the hero's own stance neither foot leads: the inner one carries and the outer one goes round it.
                if (Rig.Direct != null && Rig.Direct.LeavesRest) Rig.Direct.RightLeads = _pivotLeft = twist < 0f;
            }
            float pivotBefore = Mathf.Abs(_pivot);
            _pivot = Mathf.Lerp(_pivot, twist, 1f - Mathf.Exp(-21f * dt));
            _leavingPivot = !_reversing && Mathf.Abs(_pivot) < pivotBefore;
            if (locomoting && !FacingTarget && Mathf.Abs(_pivot) > 0.01f) TurnStep(ref pose);
            _duel.Apply(Rig, ref pose, transform.InverseTransformDirection(horizontal),
                locomoting && FacingTarget, Guarding, Aiming, _crouchWeight, _sneak.Slope, _sneak.Rise, dt);
            var motor = PreviewClip == null ? Source as Player.PlayerMotor : null;
            if (motor != null && motor.Dodging && IsStrike(CurrentAction)) CurrentAction = ActionKind.None;
            _dodge.Apply(motor, Rig, ref pose, ShieldGuardArm, ShieldInHand, Armed, speed, dt);
            ApplyAction(ref pose);
            Gathering.Apply(this, ref pose, _crouchWeight, dt);
            Impacts.Apply(this, ref pose, grounded && !Kneeling, _crouchWeight);
            if (stance != null) WeatherPose(ref pose, grounded, speed, dt);
            var transfer = locomoting ? Mathf.InverseLerp(0.1f, 1.4f, speed) : 0f;
            _rollWeight = Mathf.Lerp(_rollWeight, transfer, 1f - Mathf.Exp(-11f * dt));
            // Transfer the centre of mass over the supporting leg, less at running speed.
            var lateral = Transfer(speed);
            var freeSway = Mathf.Lerp(lateral * _rollWeight + _bearSway * (1f - _rollWeight), _sneak.Sway, _crouchWeight);
            _balanceX = Mathf.Lerp(_balanceX, Mathf.Lerp(freeSway, _duel.Sway, _duel.Weight), 1f - Mathf.Exp(-19f * dt));
            RestPose(ref pose, speed, dt, grounded);
            ApplyPose(pose, grounded, dt);
            _draw = Mathf.MoveTowards(_draw, Aiming ? 1f : 0f, dt * 5f);
            _release = Mathf.MoveTowards(_release, 0f, dt * 4f);
            if (Aiming && !Kneeling && PreviewClip == null)
                BowPose.Draw(Rig, AimPitch, Mathf.SmoothStep(0f, 1f, _draw), _release);
            Lean(speed, grounded, dt);
            if (swimming && PreviewClip == null)
                _swim.Float(Rig, swimWater, 1f - shelf);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long solving = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            if (AdaptFeet) AdaptFeetToGround(grounded && _rest < 0.08f, dt);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long end = System.Diagnostics.Stopwatch.GetTimestamp();
            FeetMicroseconds = (end - solving) * 1e6 / System.Diagnostics.Stopwatch.Frequency;
            PoseMicroseconds = (end - started) * 1e6 / System.Diagnostics.Stopwatch.Frequency;
#endif
            Gathering.Reach(transform);
            if (climber != null) _climb.Attach(Rig, climber);
            Rig.Wing?.Fly(Rig, Aiming || ActionPlaying || climber != null || swimming ||
                Rig.Direct != null && Rig.Direct.Acting, speed, dt);
            Secondary(velocity, dt);

            if (Rig.Glider.gameObject.activeSelf != pose.ShowGlider) Rig.Glider.gameObject.SetActive(pose.ShowGlider);
        }

        /// <summary>Strikes cut through the smoothing: the pose follows the swing curve almost as authored.</summary>
        private static bool IsStrike(ActionKind kind) =>
            kind == ActionKind.SlashLight || kind == ActionKind.SlashHeavy || kind == ActionKind.Thrust || kind == ActionKind.Kick ||
            kind == ActionKind.Punch;

        private void ApplyPose(Pose pose, bool grounded, float dt)
        {
            var rate = IsStrike(CurrentAction) ? Mathf.Max(blend, 42f)
                : _wasAirborne || _recovery < 0.12f ? Mathf.Max(blend, 23f) : blend;
            rate = Mathf.Lerp(rate, Mathf.Max(rate, 22f), _crouchWeight);
            var k = 1f - Mathf.Exp(-rate * dt);
            Blend(Rig.Hips, N(pose.Hips), k);
            Split(Rig.Torso, Rig.Chest, N(pose.Torso), LowerSpineShare, k);
            Split(Rig.Neck, Rig.Head, N(pose.Head), NeckShare, k);
            Blend(Rig.Jaw, N(pose.Jaw), k);

            // Let the hands travel up to and away from the grips over several frames.
            var hands = Rig.Wing != null && Rig.Wing.HandRelease > 0f && !ActionPlaying
                ? Mathf.Lerp(k, 1f - Mathf.Exp(-6.8f * dt), Mathf.Min(1f, Rig.Wing.HandRelease * 1.85f)) : k;
            Arm(Rig.ClavicleL, Rig.ArmL, N(pose.ArmL), -1f, hands);
            Arm(Rig.ClavicleR, Rig.ArmR, N(pose.ArmR), 1f, hands);
            Blend(Rig.ElbowL, N(pose.ElbowL), hands);
            Blend(Rig.ElbowR, N(pose.ElbowR), hands);
            Blend(Rig.WristL, N(pose.WristL), hands);
            Blend(Rig.WristR, N(pose.WristR), hands);
            Blend(Rig.FingersL, N(pose.FingersL), k);
            Blend(Rig.FingersR, N(pose.FingersR), k);

            // The duel steps already interpolate their targets. A second slow filter would
            // shorten the stride and move a planted boot while the character circles.
            var footK = Mathf.Lerp(k, 1f - Mathf.Exp(-54f * dt), Mathf.Max(_duel.Weight, _crouchWeight));
            // Keep the shorter legs moving at the speed of the ground through mid-stance.
            var jog = Mathf.InverseLerp(2.6f, 4f, _groundSpeed) * _rollWeight;
            footK = Mathf.Max(footK, Mathf.Lerp(k, 1f - Mathf.Exp(-21f * dt), jog));
            var launch = Mathf.SmoothStep(0f, 1f, _opening / 0.094f) * (1f - Mathf.SmoothStep(0f, 1f, _opening / 0.25f));
            footK = Mathf.Lerp(footK, 1f - Mathf.Exp(-32f * dt), Mathf.Max(launch, Mathf.Abs(_pivot)));
            Blend(Rig.LegL, N(pose.LegL), footK);
            Blend(Rig.LegR, N(pose.LegR), footK);
            Blend(Rig.KneeL, N(pose.KneeL), footK);
            Blend(Rig.KneeR, N(pose.KneeR), footK);
            Blend(Rig.AnkleL, Foot(pose.Hips, pose.LegL, pose.KneeL, pose.AnkleL, grounded ? pose.FootFreeL : 1f), footK);
            Blend(Rig.AnkleR, Foot(pose.Hips, pose.LegR, pose.KneeR, pose.AnkleR, grounded ? pose.FootFreeR : 1f), footK);
            Blend(Rig.ToesL, N(pose.ToesL), footK);
            Blend(Rig.ToesR, N(pose.ToesR), footK);

            // Hips: free poses ease toward their authored height; on the ground the legs decide it.
            var freeY = Rig.HipsHeight + pose.HipsOffsetY;
            _freeHipsY = float.IsNaN(_freeHipsY) ? freeY : Mathf.Lerp(_freeHipsY, freeY, k);
            var z = Mathf.Lerp(Rig.Hips.localPosition.z, pose.HipsOffsetZ - Rig.HipAhead, k);
            var usesContacts = grounded && Rig.Contacts.Count > 0;
            _groundWeight = Mathf.MoveTowards(_groundWeight, usesContacts ? 1f : 0f, dt * (_recovery < 0.2f ? 24f : 6f));
            var y = _freeHipsY;
            if (_groundWeight > 0f && Rig.Contacts.Count > 0)
            {
                Rig.Hips.localPosition = new Vector3(0f, Rig.HipsHeight, z);
                var planted = Rig.HipsHeight - Rig.LowestContactHeight();
                // Smooth the cusp where the lowest sole switches. Preserve a brief flight
                // between running steps instead of pulling the hips down to the next heel.
                if (float.IsNaN(_lastSupport) || _recovery <= dt) _lastSupport = planted;
                _lastSupport = Mathf.Lerp(_lastSupport, planted, 1f - Mathf.Exp(-23f * dt));
                float flight = Mathf.InverseLerp(2f, 4f, _groundSpeed) * _rollWeight;
                var support = Mathf.Max(planted - 0.007f, Mathf.Min(_lastSupport, planted + 0.032f * flight));
                support += _duel.Weight * _duel.Flight;
                y = Mathf.Lerp(_freeHipsY, support, _groundWeight);
            }

            Rig.Hips.localPosition = new Vector3(_balanceX, y, z);
        }

        /// <summary>Satchel on a damped spring: it trails behind the run and bounces with the hips.</summary>
        private void Secondary(Vector3 velocity, float dt)
        {
            // The skinned satchel integrates the final hip and wrist motion after DirectLayer.
            if (Rig.Bag == null || dt <= 0f || Rig.Bag.parent != Rig.Torso) return;
            var local = transform.InverseTransformDirection(velocity);
            var hipsY = Rig.Hips.localPosition.y;
            var hipsSpeed = float.IsNaN(_lastHipsY) ? 0f : (hipsY - _lastHipsY) / dt;
            _bagVelocity -= (hipsSpeed - _lastHipsSpeed) * 90f;
            _lastHipsY = hipsY;
            _lastHipsSpeed = hipsSpeed;

            var target = Mathf.Clamp(local.z * 3f, -20f, 30f);
            _bagVelocity += (80f * (target - _bagAngle) - 9f * _bagVelocity) * dt;
            _bagAngle = Mathf.Clamp(_bagAngle + _bagVelocity * dt, -35f, 50f);
            Rig.Bag.localRotation = E(_bagAngle);
        }

        private Vector3 _rootPosition;
        private Quaternion _rootRotation;
        private bool _rootKnown;

        /// <summary>
        /// The whole body leans around the feet: into a curve (more the faster and tighter it is), forward when
        /// speeding up and back when braking. The visual offset of the source (controller skin, eased steps) moves it
        /// down onto the ground.
        /// </summary>
        private void Lean(float speed, bool grounded, float dt)
        {
            if (!_rootKnown)
            {
                _rootPosition = Rig.transform.localPosition;
                _rootRotation = Rig.transform.localRotation;
                _rootKnown = true;
            }

            if (dt > 0f)
            {
                var accel = float.IsNaN(_leanSpeed) ? 0f : (speed - _leanSpeed) / dt;
                _accel = Mathf.Lerp(_accel, accel, 1f - Mathf.Exp(-6f * dt));
            }

            _leanSpeed = speed;
            var roll = grounded ? Mathf.Clamp(-_yawRate * speed * 0.0125f, -12f, 12f) * (1f - _duel.Weight) : 0f;
            var pitch = grounded ? Mathf.Clamp(_accel * 0.3f, -5f, 6f) * (1f - _duel.Weight) : 0f;
            _lean = Vector2.Lerp(_lean, new Vector2(pitch, roll), 1f - Mathf.Exp(-8f * dt));
            var offset = Source is IVisualOffset visual ? visual.VisualOffsetY : 0f;
            Rig.transform.localPosition = _rootPosition + Vector3.up * offset;
            // The straight sprint carries its own forward lean, but needs lateral
            // balance on bends. Rotate the rig as a whole to preserve authored bones.
            var free = Rig.Direct != null ? 1f - Rig.Direct.Weight : 1f;
            var bank = Rig.Direct != null && Rig.Direct.Moving != null ? Mathf.Lerp(0.74f, 1f, free) : free;
            Rig.transform.localRotation = _rootRotation * Quaternion.Euler(_lean.x * free, 0f, _lean.y * bank);
        }

        /// <summary>Undoes last frame's foot adaptation, so the pose blends from the animated legs, not the bent ones.</summary>
        private void RestoreFeet()
        {
            if (!_feetAdapted) return;
            _feetAdapted = false;
            // On a walking stop the rendered joints are the start of the
            // brake pose. Their ankle positions already include the last pin.
            if (_walkPlanted && Source is Player.PlayerMotor runner && runner.RequestedGroundSpeed < 0.1f
                && Source.Locomotion == Locomotion.Grounded && !Crouching && !ActionPlaying && !FacingTarget)
            {
                _plantL.ResetOffset();
                _plantR.ResetOffset();
                return;
            }
            _walkPlanted = false;
            Rig.Hips.localPosition = _hipsLocal;
            Rig.LegL.localRotation = _legL;
            Rig.LegR.localRotation = _legR;
            Rig.KneeL.localRotation = _kneeL;
            Rig.KneeR.localRotation = _kneeR;
            Rig.AnkleL.localRotation = _ankleL;
            Rig.AnkleR.localRotation = _ankleR;
            if (Rig.ToesL != null) Rig.ToesL.localRotation = _toeL;
            if (Rig.ToesR != null) Rig.ToesR.localRotation = _toeR;
        }

        /// <summary>
        /// Feet on the real ground: each sole is probed straight down; the hips drop to the lower foot's ground and the
        /// other leg bends to lift its foot onto its own, the planted soles tilting with the slope. Smoothed, so the
        /// faceted terrain never makes the legs twitch.
        /// </summary>
        private void AdaptFeetToGround(bool on, float dt)
        {
            if (Rig.LegL == null || Rig.LegR == null || Rig.KneeL == null || Rig.KneeR == null || Rig.AnkleL == null || Rig.AnkleR == null)
                return;
            _hipsLocal = Rig.Hips.localPosition;
            _legL = Rig.LegL.localRotation;
            _legR = Rig.LegR.localRotation;
            _kneeL = Rig.KneeL.localRotation;
            _kneeR = Rig.KneeR.localRotation;
            _ankleL = Rig.AnkleL.localRotation;
            _ankleR = Rig.AnkleR.localRotation;
            _feetAdapted = true;
            if (Rig.ToesL != null) _toeL = Rig.ToesL.localRotation;
            if (Rig.ToesR != null) _toeR = Rig.ToesR.localRotation;

            var plane = Rig.transform.TransformPoint(new Vector3(0f, Rig.GroundY, 0f)).y;
            // Speed crosses the walk band during a fast stop. Wait until the
            // stride itself has shortened before assuming walking support.
            bool freeStride = on && Rig.Walk != null && Rig.ToesL != null && Rig.ToesR != null
                && !FacingTarget && !Crouching && _crouchWeight < 0.01f && !Kneeling && PreviewClip == null && !ActionPlaying
                && _settleTime >= 0.33f && Gathering.Drop <= 0f && (Rig.Direct == null || Rig.Direct.Weight < 0.1f || Rig.Direct.Moving != null);
            float strideWeight = freeStride ? Mathf.SmoothStep(0f, 1f, _cruise)
                * Mathf.InverseLerp(0.44f, 0.02f, Mathf.Abs(_pivot))
                * Mathf.SmoothStep(0f, 1f, (_recovery - 0.56f) / 0.21f) : 0f;
            float walkPath = strideWeight * Mathf.InverseLerp(2.30f, 1.71f, _groundSpeed)
                * Mathf.InverseLerp(1.97f, 1.74f, _strideMetres)
                * Mathf.InverseLerp(0.20f, 0.58f, _groundSpeed);
            float jogPath = strideWeight * Mathf.SmoothStep(0f, 1f, (_groundSpeed - 2.85f) / 1.05f);
            if (jogPath > 0f)
            {
                JogBoot(Rig.AnkleL, Rig.ToesL, -1f, jogPath);
                JogBoot(Rig.AnkleR, Rig.ToesR, 1f, jogPath);
            }
            _walkPlanted = walkPath > 0.90f && _walkTime > 0.15f;
            var leftPath = PlaceBoot(Rig.AnkleL, Rig.ToesL, -1f, walkPath);
            var rightPath = PlaceBoot(Rig.AnkleR, Rig.ToesR, 1f, walkPath);
            var groundL = Probe(Rig.AnkleL, Rig.ToesL, plane, out var normalL, out var soleL, out var pointL, out var sensorL, out var deckL);
            var groundR = Probe(Rig.AnkleR, Rig.ToesR, plane, out var normalR, out var soleR, out var pointR, out var sensorR, out var deckR);
            _plantL.FollowSurface(deckL);
            _plantR.FollowSurface(deckR);
            var settling = _easyStance > 0.98f && _groundSpeed < 0.15f && !FacingTarget && !Crouching;
            // While a gait clip is blending in most of the visible leg is
            // still procedural. Keep its current support until the clip owns it.
            var direct = Rig.Direct;
            bool blendingRun = direct != null && direct.Moving != null;
            var planting = on && (!ActionPlaying || ActiveParry) && PreviewClip == null
                && (settling || _groundSpeed > 0.1f || Mathf.Abs(_pivot) > 0.12f || _crouchWeight > 0.025f || Gathering.Drop > 0.01f)
                && (direct == null || direct.Weight < (blendingRun ? 0.59f : direct.LeavesRest ? 1f : 0.10f));
            float reach = Mathf.Lerp(0.118f, 0.115f, Mathf.InverseLerp(1.7f, 3.9f, _groundSpeed));
            reach = Mathf.Lerp(reach, 0.246f, Mathf.Abs(_pivot));
            if (settling || _settleTime < 0.33f) reach = Mathf.Max(reach, 0.213f);
            var loadL = Mathf.Lerp(Mathf.Lerp(soleL, _sneak.LoadLeft, _crouchWeight), _duel.LoadLeft, _duel.Weight);
            var loadR = Mathf.Lerp(Mathf.Lerp(soleR, _sneak.LoadRight, _crouchWeight), _duel.LoadRight, _duel.Weight);
            float liftL = 0f, liftR = 0f, heelL = 0f, heelR = 0f;
            var rolling = planting && !FacingTarget && !Crouching && _crouchWeight < 0.01f && _recovery >= 0.3f
                && Gathering.Drop <= 0f && !ActionPlaying && Rig.Walk != null && !Kneeling;
            if (rolling)
            {
                // The leading leg reaches the ground after the pose filter.
                float walk = Mathf.InverseLerp(0.14f, 0.50f, _groundSpeed) * Mathf.InverseLerp(2.5f, 1.8f, _groundSpeed);
                float left = SwingArc(_clipProgress) * walk;
                float right = SwingArc(Mathf.Repeat(_clipProgress + 0.5f, 1f)) * walk;
                var launch = 1f - Mathf.SmoothStep(0f, 1f, (_opening - 0.09f) / 0.12f);
                reach = Mathf.Lerp(reach, 0.231f, Mathf.Max(launch, walk));
                var takeoff = Mathf.SmoothStep(0f, 1f, (_opening + dt) / Mathf.Lerp(0.085f, 0.128f, walk));
                left = Mathf.Lerp(left, _standRight ? takeoff : 0f, launch);
                right = Mathf.Lerp(right, _standRight ? 0f : takeoff, launch);
                var pivot = Mathf.SmoothStep(0f, 1f, Mathf.Abs(_pivot) * 1.65f);
                left = Mathf.Lerp(left, _pivotLeft ? 0f : 1f, pivot);
                right = Mathf.Lerp(right, _pivotLeft ? 1f : 0f, pivot);
                if (_settleTime < 0.33f)
                {
                    var swing = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(_walkBrake ? 0.016f : 0.04f, 0.30f, _settleTime));
                    swing *= Mathf.SmoothStep(0f, 1f, 1.35f * swing);
                    left = _trailLeft ? swing : 0f;
                    right = _trailLeft ? 0f : swing;
                }
                // Give the free boot extra clearance on launch, braking and turns.
                // A low swing over a steady stride should not drag during a pivot.
                float manoeuvre = _settleTime < 0.33f ? 1f : Mathf.Max(launch, pivot);
                float height = Mathf.Lerp(0.05f, 0.061f, Mathf.InverseLerp(0.32f, 1.52f, _groundSpeed));
                height = Mathf.Lerp(height, _walkBrake && _settleTime < 0.33f ? 0.063f : 0.093f - 0.026f * walk * launch, manoeuvre);
                float gapL = pointL.y - plane, gapR = pointR.y - plane;
                float pin = _walkBrake && _settleTime < 0.33f
                    ? Mathf.SmoothStep(0f, 1f, _settleTime / 0.115f)
                    : settling ? Mathf.SmoothStep(0f, 1f, _settleTime / 0.122f) : 0f;
                liftL = Clearance(gapL, left * height, Mathf.Max(pin, right));
                liftR = Clearance(gapR, right * height, Mathf.Max(pin, left));
                // The free heel has to come down as the rear foot unloads.
                // Otherwise the two boots trade support through a brief drop.
                if (walk > 0f && _settleTime >= 0.33f)
                {
                    float roll = walk * 0.46f * (1f - Mathf.Max(launch, pivot));
                    float Land(float p)
                    {
                        p = Mathf.Repeat(p, 1f);
                        return roll * Mathf.SmoothStep(0f, 1f, (p - 0.091f) / 0.095f)
                             * Mathf.SmoothStep(0f, 1f, (0.335f - p) / 0.105f);
                    }
                    heelL = Land(_clipProgress) * Mathf.Max(0f, gapL + liftL);
                    heelR = Land(_clipProgress + 0.5f) * Mathf.Max(0f, gapR + liftR);
                }
                loadL = Mathf.Clamp01(1f - (gapL + liftL - heelL) / 0.08f);
                loadR = Mathf.Clamp01(1f - (gapR + liftR - heelR) / 0.08f);
                if (left > 0.56f) loadL = 0f;
                if (right > 0.56f) loadR = 0f;
            }
            bool uneven = Mathf.Abs(_grade) + Mathf.Abs(_camber) > 0.025f ||
                Mathf.Abs(groundL) > 0.012f || Mathf.Abs(groundR) > 0.012f;
            _terrainHold = uneven ? 0.22f : Mathf.Max(0f, _terrainHold - dt);
            bool stable = rolling && _settleTime >= 0.33f && (_speedChange < 1.8f * dt || _terrainHold > 0f)
                && Mathf.Abs(_yawRate) < 35f && Mathf.Abs(_pivot) < 0.05f;
            _balancedTime = stable ? _balancedTime + dt : 0f;
            float steady = stable
                ? Mathf.SmoothStep(0f, 1f, (_balancedTime - 0.11f) / 0.22f)
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(_pivot) * 4f))
                    * Mathf.InverseLerp(0.12f, 0.54f, _groundSpeed) * Mathf.InverseLerp(5f, 4.1f, _groundSpeed) : 0f;
            _cruise = Mathf.MoveTowards(_cruise, steady, dt * 9f);
            float guide = rolling && _settleTime >= 0.33f ? _cruise : 0f;
            var targetL = SwingHeight(0f, pointL.y - plane, jogPath);
            var targetR = SwingHeight(0.5f, pointR.y - plane, jogPath);
            targetL = Mathf.Lerp(targetL, leftPath.Clearance, walkPath);
            targetR = Mathf.Lerp(targetR, rightPath.Clearance, walkPath);
            if (guide > 0f)
            {
                // Grab only during weight acceptance. Release as the trailing
                // toe rises so that the swinging leg can recover its full arc.
                float Load(float h) => 1f - Mathf.SmoothStep(0f, 1f, (h - 0.012f) / 0.005f);
                loadL = Mathf.Lerp(loadL, Load(targetL), guide);
                loadR = Mathf.Lerp(loadR, Load(targetR), guide);
                // During a fast stop the rear leg still carries the body
                // while the leading ankle approaches the ground.
                bool decelerating = _speedChange > 6f * dt && _groundSpeed < _recentPeak - 0.1f;
                reach = Mathf.Lerp(reach, decelerating ? 0.36f : 0.285f, guide);
            }
            bool easeOff = rolling && _groundSpeed < 4.5f && (_settleTime >= 0.33f || _walkBrake)
                // Driving out of a turn the body leaves its support behind. Let that
                // boot trail off the ground instead of snapping back under the hips.
                && (Mathf.Abs(_pivot) < 0.1f || _leavingPivot);
            // After a stop from a run the support is still well behind the body.
            // Hold it there until the other boot has come down.
            bool holding = rolling && !_walkBrake && _settleTime < CatchStart;
            var shiftL = _plantL.Follow(Rig, Rig.AnkleL, pointL, sensorL, planting ? loadL : 0f, dt, reach, rolling, easeOff, Approach(0f, guide, pointL, jogPath), guide * Pace, holding && !_trailLeft);
            var shiftR = _plantR.Follow(Rig, Rig.AnkleR, pointR, sensorR, planting ? loadR : 0f, dt, reach, rolling, easeOff, Approach(0.5f, guide, pointR, jogPath), guide * Pace, holding && _trailLeft);

            if (rolling && Mathf.Abs(_pivot) > 0.045f)
            {
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.045f, 0.39f, Mathf.Abs(_pivot)));
                // The supporting boot is rolling from heel to ball. Its sole
                // can be momentarily high without losing the rotational anchor.
                float pressure = 0.92f * w * Mathf.InverseLerp(4.3f, 1.4f, _groundSpeed);
                if (_pivotLeft) loadL = Mathf.Max(loadL, pressure);
                else loadR = Mathf.Max(loadR, pressure);
                shiftL = _plantL.Pivot(Rig, Rig.AnkleL, sensorL, pointL, shiftL, loadL, w, dt);
                shiftR = _plantR.Pivot(Rig, Rig.AnkleR, sensorR, pointR, shiftR, loadR, w, dt);
                // The free leg follows its swing instead of inheriting the
                // previous frame's lateral displacement as a second anchor.
                // Release the lateral constraint only. Keep the forward lag
                // so a trailing boot cannot snap up to the knee on turn-in.
                var across = transform.right;
                var free = _pivotLeft ? shiftR : shiftL;
                var release = across * (Vector3.Dot(free, across) * (1f - Mathf.Exp(-37f * dt)) * w);
                if (_pivotLeft) shiftR -= release;
                else shiftL -= release;
            }

            var tiltL = on ? FootTilt(normalL, soleL) : Quaternion.identity;
            var tiltR = on ? FootTilt(normalR, soleR) : Quaternion.identity;
            _soleSlope = new Vector2(Rise(tiltL), Rise(tiltR));
            _footLiftL = FollowSlope(Rig.AnkleL, pointL, normalL, shiftL, tiltL, on ? groundL : 0f, _footLiftL, dt);
            _footLiftR = FollowSlope(Rig.AnkleR, pointR, normalR, shiftR, tiltR, on ? groundR : 0f, _footLiftR, dt);
            float heightL = _footLiftL + liftL;
            float heightR = _footLiftR + liftR;
            // Transfer the planted foot before allowing the free foot to
            // converge on its new path. A turn can finish in mid-stance.
            shiftL = Vector3.Lerp(shiftL, leftPath.Shift, walkPath);
            shiftR = Vector3.Lerp(shiftR, rightPath.Shift, walkPath);
            // On a slope the guide can stay fully active through a hard stop.
            // Keep the actual support while the capsule slows under the torso.
            bool transfer = guide < 1f || _speedChange > 6f * dt || (walkPath > 0f && _terrainHold > 0f);
            if (rolling && (_groundSpeed > 0.08f || holding) && transfer)
            {
                float left = Mathf.Lerp(pointL.y - plane + liftL - heelL, targetL, guide);
                float right = Mathf.Lerp(pointR.y - plane + liftR - heelR, targetR, guide);
                float settlingDrop = Mathf.Clamp(Mathf.Min(left, right), 0f, 0.048f)
                    * Mathf.InverseLerp(2.3f, 1.8f, _groundSpeed) * (1f - Mathf.Abs(_pivot)) * (1f - guide);
                shiftL = _plantL.Retain(Rig, Rig.AnkleL, sensorL, pointL, shiftL, tiltL, left - settlingDrop, dt);
                shiftR = _plantR.Retain(Rig, Rig.AnkleR, sensorR, pointR, shiftR, tiltR, right - settlingDrop, dt);
            }
            CatchUp(rolling, holding, pointL, pointR, ref shiftL, ref shiftR, ref heightL, ref heightR, dt);
            if (walkPath > 0f)
            {
                _plantL.Carry(shiftL, pointL);
                _plantR.Carry(shiftR, pointR);
            }
            if (rolling && Mathf.Abs(_pivot) > 0.045f)
            {
                // Give the free leg the outside arc after retaining the pivot.
                var across = transform.right;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.045f, 0.39f, Mathf.Abs(_pivot)));
                float span = Vector3.Dot(Rig.AnkleR.position + shiftR - Rig.AnkleL.position - shiftL, across);
                var arc = across * (w * Mathf.Clamp(0.075f - span, 0f, 0.237f));
                if (_pivotLeft) shiftR += arc;
                else shiftL -= arc;
            }
            _hipsDrop = Mathf.Min(0f, Mathf.Min(heightL, heightR)) - Gathering.Drop - Impacts.Drop;
            heightL -= heelL;
            heightR -= heelR;
            if (guide > 0f)
            {
                float footL = SoleFloor(Rig.AnkleL, Rig.ToesL, tiltL, shiftL, plane, heightL, targetL);
                float footR = SoleFloor(Rig.AnkleR, Rig.ToesR, tiltR, shiftR, plane, heightR, targetR);
                heightL = Mathf.Lerp(heightL, footL, guide);
                heightR = Mathf.Lerp(heightR, footR, guide);
                _hipsDrop = Mathf.Lerp(_hipsDrop, Mathf.Min(0f, Mathf.Min(_footLiftL, _footLiftR)), guide);
            }
            // At rest the right kneepad takes the weight. Settle that knee
            // onto the slope, keeping the leading boot at its original height.
            float kneel = KneeLoad;
            if (kneel > 0f && Physics.Raycast(Rig.KneeR.position + Vector3.up * 0.25f,
                    Vector3.down, out var seat, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                float settle = Mathf.Clamp(seat.point.y + 0.060f - Rig.KneeR.position.y, -0.068f, 0f);
                float drop = settle * kneel;
                _hipsDrop += drop;
                heightR += drop;
                heightL += kneel * Mathf.Clamp(groundL, -0.06f, 0.06f);
            }
            // A boot rolling onto its toe can push the pelvis above its
            // standing height just before contact. Start flexing the leg
            // on the way down, while the ankle targets are still pinned.
            if (rolling && _groundSpeed < 2.3f && _settleTime >= 0.33f)
            {
                float stride = Mathf.InverseLerp(0.6f, 1.55f, _groundSpeed)
                             * Mathf.InverseLerp(2.3f, 1.8f, _groundSpeed)
                             * (1f - Mathf.Abs(_pivot));
                float landing = 0.5f + 0.5f * Mathf.Cos((_clipProgress - 0.20f) * 4f * Mathf.PI);
                float ceiling = Rig.HipsHeight - 0.0095f - landing * 0.016f;
                _hipsDrop -= Mathf.Max(0f, Rig.Hips.localPosition.y - ceiling) * stride;
            }
            bool braking = rolling && _walkBrake && (_settleTime < 0.33f || settling);
            // Allow near-extension during ordinary support, including small
            // variations in ground level. Keep a bend in reserve on steep slopes.
            float slope = Mathf.Sqrt(_grade * _grade + _camber * _camber);
            float incline = Mathf.SmoothStep(0f, 1f, (slope - 0.075f) / 0.14f);
            float marginWalk = Mathf.Lerp(0.002f, Mathf.Lerp(0.0008f, 0.005f, incline), walkPath);
            float reserve = Mathf.Lerp(0.005f, marginWalk, guide * (1f - Pace));
            if (guide > 0f || braking)
            {
                float support = Mathf.Min(0f, Mathf.Min(_footLiftL, _footLiftR));
                float height = braking ? _hipsDrop
                    : Mathf.Lerp(PelvicHeight(jogPath), WalkHeight(), walkPath) - Rig.Hips.localPosition.y + support;
                if (walkPath > 0f && !braking)
                    height = WalkSupport(height, walkPath, incline, heightL, shiftL, heightR, shiftR);
                if (_terrainHold > 0f || braking)
                {
                    // Lower the pelvis enough to reach a descending tread, or a
                    // planted heel in front of the body while braking.
                    float margin = braking ? 0.009f : Mathf.Lerp(0.005f, reserve, walkPath);
                    float Possible(Transform hip, Transform knee, Transform ankle, float dy, Vector3 dx, float gap)
                    {
                        var span = ankle.position + dx - hip.position;
                        var length = Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, ankle.position) - margin;
                        var vertical = Mathf.Sqrt(Mathf.Max(0f, length * length - span.x * span.x - span.z * span.z));
                        return Mathf.Lerp(height, Mathf.Max(-0.25f, dy + span.y + vertical), Mathf.InverseLerp(0.06f, 0.01f, gap));
                    }
                    height = Mathf.Min(height, Possible(Rig.LegL, Rig.KneeL, Rig.AnkleL, heightL, shiftL, braking ? 0f : targetL));
                    height = Mathf.Min(height, Possible(Rig.LegR, Rig.KneeR, Rig.AnkleR, heightR, shiftR, braking ? 0f : targetR));
                }
                _hipsDrop = braking ? height : Mathf.Lerp(_hipsDrop, height, guide);
            }
            // Through a rapid change of pace the lowest foot can change twice
            // in a few frames. Keep the vertical inertia of the trunk while
            // solving both ankles against the same world-space targets.
            float heightNow = Rig.Hips.localPosition.y;
            if (rolling && !float.IsNaN(_pelvisY) && dt > 0f)
            {
                float rate = _terrainHold > 0f ? 2.6f : braking ? 0.36f : 1.65f;
                float goal = heightNow + _hipsDrop;
                if (holding)
                {
                    // The held leg trails the body. Standing up before it can
                    // step would lift its sole and break the hold.
                    var hip = _catchLeft ? Rig.LegL : Rig.LegR;
                    var knee = _catchLeft ? Rig.KneeL : Rig.KneeR;
                    var ankle = _catchLeft ? Rig.AnkleL : Rig.AnkleR;
                    var span = ankle.position + (_catchLeft ? shiftL : shiftR) - hip.position;
                    float length = Vector3.Distance(hip.position, knee.position)
                        + Vector3.Distance(knee.position, ankle.position) - 0.009f;
                    float vertical = Mathf.Sqrt(Mathf.Max(0f, length * length - span.x * span.x - span.z * span.z));
                    float limit = (_catchLeft ? heightL : heightR) + span.y + vertical;
                    goal = Mathf.Min(goal, heightNow + Mathf.Max(-0.12f, limit));
                }
                float next = Mathf.MoveTowards(_pelvisY, goal, dt * rate);
                // Coming out of a stop the stride hands the pelvis over several
                // centimetres below standing height. A speed limit alone covers
                // that in one or two frames. Rise on a damped spring that carries
                // the speed of the trunk; the bent legs absorb the difference.
                if ((_settleTime < 0.33f || (_catchTime < CatchLength && !_catchDriving)) && !braking && goal > _pelvisY)
                {
                    float speed = Mathf.Max(_pelvisSpeed, -0.3f);
                    next = Mathf.Min(next, Mathf.SmoothDamp(_pelvisY, goal, ref speed, 0.09f, rate, dt));
                }
                _hipsDrop = next - heightNow;
            }
            Rig.Hips.position += Vector3.up * _hipsDrop + Impacts.Push;
            EaseFeet(on, ref shiftL, ref shiftR, ref heightL, ref heightR, dt);
            TargetL = Rig.AnkleL.position + Vector3.up * (heightL - _hipsDrop) + shiftL - Impacts.Push;
            TargetR = Rig.AnkleR.position + Vector3.up * (heightR - _hipsDrop) + shiftR - Impacts.Push;
            Reach(Rig.LegL, Rig.KneeL, Rig.AnkleL, heightL - _hipsDrop, tiltL, shiftL - Impacts.Push, reserve);
            Reach(Rig.LegR, Rig.KneeR, Rig.AnkleR, heightR - _hipsDrop, tiltR, shiftR - Impacts.Push, reserve);
            bool edgeL = false, edgeR = false;
            if (rolling && _terrainHold > 0f)
            {
                // A pin can place the sole uphill from the original ray.
                // Keep the contact measured under the solved boot.
                edgeL = ResolveEdge(Rig.LegL, Rig.KneeL, Rig.AnkleL, Rig.ToesL, plane, ref TargetL);
                edgeR = ResolveEdge(Rig.LegR, Rig.KneeR, Rig.AnkleR, Rig.ToesR, plane, ref TargetR);
            }
            // A long planted step can fully extend the supporting knee. Settle
            // the weight onto that boot instead of floating over both soles. On a
            // slope the sag stays out of the pelvis remembered below: fed back into
            // it, every frame sank a little further, and past 200 frames a second the
            // body went into the ground to the waist at the end of a downhill run.
            float sag = 0f;
            if (rolling && _groundSpeed < 2.3f && _settleTime >= 0.33f)
            {
                float Gap(int sensor, float slope)
                {
                    if (sensor < 0) return 0f;
                    var (bone, local) = Rig.Contacts[sensor];
                    return bone.TransformPoint(local).y - plane - slope;
                }
                var air = Mathf.Min(Gap(sensorL, groundL), Gap(sensorR, groundR));
                float weight = Mathf.InverseLerp(2.3f, 1.8f, _groundSpeed)
                    * Mathf.InverseLerp(0.15f, 0.55f, _groundSpeed) * (1f - Mathf.Abs(_pivot));
                float drop = Mathf.Clamp(air, 0f, 0.048f) * weight * (1f - guide);
                if (_terrainHold > 0f) sag = drop;
                else
                {
                    if (!float.IsNaN(_pelvisY)) drop = Mathf.Min(drop, Mathf.Max(0f, Rig.Hips.localPosition.y - _pelvisY + 1.65f * dt));
                    Rig.Hips.position -= Vector3.up * drop;
                }
            }
            _sag = rolling ? Mathf.MoveTowards(_sag, sag, dt * 1.65f) : 0f;
            Rig.Hips.position -= Vector3.up * _sag;
            float pelvis = rolling ? Rig.Hips.localPosition.y + _sag : float.NaN;
            if (float.IsNaN(pelvis) || float.IsNaN(_pelvisY)) _pelvisSpeed = 0f;
            else if (dt > 0f) _pelvisSpeed = (pelvis - _pelvisY) / dt;
            _pelvisY = pelvis;
            if (on)
            {
                bool Loaded(Transform ankle, Transform toes, float height)
                {
                    if (!rolling) return false;
                    foreach (var (bone, pos) in Rig.Contacts)
                        if ((bone == ankle || bone == toes) && bone.TransformPoint(pos).y - plane - height < 0.014f)
                            return true;
                    return false;
                }
                _plantL.Record(Rig.AnkleL, Rig.ToesL, edgeL || Loaded(Rig.AnkleL, Rig.ToesL, groundL));
                _plantR.Record(Rig.AnkleR, Rig.ToesR, edgeR || Loaded(Rig.AnkleR, Rig.ToesR, groundR));
            }
        }

        // Bring the held support under the body with a lifted step. Dropping
        // its anchor instead drags a loaded sole across the ground.
        private void CatchUp(bool rolling, bool holding, Vector3 pointL, Vector3 pointR,
            ref Vector3 shiftL, ref Vector3 shiftR, ref float heightL, ref float heightR, float dt)
        {
            if (holding)
            {
                _catchReady = true;
                _catchDriving = false;
                _catchTime = CatchLength;
                _catchLeft = !_trailLeft;
                _catchFrom = _catchLeft ? shiftL : shiftR;
                return;
            }
            bool still = rolling && _groundSpeed < 0.15f;
            if (_catchReady)
            {
                _catchReady = false;
                _catchTime = still && _catchFrom.magnitude > 0.05f ? 0f : CatchLength;
            }
            // Accelerating out of a pivot outruns the planted boot. Once the leg
            // has no length left, push off and recover it through the air.
            if (rolling && !_reversing && _catchTime >= CatchLength && _groundSpeed > 1f
                && Mathf.Abs(_pivot) > 0.2f && (_pivotLeft ? shiftL : shiftR).magnitude > 0.33f)
            {
                _catchDriving = true;
                _catchLeft = _pivotLeft;
                _catchFrom = _catchLeft ? shiftL : shiftR;
                _catchTime = 0f;
            }
            if (_catchDriving ? !rolling || _groundSpeed < 0.5f : !still) _catchTime = CatchLength;
            if (_catchTime >= CatchLength)
            {
                _catchDriving = false;
                return;
            }
            _catchTime = Mathf.Min(CatchLength, _catchTime + dt);
            float t = _catchTime / CatchLength;
            // Up first, then forward, then down.
            var shift = _catchFrom * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.85f, t)));
            float lift = Mathf.Sin(Mathf.PI * t) * Mathf.Clamp(_catchFrom.magnitude * 0.3f, 0.048f, 0.055f);
            if (_catchLeft)
            {
                shiftL = shift;
                heightL += lift;
                _plantL.Carry(shift, pointL);
            }
            else
            {
                shiftR = shift;
                heightR += lift;
                _plantR.Carry(shift, pointR);
            }
        }

        private static float SwingArc(float phase)
        {
            float t = Mathf.Repeat(phase - 0.668f, 1f);
            return Mathf.SmoothStep(0f, 1f, t / 0.128f) * Mathf.SmoothStep(0f, 1f, (0.485f - t) / 0.139f);
        }

        private static float Clearance(float gap, float arc, float support)
        {
            var lift = Mathf.Max(0f, arc - gap);
            var contact = support * (1f - Mathf.Clamp01(arc * 38f));
            return Mathf.Lerp(lift, Mathf.Clamp(-gap, -0.034f, 0.026f), contact);
        }

        private float Rise(Quaternion tilt) => Mathf.Asin(Mathf.Clamp((tilt * transform.forward).y, -1f, 1f)) * Mathf.Rad2Deg;

        private static Quaternion FootTilt(Vector3 normal, float planted) =>
            Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), planted * 0.8f);

        private static float FollowSlope(Transform ankle, Vector3 contact, Vector3 normal, Vector3 shift,
            Quaternion tilt, float target, float previous, float dt)
        {
            // Tilting about the ankle raises the toe on an ascent. Keep the
            // pressure point on the same tangent plane after rotating and planting.
            var offset = contact - ankle.position;
            target -= Vector3.Dot(normal, tilt * offset - offset + shift) / normal.y;
            // Track gradual slopes tightly. Ease over a curb or a sudden drop.
            float rate = Mathf.Lerp(43f, 14f, Mathf.InverseLerp(0.028f, 0.12f, Mathf.Abs(previous - target)));
            return Mathf.Lerp(previous, Mathf.Clamp(target, -0.4f, 0.4f), 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>
        /// Height of the ground under a foot relative to the flat ground the pose assumes (clamped to a step), its
        /// normal, and how close the sole is to the pose's ground (1 = planted, 0 = lifted 8 cm or more).
        /// </summary>
        private float Probe(Transform ankle, Transform toes, float plane, out Vector3 normal, out float planted,
            out Vector3 sole, out int sensor, out Transform deck)
        {
            deck = null;
            sensor = -1;
            sole = new Vector3(0f, float.MaxValue, 0f);
            for (int i = 0; i < Rig.Contacts.Count; i++)
            {
                var (bone, local) = Rig.Contacts[i];
                if (bone != ankle && bone != toes) continue;
                var w = bone.TransformPoint(local);
                if (w.y < sole.y)
                {
                    sole = w;
                    sensor = i;
                }
            }

            normal = Vector3.up;
            planted = 0f;
            if (sensor < 0)
            {
                sole = ankle.position;
                return 0f;
            }
            planted = 1f - Mathf.Clamp01((sole.y - plane) / 0.08f);
            if (!Physics.Raycast(new Vector3(sole.x, plane + 0.6f, sole.z), Vector3.down, out var hit, 1.2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return 0f;
            if (!hit.collider.gameObject.isStatic) deck = hit.transform;
            normal = Vector3.Angle(hit.normal, Vector3.up) < 35f ? hit.normal : Vector3.up;
            return Mathf.Clamp(hit.point.y - plane, -0.4f, 0.4f);
        }

        /// <summary>
        /// Two-bone reach: the knee bends (law of cosines) and the thigh swings so the ankle rises by
        /// <paramref name="lift"/> meters; the foot keeps its orientation, tilted toward the ground normal while planted.
        /// </summary>
        internal static void Reach(Transform thigh, Transform knee, Transform ankle, float lift, Quaternion tilt, Vector3 shift, float reserve = 0.005f)
        {
            var footRotation = ankle.rotation;
            if (Mathf.Abs(lift) > 0.002f || shift.sqrMagnitude > 0.000001f)
            {
                Vector3 a = thigh.position, b = knee.position, c = ankle.position;
                var target = c + Vector3.up * lift + shift;
                float upper = (b - a).magnitude, lower = (c - b).magnitude;
                var extension = Mathf.Clamp((target - a).magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - reserve);
                // Preserve the FK plane, biasing towards the forward anatomical
                // pole before a nearly straight limb can change the bend sign.
                var line = (target - a).normalized;
                var hint = Vector3.ProjectOnPlane(thigh.forward, line).normalized;
                var from = Vector3.ProjectOnPlane(b - a, c - a);
                var pole = Quaternion.FromToRotation(c - a, line) * from;
                float trust = Mathf.SmoothStep(0f, 1f, (Vector3.Dot(pole, hint) - 0.004f) / 0.055f);
                pole = Vector3.Lerp(hint, pole.normalized, trust).normalized;
                float along = (upper * upper - lower * lower + extension * extension) / (2f * extension);
                float bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
                var mid = a + line * along + pole * bend;
                thigh.rotation = Quaternion.FromToRotation(b - a, mid - a) * thigh.rotation;
                knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, a + line * extension - mid) * knee.rotation;
            }

            ankle.rotation = tilt * footRotation;
        }

        public struct Pose
        {
            public Quaternion Hips, Torso, Head, Jaw;
            public Quaternion ArmL, ArmR, ElbowL, ElbowR, WristL, WristR, FingersL, FingersR;
            public Quaternion LegL, LegR, KneeL, KneeR, AnkleL, AnkleR, ToesL, ToesR;
            /// <summary>
            /// 0 = the foot stays flat on the ground and <see cref="AnkleL"/> is added on top (heel lift);
            /// 1 = the ankle follows <see cref="AnkleL"/> relative to the shin (swinging or kneeling foot).
            /// </summary>
            public float FootFreeL, FootFreeR;
            /// <summary>Used off the ground; on the ground the contacts set the hip height.</summary>
            public float HipsOffsetY;
            public float HipsOffsetZ;
            public bool ShowGlider;
        }

        private static Quaternion E(float x, float y = 0f, float z = 0f) => Quaternion.Euler(x, y, z);

        /// <summary>Unset quaternions in a pose (all zero) mean "no rotation".</summary>
        internal static Quaternion N(Quaternion q) =>
            q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? Quaternion.identity : q;

        private static Quaternion S(Quaternion a, Quaternion b, float t) => Quaternion.Slerp(N(a), N(b), t);

        internal static Pose Mix(Pose a, Pose b, float t)
        {
            return new Pose
            {
                Hips = S(a.Hips, b.Hips, t),
                Torso = S(a.Torso, b.Torso, t),
                Head = S(a.Head, b.Head, t),
                Jaw = S(a.Jaw, b.Jaw, t),
                ArmL = S(a.ArmL, b.ArmL, t),
                ArmR = S(a.ArmR, b.ArmR, t),
                ElbowL = S(a.ElbowL, b.ElbowL, t),
                ElbowR = S(a.ElbowR, b.ElbowR, t),
                WristL = S(a.WristL, b.WristL, t),
                WristR = S(a.WristR, b.WristR, t),
                FingersL = S(a.FingersL, b.FingersL, t),
                FingersR = S(a.FingersR, b.FingersR, t),
                LegL = S(a.LegL, b.LegL, t),
                LegR = S(a.LegR, b.LegR, t),
                KneeL = S(a.KneeL, b.KneeL, t),
                KneeR = S(a.KneeR, b.KneeR, t),
                AnkleL = S(a.AnkleL, b.AnkleL, t),
                AnkleR = S(a.AnkleR, b.AnkleR, t),
                ToesL = S(a.ToesL, b.ToesL, t),
                ToesR = S(a.ToesR, b.ToesR, t),
                FootFreeL = Mathf.Lerp(a.FootFreeL, b.FootFreeL, t),
                FootFreeR = Mathf.Lerp(a.FootFreeR, b.FootFreeR, t),
                HipsOffsetY = Mathf.Lerp(a.HipsOffsetY, b.HipsOffsetY, t),
                HipsOffsetZ = Mathf.Lerp(a.HipsOffsetZ, b.HipsOffsetZ, t),
                ShowGlider = a.ShowGlider
            };
        }

        // ---------- derived motion ----------

        /// <summary>Two bones in a chain share one rotation (same axis, so together they make exactly the whole).</summary>
        private static void Split(Transform lower, Transform upper, Quaternion whole, float lowerShare, float k)
        {
            if (lower == null || upper == null)
            {
                Blend(upper != null ? upper : lower, whole, k);
                return;
            }

            Blend(lower, Quaternion.Slerp(Quaternion.identity, whole, lowerShare), k);
            Blend(upper, Quaternion.Slerp(Quaternion.identity, whole, 1f - lowerShare), k);
        }

        // Keep the weather response on the upper body. In particular, do not restart
        // the walk cycle or change the stance while the hero crosses a roof edge.
        private void WeatherPose(ref Pose p, bool grounded, float speed, float dt)
        {
            var rain = Mathf.Clamp01(Shader.GetGlobalFloat(ExposureId));
            _coverPause = Mathf.Max(0f, _coverPause - dt);
            _thunderAge += dt;
            if (_thunderAge > 1.3f && Shader.GetGlobalFloat(FlashId) > 0.48f)
            {
                _bolt = Shader.GetGlobalVector(BoltId);
                _thunderAge = 0f;
            }
            if (rain <= 0f && _armLift <= 0f && _gustAge <= 0f && _coverTime <= 0f && _thunderAge > 1.25f) return;
            if (!grounded || PreviewClip != null || FacingTarget || Armed || ShieldInHand || ActionPlaying ||
                Kneeling || Crouching || _crouchWeight > 0f || Gathering.Active || Impacts.Flinching ||
                Rig.Direct != null && Rig.Direct.Acting || Rig.Neck == null || Rig.ClavicleR == null ||
                Rig.Head == null || Rig.ArmR == null || Rig.ElbowR == null || Rig.WristR == null)
            {
                // Yield immediately to authored actions. ApplyPose blends from the last
                // rendered arm, so no second hand constraint can fight the new action.
                _thunderAge = 2f;
                _gustAge = _coverTime = _armLift = RainGuard = 0f;
                return;
            }

            var wind = World.Atmosphere.WindField.At(transform.position);
            var local = transform.InverseTransformDirection(new Vector3(wind.x, 0f, wind.y));
            float gust = Mathf.Clamp01(wind.w);
            float force = Mathf.Clamp01(wind.z * 0.78f + gust * 0.36f);
            float shelter = rain * Mathf.InverseLerp(3.35f, 1.95f, speed);
            bool driving = shelter > 0.86f || (shelter > 0.48f && force > 0.68f);
            if (_coverTime > 0f)
            {
                _coverTime = shelter < 0.28f || force < 0.45f ? 0f : Mathf.Max(0f, _coverTime - dt);
                if (_coverTime <= 0f) _coverPause = 4.1f - force * 1.6f + 0.55f * Mathf.Sin(_idleTime * 2.3f);
            }
            else
            {
                _gustAge = driving && _coverPause <= 0f ? _gustAge + dt : 0f;
                if (_gustAge >= 1.39f - 0.52f * gust)
                {
                    _coverTime = 2.75f + 0.88f * gust;
                    _gustAge = 0f;
                }
            }
            bool raise = _coverTime > 0f;
            _armLift = Mathf.MoveTowards(_armLift, raise ? 1f : 0f,
                dt * (raise ? 1.91f : shelter < 0.28f ? 2.54f : 1.49f));
            float guard = RainGuard = Mathf.SmoothStep(0f, 1f, _armLift);
            float brace = shelter * (0.54f + force * 0.54f);
            if (brace <= 0f && guard <= 0f && _thunderAge > 1.25f) return;

            // Turn slightly away from the driving rain, then peer along the path
            // beneath the raised hand. The eyes settle before the chin comes up.
            float side = Mathf.Clamp(local.x * wind.z, -1f, 1f);
            float flutter = Mathf.Sin(_idleTime * 4.7f + gust * 3f);
            p.Torso = N(p.Torso) * E(3.8f * brace, -5f * guard, side * brace * 2.1f + 2f * guard);
            var tucked = N(p.Head) * E(brace * (6.5f + flutter), side * brace * 7f, -side * brace * 4f);
            p.Head = S(tucked, E(2f + flutter, 4f + side * 4f, -4.2f), guard);
            EyeLead = Vector2.Lerp(EyeLead, new Vector2(side * 0.23f, -0.26f + guard * 0.48f),
                Mathf.Max(brace, _armLift));
            if (_thunderAge < 1.25f)
            {
                // A short recoil after the flash gives way to a glance at
                // the source. The lower body keeps its original path.
                var dir = transform.InverseTransformDirection(_bolt - transform.position);
                float startle = Mathf.Sin(Mathf.PI * Mathf.Clamp01((_thunderAge - 0.045f) / 0.28f));
                float look = Mathf.SmoothStep(0f,1f,(_thunderAge - 0.18f)/0.26f) *
                             (1f - Mathf.SmoothStep(0f,1f,(_thunderAge - 0.71f)/0.54f));
                float turn = Mathf.Clamp(Mathf.Atan2(dir.x,dir.z) * Mathf.Rad2Deg,-49f,49f);
                p.Torso = N(p.Torso) * E(7f * startle, turn * 0.22f * look);
                p.Head = N(p.Head) * E(9f * startle - 17f * look, turn * 0.65f * look, startle * -3f);
                EyeLead = Vector2.Lerp(EyeLead, new Vector2(turn * 0.018f,0.71f),look);
            }
            if (guard > 0f) ShadeEyes(ref p, guard, flutter);
        }

        private void ShadeEyes(ref Pose p, float weight, float flutter)
        {
            // Solve in chest space before the regular pose filter. Both the shoulder
            // and the brow move with the spine, including during the braking step.
            var head = Rig.Neck.localPosition + Quaternion.Slerp(Quaternion.identity, p.Head, NeckShare)
                * Rig.Head.localPosition;
            var wrist = head + p.Head * new Vector3(0.143f, 0.160f + 0.007f * flutter, 0.173f);
            SolveReach(wrist, new Vector3(0.84f, -0.48f, 0.69f), 1f, Rig.ClavicleR, Rig.ArmR,
                Rig.ElbowR, Rig.WristR, out var arm, out var forearm);
            // The relaxed right hand points down and slightly forward, thumb on +Z.
            // Roll it palm down, fingers across the brow, with a shallow cup.
            var hand = p.Head * Quaternion.LookRotation(new Vector3(0f, -0.31f, -1f),
                new Vector3(1f, -0.24f, 0f)) * Quaternion.FromToRotation(new Vector3(0.12f, -1f, 0.12f), Vector3.down);
            p.ArmR = S(p.ArmR, arm, weight);
            p.ElbowR = S(p.ElbowR, Quaternion.Inverse(arm) * forearm, weight);
            p.WristR = S(p.WristR, Quaternion.Inverse(forearm) * hand, weight);
            p.FingersR = S(p.FingersR, E(-11f + 2f * flutter), weight);
        }

        private static Quaternion Shoulder(Quaternion pose, float side)
        {
            var dir = pose * Vector3.down;
            var lift = Mathf.Clamp01((dir.y + 0.3f) / 1.3f) * 24f;
            var reach = Mathf.Clamp01(dir.z) * 14f + Mathf.Clamp01(-dir.x * side) * 10f;
            return E(0f, -side * reach, side * lift);
        }

        /// <summary>
        /// The clavicle lifts as the arm rises and reaches forward with it; the shoulder bone then takes the
        /// remaining rotation, so the arm points exactly where the pose says while the shoulder moves.
        /// </summary>
        private void Arm(Transform clavicle, Transform arm, Quaternion pose, float side, float k)
        {
            if (clavicle == null)
            {
                Blend(arm, pose, k);
                return;
            }

            var clav = Shoulder(pose, side) * E(0f, 0f, side * ClavicleLift(side));
            // A free shoulder comes back with the trailing elbow. The sternum rises
            // before the wrist settles. Keep the authored reach for held objects.
            if (_easyStance > 0f && Source.Locomotion == Locomotion.Grounded && !ActionPlaying &&
                !Tracking && !Aiming && !Kneeling && !Guarding && !Armed && !ShieldInHand && PreviewClip == null)
            {
                float trail = Mathf.Clamp01(-(pose * Vector3.down).z * 1.65f);
                float breathe = Mathf.Sin(_idleTime * 1.65f + 0.35f) * (1f - _rollWeight);
                float rise = 1.4f * breathe - 1.9f * trail;
                float walk = _rollWeight * Mathf.InverseLerp(2.4f, 1.65f, _groundSpeed);
                float shoulderPhase = (_clipProgress - 0.061f) * Mathf.PI * 2f;
                rise += walk * (side * 3.3f * Mathf.Cos(shoulderPhase) + 1.2f * Mathf.Sin(shoulderPhase * 2f));
                clav *= E(0f, side * (7.5f * trail + 1.2f * breathe) * _easyStance, side * rise * _easyStance);
            }
            Blend(clavicle, clav, k);
            Blend(arm, Quaternion.Inverse(clav) * pose, k);
        }

        /// <summary>Planted: undo the hips, thigh and shin rotations so the sole stays level, then add the ankle.</summary>
        private static Quaternion Foot(Quaternion hips, Quaternion leg, Quaternion knee, Quaternion ankle, float free)
        {
            var flat = Quaternion.Inverse(N(hips) * N(leg) * N(knee)) * N(ankle);
            return Quaternion.Slerp(flat, N(ankle), Mathf.Clamp01(free));
        }

        // ---------- locomotion ----------

        // Joint angles over one stride of a leg, from heel strike (0) through push-off and swing back to the next
        // heel strike (1), as (phase, degrees) pairs. Hip: flexion forward. Knee: flexion. Ankle: toes down.
        // Shaped on human gait curves: the stance knee gives a little as the weight lands, the swing knee folds
        // to clear the ground, the ankle pushes off before the foot leaves.
        private static readonly float[] WalkHip = { 0f, 22f, 0.12f, 18f, 0.35f, 2f, 0.55f, -11f, 0.66f, -5f, 0.8f, 18f, 0.9f, 25f };
        private static readonly float[] WalkKnee = { 0f, 4f, 0.12f, 18f, 0.35f, 6f, 0.52f, 22f, 0.68f, 62f, 0.8f, 42f, 0.95f, 4f };
        private static readonly float[] WalkAnkle = { 0f, -4f, 0.1f, 3f, 0.4f, -6f, 0.58f, 16f, 0.66f, 6f, 0.82f, -4f };
        private static readonly float[] RunHip = { 0f, 30f, 0.15f, 14f, 0.33f, -14f, 0.45f, -18f, 0.62f, 12f, 0.8f, 46f, 0.9f, 40f };
        private static readonly float[] RunKnee = { 0f, 22f, 0.12f, 40f, 0.3f, 20f, 0.45f, 64f, 0.62f, 108f, 0.76f, 82f, 0.92f, 30f };
        private static readonly float[] RunAnkle = { 0f, 0f, 0.1f, -10f, 0.3f, 20f, 0.4f, 26f, 0.6f, 2f, 0.85f, -6f };

        /// <summary>Periodic Catmull-Rom through (phase, value) pairs: smooth, so the gait has no corners.</summary>
        private static float Cycle(float[] keys, float phase)
        {
            var n = keys.Length / 2;
            phase -= Mathf.Floor(phase);
            var i = n - 1;
            for (var k = 0; k < n; k++)
                if (keys[k * 2] > phase) { i = k - 1; break; }
            if (i < 0) i = n - 1;

            float T(int k) => keys[((k % n) + n) % n * 2] + Mathf.Floor((float)k / n);
            float V(int k) => keys[((k % n) + n) % n * 2 + 1];
            var t0 = T(i);
            var t1 = T(i + 1);
            var span = t1 - t0;
            var p = phase < t0 ? phase + 1f : phase;
            var u = span > 1e-5f ? (p - t0) / span : 0f;
            var m1 = (V(i + 1) - V(i - 1)) / Mathf.Max(1e-5f, T(i + 1) - T(i - 1)) * span;
            var m2 = (V(i + 2) - V(i)) / Mathf.Max(1e-5f, T(i + 2) - T(i)) * span;
            var u2 = u * u;
            var u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * V(i) + (u3 - 2f * u2 + u) * m1 + (-2f * u3 + 3f * u2) * V(i + 1) + (u3 - u2) * m2;
        }

        /// <summary>How free a foot is from the ground at this stride phase: planted in stance, free from heel-off to heel strike.</summary>
        private static float FootFree(float phase, float liftOff)
        {
            phase -= Mathf.Floor(phase);
            var rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(liftOff - 0.12f, liftOff, phase));
            var land = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.93f, 1f, phase));
            return rise * land;
        }

        private Pose Ground(float speed, float run, float dt)
        {
            // Walk and run are two gaits, not one curve scaled by speed: the run takes over near full speed.
            var moving = Mathf.Clamp01(speed / 1.2f);
            var runW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.92f, run));
            var step = strideLength * Mathf.Lerp(1f, 1.3f, runW);
            if (speed > 0.1f) _phase += speed / step * Mathf.PI * dt;
            var pL = _phase / (2f * Mathf.PI);
            var pR = pL + 0.5f;

            float Hip(float p) => Mathf.Lerp(Cycle(WalkHip, p), Cycle(RunHip, p), runW) * moving;
            float Knee(float p) => Mathf.Lerp(Cycle(WalkKnee, p), Cycle(RunKnee, p), runW) * moving;
            float Ankle(float p) => Mathf.Lerp(Cycle(WalkAnkle, p), Cycle(RunAnkle, p), runW) * moving;
            var liftOff = Mathf.Lerp(0.6f, 0.38f, runW);

            // Idle: weight shifts slowly from foot to foot, knees soft, a slow look around, breathing.
            var idle = 1f - moving;
            var breathe = Mathf.Sin(Time.time * 2.2f) * idle;
            var shift = Mathf.Sin(Time.time * 0.45f) * idle;
            var lookAround = Mathf.Sin(Time.time * 0.6f) * 14f * idle;

            // Pelvis: turns with the leading leg, drops on the swing side; the chest turns the other way.
            var sway = Mathf.Sin(pL * 2f * Mathf.PI); // > 0 while the left leg is the stance leg
            var turn = Mathf.Cos(pL * 2f * Mathf.PI); // > 0 when the left leg is ahead
            var pelvisYaw = turn * Mathf.Lerp(6f, 9f, runW) * moving;
            var pelvisRoll = -sway * Mathf.Lerp(4f, 3f, runW) * moving + shift * 3f;
            var lean = Mathf.Lerp(4f, 16f, runW) * moving;

            // Arms swing against the legs, a beat late; elbows fold more as the pace rises.
            // The hip curve leans forward (flexion peaks higher than extension): centre it so the arms swing evenly.
            var armAmp = Mathf.Lerp(1.3f, 1.5f, runW) * moving;
            var armCentre = Mathf.Lerp(7f, 14f, runW) * moving;
            var armL = (Hip(pR - 0.04f) - armCentre) * armAmp;
            var armR = (Hip(pL - 0.04f) - armCentre) * armAmp;
            var elbowBase = Mathf.Lerp(-16f, -88f, runW) * moving - 10f * idle;
            var elbowL = elbowBase - Mathf.Max(0f, armL) * 0.5f;
            var elbowR = elbowBase - Mathf.Max(0f, armR) * 0.5f;

            var kneeSoft = 6f * idle;
            // Standing: feet a little apart, and a visible breath (chest rises, head eases back, arms lift a touch).
            var stance = 6f * idle;
            return new Pose
            {
                Hips = E(0f, pelvisYaw, pelvisRoll),
                Torso = E(lean - breathe * 2.5f, -pelvisYaw * 1.6f, -pelvisRoll * 0.7f),
                Head = E(-lean * 0.5f + breathe * 1.5f, pelvisYaw * 0.6f + lookAround, pelvisRoll * 0.3f),
                ArmL = E(-armL, 0f, -6f - idle * 4f - runW * 6f - breathe * 1.5f),
                ArmR = Armed ? E(-26f - armR * 0.35f, -10f, 14f + breathe * 1.5f) : E(-armR, 0f, 6f + idle * 4f + runW * 6f + breathe * 1.5f),
                ElbowL = E(ShieldInHand ? Mathf.Min(-22f, elbowBase * 0.6f) : elbowL),
                ElbowR = Armed ? E(-42f - runW * 20f) : E(elbowR),
                WristL = E(-6f),
                WristR = Armed ? E(-12f) : E(-6f),
                FingersL = E(ShieldInHand ? Grip : Relaxed - 30f * runW),
                FingersR = E(Armed ? Grip : Relaxed - 30f * runW),
                LegL = E(-Hip(pL) - 3f * idle, 0f, -shift * 2f - stance),
                LegR = E(-Hip(pR) - 3f * idle, 0f, -shift * 2f + stance),
                KneeL = E(Knee(pL) + kneeSoft + Mathf.Max(0f, -shift) * 8f),
                KneeR = E(Knee(pR) + kneeSoft + Mathf.Max(0f, shift) * 8f),
                AnkleL = E(Ankle(pL)),
                AnkleR = E(Ankle(pR)),
                ToesL = E(-28f * moving * Mathf.Clamp01(Ankle(pL) / 16f)),
                ToesR = E(-28f * moving * Mathf.Clamp01(Ankle(pR) / 16f)),
                FootFreeL = FootFree(pL, liftOff) * moving,
                FootFreeR = FootFree(pR, liftOff) * moving
            };
        }

        // Pitch of the boot relative to the ground, before pose filtering.
        // The heel lands first, the foot rolls flat, then the toes flex at push-off.
        private static readonly float[] SoleRoll = {
            0f, -17f, 0.095f, -12f, 0.17f, 0f, 0.345f, 0f, 0.46f, 9f,
            0.565f, 33f, 0.655f, 63f, 0.732f, 64f, 0.84f, 13f, 0.92f, -9f
        };
        private static readonly float[] ToeRoll = {
            0f, 0f, 0.38f, 0f, 0.49f, -5f, 0.6f, -22f, 0.69f, -7f, 0.8f, 0f
        };

        private static void FitLeg(Quaternion hips, float phase, float side, bool jogging,
            ref Quaternion thigh, ref Quaternion knee, ref Quaternion ankle, ref Quaternion toes)
        {
            var upper = hips * thigh;
            var lower = upper * knee;
            var boot = lower * ankle;
            if (jogging)
            {
                // Release the folded leg sooner and keep the foot under the knee.
                var swing = Mathf.SmoothStep(0f, 1f, (1f - Mathf.Cos((phase - 0.25f) * Mathf.PI * 2f)) * 0.5f);
                upper = E(3f * swing) * upper;
                lower = E(-9f * swing) * lower;
                boot = E(-8f * swing) * boot;
            }
            else
            {
                var guide = phase - 0.098f;
                var lift = Cycle(WalkHip, guide);
                var bend = Cycle(WalkKnee, guide);
                upper = S(upper, E(-lift, side * 4f, -side * 3.1f), 0.72f);
                lower = S(lower, E(bend - lift, side * 4f, -side * 1.4f), 0.72f);
                boot = E(Cycle(SoleRoll, phase), side * 5.5f);
                toes = E(Cycle(ToeRoll, phase));
            }
            thigh = Quaternion.Inverse(hips) * upper;
            knee = Quaternion.Inverse(upper) * lower;
            ankle = Quaternion.Inverse(lower) * boot;
        }

        // Fit the captured legs to the hero. Compare each leg to the other
        // half a cycle later, leaving the upper body and its carried load alone.
        private static Pose TravelPose(MotionClip clip, float phase, bool jogging)
        {
            float t = phase + clip.LeftStrike;
            var pose = clip.Sample(t);
            var opposite = MotionClip.Mirror(clip.Sample(t + 0.5f));
            const float balance = 0.42f;
            pose.Hips = S(pose.Hips, opposite.Hips, balance);
            pose.LegL = S(pose.LegL, opposite.LegL, balance);
            pose.LegR = S(pose.LegR, opposite.LegR, balance);
            pose.KneeL = S(pose.KneeL, opposite.KneeL, balance);
            pose.KneeR = S(pose.KneeR, opposite.KneeR, balance);
            pose.AnkleL = S(pose.AnkleL, opposite.AnkleL, balance);
            pose.AnkleR = S(pose.AnkleR, opposite.AnkleR, balance);
            pose.ToesL = S(pose.ToesL, opposite.ToesL, balance);
            pose.ToesR = S(pose.ToesR, opposite.ToesR, balance);
            FitLeg(pose.Hips, phase, -1f, jogging, ref pose.LegL, ref pose.KneeL, ref pose.AnkleL, ref pose.ToesL);
            FitLeg(pose.Hips, phase + 0.5f, 1f, jogging, ref pose.LegR, ref pose.KneeR, ref pose.AnkleR, ref pose.ToesR);
            return pose;
        }

        // Loops and stances were fitted to a femur of 42.1 cm over a tibia of 39.1. On legs
        // divided another way the same angles leave the foot elsewhere under the hip.
        // Keep the ankle on its path, at the size of the leg, and the boot's own turn
        // (a sole held flat by FootFree has none to keep).
        private void KeepAnkle(ref Quaternion thigh, ref Quaternion knee, ref Quaternion ankle, float free)
        {
            const float femur = 0.421f, tibia = 0.391f;
            float a = Rig.Thigh, b = Rig.Shin;
            if (a <= 0f || b <= 0f) return;
            Quaternion q = N(thigh), k = N(knee);
            var path = Vector3.down * femur + k * (Vector3.down * tibia);
            float d = path.magnitude * (a + b) / (femur + tibia);
            float bend = Mathf.Acos(Mathf.Clamp((d * d - a * a - b * b) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            var fitted = E(bend - Vector3.Angle(Vector3.down, k * Vector3.down)) * k;
            var turned = q * Quaternion.FromToRotation(Vector3.down * a + fitted * (Vector3.down * b), path);
            ankle = S(ankle, Quaternion.Inverse(turned * fitted) * q * k * N(ankle), free);
            thigh = turned;
            knee = fitted;
        }

        /// <summary>
        /// Walk and run from the captured loops (<see cref="CharacterRig.Walk"/>, <see cref="CharacterRig.Run"/>).
        /// Each loop plays at the cadence that keeps its planted foot still on the ground, up to 1.4 times its own
        /// pace (then the stride lengthens); between the two speeds the loops cross-fade on a shared,
        /// heel-strike-aligned progress. Standing still, the captured standing loop (<see cref="CharacterRig.Idle"/>)
        /// plays at its own pace, or the procedural idle without one. On top of that:
        /// <list type="bullet">
        /// <item>crouched, the low step takes over, with a separate landing after braking;</item>
        /// <item>turning while walking blends in the turning loop, mirrored for right turns;</item>
        /// <item>upper body follow-through when starting and stopping.</item>
        /// </list>
        /// The drawn sword and the forearm shield keep their procedural holds over the clips' arm swing.
        /// </summary>
        private Pose CapturedGround(float speed, float dt)
        {
            var walk = Rig.Walk ?? Rig.Run;
            var runClip = Rig.Run ?? Rig.Walk;
            // The procedural idle still supplies the holds of a drawn sword and a raised shield (below).
            var holds = Ground(0f, 0f, dt);
            var idle = holds;
            if (Rig.Idle != null)
            {
                _idleTime += dt;
                idle = Rig.Idle.Sample(_idleTime / Rig.Idle.Duration);
            }
            var motor = Source as Player.PlayerMotor;
            var intent = motor != null ? motor.RequestedGroundSpeed : speed;
            var plain = !Crouching && !FacingTarget && !Kneeling && !ActionPlaying && PreviewClip == null;
            _easyStance = Mathf.MoveTowards(_easyStance, plain && !Armed ? 1f : 0f, 4.6f * dt);
            // Take off from the foot already ahead. At mid-support it can travel
            // back under the belt while the opposite boot comes through.
            _opening += dt;
            if (plain && _lastSpeed < 0.15f && speed >= 0.15f && _stillTime > 0.27f)
            {
                _clipProgress = (_standRight ? 0.5f : 0f) + (intent > 2.5f ? 0.174f : 0.321f);
                _opening = 0f;
            }
            // A reversal can begin on either boot. Match the loop beneath the
            // pivot pose while its legs are tucked, before accelerating again.
            float bearing = motor != null ? Mathf.Abs(motor.TurnRequest) : 0f;
            if (!plain || intent <= 0f || motor == null || !motor.IsGrounded) _reversing = false;
            else if (bearing > 121f) _reversing = true;
            else if (_reversing && bearing < 85f)
            {
                if (Mathf.Abs(_pivot) > 0.36f)
                    _clipProgress = (_pivotLeft ? 0f : 0.5f) + (intent < 2.4f ? 0.385f : 0.282f);
                _reversing = false;
            }
            if (_easyStance > 0f) RelaxStance(ref idle, _easyStance);
            KeepAnkle(ref idle.LegL, ref idle.KneeL, ref idle.AnkleL, idle.FootFreeL);
            KeepAnkle(ref idle.LegR, ref idle.KneeR, ref idle.AnkleR, idle.FootFreeR);
            var moving = Mathf.SmoothStep(0f, 1f, speed / 1.18f);
            var walkTop = walk.Speed * 1.2f;
            var runW = runClip == walk ? 0f
                : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(walkTop, Mathf.Max(walkTop + 0.5f, runClip.Speed * 0.9f), speed));

            RunBlend = runW;
            var cycle = Mathf.Lerp(walk.CycleDistance, runClip.CycleDistance, runW) * Rig.StrideScale;
            // The running foot travels farther as the recovering knee opens.
            cycle *= Mathf.Lerp(1f, 1.036f, runW);
            var loop = Mathf.Lerp(walk.Duration, runClip.Duration, runW);

            // Cadence: the loop plays at the rate that keeps the planted foot still, but never more than 1.4 times
            // its own pace (faster reads as a frantic march). Beyond that the stride lengthens instead: legs and
            // arms swing further from rest, so a 7 m/s sprint on a 4 m/s capture still covers its ground.
            var wanted = speed / Mathf.Max(0.05f, cycle);
            var rate = Mathf.Min(wanted, 1.4f / loop);
            // A light stick tilt shortens the step. Slowing the entire clip instead
            // leaves a foot hanging in mid-air for over a second at 0.64 m/s.
            var natural = (0.53f + speed * 0.317f) * Mathf.SmoothStep(0f, 1f, speed / 0.35f);
            var shortStep = Mathf.InverseLerp(2.1f, 1.53f, speed) * (1f - _crouchWeight);
            rate = Mathf.Lerp(rate, Mathf.Max(rate, natural), shortStep);
            var gradeFactor = 1f + Mathf.Abs(_grade) * 0.28f;
            rate *= gradeFactor;
            float distance = speed / Mathf.Max(rate, 0.01f);
            _strideMetres = _cruise > 0f ? Mathf.MoveTowards(_strideMetres, distance, dt * 1.6f) : distance;
            var travel = Mathf.Clamp01(wanted / Mathf.Max(0.01f, rate));
            moving = Mathf.Lerp(moving, Mathf.Min(travel, Mathf.SmoothStep(0f, 1f, speed / 0.62f)), shortStep);
            // Under a gait clip the shared stride keeps its step, to take over on the same foot.
            if (Rig.Direct != null && Rig.Direct.Moving != null) _clipProgress = Mathf.Repeat(Rig.Direct.StepPhase + LandingPhase, 1f);
            if (speed > 0.05f) _clipProgress = Mathf.Repeat(_clipProgress + rate * dt, 1f);
            var stride = Mathf.Clamp(wanted / Mathf.Max(0.01f, rate), 1f, 1.3f);

            // Capture the last loaded step before the velocity blend would fold
            // both legs into idle together. Let the leading foot come down first.
            if (_lastSpeed > 0.15f && (speed <= 1.35f || _walkPlanted) && intent < 0.1f && _settleTime >= 0.33f && _walkTime > 0.15f && !Crouching &&
                !ActionPlaying && Rig.AnkleL != null && Rig.AnkleR != null && _groundWeight > 0.99f)
            {
                _walkBrake = _walkPlanted;
                float separation = Vector3.Dot(Rig.AnkleL.position - Rig.AnkleR.position, transform.forward);
                _trailLeft = separation < 0f;
                _standRight = _trailLeft;
                _settleBend = Mathf.Lerp(24f, 53f, Mathf.InverseLerp(0.06f, 0.62f, Mathf.Abs(separation)));
                _brakePose = new Pose
                {
                    Hips = Rig.Hips.localRotation,
                    LegL = Rig.LegL.localRotation, LegR = Rig.LegR.localRotation,
                    KneeL = Rig.KneeL.localRotation, KneeR = Rig.KneeR.localRotation,
                    AnkleL = Rig.AnkleL.localRotation, AnkleR = Rig.AnkleR.localRotation,
                    ToesL = Rig.ToesL != null ? Rig.ToesL.localRotation : Quaternion.identity,
                    ToesR = Rig.ToesR != null ? Rig.ToesR.localRotation : Quaternion.identity,
                };
                _settleTime = 0f;
            }
            _settleTime += dt;
            if (intent >= 0.15f || !plain) _walkBrake = false;
            if (intent >= 0.15f || speed > (_walkBrake ? 1.8f : 1.35f) || (speed > 0.15f && speed >= _lastSpeed) || Crouching || ActionPlaying ||
                Aiming || Guarding || Kneeling || _stillTime > 0.45f) _settleTime = 1f;
            Transitions(speed, intent, walk, dt);

            var gait = runW >= 1f ? TravelPose(runClip, _clipProgress, true) : TravelPose(walk, _clipProgress, false);
            if (runW > 0f && runW < 1f) gait = Mix(gait, TravelPose(runClip, _clipProgress, true), runW);
            if (Mathf.Abs(stride / gradeFactor - 1f) > 0.001f) Lengthen(ref gait, stride / gradeFactor);

            // Turning: the turning loop leans into the curve; it was captured turning left.
            var turnTarget = Rig.TurnLeft != null
                ? moving * (1f - runW) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 70f, Mathf.Abs(_yawRate)))
                : 0f;
            _turnWeight = Mathf.Lerp(_turnWeight, turnTarget, 1f - Mathf.Exp(-6f * dt));
            if (_turnWeight > 0.01f)
            {
                // Mirroring exchanges the feet as well as the turn direction.
                var mirror = (_yawRate > 0f) != (Rig.TurnLeft.TurnDegrees > 0f);
                var turn = Rig.TurnLeft.Sample(_clipProgress + Rig.TurnLeft.LeftStrike + (mirror ? 0.5f : 0f));
                if (mirror) turn = MotionClip.Mirror(turn);
                gait = Mix(gait, turn, _turnWeight);
            }

            KeepAnkle(ref gait.LegL, ref gait.KneeL, ref gait.AnkleL, gait.FootFreeL);
            KeepAnkle(ref gait.LegR, ref gait.KneeR, ref gait.AnkleR, gait.FootFreeR);

            // RelaxStance keeps its soles in ground space. Bring both poses
            // into ankle space before blending through the short steps.
            if (moving > 0f && moving < 1f)
            {
                idle.AnkleL = Foot(idle.Hips, idle.LegL, idle.KneeL, idle.AnkleL, idle.FootFreeL);
                idle.AnkleR = Foot(idle.Hips, idle.LegR, idle.KneeR, idle.AnkleR, idle.FootFreeR);
                idle.FootFreeL = idle.FootFreeR = 1f;
            }
            var pose = Mix(idle, gait, moving);
            if (shortStep > 0f)
            {
                // Keep toe clearance when shortening the fore-aft arc of the legs.
                var lift = shortStep * (1f - travel) * Mathf.Clamp01(speed * 3f);
                float Fold(float p) => 28f * lift * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(p - 0.75f) / 0.26f);
                SoftenKnees(ref pose, Fold(_clipProgress), Fold(Mathf.Repeat(_clipProgress + 0.5f, 1f)));
            }
            if (Rig.Idle != null && !ActionPlaying && !Aiming && !Guarding && !Kneeling && !Crouching)
            {
                // Let the eyes lead a change of direction. Long pauses allow a glance off the path,
                // on a separate clock from the captured breathing cycle.
                var t = _idleTime;
                var rest = Posed ? 0f : Mathf.SmoothStep(0f, 1f, (_stillTime - 1.4f) * 0.8f) * (1f - moving);
                float Glance(float age) => Mathf.SmoothStep(0f, 1f, (Mathf.Sin(age * 1.13f + Mathf.Sin(age * 0.49f)) - 0.24f) * 1.5f);
                var glance = Glance(t);
                var yaw = rest * glance * Mathf.Sin(0.63f * t) * 21f;
                var turn = Mathf.Clamp(_yawRate * 0.065f, -14f, 14f) * moving;
                var ahead = rest * Glance(t + 0.18f);
                EyeLead = new Vector2(ahead * Mathf.Sin(0.63f * (t + 0.18f)) * 0.83f + turn * 0.06f, ahead * 0.53f);
                // The source idle is a fighting stance. Release the chin from the
                // chest once the weapon is stowed, without altering the guard.
                var easy = Armed || Tracking ? 0f : 1f - moving;
                var spine = N(pose.Hips) * N(pose.Torso);
                var head = Quaternion.Inverse(spine) * E(0f, 32f * easy) * spine * N(pose.Head);
                pose.Head = head * E(-rest * glance * 5f - easy * 16f, yaw + turn, -yaw * 0.14f);
                pose.Torso = N(pose.Torso) * E(0f, yaw * 0.13f, 0f);
                if (!Armed) pose.WristR = N(pose.WristR) * E(rest * Mathf.Sin(t * 1.7f) * 5f);
            }
            if (_crouchWeight > 0f)
            {
                var low = _sneak.Step(transform, Rig, speed, _yawRate, _soleSlope,
                    new Vector2(_footLiftL - _hipsDrop, _footLiftR - _hipsDrop), dt, Hearth, out var gaze);
                if (_crouchWeight >= 0.99f) _clipProgress = _sneak.Phase;
                EyeLead = Vector2.Lerp(EyeLead, gaze, _crouchWeight);
                pose = Mix(pose, low, _crouchWeight);
            }

            if (_oneShot != null)
            {
                _oneShotTime += dt;
                var u = _oneShotTime / _oneShotLength;
                if (_oneShotCancelled) _oneShotFade = Mathf.MoveTowards(_oneShotFade, 0f, dt * (_oneShot == Rig.Jump ? 12f : 6f));
                if (u >= 1f || _oneShotFade <= 0f) _oneShot = null;
                else
                {
                    var w = Mathf.SmoothStep(0f, 1f, u / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, u)));
                    var sampled = _oneShot.Sample(Mathf.Lerp(_oneShotStart, _oneShotEnd, u));
                    if (_oneShot == Rig.StopWalk || _oneShot == Rig.StartWalk)
                    {
                        // These captures start and end on fixed feet. Keep only the
                        // upper-body impulse and let the distance-driven stride lead.
                        var upper = pose;
                        upper.Torso = sampled.Torso;
                        upper.Head = sampled.Head;
                        upper.ArmL = sampled.ArmL; upper.ArmR = sampled.ArmR;
                        upper.ElbowL = sampled.ElbowL; upper.ElbowR = sampled.ElbowR;
                        upper.WristL = sampled.WristL; upper.WristR = sampled.WristR;
                        sampled = upper;
                        w *= _oneShot == Rig.StartWalk ? 0.46f * (1f - Mathf.SmoothStep(0f, 1f, _oneShotTime / 0.37f)) : 0.54f;
                    }
                    pose = Mix(pose, sampled, w * _oneShotFade * (1f - _crouchWeight));
                }
            }

            if (_settleTime < 0.33f)
            {
                float front = Mathf.SmoothStep(0f, 1f, _settleTime / 0.11f);
                float rear = Mathf.SmoothStep(0f, 1f, (_settleTime - 0.048f) / 0.282f);
                float left = _trailLeft ? rear : front, right = _trailLeft ? front : rear;
                var bend = Mathf.Sin(rear * Mathf.PI) * _settleBend * (_walkBrake ? 0.52f : 1f);
                var l = _trailLeft ? bend : 0f;
                var r = _trailLeft ? 0f : bend;
                pose.LegL = S(_brakePose.LegL, idle.LegL, left) * E(-l * 0.55f);
                pose.LegR = S(_brakePose.LegR, idle.LegR, right) * E(-r * 0.55f);
                pose.KneeL = S(_brakePose.KneeL, idle.KneeL, left) * E(l);
                pose.KneeR = S(_brakePose.KneeR, idle.KneeR, right) * E(r);
                // _brakePose holds joint rotations. Convert the idle target to
                // the same space once, or the ankle undoes the knee bend twice.
                pose.AnkleL = S(_brakePose.AnkleL, Foot(idle.Hips, idle.LegL, idle.KneeL, idle.AnkleL, idle.FootFreeL), left) * E(-l * 0.45f);
                pose.AnkleR = S(_brakePose.AnkleR, Foot(idle.Hips, idle.LegR, idle.KneeR, idle.AnkleR, idle.FootFreeR), right) * E(-r * 0.45f);
                pose.FootFreeL = pose.FootFreeR = 1f;
                pose.ToesL = S(_brakePose.ToesL, idle.ToesL, left);
                pose.ToesR = S(_brakePose.ToesR, idle.ToesR, right);
                pose.Hips = S(_brakePose.Hips, idle.Hips, (front + rear) * 0.5f);
            }

            // Going down or getting up on the move, one gait's arms leave as the other's come.
            bool swingArms = _crouchWeight < 1f && !Guarding && !Aiming && !Kneeling && !ActionPlaying;
            FollowArmShares(swingArms && moving > 0f && _settleTime >= 0.33f, dt);
            if (moving > 0f && _crouchWeight < 1f && !Guarding && !Aiming && !Kneeling && !ActionPlaying)
            {
                if (_settleTime >= 0.33f) CoordinateStride(ref pose, moving, rate, dt);
                // Let the wrist follow the arm through each reversal. Ease the
                // dominant shoulder on the backswing with the satchel at the hip.
                var upright = moving * (1f - _crouchWeight);
                var phase = _clipProgress * 2f * Mathf.PI;
                var trail = Mathf.Sin(phase - 0.55f) * upright;
                var relaxed = (1f - runW) * upright;
                if (!Armed)
                {
                    pose.ArmR = S(pose.ArmR, E(-5f, -4f, 8f), upright * 0.14f);
                    pose.ElbowR = N(pose.ElbowR) * E(-4f * relaxed + 3.5f * trail);
                    pose.WristR = N(pose.WristR) * E(-6f * trail, 0f, 2f * relaxed);
                }
                if (!ShieldInHand)
                {
                    pose.ArmL = S(pose.ArmL, E(-5f, 4f, -8f), upright * 0.045f);
                    pose.ElbowL = N(pose.ElbowL) * E(-3f * relaxed - 4f * trail);
                    pose.WristL = N(pose.WristL) * E(6f * trail, 0f, -2f * relaxed);
                }
                // Carry the chest just ahead of the hips, with a steadier
                // line of sight and less twisting under the stowed shield.
                float lean = Armed || Tracking ? 0f : upright * 4.5f;
                var chest = N(pose.Hips) * N(pose.Torso);
                var forward = chest * Vector3.forward;
                var unwind = -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg * runW * upright * 0.24f;
                pose.Torso = Quaternion.Inverse(N(pose.Hips)) * E(2.6f * relaxed + lean, unwind, -1.2f * trail) * chest;
                pose.Head = E(-2f * relaxed - lean * 1.68f, -unwind * 0.8f, 0.8f * trail) * N(pose.Head);
                if (_settleTime >= 0.33f) WalkArms(ref pose, upright);
            }
            // The runner's arms have the last word: they own the arms from 2.3 m/s,
            // and fade on their own through a stop.
            if (swingArms) JogArms(ref pose, rate, dt);
            Bear(ref pose, moving, dt);
            if (Armed)
            {
                // A carried sword still swings from the shoulder opposite the leading leg,
                // on the runner's clock with the free fist and the chest.
                var swing = Mathf.Lerp(Mathf.Cos((_clipProgress - 0.038f) * 2f * Mathf.PI),
                    Mathf.Cos(JogClock(rate, dt, out _, out _)), JogShare) * moving;
                // Crouched, the arm stays where the knees do not reach it (SneakMotion.Arms).
                pose.ArmR = Quaternion.Slerp(holds.ArmR * E(-swing * Mathf.Lerp(10f, 17f, runW), 0f, 4f * moving), pose.ArmR, _crouchWeight);
                pose.ElbowR = Quaternion.Slerp(holds.ElbowR * E(-moving * (7f + 5f * swing)), pose.ElbowR, _crouchWeight);
                pose.WristR = holds.WristR;
                pose.FingersR = holds.FingersR;
                if (TwoBlades)
                {
                    // The low forearms lean in to each other: the fists turn out, or the blades would cross before him.
                    pose.WristR = Quaternion.Slerp(pose.WristR, E(-12f, 50f, 0f), _crouchWeight);
                    pose.WristL = Quaternion.Slerp(N(pose.WristL), E(-12f, -50f, 0f), _crouchWeight);
                }
            }

            if (ShieldInHand)
            {
                pose.ArmL = Quaternion.Slerp(pose.ArmL, holds.ArmL, 0.42f * (1f - _crouchWeight));
                pose.ElbowL = Quaternion.Slerp(holds.ElbowL * E(-moving * 14f), pose.ElbowL, _crouchWeight);
                pose.FingersL = holds.FingersL;
            }

            LevelGaze(ref pose, (Armed || Tracking ? 1f : moving) * (1f - _crouchWeight));
            return pose;
        }

        // The takes were recorded with the chin on the chest, on foot and in the stance with the
        // sword out. Tip the neck back under the same trunk so the eyes are on the horizon.
        private static void LevelGaze(ref Pose pose, float weight)
        {
            if (weight <= 0f) return;
            var chest = N(pose.Hips) * N(pose.Torso);
            var head = chest * N(pose.Head);
            var raise = Gaze.Raise(head * Vector3.forward, chest * Vector3.forward, out var axis) * weight;
            if (raise > 0f) pose.Head = Quaternion.Inverse(chest) * Quaternion.AngleAxis(raise, axis) * head;
        }

        /// <summary>
        /// Exaggerates a gait beyond its capture: thighs and arms swing <paramref name="k"/> times further from rest,
        /// knees half as much more (a fully scaled knee would fold the leg double).
        /// </summary>
        private static void Lengthen(ref Pose p, float k)
        {
            Quaternion A(Quaternion q, float f) =>
                q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f ? q : Quaternion.SlerpUnclamped(Quaternion.identity, q, f);
            var knee = 1f + (k - 1f) * 0.5f;
            p.LegL = A(p.LegL, k);
            p.LegR = A(p.LegR, k);
            p.KneeL = A(p.KneeL, knee);
            p.KneeR = A(p.KneeR, knee);
            p.ArmL = A(p.ArmL, k);
            p.ArmR = A(p.ArmR, k);
        }

        // The source idle has a wide fighting stance. Narrow the boots and
        // unlock the knees for exploration without straightening the spine.
        private void RelaxStance(ref Pose idle, float weight)
        {
            var neutral = idle;
            var hips = Quaternion.Inverse(N(idle.Hips));
            BearStance(ref neutral, hips);
            neutral.AnkleL = E(0f, -10f, 0f);
            neutral.AnkleR = E(0f, 10f, 0f);
            neutral.ToesL = neutral.ToesR = Quaternion.identity;
            neutral.FootFreeL = neutral.FootFreeR = 0f;
            // The shield is on the back. Let the hands settle beside the
            // seams of the trousers and keep a soft bend in the elbows.
            float inhale = Mathf.Sin(_idleTime * 1.65f);
            float settle = Mathf.Sin(_idleTime * 1.65f - 0.74f);
            // The capture carries a raised shield even when both hands are
            // empty. Unwind that permanent twist and hunch without cancelling
            // the small rotations of the breathing cycle or moving the gaze.
            var chest = N(idle.Hips) * N(idle.Torso);
            var release = E(-12.4f, 19f, -4.3f);
            neutral.Torso = Quaternion.Inverse(N(idle.Hips)) * release * chest;
            neutral.Head = Quaternion.Inverse(neutral.Torso) * N(idle.Torso) * N(idle.Head);
            neutral.ArmR = S(idle.ArmR, E(5f - 1.4f * inhale, -7f, 6.5f + 0.92f * inhale), 0.80f);
            neutral.ElbowR = S(idle.ElbowR, E(-19f + 2.2f * settle, -3f, -3f), 0.74f);
            neutral.WristR = S(idle.WristR, E(3f, -5f, -3f), 0.44f);
            neutral.FingersR = S(idle.FingersR, E(-24f + 3f * settle), 0.84f);
            if (!ShieldInHand)
            {
                neutral.ArmL = S(idle.ArmL, E(5f - inhale, 6f, -8.0f - inhale), 0.75f);
                neutral.ElbowL = S(idle.ElbowL, E(-17f + 1.7f * settle, 3f, 3f), 0.70f);
                neutral.WristL = S(idle.WristL, E(4f, 4f, 2f), 0.46f);
                neutral.FingersL = S(idle.FingersL, E(-21f + 2f * settle), 0.86f);
            }
            idle = Mix(idle, neutral, weight);
        }

        /// <summary>Use the intended gait for the first step, before speed has ramped up.</summary>
        private void Transitions(float speed, float intent, MotionClip walk, float dt)
        {
            const float still = 0.15f;
            var walkingPace = walk.Speed * 1.6f;
            _recentPeak = Mathf.Max(speed, _recentPeak - 6f * dt);
            if (!Crouching && !FacingTarget)
            {
                // The start and stop clips step off and settle at a walking pace; a jog sets off and halts on its own
                // loop, whose cadence follows the speed, so the feet stay planted.
                if (_lastSpeed < still && speed >= still && _stillTime > 0.3f && intent < walkingPace && Rig.StartWalk != null)
                    PlayLocomotion(Rig.StartWalk, Rig.StartWalk.StartWindow(), 1.15f);
                else if (_lastSpeed >= still && speed < still && _walkTime > 0.5f && _recentPeak < walkingPace && Rig.StopWalk != null)
                    PlayLocomotion(Rig.StopWalk, Rig.StopWalk.StopWindow(), 1.15f);
            }

            // Setting off cancels a stop; halting, or speeding past a walk, cancels a start.
            if (_oneShot == Rig.StopWalk && speed > 0.3f) _oneShotCancelled = true;
            if (_oneShot == Rig.Jump && speed > 0.55f) _oneShotCancelled = true;
            if (_oneShot == Rig.StartWalk && (speed < 0.05f || speed > walkingPace)) _oneShotCancelled = true;

            _stillTime = speed < still ? _stillTime + dt : 0f;
            _walkTime = speed >= still ? _walkTime + dt : 0f;
            _lastSpeed = speed;
        }

        private void PlayLocomotion(MotionClip clip, (float start, float end) window, float rate)
        {
            if (window.end <= window.start) return;
            _oneShot = clip;
            _oneShotFade = 1f;
            _oneShotCancelled = false;
            _oneShotStart = window.start;
            _oneShotEnd = window.end;
            _oneShotTime = 0f;
            _oneShotLength = (window.end - window.start) * clip.Duration / rate;
        }

        private void UpdateFlight(bool airborne, bool gliding, bool grounded, float speed, float vy, float dt)
        {
            if (airborne && !_wasAirborne)
            {
                _airClip = speed > 1f ? Rig.RunningJump ?? Rig.Jump : Rig.Jump ?? Rig.RunningJump;
                if (_airClip != null) _airPhases = _airClip.AirPhases();
                // The running jump lifts its right knee first. Keep the elevated boot
                // from the last rendered step, even when leaving the direct sprint.
                _mirrorJump = _airClip == Rig.RunningJump && Rig.AnkleL != null && Rig.AnkleR != null &&
                    Rig.AnkleL.position.y > Rig.AnkleR.position.y;
                _oneShot = null;
                _flightTime = 0f;
            }
            if (airborne || gliding)
            {
                _flightTime += dt;
                _arrivalSpeed = Mathf.Max(0f, -vy);
                _recovery = 1f;
            }
            else if (grounded && (_wasAirborne || _wasGliding) && _flightTime > 0.08f)
            {
                _recovery = 0f;
                _lastSpeed = speed;
                _stillTime = _walkTime = 0f;
                _oneShot = null;
                if (speed < 0.55f && !_wasGliding && !_dodge.Active && Rig.Jump != null && _arrivalSpeed > 3f)
                {
                    // Only a stationary landing can spend the full recovery with both feet planted.
                    var (_, _, contact) = Rig.Jump.AirPhases();
                    PlayLocomotion(Rig.Jump, (contact, Mathf.Min(0.99f, contact + 0.5f / Rig.Jump.Duration)), 1.26f);
                }
                else if (Rig.AnkleL != null && Rig.AnkleR != null)
                {
                    // Continue from the first heel down. The gait clips consume the same phase.
                    _clipProgress = Rig.AnkleL.position.y < Rig.AnkleR.position.y ? 0.04f : 0.54f;
                }
            }
            else _recovery += dt;
            _wasAirborne = airborne;
            _wasGliding = gliding;
        }

        private void AbsorbLanding(ref Pose pose)
        {
            if (_oneShot != null && _oneShot == Rig.Jump) return;
            var strength = Mathf.InverseLerp(0.5f, 7.3f, _arrivalSpeed);
            var sink = Mathf.SmoothStep(0.18f, 1f, _recovery / 0.073f)
                     * (1f - Mathf.SmoothStep(0f, 1f, (_recovery - 0.073f) / 0.227f)) * strength;
            pose.Torso = E(12f * sink) * N(pose.Torso);
            pose.Head = E(-7f * sink) * N(pose.Head);
            pose.ArmL = E(5f * sink, 0f, -12f * sink) * N(pose.ArmL);
            pose.ArmR = E(5f * sink, 0f, 12f * sink) * N(pose.ArmR);
            SoftenKnees(ref pose, 20f * sink, 20f * sink);
        }

        private void TurnStep(ref Pose pose)
        {
            // Look into the turn. Leave the belt behind the shoulders for the first
            // few frames, then drive off the outside knee instead of spinning upright.
            var load = Mathf.Abs(_pivot);
            pose.Hips = E(0f, -14f * _pivot, -3f * _pivot) * N(pose.Hips);
            pose.Torso = E(6f * load, 20f * _pivot, 4f * _pivot) * N(pose.Torso);
            pose.Head = E(-3f * load, 9f * _pivot) * N(pose.Head);
            var narrow = Mathf.SmoothStep(0f, 1f, load * 1.4f) * Mathf.InverseLerp(4.9f, 2.0f, _groundSpeed);
            SoftenKnees(ref pose, 8f * load, 8f * load);
            // Bring the point of rotation under the belt instead of sweeping a long
            // running stride around the capsule. Roll onto the ball of the loaded foot.
            if (narrow > 0f)
            {
                pose.LegL = S(pose.LegL, E(_pivotLeft ? -11f : -36f, -6f, -4f), narrow);
                pose.LegR = S(pose.LegR, E(_pivotLeft ? -36f : -11f, 6f, 4f), narrow);
                pose.KneeL = S(pose.KneeL, E(_pivotLeft ? 42f : 65f), narrow);
                pose.KneeR = S(pose.KneeR, E(_pivotLeft ? 65f : 42f), narrow);
                pose.AnkleL = S(pose.AnkleL, E(_pivotLeft ? -16f : -17f), narrow);
                pose.AnkleR = S(pose.AnkleR, E(_pivotLeft ? -17f : -16f), narrow);
                pose.ToesL = S(pose.ToesL, E(_pivotLeft ? -13f : 0f), narrow);
                pose.ToesR = S(pose.ToesR, E(_pivotLeft ? 0f : -13f), narrow);
                pose.FootFreeL = Mathf.Lerp(pose.FootFreeL, 1f, narrow);
                pose.FootFreeR = Mathf.Lerp(pose.FootFreeR, 1f, narrow);
            }
        }

        private static void SoftenKnees(ref Pose pose, float left, float right)
        {
            pose.LegL = E(-0.53f * left) * N(pose.LegL);
            pose.LegR = E(-0.53f * right) * N(pose.LegR);
            pose.KneeL = E(left) * N(pose.KneeL);
            pose.KneeR = E(right) * N(pose.KneeR);
            pose.AnkleL = E(-0.47f * left * pose.FootFreeL) * N(pose.AnkleL);
            pose.AnkleR = E(-0.47f * right * pose.FootFreeR) * N(pose.AnkleR);
        }

        /// <summary>Match the captured jump to the ballistic arc, leading foot extension slightly on descent.</summary>
        private Pose CapturedAir(float verticalSpeed)
        {
            const float launch = 7.5f; // about the motor's jump speed
            var (takeoff, apex, landing) = _airPhases;
            var progress = verticalSpeed > 0f
                ? Mathf.Lerp(takeoff, apex, 1f - Mathf.Clamp01(verticalSpeed / launch))
                : Mathf.Lerp(apex, Mathf.Max(apex, landing - 0.006f), Mathf.Clamp01(-verticalSpeed / (launch - 0.95f)));
            var pose = _airClip.Sample(progress);
            if (_mirrorJump) pose = MotionClip.Mirror(pose);
            pose.HipsOffsetY = -0.027f * (1f - Mathf.Clamp01(Mathf.Abs(verticalSpeed) / launch));
            return pose;
        }

        /// <summary>
        /// Down the ancient tree on the soles: back from the slope, the leading leg long, the other folded under him because
        /// the bark is higher there, arms out for balance. The feet lie along the bark, whatever its slope.
        /// </summary>
        private static Pose Skid(Player.PlayerMotor motor)
        {
            var normal = motor.SlideNormal;
            var ahead = Vector3.Dot(normal, motor.transform.forward);
            var slope = Mathf.Clamp(Mathf.Atan2(ahead, Mathf.Max(0.05f, normal.y)) * Mathf.Rad2Deg, 0f, 62f);
            var steep = slope / 62f;
            var sway = Mathf.Sin(Time.time * 7.4f) * 5f + Mathf.Sin(Time.time * 4.1f) * 4f;
            float front = -34f - 4f * steep, frontKnee = 16f, back = -44f - 14f * steep, backKnee = 78f + 16f * steep;
            return new Pose
            {
                Hips = E(-6f - 6f * steep, 0f, sway * 0.3f),
                Torso = E(4f - 4f * steep, 0f, -sway * 0.7f),
                Head = E(12f, 0f, sway * 0.3f),
                ArmL = E(-24f + sway, 0f, -62f - sway),
                ArmR = E(-12f - sway, 0f, 58f - sway),
                ElbowL = E(-32f),
                ElbowR = E(-38f),
                WristL = E(-14f),
                WristR = E(-14f),
                FingersL = E(-12f),
                FingersR = E(-12f),
                LegL = E(front, 0f, -7f),
                LegR = E(back, 0f, 9f),
                KneeL = E(frontKnee),
                KneeR = E(backKnee),
                AnkleL = E(Mathf.Min(42f, slope - front - frontKnee)),
                AnkleR = E(Mathf.Clamp(slope - back - backKnee, -30f, 42f)),
                HipsOffsetY = -0.1f
            };
        }

        private static Pose Airborne(float verticalSpeed)
        {
            var rising = Mathf.Clamp01(verticalSpeed / 6f);
            return new Pose
            {
                Torso = E(8f),
                Head = E(-6f),
                ArmL = E(-30f - rising * 40f, 0f, -35f),
                ArmR = E(-30f - rising * 40f, 0f, 35f),
                ElbowL = E(-40f),
                ElbowR = E(-40f),
                WristL = E(10f),
                WristR = E(10f),
                FingersL = E(-10f),
                FingersR = E(-10f),
                LegL = E(-55f),
                LegR = E(8f),
                KneeL = E(80f),
                KneeR = E(35f),
                AnkleL = E(-10f),
                AnkleR = E(30f),
                HipsOffsetY = 0.05f
            };
        }

        /// <summary>
        /// Climbing with the captured loop (<see cref="CharacterRig.Climb"/>): one cycle per cycle height climbed,
        /// sideways moves at the same cadence, holding still freezes the current hold. Capped at 2.5 times the
        /// clip's own pace; the body is kept against the wall.
        /// </summary>
        private Pose CapturedClimb(Vector3 velocity, float dt)
        {
            var clip = Rig.Climb;
            var speed = velocity.magnitude;
            var travel = Mathf.Max(0.2f, clip.VerticalTravel);
            if (speed > 0.05f)
            {
                var change = Mathf.Min(speed / travel, 2.5f / clip.Duration) * dt;
                _clipProgress = Mathf.Repeat(_clipProgress + (velocity.y < -0.05f ? -change : change), 1f);
            }
            var pose = clip.Sample(_clipProgress);
            pose.FingersL = E(Grip);
            pose.FingersR = E(Grip);
            pose.HipsOffsetZ = 0.1f;
            return pose;
        }

        private Pose Climbing(Vector3 velocity, float dt)
        {
            var climbSpeed = velocity.magnitude;
            if (climbSpeed > 0.05f) _phase += climbSpeed * 3.2f * dt;
            var s = Mathf.Sin(_phase);
            return new Pose
            {
                Torso = E(-6f),
                Head = E(-25f),
                // Reaching hand straight, pulling hand bent; the knee of the stepping leg folds high.
                ArmL = E(-150f + s * 30f, 0f, -14f),
                ArmR = E(-150f - s * 30f, 0f, 14f),
                ElbowL = E(-20f - 45f * Mathf.Max(0f, s)),
                ElbowR = E(-20f - 45f * Mathf.Max(0f, -s)),
                WristL = E(-25f),
                WristR = E(-25f),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(-40f - s * 30f),
                LegR = E(-40f + s * 30f),
                KneeL = E(55f + 35f * Mathf.Max(0f, s)),
                KneeR = E(55f + 35f * Mathf.Max(0f, -s)),
                // Toes on the holds.
                AnkleL = E(-30f),
                AnkleR = E(-30f),
                ToesL = E(-25f),
                ToesR = E(-25f),
                // Pull the body against the wall.
                HipsOffsetZ = 0.12f
            };
        }

        private static Pose Gliding()
        {
            var sway = Mathf.Sin(Time.time * 3f) * 4f;
            return new Pose
            {
                Hips = E(0f, 0f, sway * 0.5f),
                Torso = E(12f),
                Head = E(-18f),
                ArmL = E(-172f, 0f, -14f),
                ArmR = E(-172f, 0f, 14f),
                ElbowL = E(-12f),
                ElbowR = E(-12f),
                WristL = E(15f),
                WristR = E(15f),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(10f + sway),
                LegR = E(16f - sway),
                KneeL = E(30f),
                KneeR = E(45f),
                AnkleL = E(35f),
                AnkleR = E(40f),
                ShowGlider = true
            };
        }

        // ---------- held stances ----------

        /// <summary>Shield across the chest, sword arm cocked, knees bent and weight low (reference pose 3).</summary>
        private Pose Guard(float run)
        {
            var step = Mathf.Sin(_phase) * 18f * run;
            return new Pose
            {
                Hips = E(0f, 12f),
                Torso = E(10f, -14f),
                Head = E(-6f, 10f),
                ArmL = ShieldGuardArm,
                ArmR = E(-22f, -10f, 34f),
                ElbowL = Quaternion.identity,
                ElbowR = E(-55f),
                WristR = E(-15f),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(-32f + step),
                LegR = E(-12f - step),
                KneeL = E(48f),
                KneeR = E(32f)
            };
        }

        /// <summary>Bow arm straight ahead, string hand drawn back to the cheek, body turned sideways.</summary>
        private Pose Aim(float run)
        {
            var step = Mathf.Sin(_phase) * 16f * run;
            return new Pose
            {
                Hips = E(0f, 20f),
                Torso = E(4f, -22f),
                Head = E(-4f, 18f, -6f),
                ArmL = E(-92f, -6f, 0f),
                ArmR = E(-88f, -48f, 6f),
                ElbowL = Quaternion.identity,
                ElbowR = E(-135f),
                WristR = E(10f),
                FingersL = E(Grip),
                FingersR = E(-45f),
                LegL = E(-14f + step),
                LegR = E(10f - step),
                KneeL = E(18f),
                KneeR = E(8f)
            };
        }

        /// <summary>Front foot planted with the knee up, back knee on the ground with the toes tucked, hands over the pot.</summary>
        private static void SolveReach(Vector3 wrist, Vector3 elbowGuide, float side,
            Transform clavicle, Transform shoulder, Transform elbowBone, Transform wristBone,
            out Quaternion arm, out Quaternion forearm)
        {
            var upper = elbowBone.localPosition;
            var lower = wristBone.localPosition;
            var a = upper.magnitude;
            var b = lower.magnitude;
            arm = E(-91f, side * 27f, 0f);
            forearm = Quaternion.identity;
            if (a < 0.05f || b < 0.05f) return;
            // Refine once to include the clavicle's reach in the elbow triangle.
            for (int i = 0; i < 2; i++)
            {
                var from = clavicle.localPosition + Shoulder(arm, side) * shoulder.localPosition;
                var reach = wrist - from;
                var axis = reach.normalized;
                float span = Mathf.Clamp(reach.magnitude, Mathf.Abs(a - b) + 0.005f, a + b - 0.005f);
                float along = (a * a - b * b + span * span) / (2f * span);
                var pole = Vector3.ProjectOnPlane(elbowGuide, axis).normalized;
                var elbow = axis * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                var end = axis * span - elbow;
                arm = Quaternion.LookRotation(Vector3.ProjectOnPlane(end, elbow), -elbow)
                    * Quaternion.FromToRotation(upper, Vector3.down);
                forearm = Quaternion.FromToRotation(arm * lower, end) * arm;
            }
        }

        // The leading boot steps out first. The rear toe rolls as the knee
        // folds. The actual height still comes from the boot and knee contacts.
        private void RestPose(ref Pose p, float speed, float dt, bool grounded)
        {
            if (!grounded) { _rest = 0f; return; }
            if (!Kneeling && _rest == 0f) return;
            if (Kneeling) _prayer = Praying;
            float rise = Mathf.Lerp(0.58f, 0.30f, Mathf.InverseLerp(0.3f, 3.5f, speed));
            _rest = Mathf.MoveTowards(_rest, Kneeling ? 1f : 0f, dt / (Kneeling ? 0.72f : rise));
            float t = _rest;
            float bend = Mathf.Sin(t * Mathf.PI * 0.5f);
            float forward = Mathf.Sin(t * Mathf.PI);
            float step = Mathf.SmoothStep(0f, 1f, t / 0.34f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.34f) / 0.50f));
            float breath = Mathf.Sin(Time.time * 2.1f);
            float bow = _prayer ? Mathf.SmoothStep(0f, 1f, (t - 0.66f) / 0.34f) : 0f;

            var low = new Pose
            {
                Torso = E(10f + 8f * bow + 0.9f * breath),
                Head = E((_prayer ? -9f + 31f * bow : 15f) + 1.2f * breath),
                ArmL = E(-19f, 0f, -13f),
                ArmR = E(-14f, 0f, 18f),
                ElbowL = E(-31f), ElbowR = E(-37f),
                FingersL = E(-23f), FingersR = E(-28f),
                LegL = E(-85f), LegR = E(-6f),
                KneeL = E(85f), KneeR = E(110f),
                AnkleR = E(-20f), ToesR = E(-70f),
                FootFreeR = 1f, HipsOffsetZ = 0.05f
            };
            p = Mix(p, low, bend);
            p.LegL *= E(-19f * step);
            p.KneeL *= E(10f * step);
            p.AnkleL *= E(-7f * step);
            p.HipsOffsetZ += 0.064f * forward;
            p.Torso *= E((Kneeling ? 12f : 17f) * forward, 0f, 3f * forward);
            p.Head *= E(-7f * forward);
            if (Rig.ClavicleL == null || Rig.ClavicleR == null || Rig.WristL == null || Rig.WristR == null) return;

            // The hands meet after the first step, then the head bows. At the
            // cauldron each hand alternately cups and turns towards the flame.
            void Reach(float side, Transform clavicle, Transform shoulder, Transform elbow, Transform wrist,
                ref Quaternion arm, ref Quaternion forearm, ref Quaternion hand, ref Quaternion fingers)
            {
                float w = Mathf.SmoothStep(0f, 1f, (t - 0.14f - 0.045f * side) / 0.62f);
                if (w <= 0f) return;
                float turn = Mathf.Sin(Time.time * 2.7f + side * 1.3f);
                var target = _prayer
                    ? new Vector3(side * 0.034f, 0.032f + 0.008f * breath, 0.246f)
                    : new Vector3(side * (0.156f + 0.029f * turn), -0.126f + 0.038f * turn, 0.48f + 0.025f * turn);
                var pole = new Vector3(side * 0.67f, -1f, 0.16f);
                SolveReach(target, pole, side, clavicle, shoulder, elbow, wrist, out var upper, out var lower);
                var rotation = (_prayer
                    ? Quaternion.LookRotation(new Vector3(0f, 0.43f, -1f), new Vector3(0f, -1f, -0.43f))
                    : E(-98f + 7f * turn, -10f * side, 0f) * E(0f, side * (36f + 19f * turn), 0f))
                    * Quaternion.FromToRotation(new Vector3(side * 0.12f, -1f, 0.12f), Vector3.down);
                arm = S(arm, upper, w);
                forearm = S(forearm, Quaternion.Inverse(upper) * lower, w);
                hand = S(hand, Quaternion.Inverse(lower) * rotation, w);
                fingers = S(fingers, E(_prayer ? -5f : -15f + turn * 6f), w);
            }
            Reach(-1f, Rig.ClavicleL, Rig.ArmL, Rig.ElbowL, Rig.WristL, ref p.ArmL, ref p.ElbowL, ref p.WristL, ref p.FingersL);
            Reach(1f, Rig.ClavicleR, Rig.ArmR, Rig.ElbowR, Rig.WristR, ref p.ArmR, ref p.ElbowR, ref p.WristR, ref p.FingersR);
        }

        // ---------- one-shot actions ----------

        private void ApplyAction(ref Pose pose)
        {
            if (CurrentAction == ActionKind.None) return;
            var t = _heldProgress >= 0f ? _heldProgress : ActionProgress;
            if (t >= 1f && _heldProgress < 0f)
            {
                CurrentAction = ActionKind.None;
                return;
            }

            var weight = IsStrike(CurrentAction) ? StrikeWeight(t) : Mathf.Sin(t * Mathf.PI);
            Pose target;
            switch (CurrentAction)
            {
                case ActionKind.SlashLight: target = SlashLight(t, _actionIndex); break;
                case ActionKind.SlashHeavy: target = HasCapturedSwings ? CapturedHeavy(t, pose) : SlashHeavy(t); break;
                case ActionKind.Thrust: target = Thrust(t); break;
                case ActionKind.Punch: target = OverGait(Punch(t, _leftPunch), pose, 1f); break;
                case ActionKind.Throw: target = Throw(t); break;
                case ActionKind.Shoot: target = Shoot(t, pose); break;
                case ActionKind.Hurt: target = Hurt(); weight = 1f - t; break;
                case ActionKind.Pickup: target = Pickup(); break;
                case ActionKind.Parry:
                    if (ActiveParry) return;
                    target = Parry(t);
                    break;
                case ActionKind.Land: target = Land(); weight = 1f - t; break;
                case ActionKind.ClimbJump: target = ClimbJump(); break;
                case ActionKind.Kick:
                    if (Rig.Kick != null)
                    {
                        target = Rig.Kick.Sample(t * 0.98f);
                        if (!Armed) BareArms(ref target, t);
                        else target.FingersR = E(Grip);
                        if (ShieldInHand) target.FingersL = E(Grip);
                    }
                    else target = SlashLight(t, _actionIndex);
                    break;
                case ActionKind.Vault:
                    var progress = Source is Player.PlayerMotor player && player.PullUp >= 0f ? Mathf.Min(0.96f, t * 1.21f + 0.12f) : t * 0.98f;
                    target = Rig.Vault != null ? Rig.Vault.Sample(progress) : ClimbJump();
                    weight = Mathf.SmoothStep(0f, 1f, t / 0.08f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, t)));
                    break;
                default: return;
            }

            // A low ceiling still applies through a swing, cast or recoil.
            if (_crouchWeight > 0f && CurrentAction != ActionKind.Pickup)
            {
                var low = Mix(target, pose, _crouchWeight);
                target.Hips = low.Hips;
                target.HipsOffsetZ = low.HipsOffsetZ;
                target.LegL = low.LegL; target.LegR = low.LegR;
                target.KneeL = low.KneeL; target.KneeR = low.KneeR;
                target.AnkleL = low.AnkleL; target.AnkleR = low.AnkleR;
                target.ToesL = low.ToesL; target.ToesR = low.ToesR;
                target.FootFreeL = low.FootFreeL; target.FootFreeR = low.FootFreeR;
            }
            target.ShowGlider = pose.ShowGlider;
            pose = Mix(pose, target, Mathf.Clamp01(weight));
        }

        private bool HasCapturedSwings => Rig != null && Rig.Slash != null && Rig.Slash.Strikes.Count > 0;

        /// <summary>Clip progress covered by the heavy attack: the first strike's wind-up to the last one's follow-through.</summary>
        private (float start, float end) HeavyWindow()
        {
            var strikes = Rig.Slash.Strikes;
            return (strikes[0].start, strikes[strikes.Count - 1].end);
        }

        private const float HeavyRate = 1.3f;

        /// <summary>Length of the heavy attack in seconds: the captured combo at <see cref="HeavyRate"/> speed.</summary>
        public float HeavyDuration()
        {
            if (!HasCapturedSwings) return DefaultDuration(ActionKind.SlashHeavy);
            var (start, end) = HeavyWindow();
            return (end - start) * Rig.Slash.Duration / HeavyRate;
        }

        /// <summary>Seconds after the heavy attack starts at which each of its strikes peaks.</summary>
        public float[] HeavyStrikeTimes()
        {
            if (!HasCapturedSwings) return new[] { DefaultDuration(ActionKind.SlashHeavy) * 0.5f };
            var (start, end) = HeavyWindow();
            var duration = HeavyDuration();
            var times = new float[Rig.Slash.Strikes.Count];
            for (var i = 0; i < times.Length; i++) times[i] = (Rig.Slash.Strikes[i].peak - start) / (end - start) * duration;
            return times;
        }

        /// <summary>Seconds after a kick starts at which its foot is furthest out.</summary>
        public float KickStrikeTime() => Rig != null && Rig.Kick != null ? Rig.Kick.Blow / 0.98f * DefaultDuration(ActionKind.Kick) : 0.12f;

        /// <summary>
        /// The heavy attack: the whole captured sword combo (<see cref="CharacterRig.Slash"/>), wind-up of the first
        /// strike to follow-through of the last. While the hero moves, the legs keep most of the gait so a swing on
        /// the run does not freeze them; both hands keep their grip.
        /// </summary>
        private Pose CapturedHeavy(float t, Pose current)
        {
            var (start, end) = HeavyWindow();
            var pose = Rig.Slash.Sample(Mathf.Lerp(start, end, t));
            pose.FingersR = E(Grip);
            if (ShieldInHand) pose.FingersL = E(Grip);
            return OverGait(pose, current, 0.75f);
        }

        /// <summary>The captured kick comes from a swordsman: without a sword one fist guards and the other arm counters the leg.</summary>
        private static void BareArms(ref Pose pose, float t)
        {
            var swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.44f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.82f, t)));
            pose.ArmL = E(-44f, 10f, -16f);
            pose.ElbowL = E(-112f);
            pose.ArmR = E(L(-38f, 34f, swing), L(-8f, 0f, swing), L(16f, 38f, swing));
            pose.ElbowR = E(L(-104f, -38f, swing));
            pose.WristL = pose.WristR = Quaternion.identity;
            pose.FingersL = pose.FingersR = E(-95f);
        }

        /// <summary>A blow on the move: the trunk strikes and the legs go on walking, by as much as he is moving.</summary>
        private Pose OverGait(Pose pose, Pose current, float most)
        {
            var keepGait = Mathf.Clamp01(_groundSpeed / 1.2f) * most;
            if (keepGait > 0f)
            {
                var legs = Mix(pose, current, keepGait);
                pose.LegL = legs.LegL;
                pose.LegR = legs.LegR;
                pose.KneeL = legs.KneeL;
                pose.KneeR = legs.KneeR;
                pose.AnkleL = legs.AnkleL;
                pose.AnkleR = legs.AnkleR;
                pose.ToesL = legs.ToesL;
                pose.ToesR = legs.ToesR;
                pose.FootFreeL = legs.FootFreeL;
                pose.FootFreeR = legs.FootFreeR;
            }

            return pose;
        }

        /// <summary>Strikes reach full weight within the first 12 % (the wind-up shows) and release over the last 25 %.</summary>
        private static float StrikeWeight(float t) =>
            Mathf.SmoothStep(0f, 1f, t / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, t)));

        /// <summary>
        /// The swing's timing: 0 while winding up (anticipation), then a fast cut that overshoots a little and
        /// settles at 1 (follow-through). <paramref name="start"/> and <paramref name="end"/> bound the cut.
        /// </summary>
        private static float Cut(float t, float start, float end)
        {
            var u = Mathf.Clamp01((t - start) / (end - start));
            const float back = 1.6f; // ease-out-back: the blade and the body carry past the line, then settle
            var v = u - 1f;
            return 1f + (back + 1f) * v * v * v + back * v * v;
        }

        private static float L(float a, float b, float t) => Mathf.LerpUnclamped(a, b, t);

        /// <summary>
        /// One-handed sword. The body leads: hips, then chest, then shoulder, then the wrist snaps the blade
        /// through. Even swings cut flat from the right, coiling the trunk and bending it into the cut; odd swings
        /// come overhead, arching back and folding the trunk forward over the lead leg.
        /// </summary>
        private static Pose SlashLight(float t, int index)
        {
            var c = Cut(t, 0.26f, 0.46f);
            var lag = Cut(t, 0.3f, 0.52f); // arm and wrist trail the trunk by a few hundredths
            if (index % 2 == 0)
            {
                return new Pose
                {
                    Hips = E(0f, L(32f, -30f, c), L(-3f, 4f, c)),
                    Torso = E(L(4f, 24f, c), L(48f, -58f, c), L(-10f, 16f, c)),
                    Head = E(L(-2f, 6f, c), L(-26f, 30f, c), L(6f, -10f, c)),
                    ArmL = E(L(-50f, -12f, c), L(-20f, 10f, c), L(-24f, -42f, c)),
                    ArmR = E(L(-96f, -78f, lag), L(72f, -72f, lag), L(26f, -16f, lag)),
                    ElbowL = E(L(-60f, -78f, c)),
                    ElbowR = E(L(-100f, -4f, lag)),
                    WristR = E(L(38f, -28f, lag), L(-10f, 14f, lag)),
                    FingersL = E(Grip),
                    FingersR = E(Grip),
                    LegL = E(L(-22f, -42f, c), L(-6f, 4f, c)),
                    LegR = E(L(12f, 28f, c)),
                    KneeL = E(L(30f, 58f, c)),
                    KneeR = E(L(18f, 14f, c)),
                    AnkleR = E(L(8f, 26f, c)),
                    ToesR = E(L(-10f, -28f, c)),
                    FootFreeR = 0.15f,
                    HipsOffsetZ = L(-0.04f, 0.16f, c)
                };
            }

            return new Pose
            {
                Hips = E(L(-4f, 10f, c), L(12f, -8f, c)),
                Torso = E(L(-20f, 42f, c), L(14f, -10f, c), L(-4f, 6f, c)),
                Head = E(L(-18f, 14f, c), L(-6f, 4f, c)),
                ArmL = E(L(-64f, -18f, c), 0f, L(-22f, -36f, c)),
                ArmR = E(L(-172f, -42f, lag), L(-4f, -10f, lag), L(10f, -2f, lag)),
                ElbowL = E(L(-48f, -70f, c)),
                ElbowR = E(L(-104f, -4f, lag)),
                WristR = E(L(42f, -34f, lag)),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(L(-20f, -44f, c)),
                LegR = E(L(12f, 30f, c)),
                KneeL = E(L(16f, 62f, c)),
                KneeR = E(L(10f, 18f, c)),
                AnkleR = E(L(10f, 28f, c)),
                ToesR = E(L(-12f, -30f, c)),
                FootFreeR = 0.15f,
                HipsOffsetZ = L(-0.05f, 0.18f, c)
            };
        }

        /// <summary>
        /// Two-handed overhead chop: a long wind-up with the body arched back and the blade over the head, then
        /// the whole trunk folds forward over a deep lunge and the arms follow it down.
        /// </summary>
        private static Pose SlashHeavy(float t)
        {
            var c = Cut(t, 0.36f, 0.56f);
            var lag = Cut(t, 0.4f, 0.6f);
            return new Pose
            {
                Hips = E(L(-6f, 14f, c), L(16f, -6f, c)),
                Torso = E(L(-28f, 52f, c), L(18f, -14f, c), L(-6f, 6f, c)),
                Head = E(L(-24f, 16f, c)),
                Jaw = E(14f * Mathf.Clamp01(c)),
                ArmL = E(L(-170f, -40f, lag), L(18f, 14f, lag), -14f),
                ArmR = E(L(-176f, -44f, lag), L(-6f, -8f, lag), 10f),
                ElbowL = E(L(-90f, -8f, lag)),
                ElbowR = E(L(-90f, -8f, lag)),
                WristL = E(L(40f, -30f, lag)),
                WristR = E(L(40f, -30f, lag)),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(L(-24f, -50f, c)),
                LegR = E(L(16f, 34f, c)),
                KneeL = E(L(22f, 76f, c)),
                KneeR = E(L(8f, 30f, c)),
                AnkleR = E(L(12f, 30f, c)),
                ToesR = E(L(-14f, -32f, c)),
                FootFreeR = 0.15f,
                HipsOffsetZ = L(-0.06f, 0.22f, c)
            };
        }

        /// <summary>Fist pulled back to the hip with the elbow folded, then driven straight out into a lunge (reference pose 4).</summary>
        private static Pose Thrust(float t)
        {
            var push = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 0.45f));
            return new Pose
            {
                Hips = E(0f, Mathf.Lerp(30f, -12f, push)),
                Torso = E(Mathf.Lerp(0f, 16f, push), Mathf.Lerp(26f, -22f, push)),
                Head = E(0f, Mathf.Lerp(-14f, 10f, push)),
                Jaw = E(8f * push),
                ArmL = E(-48f, 20f, -22f),
                ArmR = E(Mathf.Lerp(-20f, -88f, push), Mathf.Lerp(28f, -4f, push), 0f),
                ElbowL = E(-45f),
                ElbowR = E(Mathf.Lerp(-110f, -4f, push)),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(Mathf.Lerp(-12f, -55f, push)),
                LegR = E(Mathf.Lerp(0f, 28f, push)),
                KneeL = E(Mathf.Lerp(15f, 62f, push)),
                KneeR = E(Mathf.Lerp(10f, 6f, push)),
                // Back heel rises: weight on the ball of the trailing foot.
                AnkleR = E(26f * push),
                ToesR = E(-32f * push),
                HipsOffsetZ = Mathf.Lerp(0f, 0.1f, push)
            };
        }

        /// <summary>
        /// A straight right: the back heel turns the hips, the hips the chest and the chest the fist, which lands at a third
        /// of the action with the shoulder up by the chin, while the other fist keeps the guard. The left one mirrors the
        /// trunk and the arms over the same stance: the left foot stays ahead.
        /// </summary>
        private static Pose Punch(float t, bool left)
        {
            var c = Cut(t, 0.12f, 0.44f);
            var lag = Cut(t, 0.15f, 0.46f);
            // The fist comes back to the guard before the body squares up.
            var back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.85f, t));
            var reach = lag * (1f - 0.75f * back);
            var pose = new Pose
            {
                Hips = E(0f, L(14f, -20f, c)),
                Torso = E(L(4f, 14f, c), L(18f, -28f, c), L(-2f, 5f, c)),
                Head = E(L(2f, -4f, c), L(-26f, 40f, c), L(2f, -4f, c)),
                ArmL = E(-46f, 14f, -12f),
                ArmR = E(L(-26f, -88f, reach), L(-14f, 40f, reach), L(14f, 2f, reach)),
                ElbowL = E(-118f),
                ElbowR = E(L(-122f, -8f, reach)),
                FingersL = E(-95f),
                FingersR = E(-95f),
                LegL = E(L(-20f, -34f, c)),
                LegR = E(L(12f, 24f, c)),
                KneeL = E(L(26f, 42f, c)),
                KneeR = E(L(18f, 14f, c)),
                AnkleR = E(L(6f, 24f, c)),
                ToesR = E(L(-6f, -26f, c)),
                FootFreeR = 0.15f,
                HipsOffsetZ = L(0f, 0.08f, c)
            };
            if (!left) return pose;

            var mirrored = MotionClip.Mirror(pose);
            mirrored.Hips = E(0f, L(-10f, 8f, c));
            mirrored.Torso = E(L(4f, 12f, c), L(-22f, 38f, c), L(2f, -4f, c));
            mirrored.LegL = pose.LegL; mirrored.LegR = pose.LegR;
            mirrored.KneeL = pose.KneeL; mirrored.KneeR = pose.KneeR;
            mirrored.AnkleL = pose.AnkleL; mirrored.AnkleR = pose.AnkleR;
            mirrored.ToesL = pose.ToesL; mirrored.ToesR = pose.ToesR;
            mirrored.FootFreeL = pose.FootFreeL; mirrored.FootFreeR = pose.FootFreeR;
            return mirrored;
        }

        /// <summary>Arm cocked back over the shoulder with the elbow folded, then whipped forward; the hand opens on release.</summary>
        private static Pose Throw(float t)
        {
            var release = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 0.4f));
            return new Pose
            {
                Hips = E(0f, Mathf.Lerp(34f, -20f, release)),
                Torso = E(Mathf.Lerp(-10f, 24f, release), Mathf.Lerp(36f, -30f, release)),
                Head = E(-6f, Mathf.Lerp(-20f, 12f, release)),
                Jaw = E(6f * release),
                ArmL = E(-70f, 10f, -20f),
                ArmR = E(Mathf.Lerp(-150f, -110f, release), Mathf.Lerp(30f, -10f, release), 14f),
                ElbowL = E(-20f),
                ElbowR = E(Mathf.Lerp(-120f, -5f, release)),
                WristR = E(Mathf.Lerp(40f, -30f, release)),
                FingersR = E(Mathf.Lerp(Grip, -5f, release)),
                LegL = E(-32f),
                LegR = E(24f),
                KneeL = E(36f),
                KneeR = E(12f),
                AnkleR = E(20f * release),
                ToesR = E(-25f * release)
            };
        }

        /// <summary>From the aim: the drawn string hand opens and springs forward on release.</summary>
        private Pose Shoot(float t, Pose current)
        {
            if (t < 0.25f) _release = 1f;
            var kick = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
            var pose = current;
            pose.ElbowR = E(Mathf.Lerp(-135f, -90f, kick));
            pose.FingersR = E(Mathf.Lerp(-45f, 0f, kick));
            pose.WristR = E(Mathf.Lerp(10f, -15f, kick));
            pose.Head = E(-2f, 0f, -1f * kick) * N(pose.Head);
            return pose;
        }

        /// <summary>Flinch: chest back, head thrown, mouth open, arms out with open hands, knees giving.</summary>
        private static Pose Hurt() => new Pose
        {
            Hips = E(-6f),
            Torso = E(-22f, 8f),
            Head = E(-24f, -10f),
            Jaw = E(16f),
            ArmL = E(-40f, 0f, -45f),
            ArmR = E(-40f, 0f, 45f),
            ElbowL = E(-35f),
            ElbowR = E(-35f),
            WristL = E(20f),
            WristR = E(20f),
            FingersL = E(5f),
            FingersR = E(5f),
            LegL = E(10f),
            LegR = E(-26f),
            KneeL = E(16f),
            KneeR = E(36f),
            HipsOffsetZ = -0.08f
        };

        /// <summary>Deep crouch on bent knees, one forearm resting on the knee, the other hand reaching the ground (reference pose 5).</summary>
        private static Pose Pickup() => new Pose
        {
            Hips = E(0f, 8f),
            Torso = E(30f, -10f),
            Head = E(14f),
            ArmL = E(-45f, 0f, -12f),
            ArmR = E(-50f, -14f, 6f),
            ElbowL = E(-70f),
            ElbowR = E(-15f),
            WristL = E(10f),
            WristR = E(-25f),
            FingersL = E(-30f),
            FingersR = E(-55f),
            LegL = E(-80f),
            LegR = E(-66f),
            KneeL = E(120f),
            KneeR = E(112f),
            // Heels come up a little in a deep squat.
            AnkleL = E(12f),
            AnkleR = E(18f),
            ToesL = E(-14f),
            ToesR = E(-20f),
            HipsOffsetZ = 0.04f
        };

        /// <summary>Shield punched forward, then the sword arm comes up for the counter.</summary>
        private static Pose Parry(float t)
        {
            var counter = Mathf.Clamp01((t - 0.4f) / 0.5f);
            return new Pose
            {
                Hips = E(0f, 16f),
                Torso = E(6f, -24f),
                Head = E(-6f, 14f),
                ArmL = ShieldGuardArm * E(-10f, 0f, 0f),
                ArmR = E(Mathf.Lerp(-25f, -130f, counter), 10f, 24f),
                ElbowL = Quaternion.identity,
                ElbowR = E(Mathf.Lerp(-60f, -20f, counter)),
                WristR = E(Mathf.Lerp(20f, -15f, counter)),
                FingersL = E(Grip),
                FingersR = E(Grip),
                LegL = E(-38f),
                LegR = E(22f),
                KneeL = E(52f),
                KneeR = E(16f),
                AnkleR = E(16f),
                ToesR = E(-20f)
            };
        }

        /// <summary>Squat on landing: knees and elbows take the impact.</summary>
        private static Pose Land() => new Pose
        {
            Torso = E(26f),
            Head = E(-8f),
            Jaw = E(5f),
            ArmL = E(-25f, 0f, -38f),
            ArmR = E(-25f, 0f, 38f),
            ElbowL = E(-40f),
            ElbowR = E(-40f),
            WristL = E(20f),
            WristR = E(20f),
            LegL = E(-50f),
            LegR = E(-44f),
            KneeL = E(88f),
            KneeR = E(80f)
        };

        /// <summary>Arms thrown up the wall, legs tucked.</summary>
        private static Pose ClimbJump() => new Pose
        {
            Torso = E(-10f),
            Head = E(-30f),
            ArmL = E(-178f, 0f, -8f),
            ArmR = E(-178f, 0f, 8f),
            ElbowL = E(-10f),
            ElbowR = E(-10f),
            WristL = E(-20f),
            WristR = E(-20f),
            FingersL = E(-10f),
            FingersR = E(-10f),
            LegL = E(-60f),
            LegR = E(-50f),
            KneeL = E(100f),
            KneeR = E(90f),
            AnkleL = E(30f),
            AnkleR = E(30f),
            HipsOffsetZ = 0.1f
        };

        private static void Blend(Transform joint, Quaternion target, float k)
        {
            if (joint != null) joint.localRotation = Quaternion.Slerp(joint.localRotation, target, k);
        }
    }
}
