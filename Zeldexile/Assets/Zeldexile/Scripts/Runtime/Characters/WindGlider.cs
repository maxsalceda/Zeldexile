using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>Suspended rig. Flight state belongs to the motor. Its load and
    /// the delayed response of the frame, passenger and sail are visual only.</summary>
    public sealed class WindGlider : MonoBehaviour
    {
        public float Open { get; private set; }
        public float Bank { get; private set; }
        internal float HandRelease { get; private set; }
        public Transform LeftGrip { get; private set; }
        public Transform RightGrip { get; private set; }
        public Vector3 LeftTip { get; private set; }
        public Vector3 RightTip { get; private set; }

        private float _time, _load, _lag, _velocity, _hands, _spread, _lift;
        private SailMesh _sail;
        private GliderAir _air;
        private bool _ownerChecked;

        public static WindGlider Build(Transform root)
        {
            static Transform Joint(string name, Transform parent)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                return t;
            }
            var wing = Joint("Planador", root).gameObject.AddComponent<WindGlider>();
            wing.LeftGrip = Joint("Estribo E", wing.transform);
            wing.RightGrip = Joint("Estribo D", wing.transform);
            wing.gameObject.SetActive(false);
            return wing;
        }

        internal void Advance(bool flying, float speed, float turn, float dt, float vertical)
        {
            // The motor is installed after the rig. Resolve once on its first
            // animation tick, without warming voices for mannequins or previews.
            if (!_ownerChecked)
            {
                _ownerChecked = true;
                var motor = GetComponentInParent<Player.PlayerMotor>(true);
                if (motor != null && motor.Character != null)
                    _air = GliderAir.Attach(this, true);
            }
            HandRelease = flying ? 1f : Mathf.MoveTowards(HandRelease, 0f, dt / 0.39f);
            if (!flying && Open == 0f) return;
            if (Open == 0f)
            {
                _sail ??= new SailMesh(transform.parent);
                if (_air == null) _air = GliderAir.Attach(this);
                _time = _hands = _velocity = _lag = _lift = Bank = 0f;
            }

            _time += dt;
            Open = Mathf.MoveTowards(Open, flying ? 1f : 0f, dt / (flying ? 0.295f : 0.195f));
            _spread = Mathf.SmoothStep(0f, 1f, Open);
            // An updraft tensions the fabric. Let the passenger straighten below
            // the grips, then settle slowly as the vertical speed fades.
            var lift = flying ? _spread * Mathf.InverseLerp(1.5f, 8f, vertical) : 0f;
            _lift = Mathf.Lerp(_lift, lift, 1f - Mathf.Exp((lift > _lift ? -9f : -5f) * dt));
            var roll = Mathf.Clamp(-turn * speed * 0.041f, -29f, 29f);
            Bank = Mathf.Lerp(Bank, flying ? roll : 0f, 1f - Mathf.Exp(-7.6f * dt));
            _lag = Mathf.SmoothDamp(_lag, Bank, ref _velocity, 0.28f, 220f, dt);
            _load = _spread * Mathf.Sin((_time - 0.24f) * 9.6f) * Mathf.Exp(-Mathf.Max(0f, _time - 0.27f) * 2.7f);
            if (Open > 0f) return;
            _sail.Hide();
            _air.Fly(0f, LeftTip, RightTip, speed, Bank, dt);
        }

        internal void Swing(ref CharacterAnimator.Pose pose)
        {
            float wave = Mathf.Sin(_time * 3.8f + 0.31f), trail = Mathf.Sin(_time * 2.55f);
            var inertia = (Bank - _lag) * 0.35f;
            pose.HipsOffsetY = -0.055f * _load + 0.009f * wave - 0.045f * _lift;
            pose.Hips = Quaternion.Euler(3f * wave - 3f, 4f * trail, _lag * 0.34f - inertia);
            pose.Torso = Quaternion.Euler(10f + 7f * _load - 2f * wave, -Bank * 0.15f, Bank * 0.28f + inertia);
            pose.Head = Quaternion.Euler(-5f - 4f * _load - 14f * _lift, -Bank * 0.24f, -_lag * 0.42f);
            var tuck = 12f * _load - 14f * _lift;
            pose.LegL = Quaternion.Euler(-8f + 8f * trail - tuck - _lag * 0.22f, -6f, -5f - inertia);
            pose.LegR = Quaternion.Euler(6f - 6f * trail - tuck + _lag * 0.18f, 7f, 6f - inertia);
            pose.KneeL = Quaternion.Euler(45f + 7f * wave + tuck, 0f, 0f);
            pose.KneeR = Quaternion.Euler(31f - 5f * wave + tuck, 0f, 0f);
            pose.AnkleL = Quaternion.Euler(23f - 6f * wave, 0f, 0f);
            pose.AnkleR = Quaternion.Euler(34f + 5f * wave, 0f, 0f);
        }

        internal void Fly(CharacterRig rig, bool occupied, float speed, float dt)
        {
            if (Open == 0f) return;
            var root = transform.parent;
            var shoulders = root.InverseTransformPoint((rig.ArmL.position + rig.ArmR.position) * 0.5f);
            var roll = Quaternion.Euler(0f, 0f, Bank + 1.25f * Mathf.Sin(_time * 2.8f));
            // How far over the shoulders the bar hangs: as far as these arms hold it, bent as Kaya's are.
            var lift = new Vector3(0, 0.435f + _load * 0.019f + 0.033f * _lift, 0.134f) * rig.Body.Arm;
            var hook = shoulders + Quaternion.Slerp(Quaternion.identity, roll, 0.54f) * lift;
            _hands = Mathf.MoveTowards(_hands, occupied ? 0f : 1f, dt * 6f);
            var brace = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.21f, 0.83f, Open)) * _hands;
            var bar = roll * Vector3.right * 0.30f;
            Grip(rig.ArmL, rig.ElbowL, rig.WristL, LeftGrip, hook - bar, -1f);
            Grip(rig.ArmR, rig.ElbowR, rig.WristR, RightGrip, hook + bar, 1f);

            void Grip(Transform a, Transform b, Transform c, Transform handle, Vector3 target, float side)
            {
                // Solve within reach even when the outside shoulder trails a bank.
                var anchor = root.InverseTransformPoint(a.position);
                var span = (b.localPosition.magnitude + c.localPosition.magnitude) * 0.959f;
                var palm = roll * (new Vector3(0f, 0.061f, 0.022f) * rig.Body.Hand);
                var goal = anchor + Vector3.ClampMagnitude(target - palm - anchor, span);
                target = goal + palm;
                LimbReach.Solve(a, b, c, root.TransformPoint(goal), root.right * side - root.forward * 0.55f, brace);
                handle.localPosition = Vector3.Lerp(shoulders + new Vector3(side * 0.13f, 0.12f, -0.28f), target, _spread);
            }

            var centre = Vector3.Lerp(shoulders + new Vector3(0f, 0.14f, -0.31f),
                hook + roll * new Vector3(0f, 0.47f - _load * 0.024f, -0.07f), _spread);
            var pitch = -6f - 7f * _load + Mathf.Sin(_time * 2.3f) * 1.8f - 9f * _lift;
            _sail.Shape(centre, roll * Quaternion.Euler(pitch, 0, 0), _spread, _time,
                LeftGrip.localPosition, RightGrip.localPosition, shoulders, out var left, out var right);
            LeftTip = root.TransformPoint(left);
            RightTip = root.TransformPoint(right);
            _air.Fly(Open, LeftTip, RightTip, speed, Bank, dt, _lift);
        }

        private void OnDestroy() => _sail?.Release();
    }
}
