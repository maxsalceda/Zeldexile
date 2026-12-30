using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>The three paces on the real motor, with the real keys and the real controller, for both heroes.</summary>
    public sealed class PaceFlowTests
    {
        private Keyboard _keys;
        private Gamepad _pad;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        [SetUp]
        public void AddDevices()
        {
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _routing = settings.editorInputBehaviorInPlayMode;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keys = InputSystem.AddDevice<Keyboard>();
            _pad = InputSystem.AddDevice<Gamepad>();
        }

        [TearDown]
        public void RemoveDevices()
        {
            InputSystem.RemoveDevice(_keys);
            InputSystem.RemoveDevice(_pad);
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _routing;
            InputSystem.settings.backgroundBehavior = _background;
#endif
        }

        private static float Speed(PlayerMotor motor) => new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude;

        // The runway sampler only waits frames: flatten the nested steps.
        private static IEnumerator Flat(IEnumerator steps)
        {
            while (steps.MoveNext())
            {
                if (steps.Current is IEnumerator inner) while (inner.MoveNext()) yield return null;
                else yield return null;
            }
        }

        // Direction and run button, on the keys or on the controller.
        private IEnumerator Go(int frames, bool pad, Vector2 way, bool run)
        {
            for (var i = 0; i < frames; i++)
            {
                if (pad)
                {
                    var state = new GamepadState { leftStick = way };
                    InputSystem.QueueStateEvent(_pad, run ? state.WithButton(GamepadButton.East) : state);
                }
                else
                {
                    var state = new KeyboardState();
                    if (way.y > 0f) state.Press(Key.W);
                    if (way.y < 0f) state.Press(Key.S);
                    if (run) state.Press(Key.LeftShift);
                    InputSystem.QueueStateEvent(_keys, state);
                }

                yield return null;
            }
        }

        private static readonly string[] Heroes = { HeroRunway.Kaya, HeroRunway.Anahi };

        [UnityTest]
        public IEnumerator TapHoldAndLetGo([ValueSource(nameof(Heroes))] string hero, [Values(false, true)] bool pad) =>
            HeroRunway.Run(0f, false, (motor, rig) => Flat(Rule(motor, pad)), 900, hero);

        private IEnumerator Rule(PlayerMotor motor, bool pad)
        {
            PlayerInputReader.ScriptedMove = null;
            Vector2 on = Vector2.up, back = Vector2.down;
            yield return Go(20, pad, Vector2.zero, false);
            yield return Go(40, pad, on, false);
            Assert.That(Speed(motor), Is.EqualTo(1.6f).Within(0.05f), "The direction alone walks.");
            yield return Go(6, pad, on, true);
            Assert.That(Speed(motor), Is.GreaterThan(2.6f), "The button answers before it knows whether it is a tap.");
            yield return Go(60, pad, on, false);
            Assert.That(Speed(motor), Is.EqualTo(4f).Within(0.05f), "A tap trots.");
            Assert.That(motor.Character.Stamina.IsFull, Is.True, "The trot is free.");
            yield return Go(6, pad, back, true);
            yield return Go(60, pad, back, false);
            Assert.That(Speed(motor), Is.EqualTo(1.6f).Within(0.05f), "Another tap walks.");
            yield return Go(75, pad, on, true);
            Assert.That(motor.Sprinting, Is.True);
            Assert.That(Speed(motor), Is.GreaterThan(6.7f), "Held, he runs.");
            Assert.That(motor.Character.Stamina.IsFull, Is.False);
            yield return Go(50, pad, on, false);
            Assert.That(Speed(motor), Is.EqualTo(1.6f).Within(0.05f), "Let go, he walks again.");
        }

        [UnityTest]
        public IEnumerator SpentHeOnlyWalksUntilTheBarIsFull([ValueSource(nameof(Heroes))] string hero) =>
            HeroRunway.Run(0f, false, (motor, rig) => Flat(Spent(motor)), 900, hero);

        private IEnumerator Spent(PlayerMotor motor)
        {
            PlayerInputReader.ScriptedMove = null;
            var stamina = motor.Character.Stamina;
            yield return Go(20, false, Vector2.zero, false);
            stamina.Drain(stamina.Current - 30f);
            yield return Go(60, false, Vector2.up, true);
            Assert.That(stamina.Exhausted, Is.True);
            Assert.That(Speed(motor), Is.EqualTo(1.6f).Within(0.05f), "The button still held.");
            yield return Go(12, false, Vector2.down, false);
            yield return Go(6, false, Vector2.down, true);
            yield return Go(40, false, Vector2.down, false);
            Assert.That(Speed(motor), Is.EqualTo(1.6f).Within(0.05f), "A tap.");
            stamina.Restore(stamina.Max * 0.95f - stamina.Current);
            Assert.That(stamina.Exhausted, Is.True, "Almost full is not full.");
            yield return Go(30, false, Vector2.up, true);
            Assert.That(motor.Sprinting, Is.False);
            for (var i = 0; stamina.Exhausted && i < 120; i++) yield return Go(1, false, i % 80 < 40 ? Vector2.up : Vector2.down, false);
            Assert.That(stamina.IsFull, Is.True);
            yield return Go(6, false, Vector2.up, true);
            yield return Go(40, false, Vector2.up, false);
            Assert.That(Speed(motor), Is.EqualTo(4f).Within(0.05f), "The trot is back.");
            yield return Go(45, false, Vector2.down, true);
            Assert.That(motor.Sprinting, Is.True, "And the run.");
        }

        [UnityTest]
        public IEnumerator StoppingAndCrouchingEndTheTrot() => HeroRunway.Run(0f, false, (motor, rig) => Flat(Ends(motor)), 700);

        private IEnumerator Ends(PlayerMotor motor)
        {
            PlayerInputReader.ScriptedMove = null;
            yield return Go(20, false, Vector2.zero, false);
            yield return Go(6, false, Vector2.up, true);
            yield return Go(30, false, Vector2.up, false);
            Assert.That(motor.Pace, Is.EqualTo(Pace.Trot));
            yield return Go(30, false, Vector2.zero, false);
            yield return Go(30, false, Vector2.up, false);
            Assert.That(motor.Pace, Is.EqualTo(Pace.Walk), "He stood.");
            yield return Go(6, false, Vector2.down, true);
            yield return Go(30, false, Vector2.down, false);
            Assert.That(motor.Pace, Is.EqualTo(Pace.Trot));
            InputSystem.QueueStateEvent(_keys, new KeyboardState(Key.S, Key.LeftCtrl));
            yield return null;
            yield return Go(40, false, Vector2.down, false);
            Assert.That(motor.Crouching, Is.True);
            Assert.That(motor.Pace, Is.EqualTo(Pace.Walk));
            yield return Go(6, false, Vector2.up, true);
            yield return Go(50, false, Vector2.up, false);
            Assert.That(motor.Crouching, Is.False, "The button gets him up.");
            Assert.That(motor.Pace, Is.EqualTo(Pace.Trot));
        }

        [UnityTest]
        public IEnumerator TheTiltOfTheStickMeasuresThePace() => HeroRunway.Run(0f, false, (motor, rig) => Flat(Tilts(motor)), 500);

        private IEnumerator Tilts(PlayerMotor motor)
        {
            PlayerInputReader.ScriptedMove = null;
            yield return Go(20, true, Vector2.zero, false);
            yield return Go(40, true, Vector2.up * 0.3f, false);
            Assert.That(Speed(motor), Is.InRange(0.4f, 1.3f), "A light tilt walks slowly.");
            yield return Go(40, true, Vector2.up, false);
            Assert.That(Speed(motor), Is.EqualTo(1.6f).Within(0.05f), "The whole stick only walks.");
            yield return Go(6, true, Vector2.up, true);
            yield return Go(40, true, Vector2.up, false);
            Assert.That(Speed(motor), Is.EqualTo(4f).Within(0.05f));
            yield return Go(40, true, Vector2.up * 0.4f, false);
            Assert.That(Speed(motor), Is.LessThan(1.65f), "Eased, the trot slows into the walk.");
            yield return Go(40, true, Vector2.up, false);
            Assert.That(Speed(motor), Is.EqualTo(4f).Within(0.05f), "And comes back with the stick.");
        }
    }
}
