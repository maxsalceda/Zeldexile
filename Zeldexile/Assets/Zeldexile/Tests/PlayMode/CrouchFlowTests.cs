using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;
using Zeldexile.Domain;
using Zeldexile.Combat;

namespace Zeldexile.Tests
{
    /// <summary>Real input and capsule collisions on the same runway as the jump and dodge tests.</summary>
    public sealed class CrouchFlowTests
    {
        private enum Trial { Toggle, Passage, Sprint, Jump, Sword, Short, Full, Uphill, Downhill }
        private Keyboard _keyboard, _previousKeyboard;
        private Gamepad _pad, _previousPad;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        [UnityTest] public IEnumerator CtrlLowersHeadWithoutLiftingFeet() => Run(Trial.Toggle);
        [UnityTest] public IEnumerator LowBeamBlocksStandingAndTakeoffUntilClear() => Run(Trial.Passage);
        [UnityTest] public IEnumerator StickClickThenSprintRestoresStride() => Run(Trial.Sprint);
        [UnityTest] public IEnumerator CrouchedJumpInOpenKeepsNormalArc() => Run(Trial.Jump);

        [UnityTest] public IEnumerator GentleStickShortensSteps() => Run(Trial.Short);
        [UnityTest] public IEnumerator SwordUnderCoverKeepsBothFeetDown() => Run(Trial.Sword);
        [UnityTest] public IEnumerator QuietStrideEndsOnBothBoots() => Run(Trial.Full);
        [UnityTest] public IEnumerator ClimbGradeInLowStance() => Run(Trial.Uphill);
        [UnityTest] public IEnumerator DescendGradeInLowStance() => Run(Trial.Downhill);

        private IEnumerator Run(Trial trial)
        {
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _routing = settings.editorInputBehaviorInPlayMode;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _previousKeyboard = Keyboard.current;
            _previousPad = Gamepad.current;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
            return HeroRunway.Run(0f, false, (motor, rig) => Drive(motor, rig, trial), maxFrames: 600);
        }

        [TearDown]
        public void CleanUp()
        {
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_previousPad != null && _previousPad.added) _previousPad.MakeCurrent();
            if (_previousKeyboard != null && _previousKeyboard.added) _previousKeyboard.MakeCurrent();
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _routing;
            InputSystem.settings.backgroundBehavior = _background;
#endif
        }

        private static IEnumerable Observe(PlayerMotor motor, CharacterRig rig, float tilt, float degrees)
        {
            var body = motor.transform;
            var floor = body.parent.position;
            var slope = Mathf.Tan(degrees * Mathf.Deg2Rad);
            if (degrees != 0f)
            {
                var flat = body.parent.GetComponent<BoxCollider>();
                flat.enabled = false;
                var ramp = new GameObject("Grade");
                ramp.transform.SetParent(body.parent, false);
                ramp.transform.localRotation = Quaternion.Euler(-degrees, 0f, 0f);
                var box = ramp.AddComponent<BoxCollider>();
                box.center = flat.center;
                box.size = flat.size;
                Physics.SyncTransforms();
            }
            PlayerInputReader.ScriptedMove = Vector2.up * tilt;
            var last = new Vector3[rig.Contacts.Count];
            var slip = new List<float>();
            var low = float.MaxValue;
            var high = -low;
            int lastSide = 0, steps = 0;
            var first = 0f;
            var final = 0f;
            var finalHeight = Vector2.zero;
            var lastStepZ = float.MinValue;
            for (int i = 0; i < 450; i++)
            {
                if (i == 390) PlayerInputReader.ScriptedMove = Vector2.zero;
                yield return null;
                Assert.That(motor.IsGrounded && motor.Crouching, Is.True);
                var height = new Vector2(10f, 10f);
                var motion = Vector2.zero;
                var pointZ = Vector2.zero;
                for (int k = 0; k < rig.Contacts.Count; k++)
                {
                    var (bone, contact) = rig.Contacts[k];
                    int side = bone == rig.AnkleL || bone == rig.ToesL ? 0 :
                        bone == rig.AnkleR || bone == rig.ToesR ? 1 : -1;
                    if (side < 0) continue;
                    var point = bone.TransformPoint(contact) - floor;
                    var movement = point - last[k];
                    last[k] = point;
                    var y = point.y - slope * point.z;
                    if (y >= height[side]) continue;
                    height[side] = y;
                    motion[side] = new Vector2(movement.x, movement.z).magnitude / Time.deltaTime;
                    pointZ[side] = point.z;
                }
                if (i < 75) continue;
                if (i >= 390)
                {
                    finalHeight = height;
                    continue;
                }
                var foot = height.x < height.y ? 0 : 1;
                low = Mathf.Min(low, height[foot]);
                high = Mathf.Max(high, height[foot]);
                if (Mathf.Abs(height.x - height.y) < 0.025f) continue;
                slip.Add(motion[foot]);
                if (lastSide == foot + 1) continue;
                lastSide = foot + 1;
                if (steps++ == 0) first = Time.time;
                final = Time.time;
                Assert.That(pointZ[foot], Is.GreaterThan(lastStepZ), "Support did not advance.");
                lastStepZ = pointZ[foot];
            }
            slip.Sort();
            Assert.That(slip.Count, Is.GreaterThan(70));
            var median = slip[slip.Count / 2];
            var cadence = (steps - 1) * 60f / (final - first);
            Debug.Log($"Low gait tilt {tilt:F2} grade {degrees:F0} steps {steps}, cadence {cadence:F1}, slip median {median:F4} p90 {slip[slip.Count * 9 / 10]:F4} m/s. Contact {low:F3}..{high:F3} m, still {finalHeight.x:F3}/{finalHeight.y:F3} m.");
            Assert.That(cadence, Is.InRange(68f, 125f));
            Assert.That(steps, Is.GreaterThanOrEqualTo(5));
            Assert.That(median, Is.LessThan(0.08f));
            Assert.That(low, Is.GreaterThan(-0.045f));
            Assert.That(high, Is.LessThan(0.045f));
            Assert.That(Mathf.Abs(finalHeight.x), Is.LessThan(0.035f));
            Assert.That(Mathf.Abs(finalHeight.y), Is.LessThan(0.035f));
        }

        private static void Beam(Transform floor, bool trigger)
        {
            var beam = new GameObject(trigger ? "Overhead trigger" : "Low passage");
            beam.transform.SetParent(floor, false);
            // Solid beam occupies z = 0.8 .. 3.0 m. The trigger overlaps the starting point.
            beam.transform.localPosition = new Vector3(0f, 1.67f, trigger ? 0f : 1.9f);
            var box = beam.AddComponent<BoxCollider>();
            box.size = new Vector3(4f, 0.2f, 2.2f);
            box.isTrigger = trigger;
            Physics.SyncTransforms();
        }

        private void Keys(params Key[] keys) => InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));

        private IEnumerator Drive(PlayerMotor motor, CharacterRig rig, Trial trial)
        {
            PlayerInputReader.ScriptedMove = null;
            var body = motor.transform;
            var capsule = motor.GetComponent<CharacterController>();
            var animator = motor.GetComponent<CharacterAnimator>();
            motor.GetComponent<HeroPresenter>().Crouching = () => motor.Crouching;
            if (trial == Trial.Passage || trial == Trial.Toggle) Beam(body.parent, trial == Trial.Toggle);
            for (int i = 0; i < 36; i++) yield return null;
            Assert.That(motor.IsGrounded && capsule.isGrounded, Is.True);
            var original = capsule.height;
            var step = capsule.stepOffset;
            var baseY = capsule.center.y - original * 0.5f;
            var startY = body.position.y;
            var head = rig.Head.position.y;
            var lastHead = head;
            var maxHeadStep = 0f;
            var lastHeight = original;
            var movingFrames = 0;
            if (trial == Trial.Sprint) InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.LeftStick));
            else Keys(Key.LeftCtrl);
            for (int i = 0; i < 45; i++)
            {
                yield return null;
                if (i == 0)
                {
                    Keys();
                    InputSystem.QueueStateEvent(_pad, default(GamepadState));
                }
                if (capsule.height < lastHeight - 0.0001f) movingFrames++;
                Assert.That(lastHeight - capsule.height, Is.InRange(-0.0001f, 0.055f));
                Assert.That(capsule.center.y - capsule.height * 0.5f, Is.EqualTo(baseY).Within(0.0001f));
                Assert.That(body.position.y, Is.EqualTo(startY).Within(0.012f));
                Assert.That(motor.IsGrounded && capsule.isGrounded, Is.True);
                maxHeadStep = Mathf.Max(maxHeadStep, Mathf.Abs(lastHead - rig.Head.position.y));
                lastHead = rig.Head.position.y;
                lastHeight = capsule.height;
            }

            var drop = head - rig.Head.position.y;
            Debug.Log($"Crouch {trial} height={capsule.height:F3} m, moving frames={movingFrames}, head drop={drop:F3} m, largest head step={maxHeadStep:F3} m, sole={rig.LowestContactHeight():F3} m");
            Assert.That(movingFrames, Is.InRange(13, 17), "A quarter second of travel at 60 Hz.");
            Assert.That(motor.Crouching && animator.Crouching, Is.True);
            Assert.That(motor.CrouchWeight, Is.EqualTo(1f).Within(0.001f));
            Assert.That(capsule.height, Is.EqualTo(1.35f).Within(0.001f));
            Assert.That(drop, Is.GreaterThan(0.16f));
            Assert.That(maxHeadStep, Is.LessThan(0.105f));
            Assert.That(Mathf.Abs(rig.LowestContactHeight()), Is.LessThan(0.045f));

            if (trial == Trial.Short || trial == Trial.Full || trial == Trial.Uphill || trial == Trial.Downhill)
            {
                var slope = trial == Trial.Uphill ? 12f : trial == Trial.Downhill ? -12f : 0f;
                foreach (var frame in Observe(motor, rig, trial == Trial.Short ? 0.44f : 1f, slope)) yield return frame;
                yield break;
            }
            if (trial == Trial.Sword)
            {
                Beam(body.parent, false);
                var combat = motor.GetComponent<PlayerCombat>();
                motor.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2)), true, true);
                PlayerInputReader.ScriptedMove = Vector2.up;
                for (int i = 0; i < 105; i++) yield return null;
                PlayerInputReader.ScriptedMove = Vector2.zero;
                for (int i = 0; i < 38; i++) yield return null;
                Assert.That(body.localPosition.z, Is.InRange(1.4f, 1.7f));
                PlayerInputReader.ScriptedAttackPress = true;
                int draw = 0, strike = 0;
                float highest = 0f, drift = 0f;
                var anchor = rig.AnkleL.position;
                for (int i = 0; i < 201; i++)
                {
                    yield return null;
                    if (combat.CurrentClip == PlayerCombat.ClipAction.Draw) draw++;
                    if (combat.CurrentClip == PlayerCombat.ClipAction.Attack1) strike++;
                    highest = Mathf.Max(highest, rig.Head.position.y - body.parent.position.y);
                    drift = Mathf.Max(drift, Vector3.Distance(anchor, rig.AnkleL.position));
                    Assert.That(motor.Crouching && motor.IsGrounded, Is.True);
                }
                Debug.Log($"Sword under cover draw {draw}, strike {strike}, peak head {highest:F3} m, boot drift {drift:F3} m.");
                Assert.That(draw, Is.GreaterThan(20));
                Assert.That(strike, Is.GreaterThan(20));
                Assert.That(highest, Is.LessThan(1.32f));
                Assert.That(drift, Is.LessThan(0.055f));
                yield break;
            }
            if (trial == Trial.Passage)
            {
                Keys(Key.W);
                for (int i = 0; i < 155 && body.localPosition.z < 1.55f; i++) yield return null;
                Assert.That(body.localPosition.z, Is.InRange(1.54f, 1.62f), "Controller caught the front edge of the beam.");
                Assert.That(motor.Velocity.z, Is.EqualTo(0.9f).Within(0.08f));
                var stamina = motor.Character.Stamina.Current;
                // Request standing once, then try jumping, evading and sprinting under cover.
                for (int i = 0; i < 42; i++)
                {
                    if (i == 0) Keys(Key.LeftCtrl);
                    if (i == 7) Keys(Key.Space);
                    if (i == 14) Keys(Key.C);
                    if (i == 21) Keys(Key.W, Key.LeftShift);
                    if (i == 1 || i == 8 || i == 15 || i == 35) Keys();
                    yield return null;
                    Assert.That(motor.IsGrounded && motor.Crouching, Is.True);
                    Assert.That(motor.Sprinting || motor.Dodging, Is.False);
                    Assert.That(capsule.height, Is.EqualTo(1.35f).Within(0.001f));
                    Assert.That(body.position.y, Is.EqualTo(startY).Within(0.012f));
                }
                Assert.That(motor.Character.Stamina.Current, Is.EqualTo(stamina).Within(0.01f));
                Keys(Key.W);
                for (int i = 0; i < 170 && body.localPosition.z < 4.15f; i++)
                {
                    yield return null;
                    Assert.That(motor.IsGrounded && !motor.Sprinting, Is.True);
                    if (body.localPosition.z < 3f) Assert.That(motor.Crouching, Is.True);
                }
                Keys();
                Assert.That(body.localPosition.z, Is.GreaterThan(4.1f), "Blocked under the beam after trying to stand.");
            }
            else if (trial == Trial.Sprint)
            {
                var stamina = motor.Character.Stamina.Current;
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.East) { leftStick = Vector2.up });
                for (int i = 0; i < 42; i++) yield return null;
                Assert.That(motor.Sprinting && motor.IsGrounded, Is.True);
                Assert.That(motor.Velocity.z, Is.GreaterThan(6.5f));
                Assert.That(motor.Character.Stamina.Current, Is.LessThan(stamina));
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
            }
            else if (trial == Trial.Jump)
            {
                Keys(Key.Space);
                yield return null;
                Keys();
                yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
                var rise = 0f;
                for (var i = 0; i < 80 && !motor.IsGrounded; i++)
                {
                    rise = Mathf.Max(rise, body.position.y - startY);
                    yield return null;
                }
                Assert.That(rise, Is.EqualTo(1.3f).Within(0.09f));
            }
            else
            {
                Keys(Key.LeftCtrl);
                yield return null;
                Keys();
            }

            for (int i = 0; i < 44; i++) yield return null;
            Assert.That(motor.IsGrounded && capsule.isGrounded, Is.True);
            Assert.That(motor.Crouching || animator.Crouching, Is.False);
            Assert.That(motor.CrouchWeight, Is.EqualTo(0f).Within(0.001f));
            Assert.That(capsule.height, Is.EqualTo(original).Within(0.001f));
            Assert.That(capsule.center.y - capsule.height * 0.5f, Is.EqualTo(baseY).Within(0.0001f));
            Assert.That(capsule.stepOffset, Is.EqualTo(step).Within(0.001f));
            Assert.That(body.position.y, Is.EqualTo(startY).Within(0.012f));
            if (trial == Trial.Toggle) Assert.That(rig.Head.position.y, Is.EqualTo(head).Within(0.09f));
        }
    }
}
