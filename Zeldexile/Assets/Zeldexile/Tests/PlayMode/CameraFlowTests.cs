using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>Run the real LateUpdate at the edge of an empty physics space.
    /// No additional view is rendered and the player in the active scene is left alone.</summary>
    public sealed class CameraFlowTests
    {
        private sealed class Rig
        {
            internal readonly Transform Root = new GameObject("Camera test").transform;
            internal readonly Transform Target;
            internal readonly Camera View;
            internal readonly ThirdPersonCamera Follow;
            internal Vector3 Gap => View.transform.position - Target.position;

            internal Rig(int hz)
            {
                Time.captureFramerate = hz;
                Root.position = new Vector3(-256f, 560f, -256f);
                Target = Child("Traveller", Vector3.zero);
                View = Child("Orbit", Vector3.zero).gameObject.AddComponent<Camera>();
                View.enabled = false;
                View.nearClipPlane = 0.1f;
                View.fieldOfView = 60f;
                View.aspect = 16f / 9f;
                Follow = View.gameObject.AddComponent<ThirdPersonCamera>();
                Follow.Target = Target;
            }

            private Transform Child(string name, Vector3 local)
            {
                var child = new GameObject(name).transform;
                child.SetParent(Root, false);
                child.localPosition = local;
                return child;
            }

            internal BoxCollider Wall(Vector3 local, Vector3 size)
            {
                var box = Child("Wall", local).gameObject.AddComponent<BoxCollider>();
                box.size = size;
                return box;
            }

            internal void Remove()
            {
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ShoulderAndLensStayInsideCornerThenRecoverAtBothRates()
        {
            var previous = Time.captureDeltaTime;
            try
            {
                var slow = new Vector2[30];
                var fast = new Vector2[30];
                yield return Corner(30, slow);
                yield return Corner(60, fast);
                float difference = 0f;
                for (int i = 0; i < slow.Length; i++)
                    difference = Mathf.Max(difference, (slow[i] - fast[i]).magnitude);
                Assert.That(difference, Is.LessThan(0.22f), "Different release paths at equal elapsed times.");
            }
            finally { Time.captureDeltaTime = previous; }
        }

        private static IEnumerator Corner(int hz, Vector2[] recovery)
        {
            var rig = new Rig(hz);
            try
            {
                var side = rig.Wall(new Vector3(0.65f, 2f, -3f), new Vector3(0.2f, 9f, 15f));
                var rear = rig.Wall(new Vector3(0f, 2f, -6.35f), new Vector3(14f, 9f, 0.2f));
                var start = Vector3.left * 1.2f;
                rig.Target.localPosition = start;
                Physics.SyncTransforms();
                for (int i = 0; i < hz / 2; i++) yield return null;
                var open = new Vector2(rig.Gap.x, -rig.Gap.z);
                Assert.That(open.x, Is.GreaterThan(0.25f));
                Assert.That(open.y, Is.GreaterThan(3f));
                float setting = rig.Follow.Distance;
                var corners = new Vector3[4];
                rig.View.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), rig.View.nearClipPlane,
                    Camera.MonoOrStereoscopicEye.Mono, corners);
                float Clearance(Vector3 point) => Mathf.Min(side.bounds.min.x - point.x, point.z - rear.bounds.max.z);
                float gap = float.PositiveInfinity;
                for (int i = 1; i <= hz; i++)
                {
                    rig.Target.localPosition = Vector3.Lerp(start, Vector3.back * 4.8f, (float)i / hz);
                    yield return null;
                    var lens = rig.View.transform;
                    gap = Mathf.Min(gap, Clearance(lens.position));
                    foreach (var corner in corners) gap = Mathf.Min(gap, Clearance(lens.TransformPoint(corner)));
                }

                Assert.That(gap, Is.GreaterThanOrEqualTo(-0.002f), "Lens or near plane crossed a solid wall.");
                var close = new Vector2(rig.Gap.x, -rig.Gap.z);
                var travel = open - close;
                Assert.That(travel.x, Is.GreaterThan(0.15f), "No shoulder clearance.");
                Assert.That(travel.y, Is.GreaterThan(2f), "No collision response behind the player.");
                Assert.That(rig.Follow.Distance, Is.EqualTo(setting).Within(0.02f), "Collision changed wheel preference.");

                // Clear both obstructions in one frame, as when passing the edge of a cliff.
                side.enabled = rear.enabled = false;
                Physics.SyncTransforms();
                Vector2 previous = Vector2.zero, peak = Vector2.zero;
                for (int i = 1; i <= hz; i++)
                {
                    yield return null;
                    var delta = new Vector2(rig.Gap.x, -rig.Gap.z) - close;
                    var progress = new Vector2(delta.x / travel.x, delta.y / travel.y);
                    peak = Vector2.Max(peak, progress - previous);
                    Assert.That(progress.x, Is.InRange(previous.x - 0.04f, 1.1f), "Shoulder reversed or overshot.");
                    Assert.That(progress.y, Is.InRange(previous.y - 0.02f, 1.05f), "Orbit reversed or overshot.");
                    if (i % (hz / 30) == 0) recovery[i * 30 / hz - 1] = progress;
                    previous = progress;
                }

                Debug.Log($"CameraFlow {hz} Hz: min clearance {gap:F3} m, travel {travel}, peak frame fraction {peak}, after 1 s {previous}.");
                Assert.That(Mathf.Max(peak.x, peak.y), Is.LessThan(0.67f), "The view snapped back as the corner cleared.");
                Assert.That(Mathf.Min(previous.x, previous.y), Is.GreaterThan(0.88f), "The camera stayed stuck at the corner.");
            }
            finally { rig.Remove(); }
        }

        [UnityTest]
        public IEnumerator OrbitFramesTravellerAndWheelZoomIsReversible() => WithDevices(false);

        [UnityTest]
        public IEnumerator RightStickTurnsEquallyAtBothRates() => WithDevices(true);

        private static IEnumerator WithDevices(bool turnTest)
        {
            var previous = Time.captureDeltaTime;
            var look = PlayerInputReader.ScriptedLook;
            var locked = Cursor.lockState;
            var visible = Cursor.visible;
            var readers = Object.FindObjectsByType<PlayerInputReader>().Where(r => r.enabled).ToArray();
            var previousMouse = Mouse.current;
            var previousPad = Gamepad.current;
            Mouse mouse = null;
            Gamepad pad = null;
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            var routing = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
#endif
            try
            {
#if UNITY_EDITOR
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
                foreach (var reader in readers) reader.enabled = false;
                mouse = InputSystem.AddDevice<Mouse>();
                pad = InputSystem.AddDevice<Gamepad>();
                var measured = new float[2];
                if (turnTest)
                {
                    yield return Turn(30, pad, measured, 0);
                    yield return Turn(60, pad, measured, 1);
                    Assert.That(measured[1], Is.EqualTo(measured[0]).Within(3f), "Stick rotation depends on frame rate.");
                }
                else
                {
                    yield return Orbit(30, mouse, measured, 0);
                    yield return Orbit(60, mouse, measured, 1);
                    Assert.That(measured[1], Is.EqualTo(measured[0]).Within(0.16f), "Wheel zoom depends on frame rate.");
                }
            }
            finally
            {
                PlayerInputReader.ScriptedLook = look;
                foreach (var reader in readers) if (reader != null) reader.enabled = true;
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (previousPad != null && previousPad.added) previousPad.MakeCurrent();
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = routing;
                settings.backgroundBehavior = background;
#endif
                Time.captureDeltaTime = previous;
                Cursor.lockState = locked;
                Cursor.visible = visible;
            }
        }

        private static IEnumerator Turn(int hz, Gamepad pad, float[] measured, int index)
        {
            var rig = new Rig(hz);
            try
            {
                PlayerInputReader.ScriptedLook = Vector2.zero;
                rig.Follow.Input = rig.Target.gameObject.AddComponent<PlayerInputReader>();
                for (int i = 0; i < hz / 2; i++) yield return null;
                var yaw = rig.Follow.Yaw;
                // 0.3 s is exactly nine input samples at 30 Hz and eighteen at 60 Hz.
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.right });
                for (int i = 0; i < hz * 3 / 10; i++) yield return null;
                InputSystem.QueueStateEvent(pad, default(GamepadState));
                for (int i = 0; i < hz / 5; i++) yield return null;
                var angle = measured[index] = Mathf.DeltaAngle(yaw, rig.Follow.Yaw);
                Debug.Log($"CameraFlow {hz} Hz: right stick 0.3 s turned {angle:F2} deg.");
                Assert.That(angle, Is.InRange(72f, 100f), "Expected about 86 degrees at full deflection.");
            }
            finally { rig.Remove(); }
        }

        private static IEnumerator Orbit(int hz, Mouse mouse, float[] close, int index)
        {
            var rig = new Rig(hz);
            try
            {
                PlayerInputReader.ScriptedLook = Vector2.zero;
                rig.Follow.Input = rig.Target.gameObject.AddComponent<PlayerInputReader>();
                for (int i = 0; i < hz / 2; i++) yield return null;
                var camera = rig.View.transform;
                var yaw = rig.Follow.Yaw;
                var pitch = rig.Follow.Pitch;
                float Radius() => (rig.Gap - Vector3.up * 1.6f).magnitude;
                float initial = Radius();
                float maxDrift = 0f;
                PlayerInputReader.ScriptedLook = new Vector2(54f, -8f) / hz;
                for (int i = 0; i < hz; i++)
                {
                    yield return null;
                    maxDrift = Mathf.Max(maxDrift, Mathf.Abs(Radius() - initial));
                    var chest = rig.View.WorldToViewportPoint(rig.Target.position + Vector3.up * 1.35f);
                    Assert.That(chest.z, Is.Positive);
                    Assert.That(chest.x, Is.InRange(0.12f, 0.88f));
                    Assert.That(chest.y, Is.InRange(0.12f, 0.88f));
                }
                PlayerInputReader.ScriptedLook = Vector2.zero;
                for (int i = 0; i < hz / 3; i++) yield return null;
                float turn = Mathf.DeltaAngle(yaw, rig.Follow.Yaw);
                Assert.That(turn, Is.InRange(55f, 125f));
                Assert.That(rig.Follow.Pitch, Is.GreaterThan(pitch + 3f));
                Assert.That(Vector3.Dot(camera.forward, (Vector3.up * 1.35f - rig.Gap).normalized), Is.GreaterThan(0.88f));
                Assert.That(maxDrift, Is.LessThan(0.45f), "Unobstructed orbit changed the viewing radius.");

                // One event per direction, three native wheel notches each.
                float setting = rig.Follow.Distance;
                float before = Radius(), previous = before, peak = 0f;
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.up * 360f });
                for (int i = 0; i < hz; i++)
                {
                    yield return null;
                    var radius = Radius();
                    peak = Mathf.Max(peak, previous - radius);
                    Assert.That(radius, Is.LessThanOrEqualTo(previous + 0.035f), "Zoom bounced away from the target.");
                    previous = radius;
                }
                close[index] = previous;
                Assert.That(previous, Is.InRange(1f, before - 0.55f));
                Assert.That(peak, Is.LessThan((before - previous) * 0.65f), "Wheel input teleported the view.");
                InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.down * 360f });
                for (int i = 0; i < hz * 3 / 2; i++) yield return null;
                Debug.Log($"CameraFlow {hz} Hz: turn {turn:F1} deg, drift {maxDrift:F3} m, zoom {before:F2} to {previous:F2} to {Radius():F2} m, peak frame {peak:F3} m.");
                Assert.That(rig.Follow.Distance, Is.EqualTo(setting).Within(0.04f), "Opposite wheel notches changed distance.");
                Assert.That(Radius(), Is.EqualTo(before).Within(0.1f), "The view did not return to the original framing.");
            }
            finally { rig.Remove(); }
        }
    }
}
