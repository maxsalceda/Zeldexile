using UnityEngine;

namespace Zeldexile.Player
{
    public sealed partial class PlayerMotor
    {
        private Transform _surface;
        private Vector3 _localStand;
        private Vector3 _lastStand;
        private float _surfaceYaw;
        private Vector3 _relativeVelocity;
        private bool _measured;

        // Distance travelled by the capsule relative to the ground, after collision
        // resolution. Keep command velocity separate for acceleration and jumps.
        public Vector3 LocomotionVelocity => _measured && IsGrounded ? _relativeVelocity : Velocity;
        internal float CarriedYaw { get; private set; }

        private void CarryWithFloor(float dt)
        {
            _measured = false;
            CarriedYaw = 0f;
            if (!IsGrounded || _surface == null || dt <= 0f || transform.IsChildOf(_surface)) return;
            Vector3 translation = _surface.TransformPoint(_localStand) - _lastStand;
            // Discard teleports on either end. The new floor is acquired after Move.
            if (translation.sqrMagnitude > 1f || (transform.position - _lastStand).sqrMagnitude > 0.16f) return;
            if (translation.sqrMagnitude > 1e-10f)
            {
                var y = transform.position.y;
                _controller.Move(translation);
                _lastY += transform.position.y - y;
            }
            CarriedYaw = Mathf.DeltaAngle(_surfaceYaw, _surface.eulerAngles.y);
            if (Mathf.Abs(CarriedYaw) > 0.0001f)
            {
                transform.Rotate(Vector3.up, CarriedYaw, Space.World);
                _velocity = Quaternion.AngleAxis(CarriedYaw, Vector3.up) * _velocity;
            }
        }

        private void RememberFloor()
        {
            _surface = null;
            if (!IsGrounded || !Physics.Raycast(transform.position + Vector3.up * 0.22f, Vector3.down,
                    out var hit, _controller.skinWidth + 0.36f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.normal.y < 0.55f || hit.collider.gameObject.isStatic || hit.collider == _waveFloor) return;
            _surface = hit.transform;
            _lastStand = transform.position;
            _localStand = _surface.InverseTransformPoint(_lastStand);
            _surfaceYaw = _surface.eulerAngles.y;
        }
    }
}
