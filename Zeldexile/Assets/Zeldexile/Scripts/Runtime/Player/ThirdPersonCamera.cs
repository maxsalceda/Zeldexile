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
        public float Pitch => _pitch;
        public float Yaw => _yaw;
        public float Distance => distance;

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

            var dt = Time.unscaledDeltaTime;
            var locked = Targeting != null ? Targeting.Target : null;
            if (locked != null)
            {
                // Lock-on: frame the target, keep the player on the near side of the shot.
                var to = locked.transform.position - Target.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                    _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-8f * dt));
                _pitch = Mathf.Lerp(_pitch, 12f, 1f - Mathf.Exp(-4f * dt));
            }

            if (Input != null)
            {
                if (locked == null) _yaw += Input.Look.x * sensitivity;
                _pitch = Mathf.Clamp(_pitch - Input.Look.y * sensitivity, minPitch, maxPitch);
                // Wheel up = closer. Steps scale with distance so zooming feels even near and far.
                if (Mathf.Abs(Input.Zoom) > 0.001f)
                    _targetDistance = Mathf.Clamp(_targetDistance - Input.Zoom * zoomStep * (_targetDistance / 6.5f), minDistance, maxDistance);
                var blocked = Input.GameplayBlocked;
                Cursor.lockState = blocked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = blocked;
            }

            distance = Mathf.Lerp(distance, _targetDistance, 1f - Mathf.Exp(-zoomSmoothing * dt));

            var targetY = Target.position.y;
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
            var velocity = _motor != null ? _motor.Velocity : Vector3.zero;
            velocity.y = 0f;
            var wide = Mathf.InverseLerp(minDistance, 5f, distance);
            var drawing = _motor != null && _motor.BowAiming;
            _aim = Mathf.Lerp(_aim, drawing ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
            var free = locked == null && !drawing && (_motor == null || !_motor.Focusing);
            var glide = free && _motor != null && _motor.Current == PlayerMotor.State.Gliding;
            _flying = Mathf.Lerp(_flying, glide ? wide : 0f, 1f - Mathf.Exp(-(drawing ? 12f : 4f) * dt));
            var pace = free ? Mathf.InverseLerp(4f, 7f, velocity.magnitude) * wide : 0f;
            if (_view != null)
                _view.fieldOfView = Mathf.Lerp(_view.fieldOfView, _baseFov + pace * 4f - _aim * 9f, 1f - Mathf.Exp(-(4f + _aim * 5f) * dt));
            // Look across turns, but keep a close portrait and lock-on centred.
            var ahead = free ? Vector3.ClampMagnitude(velocity * 0.085f, 0.56f) * wide : Vector3.zero;
            _lead = Vector3.Lerp(_lead, ahead, 1f - Mathf.Exp(-6f * dt));
            var low = _motor != null ? Mathf.SmoothStep(0f, -0.45f, _motor.CrouchWeight) : 0f;
            _heightOffset = Mathf.Lerp(_heightOffset, low, 1f - Mathf.Exp(-16f * dt));
            _impactTime += Time.deltaTime;
            var pulse = _impactTime * 14f;
            var dip = _impact * pulse * Mathf.Exp(1f - pulse);
            var center = followed + Vector3.up * (pivotHeight + _heightOffset - dip + 0.30f * _flying);
            // Check the far end of the orbit too. From dry sand the camera can
            // already be in the lake when the player looks up at the hills.
            if (water == null && _pitch < 0f)
            {
                var probe = center + Quaternion.Euler(_pitch, _yaw, 0f) * (Vector3.back * distance);
                water = World.WaterVolume.At(probe);
            }
            var floor = water != null ? water.SurfaceY + 0.18f : float.NegativeInfinity;
            var minOrbit = water != null
                ? Mathf.Asin(Mathf.Clamp((floor - center.y) / Mathf.Max(distance, 0.1f), -1f, 1f)) * Mathf.Rad2Deg
                : minPitch;
            // Ease the constraint away on the dry side without erasing mouse input.
            _waterOrbit = Mathf.Max(minOrbit, Mathf.MoveTowards(_waterOrbit, minPitch, 95f * dt));
            var rotation = Quaternion.Euler(Mathf.Max(_pitch, _waterOrbit), _yaw, 0f);
            var shoulder = Mathf.Lerp(shoulderOffset * Mathf.Lerp(0.55f, 1f, wide), 0.76f, _aim);
            var lateral = rotation * Vector3.right * (shoulder * (1f - _flying * 0.8f)) + _lead;
            // A shoulder or lead offset must never put the cast origin behind a wall.
            if (lateral.sqrMagnitude > 0.0001f && Physics.SphereCast(center, collisionRadius, lateral.normalized,
                    out var sideHit, lateral.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                lateral = lateral.normalized * Mathf.Max(0f, sideHit.distance - 0.02f);
            var pivot = center + lateral;
            var back = rotation * Vector3.back;

            // The player sits on the Ignore Raycast layer, so default casts never hit it.
            // Keep the user's wheel setting while moving closer to sight down the bow.
            var wanted = Mathf.Lerp(distance + 0.54f * _flying, Mathf.Min(2.85f, distance), _aim);
            wanted = Mathf.Lerp(wanted, Mathf.Min(wanted, 4.7f), _swimZoom);
            if (Physics.SphereCast(pivot, collisionRadius, back, out var hit, wanted,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(0.05f, hit.distance - 0.02f);

            _currentDistance = wanted < _currentDistance
                ? wanted
                : Mathf.Lerp(_currentDistance, wanted, 1f - Mathf.Exp(-6f * dt));

            // Shake: trauma squared drives smooth noise, so small hits barely move and big ones jolt.
            var trauma = GameFeel.Current != null ? GameFeel.Current.Trauma : 0f;
            var shake = trauma * trauma;
            var time = Time.unscaledTime * 22f;
            var offset = new Vector3(Mathf.PerlinNoise(time, 0.1f) - 0.5f, Mathf.PerlinNoise(0.2f, time) - 0.5f, 0f) * (0.5f * shake);
            var roll = (Mathf.PerlinNoise(time, 7.3f) - 0.5f) * 6f * shake;

            var eye = pivot + back * _currentDistance + rotation * offset;
            eye.y = Mathf.Max(eye.y, floor);
            transform.SetPositionAndRotation(eye, rotation * Quaternion.Euler(0f, 0f, roll));
        }
    }
}
