using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Player
{
    /// <summary>
    /// Traversal: walk, sprint, jump, climb any steep surface, glide, swim, dodge. Stamina (1000 units a
    /// wheel) limits sprint, climb, glide, swim and aerial aiming, and only refills on the ground or resting in the water.
    /// Running out while swimming never kills: the hero floats until the bar is full (SwimRules).
    /// Climbing up costs full rate, sideways or down half, hanging still is free; rain makes walls slippery.
    /// Falls hurt from 6 m and kill from 30 m, unless the glider is open or the landing is deep water.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class PlayerMotor : MonoBehaviour, IAnimationSource, IVisualOffset
    {
        public enum State
        {
            Grounded,
            Airborne,
            Climbing,
            Gliding,
            Swimming
        }

        public PlayerInputReader Input;
        public ThirdPersonCamera CameraRig;
        public PlayerCharacter Character;
        public PlayerTargeting Targeting;
        private PlayerCombat _combat;
        internal bool ShieldUp => Input.GuardHeld && (_combat == null || _combat.CanGuard);
        /// <summary>The shoulders stay on the target; at a sprint only the view does.</summary>
        private bool FacesTarget => Targeting != null && Targeting.Faced && Pace != Pace.Run;
        public bool BowAiming => _combat != null && _combat.Aiming && !_combat.ClipRunning;
        private void Start() => _combat = GetComponent<PlayerCombat>();

        [Header("Ground")]
        /// <summary>
        /// The keys, or the stick from half tilt on: the pace of the hero's captured walk (about 1.5 m/s), so the feet stay
        /// planted. A lighter tilt walks slower.
        /// </summary>
        [SerializeField] private float walkSpeed = 1.6f;
        /// <summary>The pace of the hero's own walk while nothing keeps the hands busy, or 0: then the shared one.</summary>
        public System.Func<float> OwnWalkSpeed;
        /// <summary>After a tap of the run button, with the stick fully tilted (and the keyboard): the jog of the captured run loop.</summary>
        [SerializeField] private float runSpeed = 4f;
        /// <summary>Stick tilt at which the walk is whole; trotting, the jog blends in from here.</summary>
        [SerializeField] private float walkTilt = 0.5f;
        /// <summary>Steering speed in the air.</summary>
        [SerializeField] private float airSpeed = 4f;
        [SerializeField] private float sprintSpeed = 7f;
        /// <summary>Speeding up to the jog (m/s²): about 0.17 s from standing.</summary>
        [SerializeField] private float acceleration = 23f;
        /// <summary>Speeding up from the jog into the sprint (m/s²).</summary>
        [SerializeField] private float sprintAcceleration = 12f;
        /// <summary>Slowing down when the stick is released or eased (m/s²): a jog stops in under 0.2 s.</summary>
        [SerializeField] private float deceleration = 19f;
        /// <summary>Easing down to a slower pace while still going the same way (m/s²).</summary>
        [SerializeField] private float easing = 12f;
        /// <summary>Fastest body turn standing and at a sprint (degrees/s): pivots on the spot, carves wide at speed.</summary>
        [SerializeField] private float turnRateStanding = 740f;
        [SerializeField] private float turnRateSprinting = 375f;
        /// <summary>Crouched walk, about the pace of the hero's crouched-walk clip.</summary>
        [SerializeField] private float crouchSpeed = 0.9f;
        private const float CrouchHeight = 1.35f;
        private const float CrouchDuration = 0.25f;
        private float _standingHeight, _normalStep;
        private Vector3 _standingCenter;
        private bool _wantsCrouch;
        private readonly Collider[] _overhead = new Collider[8];
        [SerializeField] private float jumpHeight = 1.3f;
        [SerializeField] private float gravity = -22f;

        [Header("Climb")]
        [SerializeField] private float climbSpeed = 2f;
        [SerializeField] private float maxClimbNormalY = 0.55f;

        [Header("Glide")]
        [SerializeField] private float glideSpeed = 7f;
        [SerializeField] private float glideFallSpeed = 1.8f;

        [Header("Stamina per second (wheel = 1000)")]
        [SerializeField] private float sprintCost = 132f;
        [SerializeField] private float climbCost = 114f;
        [SerializeField] private float climbIdleCost = 0f;
        [SerializeField] private float rainClimbFactor = 1.2f;
        [SerializeField] private float rainSlipStamina = 120f;
        [SerializeField] private float focusCost = 300f;
        [SerializeField] private float glideCost = 30f;
        [SerializeField] private float climbJumpCost = 180f;

        [Header("Dodge")]
        [SerializeField] private float dodgeSpeed = 9f;
        [SerializeField] private float dodgeInvulnerable = 0.35f;
        [SerializeField] private float perfectWindow = 0.35f;
        [SerializeField] private float counterSeconds = 2.2f;

        private CharacterController _controller;
        private Vector3 _velocity;
        private Vector3 _external;
        private Vector3 _wallNormal;
        private float _airTime;
        private float _ledgeGrace;
        private float _regrabCooldown;
        private Vector3 _spawnPoint;
        private float _nextSlip;
        private float _dodgeCooldown;
        private float _dodgeTime = -1f;
        private const float DodgeLift = 3.44f;
        private float DodgeDuration => 2f * DodgeLift / -gravity;
        public bool Dodging => Current == State.Airborne && _dodgeTime >= 0f;
        public Vector3 DodgeDirection { get; private set; }
        public float DodgeProgress => Dodging ? Mathf.Clamp01(_dodgeTime / DodgeDuration) : 0f;
        private float _fallStartY;
        private bool _fallTracked;
        /// <summary>Visual lag behind a sudden height change on the ground (a step up or down), easing back to zero.</summary>
        private float _stepLag;
        private float _lastY;
        private bool _wasGrounded;

        /// <summary>
        /// How far the drawn body sits from the transform: down by the controller's skin (the capsule hovers that much
        /// above what it stands on), plus the eased step lag.
        /// </summary>
        public float VisualOffsetY => -_controller.skinWidth + _stepLag;

        /// <summary>True while time is slowed for aiming in the air.</summary>
        public bool Focusing { get; private set; }

        /// <summary>Raised after a perfect dodge (the HUD and the combat react to it).</summary>
        public event System.Action PerfectDodged;
        /// <summary>Raised on touching down, with the height fallen in meters.</summary>
        public event System.Action<float> Landed;
        public event System.Action ClimbJumped;
        /// <summary>Pulled up over a ledge at the top of a climb.</summary>
        public event System.Action Vaulted;

        public State Current { get; private set; } = State.Grounded;

        /// <summary>Effective stance. A low ceiling can hold it down after a request to stand.</summary>
        public bool Crouching { get; private set; }
        /// <summary>Linear progress from standing (0) to crouched (1), shared with the pose.</summary>
        public float CrouchWeight { get; private set; }
        public Vector3 Velocity => _velocity;
        public float MaxGroundSpeed => sprintSpeed;
        /// <summary>Intent before acceleration and alignment limit the first step.</summary>
        public float RequestedGroundSpeed { get; private set; }
        internal Transform RestAt { get; set; }
        public float TurnRequest { get; private set; }
        private bool _brakingTurn;
        // The speed does not follow the body yet: he was circling a target, or landed from a jump facing one.
        private bool _sidestep;
        public bool IsGrounded => Current == State.Grounded;
        public WaterVolume SwimWater { get; private set; }
        /// <summary>In the water without stamina: he only floats until the bar is full.</summary>
        public bool Spent => Current == State.Swimming && Stamina.Exhausted;
        /// <summary>On the ground with the run button held and stamina to spend (the sprint clip plays).</summary>
        public bool Sprinting { get; private set; }
        /// <summary>What the player asks for: the walk, the trot of a tap or the run of a held button. In the water, the three strokes.</summary>
        public Pace Pace { get; private set; }
        private readonly PaceModel _pace = new PaceModel();
        /// <summary>
        /// Set by combat while a full-body clip plays (sword drawn or put away, a basic combo swing): the hero stops and
        /// keeps facing where he faces, so the clip's feet stay where it planted them. Jumping and dodging still work.
        /// </summary>
        public System.Func<bool> Rooted;
        /// <summary>A sword clip has him in the air: a jump or a dodge asked for now waits for the landing.</summary>
        public System.Func<bool> Aloft;
        private bool _jumpWaits, _evadeWaits;
        /// <summary>Ground covered since the last frame by a clip that walks while the hero is rooted (the heavy attack's step).</summary>
        public System.Func<Vector3> RootStep;

        public Locomotion Locomotion
        {
            get
            {
                switch (Current)
                {
                    case State.Airborne: return Locomotion.Airborne;
                    case State.Climbing: return Locomotion.Climbing;
                    case State.Gliding: return Locomotion.Gliding;
                    case State.Swimming: return Locomotion.Swimming;
                    default: return Locomotion.Grounded;
                }
            }
        }

        private StaminaModel Stamina => Character.Stamina;
        private StatBlock Stats => Character.Stats;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _standingHeight = _controller.height;
            _standingCenter = _controller.center;
            _normalStep = _controller.stepOffset;
            _spawnPoint = transform.position;
        }

        public void SetSpawn(Vector3 point) => _spawnPoint = point;

        public void AddImpulse(Vector3 impulse) => _external += impulse;

        public void Respawn() => PlaceAt(_spawnPoint);

        /// <summary>Ground point under the soles: the capsule floats a skin above it.</summary>
        public Vector3 Feet => transform.position + Vector3.down * _controller.skinWidth;

        /// <summary>Stands the hero with the soles on a point, at rest, facing a heading.</summary>
        public void StandAt(Vector3 feet, float yaw)
        {
            PlaceAt(feet + Vector3.up * _controller.skinWidth);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>The hidden hero of the free camera: touches nothing.</summary>
        internal bool Solid { set => _controller.enabled = value; }

        /// <summary>Takes the soles straight to a point, through anything (free camera only).</summary>
        internal void Carry(Vector3 feet, float yaw) =>
            transform.SetPositionAndRotation(feet + Vector3.up * _controller.skinWidth, Quaternion.Euler(0f, yaw, 0f));

        /// <summary>A standing hero has room with the soles on this point.</summary>
        internal bool FitsAt(Vector3 feet)
        {
            var radius = _controller.radius;
            // From above the step height: slopes and low stones are floor, not walls.
            var low = feet + Vector3.up * (radius + _normalStep);
            var high = feet + Vector3.up * Mathf.Max(_standingHeight - radius, radius + _normalStep);
            foreach (var hit in Physics.OverlapCapsule(low, high, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit != _controller && !hit.transform.IsChildOf(transform)) return false;
            return true;
        }

        private void PlaceAt(Vector3 position)
        {
            _controller.enabled = false;
            transform.position = position;
            _wantsCrouch = Crouching = false;
            if (CrouchWeight > 0f && CanStand()) SetCrouchWeight(0f);
            _controller.enabled = true;
            _velocity = Vector3.zero;
            _external = Vector3.zero;
            _dodgeTime = -1f;
            _sidestep = false;
            OwnSteps?.Cancel();
            if (Targeting != null) Targeting.Release();
            _ledgeGrace = 0f;
            _airTime = 0f;
            _fallTracked = false;
            _stepLag = 0f;
            Sliding = false;
            _easedFall = 0f;
            _barkFrame = -10;
            Waving = false;
            _waveHold = 0f;
            EndDive();
            Breath.Refill();
            Current = State.Airborne;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Current == State.Grounded || Current == State.Swimming) Stamina.Tick(dt);
            _regrabCooldown -= dt;
            _dodgeCooldown -= dt;
            _ledgeGrace = Mathf.Max(0f, _ledgeGrace - dt);
            CarryWithFloor(dt);
            UpdateFocus();

            RequestedGroundSpeed = TurnRequest = 0f;
            var moveDir = CameraRelative(Input.Move);
            ReadPace();
            moveDir = TickWave(moveDir, dt);
            if (Current != State.Swimming && Current != State.Climbing && !OverWater)
            {
                var water = WaterVolume.At(transform.position + Vector3.up * 0.5f);
                if (water != null && transform.position.y < water.SurfaceY - 1.2f)
                {
                    _fallTracked = false; // Deep water takes any fall.
                    Current = State.Swimming;
                }
            }

            // Walking off an edge must not expand the capsule into a low lintel.
            if (!IsGrounded && CrouchWeight > 0f && CanStand()) BlendStance(false, dt);
            if (!TickSlide(dt)) switch (Current)
            {
                case State.Grounded: TickGrounded(moveDir, dt); break;
                case State.Airborne: TickAirborne(moveDir, dt); break;
                case State.Climbing: TickClimbing(dt); break;
                case State.Gliding: TickGliding(moveDir, dt); break;
                case State.Swimming: TickSwimming(moveDir, dt); break;
            }

            if (!IsGrounded)
            {
                Sprinting = Crouching = _wantsCrouch = _brakingTurn = false;
                OwnSteps?.Cancel();
            }
            if (Current != State.Swimming)
            {
                SwimWater = null;
                EndDive();
            }
            TickBreath(dt);
            if (Current != State.Airborne) _dodgeTime = -1f;
            if (Current != State.Grounded) _jumpWaits = _evadeWaits = false;
            if (Current != State.Airborne) _ledgeGrace = 0f;
            _external = Vector3.Lerp(_external, Vector3.zero, 1f - Mathf.Exp(-3f * dt));
            if (transform.position.y < -30f) Respawn();
            SmoothSteps(dt);
            RememberFloor();
        }

        /// <summary>
        /// The controller pops up steps (and snaps down them) in one frame. More height change than the slope allows
        /// becomes a lag of the drawn body that eases out, so the hero steps instead of teleporting.
        /// </summary>
        private void SmoothSteps(float dt)
        {
            var y = transform.position.y;
            var grounded = Current == State.Grounded;
            if (grounded && _wasGrounded && dt > 0f)
            {
                var flat = new Vector3(_velocity.x, 0f, _velocity.z).magnitude;
                var allowed = flat * dt * 1.25f + 0.01f; // about a 50° slope
                var dy = y - _lastY;
                if (Mathf.Abs(dy) > allowed) _stepLag -= dy - Mathf.Sign(dy) * allowed;
            }
            else if (!grounded)
            {
                _stepLag = Mathf.MoveTowards(_stepLag, 0f, 4f * dt);
            }

            _stepLag = Mathf.Clamp(Mathf.Lerp(_stepLag, 0f, 1f - Mathf.Exp(-14f * dt)), -0.5f, 0.5f);
            _lastY = y;
            _wasGrounded = grounded;
        }

        /// <summary>Out of stamina there is only the walk, however the button is pressed, until the bar is full again.</summary>
        private void ReadPace()
        {
            var able = !Stamina.Exhausted;
            var swims = Current == State.Swimming;
            var paced = swims || Current is State.Grounded or State.Airborne;
            // In the water the crouch button dives; it is no wish to slow down.
            if (Input.CrouchPressed && !swims) _pace.Settle();
            if (Input.GameplayBlocked)
            {
                _pace.Drop();
                Pace = Pace.Walk;
                return;
            }

            var moving = Input.Move.sqrMagnitude > 0.01f || Diving && Mathf.Abs(Input.Rise) > 0.1f;
            Pace = _pace.Tick(Input.Sprint, moving, able, paced, PlayerInputReader.PresentationDelta);
            if (Input.ScriptedPace is not { } scripted) return;
            // No tap stands behind a scripted trot, so it does not get him up from a crouch.
            if (scripted == Pace.Trot && !swims && (_wantsCrouch || Input.CrouchPressed)) scripted = Pace.Walk;
            Pace = able && paced ? scripted : Pace.Walk;
        }

        private Vector3 CameraRelative(Vector2 input)
        {
            var yaw = CameraRig != null ? CameraRig.Yaw : 0f;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            return rot * new Vector3(input.x, 0f, input.y);
        }

        private float SpeedFactor()
        {
            var factor = Stats.Multiplier(StatId.MoveSpeedPercent);
            var atmosphere = AtmosphereController.Current;
            if (atmosphere != null && atmosphere.Clock.IsCreatureNight) factor *= Stats.Multiplier(StatId.NightSpeedPercent);
            return factor;
        }

        // Only the upper hemisphere travels when standing. Include the controller
        // skin, skip triggers and the hero's own colliders, and leave the floor out.
        private bool CanStand(Vector3 ahead = default)
        {
            if (CrouchWeight <= 0f) return true;
            var radius = _controller.radius;
            var top = ahead + transform.TransformPoint(_standingCenter + Vector3.up * (_standingHeight * 0.5f - radius));
            var from = top - Vector3.up * (_standingHeight - _controller.height);
            var count = Physics.OverlapCapsuleNonAlloc(from, top, radius + Mathf.Max(0f, _controller.skinWidth - 0.003f),
                _overhead, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var hit = _overhead[i];
                if (hit == _controller || hit.transform.IsChildOf(transform)) continue;
                if (!Physics.GetIgnoreLayerCollision(gameObject.layer, hit.gameObject.layer)) return false;
            }
            return count < _overhead.Length;
        }

        private void BlendStance(bool low, float dt)
        {
            var weight = Mathf.MoveTowards(CrouchWeight, low ? 1f : 0f, dt / CrouchDuration);
            if (weight != CrouchWeight) SetCrouchWeight(weight);
        }

        private void SetCrouchWeight(float weight)
        {
            CrouchWeight = weight;
            var low = Mathf.Min(_standingHeight, Mathf.Max(CrouchHeight, 2f * _controller.radius));
            var height = Mathf.SmoothStep(_standingHeight, low, weight);
            // Keep center.y - height / 2 unchanged. Resize before Move refreshes
            // isGrounded, without disabling the controller or offsetting the body.
            _controller.height = height;
            _controller.center = _standingCenter + Vector3.up * ((height - _standingHeight) * 0.5f);
            if (weight <= 0f && _controller.stepOffset != _normalStep) _controller.stepOffset = _normalStep;
        }

        private void CrouchStep(Vector3 horizontal, float dt)
        {
            // The controller raises its side sweep by stepOffset. With the usual
            // 40 cm step it can snag the near edge of an otherwise passable beam.
            // Limit this only near low cover, keeping stairs usable elsewhere.
            if (CrouchWeight <= 0f || horizontal.sqrMagnitude < 0.001f) return;
            var lead = horizontal.normalized * (0.09f + horizontal.magnitude * dt);
            var step = CanStand(lead) ? _normalStep : Mathf.Min(_normalStep, 0.025f);
            if (_controller.stepOffset != step) _controller.stepOffset = step;
        }

        private void TickGrounded(Vector3 moveDir, float dt)
        {
            if (!_controller.isGrounded && _wasGrounded && !Input.JumpPressed && !Input.DodgePressed)
            {
                // The step probe already missed. Fall immediately but keep the jump window off a ledge.
                BeginFall();
                Current = State.Airborne;
                _airTime = 0f;
                _ledgeGrace = 0.14f;
                TickAirborne(moveDir, dt);
                return;
            }

            var locked = Targeting != null && Targeting.Target != null;
            var evade = Input.DodgePressed || ((locked || Targeting != null && Targeting.Passing) && Input.JumpPressed && !ShieldUp);
            var jump = !evade && Input.JumpPressed && !ShieldUp;
            if (Aloft != null && Aloft())
            {
                _evadeWaits |= evade;
                _jumpWaits |= jump;
                evade = jump = false;
            }
            else
            {
                evade |= _evadeWaits;
                jump = !evade && (jump || _jumpWaits);
                _evadeWaits = _jumpWaits = false;
            }
            var dodge = evade && _dodgeCooldown <= 0f;
            if (Input.CrouchPressed) _wantsCrouch = !_wantsCrouch;
            // A stand toggle stays pending under a beam. Never queue a jump,
            // dodge or sprint that could fire unexpectedly on the other side.
            var hurries = (Pace != Pace.Walk || Waving) && moveDir.sqrMagnitude > 0.01f;
            var rising = !_wantsCrouch || jump || dodge || hurries;
            var room = !rising || CanStand();
            if (room && (jump || dodge)) _wantsCrouch = false;
            Crouching = _wantsCrouch || !room;
            // Read the intended direction before a sword clip freezes the feet.
            if (dodge && room)
            {
                BlendStance(false, dt);
                Dodge(moveDir, dt);
                return;
            }

            // The run button sets the pace (PaceModel) and the tilt of the stick how much of it: a light tilt never trots.
            var tilt = Mathf.Clamp01(moveDir.magnitude);
            var own = OwnWalkSpeed != null ? OwnWalkSpeed() : 0f;
            var walk = own > 0f ? own : walkSpeed;
            var rooted = Rooted != null && Rooted();
            if (hurries && room && !rooted) Crouching = _wantsCrouch = false;
            var target = Crouching ? crouchSpeed * tilt
                : Pace == Pace.Walk || tilt <= walkTilt ? walk * Mathf.Min(1f, tilt / walkTilt)
                : Mathf.Lerp(walk, runSpeed, (tilt - walkTilt) / (1f - walkTilt));
            Sprinting = false;
            if (rooted)
            {
                moveDir = Vector3.zero;
                tilt = 0f;
                target = 0f;
            }
            else if ((Pace == Pace.Run || Waving) && tilt > 0.1f && room)
            {
                Sprinting = Waving || Stamina.Drain(sprintCost * Stats.CostFactor(StatId.SprintCostReduction) * dt);
                target = Sprinting ? sprintSpeed * (Waving ? WaveRun.SpeedFactor : 1f) : walk * Mathf.Min(1f, tilt / walkTilt);
            }

            if (RestAt != null && Input.GameplayBlocked) Face(RestAt.position - transform.position, dt, 465f);
            BlendStance(Crouching, dt);
            target *= SpeedFactor() * World.Region.LooseProps.Yield;
            RequestedGroundSpeed = target;

            var horizontal = new Vector3(_velocity.x, 0f, _velocity.z);
            var current = horizontal.magnitude;
            var wanted = tilt > 0.01f ? moveDir / tilt : Vector3.zero;
            // Sprinting, the hero turns his back and runs where the stick points; only the view stays on the target.
            var squared = BowAiming || locked && Targeting.Faced && !Sprinting;
            if (squared || tilt < 0.01f) _brakingTurn = false;
            // Just out of it the hero still travels sideways or backwards. He keeps going that way while the body turns to it;
            // carried over to where he faces, the speed would throw him at the enemy.
            if (squared) _sidestep = true;
            else if (current < 0.4f || Vector3.Dot(horizontal, Flat(transform.forward)) > 0.995f * current) _sidestep = false;
            var stepped = StepsOwnWay(wanted, tilt > 0.01f ? target : 0f, own, squared || rooted || jump, dt, ref horizontal);
            if (stepped) { }
            else if (_sidestep && !squared)
            {
                if (tilt > 0.01f)
                {
                    TurnRequest = Vector3.SignedAngle(Flat(transform.forward), wanted, Vector3.up);
                    Face(wanted, dt, turnRateStanding);
                }

                horizontal = Vector3.MoveTowards(horizontal, wanted * target, (target > current ? acceleration : deceleration) * dt);
            }
            else if (squared)
            {
                // Strafing: the velocity follows the stick directly while the body faces the target.
                var rate = target > current ? acceleration : deceleration;
                horizontal = Vector3.MoveTowards(horizontal, wanted * target, rate * dt);
            }
            else
            {
                // The hero runs where the body faces and the body turns toward the stick, quickly when slow and in
                // wide arcs at a sprint. Facing far from the stick, he slows down to pivot instead of moonwalking.
                if (tilt > 0.01f)
                {
                    // Brake on the old bearing before pivoting. Turning a full-speed velocity
                    // through 180 degrees in place makes the feet skid across the whole arc.
                    var facing = Vector3.Dot(Flat(transform.forward), wanted);
                    TurnRequest = Vector3.SignedAngle(Flat(transform.forward), wanted, Vector3.up);
                    var pivot = Mathf.InverseLerp(-0.55f, -0.95f, facing) * Mathf.InverseLerp(1.4f, 4f, current);
                    var strolls = own > 0f && current > 0.5f && OwnSteps != null && OwnSteps.Walking && Pace == Pace.Walk && !Crouching;
                    Face(wanted, dt, strolls ? StepModel.Bends : Mathf.Lerp(turnRateStanding, turnRateSprinting, current / sprintSpeed) * (1f - pivot * 0.68f));
                    var align = Vector3.Dot(Flat(transform.forward), wanted);
                    // Finish braking on a reversal before driving across the
                    // planted foot. Preserve running arcs and small corrections.
                    if (facing < -0.82f && current > 1.45f) _brakingTurn = true;
                    if (align > 0.62f) _brakingTurn = false;
                    target *= _brakingTurn ? Mathf.InverseLerp(0.01f, 0.62f, align) : Mathf.InverseLerp(strolls ? -1f : -0.5f, 0.4f, align);
                }

                // From the run to the trot or the walk he runs the speed out, instead of braking as for a stop or a turn.
                var eases = tilt > 0.1f && !rooted && !_brakingTurn && Vector3.Dot(Flat(transform.forward), wanted) > 0.9f;
                var rate = target > current ? (current >= runSpeed ? sprintAcceleration : acceleration)
                    : eases ? easing : deceleration * (tilt > 0.1f && target < 0.2f ? 1.5f : 1f);
                horizontal = Flat(transform.forward) * Mathf.MoveTowards(current, target, rate * dt);
            }

            _velocity = new Vector3(horizontal.x, -2f, horizontal.z);

            if (jump && room)
            {
                _velocity.y = Mathf.Sqrt(2f * jumpHeight * -gravity) + gravity * dt * 0.5f;
                BeginFall();
                Current = State.Airborne;
                _airTime = 0f;
            }
            else if (TryStartClimb(moveDir))
            {
                return;
            }

            if (BowAiming) Face(CameraRelative(Vector2.up), dt);
            else if (squared && Targeting.Target != null)
            {
                // Strafe around the target, always facing it.
                var to = Targeting.Target.transform.position - transform.position;
                to.y = 0f;
                Face(to.normalized, dt);
            }

            if (Current != State.Grounded)
            {
                var flags = _controller.Move((_velocity + _external) * dt);
                if ((flags & CollisionFlags.Above) != 0) _velocity.y = Mathf.Min(0f, _velocity.y);
                return;
            }

            RefuseBark(ref horizontal);
            _velocity.x = horizontal.x;
            _velocity.z = horizontal.z;
            CrouchStep(horizontal, dt);
            var previous = transform.position;
            var contacts = MoveOnFoot((_velocity + _external) * dt + ClipStep(rooted));
            if (!_controller.isGrounded) SnapToGround();
            if (dt > 0.0001f && _external.sqrMagnitude < 0.01f)
            {
                var displacement = transform.position - previous;
                displacement.y = 0f;
                _relativeVelocity = Vector3.ClampMagnitude(displacement / dt, horizontal.magnitude);
                _relativeVelocity.y = _velocity.y;
                _measured = true;
            }
            if (stepped) OwnSteps.Held((contacts & CollisionFlags.Sides) != 0 && _relativeVelocity.x * horizontal.x + _relativeVelocity.z * horizontal.z < 0.4f * horizontal.sqrMagnitude, dt);
            // Cancel the blocked component of a stride against a wall, preserving
            // the tangent when sliding along it. Knockback is handled independently.
            if ((contacts & CollisionFlags.Sides) != 0 && dt > 0.0001f && _external.sqrMagnitude < 0.01f)
            {
                var actual = _relativeVelocity;
                _velocity.x = actual.x;
                _velocity.z = actual.z;
            }
        }

        // The clip's own step, not a stride of the gait: it stays out of the measured speed. It never walks off an edge.
        private Vector3 ClipStep(bool rooted)
        {
            var step = RootStep?.Invoke() ?? Vector3.zero;
            if (!rooted || step.sqrMagnitude < 1e-10f) return Vector3.zero;
            var ahead = transform.position + Vector3.up * 0.5f + step.normalized * (_controller.radius * 0.9f);
            return Physics.Raycast(ahead, Vector3.down, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? step : Vector3.zero;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        /// <summary>
        /// Running down a slope or over a crest the capsule outruns the ground and would take off; within a step's
        /// height of walkable ground it is pulled back down onto it.
        /// </summary>
        private void SnapToGround()
        {
            var radius = _controller.radius * 0.95f;
            var origin = transform.position + Vector3.up * (_controller.radius + 0.05f);
            var reach = _controller.stepOffset + 0.1f;
            if (!Physics.SphereCast(origin, radius, Vector3.down, out var hit, reach + 0.05f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return;
            if (Vector3.Angle(hit.normal, Vector3.up) > _controller.slopeLimit + 5f) return;
            _controller.Move(Vector3.down * (hit.distance + 0.02f));
        }

        // A short, committed hop. Keeping its horizontal momentum separate
        // from knockback lets the player catch their weight on the leading boot.
        private void Dodge(Vector3 moveDir, float dt)
        {
            _dodgeCooldown = 0.45f;
            DodgeDirection = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : -transform.forward;
            _velocity.y = DodgeLift + gravity * dt * 0.5f;
            BeginFall();
            Current = State.Airborne;
            _airTime = _dodgeTime = _ledgeGrace = 0f;
            Character.Health.MakeInvulnerable(dodgeInvulnerable);

            foreach (var enemy in EnemyBrain.Active)
            {
                if (!enemy.IsWindingUp || enemy.WindupRemaining > perfectWindow) continue;
                if ((enemy.transform.position - transform.position).sqrMagnitude > enemy.DodgeReach * enemy.DodgeReach) continue;
                Character.Health.MakeInvulnerable(1f);
                Character.StartCounter(counterSeconds);
                GameFeel.SlowMotion(0.25f, counterSeconds * 0.6f);
                PerfectDodged?.Invoke();
                break;
            }

            MoveDodge(dt);
        }

        private void MoveDodge(float dt)
        {
            // Sample at mid-step. The last third brakes into ground motion.
            var phase = (_dodgeTime + dt * 0.5f) / DodgeDuration;
            var speed = dodgeSpeed * (0.89f + 0.11f * Mathf.SmoothStep(0f, 1f, phase * 6f)
                - 0.88f * Mathf.SmoothStep(0f, 1f, (phase - 0.41f) / 0.59f));
            _velocity.x = DodgeDirection.x * speed;
            _velocity.z = DodgeDirection.z * speed;
            _dodgeTime += dt;
            var previous = transform.position;
            var flags = _controller.Move((_velocity + _external) * dt);
            if (BowAiming || Targeting != null && Targeting.Faced) _sidestep = true;
            if (BowAiming) Face(CameraRelative(Vector2.up), dt);
            else if (Targeting != null && Targeting.Faced)
                Face(Targeting.Target.transform.position - transform.position, dt);

            if ((flags & CollisionFlags.Above) != 0) _velocity.y = Mathf.Min(0f, _velocity.y);
            if ((flags & CollisionFlags.Sides) != 0 && dt > 0f)
            {
                var actual = (transform.position - previous) / dt - _external;
                _velocity.x = actual.x;
                _velocity.z = actual.z;
            }
            if ((flags & CollisionFlags.Below) != 0 && _velocity.y <= 0f)
            {
                // A slope can meet the feet early. Do not coast off on a blocked stride.
                var carry = Vector3.ClampMagnitude(new Vector3(_velocity.x, 0f, _velocity.z), 1.4f);
                _velocity.x = carry.x;
                _velocity.z = carry.z;
                Land();
            }
        }

        /// <summary>Drawing the bow in the air slows time while stamina lasts.</summary>
        private void UpdateFocus()
        {
            var airborne = Current == State.Airborne || Current == State.Gliding;
            var wants = airborne && Input.FocusHeld && Character.Bow != null && Stamina.CanSpend && HeightAboveGround() > 1.5f;
            if (wants && !Stamina.Drain(focusCost * Time.unscaledDeltaTime)) wants = false;
            if (wants != Focusing)
            {
                Focusing = wants;
                GameFeel.SetFocus(wants);
            }
        }

        private float HeightAboveGround()
        {
            return Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out var hit, 50f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.distance - 0.2f
                : 50f;
        }

        private void BeginFall()
        {
            if (_fallTracked) return;
            _fallTracked = true;
            _fallStartY = transform.position.y;
        }

        private void TickAirborne(Vector3 moveDir, float dt)
        {
            Crouching = false;
            _airTime += dt;
            _velocity.y += gravity * dt;
            if (Dodging)
            {
                _fallStartY = Mathf.Max(_fallStartY, transform.position.y);
                // Only over a drop does another press open the glider: a finger's width off the ground it would just end the fight.
                if (_dodgeTime < DodgeDuration + 0.052f && !(Input.JumpPressed && _airTime > 0.1f && HeightAboveGround() > 1.5f))
                {
                    MoveDodge(dt);
                    return;
                }
                // A dodge can leave a ledge. Hand the body back to normal flight.
                _dodgeTime = -1f;
            }
            if (_fallTracked) _fallStartY = Mathf.Max(_fallStartY, transform.position.y);

            var horizontal = new Vector3(_velocity.x, 0f, _velocity.z);
            // Keep some of the takeoff momentum on release. Deliberate steering still
            // responds at full rate, including a reversal while crossing a gap.
            // A walker's hop steers at half the speed; the momentum of a run is kept, whatever the button does meanwhile.
            var walks = Pace == Pace.Walk;
            var push = walks ? Vector3.ClampMagnitude(moveDir / walkTilt, 1f) : moveDir;
            var target = push * Mathf.Max(walks ? airSpeed * walkTilt : airSpeed, horizontal.magnitude);
            horizontal = Vector3.MoveTowards(horizontal, target, (moveDir.sqrMagnitude < 0.01f ? 4.5f : 10f) * dt);
            _velocity = new Vector3(horizontal.x, _velocity.y, horizontal.z);

            if (Input.JumpPressed && _ledgeGrace > 0f && !ShieldUp && CanStand())
            {
                _velocity.y = Mathf.Sqrt(2f * jumpHeight * -gravity) + gravity * dt * 0.5f;
                _ledgeGrace = _airTime = 0f;
            }
            else if (Input.JumpPressed && _airTime > 0.1f && Stamina.CanSpend && CanStand()
                     && (Targeting == null || Targeting.Target == null || HeightAboveGround() > 1.5f))
            {
                Current = State.Gliding;
                _fallTracked = false;
                MoveInAir(moveDir, dt);
                return;
            }

            if (TryStartClimb(moveDir, JumpGrasp)) return;
            MoveInAir(moveDir, dt);
        }

        // Exactly one controller displacement per tick, including deployment and
        // release of the glider. The body follows the trajectory, not a sudden
        // stick reversal while the hero is still travelling the other way.
        private void MoveInAir(Vector3 moveDir, float dt)
        {
            var travel = new Vector3(_velocity.x, 0f, _velocity.z);
            if (BowAiming || FacesTarget) _sidestep = true;
            if (BowAiming) Face(CameraRelative(Vector2.up), dt);
            else if (FacesTarget)
                Face(Targeting.Target.transform.position - transform.position, dt);
            else
                Face(travel.sqrMagnitude > 0.16f ? travel : moveDir, dt, 460f);
            var flags = _controller.Move((_velocity + _external) * dt);
            if ((flags & CollisionFlags.Above) != 0) _velocity.y = Mathf.Min(0f, _velocity.y);
            if ((flags & CollisionFlags.Below) != 0 && _velocity.y <= 0f) Land();
        }

        private void TickGliding(Vector3 moveDir, float dt)
        {
            var lift = UpdraftZone.LiftAt(transform.position);
            _velocity.y = lift > 0f
                ? Mathf.MoveTowards(_velocity.y, lift, 18f * dt)
                : Mathf.MoveTowards(_velocity.y, -glideFallSpeed, 12f * dt);

            var forward = moveDir.sqrMagnitude > 0.01f ? moveDir : transform.forward * 0.6f;
            var horizontal = Vector3.MoveTowards(new Vector3(_velocity.x, 0f, _velocity.z), forward * glideSpeed, 6f * dt);
            _velocity = new Vector3(horizontal.x, _velocity.y, horizontal.z);

            // Gliding resets the fall: landing under an open glider never hurts.
            _fallTracked = false;
            _easedFall = 0f;

            var cost = glideCost * (lift > 0f ? 0.5f : 1f);
            if (Input.JumpPressed || !Stamina.Drain(cost * dt))
            {
                BeginFall();
                Current = State.Airborne;
                _airTime = 1f;
                MoveInAir(moveDir, dt);
                return;
            }

            if (TryStartClimb(moveDir)) return;

            MoveInAir(moveDir, dt);
        }

        private void TickSwimming(Vector3 moveDir, float dt)
        {
            var water = WaterVolume.At(transform.position + Vector3.up * 1f);
            if (water == null)
            {
                // A rising bank has already caught the controller. Go straight to
                // wading instead of playing one airborne frame between the steps.
                Current = _controller.isGrounded ? State.Grounded : State.Airborne;
                if (IsGrounded) TickGrounded(moveDir, dt);
                return;
            }

            if (Diving || Input.Rise < -0.5f && !Spent)
            {
                TickDiving(water, dt);
                return;
            }

            var tilt = Mathf.Clamp01(moveDir.magnitude);
            var stroke = SwimRules.Stroke(Pace, tilt);
            var moving = moveDir.sqrMagnitude > 0.01f && PayStroke(stroke, dt);
            var wish = moving ? moveDir / tilt * (SwimRules.Speed(stroke, tilt, false) * Stats.Multiplier(StatId.SwimSpeedPercent)) : Vector3.zero;

            if (moving && TryStartClimb(moveDir)) return;

            SwimWater = water;
            var floatY = water.SurfaceY - 1.4f;
            var vertical = Mathf.Clamp((floatY - transform.position.y) * 4f, -3f, 3f);
            // Let drag decelerate the swimmer and keep the upper body turning
            // through a reversal of the stick.
            var planar = new Vector3(_velocity.x, 0f, _velocity.z);
            _velocity = Vector3.MoveTowards(planar, wish, dt * (moving ? 13f : 9.5f)) + Vector3.up * vertical;
            Face(wish, dt, 368f);
            _controller.Move((_velocity + _external) * dt);
        }

        /// <summary>
        /// Pays for a moment of swimming. False with the bar empty, and from then on until it is full again. No words on the screen
        /// for it: the owner wants only the bar to tell.
        /// </summary>
        private bool PayStroke(Pace stroke, float dt)
        {
            return Stamina.Drain(SwimRules.Cost(stroke) * Stats.CostFactor(StatId.SwimCostReduction) * dt);
        }

        /// <summary>How much farther than on foot (m) he takes hold when he jumps at a wall: a foot of rock that slopes or a ledge at
        /// the shins keeps the chest away from it.</summary>
        private const float JumpGrasp = 0.22f;

        private bool TryStartClimb(Vector3 moveDir, float farther = 0f)
        {
            if (_regrabCooldown > 0f || moveDir.sqrMagnitude < 0.01f || !Stamina.CanSpend) return false;
            if (World.Region.Indoors.House(transform.position) || World.Region.Doorways.Bars(transform.position)) return false;
            var chest = transform.position + Vector3.up * 1.1f;
            if (!FindWall(chest, moveDir.normalized, _controller.radius + 0.25f + farther, out var hit)) return false;
            if (Vector3.Dot(moveDir.normalized, -hit.normal) < 0.5f) return false;
            // A living body is no wall, however tall.
            if (hit.collider is CharacterController || hit.collider.GetComponentInParent<EnemyBrain>() != null) return false;
            // Facing an enemy or behind the shield he keeps his feet on the ground; falling, he still grabs on.
            if (IsGrounded && (ShieldUp || Targeting != null && Targeting.Target != null && Pace != Pace.Run)) return false;
            // The leaf of a door that stands open is still a door.
            if (hit.collider.GetComponentInParent<World.Region.ClosedToHands>() != null) return false;
            if (CrouchWeight > 0f)
            {
                // Climbing uses the full-height capsule for chest probes and vaults.
                if (CanStand()) Crouching = _wantsCrouch = false;
                return false;
            }

            _wallNormal = hit.normal;
            _wallTurn = Vector3.zero;
            _pullingUp = false;
            _climbImpulse = _nextSlip = 0f;
            _velocity = Vector3.zero;
            _fallTracked = false;
            Current = State.Climbing;
            return true;
        }

        private bool FindWall(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                hit = default;
                return false;
            }

            return Physics.Raycast(origin, direction.normalized, out hit, distance, Physics.DefaultRaycastLayers,
                       QueryTriggerInteraction.Ignore) &&
                   Mathf.Abs(hit.normal.y) < maxClimbNormalY &&
                   hit.collider.GetComponentInParent<World.Region.NoHolds>() == null;
        }

        private void Detach(Vector3 push)
        {
            _velocity = push;
            Current = State.Airborne;
            _airTime = 0.2f;
            _regrabCooldown = 0.5f;
        }

        private void Land()
        {
            bool gliding = Current == State.Gliding;
            var descent = Mathf.Min(0f, _velocity.y);
            _velocity.y = -2f;
            _airTime = 0f;
            Current = State.Grounded;
            if (gliding)
            {
                // Soft contact under the canopy, regardless of the drop before opening it.
                var equivalentDrop = descent * descent / Mathf.Max(0.1f, -2f * gravity);
                Landed?.Invoke(Mathf.Min(1f, equivalentDrop));
                return;
            }
            if (!_fallTracked) return;
            _fallTracked = false;
            var meters = _fallStartY - transform.position.y;
            Landed?.Invoke(meters);
            var damage = DamageRules.FallDamage(meters - _easedFall);
            _easedFall = 0f;
            if (damage <= 0) return;
            GameFeel.AddTrauma(0.4f);
            if (damage == int.MaxValue)
            {
                Character.AddLog("Queda fatal.");
                Character.Health.TakeDamage(9999f, Element.None, fixedDamage: true);
                return;
            }

            Character.AddLog($"Queda de {meters:0} m.");
            Character.Health.TakeDamage(damage, Element.None, fixedDamage: true);
        }

        /// <summary>Turns the body toward a direction: eases in like a spring, never faster than <paramref name="maxRate"/> degrees/s.</summary>
        private void Face(Vector3 moveDir, float dt, float maxRate = 720f)
        {
            moveDir.y = 0f;
            if (moveDir.sqrMagnitude < 0.0001f) return;
            var target = Quaternion.LookRotation(moveDir, Vector3.up);
            var angle = Quaternion.Angle(transform.rotation, target);
            var step = Mathf.Min(angle * (1f - Mathf.Exp(-14f * dt)), maxRate * dt);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, step);
        }
    }
}
