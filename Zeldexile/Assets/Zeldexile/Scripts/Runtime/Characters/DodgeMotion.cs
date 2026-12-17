using UnityEngine;
using Zeldexile.Player;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Characters
{
    /// <summary>Split-step evasion. The outside leg launches, the leading boot
    /// breaks the fall and the trailing boot comes under the centre of mass.</summary>
    internal sealed class DodgeMotion
    {
        public bool Active { get; private set; }
        private float _settle;
        private bool _air;
        private Vector3 _direction;

        public void Apply(PlayerMotor motor, CharacterRig rig, ref Pose pose, Quaternion guard,
            bool shield, bool armed, float speed, float dt)
        {
            if (motor == null || (!motor.Dodging && !motor.IsGrounded) || rig.AnkleL == null || rig.AnkleR == null)
            {
                Active = _air = false;
                return;
            }
            if (motor.Dodging)
            {
                if (!_air) _direction = motor.transform.InverseTransformDirection(motor.DodgeDirection);
                Active = _air = true;
                _settle = 0f;
            }
            else if (Active)
            {
                if (!_air) _settle += dt * Mathf.Lerp(1f, 1.7f, speed * 0.3f);
                _air = false;
                if (_settle > 0.29f) Active = false;
            }
            if (!Active) return;

            var t = _air ? motor.DodgeProgress : 1f;
            var side = _direction.x;
            var forward = _direction.z;
            var retreat = Mathf.Max(0f, -forward);
            var leadLeft = Mathf.Abs(side) > 0.20f ? side < 0f : forward > 0f;
            var lead = leadLeft ? -1f : 1f;
            var push = Smooth(0f, 0.19f, t) * (1f - Smooth(0.38f, 0.91f, t));
            var catchStep = Smooth(0.53f, 1f, t) * (1f - Smooth(0.01f, 0.16f, _settle));
            var compression = Smooth(0.77f, 1f, t) * (0.42f + 0.58f * Smooth(0f, 0.063f, _settle))
                * (1f - Smooth(0.065f, 0.24f, _settle));
            var lean = side * (26f * push - 10f * catchStep);
            var pitch = 15f + forward * 14f * push + 15f * compression + 5f * retreat;
            var wind = 16f * side * push - 7f * lead * catchStep;
            var yaw = 8f + side * 20f;
            var evasion = new Pose
            {
                Hips = Quaternion.Euler(3f, yaw, -lean * 0.26f),
                Torso = Quaternion.Euler(pitch, -yaw + wind, -lean * 0.74f),
                Head = Quaternion.Euler(-pitch * 0.82f, -wind, 0.78f * lean),
                HipsOffsetZ = -0.038f * compression,
                ArmL = shield ? Quaternion.Slerp(Quaternion.Euler(-28f, 14f, -31f), guard,
                    0.24f + retreat * 0.44f + 0.39f * catchStep) : Quaternion.Euler(-32f - forward * 29f, 8f, -43f - 17f * push),
                ElbowL = Quaternion.Euler(shield ? -16f : -37f, 0f, 0f),
                ArmR = Quaternion.Euler(11f + 29f * forward * push - 36f * catchStep, 2f, 35f + 20f * push),
                ElbowR = Quaternion.Euler(-49f + push * 33f - catchStep * 20f, 0f, 0f),
                WristR = Quaternion.Euler(-7f - 18f * push, 28f + side * 11f, -11f),
                FingersL = Quaternion.Euler(shield ? -75f : -21f, 0f, 0f),
                FingersR = Quaternion.Euler(armed ? -75f : -23f, 0f, 0f)
            };

            var l = Foot(-1f, leadLeft, t, out evasion.AnkleL);
            var r = Foot(1f, !leadLeft, t, out evasion.AnkleR);
            l -= evasion.Hips * rig.LegL.localPosition;
            r -= evasion.Hips * rig.LegR.localPosition;
            var full = -(rig.LegL.localPosition.y + rig.KneeL.localPosition.y + rig.AnkleL.localPosition.y);
            var height = Mathf.Min(full - 0.126f - 0.081f * compression - 0.04f * push,
                Mathf.Min(DuelFootwork.Reach(l, rig.KneeL, rig.AnkleL), DuelFootwork.Reach(r, rig.KneeR, rig.AnkleR)));
            evasion.HipsOffsetY = height - full;
            l.y -= height;
            r.y -= height;
            DuelFootwork.Solve(evasion.Hips, rig.KneeL, rig.AnkleL, l, -14f + 19f * side, out evasion.LegL, out evasion.KneeL);
            DuelFootwork.Solve(evasion.Hips, rig.KneeR, rig.AnkleR, r, 16f + 19f * side, out evasion.LegR, out evasion.KneeR);
            pose = CharacterAnimator.Mix(pose, evasion, 1f - Smooth(0.035f, 0.29f, _settle));
        }

        private Vector3 Foot(float sign, bool leading, float t, out Quaternion rotation)
        {
            var up = leading ? Smooth(0f, 0.31f, t) * (1f - Smooth(0.49f, 0.9f, t))
                : Smooth(0.22f, 0.61f, t) * (1f - Smooth(0.74f, 1.27f, t + _settle * 4f));
            var reach = leading ? 0.203f * Smooth(0.08f, 0.55f, t) * (1f - Smooth(0.105f, 0.26f, _settle))
                : -0.205f * Smooth(0f, 0.2f, t) * (1f - Smooth(0.34f, 0.98f, t));
            // Once the other sole takes the weight the outside foot
            // can lift and step in, instead of sliding over the floor.
            var recover = leading ? Smooth(0.086f, 0.153f, _settle) * (1f - Smooth(0.153f, 0.254f, _settle)) : 0f;
            up += recover * 0.66f;
            var toe = up * (leading ? -11f : 21f) + recover * 13f;
            rotation = Quaternion.Euler(toe, sign * 12f + 14f * _direction.x, 0f);
            return new Vector3(sign * 0.166f, up * (leading ? 0.165f : 0.201f), -sign * 0.084f) + _direction * reach;
        }

        private static float Smooth(float start, float end, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
    }
}
