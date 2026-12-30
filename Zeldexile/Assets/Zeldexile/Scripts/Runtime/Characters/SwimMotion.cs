using UnityEngine;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>Scull in place, then roll from shoulder to shoulder through a front
    /// crawl. The water anchors the head while the legs rise behind the pelvis.</summary>
    internal sealed class SwimMotion
    {
        // The crawl, from treading (0) to swimming (1), and how much of a hurry it shows at the fastest stroke.
        private float _cycle, _pace, _entry, _hurry;
        // Underwater: how much of the dive pose shows, the slope of the path, speed and hurry, and the lean into a turn.
        private float _dive, _slope, _glide, _rush, _bank, _pull;
        private bool _posing;
        private Quaternion _upperL, _upperR, _lowerL, _lowerR, _handL, _handR;

        // Wrist path in metres from the shoulder, in the swimmer's heading frame, for an arm as long as Kaya's.
        // Fingertips enter, catch, pull below the ribs, push to the hip, then recover
        // with the elbow leading. The other arm is half a cycle ahead.
        private static readonly Vector3[] Stroke =
        {
            new(0.010f, 0.005f, 0.504f), new(0.012f,-0.089f, 0.532f),
            new(0.044f,-0.260f, 0.432f), new(0.066f,-0.421f, 0.232f),
            new(0.031f,-0.415f,-0.055f), new(0.043f,-0.277f,-0.319f),
            new(0.086f,-0.110f,-0.487f), new(0.183f, 0.073f,-0.425f),
            new(0.320f, 0.160f,-0.188f), new(0.344f, 0.190f, 0.100f),
            new(0.241f, 0.182f, 0.336f), new(0.087f, 0.125f, 0.450f)
        };

        // Breaststroke of a diver, both arms together: a long glide with the hands ahead, a wide pull back
        // to the ribs and a narrow recovery under the chin.
        private static readonly Vector3[] Breast =
        {
            new(-0.055f, 0.030f, 0.545f), new(-0.050f, 0.028f, 0.548f),
            new(-0.030f, 0.020f, 0.545f), new( 0.130f, 0.000f, 0.500f),
            new( 0.345f,-0.030f, 0.340f), new( 0.420f,-0.090f, 0.070f),
            new( 0.300f,-0.190f,-0.110f), new( 0.090f,-0.235f, 0.020f),
            new(-0.030f,-0.150f, 0.235f), new(-0.055f,-0.030f, 0.430f)
        };

        private static Vector3 Curve(float phase) => Curve(Stroke, phase);

        private static Vector3 Curve(Vector3[] path, float phase)
        {
            var f = Mathf.Repeat(phase, 1f) * path.Length;
            var i = Mathf.FloorToInt(f);
            var t = f - i;
            var a = path[(i + path.Length - 1) % path.Length];
            var b = path[i % path.Length];
            var c = path[(i + 1) % path.Length];
            var d = path[(i + 2) % path.Length];
            return b + 0.5f * t * (c - a + t * (2f*a - 5f*b + 4f*c - d + t*(3f*(b-c) + d-a)));
        }

        // Undo the last IK correction so each solve starts from an unmodified pose.
        // On exit keep the actual rendered arms as the start of the blend to walking.
        public void Restore(CharacterRig rig, bool swimming)
        {
            if (!swimming)
            {
                _entry = _pace = _hurry = _dive = 0f;
                _posing = false;
                return;
            }
            if (!_posing) return;
            rig.ArmL.localRotation = _upperL;
            rig.ArmR.localRotation = _upperR;
            rig.ElbowL.localRotation = _lowerL;
            rig.ElbowR.localRotation = _lowerR;
            rig.WristL.localRotation = _handL;
            rig.WristR.localRotation = _handR;
            _posing = false;
        }

        /// <summary>Follows the motor underwater; call before <see cref="Pose"/> every frame.</summary>
        public void Dive(bool under, Vector3 velocity, float slope, bool hurry, float yawRate, float dt)
        {
            float Ease(float rate) => 1f - Mathf.Exp(-rate * dt);
            _dive = Mathf.MoveTowards(_dive, under ? 1f : 0f, dt * 2.9f);
            if (_dive <= 0f)
            {
                _slope = _glide = _rush = _bank = _pull = 0f;
                return;
            }
            var speed = under ? velocity.magnitude : 0f;
            _slope = Mathf.Lerp(_slope, under ? slope : -20f, Ease(7f));
            _glide = Mathf.Lerp(_glide, Mathf.SmoothStep(0f, 1f, speed / 2.4f), Ease(4.6f));
            _rush = Mathf.Lerp(_rush, hurry ? 1f : 0f, Ease(4f));
            _bank = Mathf.Lerp(_bank, Mathf.Clamp(yawRate * 0.17f, -38f, 38f) * _glide, Ease(4f));
            _pull = Mathf.Repeat(_pull + dt * Mathf.Lerp(0.30f, 0.56f, _glide), 1f);
        }

        /// <summary>A diver: flat along his path, wide arm pulls, slow long kicks; hurrying, arms back and the whole body waves.</summary>
        private CharacterAnimator.Pose DivePose()
        {
            var a = _cycle * 2f * Mathf.PI;
            var wave = Mathf.Sin(a * 2f);
            var kick = Mathf.Sin(a * Mathf.Lerp(1f, 2f, _glide)) * Mathf.Lerp(0.55f, 1f, _glide) * (1f - _rush * 0.6f);
            var back = Mathf.Sin(a * Mathf.Lerp(1f, 2f, _glide) - 1.2f) * (1f - _rush * 0.6f);
            var whip = Mathf.Max(0f, Mathf.Sin(a * 2f - 1.1f)) * _rush;
            // Hanging in place the body stands leaning; swimming it lies along the path.
            var forward = Mathf.Lerp(16f + 3f * Mathf.Sin(a), 84f + _slope + 5f * wave * _rush, _glide);
            return new CharacterAnimator.Pose
            {
                Hips = Quaternion.Euler(forward, _bank, 2f * Mathf.Sin(a) * (1f - _glide)),
                Torso = Quaternion.Euler(Mathf.Lerp(5f, -6f, _glide) - 9f * wave * _rush, _bank * 0.35f, 0f),
                Head = Quaternion.Euler(Mathf.Lerp(-8f, -46f, _glide) + 6f * wave * _rush, 0f, 0f),
                ArmL = Quaternion.Euler(-82f, 0f, -48f),
                ArmR = Quaternion.Euler(-82f, 0f, 48f),
                ElbowL = Quaternion.Euler(-26f, 0f, 0f),
                ElbowR = Quaternion.Euler(-26f, 0f, 0f),
                FingersL = Quaternion.Euler(-9f, 0f, 0f),
                FingersR = Quaternion.Euler(-9f, 0f, 0f),
                LegL = Quaternion.Euler(Mathf.Lerp(-24f, -3f, _glide) + kick * 21f + 13f * wave * _rush, 0f, Mathf.Lerp(-11f, -3f, _glide)),
                LegR = Quaternion.Euler(Mathf.Lerp(-24f, -3f, _glide) - kick * 21f + 13f * wave * _rush, 0f, Mathf.Lerp(11f, 3f, _glide)),
                KneeL = Quaternion.Euler(Mathf.Lerp(34f, 8f, _glide) + Mathf.Max(0f, back) * 27f + whip * 34f, 0f, 0f),
                KneeR = Quaternion.Euler(Mathf.Lerp(34f, 8f, _glide) + Mathf.Max(0f, -back) * 27f + whip * 34f, 0f, 0f),
                AnkleL = Quaternion.Euler(46f + 8f * kick, 0f, 0f),
                AnkleR = Quaternion.Euler(46f - 8f * kick, 0f, 0f),
                HipsOffsetY = Mathf.Lerp(0.02f, 0.06f, _glide) + 0.03f * Mathf.Sin(a) * (1f - _glide)
            };
        }

        public CharacterAnimator.Pose Pose(float speed, float dt)
        {
            var pose = Surface(speed, dt);
            return _dive <= 0f ? pose : CharacterAnimator.Mix(pose, DivePose(), Mathf.SmoothStep(0f, 1f, _dive));
        }

        private CharacterAnimator.Pose Surface(float speed, float dt)
        {
            _entry = Mathf.Min(1f, _entry + dt * 4.5f);
            _pace = Mathf.Lerp(_pace, Mathf.SmoothStep(0f, 1f, speed / 1.35f), 1f - Mathf.Exp(-6.4f * dt));
            _hurry = Mathf.Lerp(_hurry, Mathf.InverseLerp(Domain.SwimRules.BriskSpeed, Domain.SwimRules.FastSpeed, speed), 1f - Mathf.Exp(-5f * dt));
            // Long calm strokes when slow; past the brisk stroke he pulls harder rather than much quicker.
            var strokes = 0.24f + 0.343f * Mathf.Min(speed, Domain.SwimRules.BriskSpeed) + 0.17f * Mathf.Max(0f, speed - Domain.SwimRules.BriskSpeed);
            _cycle = Mathf.Repeat(_cycle + dt * Mathf.Lerp(0.51f, strokes, _pace), 1f);
            var phase = _cycle * 2f * Mathf.PI;
            var roll = Mathf.Sin(phase) * _pace;
            var kick = Mathf.Sin(phase * 3f) * _pace + Mathf.Sin(phase) * (1f - _pace);
            var beat = 16f + 7f * _hurry;
            var bend = Mathf.Sin(phase * 3f - 1.1f) * _pace + Mathf.Sin(phase - 1.6f) * (1f - _pace);
            var forward = Mathf.Lerp(13f, 75f + 6f * _hurry, _pace);
            // With the body horizontal, local Y turns the shoulders about the spine.
            return new CharacterAnimator.Pose
            {
                Hips = Quaternion.Euler(forward, 7f * roll, Mathf.Sin(phase) * 2.2f),
                Torso = Quaternion.Euler(Mathf.Lerp(6f, -8f, _pace), 18f * roll, -3f * roll),
                Head = Quaternion.Euler(2f - forward * 0.84f, -17f * roll, 11f * roll),
                ArmL = Quaternion.Euler(-82f, 0, -48f),
                ArmR = Quaternion.Euler(-82f, 0, 48f),
                ElbowL = Quaternion.Euler(-32f, 0, 0),
                ElbowR = Quaternion.Euler(-32f, 0, 0),
                FingersL = Quaternion.Euler(-11f, 0, 0),
                FingersR = Quaternion.Euler(-11f, 0, 0),
                LegL = Quaternion.Euler(Mathf.Lerp(-41f, -7f, _pace) + kick * beat, 0, Mathf.Lerp(-18f, -3f, _pace)),
                LegR = Quaternion.Euler(Mathf.Lerp(-41f, -7f, _pace) - kick * beat, 0, Mathf.Lerp(18f, 3f, _pace)),
                KneeL = Quaternion.Euler(Mathf.Lerp(46f, 9f, _pace) + Mathf.Max(0, bend) * 24f, 0, 0),
                KneeR = Quaternion.Euler(Mathf.Lerp(46f, 9f, _pace) + Mathf.Max(0, -bend) * 24f, 0, 0),
                AnkleL = Quaternion.Euler(42f + 9f * kick, 0, 0),
                AnkleR = Quaternion.Euler(42f - 9f * kick, 0, 0),
                HipsOffsetY = 0.05f + 0.27f * _pace
            };
        }

        public void Float(CharacterRig rig, WaterVolume water, float depthWeight)
        {
            var root = rig.transform;
            if (rig.Head == null || rig.Hips == null) return;
            var a = _cycle * 2f * Mathf.PI;
            var waterY = water != null ? water.HeightAt(rig.Head.position) : root.position.y + 1.4f;
            var chin = Mathf.Lerp(0.098f + Mathf.Sin(a) * 0.023f, 0.068f + Mathf.Cos(2f * a) * 0.018f, _pace);
            var lift = waterY + chin * rig.Body.Head - rig.Head.position.y;
            var under = Mathf.SmoothStep(0f, 1f, _dive);
            rig.Hips.position += Vector3.up * lift * depthWeight * (1f - under) * Mathf.SmoothStep(0f, 1f, _entry * 1.7f);
            if (rig.ArmL == null || rig.ArmR == null || rig.ElbowL == null || rig.ElbowR == null ||
                rig.WristL == null || rig.WristR == null) return;
            _upperL = rig.ArmL.localRotation;
            _upperR = rig.ArmR.localRotation;
            _lowerL = rig.ElbowL.localRotation;
            _lowerR = rig.ElbowR.localRotation;
            _handL = rig.WristL.localRotation;
            _handR = rig.WristR.localRotation;
            _posing = true;
            var weight = Mathf.SmoothStep(0f, 1f, _entry) * depthWeight;
            StrokeArm(root, rig.ArmL, rig.ElbowL, rig.WristL, -1f, _cycle, weight, rig.Body.Arm);
            StrokeArm(root, rig.ArmR, rig.ElbowR, rig.WristR, 1f, _cycle + 0.5f, weight, rig.Body.Arm);
        }

        private void StrokeArm(Transform root, Transform arm, Transform elbow, Transform wrist, float side, float phase, float weight, float size)
        {
            var a = phase * 2f * Mathf.PI;
            var scull = new Vector3(0.33f + Mathf.Cos(a) * 0.11f, -0.105f + Mathf.Sin(a * 2f) * 0.046f,
                                    0.192f + Mathf.Sin(a) * 0.145f);
            var reach = Vector3.Lerp(scull, Curve(phase), _pace);
            reach.x *= side;
            var goal = arm.position + root.TransformDirection(reach * size);
            var pole = root.TransformDirection(new Vector3(side * 0.78f, Mathf.Lerp(-0.52f, 0.83f, _pace), -0.33f));
            var pitch = Mathf.Lerp(-69f, -26f - 47f * Mathf.Cos(a), _pace);
            var hand = root.rotation * Quaternion.Euler(pitch, side * 14f, side * 10f);
            if (_dive > 0f)
            {
                // Both arms pull together, along the body rather than along the horizon.
                var under = Mathf.SmoothStep(0f, 1f, _dive);
                var body = root.rotation * Quaternion.Euler(_slope * _glide, 0f, -_bank * 0.6f);
                var b = _pull * 2f * Mathf.PI;
                var hover = new Vector3(0.36f + Mathf.Cos(b) * 0.10f, -0.16f + Mathf.Sin(b * 2f) * 0.05f, 0.17f + Mathf.Sin(b) * 0.12f);
                var path = Vector3.Lerp(hover, Curve(Breast, _pull), _glide);
                path = Vector3.Lerp(path, new Vector3(0.055f, -0.075f + 0.02f * Mathf.Sin(2f * a), -0.52f), _rush);
                path.x *= side;
                goal = Vector3.Lerp(goal, arm.position + body * (path * size), under);
                pole = Vector3.Lerp(pole, body * new Vector3(side * 0.85f, Mathf.Lerp(-0.4f, 0.42f, _glide), -0.35f), under);
                // Palms sweep outwards on the pull and turn in on the recovery.
                var open = Mathf.Sin(_pull * 2f * Mathf.PI) * 48f * _glide * (1f - _rush);
                var palm = body * Quaternion.Euler(Mathf.Lerp(-84f, 84f, _rush), side * open, side * Mathf.Lerp(8f, -4f, _rush));
                hand = Quaternion.Slerp(hand, palm, under);
            }
            LimbReach.Solve(arm, elbow, wrist, goal, pole, weight);
            wrist.rotation = Quaternion.Slerp(wrist.rotation, hand, weight);
        }
    }
}
