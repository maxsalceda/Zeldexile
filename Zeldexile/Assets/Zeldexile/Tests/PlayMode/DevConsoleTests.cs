using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Player;
using Zeldexile.UI;

namespace Zeldexile.Tests
{
    /// <summary>The F8 console owns the keyboard while open, and its coordinates are the hero's real soles.</summary>
    public sealed class DevConsoleTests
    {
        private Keyboard _keys;

        private static IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        [UnityTest]
        public IEnumerator FreeCameraHidesTheHeroAndBringsItBack()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            for (var i = 0; i < 20; i++) yield return null;
            var console = Object.FindAnyObjectByType<DevConsole>();
            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            var input = motor.GetComponent<PlayerInputReader>();
            var health = motor.GetComponent<Combat.Health>();
            var eye = Camera.main.transform;
            try
            {
                console.Toggle();
                // In front of a goblin: it must lose interest in what it cannot see.
                Combat.EnemyBrain goblin = null;
                foreach (var enemy in Combat.EnemyBrain.Active) if (enemy.Family == Domain.EnemyFamily.Goblin) { goblin = enemy; break; }
                Assert.That(goblin, Is.Not.Null);
                motor.StandAt(goblin.transform.position + goblin.transform.forward * 3f + Vector3.up * 0.2f, 0f);
                yield return Wait(1.2f);
                console.Submit("nc");
                var life = health.Current;
                Assert.That(DevConsole.IsOpen || input.GameplayBlocked, Is.False, "nc goes straight to the flight");
                yield return Wait(1f);
                Assert.That(goblin.IsAware || goblin.IsWindingUp, Is.False);
                foreach (var part in motor.GetComponentsInChildren<Renderer>()) Assert.That(part.forceRenderingOff, Is.True, part.name);
                health.TakeDamage(5f, Domain.Element.None, fixedDamage: true);
                Assert.That(health.Current, Is.EqualTo(life));

                console.Submit("tp 0,0,160,0");
                var from = eye.position;
                PlayerInputReader.ScriptedMove = Vector2.up;
                yield return Wait(1f);
                var slow = eye.position - from;
                Assert.That(slow.z, Is.InRange(8f, 18f), "Forward is north");
                Assert.That(Mathf.Abs(slow.x) + Mathf.Abs(slow.y), Is.LessThan(0.1f));
                PlayerInputReader.ScriptedSprint = true;
                from = eye.position;
                yield return Wait(1f);
                Assert.That((eye.position - from).z, Is.GreaterThan(slow.z * 3f), "Shift is faster");
                // The edge of the map and the ground hold the view.
                yield return Wait(9f);
                Assert.That(console.HeroCds().Y, Is.InRange(440f, 460f));
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedLift = -1f;
                yield return Wait(4f);
                Assert.That(eye.position.y, Is.GreaterThan(Gameplay.RegionWorld.Current.GroundY(eye.position) + 0.1f));
                PlayerInputReader.ScriptedLift = 0f;
                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedSprint = false;

                // High over the bridge: the hero comes back on the deck, unhurt.
                console.Submit("tp 0,0,200,90");
                yield return null;
                console.Submit("nc");
                yield return Wait(1f);
                Assert.That(motor.IsGrounded && motor.enabled, Is.True);
                Assert.That(console.HeroCds().Z.Value, Is.EqualTo(100f).Within(0.05f));
                Assert.That(console.HeroCds().H.Value, Is.EqualTo(90f).Within(1f));
                Assert.That(health.Untouchable || input.Flying, Is.False);
                Assert.That(health.Current, Is.GreaterThanOrEqualTo(life));
                foreach (var part in motor.GetComponentsInChildren<Renderer>()) Assert.That(part.forceRenderingOff, Is.False, part.name);
                Assert.That(motor.CameraRig.enabled, Is.True);
            }
            finally
            {
                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedSprint = false;
                PlayerInputReader.ScriptedLift = 0f;
                if (DevConsole.IsOpen) console.Toggle();
            }
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keys, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keys, new KeyboardState());
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ConsoleOpensTravelsAndTellsCoordinates()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            for (var i = 0; i < 20; i++) yield return null;
            var settings = InputSystem.settings;
            var routing = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keys = InputSystem.AddDevice<Keyboard>();
            var clipboard = GUIUtility.systemCopyBuffer;
            try
            {
                var console = Object.FindAnyObjectByType<DevConsole>();
                var motor = Object.FindAnyObjectByType<PlayerMotor>();
                var input = motor.GetComponent<PlayerInputReader>();

                yield return Tap(Key.F8);
                Assert.That(DevConsole.IsOpen && input.GameplayBlocked, Is.True);
                // Letters, Tab and the quote belong to the line being written.
                foreach (var key in new[] { Key.M, Key.K, Key.I, Key.Tab, Key.Quote, Key.Backquote })
                {
                    yield return Tap(key);
                    Assert.That(input.MapPressed || input.MenuPressed || input.GearPressed || input.SkillsPressed, Is.False, key.ToString());
                    Assert.That(Object.FindAnyObjectByType<DevMenu>().IsOpen, Is.False, key.ToString());
                }

                console.Submit("tp 0,0,100,35");
                for (var t = 0f; t < 1f; t += Time.deltaTime) yield return null;
                var c = console.HeroCds();
                Debug.Log("Marco zero: " + c);
                Assert.That(motor.IsGrounded, Is.True);
                Assert.That(c.X, Is.EqualTo(0f).Within(0.1f));
                Assert.That(c.Y, Is.EqualTo(0f).Within(0.1f));
                Assert.That(c.Z.Value, Is.EqualTo(100f).Within(0.03f), "Soles on the planks");
                Assert.That(c.H.Value, Is.EqualTo(35f).Within(0.2f));
                Assert.That(console.Submit("cds"), Does.Contain(c.ToString()));
                Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo(c.ToString()));

                // Without an altitude the hero lands on the surface; under the ground, on it.
                foreach (var place in new[] { "tp 23,-420", "tp 23,-420,1", "tp 0,0" })
                {
                    console.Submit(place);
                    for (var t = 0f; t < 1f; t += Time.deltaTime) yield return null;
                    Assert.That(motor.IsGrounded, Is.True, place);
                }
                Assert.That(console.HeroCds().Z.Value, Is.EqualTo(100f).Within(0.03f), "The deck, not the stream under it");

                // Same axes and headings as FiveM: x goes east, y goes north, and 90 faces west.
                var bridge = motor.transform.position;
                console.Submit("tp 25,10,130,90");
                var moved = motor.transform.position - bridge;
                Assert.That(moved.x, Is.EqualTo(25f).Within(0.2f));
                Assert.That(moved.z, Is.EqualTo(10f).Within(0.2f));
                Assert.That(Vector3.Dot(motor.transform.forward, Vector3.left), Is.GreaterThan(0.99f));
                console.Submit("tp 0,0");
                for (var t = 0f; t < 1f; t += Time.deltaTime) yield return null;

                var still = motor.transform.position;
                foreach (var wrong in new[] { "tp 9000,0", "tp abc", "tp", "voar" })
                    Assert.That(console.Submit(wrong), Does.Contain("#ff9069"), wrong);
                Assert.That((motor.transform.position - still).magnitude, Is.LessThan(0.05f));

                yield return Tap(Key.Escape);
                Assert.That(DevConsole.IsOpen || input.GameplayBlocked, Is.False, "Escape closes the console and opens nothing");
                yield return Tap(Key.M);
                Assert.That(input.GameplayBlocked, Is.True, "The map key works again");
                yield return Tap(Key.F8);
                Assert.That(DevConsole.IsOpen, Is.True, "The console takes the place of an open screen");
                yield return Tap(Key.F8);
                Assert.That(DevConsole.IsOpen || input.GameplayBlocked, Is.False);
            }
            finally
            {
                if (DevConsole.IsOpen) Object.FindAnyObjectByType<DevConsole>().Toggle();
                InputSystem.RemoveDevice(_keys);
                settings.editorInputBehaviorInPlayMode = routing;
                settings.backgroundBehavior = background;
                GUIUtility.systemCopyBuffer = clipboard;
            }
        }
    }
}
