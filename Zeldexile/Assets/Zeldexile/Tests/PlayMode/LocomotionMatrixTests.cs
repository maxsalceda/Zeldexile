using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    [DefaultExecutionOrder(-350)]
    internal sealed class MatrixPlatformDriver : MonoBehaviour
    {
        public Rigidbody Deck;
        public float Speed;
        public float DegreesPerSecond;

        private void Update()
        {
            Deck.position += Vector3.right * (Speed * Time.deltaTime);
            Deck.rotation *= Quaternion.AngleAxis(DegreesPerSecond * Time.deltaTime, Vector3.up);
            Physics.SyncTransforms();
        }
    }

    // HeroRunway executes the driver after the final IK and skinned pose in LateUpdate.
    public sealed class LocomotionMatrixTests
    {
        private static readonly int[] Rates = { 30, 60, 120 };
        private static readonly float[] Paces = { 0.64f, 1.216f, 1.6f, 2.8f, 4f, 7f };
        private static readonly System.Reflection.PropertyInfo Phase = typeof(CharacterAnimator).GetProperty("GaitPhase",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        private static void Expand(Transform body)
        {
            var floor = body.parent.GetComponent<BoxCollider>();
            floor.size = new Vector3(80f, 1f, 320f);
            floor.center = new Vector3(0f, -0.5f, 120f);
            Physics.SyncTransforms();
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private static float KneeFlexion(Transform thigh, Transform knee, Transform ankle)
        {
            // The straight runway faces +Z. A reversed knee is invisible to an unsigned 3D angle.
            var upper = knee.position - thigh.position;
            var lower = ankle.position - knee.position;
            upper.x = lower.x = 0f;
            return Vector3.SignedAngle(upper, lower, Vector3.right);
        }

        private static float Percentile(List<float> values, float p)
        {
            values.Sort();
            return values.Count == 0 ? float.NaN : values[Mathf.CeilToInt(values.Count * p) - 1];
        }

        private sealed class Sole
        {
            private readonly (Transform bone, Vector3 local)[] _points;
            private readonly Vector3[] _previous;
            private bool _swing, _contact;
            private Vector3 _drift;
            private float _peak;
            public float Height { get; private set; }
            public float Lift { get; private set; }
            public int Strikes { get; private set; }
            public float LastZ { get; private set; }
            public float MaxDepth { get; private set; }
            public float MinGap { get; private set; } = float.PositiveInfinity;
            public float WorstZ { get; private set; }
            public int WorstSensor { get; private set; }

            public Sole(CharacterRig rig, bool left)
            {
                var ankle = left ? rig.AnkleL : rig.AnkleR;
                var toes = left ? rig.ToesL : rig.ToesR;
                _points = rig.Contacts.Where(p => p.bone == ankle || p.bone == toes).ToArray();
                Assert.That(_points.Length, Is.GreaterThanOrEqualTo(2));
                _previous = new Vector3[_points.Length];
            }

            public bool Sample(float floor, List<float> drifts = null, bool terrain = false)
            {
                const float near = 0.012f;
                Height = float.PositiveInfinity;
                var delta = Vector3.zero;
                float z = 0f;
                for (int i = 0; i < _points.Length; i++)
                {
                    var (bone, local) = _points[i];
                    var point = bone.TransformPoint(local);
                    if (terrain)
                    {
                        if (!Physics.Raycast(point + Vector3.up, Vector3.down, out var hit, 2f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            Assert.Fail($"Missing ground under {point}");
                        floor = hit.point.y;
                        if (point.y - floor < MinGap)
                        {
                            MinGap = point.y - floor;
                            WorstZ = point.z;
                            WorstSensor = i;
                        }
                        // Near a riser the vertical ray can report a full step of penetration
                        // for a toe just grazing the corner. Also measure distance to the
                        // closest face of this test box (all fixture transforms have unit scale).
                        if (point.y < floor && hit.collider is BoxCollider box)
                        {
                            var p = box.transform.InverseTransformPoint(point) - box.center;
                            var half = box.size * 0.5f;
                            var depth = Mathf.Min(half.x - Mathf.Abs(p.x),
                                Mathf.Min(half.y - Mathf.Abs(p.y), half.z - Mathf.Abs(p.z)));
                            MaxDepth = Mathf.Max(MaxDepth, depth);
                        }
                    }
                    var prev = _previous[i];
                    _previous[i] = point;
                    if (point.y - floor >= Height) continue;
                    Height = point.y - floor;
                    z = point.z;
                    // Follow the same piece of rubber across each interval. A change of
                    // support from heel to toe must not add a boot length to the drift.
                    delta = prev.y - floor <= near ? point - prev : Vector3.zero;
                }
                Lift = Mathf.Max(Lift, Height);
                if (Height > 0.025f)
                {
                    if (_contact) drifts?.Add(_peak);
                    _contact = false;
                    _swing = true;
                }
                if (Height > near) return false;
                if (_contact)
                {
                    _drift += delta;
                    _peak = Mathf.Max(_peak, Flat(_drift));
                }
                if (!_swing) return false;
                _swing = false;
                _contact = true;
                _drift = Vector3.zero;
                _peak = 0f;
                LastZ = z;
                Strikes++;
                return true;
            }
        }

        [UnityTest]
        public IEnumerator SteadyGaitsAcrossFrameRates([ValueSource(nameof(Paces))] float pace) =>
            HeroRunway.Run(0f, false, (motor, rig) => Cruise(motor, rig, pace), maxFrames: 3200);

        private static IEnumerator Cruise(PlayerMotor motor, CharacterRig rig, float pace)
        {
            var body = motor.transform;
            Expand(body);
            var animator = motor.GetComponent<CharacterAnimator>();
            float tilt = pace <= 1.6f ? pace / 3.2f : Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(1.6f, 4f, pace));
            PlayerInputReader.ScriptedMove = Vector2.up * tilt;
            PlayerInputReader.ScriptedSprint = pace > 4f;
            var cadences = new List<float>();
            float worstP95 = 0f, worstHeadRate = 0f, worstKneeRate = 0f;
            foreach (int fps in Rates)
            {
                motor.Character.Stamina.Refill();
                Time.captureFramerate = fps;
                for (int i = 0; i < fps; i++) yield return null;
                Assert.That(Time.deltaTime, Is.EqualTo(1f / fps).Within(0.0001f));
                var left = new Sole(rig, true);
                var right = new Sole(rig, false);
                var drift = new List<float>();
                float floor = body.parent.position.y;
                float start = body.position.z;
                float low = float.PositiveInfinity, high = float.NegativeInfinity, air = 0f;
                var head = rig.Head.position;
                float headStep = 0f, sway = 0f, minKnee = 180f, maxKnee = 0f;
                float kneeSpeed = 0f, kneeChange = 0f, lastAngle = 0f, lastRate = 0f;
                float kneePhase = 0f;
                float elapsed = 0f, first = 0f, last = 0f, firstZ = 0f, lastZ = 0f, minY = 1f;
                int count = 0;
                // Include a minute of uninterrupted walking to expose phase drift over many wraps.
                int seconds = pace == 1.6f && fps == 30 ? 60 : 5;
                for (int i = 0; i < seconds * fps; i++)
                {
                    yield return null;
                    elapsed += Time.deltaTime;
                    if (!motor.IsGrounded) Assert.Fail($"Left runway after {elapsed:F2} s");
                    bool l = left.Sample(floor, drift);
                    bool r = right.Sample(floor, drift);
                    if (l || r)
                    {
                        last = elapsed;
                        lastZ = l ? left.LastZ : right.LastZ;
                        if (count++ == 0) { first = last; firstZ = lastZ; }
                    }
                    float gap = Mathf.Min(left.Height, right.Height);
                    minY = Mathf.Min(minY, gap);
                    if (gap > 0.012f) air += Time.deltaTime;
                    var hips = rig.Hips.position - body.position;
                    low = Mathf.Min(low, hips.y);
                    high = Mathf.Max(high, hips.y);
                    sway = Mathf.Max(sway, Mathf.Abs(hips.x));
                    headStep = Mathf.Max(headStep, Mathf.Abs(rig.Head.position.y - head.y));
                    head = rig.Head.position;
                    var angle = KneeFlexion(rig.LegL, rig.KneeL, rig.AnkleL);
                    var opposite = KneeFlexion(rig.LegR, rig.KneeR, rig.AnkleR);
                    minKnee = Mathf.Min(minKnee, Mathf.Min(angle, opposite));
                    maxKnee = Mathf.Max(maxKnee, Mathf.Max(angle, opposite));
                    float rate = (angle - lastAngle) / Time.deltaTime;
                    if (i > 0 && Mathf.Abs(rate) > kneeSpeed)
                    {
                        kneeSpeed = Mathf.Abs(rate);
                        kneePhase = (float)Phase.GetValue(animator);
                    }
                    if (i > 1) kneeChange = Mathf.Max(kneeChange, Mathf.Abs(rate - lastRate));
                    lastRate = rate;
                    lastAngle = angle;
                }
                float speed = (body.position.z - start) / elapsed;
                float cadence = (count - 1) * 60f / (last - first);
                float step = (lastZ - firstZ) / (count - 1);
                Assert.That(drift.Count, Is.GreaterThanOrEqualTo(seconds - 1), "Too few complete stances");
                float median = Percentile(drift, 0.5f), p95 = Percentile(drift, 0.95f);
                worstP95 = Mathf.Max(worstP95, p95);
                worstHeadRate = Mathf.Max(worstHeadRate, headStep * fps);
                worstKneeRate = Mathf.Max(worstKneeRate, kneeSpeed);
                Debug.Log(System.FormattableString.Invariant(
                    $"Matrix gait {pace:F3}@{fps}Hz duration={elapsed:F1}s actual={speed:F3}m/s strikes={left.Strikes}/{right.Strikes} cadence={cadence:F1}/min step={step:F3}m phases={drift.Count} drift50/95/max={median*1000:F1}/{p95*1000:F1}/{drift.Last()*1000:F1}mm minY={minY*1000:F1}mm lift={left.Lift:F3}/{right.Lift:F3}m air={air/elapsed:P1} pelvisY={high-low:F3}m pelvisX={sway:F3}m headStepY={headStep:F3}m knee={minKnee:F1}..{maxKnee:F1}deg maxRate/deltaRate={kneeSpeed:F1}/{kneeChange:F1}deg/s peakPhase={kneePhase:F3}"));
                Assert.That(speed, Is.EqualTo(pace).Within(0.05f));
                Assert.That(Mathf.Min(left.Strikes, right.Strikes), Is.GreaterThanOrEqualTo(seconds / 2));
                Assert.That(Mathf.Abs(left.Strikes - right.Strikes), Is.LessThanOrEqualTo(1));
                Assert.That(step, Is.InRange(0.28f, 2.65f));
                Assert.That(cadence, Is.InRange(65f, 250f));
                Assert.That(step * cadence / 60f, Is.EqualTo(speed).Within(speed * 0.08f),
                    "Stride length and cadence disagree with travel speed");
                Assert.That(minY, Is.GreaterThan(-0.01f));
                Assert.That(high - low, Is.InRange(0.003f, 0.20f));
                Assert.That(sway, Is.LessThan(0.12f));
                Assert.That(minKnee, Is.GreaterThan(-1f), "Hyperextended knee");
                Assert.That(maxKnee - minKnee, Is.GreaterThan(10f));
                if (pace <= 1.6f) Assert.That(air / elapsed, Is.LessThan(0.04f));
                if (pace >= 4f) Assert.That(air, Is.GreaterThan(0f), "Running has no flight phase.");
                cadences.Add(cadence);
            }
            Assert.That(cadences.Max() - cadences.Min(), Is.LessThan(8f), "Cadence depends on frame rate.");
            Assert.That(worstHeadRate, Is.LessThan(3.5f), "Vertical pop in steady gait");
            Assert.That(worstKneeRate, Is.LessThan(1800f), "Abrupt knee motion");
            Assert.That(worstP95, Is.LessThan(0.02f), "P95 support drift exceeded 20 mm per stance");
        }

        public enum Surface { Uphill, Downhill, StepsUp, StepsDown, Uneven, Hurdles }
        private static readonly Surface[] Surfaces = (Surface[])System.Enum.GetValues(typeof(Surface));

        [UnityTest]
        public IEnumerator FootPlacementOnTerrain([ValueSource(nameof(Surfaces))] Surface surface) =>
            HeroRunway.Run(0f, false, (motor, rig) => Cross(motor, rig, surface), maxFrames: 670);

        private static BoxCollider Section(Transform root, float start, float height, float run, float rise = 0f)
        {
            var part = new GameObject("Runway section").AddComponent<BoxCollider>();
            part.transform.SetParent(root, false);
            part.transform.localPosition = new Vector3(0f, height, start);
            part.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            float length = Mathf.Sqrt(run * run + rise * rise);
            part.size = new Vector3(8f, 0.5f, length);
            part.center = new Vector3(0f, -0.25f, length * 0.5f);
            return part;
        }

        private static IEnumerator Cross(PlayerMotor motor, CharacterRig rig, Surface surface)
        {
            var body = motor.transform;
            var root = body.parent;
            var floor = root.GetComponent<BoxCollider>();
            floor.size = new Vector3(8f, 1f, 6f);
            floor.center = new Vector3(0f, -0.5f, -1.5f);
            float top = 0f;
            if (surface == Surface.Uphill || surface == Surface.Downhill)
            {
                top = surface == Surface.Uphill ? 0.9f : -0.9f;
                Section(root, 1.5f, 0f, 4f, top);
            }
            else
            {
                var heights = new[] { 0.03f, -0.04f, 0.015f, 0.07f, -0.025f, 0.035f, 0f, -0.045f };
                for (int i = 0; i < heights.Length; i++)
                {
                    if (surface == Surface.StepsUp) top += 0.11f;
                    if (surface == Surface.StepsDown) top -= 0.11f;
                    float h = surface == Surface.Uneven ? heights[i] : top;
                    if (surface == Surface.Hurdles && (i == 1 || i == 5)) h = 0.14f;
                    Section(root, 1.5f + 0.5f * i, h, 0.5f);
                }
            }
            Section(root, 5.5f, top, 6f);
            Physics.SyncTransforms();
            for (int i = 0; i < 24; i++) yield return null;
            var left = new Sole(rig, true);
            var right = new Sole(rig, false);
            float start = body.position.y;
            float head = rig.Head.position.y, maxHead = 0f;
            var gaps = new List<float>();
            int grounded = 0;
            PlayerInputReader.ScriptedMove = Vector2.up * 0.5f;
            for (int i = 0; i < 600 && body.localPosition.z < 7f; i++)
            {
                yield return null;
                float step = Mathf.Abs(rig.Head.position.y - head);
                head = rig.Head.position.y;
                if (body.localPosition.z < 1f) continue;
                left.Sample(0f, terrain: true);
                right.Sample(0f, terrain: true);
                gaps.Add(Mathf.Min(left.Height, right.Height));
                if (motor.IsGrounded) grounded++;
                maxHead = Mathf.Max(maxHead, step);
            }
            Assert.That(gaps.Count, Is.GreaterThan(90), "Did not reach the test surface.");
            float load = (float)gaps.Count(g => Mathf.Abs(g) <= 0.025f) / gaps.Count;
            float p05 = Percentile(gaps, 0.05f), p95 = Percentile(gaps, 0.95f);
            var worst = left.MinGap <= right.MinGap ? left : right;
            string side = worst == left ? "L" : "R";
            float depth = Mathf.Max(left.MaxDepth, right.MaxDepth);
            Debug.Log(System.FormattableString.Invariant(
                $"Matrix {surface} z={body.localPosition.z:F2}m rise={body.position.y-start:F3}m grounded={grounded}/{gaps.Count} within25mm={load:P1} soleMin/p05/p95/max={gaps.First()*1000:F1}/{p05*1000:F1}/{p95*1000:F1}/{gaps.Last()*1000:F1}mm worstSensor={side}{worst.WorstSensor} worstZ={worst.WorstZ:F5}m maxBoxDepth={depth*1000:F2}mm headStepY={maxHead:F3}m"));
            Assert.That(body.localPosition.z, Is.GreaterThanOrEqualTo(7f), "Traversal stalled");
            Assert.That(body.position.y - start, Is.EqualTo(top).Within(0.035f));
            Assert.That(grounded, Is.GreaterThanOrEqualTo(gaps.Count * 0.98f));
            Assert.That(load, Is.GreaterThan(0.9f), "Missing grounded support during the crossing.");
            Assert.That(depth, Is.LessThan(0.01f), "A sole sensor penetrated a tread by more than 10 mm");
            Assert.That(p05, Is.GreaterThan(-0.01f), "Sustained penetration");
            Assert.That(p95, Is.LessThan(0.025f), "Sustained floating");
            Assert.That(maxHead, Is.LessThan(0.095f), "Abrupt head movement");
        }

        private static readonly float[] DeckTurnRates = { 0f, 20f };

        [UnityTest]
        public IEnumerator MovingSupportCarriesBothBoots([ValueSource(nameof(DeckTurnRates))] float yawRate) =>
            HeroRunway.Run(0f, false, (motor, rig) => Ride(motor, rig, yawRate), maxFrames: 310);

        private static IEnumerator Ride(PlayerMotor motor, CharacterRig rig, float yawRate)
        {
            var root = motor.transform.parent;
            root.GetComponent<BoxCollider>().enabled = false;
            // The deck and hero are siblings. Parenting the hero to the deck would hide a broken motor.
            var deck = Section(root, -4f, 0f, 8f);
            var driver = deck.gameObject.AddComponent<MatrixPlatformDriver>();
            driver.Deck = deck.gameObject.AddComponent<Rigidbody>();
            driver.Deck.isKinematic = true;
            Physics.SyncTransforms();
            for (int i = 0; i < 60; i++) yield return null;
            // Rotate around the front edge, so the rider must turn and translate in an arc.
            var surface = deck.transform;
            var origin = surface.InverseTransformPoint(motor.transform.position);
            var l = surface.InverseTransformPoint(rig.AnkleL.position);
            var r = surface.InverseTransformPoint(rig.AnkleR.position);
            float lag = 0f, drift = 0f, error = 0f;
            driver.Speed = 0.75f;
            driver.DegreesPerSecond = yawRate;
            for (int i = 0; i < 210; i++)
            {
                if (i == 180) driver.Speed = driver.DegreesPerSecond = 0f;
                yield return null;
                if (!motor.IsGrounded) Assert.Fail("Lost moving support");
                lag = Mathf.Max(lag, Flat(surface.InverseTransformPoint(motor.transform.position) - origin));
                error = Mathf.Max(error, Vector3.Angle(motor.transform.forward, surface.forward));
                drift = Mathf.Max(drift, Mathf.Max(Flat(surface.InverseTransformPoint(rig.AnkleL.position) - l),
                    Flat(surface.InverseTransformPoint(rig.AnkleR.position) - r)));
            }
            Debug.Log($"Matrix moving support {yawRate}deg/s travel={surface.localPosition.x:F3}m maxLag={lag:F3}m maxYawError={error:F2}deg maxBootDrift={drift:F3}m");
            Assert.That(surface.localPosition.x, Is.EqualTo(2.25f).Within(0.01f));
            Assert.That(Quaternion.Angle(surface.localRotation, Quaternion.identity), Is.EqualTo(3f * yawRate).Within(0.1f));
            Assert.That(error, Is.LessThan(0.5f));
            Assert.That(lag, Is.LessThan(0.025f));
            Assert.That(drift, Is.LessThan(0.035f));
        }

        [UnityTest]
        public IEnumerator SpeedCommands([ValueSource(nameof(Rates))] int fps) =>
            HeroRunway.Run(0f, false, (motor, rig) => ChangeGear(motor, rig, fps), maxFrames: 14 * fps);

        private static IEnumerator ChangeGear(PlayerMotor motor, CharacterRig rig, int fps)
        {
            Expand(motor.transform);
            Time.captureFramerate = fps;
            for (int i = 0; i < fps / 2; i++) yield return null;
            float sudden = 0f;
            foreach (var gradual in new[] { false, true })
            {
                PlayerInputReader.ScriptedMove = Vector2.up;
                float t90 = 0f, tStop = 0f;
                for (int i = 0; i < fps; i++)
                {
                    yield return null;
                    if (motor.Velocity.z >= 3.6f && t90 == 0f) t90 = (i + 1f) / fps;
                }
                var origin = motor.transform.position.z;
                for (int i = 0; i < fps * 1.5f; i++)
                {
                    float tilt = gradual ? Mathf.Clamp01(1f - (i + 1f) / fps) : 0f;
                    PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                    yield return null;
                    if (motor.Velocity.z < 0.02f && tStop == 0f) tStop = (i + 1f) / fps;
                }
                var distance = motor.transform.position.z - origin;
                Debug.Log($"Matrix stop {fps}Hz gradual={gradual} t90={t90:F3}s tStop={tStop:F3}s travel={distance:F3}m");
                Assert.That(t90, Is.InRange(0.08f, 0.32f));
                Assert.That(tStop, gradual ? Is.InRange(0.88f, 1.12f) : Is.InRange(0.1f, 0.35f));
                if (!gradual) sudden = distance;
                else Assert.That(distance, Is.GreaterThan(sudden + 0.8f));
                Assert.That(Flat(motor.Velocity), Is.LessThan(0.02f));
            }
            float peakHead = 0f, peakHip = 0f, minResponse = 10f;
            var animator = motor.GetComponent<CharacterAnimator>();
            float phase = 0f, speed = 0f;
            int command = 0, frame = 0, interval = 0;
            foreach (int duration in new[] { fps * 3 / 4, fps / 6 })
            {
                int switches = duration > fps / 2 ? 6 : 12;
                for (int n = 0; n < switches; n++)
                {
                    bool fast = n % 2 == 0;
                    var before = motor.Velocity.z;
                    PlayerInputReader.ScriptedMove = Vector2.up * (fast ? 1f : 0.38f);
                    for (int i = 0; i < duration; i++)
                    {
                        float head = rig.Head.position.y, hip = rig.Hips.position.y;
                        yield return null;
                        peakHead = Mathf.Max(peakHead, Mathf.Abs(rig.Head.position.y - head) * fps);
                        float rate = Mathf.Abs(rig.Hips.position.y - hip) * fps;
                        if (rate > peakHip)
                        {
                            peakHip = rate;
                            phase = (float)Phase.GetValue(animator);
                            speed = motor.Velocity.z;
                            command = n + 1;
                            frame = i + 1;
                            interval = duration;
                        }
                        if (!motor.IsGrounded) Assert.Fail("Lost ground during walk/run blending");
                    }
                    minResponse = Mathf.Min(minResponse, (motor.Velocity.z - before) * (fast ? 1f : -1f));
                }
            }
            Debug.Log(System.FormattableString.Invariant(
                $"Matrix gears {fps}Hz minResponse={minResponse:F3}m/s headPeak={peakHead:F3}m/s hipPeak={peakHip:F3}m/s peakCommand={command} frame={frame}/{interval} phase={phase:F3} speed={speed:F2}m/s"));
            Assert.That(minResponse, Is.GreaterThan(1.5f), "Missed a speed command");
            Assert.That(Mathf.Max(peakHip, peakHead), Is.LessThan(3.8f), "Vertical pop at gait change");
        }

        [UnityTest]
        public IEnumerator DirectionCommands([ValueSource(nameof(Rates))] int fps) =>
            HeroRunway.Run(1f, false, (motor, rig) => Steer(motor, rig, fps), maxFrames: 12 * fps);

        private static Vector2 Stick(float yaw) =>
            new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));

        private static IEnumerator Steer(PlayerMotor motor, CharacterRig rig, int fps)
        {
            var body = motor.transform;
            Expand(body);
            Time.captureFramerate = fps;
            for (int i = 0; i < fps; i++) yield return null;
            float yaw = 0f;
            foreach (int turn in new[] { 45, 90, 180 })
            {
                yaw += turn;
                PlayerInputReader.ScriptedMove = Stick(yaw);
                float aligned = 0f, peakYaw = 0f, slowest = 4f, kneePeak = 0f;
                for (int i = 0; i < fps; i++)
                {
                    float angle = body.eulerAngles.y;
                    var knee = rig.KneeL.position;
                    yield return null;
                    peakYaw = Mathf.Max(peakYaw, Mathf.Abs(Mathf.DeltaAngle(angle, body.eulerAngles.y)) * fps);
                    kneePeak = Mathf.Max(kneePeak, Vector3.Distance(knee, rig.KneeL.position) * fps);
                    slowest = Mathf.Min(slowest, Flat(motor.Velocity));
                    if (aligned == 0f && Mathf.Abs(Mathf.DeltaAngle(body.eulerAngles.y, yaw)) < 8f) aligned = (i + 1f) / fps;
                }
                Debug.Log($"Matrix turn {turn}deg@{fps}Hz t8={aligned:F3}s yaw={peakYaw:F1}deg/s slowest={slowest:F2}m/s kneePeak={kneePeak:F2}m/s");
                Assert.That(aligned, Is.InRange(0.05f, 0.8f));
                Assert.That(peakYaw, Is.InRange(100f, 800f));
                if (turn == 180) Assert.That(slowest, Is.LessThan(2f), "No braking during reversal");
                Assert.That(Flat(motor.Velocity), Is.EqualTo(4f).Within(0.1f));
                Assert.That(kneePeak, Is.LessThan(18f), "Knee jumped on turn");
            }
            // One lap to settle, then measure a complete lap independently of initial turn-in.
            var start = body.position;
            float path = 0f, arc = 0f;
            for (int i = 0; i < 6 * fps; i++)
            {
                if (i == 3 * fps) start = body.position;
                PlayerInputReader.ScriptedMove = Stick(yaw + 120f * (i + 1) / fps);
                var prev = body.position;
                var angle = body.eulerAngles.y;
                yield return null;
                if (i < 3 * fps) continue;
                path += Flat(body.position - prev);
                arc += Mathf.DeltaAngle(angle, body.eulerAngles.y);
            }
            float closure = Flat(body.position - start);
            Debug.Log($"Matrix circle {fps}Hz arc={arc:F2}deg travel={path:F3}m closureError={closure:F3}m");
            Assert.That(arc, Is.EqualTo(360f).Within(3f));
            Assert.That(path, Is.EqualTo(12f).Within(0.4f));
            Assert.That(closure, Is.LessThan(0.15f));
        }

        [UnityTest]
        public IEnumerator LateralAndBackwardUnderLock() => HeroRunway.Run(0f, false, Track, maxFrames: 800);

        private static IEnumerator Track(PlayerMotor motor, CharacterRig rig)
        {
            var body = motor.transform;
            Expand(body);
            var target = new GameObject("Passive opponent");
            target.transform.SetParent(body.parent, false);
            target.transform.localPosition = new Vector3(0f, 1f, 16f);
            var enemy = target.AddComponent<EnemyBrain>();
            enemy.Setup(EnemyFamily.Grunt, EnemyTier.Red, null);
            var tracker = motor.gameObject.AddComponent<PlayerTargeting>();
            tracker.Input = motor.Input;
            motor.Targeting = motor.GetComponent<PlayerCombat>().Targeting = tracker;
            // Input acquisition is exercised by DodgeFlowTests. Start in a known lock here.
            typeof(PlayerTargeting).GetProperty(nameof(PlayerTargeting.Target)).SetValue(tracker, enemy);
            for (int i = 0; i < 180; i++) yield return null;
            foreach (var direction in new[] { Vector2.right, Vector2.left, Vector2.down })
            {
                var a = new Sole(rig, true);
                var b = new Sole(rig, false);
                var prev = body.position;
                float span = 1f, error = 0f;
                PlayerInputReader.ScriptedMove = direction * 0.5f;
                for (int i = 0; i < 180; i++)
                {
                    yield return null;
                    var to = target.transform.position - body.position;
                    to.y = 0f;
                    error = Mathf.Max(error, Vector3.Angle(body.forward, to));
                    span = Mathf.Min(span, Vector3.Dot(rig.AnkleR.position - rig.AnkleL.position, body.right));
                    a.Sample(body.parent.position.y);
                    b.Sample(body.parent.position.y);
                }
                var advance = Vector3.Dot(body.position - prev, new Vector3(direction.x, 0f, direction.y));
                Debug.Log($"Matrix lock {direction} travel={advance:F2}m facingError={error:F2}deg minWidth={span:F3}m strikes={a.Strikes}/{b.Strikes}");
                Assert.That(tracker.Target, Is.SameAs(enemy));
                Assert.That(advance, Is.InRange(4.3f, 4.9f));
                Assert.That(span, Is.GreaterThan(0.05f));
                Assert.That(error, Is.LessThan(4f));
                Assert.That(Mathf.Min(a.Strikes, b.Strikes), Is.GreaterThanOrEqualTo(2));
            }
        }
    }
}
