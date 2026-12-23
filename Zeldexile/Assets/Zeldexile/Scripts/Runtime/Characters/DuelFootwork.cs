using UnityEngine;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Characters
{
    /// <summary>Footwork for keeping a target in front of the shoulders while moving in another direction.</summary>
    internal sealed class DuelFootwork
    {
        public float Weight { get; private set; }
        public float Sway { get; private set; }
        public float LoadLeft, LoadRight, Flight;
        private float _phase, _brace, _still;
        private Vector3 _velocity;

        public void Apply(CharacterRig rig, ref Pose pose, Vector3 local, bool active, bool guard, bool aim,
            float crouch, Vector2 slope, Vector2 rises, float dt)
        {
            if (!active && Weight <= 0f) return;
            if (rig.KneeL == null || rig.KneeR == null || rig.AnkleL == null || rig.AnkleR == null) return;
            var speed = local.magnitude;
            var forward = speed > 0.001f ? local.z / speed : 0f;
            var straight = guard || aim ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.73f, 0.95f, forward))
                * Mathf.SmoothStep(0f, 1f, speed / 1.7f);
            var desired = active ? 1f - straight * (1f - crouch) : 0f;
            if (Weight <= 0f && desired <= 0f) return;
            Weight = Mathf.MoveTowards(Weight, desired, dt * 7.5f);
            if (Weight <= 0f)
            {
                _velocity = Vector3.zero;
                _brace = _still = 0f;
                return;
            }
            _brace = Mathf.MoveTowards(_brace, guard ? 1f : 0f, dt * 6f);
            if (_velocity.sqrMagnitude < 0.01f && speed > 0.2f)
            {
                // The foot nearest the new direction opens the stance first.
                _phase = local.x > 0.2f || (Mathf.Abs(local.x) <= 0.2f && local.z < 0f) ? 0f : 0.5f;
            }

            _velocity = Vector3.Lerp(_velocity, local, 1f - Mathf.Exp(-19f * dt));
            var pace = _velocity.magnitude;
            float run = Mathf.InverseLerp(1.4f, 4.4f, pace);
            float move = Mathf.SmoothStep(0f, 1f, pace / 1.1f);
            float cadence = Mathf.Lerp(0.76f, 2.08f, Mathf.Clamp01(pace / 4.1f)) + Mathf.Max(0f, pace - 4.1f) * 0.1f;
            // Crouched he does not bound: short steps, one boot always on the ground.
            cadence *= 1f + 0.35f * crouch;
            _phase = Mathf.Repeat(_phase + cadence * dt * Mathf.Clamp01(pace / 0.36f), 1f);
            var stride = _velocity / cadence;
            var side = Mathf.Clamp(_velocity.x / 3.5f, -1f, 1f);
            var beat = _phase * Mathf.PI * 2f;
            float transfer = Mathf.Cos(beat) * move;
            float twist = Mathf.Sin(beat) * move;
            Sway = -transfer * Mathf.Lerp(0.034f, 0.019f, run);

            var stance = pose;
            var facing = (aim ? 20f : 10f) + 10f * side - twist * stride.z * 2f;
            stance.Hips = Quaternion.Euler(2f, facing, 2.3f * transfer);
            stance.HipsOffsetZ = 0f;
            var pitch = (aim ? 4f : 6f + 4f * _brace + 3f * run) + 15f * crouch;
            stance.Torso = Quaternion.Euler(pitch, -facing + twist * 3f, -4.5f * side - 2f * transfer);
            stance.Head = Quaternion.Euler(-pitch * 0.8f, -twist * 3f, 3f * side);
            if (aim)
            {
                // The bow shoulder reaches forward. The eyes keep the sight line.
                stance.Torso = Quaternion.Euler(pitch, 48f - facing, -2f * transfer);
                stance.Head = Quaternion.Euler(-pitch * 0.8f, -48f, -5f);
            }
            if (!guard && !aim)
            {
                stance.ArmL = Quaternion.Euler(-23f + twist * 6f, 16f, -18f);
                stance.ArmR = Quaternion.Euler(-8f - twist * 7f, -14f, 26f + 3f * transfer);
                stance.ElbowL = Quaternion.Euler(-48f - 4f * transfer, 0f, 0f);
                stance.ElbowR = Quaternion.Euler(-59f + 5f * transfer, 0f, 0f);
                stance.WristR = Quaternion.Euler(-8f + 4f * transfer, 24f - 5f * twist, -5f);
                if (crouch > 0f)
                {
                    // The same arms as in the quiet walk, on the beat of these steps.
                    var low = stance;
                    SneakMotion.Arms(ref low, twist, 0f, 1f - move, 0f);
                    stance.ArmL = Quaternion.Slerp(stance.ArmL, low.ArmL, crouch);
                    stance.ArmR = Quaternion.Slerp(stance.ArmR, low.ArmR, crouch);
                    stance.ElbowL = Quaternion.Slerp(stance.ElbowL, low.ElbowL, crouch);
                    stance.ElbowR = Quaternion.Slerp(stance.ElbowR, low.ElbowR, crouch);
                }
            }

            // Wait for the final step to settle. The bow keeps its exact line of aim.
            _still = active && !aim && speed < 0.06f && pace < 0.06f ? _still + dt : 0f;
            var rise = _still > 0f ? Breathe(ref stance, guard) : 0f;
            var left = Step(_phase, -1f, stride, move, run, crouch, out stance.AnkleL, out LoadLeft);
            var right = Step(Mathf.Repeat(_phase + 0.5f, 1f), 1f, stride, move, run, crouch, out stance.AnkleR, out LoadRight);
            Flight = Mathf.Min(left.y, right.y) * 0.68f;
            float airL = left.y, airR = right.y;
            left -= stance.Hips * rig.LegL.localPosition;
            right -= stance.Hips * rig.LegR.localPosition;
            left.x -= Sway;
            right.x -= Sway;
            // Share a single pelvis height. Lower it on the wide beat before a boot reaches
            // the limit of its chain, keeping a little flexion even at full extension.
            float compression = 0.069f + 0.041f * _brace + crouch * (0.271f - 0.034f * _brace) - rise
                              + move * (0.027f * Mathf.Cos(beat * 2f - 0.52f) + 0.023f);
            var neutral = rig.LegL.localPosition.y + rig.KneeL.localPosition.y + rig.AnkleL.localPosition.y;
            var height = Mathf.Min(-neutral - compression,
                Mathf.Min(Reach(left, rig.KneeL, rig.AnkleL), Reach(right, rig.KneeR, rig.AnkleR)));
            left.y -= height;
            right.y -= height;
            Solve(stance.Hips, rig.KneeL, rig.AnkleL, left, -14f + 13f * side, out stance.LegL, out stance.KneeL);
            Solve(stance.Hips, rig.KneeR, rig.AnkleR, right, 19f + 13f * side, out stance.LegR, out stance.KneeR);
            stance.ToesL = stance.ToesR = Quaternion.identity;
            if (crouch > 0.001f)
            {
                // Crouched, the heel of the boot behind comes up as it does in the quiet walk (SneakMotion).
                Lower(stance.Hips, rig.KneeL, rig.AnkleL, rig.ToesL, left, rises.x, -14f + 13f * side, slope.x, airL, crouch,
                    ref stance.AnkleL, ref stance.ToesL, ref stance.LegL, ref stance.KneeL);
                Lower(stance.Hips, rig.KneeR, rig.AnkleR, rig.ToesR, right, rises.y, 19f + 13f * side, slope.y, airR, crouch,
                    ref stance.AnkleR, ref stance.ToesR, ref stance.LegR, ref stance.KneeR);
            }
            stance.FootFreeL = stance.FootFreeR = 0f;
            pose = CharacterAnimator.Mix(pose, stance, Mathf.SmoothStep(0f, 1f, Weight));
        }

        private static void Lower(Quaternion hips, Transform knee, Transform ankle, Transform toes, Vector3 foot, float rise,
            float yaw, float slope, float air, float crouch, ref Quaternion sole, ref Quaternion toe, ref Quaternion thigh, ref Quaternion shin)
        {
            Quaternion lowSole = sole, lowToe = toe;
            SneakMotion.Stand(hips, knee, ankle, toes, foot, rise, yaw, slope, air, ref lowSole, ref lowToe, out var lowThigh, out var lowShin);
            sole = Quaternion.Slerp(sole, lowSole, crouch);
            toe = Quaternion.Slerp(toe, lowToe, crouch);
            thigh = Quaternion.Slerp(thigh, lowThigh, crouch);
            shin = Quaternion.Slerp(shin, lowShin, crouch);
        }

        // Move the pelvis before solving both legs, keeping the boot targets fixed.
        // The sword follows the chest a little late. The shield stays braced in guard.
        private float Breathe(ref Pose stance, bool guard)
        {
            float t = Time.time;
            float amount = Mathf.SmoothStep(0f, 1f, _still / 0.48f) * (1f - 0.32f * _brace);
            float phase = t * 2.25f + 0.38f * Mathf.Sin(t * 0.74f);
            float breath = Mathf.Sin(phase) * amount;
            float follow = Mathf.Sin(phase - 0.42f) * amount;
            float shift = Mathf.Sin(t * 1.23f + 0.55f * Mathf.Sin(t * 0.5f)) * amount;
            Sway += 0.015f * shift;
            stance.Hips *= Quaternion.Euler(0f, 1.4f * shift, -0.85f * shift);
            stance.Torso *= Quaternion.Euler(-1.55f * breath, -1.8f * shift, 1.15f * shift);
            stance.Head *= Quaternion.Euler(1.15f * follow, 0.4f * shift, -0.3f * shift);
            stance.ElbowR *= Quaternion.Euler(-2.4f * follow, 0f, 0f);
            if (!guard) stance.ArmL *= Quaternion.Euler(-1.6f * follow, 0f, 1.2f * shift);
            return 0.0055f * breath;
        }

        // The sole travels against the measured local velocity at mid-stance. Its
        // lateral arc is shorter than the fore-aft arc so the boots never cross.
        private static Vector3 Step(float t, float side, Vector3 stride, float move, float run, float crouch, out Quaternion foot, out float load)
        {
            // Land the leading boot a little earlier. Push off the rear boot
            // before the feet gather for the next sideways bound.
            var lateral = Mathf.Clamp(stride.x / 1.6f, -1f, 1f);
            t = Mathf.Repeat(t + side * lateral * 0.042f * (1f - crouch), 1f);
            float radius = Mathf.Lerp(0.145f, 0.168f, run);
            float support = Mathf.Min(Mathf.Lerp(0.176f, 0.11f, run), radius * 0.87f / Mathf.Max(0.1f, Mathf.Abs(stride.x)));
            support = Mathf.Lerp(support, 0.255f, crouch);
            float time = Mathf.Min(t, 1f - t);
            load = 1f - Mathf.SmoothStep(0f, 1f, (time - support) * 29f);
            float swing = Mathf.InverseLerp(support, 1f - support, t);
            var lift = Mathf.Sin(swing * Mathf.PI) * move;
            var wave = Mathf.Sin(2f * Mathf.PI * t);
            // In support the trajectory is linear. Ease the velocity to zero over the
            // next few centimetres and use the unloaded swing to recover the distance.
            float ease = support * 0.3f;
            float peak = support + ease * 0.5f;
            float arc;
            if (time <= support) arc = time;
            else if (time < support + ease)
            {
                var u = time - support;
                arc = time - 0.5f * u * u / ease;
            }
            else arc = peak * Mathf.Cos(Mathf.InverseLerp(support + ease, 0.5f, time) * Mathf.PI * 0.5f);
            var width = Mathf.Max(0.165f, peak * Mathf.Abs(stride.x) + 0.096f);
            var across = side * width - Mathf.Sign(wave) * stride.x * arc;
            var fore = wave * Mathf.Clamp(stride.z / (2f * Mathf.PI), -0.36f, 0.36f);
            // The long support of the crouched step keeps pace with the ground all the way, or the heel rises for the wrong spot.
            fore = Mathf.Lerp(fore, Mathf.Sign(wave) * Mathf.Clamp(stride.z, -1.2f, 1.2f) * arc, crouch);
            var along = -side * (0.084f - run * 0.04f) - fore;
            var roll = lift * (11f + 9f * run) * Mathf.Cos(swing * Mathf.PI);
            foot = Quaternion.Euler(roll, side * 12f + stride.x * 6f, 0f);
            return new Vector3(across, lift * Mathf.Lerp(0.097f, 0.165f, run) * (1f - 0.3f * crouch), along);
        }

        internal static float Reach(Vector3 foot, Transform knee, Transform ankle)
        {
            var radius = knee.localPosition.magnitude + ankle.localPosition.magnitude - 0.014f;
            return foot.y + Mathf.Sqrt(Mathf.Max(0f, radius * radius - foot.x * foot.x - foot.z * foot.z));
        }

        // Solve in the rig's neutral frame. Both segments share the same bending
        // plane, so the knees continue to point out over the boots during a retreat.
        internal static void Solve(Quaternion hips, Transform knee, Transform ankle, Vector3 foot, float yaw,
            out Quaternion thigh, out Quaternion shin)
        {
            var a = knee.localPosition;
            var b = ankle.localPosition;
            var axis = foot.normalized;
            var pole = Quaternion.Euler(0f, yaw, 0f);
            var bend = Vector3.ProjectOnPlane(pole * Vector3.forward, axis).normalized;
            var d = (foot.sqrMagnitude + a.sqrMagnitude - b.sqrMagnitude) / Mathf.Max(0.001f, 2f * foot.magnitude);
            var joint = axis * d + bend * Mathf.Sqrt(Mathf.Max(0f, a.sqrMagnitude - d * d));
            var upper = Quaternion.FromToRotation(pole * a, joint) * pole;
            var lower = Quaternion.FromToRotation(pole * b, foot - joint) * pole;
            thigh = Quaternion.Inverse(hips) * upper;
            shin = Quaternion.Inverse(upper) * lower;
        }
    }
}
