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
    /// <summary>
    /// Sample the rendered pose at the input edges omitted by WalkTempoTests.
    /// Near-floor travel includes double support. It is a proxy for visible
    /// sliding, not a claim that every point within 35 mm bears full weight.
    /// </summary>
    public sealed class StrideChangeTests
    {
        private static readonly int[] Rates = { 30, 60 };
        private enum Change { Start, Stop, Reverse }

        [UnityTest]
        public IEnumerator Walk([ValueSource(nameof(Rates))] int fps) => Run(fps, 0.5f, false, 1.6f);

        [UnityTest]
        public IEnumerator Jog([ValueSource(nameof(Rates))] int fps) => Run(fps, 1f, false, 4f);

        [UnityTest]
        public IEnumerator Sprint([ValueSource(nameof(Rates))] int fps) => Run(fps, 1f, true, 7f);

        private static IEnumerator Run(int fps, float tilt, bool sprint, float pace) =>
            HeroRunway.Run(0f, false, (motor, rig) => Drive(motor, rig, fps, tilt, sprint, pace),
                maxFrames: fps * 7);

        private static float Planar(Vector3 delta) => new Vector2(delta.x, delta.z).magnitude;

        private sealed class Sole
        {
            private const float Near = 0.035f;
            private readonly (Transform bone, Vector3 local)[] _points;
            private readonly Vector3[] _previous;
            private readonly float _floor;
            public float Height { get; private set; }

            public Sole(CharacterRig rig, bool left, float floor)
            {
                var ankle = left ? rig.AnkleL : rig.AnkleR;
                var toes = left ? rig.ToesL : rig.ToesR;
                _points = rig.Contacts.Where(p => p.bone == ankle || p.bone == toes).ToArray();
                Assert.That(_points.Length, Is.GreaterThanOrEqualTo(2));
                _floor = floor;
                _previous = new Vector3[_points.Length];
            }

            // Compare each sensor to itself, never the last heel to the new
            // toe. Require both endpoints of the interval to be near the floor.
            public bool Sample(out float path)
            {
                path = 0f;
                Height = float.PositiveInfinity;
                bool near = false;
                for (int i = 0; i < _points.Length; i++)
                {
                    var (bone, local) = _points[i];
                    var p = bone.TransformPoint(local);
                    var prev = _previous[i];
                    _previous[i] = p;
                    if (p.y - _floor >= Height) continue;
                    Height = p.y - _floor;
                    near = Height <= Near && prev.y - _floor <= Near;
                    path = near ? Planar(p - prev) : 0f;
                }
                return near;
            }
        }

        private sealed class Window
        {
            private readonly List<float> _speeds = new();
            private float _nearPath, _doublePath, _haltedPath, _bothTime, _contactTime;
            private float _distance, _overshoot, _hipStep, _yawRate, _travelZ;
            private float _t90 = -1f, _turn = -1f;
            private float _lowest = float.PositiveInfinity;

            public void Sample(PlayerMotor motor, Change change, float pace, float time,
                Sole left, Sole right, Vector3 origin, Vector3 previous, float lastYaw, float hipChange)
            {
                float dt = Time.deltaTime;
                var body = motor.transform;
                float speed = Planar(motor.Velocity);
                bool stop = change == Change.Stop;
                bool turn = change == Change.Reverse;
                float along = turn ? -motor.Velocity.z : motor.Velocity.z;
                if (_t90 < 0f && (stop ? speed <= pace * 0.1f : along >= pace * 0.9f)) _t90 = time;
                if (turn && _turn < 0f && Vector3.Angle(body.forward, Vector3.back) <= 10f) _turn = time;

                _distance += Planar(body.position - previous);
                _travelZ = body.position.z - origin.z;
                if (change != Change.Start) _overshoot = Mathf.Max(_overshoot, body.position.z - origin.z);
                _hipStep = Mathf.Max(_hipStep, Mathf.Abs(hipChange));
                _yawRate = Mathf.Max(_yawRate, Mathf.Abs(Mathf.DeltaAngle(lastYaw, body.eulerAngles.y)) / dt);

                bool l = left.Sample(out float dl);
                bool r = right.Sample(out float dr);
                _lowest = Mathf.Min(_lowest, Mathf.Min(left.Height, right.Height));
                if (l) _speeds.Add(dl / dt);
                if (r) _speeds.Add(dr / dt);
                _nearPath += dl + dr;
                _contactTime += (l ? dt : 0f) + (r ? dt : 0f);
                if (l && r)
                {
                    _doublePath += dl + dr;
                    _bothTime += dt;
                }
                if (stop && speed < 0.02f) _haltedPath += dl + dr;
            }

            public void Check(PlayerMotor motor, Change change, float pace, int fps, float elapsed)
            {
                _speeds.Sort();
                Assert.That(_speeds, Is.Not.Empty, "No near-floor interval in the entire transition.");
                float p90 = _speeds[Mathf.CeilToInt(_speeds.Count * 0.9f) - 1];
                float peak = _speeds[_speeds.Count - 1];
                var gait = pace > 5f ? "sprint" : pace > 2f ? "jog" : "walk";
                // sole_m and sole_s sum the paths and durations of the two feet separately.
                // dual_s counts simultaneous support once. turn10_s is -1 outside a reversal.
                Debug.Log(System.FormattableString.Invariant(
                    $"StrideChange {gait} {fps}Hz {change} window_s={elapsed:F3} t90_s={_t90:F3} turn10_s={_turn:F3} body_m={_distance:F3} dz_m={_travelZ:F3} coast_m={_overshoot:F3} sole_m={_nearPath:F3} sole_s={_contactTime:F3} dual_m={_doublePath:F3} dual_s={_bothTime:F3} stopped_m={_haltedPath:F3} p90_mps={p90:F3} peak_mps={peak:F3} minY_mm={1000f*_lowest:F1} hipStep_mm={1000f*_hipStep:F1} yaw_dps={_yawRate:F1}"));

                Assert.That(_t90, Is.InRange(0f, 0.79f), "Failed to respond in the measured window.");
                Assert.That(_distance, Is.InRange(0.001f, pace * elapsed + 0.1f));
                Assert.That(change == Change.Reverse ? -_travelZ : _travelZ, Is.GreaterThan(0f),
                    "The capsule never travelled in the commanded direction.");
                Assert.That(_lowest, Is.InRange(-0.14f, 0.035f));
                Assert.That(peak, Is.InRange(0f, float.MaxValue));
                Assert.That(_hipStep, Is.InRange(0f, float.MaxValue));
                var target = change == Change.Stop ? 0f : change == Change.Reverse ? -pace : pace;
                Assert.That(motor.Velocity.z, Is.EqualTo(target).Within(0.06f));
                Assert.That(Mathf.Abs(motor.Velocity.x), Is.LessThan(0.08f));
                if (change == Change.Reverse)
                {
                    Assert.That(_turn, Is.InRange(0f, 0.79f));
                    Assert.That(Vector3.Angle(motor.transform.forward, Vector3.back), Is.LessThan(4f));
                }
                if (change == Change.Stop)
                {
                    Assert.That(_bothTime, Is.GreaterThan(0f), "Both feet never settled near the ground.");
                    Assert.That(motor.Sprinting, Is.False);
                }
            }
        }

        private static IEnumerator Drive(PlayerMotor motor, CharacterRig rig, int fps, float tilt, bool sprint, float pace)
        {
            // HeroRunway saves and restores captureFramerate and scripted inputs.
            // Change rate before settling so even the initial sample has the right dt.
            Time.captureFramerate = fps;
            var body = motor.transform;
            var floor = body.parent.position.y;
            var left = new Sole(rig, true, floor);
            var right = new Sole(rig, false, floor);
            var skeleton = rig.Direct.Skeleton;
            var hips = skeleton.Bones[skeleton.Hips];

            foreach (var change in new[] { Change.Start, Change.Stop, Change.Reverse })
            {
                // Establish steady forward travel before braking and before the
                // reversal. Keep all motion inside the runway's 25 m forward span.
                bool moving = change != Change.Start;
                PlayerInputReader.ScriptedMove = moving ? Vector2.up * tilt : Vector2.zero;
                PlayerInputReader.ScriptedSprint = moving && sprint;
                int lead = Mathf.RoundToInt(fps * (change == Change.Reverse ? 1.2f : 0.6f));
                for (int frame = 0; frame < lead; frame++) yield return null;
                Assert.That(motor.Velocity.z, Is.EqualTo(moving ? pace : 0f).Within(0.06f));
                Assert.That(motor.Sprinting, Is.EqualTo(moving && sprint));

                var origin = body.position;
                left.Sample(out _);
                right.Sample(out _);
                var window = new Window();
                var elapsed = 0f;
                var direction = change == Change.Stop ? Vector2.zero : change == Change.Reverse ? Vector2.down : Vector2.up;
                PlayerInputReader.ScriptedMove = direction * tilt;
                PlayerInputReader.ScriptedSprint = change != Change.Stop && sprint;
                int frames = Mathf.RoundToInt(fps * 0.8f);
                for (int frame = 0; frame < frames; frame++)
                {
                    var prev = body.position;
                    var yaw = body.eulerAngles.y;
                    var hipY = hips.position.y;
                    yield return null;
                    elapsed += Time.deltaTime;
                    Assert.That(motor.IsGrounded && !motor.Dodging, Is.True);
                    window.Sample(motor, change, pace, elapsed, left, right, origin, prev, yaw, hips.position.y - hipY);
                }
                Assert.That(elapsed, Is.EqualTo(0.8f).Within(0.002f));
                window.Check(motor, change, pace, fps, elapsed);
            }
        }
    }
}
