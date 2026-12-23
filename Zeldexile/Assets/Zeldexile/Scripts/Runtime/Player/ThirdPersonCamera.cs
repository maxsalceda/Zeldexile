using UnityEngine;
using Zeldexile.Combat;

namespace Zeldexile.Player
{
    /// <summary>Orbit camera behind the character, with collision so it never goes through cliffs.</summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        public Transform Target;
        public PlayerInputReader Input;
        public PlayerTargeting Targeting;

        [SerializeField] private float distance = 5.35f;
        [SerializeField] private float pivotHeight = 1.7f;
        [SerializeField] private float sensitivity = 1.6f;
        [SerializeField] private float minPitch = -35f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField] private float collisionRadius = 0.3f;
        [SerializeField] private float shoulderOffset = 0.6f;

        [Header("Zoom")]
        [SerializeField] private float minDistance = 1.2f;
        [SerializeField] private float maxDistance = 12f;
        [SerializeField] private float zoomStep = 0.9f;
        [SerializeField] private float zoomSmoothing = 10f;

        private float _yaw;
        private float _pitch = 10.5f;
        private float _currentDistance;
        /// <summary>Distance chosen with the wheel; <see cref="distance"/> eases toward it.</summary>
        private float _targetDistance;
        /// <summary>Height the camera follows: eased, so steps and the controller's snaps never jolt the view.</summary>
        private float _followY = float.NaN;
        private PlayerMotor _motor;
        private Camera _view;
        private float _baseFov;
        private Vector3 _lead;
        private float _heightOffset;
        private float _impact;
        private float _impactTime;

        private float _aim, _swimZoom, _flying;
        private float _waterOrbit;
        // Underwater: how far the view has followed the hero down, and the orbit that keeps the lens under the surface.
        private const float DivingMinPitch = -72f, AboveWater = 0.18f, UnderWater = 0.42f;
        private float _submerge, _diveOrbit = 90f;
        private float _lastSurface = float.NaN;
        public float Pitch => _pitch;
        public float Yaw => _yaw;
        public float Distance => distance;

        /// <summary>Turns the orbit at once, for a hero that was placed somewhere else.</summary>
        public void Face(float yaw)
        {
            _yaw = yaw;
            _followY = float.NaN;
            _tracking = false;
        }

        /// <summary>Brings the orbit back behind the hero; moving the view by hand interrupts it.</summary>
        public void Recenter()
        {
            // A drawn bow is aimed by hand.
            if (_motor != null && _motor.BowAiming) return;
            _centring = 0.6f;
            _behind = Target.eulerAngles.y;
        }

        /// <summary>With the bow drawn, the middle of the view has had time to reach the locked creature.</summary>
        internal bool OnTarget => _framed == null || _sighting > 0.3f && _pitch > _waterOrbit - 2f;

        /// <summary>How far up the view may look (degrees): more with the bow, for what stands on a cliff, and more under water.</summary>
        private float Lowest => Mathf.Lerp(Mathf.Lerp(minPitch, Characters.BowPose.Highest, _aim), DivingMinPitch, _submerge);
        private float _centring, _behind;
        // The creature the view is on, for how long, and for how long the bow has been sighting it.
        private Combat.EnemyBrain _framed;
        private float _framing, _sighting;

        // Trunks and light camp poles may pass between the eye and the hero without
        // pulling the view in. Keep them solid at the lens itself.
        // Never filter walls, cliffs, bridge decks or low ceilings.
        private readonly RaycastHit[] _obstructions = new RaycastHit[16];
        private readonly Collider[] _nearby = new Collider[12];
        internal System.Collections.Generic.HashSet<Collider> IslandCutouts;
        private System.Collections.Generic.HashSet<Collider> Cutouts =>
            IslandCutouts ?? Gameplay.RegionWorld.Current?.CameraCutouts;
        private float _freeShoulder = 1f;
        private float _inside, _duel;
        private float _visit, _visitYaw, _visitShift, _visitSide;
        private Transform _visitFor;
        private Vector3 _lastPivot, _lastBack, _detour;
        private bool _tracking;

        /// <summary>Which side of the hero and of what they visit has room for the lens: the nearest one, unless a wall, a cart
        /// or a tent is in the way there and not on the other.</summary>
        private float VisitSide(Vector3 to, float nearest)
        {
            var center = Target.position + Vector3.up * 1.04f;
            var place = Target.position + to + Vector3.up * 1.35f;
            var aspect = 0.54f * Mathf.Clamp(_view != null ? _view.aspect : 1.78f, 1.2f, 1.85f);
            float Room(float side)
            {
                var turn = Quaternion.Euler(5.8f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - side * 74f, 0f);
                var lateral = turn * Vector3.right * (side * Mathf.Min(0.94f, to.magnitude * 0.48f) + aspect);
                var length = lateral.magnitude;
                var free = length < 0.001f ? 1f : Clearance(center, lateral / length, length, collisionRadius) / length;
                var pivot = center + lateral * free;
                var back = Clearance(pivot, turn * Vector3.back, 3.68f, collisionRadius);
                var sight = place - (pivot + turn * Vector3.back * back);
                var seen = Clearance(place - sight, sight.normalized, Mathf.Max(0f, sight.magnitude - 0.35f), 0.05f) >= sight.magnitude - 0.40f;
                return free + back + (seen ? 1.2f : 0f);
            }
            return Room(-nearest) > Room(nearest) + 0.8f ? -nearest : nearest;
        }

        private float Clearance(Vector3 from, Vector3 direction, float length, float radius)
        {
            if (length < 0.001f) return length;
            int count = Physics.SphereCastNonAlloc(from, radius, direction, _obstructions, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == 0) return length;
            var cutouts = Cutouts;
            if (count == _obstructions.Length && Physics.SphereCast(from, radius, direction, out var nearest,
                    length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return Mathf.Max(0f, nearest.distance - 0.02f);
            for (int i = 0; i < count; i++)
            {
                var hit = _obstructions[i];
                if (cutouts != null && cutouts.Contains(hit.collider)) continue;
                length = Mathf.Min(length, Mathf.Max(0f, hit.distance - 0.02f));
            }
            return length;
        }

        private Vector3 ClearLens(Vector3 eye, Vector3 pivot, float dt)
        {
            var cutouts = Cutouts;
            if (cutouts == null) return eye;
            // Retain the previous side of the trunk as we pass it. A soft margin
            // outside the near plane starts the deflection before actual contact.
            var push = _detour * Mathf.Exp(-9f * dt);
            int count = Physics.OverlapSphereNonAlloc(eye + push, 1.12f, _nearby,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var item = _nearby[i];
                if (!cutouts.Contains(item)) continue;
                var probe = eye + push;
                var delta = probe - item.ClosestPoint(probe);
                var gap = delta.magnitude;
                if (gap > 1.05f) continue;
                var away = gap > 0.001f ? delta / gap : (pivot - probe).normalized;
                float margin = collisionRadius + 0.13f * Mathf.SmoothStep(0f, 1f, (gap - collisionRadius) / 0.32f);
                float repulsion = 0.45f * (1f - Mathf.Exp(-9f * dt)) * Mathf.SmoothStep(0f, 1f, (1.05f - gap) / 0.68f);
                push += away * Mathf.Max(margin - gap, repulsion);
            }
            _detour = Vector3.ClampMagnitude(push, 1.15f);
            if (_detour.sqrMagnitude < 0.00001f) return eye;
            var path = eye + _detour - pivot;
            return pivot + path.normalized * Clearance(pivot, path.normalized, path.magnitude, collisionRadius);
        }

        private float FollowDistance(Vector3 pivot, Vector3 back, float wanted, float dt)
        {
            var limit = Clearance(pivot, back, wanted, collisionRadius);
            var goal = limit;
            if (_tracking && dt > 0f)
            {
                // Anticipate corners with a short continuation of the orbit and
                // the player's travel. The current ray remains the hard limit.
                var drift = Vector3.ClampMagnitude((pivot - _lastPivot) / dt, 8f);
                var turn = Vector3.ClampMagnitude((back - _lastBack) / dt, 3.5f);
                if (drift.sqrMagnitude + turn.sqrMagnitude * 8f > 0.08f)
                {
                    for (int k = 1; k <= 3; k++)
                    {
                        float time = k * 0.085f;
                        var probe = (back + turn * time).normalized;
                        float near = Clearance(pivot + drift * time, probe, goal, collisionRadius + 0.045f * k);
                        goal = Mathf.Min(goal, Mathf.Lerp(near, goal, 0.18f * k));
                    }
                }
            }
            else _currentDistance = limit;
            _tracking = true;
            _lastPivot = pivot;
            _lastBack = back;
            float rate = goal < _currentDistance ? 12f : 5.8f;
            float step = (goal - _currentDistance) * (1f - Mathf.Exp(-rate * dt));
            return Mathf.Max(0.05f, Mathf.Min(limit, _currentDistance + Mathf.Clamp(step, -11f * dt, 7f * dt)));
        }

        private void Start()
        {
            _targetDistance = distance = Mathf.Clamp(distance, minDistance, maxDistance);
            _currentDistance = distance;
            _waterOrbit = minPitch;
            if (Target != null) _yaw = Target.eulerAngles.y;
            if (Target != null && Target.TryGetComponent(out _motor)) _motor.Landed += OnLanding;
            _view = GetComponent<Camera>();
            if (_view != null) _baseFov = _view.fieldOfView;
        }

        private void OnDestroy()
        {
            if (_motor != null) _motor.Landed -= OnLanding;
        }

        private void OnLanding(float meters)
        {
            _impact = Mathf.Lerp(0f, 0.13f, Mathf.Sqrt(Mathf.InverseLerp(0.3f, 6f, meters)));
            _impactTime = 0f;
        }

        private void LateUpdate()
        {
            if (Target == null) return;

            var dt = PlayerInputReader.PresentationDelta;
            var locked = Targeting != null && Targeting.Faced ? Targeting.Target : null;
            // Drawing the bow brings the sight to the target; from there on the player aims.
            var sighting = locked != null && _motor != null && _motor.BowAiming;
            _sighting = sighting ? _sighting + dt : 0f;
            if (locked != _framed)
            {
                _framed = locked;
                _framing = 0f;
            }
            _framing += dt;
            if (sighting)
            {
                if (_sighting < 0.45f)
                {
                    var line = Quaternion.LookRotation(PlayerTargeting.Chest(locked) - transform.position).eulerAngles;
                    var ease = 1f - Mathf.Exp(-14f * dt);
                    _yaw = Mathf.LerpAngle(_yaw, line.y, ease);
                    _pitch = Mathf.Lerp(_pitch, Mathf.DeltaAngle(0f, line.x), ease);
                }
            }
            else if (locked != null)
            {
                // Lock-on: frame the target, keep the player on the near side of the shot.
                var to = locked.transform.position - Target.position;
                float rise = to.y;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                        1f - Mathf.Exp(-Mathf.Lerp(3.2f, 8f, _framing / 0.4f) * dt));
                // Split the elevation change between the two fighters. Keep
                // both feet readable at close range without rolling the horizon.
                float grade = Mathf.Atan2(rise, Mathf.Max(2f, to.magnitude)) * Mathf.Rad2Deg;
                float high = Mathf.Lerp(17f, 11.5f, Mathf.InverseLerp(1.6f, 6f, to.magnitude));
                // A creature that towers over the hero needs the view lower, or its head leaves the frame.
                high -= Mathf.Atan2(Mathf.Max(0f, locked.BarHeight - 2.4f) * 0.5f, to.magnitude + distance) * Mathf.Rad2Deg;
                _pitch = Mathf.Lerp(_pitch, high - Mathf.Clamp(grade * 0.55f, -16f, 16f), 1f - Mathf.Exp(-4f * dt));
            }

            if (Input != null)
            {
                if (Input.Look.magnitude > 18f * dt || locked != null || _motor != null && _motor.BowAiming) _centring = 0f;
                if (_centring > 0f)
                {
                    _centring -= dt;
                    _yaw = Mathf.LerpAngle(_yaw, _behind, 1f - Mathf.Exp(-9f * dt));
                    _pitch = Mathf.Lerp(_pitch, 10.5f, 1f - Mathf.Exp(-6f * dt));
                }

                if (locked == null || sighting) _yaw += Input.Look.x * sensitivity;
                // A diver may look almost straight up at the light; back at the surface the usual limit eases in.
                _pitch = Mathf.Clamp(_pitch - Input.Look.y * sensitivity, Lowest, maxPitch);
                // Wheel up = closer. Steps scale with distance so zooming feels even near and far.
                if (Mathf.Abs(Input.Zoom) > 0.001f)
                    _targetDistance = Mathf.Clamp(_targetDistance * Mathf.Pow(Mathf.Max(0.1f, 1f - zoomStep / 6.5f), Input.Zoom), minDistance, maxDistance);
                var blocked = Input.GameplayBlocked;
                Cursor.lockState = blocked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = blocked;
            }

            distance = Mathf.Lerp(distance, _targetDistance, 1f - Mathf.Exp(-zoomSmoothing * dt));

            // Compose the hero and the shrine / pot to the left of the open
            // panel. Keep the player's chosen orbit and wheel distance intact.
            var activity = _motor != null ? _motor.RestAt : null;
            if (activity != null)
            {
                var to = activity.position - Target.position;
                to.y = 0f;
                var delta = Mathf.DeltaAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                if (_visitFor != activity)
                {
                    _visitFor = activity;
                    _visitSide = VisitSide(to, delta < 0f ? -1f : 1f);
                }
                float side = _visitSide;
                _visitYaw = delta - side * 74f;
                _visitShift = side * Mathf.Min(0.94f, to.magnitude * 0.48f);
            }
            else _visitFor = null;
            _visit = Mathf.MoveTowards(_visit, activity != null ? 1f : 0f, dt * (activity != null ? 1.42f : 1.98f));
            float visit = Mathf.SmoothStep(0f, 1f, _visit);

            var targetY = Target.position.y;
            if (_tracking && (Target.position - _lastPivot).sqrMagnitude > 64f)
            {
                _tracking = false;
                _detour = _lead = Vector3.zero;
                _followY = float.NaN;
                _freeShoulder = 1f;
            }
            if (_motor != null && _motor.PullUp >= 0f)
            {
                // The capsule clears the edge before the hero stands up.
                var press = Mathf.Sin(_motor.PullUp * Mathf.PI);
                targetY -= press * press * 0.48f;
            }
            _followY = float.IsNaN(_followY) || Mathf.Abs(targetY - _followY) > 3f
                ? targetY
                : Mathf.Lerp(_followY, targetY, 1f - Mathf.Exp(-12f * dt));
            var followed = new Vector3(Target.position.x, _followY, Target.position.z);

            var swim = _motor != null ? _motor.SwimWater : null;
            var water = swim != null ? swim : World.WaterVolume.At(Target.position);
            _swimZoom = Mathf.Lerp(_swimZoom, swim != null ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            var diving = swim != null && _motor.Diving;
            _submerge = Mathf.MoveTowards(_submerge, diving ? 1f : 0f, dt * 3.2f);
            var under = Mathf.SmoothStep(0f, 1f, _submerge);
            if (water != null) _lastSurface = water.SurfaceY;
            else if (_submerge <= 0f) _lastSurface = float.NaN;
            var velocity = _motor != null ? _motor.Velocity : Vector3.zero;
            velocity.y = 0f;
            var wide = Mathf.InverseLerp(minDistance, 5f, distance);
            var drawing = _motor != null && _motor.BowAiming;
            _aim = Mathf.Lerp(_aim, drawing ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
            _duel = Mathf.Lerp(_duel, locked != null && !drawing ? 1f : 0f, 1f - Mathf.Exp(-7.5f * dt));
            var free = locked == null && !drawing && (_motor == null || !_motor.Focusing);
            var glide = free && _motor != null && _motor.Current == PlayerMotor.State.Gliding;
            _flying = Mathf.Lerp(_flying, glide ? wide : 0f, 1f - Mathf.Exp(-(drawing ? 12f : 4f) * dt));
            var pace = free ? Mathf.InverseLerp(4f, 7f, velocity.magnitude) * wide : 0f;
            if (_view != null)
                _view.fieldOfView = Mathf.Lerp(_view.fieldOfView, Mathf.Lerp(_baseFov + pace * 4f - _aim * 9f, 44f, visit), 1f - Mathf.Exp(-(4f + _aim * 5f) * dt));
            // Look across turns, but keep a close portrait and lock-on centred.
            var ahead = free ? Vector3.ClampMagnitude(velocity * 0.085f, 0.56f) * wide : Vector3.zero;
            _lead = Vector3.Lerp(_lead, ahead, 1f - Mathf.Exp(-6f * dt));
            var low = _motor != null ? Mathf.SmoothStep(0f, -0.45f, _motor.CrouchWeight) : 0f;
            _heightOffset = Mathf.Lerp(_heightOffset, low, 1f - Mathf.Exp(-16f * dt));
            _impactTime += Time.deltaTime;
            var pulse = _impactTime * 14f;
            var dip = _impact * pulse * Mathf.Exp(1f - pulse);
            // Enter low canvas at shoulder height. Decrease the orbit before
            // reaching the eaves, following the real footprint of the roof.
            var roof = World.Region.CampfireLook.Canopy;
            float cover = 0f;
            if (roof.w > 0f && targetY + 1.1f < roof.y && targetY > roof.y - 4f)
            {
                var axes = World.Region.CampCraft.Dimensions;
                var p = followed - (Vector3)roof;
                var edge = Mathf.Max(Mathf.Abs(p.x * axes.x + p.z * axes.y) - axes.z,
                    Mathf.Abs(p.z * axes.x - p.x * axes.y) - axes.w);
                cover = Mathf.SmoothStep(1f, 0f, (edge - 0.16f) / 2.9f);
            }
            cover = Mathf.Max(cover, World.Region.Indoors.Closeness(followed + Vector3.up));
            _inside = _tracking ? Mathf.Lerp(_inside, cover, 1f - Mathf.Exp(-13f * dt)) : cover;
            var lowRoof = _inside * (1f - _aim);
            float stance = Mathf.Lerp(0.24f * _duel, 0.54f, lowRoof);
            var center = followed + Vector3.up * Mathf.Lerp(pivotHeight + _heightOffset - dip + 0.30f * _flying - stance, 1.04f, visit);
            // Underwater the body lies flat at hip height.
            center.y -= 0.62f * under;
            // Check the far end of the orbit too. From dry sand the camera can
            // already be in the lake when the player looks up at the hills.
            var orbit = Mathf.Lerp(distance, Mathf.Min(2.85f, distance), _aim);
            if (water == null && _pitch < 0f)
            {
                var probe = center + Quaternion.Euler(_pitch, _yaw, 0f) * (Vector3.back * orbit);
                water = World.WaterVolume.At(probe);
            }
            var floor = water != null && _submerge <= 0f ? water.SurfaceY + AboveWater : float.NegativeInfinity;
            var minOrbit = water != null && _submerge < 0.5f
                ? Mathf.Asin(Mathf.Clamp((water.SurfaceY + AboveWater - center.y) / Mathf.Max(orbit, 0.1f), -1f, 1f)) * Mathf.Rad2Deg
                : Lowest;
            // Ease the constraint away on the dry side without erasing mouse input.
            _waterOrbit = Mathf.Max(minOrbit, Mathf.MoveTowards(_waterOrbit, Lowest, (95f + 210f * under) * dt));
            // Just under the surface the lens has no room above the hero: it levels off there and tips down as he sinks.
            var maxOrbit = diving
                ? Mathf.Max(1f, Mathf.Asin(Mathf.Clamp((water.SurfaceY - UnderWater - center.y) / Mathf.Max(Mathf.Min(distance, 5.4f), 0.1f), -1f, 1f)) * Mathf.Rad2Deg)
                : 90f;
            _diveOrbit = diving ? Mathf.Min(maxOrbit, Mathf.MoveTowards(Mathf.Min(_diveOrbit, maxPitch), maxOrbit, 120f * dt))
                : Mathf.MoveTowards(_diveOrbit, 90f, 160f * dt);
            var tilt = _pitch - Mathf.Clamp(_pitch - 2.3f, 0f, 10f) * lowRoof;
            var rotation = Quaternion.Euler(Mathf.Max(Mathf.Min(Mathf.Lerp(tilt, 5.8f, visit), _diveOrbit), _waterOrbit), _yaw + _visitYaw * visit, 0f);
            var shoulder = Mathf.Lerp(shoulderOffset * Mathf.Lerp(0.55f, 1f, wide), 0.76f, _aim);
            // Offset the two silhouettes while guarding. This also clears
            // the interaction prompt from the hero's boots at medium zoom.
            shoulder += 0.49f * _duel * (1f - _aim);
            float aspect = _view != null ? _view.aspect : 1.78f;
            shoulder = Mathf.Lerp(shoulder, _visitShift + 0.54f * Mathf.Clamp(aspect, 1.2f, 1.85f), visit);
            var lateral = rotation * Vector3.right * (shoulder * (1f - _flying * 0.8f)) + _lead;
            // A shoulder or lead offset must never put the cast origin behind a wall.
            lateral *= 1f - lowRoof * 0.34f;
            var reach = lateral.magnitude;
            float open = reach < 0.001f ? 1f : Clearance(center, lateral / reach, reach, collisionRadius) / reach;
            _freeShoulder = Mathf.Min(open, Mathf.Lerp(_freeShoulder, open, 1f - Mathf.Exp(-8f * dt)));
            var pivot = center + lateral * _freeShoulder;
            var back = rotation * Vector3.back;

            // The player sits on the Ignore Raycast layer, so default casts never hit it.
            // Keep the user's wheel setting while moving closer to sight down the bow.
            var wanted = Mathf.Lerp(distance + 0.54f * _flying, Mathf.Min(2.85f, distance), _aim);
            wanted = Mathf.Lerp(wanted, Mathf.Max(3.60f, wanted), _duel * (1f - _aim));
            wanted = Mathf.Lerp(wanted, Mathf.Min(wanted, Mathf.Lerp(4.7f, 5.4f, under)), _swimZoom);
            wanted = Mathf.Lerp(wanted, Mathf.Min(wanted, 3.47f), lowRoof);
            wanted = Mathf.Lerp(wanted, 3.68f, visit);
            _currentDistance = FollowDistance(pivot, back, wanted, dt);

            // Shake: trauma squared drives smooth noise, so small hits barely move and big ones jolt.
            var trauma = GameFeel.Current != null ? GameFeel.Current.Trauma : 0f;
            var shake = trauma * trauma;
            var time = Time.unscaledTime * 22f;
            var offset = new Vector3(Mathf.PerlinNoise(time, 0.1f) - 0.5f, Mathf.PerlinNoise(0.2f, time) - 0.5f, 0f) * (0.5f * shake);
            var roll = (Mathf.PerlinNoise(time, 7.3f) - 0.5f) * 6f * shake;

            var eye = ClearLens(pivot + back * _currentDistance + rotation * offset, pivot, dt);
            eye.y = Mathf.Max(eye.y, floor);
            if (_submerge > 0f && !float.IsNaN(_lastSurface))
            {
                // Down or up through the surface in one go: the lens never rests across the waterline.
                var dry = Mathf.Max(eye.y, _lastSurface + AboveWater);
                var wet = Mathf.Min(eye.y, _lastSurface - UnderWater);
                eye.y = Mathf.Lerp(dry, wet, under);
                var off = eye.y - _lastSurface;
                if (off < AboveWater && off > -UnderWater * 0.7f)
                    eye.y = _lastSurface + (_submerge > 0.45f ? -UnderWater * 0.7f : AboveWater);
            }
            transform.SetPositionAndRotation(eye, rotation * Quaternion.Euler(0f, 0f, roll));
        }
    }
}
