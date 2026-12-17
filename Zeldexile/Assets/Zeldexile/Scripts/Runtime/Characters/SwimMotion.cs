using UnityEngine;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    /// <summary>Scull in place, then roll from shoulder to shoulder through a front
    /// crawl. The water anchors the head while the legs rise behind the pelvis.</summary>
    internal sealed class SwimMotion
    {
        private float _cycle, _pace, _entry, _dash;
        private bool _posing;
        private Quaternion _upperL, _upperR, _lowerL, _lowerR, _handL, _handR;

        // Wrist path in metres from the shoulder, in the swimmer's heading frame.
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

        private static Vector3 Curve(float phase)
        {
            var f = Mathf.Repeat(phase, 1f) * Stroke.Length;
            var i = Mathf.FloorToInt(f);
            var t = f - i;
            var a = Stroke[(i + Stroke.Length - 1) % Stroke.Length];
            var b = Stroke[i % Stroke.Length];
            var c = Stroke[(i + 1) % Stroke.Length];
            var d = Stroke[(i + 2) % Stroke.Length];
            return b + 0.5f * t * (c - a + t * (2f*a - 5f*b + 4f*c - d + t*(3f*(b-c) + d-a)));
        }

        // Undo the last IK correction so each solve starts from an unmodified pose.
        // On exit keep the actual rendered arms as the start of the blend to walking.
        public void Restore(CharacterRig rig, bool swimming)
        {
            if (!swimming)
            {
                _entry = _pace = _dash = 0f;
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

        public CharacterAnimator.Pose Pose(float speed, float dt, float dash)
        {
            _entry = Mathf.Min(1f, _entry + dt * 4.5f);
            _pace = Mathf.Lerp(_pace, Mathf.SmoothStep(0f, 1f, speed / 1.85f), 1f - Mathf.Exp(-6.4f * dt));
            _dash = dash;
            _cycle = Mathf.Repeat(_cycle + dt * (0.51f + 0.29f * _pace + 0.11f * speed) * (1f - dash * 0.55f), 1f);
            var phase = _cycle * 2f * Mathf.PI;
            var roll = Mathf.Sin(phase) * _pace * (1f - dash);
            var kick = Mathf.Sin(phase * 3f) * _pace + Mathf.Sin(phase) * (1f - _pace);
            var bend = Mathf.Sin(phase * 3f - 1.1f) * _pace + Mathf.Sin(phase - 1.6f) * (1f - _pace);
            var forward = Mathf.Lerp(13f, 75f, _pace);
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
                LegL = Quaternion.Euler(Mathf.Lerp(-41f, -7f, _pace) + kick * 16f, 0, Mathf.Lerp(-18f, -3f, _pace)),
                LegR = Quaternion.Euler(Mathf.Lerp(-41f, -7f, _pace) - kick * 16f, 0, Mathf.Lerp(18f, 3f, _pace)),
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
            var lift = waterY + chin - _dash * 0.047f - rig.Head.position.y;
            rig.Hips.position += Vector3.up * lift * depthWeight * Mathf.SmoothStep(0f, 1f, _entry * 1.7f);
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
            StrokeArm(root, rig.ArmL, rig.ElbowL, rig.WristL, -1f, _cycle, weight);
            StrokeArm(root, rig.ArmR, rig.ElbowR, rig.WristR, 1f, _cycle + 0.5f, weight);
        }

        private void StrokeArm(Transform root, Transform arm, Transform elbow, Transform wrist, float side, float phase, float weight)
        {
            var a = phase * 2f * Mathf.PI;
            var scull = new Vector3(0.33f + Mathf.Cos(a) * 0.11f, -0.105f + Mathf.Sin(a * 2f) * 0.046f,
                                    0.192f + Mathf.Sin(a) * 0.145f);
            var reach = Vector3.Lerp(scull, Curve(phase), _pace);
            reach = Vector3.Lerp(reach, new Vector3(-0.072f, -0.026f, 0.60f), _dash);
            reach.x *= side;
            var goal = arm.position + root.TransformDirection(reach);
            var pole = root.TransformDirection(new Vector3(side * 0.78f, Mathf.Lerp(-0.52f, 0.83f, _pace), -0.33f));
            LimbReach.Solve(arm, elbow, wrist, goal, pole, weight);
            var pitch = Mathf.Lerp(-69f, -26f - 47f * Mathf.Cos(a), _pace);
            var hand = root.rotation * Quaternion.Euler(Mathf.Lerp(pitch, -86f, _dash), side * (1f - _dash) * 14f, side * 10f);
            wrist.rotation = Quaternion.Slerp(wrist.rotation, hand, weight);
        }
    }
}
