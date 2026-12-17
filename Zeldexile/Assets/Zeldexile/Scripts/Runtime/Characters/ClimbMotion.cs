using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>Retarget the climbing cycle to the actual face. Opposite hand and
    /// toe share the load. One pair grips while the other reaches around the rock.</summary>
    internal sealed class ClimbMotion
    {
        private const float Stride = 1.15f;
        private const float Traverse = 0.88f;
        private float _phase, _entry, _energy, _clock;
        private Vector2 _heading;
        private bool _applied;
        private Vector3 _pelvis;
        private Limb _leftArm, _rightArm, _leftLeg, _rightLeg;

        // Save the authored rotations before the solve. Otherwise next frame's
        // clip blending would accumulate the change in elbow and knee planes.
        private struct Limb
        {
            private Quaternion _a, _b, _c;
            public void Place(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole,
                              Quaternion end, float weight)
            {
                _a = a.localRotation;
                _b = b.localRotation;
                _c = c.localRotation;
                LimbReach.Solve(a, b, c, target, pole, weight);
                c.rotation = Quaternion.Slerp(c.rotation, end, weight);
            }
            public void Restore(Transform a, Transform b, Transform c)
            {
                a.localRotation = _a;
                b.localRotation = _b;
                c.localRotation = _c;
            }
        }

        public void Restore(CharacterRig r, bool active)
        {
            if (!active)
            {
                _entry = _energy = 0f;
                _phase = 0.05f;
                _heading = Vector2.up;
                _applied = false;
                return;
            }
            if (!_applied) return;
            _applied = false;
            r.Hips.localPosition = _pelvis;
            _leftArm.Restore(r.ArmL, r.ElbowL, r.WristL);
            _rightArm.Restore(r.ArmR, r.ElbowR, r.WristR);
            _leftLeg.Restore(r.LegL, r.KneeL, r.AnkleL);
            _rightLeg.Restore(r.LegR, r.KneeR, r.AnkleR);
        }

        private static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        public void Prepare(PlayerMotor motor, CharacterRig rig, ref CharacterAnimator.Pose pose, float dt)
        {
            var local = motor.transform.InverseTransformDirection(motor.Velocity);
            var pace = new Vector2(local.x / Traverse, local.y / Stride);
            var speed = pace.magnitude;
            var impulse = motor.ImpulsePhase;
            var t = motor.PullUp;
            _entry = Mathf.Min(1f, _entry + dt * 5.6f);
            _clock += dt;
            _energy = Mathf.Lerp(_energy, speed > 0.05f ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));
            if (speed > 0.05f && t < 0f && impulse < 0f)
            {
                _phase = Mathf.Repeat(_phase + speed * dt, 1f);
                _heading = Vector2.Lerp(_heading, pace.normalized, 1f - Mathf.Exp(-12f * dt));
            }
            var sway = Mathf.Cos((_phase - 0.26f) * 2f * Mathf.PI);
            var rest = (1f - _energy) * Mathf.Sin(_clock * 3.15f);
            pose.HipsOffsetZ = 0.108f + 0.010f * sway * _energy;
            pose.Hips = Quaternion.Slerp(pose.Hips, Quaternion.Euler(7f, -8f * sway, -3f * sway), 0.62f);
            pose.HipsOffsetY = -0.025f + 0.012f * rest;
            pose.FingersL = pose.FingersR = Quaternion.Euler(-24f, 0f, 0f);
            pose.Torso = Quaternion.Slerp(pose.Torso, Quaternion.Euler(9f + rest, 8f * sway, 5f * sway), 0.62f);
            var glance = Quaternion.Euler(-18f * _heading.y - 3f, 34f * _heading.x, 0f);
            pose.Head = Quaternion.Slerp(pose.Head, glance, 0.82f);
            if (t > 0.62f && rig.Idle != null)
                pose = CharacterAnimator.Mix(pose, rig.Idle.Sample(0), Ease(0.62f, 0.84f, t));
        }

        private static float Pulse(float t) => t <= 0f || t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI);

        // During the stance the offset changes by exactly minus the distance
        // travelled. At release the hand loops out, up, and back into the rock.
        private Vector2 Sweep(float phase, float contact, out float lift)
        {
            var f = Mathf.Repeat(phase, 1f);
            var flight = Mathf.InverseLerp(contact, 1f, f);
            lift = Pulse(flight) * _energy;
            var distance = contact * 0.5f - f + Mathf.SmoothStep(0f, 1f, flight);
            return new Vector2(_heading.x * Traverse, _heading.y * Stride) * distance;
        }

        public void Attach(CharacterRig r, PlayerMotor motor)
        {
            if (r.Hips == null || r.ArmL == null || r.ArmR == null || r.WristL == null || r.WristR == null ||
                r.ElbowL == null || r.ElbowR == null || r.KneeL == null || r.KneeR == null ||
                r.AnkleL == null || r.AnkleR == null || r.LegL == null || r.LegR == null) return;
            _applied = true;
            _pelvis = r.Hips.localPosition;
            var root = motor.transform;
            var wall = motor.WallNormal;
            var front = new Vector3(-wall.x, 0, -wall.z).normalized;
            var right = Vector3.Cross(Vector3.up, front);
            var facing = Quaternion.LookRotation(front);
            var t = motor.PullUp;
            var lift = Pulse(motor.ImpulsePhase);
            var weight = Ease(0f, 1f, _entry);
            var rock = root.position;
            var tip = motor.Lip;
            var body = r.Hips.position;
            body += right * (-0.041f * Mathf.Cos((_phase - 0.26f) * Mathf.PI * 2f) * weight);
            if (t >= 0f)
            {
                // The capsule must clear the lip before moving over it. The
                // pelvis is still low here, balancing on the palms and lead knee.
                var rise = 0.36f * Ease(0f, 0.58f, t) + 0.61f * Ease(0.49f, 1f, t);
                var advance = -0.36f + 0.85f * Ease(0.22f, 0.96f, t);
                body = Vector3.Lerp(body, tip + front * advance + Vector3.up * rise,
                    Ease(0f, 0.18f, t) * (1f - Ease(0.82f, 1f, t)));
            }
            r.Hips.position = body;

            void ReachHand(float side, float cycle, Transform a, Transform b, Transform c, ref Limb limb)
            {
                var step = Sweep(cycle, 0.54f, out var air);
                var spread = side * (0.227f + air * 0.071f);
                var reach = rock + right * (spread + step.x) + Vector3.up * (1.390f + step.y);
                if (lift > 0f) reach.y = Mathf.Lerp(reach.y, rock.y + (motor.Slipping ? 1.76f : 1.80f), lift);
                // A contact can be higher than the current arm span on
                // irregular walls. Lower it along the face instead of hovering.
                var maxHeight = a.position.y + 0.432f;
                reach.y = Mathf.Min(maxHeight, reach.y);
                var target = reach + front * 0.38f;
                var palm = 0f;
                if (Physics.Raycast(reach, front, out var hit, 0.91f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    target = hit.point - front * (0.043f + air * 0.091f + lift * 0.067f);
                else if (Physics.Raycast(reach + front * 0.55f + Vector3.up * 0.16f, Vector3.down, out var top, 1.03f,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && top.normal.y > 0.55f)
                {
                    palm = 1f;
                    target = top.point - front * 0.119f + Vector3.up * 0.046f;
                }
                var grip = t >= 0f ? Ease(0f, 0.14f, t) : 0f;
                if (grip > 0f)
                {
                    target = Vector3.Lerp(target, tip + right * (side * 0.272f) + front * 0.045f + Vector3.up * 0.042f, grip);
                    palm = Mathf.Lerp(palm, 1f, grip);
                }
                var pole = right * side * 0.84f - front * 0.67f - Vector3.up * (0.55f - palm * 0.86f);
                var hand = facing * Quaternion.Euler(Mathf.Lerp(-164f, -87f, palm), side * 9f, -side * 7f);
                var release = side < 0 ? Ease(0.46f, 0.66f, t) : Ease(0.54f, 0.73f, t);
                limb.Place(a, b, c, target, pole, hand, weight * (1f - release));
            }

            void BraceBoot(float side, float cycle, Transform a, Transform b, Transform c, Transform toes, ref Limb limb)
            {
                var step = Sweep(cycle, 0.57f, out var air);
                var reach = rock + right * (side * (0.208f + air * 0.086f) + step.x) + Vector3.up * (0.392f + step.y);
                var target = reach + front * 0.43f;
                if (Physics.Raycast(reach, front, out var hit, 0.95f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    target = hit.point;
                target -= front * (0.045f + 0.114f * air + lift * 0.12f);
                var boot = facing * Quaternion.Euler(7f + 20f * air, side * 23f, -5f * side);
                var ankle = target - boot * (toes != null ? toes.localPosition : new Vector3(0, -0.07f, 0.14f));
                if (t >= 0f)
                {
                    var lead = side < 0f;
                    var place = lead ? Ease(0.17f, 0.62f, t) : Ease(0.48f, 0.93f, t);
                    var f = Mathf.Lerp(-0.23f, lead ? 0.38f : 0.17f, Ease(lead ? 0.36f : 0.53f, 1f, place));
                    var h = Mathf.Lerp(lead ? -0.37f : -0.79f, 0.114f, place) + Pulse(place) * (lead ? 0.29f : 0.39f);
                    ankle = Vector3.Lerp(ankle, tip + right * (side * 0.19f) + front * f + Vector3.up * h, Ease(0f, 0.15f, t));
                    boot = Quaternion.Slerp(boot, facing * Quaternion.Euler(0f, side * 9f, 0f), place);
                }
                var pole = front * Mathf.Lerp(0.42f, 1f, Ease(0.38f, 0.89f, t)) +
                           right * side * Mathf.Lerp(1.0f, 0.21f, Ease(0.37f, 0.9f, t));
                limb.Place(a, b, c, ankle, pole, boot, weight * (1f - Ease(0.86f, 1f, t)));
            }

            ReachHand(-1f, _phase, r.ArmL, r.ElbowL, r.WristL, ref _leftArm);
            ReachHand(1f, _phase + 0.5f, r.ArmR, r.ElbowR, r.WristR, ref _rightArm);
            BraceBoot(-1f, _phase + 0.445f, r.LegL, r.KneeL, r.AnkleL, r.ToesL, ref _leftLeg);
            BraceBoot(1f, _phase - 0.055f, r.LegR, r.KneeR, r.AnkleR, r.ToesR, ref _rightLeg);
        }
    }
}
