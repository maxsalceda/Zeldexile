using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class LocomotionCycleTests
    {
        // Follow the SAME material point across each pair of frames, including the
        // handoff from heel to ball. Integrate horizontal path length per stance.
        sealed class Sole
        {
            readonly Vector3[] previous = new Vector3[3];
            bool down, airborne;
            float path;
            public readonly List<float> Paths = new();
            public float Peak, Depth;
            public bool Read(CharacterRig rig, Transform ankle, Transform toe, float ground)
            {
                int i = 0;
                float gap = float.PositiveInfinity, slip = 0f;
                foreach (var (bone, local) in rig.Contacts)
                {
                    if (bone != ankle && bone != toe) continue;
                    var p = bone.TransformPoint(local);
                    if (p.y - ground < gap)
                    {
                        gap = p.y - ground;
                        slip = Vector3.ProjectOnPlane(previous[i] - p, Vector3.up).magnitude;
                    }
                    previous[i++] = p;
                }
                Assert.That(i, Is.EqualTo(3));
                Peak = Mathf.Max(Peak, gap);
                Depth = Mathf.Max(Depth, -gap);
                bool contact = gap <= 0.01f;
                if (down && contact) path += slip;
                if (!contact)
                {
                    if (down && airborne) Paths.Add(path);
                    airborne = true;
                    path = 0f;
                }
                down = contact;
                return down;
            }
        }

        [UnityTest]
        public IEnumerator ContactBudget([ValueSource(nameof(Gaits))] float tilt)
            => HeroRunway.Run(Mathf.Min(tilt, 1f), tilt > 1f, (m, r) => Measure(m, r, tilt), 620);

        static readonly float[] Gaits = { 0.20f, 0.38f, 0.5f, 0.75f, 1f, 2f };

        static IEnumerator Measure(PlayerMotor motor, CharacterRig r, float tilt)
        {
            motor.transform.parent.GetComponent<BoxCollider>().size = new Vector3(16f, 1f, 150f);
            const int fps = 60;
            for (int i = 0; i < fps; i++) yield return null;
            var left = new Sole();
            var right = new Sole();
            var start = motor.transform.position;
            float floor = motor.transform.parent.position.y;
            var animator = motor.GetComponentInChildren<CharacterAnimator>();
            var prev = r.KneeL.localRotation;
            var omega = 0f;
            var min = Vector3.one * 999f;
            var max = -min;
            var lo = min;
            var hi = max;
            float peakOmega = 0f, peakChange = 0f, cross = 0f, yaw2 = 0f, chest2 = 0f;
            int air = 0, both = 0;
            const int frames = fps * 4;
            double poseTime = 0, footTime = 0;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                #if UNITY_EDITOR || DEVELOPMENT_BUILD
                poseTime += animator.PoseMicroseconds;
                footTime += animator.FeetMicroseconds;
#endif
                bool l = left.Read(r, r.AnkleL, r.ToesL, floor);
                bool rr = right.Read(r, r.AnkleR, r.ToesR, floor);
                if (l && rr) both++;
                if (!l && !rr) air++;
                var knee = Vector3.Angle(r.KneeL.position - r.LegL.position, r.AnkleL.position - r.KneeL.position);
                var elbow = Vector3.Angle(r.ElbowL.position - r.ArmL.position, r.WristL.position - r.ElbowL.position);
                var yaw = Mathf.DeltaAngle(0f, r.Hips.eulerAngles.y);
                var chest = Mathf.DeltaAngle(0f, r.Chest.eulerAngles.y);
                cross += yaw * chest;
                yaw2 += yaw * yaw;
                chest2 += chest * chest;
                var angles = new Vector3(knee, elbow, yaw);
                min = Vector3.Min(min, angles);
                max = Vector3.Max(max, angles);
                var heights = new Vector3(r.Hips.position.y, r.Hips.position.x, r.Head.position.y);
                lo = Vector3.Min(lo, heights);
                hi = Vector3.Max(hi, heights);
                float rate = Quaternion.Angle(prev, r.KneeL.localRotation) * fps;
                peakOmega = Mathf.Max(peakOmega, rate);
                if (i > 0) peakChange = Mathf.Max(peakChange, Mathf.Abs(rate - omega));
                prev = r.KneeL.localRotation;
                omega = rate;
            }
            var paths = left.Paths;
            paths.AddRange(right.Paths);
            paths.Sort();
            Assert.That(paths.Count, Is.GreaterThanOrEqualTo(3));
            float total = 0;
            foreach (var p in paths) total += p;
            var speed = (motor.transform.position - start).magnitude / 4f;
            Debug.Log($"Cycle {tilt}: v={speed:F2} n={paths.Count} slipAvg/Max={total * 100 / paths.Count:F2}/{paths[^1]*100:F2}cm " +
                $"depth={Mathf.Max(left.Depth, right.Depth)*100:F2}cm lift={left.Peak*100:F1}cm flight={air*100f/frames:F1}% double={both*100f/frames:F1}% " +
                $"knee/elbow/yaw={min:F1}..{max:F1} opposition={cross/Mathf.Sqrt(yaw2*chest2):F2} hipsY/X/head={(hi-lo)*100:F1}cm " +
                $"kneeRate={peakOmega:F0} change={peakChange:F0} us={poseTime/frames:F0}/{footTime/frames:F0}");
            Assert.That(Mathf.Max(left.Depth, right.Depth), Is.LessThan(0.01f));
            Assert.That(min.x, Is.GreaterThan(0.5f));
            Assert.That(max.x, Is.LessThan(150f));
            Assert.That(paths[^1], Is.LessThan(0.02f));
            if (tilt <= 0.5f)
            {
                Assert.That(air, Is.Zero);
                Assert.That(both / (float)frames, Is.InRange(0.10f, 0.34f), "Double support");
                Assert.That(max.x, Is.InRange(49f, 69f), "Knee flexion in swing");
            }
            else Assert.That(air, Is.GreaterThan(0));
            // Under the runner's arms (trot and run) chest and pelvis turn on one clock: -1.00 in both.
            if (tilt <= 1f)
                Assert.That(cross / Mathf.Sqrt(yaw2 * chest2), Is.LessThan(tilt >= 0.75f ? -0.9f : -0.45f), "Torso and pelvis should counter-rotate");
        }
    }
}
