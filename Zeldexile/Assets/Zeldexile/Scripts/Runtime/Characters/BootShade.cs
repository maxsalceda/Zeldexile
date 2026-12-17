using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>Send the final IK contact points to the ground materials. DirectLayer
    /// has already copied the pose back to the joints, including the sprint lift.</summary>
    [DefaultExecutionOrder(1260)]
    public sealed class BootShade : MonoBehaviour
    {
        private static BootShade _owner;
        private PlayerMotor _motor;
        private Sole _left, _right;
        private float _visibility = 1f;

        public static void Attach(CharacterRig rig, PlayerMotor motor)
        {
            if (rig == null || motor == null || rig.TryGetComponent<BootShade>(out _)) return;
            var left = new Sole(rig, rig.AnkleL, rig.ToesL, "L");
            var right = new Sole(rig, rig.AnkleR, rig.ToesR, "R");
            if (!left.Ready || !right.Ready) return;
            var shade = rig.gameObject.AddComponent<BootShade>();
            shade._motor = motor;
            shade._left = left;
            shade._right = right;
        }

        private void LateUpdate()
        {
            // For jumps and steps the receiver measures the actual gap. Fade
            // out only when boots stop interacting with walkable ground.
            bool free = _motor.Current == PlayerMotor.State.Grounded || _motor.Current == PlayerMotor.State.Airborne;
            _visibility = Mathf.MoveTowards(_visibility, free ? 1f : 0f, 8f * Time.deltaTime);
            _owner = this;
            _left.Publish(_visibility);
            _right.Publish(_visibility);
        }

        private void OnDisable()
        {
            if (_owner != this) return;
            _owner = null;
            _left.Clear();
            _right.Clear();
        }

        private sealed class Sole
        {
            private readonly Transform _ankle, _toes;
            private readonly Vector3 _heel, _ball, _tip;
            private readonly int _rearId, _ballId, _tipId;
            public bool Ready { get; }

            public Sole(CharacterRig rig, Transform ankle, Transform toes, string side)
            {
                if (ankle == null) return;
                _ankle = ankle;
                _rearId = Shader.PropertyToID("_ZxBootHeel" + side);
                _ballId = Shader.PropertyToID("_ZxBootBall" + side);
                _tipId = Shader.PropertyToID("_ZxBootToe" + side);

                // FindContacts places two probes on the ankle, heel first.
                // Keep the toe on its own joint as it flexes on push-off.
                int found = 0;
                foreach (var (bone, point) in rig.Contacts)
                {
                    if (bone == ankle)
                    {
                        if (found++ == 0) _heel = point;
                        else _ball = point;
                    }
                    else if (bone == toes && toes != null)
                    {
                        _toes = toes;
                        _tip = point;
                    }
                }
                Ready = found >= 2;
            }

            public void Publish(float visibility)
            {
                var ball = _ankle.TransformPoint(_ball);
                // IK probes sit at the very ends of the sole. Inset the
                // rounded caps so the contact does not stick out past the boot.
                var heel = Vector3.Lerp(_ankle.TransformPoint(_heel), ball, 0.23f);
                var toe = _toes == null ? ball : Vector3.Lerp(_toes.TransformPoint(_tip), ball, 0.26f);
                Shader.SetGlobalVector(_rearId, new Vector4(heel.x, heel.y, heel.z, visibility));
                Shader.SetGlobalVector(_ballId, Span(heel, ball));
                Shader.SetGlobalVector(_tipId, Span(ball, toe));
            }

            // Store reciprocal squared length once per span, not per fragment.
            private static Vector4 Span(Vector3 a, Vector3 b)
            {
                var axis = b - a;
                float inverse = 1f / Mathf.Max(0.0001f, axis.x * axis.x + axis.z * axis.z);
                return new Vector4(b.x, b.y, b.z, inverse);
            }

            public void Clear() => Shader.SetGlobalVector(_rearId, Vector4.zero);
        }
    }
}
