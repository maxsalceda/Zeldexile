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
                Assert.That(_lowest, Is.InRange(-0.028f, 0.035f));
                Assert.That(peak, Is.InRange(0f, 7f), "A sole snapped across the runway.");
                Assert.That(_hipStep, Is.InRange(0f, 3.6f / fps));
                // The band includes heel roll and toe-off as well as loaded steps.
                // A reversal turns the sole through a half circle around the pivot.
                float budget = change == Change.Reverse ? (pace > 5f ? 1.1f : 0.81f)
                    : pace > 2f ? 0.55f : 0.32f;
                Assert.That(_nearPath, Is.LessThan(budget), "Excess travel near the ground.");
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
                    Assert.That(_haltedPath, Is.LessThan(0.22f), "Feet shuffled after stopping.");
                    Assert.That(_bothTime, Is.GreaterThan(0f), "Both feet never settled near the ground.");
                    Assert.That(motor.Sprinting, Is.False);
                }
            }
        }

        private static readonly int[] ReleasePhases = { 0, 1, 2 };

        [UnityTest]
        public IEnumerator ShortSteps([ValueSource(nameof(ReleasePhases))] int phase) =>
            HeroRunway.Run(0f, false, (motor, rig) => Pulses(motor, rig, phase), maxFrames: 900);

        // Measure a single material point from touchdown until it leaves the
        // 20 mm band. Rolling from heel to toe starts a separate measurement.
        private sealed class TapSupport
        {
            private readonly (Transform bone, Vector3 local)[] _sensors;
            private readonly Vector3[] _landing, _last;
            private readonly float _ceiling;
            public float MaxTravel, MaxFrame, TimeNear;

            public TapSupport(CharacterRig rig, bool left, float floor)
            {
                var foot = left ? rig.AnkleL : rig.AnkleR;
                var toes = left ? rig.ToesL : rig.ToesR;
                _sensors = rig.Contacts.Where(c => c.bone == foot || c.bone == toes).ToArray();
                _ceiling = floor + 0.02f;
                _landing = new Vector3[_sensors.Length];
                _last = new Vector3[_sensors.Length];
                for (int i = 0; i < _sensors.Length; i++)
                    _landing[i] = _last[i] = _sensors[i].bone.TransformPoint(_sensors[i].local);
            }

            public bool Sample(out float step)
            {
                step = 0f;
                bool supported = false;
                for (int i = 0; i < _sensors.Length; i++)
                {
                    var (bone, local) = _sensors[i];
                    var p = bone.TransformPoint(local);
                    if (p.y <= _ceiling && _last[i].y <= _ceiling)
                    {
                        supported = true;
                        step = Mathf.Max(step, Planar(p - _last[i]));
                        MaxTravel = Mathf.Max(MaxTravel, Planar(p - _landing[i]));
                    }
                    else _landing[i] = p;
                    _last[i] = p;
                }
                if (supported) TimeNear += Time.deltaTime;
                MaxFrame = Mathf.Max(MaxFrame, step);
                return supported;
            }
        }

        private static IEnumerator Pulses(PlayerMotor motor, CharacterRig rig, int phase)
        {
            Time.captureFramerate = 60;
            var body = motor.transform;
            var animator = motor.GetComponent<CharacterAnimator>();
            var hips = rig.Direct.Skeleton.Bones[rig.Direct.Skeleton.Hips];
            var go = Vector2.up;
            var rest = Vector2.zero;
            var side = phase == 1 ? Vector2.left : Vector2.right;
            var resume = new[] { (rest, 8), (go, 18), (rest, 34) };
            var taps = new[] { (go, 6), (rest, 7), (go, 9), (rest, 8), (go, 7), (rest, 34) };
            var turns = new[] { (side, 23), (-side, 25), (side, 25), (rest, 34) };
            for (int i = 0; i < 30; i++) yield return null;

            foreach (float tilt in new[] { 0.5f, 0.2f })
            {
                var pace = tilt * 3.2f;
                // SprintStart is the public gait clock plus the fixed sprint
                // offset. Sample three release points a third of a cycle apart.
                PlayerInputReader.ScriptedMove = go * tilt;
                for (int i = 0; i < 54; i++) yield return null;
                float target = 0.08f + phase / 3f;
                float Phase() => Mathf.Repeat(animator.SprintStart - 0.26f, 1f);
                for (int i = 0; i < 100 && Mathf.Abs(Phase() - target) > 0.012f; i++) yield return null;
                Assert.That(Phase(), Is.EqualTo(target).Within(0.013f));
                Assert.That(motor.Velocity.z, Is.EqualTo(pace).Within(0.05f));

                foreach (var (name, commands) in new[] { ("Resume", resume), ("Taps", taps), ("Sides", turns) })
                {
                    var left = new TapSupport(rig, true, body.parent.position.y);
                    var right = new TapSupport(rig, false, body.parent.position.y);
                    float dual = 0f, peakDual = 0f, stopped = 0f, hipPeak = 0f, bodyPath = 0f;
                    float press90 = 0f, release = 0f, hipLow = hips.position.y, hipHigh = hipLow;
                    float startPhase = Phase();
                    foreach (var (axis, frames) in commands)
                    {
                        PlayerInputReader.ScriptedMove = axis * tilt;
                        var direction = new Vector3(axis.x, 0f, axis.y);
                        float response = -1f, elapsed = 0f;
                        for (int frame = 1; frame <= frames; frame++)
                        {
                            var before = body.position;
                            float hip = hips.position.y;
                            yield return null;
                            Assert.That(motor.IsGrounded && !motor.Dodging && !motor.Sprinting, Is.True);
                            elapsed += Time.deltaTime;
                            var still = Planar(motor.Velocity) <= 0.02f;
                            if (response < 0f && (axis == rest ? still : Vector3.Dot(motor.Velocity, direction) >= 0.9f * pace))
                                response = elapsed;

                            bool l = left.Sample(out float dl);
                            bool r = right.Sample(out float dr);
                            if (l && r)
                            {
                                dual += Time.deltaTime;
                                peakDual = Mathf.Max(peakDual, Mathf.Max(dl, dr));
                            }
                            if (axis == rest && still) stopped = Mathf.Max(stopped, Mathf.Max(dl, dr));
                            hipPeak = Mathf.Max(hipPeak, Mathf.Abs(hips.position.y - hip));
                            hipLow = Mathf.Min(hipLow, hips.position.y);
                            hipHigh = Mathf.Max(hipHigh, hips.position.y);
                            bodyPath += Planar(body.position - before);
                        }
                        Assert.That(response, Is.GreaterThan(0f), $"{name} missed input {axis} in {frames} frames.");
                        if (axis == rest) release = Mathf.Max(release, response);
                        else press90 = Mathf.Max(press90, response);
                    }

                    Debug.Log(System.FormattableString.Invariant(
                        $"StridePulse {name} phase={phase} gait={startPhase:F3} pace={pace:F2} press90_s={press90:F3} stop_s={release:F3} body_m={bodyPath:F3} driftL_mm={1000f*left.MaxTravel:F1} driftR_mm={1000f*right.MaxTravel:F1} frameL_mm={1000f*left.MaxFrame:F1} frameR_mm={1000f*right.MaxFrame:F1} dualMax_mm={1000f*peakDual:F1} stoppedMax_mm={1000f*stopped:F1} nearL_s={left.TimeNear:F3} nearR_s={right.TimeNear:F3} dual_s={dual:F3} hipStep_mm={1000f*hipPeak:F1} hipSpan_mm={1000f*(hipHigh-hipLow):F1}"));
                    Assert.That(bodyPath, Is.GreaterThan(0.025f));
                    Assert.That(Planar(motor.Velocity), Is.LessThan(0.02f));
                    Assert.That(left.TimeNear + right.TimeNear, Is.GreaterThan(0f));
                    Assert.That(hipPeak, Is.InRange(0f, 0.055f));
                    Assert.That(press90, Is.LessThan(name == "Sides" ? 0.32f : 0.12f));
                    Assert.That(release, Is.LessThan(0.135f));
                    Assert.That(stopped, Is.LessThan(0.028f), "Boot snapped while at rest.");
                    Assert.That(peakDual, Is.LessThan(0.032f), "Both soles slid in the same frame.");
                    if (name != "Sides")
                        Assert.That(Mathf.Max(left.MaxTravel, right.MaxTravel), Is.LessThan(0.18f));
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
                float span = float.PositiveInfinity;
                int crossed = 0;
                float swingSpeed = 0f;
                var direction = change == Change.Stop ? Vector2.zero : change == Change.Reverse ? Vector2.down : Vector2.up;
                PlayerInputReader.ScriptedMove = direction * tilt;
                PlayerInputReader.ScriptedSprint = change != Change.Stop && sprint;
                int frames = Mathf.RoundToInt(fps * 0.8f);
                for (int frame = 0; frame < frames; frame++)
                {
                    var prev = body.position;
                    var yaw = body.eulerAngles.y;
                    var hipY = hips.position.y;
                    var ankleL = rig.AnkleL.position;
                    var ankleR = rig.AnkleR.position;
                    yield return null;
                    elapsed += Time.deltaTime;
                    if (change == Change.Reverse && Mathf.Abs(Mathf.DeltaAngle(yaw, body.eulerAngles.y)) * fps > 200f)
                    {
                        float width = Vector3.Dot(rig.AnkleR.position - rig.AnkleL.position, body.right);
                        span = Mathf.Min(span, width);
                        if (width < 0f) crossed++;
                        float travel = Mathf.Max(Vector3.Distance(ankleL, rig.AnkleL.position),
                            Vector3.Distance(ankleR, rig.AnkleR.position));
                        swingSpeed = Mathf.Max(swingSpeed, travel / Time.deltaTime);
                    }
                    Assert.That(motor.IsGrounded && !motor.Dodging, Is.True);
                    window.Sample(motor, change, pace, elapsed, left, right, origin, prev, yaw, hips.position.y - hipY);
                }
                Assert.That(elapsed, Is.EqualTo(0.8f).Within(0.002f));
                if (change == Change.Reverse)
                {
                    Debug.Log($"Pivot {pace:F1} m/s {fps} Hz, minimum ankle spacing {span:F3} m, crossed {crossed} frames, peak ankle speed {swingSpeed:F2} m/s.");
                    Assert.That(span, Is.InRange(0.015f, 0.50f), "Ankles crossed or the turn was skipped.");
                }
                window.Check(motor, change, pace, fps, elapsed);
            }
        }
    }
}
