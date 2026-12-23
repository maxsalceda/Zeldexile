using UnityEngine;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Low, quiet travel. The planted boot stays in world space. The free foot
    /// can finish its step after the stick has returned to centre.
    /// </summary>
    internal sealed class SneakMotion
    {
        private bool _ready, _swing, _left;
        private Vector3 _worldL, _worldR, _last, _takeoff;
        private float _time, _length, _effort, _lead, _lift, _pace;
        public float Sway { get; private set; }
        public float Warmth { get; private set; }
        private float _fireYaw;
        private Vector2 _slope, _rise;
        /// <summary>What the ground does to each boot, eased: the lean of its sole (degrees) and how far it lifts it (m).</summary>
        public Vector2 Slope => _slope;
        public Vector2 Rise => _rise;
        public float LoadLeft { get; private set; }
        public float LoadRight { get; private set; }
        public float Phase => (_left ? 0.5f : 0f) + _time * 0.5f;

        public void Reset()
        {
            _ready = _swing = false;
            _pace = _effort = _time = Sway = Warmth = _fireYaw = 0f;
            _slope = _rise = Vector2.zero;
        }

        private static Vector3 Footprint(Transform body, Vector3 point, float side)
        {
            var p = body.InverseTransformPoint(point);
            p.y = 0f;
            // An abrupt reversal can put last frame's supporting boot behind
            // the opposite thigh. Roll the support around the turn in that case.
            p.x = side * Mathf.Clamp(p.x * side, 0.083f, 0.234f);
            p.z = Mathf.Clamp(p.z, -0.395f, 0.323f);
            return p;
        }

        private void Advance(Transform body, CharacterRig rig, float speed, float dt)
        {
            var delta = body.position - _last;
            delta.y = 0f;
            if (!_ready || delta.sqrMagnitude > 0.64f)
            {
                _ready = true;
                _swing = false;
                _worldL = rig.AnkleL.position;
                _worldR = rig.AnkleR.position;
                _left = Vector3.Dot(_worldL - _worldR, body.forward) < 0f;
                _time = 0f;
            }
            _last = body.position;
            speed = Mathf.Min(Mathf.Min(1.25f, speed), delta.magnitude / Mathf.Max(0.001f, dt));
            _pace = Mathf.Lerp(_pace, speed, 1f - Mathf.Exp(-21f * dt));
            if (!_swing && speed > 0.055f)
            {
                _swing = true;
                _takeoff = _left ? _worldL : _worldR;
                _length = 0.5f / (0.541f + 0.414f * speed);
                _lift = Mathf.Lerp(0.048f, 0.091f, speed);
                _lead = speed * _length * 0.44f;
            }
            if (_swing)
            {
                // Shorten a step on braking. Keep a stagger at rest rather than
                // dragging the support foot to bring both heels into line.
                var brake = Mathf.InverseLerp(0.24f, 0.025f, speed);
                _time = Mathf.Min(1f, _time + dt * (1f + brake * 0.85f) / _length);
                var other = _left ? _worldR : _worldL;
                var support = Vector3.Dot(other - body.position, body.forward);
                var rest = Mathf.Clamp(0.105f - support * 0.78f, -0.098f, 0.172f);
                _lead = Mathf.Lerp(_lead, Mathf.Lerp(0.44f * speed * _length, rest, brake),
                    1f - Mathf.Exp(-16f * dt));
                var side = _left ? -1f : 1f;
                var ahead = Mathf.Max(0f, 0.94f - _time) * _length * _pace;
                var goal = body.TransformPoint(new Vector3(0.139f * side, 0f, _lead + ahead));
                var f = Mathf.SmoothStep(0f, 1f, (_time - 0.074f) / 0.866f);
                var foot = Vector3.Lerp(_takeoff, goal, f);
                if (_left) _worldL = foot;
                else _worldR = foot;
                if (_time >= 1f)
                {
                    _left = !_left;
                    _swing = false;
                    _time = 0f;
                }
            }
            var effort = _swing ? Mathf.Lerp(0.32f, 1f, _pace) : 0f;
            _effort = Mathf.Lerp(_effort, effort, 1f - Mathf.Exp(-12f * dt));
        }

        public Pose Step(Transform body, CharacterRig rig, float speed, float yawRate, Vector2 slope, Vector2 rise, float dt, Vector3? hearth, out Vector2 gaze)
        {
            Advance(body, rig, speed, dt);
            var left = Footprint(body, _worldL, -1f);
            var right = Footprint(body, _worldR, 1f);
            // Limit even the remembered position to the reachable side of each leg.
            _worldL = body.TransformPoint(left);
            _worldR = body.TransformPoint(right);
            var t = Mathf.InverseLerp(0.06f, 0.94f, _time);
            var passing = Mathf.Sin(t * Mathf.PI);
            var side = _left ? -1f : 1f;
            var lift = _lift * passing * passing * (1f + 0.17f * Mathf.Cos(t * Mathf.PI));
            var roll = passing * (17f * Mathf.Cos(t * Mathf.PI) + 6f);
            var release = Mathf.SmoothStep(0f, 1f, passing * 2.4f);
            LoadLeft = _left ? 1f - release : 1f;
            LoadRight = _left ? 1f : 1f - release;
            var swing = new Vector3(side * passing * 0.023f, lift + Mathf.Max(0f, roll) * 0.0023f, 0f);
            if (_left) left += swing;
            else right += swing;

            float clock = Time.time;
            var breath = Mathf.Sin(clock * 2.69f + 0.36f * Mathf.Sin(clock * 0.73f));
            var still = 1f - _effort;
            var glance = Mathf.Sin(1.12f * clock) * Mathf.SmoothStep(0f, 1f, 1.7f * Mathf.Sin(0.83f * clock)) * still;
            var turn = Mathf.Clamp(0.057f * yawRate, -16f, 16f);
            gaze = new Vector2(0.65f * glance + 0.044f * turn, 0.12f);
            var transfer = Mathf.Sin(Phase * 2f * Mathf.PI) * _effort;
            var stagger = Mathf.Clamp((left.z - right.z) * 2.16f, -1f, 1f);
            var lead = Mathf.Cos(Phase * 2f * Mathf.PI - 0.23f) * _effort;
            Sway = -0.047f * transfer + 0.011f * still * Mathf.Sin(1.58f * clock);
            var offset = -0.123f - 0.012f * passing * _effort;
            var hips = Quaternion.Euler(14f, 7f * stagger, 2.7f * transfer);
            var chest = Quaternion.Euler(35f - 1.48f * breath + 2.5f * _effort,
                -15f * stagger + turn * 0.31f + 2f * glance, -4f * transfer);
            var head = Quaternion.Inverse(hips * chest) *
                       Quaternion.Euler(8f - breath * 0.96f, 12f * glance + turn, transfer * 1.1f);
            var pose = new Pose
            {
                Hips = hips, HipsOffsetZ = offset, Torso = chest, Head = head,
                AnkleL = Quaternion.Euler(_left ? roll : 0f, -9f, 0f),
                AnkleR = Quaternion.Euler(_left ? 0f : roll, 9f, 0f),
                ToesL = Quaternion.Euler(_left ? -0.34f * roll : 0f, 0f, 0f),
                ToesR = Quaternion.Euler(_left ? 0f : -0.34f * roll, 0f, 0f),
                FingersL = Quaternion.Euler(-24f - 4f * breath, 0f, 0f),
                FingersR = Quaternion.Euler(-26f - 4f * breath, 0f, 0f)
            };
            Arms(ref pose, lead, transfer, still, breath);

            if (hearth.HasValue || Warmth > 0f)
                RestByFire(body, hearth, speed, dt, breath, ref pose, ref gaze);

            // Keep both chains on one pelvis, with the weight just behind the
            // knees and a small rise when passing over the loaded boot.
            var pelvis = new Vector3(Sway, 0f, offset);
            left -= pelvis + hips * rig.LegL.localPosition;
            right -= pelvis + hips * rig.LegR.localPosition;
            var neutral = rig.LegL.localPosition.y + rig.KneeL.localPosition.y + rig.AnkleL.localPosition.y;
            var height = -neutral - 0.322f + 0.0065f * breath + 0.026f * passing * passing * _effort;
            height = Mathf.Min(height, Mathf.Min(DuelFootwork.Reach(left, rig.KneeL, rig.AnkleL),
                DuelFootwork.Reach(right, rig.KneeR, rig.AnkleR)));
            left.y -= height;
            right.y -= height;
            // On uneven ground each sole tilts with what is under it, and the hips come down to the lower boot. Both fold the
            // ankle, so the heel is worked out with the slope of each sole and how far the ground brings it up to the hips.
            _slope = Vector2.Lerp(_slope, slope, 1f - Mathf.Exp(-16f * dt));
            _rise = Vector2.Lerp(_rise, rise, 1f - Mathf.Exp(-16f * dt));
            Stand(hips, rig.KneeL, rig.AnkleL, rig.ToesL, left, _rise.x, -17f, _slope.x, _left ? lift : 0f, ref pose.AnkleL, ref pose.ToesL, out pose.LegL, out pose.KneeL);
            Stand(hips, rig.KneeR, rig.AnkleR, rig.ToesR, right, _rise.y, 17f, _slope.y, _left ? 0f : lift, ref pose.AnkleR, ref pose.ToesR, out pose.LegR, out pose.KneeR);
            return pose;
        }

        /// <summary>
        /// The arms of anyone low on his feet. The knees come up to where the hands hang, so the elbows open to the sides and
        /// the forearms go ahead: the hands ride in front of the knees and over them, and swing little. The left one is held
        /// high and close, on guard, and the right one lower and wider, for balance. The elbow closes as its arm goes back and
        /// opens as it comes forward, so the hand slides along instead of pumping up and down. The angles are the body's, not
        /// the chest's, which leans over by a different amount in each stance.
        /// </summary>
        internal static void Arms(ref Pose pose, float lead, float transfer, float still, float breath)
        {
            var frame = Quaternion.Inverse(pose.Hips * pose.Torso);
            pose.ArmL = frame * Quaternion.Euler(4f + 8f * lead - 2f * still, 18f, -32f - 3f * transfer);
            pose.ArmR = frame * Quaternion.Euler(12f - 9f * lead + 2f * still, -8f, 37f - 3f * transfer);
            pose.ElbowL = Quaternion.Euler(-86f - 4f * lead - 1.5f * breath, 0f, 0f);
            pose.ElbowR = Quaternion.Euler(-62f + 6f * lead - 1.5f * breath, 0f, 0f);
            pose.WristL = Quaternion.Euler(-14f - 4f * lead, -14f, 6f);
            pose.WristR = Quaternion.Euler(-14f + 4f * lead, 14f, -6f);
        }

        // Down to this angle between shin and sole the foot stays flat. An ankle closes to about 35 degrees.
        private const float FlatLean = 25f, ClosedLean = 36f;

        // This low, the boot left behind has the shin almost lying over it. The heel comes off the ground and the foot
        // turns about its ball, with the toes flat, until the ankle closes no further than one does.
        internal static void Stand(Quaternion hips, Transform knee, Transform ankle, Transform toes, Vector3 foot, float rise,
            float yaw, float climb, float air, ref Quaternion sole, ref Quaternion toe, out Quaternion thigh, out Quaternion shin)
        {
            var ground = Vector3.up * rise;
            DuelFootwork.Solve(hips, knee, ankle, foot + ground, yaw, out thigh, out shin);
            var over = Lean(hips, thigh, shin, ankle, sole) + climb - FlatLean;
            if (over <= 0f || toes == null)
            {
                DuelFootwork.Solve(hips, knee, ankle, foot, yaw, out thigh, out shin);
                return;
            }

            const float room = ClosedLean - FlatLean;
            var goal = FlatLean + room * over / (over + room) - climb;
            var flat = sole;
            var ball = foot + flat * toes.localPosition;
            float low = 0f, high = 70f, heel = 0f;
            for (var i = 0; i < 9; i++)
            {
                heel = (low + high) * 0.5f;
                sole = flat * Quaternion.Euler(heel, 0f, 0f);
                DuelFootwork.Solve(hips, knee, ankle, ball + ground - sole * toes.localPosition, yaw, out thigh, out shin);
                if (Lean(hips, thigh, shin, ankle, sole) > goal) low = heel;
                else high = heel;
            }

            // The feet are brought to the ground after this pose (CharacterAnimator.AdaptFeetToGround).
            DuelFootwork.Solve(hips, knee, ankle, ball - sole * toes.localPosition, yaw, out thigh, out shin);
            // The toes stay level with the ground until the boot is well clear of it. Hanging any sooner they would touch first,
            // and the hips would rise off the boot that carries the weight.
            toe *= Quaternion.Euler(-heel * Mathf.Lerp(1f, 0.34f, Mathf.InverseLerp(0.050f, 0.085f, air)), 0f, 0f);
        }

        /// <summary>How far the shin leans over the toes, in degrees from square to the sole.</summary>
        private static float Lean(Quaternion hips, Quaternion thigh, Quaternion shin, Transform ankle, Quaternion sole)
        {
            var up = Quaternion.Inverse(sole) * (hips * thigh * shin * -ankle.localPosition);
            return Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg;
        }

        // With empty hands the hero can warm his palms at a lit hearth. Let
        // one hand arrive first and turn the other over to catch the heat.
        private void RestByFire(Transform body, Vector3? hearth, float speed, float dt, float breath,
            ref Pose pose, ref Vector2 gaze)
        {
            var to = hearth.HasValue ? body.InverseTransformPoint(hearth.Value) : Vector3.zero;
            var yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            var ready = speed < 0.05f && !_swing && to.z > 0.58f && to.sqrMagnitude < 5.1f && Mathf.Abs(yaw) < 42f;
            Warmth = Mathf.MoveTowards(Warmth, ready ? 1f : 0f, dt * (ready ? 1.32f : 5.4f));
            if (ready) _fireYaw = Mathf.Lerp(_fireYaw, yaw, 1f - Mathf.Exp(-8f * dt));
            float left = Mathf.SmoothStep(0f, 1f, Warmth * 1.28f);
            float right = Mathf.SmoothStep(0f, 1f, (Warmth - 0.16f) / 0.84f);
            var rub = Mathf.Sin(2.4f * Time.time + 1.26f);
            var turn = Quaternion.Euler(0f, _fireYaw * 0.82f, 0f);
            var spine = pose.Hips * pose.Torso;
            var frame = Quaternion.Inverse(spine) * turn;
            pose.Head = Quaternion.Slerp(pose.Head, frame * Quaternion.Euler(21f + breath * 2f, 0f, -4f), left);
            pose.ArmL = Quaternion.Slerp(pose.ArmL, frame * Quaternion.Euler(-49f + 3f * breath, 9f, -12f), left);
            pose.ArmR = Quaternion.Slerp(pose.ArmR, frame * Quaternion.Euler(-42f - 3f * rub, -9f, 12f), right);
            pose.ElbowL = Quaternion.Slerp(pose.ElbowL, Quaternion.Euler(-54f, 8f, -5f), left);
            pose.ElbowR = Quaternion.Slerp(pose.ElbowR, Quaternion.Euler(-61f + 4f * breath, -8f, 5f), right);
            pose.WristL = Quaternion.Slerp(pose.WristL, Quaternion.Euler(-18f, 51f - 7f * rub, -12f), left);
            pose.WristR = Quaternion.Slerp(pose.WristR, Quaternion.Euler(-21f, -39f + 21f * rub, 17f), right);
            pose.FingersL = Quaternion.Slerp(pose.FingersL, Quaternion.Euler(-7f + 3f * rub, 0f, 0f), left);
            pose.FingersR = Quaternion.Slerp(pose.FingersR, Quaternion.Euler(-10f - 5f * rub, 0f, 0f), right);
            gaze = Vector2.Lerp(gaze, new Vector2(rub * 0.18f, -0.22f), left);
        }
    }
}
