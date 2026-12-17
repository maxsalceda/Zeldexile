using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class WalkTempoTests
    {
        private static readonly float[] Tilts = { 0.20f, 0.38f, 0.50f, 0.75f, 1f };

        [UnityTest]
        public IEnumerator StraightLine([ValueSource(nameof(Tilts))] float tilt) =>
            HeroRunway.Run(tilt, false, (motor, rig) => Measure(motor, rig, tilt), maxFrames: 720);

        private sealed class Side
        {
            public readonly Transform Ankle;
            public float Height { get; private set; }
            public int Samples { get; private set; }
            public float Swing => _high - _low;
            private readonly Transform _shoulder, _elbow;
            private readonly (Transform bone, Vector3 local)[] _sole;
            private readonly Vector3[] _previous;
            private float _low = float.MaxValue, _high = float.MinValue, _slip, _vertical;
            private bool _raised;

            private float _highSole, _nearHeel = float.MaxValue;
            public float Lift => _highSole;
            public float Heel => _nearHeel;
            public int HeelStrikes { get; private set; }
            public int Landings { get; private set; }
            private bool _swinging;

            public void CheckLanding(float floor)
            {
                _highSole = Mathf.Max(_highSole, Height);
                // Contacts are ordered rear to front on each boot.
                float heel = _previous[0].y - floor, toe = _previous[_previous.Length - 1].y - floor;
                _nearHeel = Mathf.Min(_nearHeel, heel);
                if (Height > 0.03f) _swinging = true;
                if (!_swinging || Height > 0.012f) return;
                _swinging = false;
                Landings++;
                if (heel + 0.008f < toe) HeelStrikes++;
            }

            public Side(CharacterRig rig, bool left)
            {
                Ankle = left ? rig.AnkleL : rig.AnkleR;
                var toes = left ? rig.ToesL : rig.ToesR;
                _sole = rig.Contacts.Where(p => p.bone == Ankle || p.bone == toes).ToArray();
                Assert.That(_sole.Length, Is.GreaterThan(0));
                _previous = new Vector3[_sole.Length];
                var skeleton = rig.Direct.Skeleton;
                var prefix = left ? "Left" : "Right";
                _shoulder = skeleton.Bones[skeleton.IndexOf(prefix + "Arm")];
                _elbow = skeleton.Bones[skeleton.IndexOf(prefix + "ForeArm")];
            }

            public void Sample(float floor, float dt)
            {
                // Peak-to-peak sagittal swing of the visible upper arm. The runway faces +Z.
                var arm = _elbow.position - _shoulder.position;
                var angle = Mathf.Atan2(arm.z, -arm.y) * Mathf.Rad2Deg;
                _low = Mathf.Min(_low, angle);
                _high = Mathf.Max(_high, angle);

                var last = Height;
                Height = float.MaxValue;
                for (var i = 0; i < _sole.Length; i++)
                {
                    var (bone, local) = _sole[i];
                    var point = bone.TransformPoint(local);
                    // Track the same material point through heel-to-toe roll.
                    if (point.y - floor < Height)
                    {
                        Height = point.y - floor;
                        var travel = point - _previous[i];
                        _slip = new Vector2(travel.x, travel.z).magnitude / dt;
                    }
                    _previous[i] = point;
                }
                _vertical = Mathf.Abs(Height - last) / dt;
            }

            public bool LoadedAfterSwing(float oppositeHeight, List<float> slips)
            {
                // A light step clears less ground. Ignore double support and brief running flight.
                if (Height > oppositeHeight + 0.02f) _raised = true;
                if (Mathf.Abs(Height) > 0.035f || Height > oppositeHeight - 0.02f || _vertical > 0.3f)
                    return false;
                slips.Add(_slip);
                Samples++;
                var step = _raised;
                _raised = false;
                return step;
            }
        }

        private static IEnumerator Measure(PlayerMotor motor, CharacterRig rig, float tilt)
        {
            Assert.That(rig.Walk, Is.Not.Null);
            Assert.That(rig.Run, Is.Not.Null);
            Assert.That(rig.Direct, Is.Not.Null);
            var left = new Side(rig, true);
            var right = new Side(rig, false);
            var steps = new List<(Side foot, float time, float z)>();
            var slips = new List<float>();
            var body = motor.transform;
            var floor = body.parent.position.y;
            var expected = tilt <= 0.5f ? tilt * 3.2f : Mathf.Lerp(1.6f, 4f, (tilt - 0.5f) * 2f);
            // Let acceleration and the opening step finish. Observe at least six metres even at a light tilt.
            for (var i = 0; i < 60; i++) yield return null;
            var start = body.position.z;
            var lastL = rig.KneeL.position;
            var lastR = rig.KneeR.position;
            var velocityL = Vector3.zero;
            var velocityR = Vector3.zero;
            float peakKnee = 0f, changeKnee = 0f;
            var air = 0f;
            float headY = rig.Head.position.y, peakHeadStep = 0f;
            var lowest = float.MaxValue;
            var highest = float.MinValue;
            float width = 0f;
            int samples = 0;
            var elapsed = 0f;
            var duration = Mathf.Max(3.5f, 6f / expected);
            while (elapsed < duration)
            {
                left.Sample(floor, Time.deltaTime);
                right.Sample(floor, Time.deltaTime);
                air = Mathf.Max(air, Mathf.Min(left.Height, right.Height));
                left.CheckLanding(floor);
                right.CheckLanding(floor);
                peakHeadStep = Mathf.Max(peakHeadStep, Mathf.Abs(rig.Head.position.y - headY));
                headY = rig.Head.position.y;
                lowest = Mathf.Min(lowest, headY);
                highest = Mathf.Max(highest, headY);
                width += right.Ankle.position.x - left.Ankle.position.x;
                ++samples;
                var vL = (rig.KneeL.position - lastL) / Time.deltaTime;
                var vR = (rig.KneeR.position - lastR) / Time.deltaTime;
                if (samples > 2)
                {
                    peakKnee = Mathf.Max(peakKnee, Mathf.Max(vL.magnitude, vR.magnitude));
                    changeKnee = Mathf.Max(changeKnee, Mathf.Max((vL - velocityL).magnitude, (vR - velocityR).magnitude));
                }
                lastL = rig.KneeL.position;
                lastR = rig.KneeR.position;
                velocityL = vL;
                velocityR = vR;
                if (elapsed > 0f)
                {
                    if (left.LoadedAfterSwing(right.Height, slips)) steps.Add((left, elapsed, left.Ankle.position.z));
                    if (right.LoadedAfterSwing(left.Height, slips)) steps.Add((right, elapsed, right.Ankle.position.z));
                }
                yield return null;
                Assert.That(motor.IsGrounded && !motor.Sprinting, Is.True);
                elapsed += Time.deltaTime;
            }

            var speed = (body.position.z - start) / elapsed;
            slips.Sort();
            var median = slips.Count == 0 ? float.NaN : (slips[(slips.Count - 1) / 2] + slips[slips.Count / 2]) * 0.5f;
            var n = steps.Count - 1;
            var cadence = n > 0 ? 60f * n / (steps[n].time - steps[0].time) : float.NaN;
            var length = n > 0 ? (steps[n].z - steps[0].z) / n : float.NaN;
            Debug.Log(System.FormattableString.Invariant(
                $"WalkTempo tilt={tilt:F2} speed={speed:F3} m/s supportL/R={left.Samples}/{right.Samples} medianSlip={median:F3} m/s armSwingL/R={left.Swing:F1}/{right.Swing:F1} deg steps={steps.Count} stepLength={length:F3} m cadence={cadence:F1} steps/min"));

            width /= samples;
            int heels = left.HeelStrikes + right.HeelStrikes;
            int contacts = left.Landings + right.Landings;
            Debug.Log(System.FormattableString.Invariant(
                $"Stride tilt={tilt:F2} knee={peakKnee:F2}/{changeKnee:F2} air={air:F3} ankleWidth={width:F3} headTravel={highest - lowest:F3} stepY={peakHeadStep:F4} heel={left.Heel:F3}/{right.Heel:F3} strikes={heels}/{contacts} lift={left.Lift:F3}/{right.Lift:F3}"));
            Assert.That(speed, Is.EqualTo(expected).Within(0.05f));
            if (tilt == 0.5f)
            {
                // Keyboard walk. A planted toe alone can give a perfect slip score.
                Assert.That(contacts, Is.GreaterThanOrEqualTo(5));
                Assert.That(heels, Is.GreaterThanOrEqualTo(contacts - 1), "Walk should roll from heel to toe.");
                Assert.That(width, Is.InRange(0.09f, 0.17f), "Legs splayed or crossing.");
                Assert.That(highest - lowest, Is.InRange(0.012f, 0.055f), "Vertical motion of the head.");
                // HeroRunway runs at 60 Hz. Limit one-frame changes in knee
                // velocity as the pinned sole is released.
                Assert.That(peakHeadStep, Is.LessThan(0.017f), "Abrupt drop at heel strike.");
                Assert.That(changeKnee, Is.LessThan(3.8f), "Knee snapped during toe-off.");
                Assert.That(air, Is.LessThan(0.012f), "Both boots were above the runway during a walk.");
                Assert.That(Mathf.Max(left.Lift, right.Lift), Is.InRange(0.035f, 0.08f));
            }
            if (tilt == 1f)
            {
                Assert.That(changeKnee, Is.LessThan(5.4f), "Knee snapped during the jog.");
                Assert.That(Mathf.Abs(left.Lift - right.Lift), Is.LessThan(0.04f), "Uneven jog.");
                Assert.That(Mathf.Max(left.Lift, right.Lift), Is.InRange(0.13f, 0.28f));
            }
            if (tilt <= 0.5f)
            {
                Assert.That(cadence, Is.InRange(70f, 136f), "Walking cadence should stay natural at a light tilt.");
                Assert.That(length, Is.InRange(0.32f, 0.88f), "Walk stride did not shorten.");
                Assert.That(median, Is.LessThan(0.08f), "Walking foot lost its support on the runway.");
            }
            Assert.That(Mathf.Min(left.Swing, right.Swing), Is.GreaterThan(2f), "An arm stayed frozen.");
            Assert.That(Mathf.Min(left.Samples, right.Samples), Is.GreaterThan(8), "Missing loaded sole.");
            Assert.That(steps.Count, Is.GreaterThanOrEqualTo(4), "Too few steps after distinct swings.");
            for (var i = 1; i < steps.Count; i++)
            {
                Assert.That(steps[i].foot, Is.Not.SameAs(steps[i - 1].foot), "The same foot landed twice.");
                Assert.That(steps[i].time - steps[i - 1].time, Is.InRange(0.16f, 1.9f), "Irregular step timing.");
                Assert.That(steps[i].z, Is.GreaterThan(steps[i - 1].z), "The new support did not advance.");
            }
            Assert.That(median, Is.LessThan(Mathf.Min(1f, speed * 0.6f)), "Gross sliding during support.");
        }
    }
}
