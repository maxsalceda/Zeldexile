using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>The lock-on, driven through the real controller and mouse, with creatures that stand still on the runway.</summary>
    public sealed class LockOnTests
    {
        private Gamepad _pad;
        private Mouse _mouse;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        private sealed class Scene
        {
            internal PlayerMotor Hero;
            internal PlayerTargeting Lock;
            internal EnemyBrain Left, Middle, Right;
        }

        private IEnumerator Run(Func<Scene, IEnumerator> drive)
        {
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _routing = settings.editorInputBehaviorInPlayMode;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _pad = InputSystem.AddDevice<Gamepad>();
            _mouse = InputSystem.AddDevice<Mouse>();
            return HeroRunway.Run(0f, false, (motor, rig) => Drive(motor, drive), maxFrames: 900);
        }

        [TearDown]
        public void CleanUp()
        {
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _routing;
            InputSystem.settings.backgroundBehavior = _background;
#endif
        }

        private static EnemyBrain Creature(PlayerMotor motor, string name, float x, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(motor.transform.parent, false);
            go.transform.localPosition = new Vector3(x, 0.05f, z);
            var capsule = go.AddComponent<CharacterController>();
            capsule.radius = 0.4f;
            capsule.height = 1.6f;
            capsule.center = Vector3.up * 0.8f;
            var enemy = go.AddComponent<EnemyBrain>();
            // A sentinel stays awake at night.
            enemy.Setup(EnemyFamily.Sentinel, EnemyTier.Red, null);
            return enemy;
        }

        private IEnumerator Drive(PlayerMotor motor, Func<Scene, IEnumerator> drive)
        {
            PlayerInputReader.ScriptedMove = null;
            var targeting = motor.gameObject.AddComponent<PlayerTargeting>();
            targeting.Input = motor.Input;
            motor.Targeting = motor.GetComponent<PlayerCombat>().Targeting = targeting;
            var scene = new Scene
            {
                Hero = motor, Lock = targeting,
                Left = Creature(motor, "Left", -2.6f, 6f), Middle = Creature(motor, "Middle", 0f, 5f), Right = Creature(motor, "Right", 2.6f, 6f)
            };
            Physics.SyncTransforms();
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(motor.IsGrounded, Is.True);
            Assert.That(targeting.Target, Is.Null);
            var steps = drive(scene);
            while (steps.MoveNext())
            {
                // The runway sampler only waits frames: flatten one level of nested steps.
                if (steps.Current is IEnumerator inner) while (inner.MoveNext()) yield return null;
                else yield return null;
            }
        }

        private IEnumerator Hold(int frames, GamepadState state)
        {
            for (var i = 0; i < frames; i++)
            {
                InputSystem.QueueStateEvent(_pad, state);
                yield return null;
            }
        }

        private static GamepadState Guard => new GamepadState(GamepadButton.LeftShoulder);

        [UnityTest]
        public IEnumerator TapLocksAtOnceAndTapsAgainToLetGo() => Run(Tapping);

        private IEnumerator Tapping(Scene s)
        {
            yield return Hold(2, Guard);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "Before the button is even up.");
            yield return Hold(60, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "A tap keeps the lock.");
            Assert.That(s.Hero.Input.GuardHeld, Is.False);
            yield return Hold(2, Guard);
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Null, "The next tap lets go.");
        }

        [UnityTest]
        public IEnumerator HoldLocksOnlyWhileTheShieldIsUp() => Run(Holding);

        private IEnumerator Holding(Scene s)
        {
            yield return Hold(30, Guard);
            Assert.That(s.Hero.Input.GuardHeld, Is.True);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle));
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Null, "What the hold locked goes with it.");
            yield return Hold(2, Guard);
            yield return Hold(3, default);
            yield return Hold(30, Guard);
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "Raising the shield never drops a lock that was already there.");
        }

        [UnityTest]
        public IEnumerator FlickPassesTheLockToThatSide() => Run(Flicking);

        private IEnumerator Flicking(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(20, default);
            Assert.That(s.Lock.HasOthers, Is.True);
            yield return Hold(12, new GamepadState { rightStick = Vector2.right });
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "Once for each flick, however long it is held.");
            yield return Hold(20, default);
            yield return Hold(3, new GamepadState { rightStick = Vector2.right });
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "There is nobody further right.");
            yield return Hold(20, default);
            yield return Hold(3, new GamepadState { rightStick = Vector2.left });
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle));

            yield return Hold(30, default);
            for (var i = 0; i < 40; i++)
            {
                InputSystem.QueueDeltaStateEvent(_mouse.delta, new Vector2(-8f, 0f));
                yield return null;
            }

            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "Moving the mouse slowly is not a flick.");
            yield return Hold(30, default);
            for (var i = 0; i < 5; i++)
            {
                InputSystem.QueueDeltaStateEvent(_mouse.delta, new Vector2(-60f, 0f));
                yield return null;
            }

            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Left), "A sweep of the mouse is.");
        }

        [UnityTest]
        public IEnumerator FallenTargetHandsTheLockToWhoIsStillFighting() => Run(Falling);

        private IEnumerator Falling(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(20, default);
            s.Right.Heed(30f);
            s.Middle.Health.TakeDamage(99999f, Element.None);
            yield return Hold(6, default);
            Assert.That(s.Lock.Target, Is.Null, "The view stays on the fall for a moment.");
            yield return Hold(40, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "The left one never noticed the hero.");
            s.Right.Health.TakeDamage(99999f, Element.None);
            yield return Hold(60, default);
            Assert.That(s.Lock.Target, Is.Null, "Nobody else is fighting.");
        }

        [UnityTest]
        public IEnumerator WallsHideCreaturesFromTheLock() => Run(Hiding);

        private IEnumerator Hiding(Scene s)
        {
            var wall = new GameObject("Wall").AddComponent<BoxCollider>();
            wall.transform.SetParent(s.Hero.transform.parent, false);
            wall.transform.localPosition = new Vector3(0f, 1.5f, 3f);
            wall.size = new Vector3(1.6f, 3f, 0.3f);
            Physics.SyncTransforms();
            yield return Hold(2, Guard);
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Not.Null.And.Not.SameAs(s.Middle), "The nearest one is behind a wall.");
            var seen = s.Lock.Target;
            wall.size = new Vector3(8f, 3f, 0.3f);
            Physics.SyncTransforms();
            yield return Hold(90, default);
            Assert.That(s.Lock.Target, Is.SameAs(seen), "A target that slips behind something is not lost at once.");
            yield return Hold(100, default);
            Assert.That(s.Lock.Target, Is.Null);
        }

        [UnityTest]
        public IEnumerator SprintTurnsTheBackAndStoppingFacesAgain() => Run(Sprinting);

        private IEnumerator Sprinting(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(80, default);
            var body = s.Hero.transform;
            float Off()
            {
                var to = s.Middle.transform.position - body.position;
                to.y = 0f;
                return Vector3.Angle(body.forward, to);
            }

            Assert.That(Off(), Is.LessThan(5f));
            // A short run to the side: the runway is 8 m wide.
            yield return Hold(28, new GamepadState { leftStick = Vector2.right }.WithButton(GamepadButton.East));
            var pace = s.Hero.Velocity;
            pace.y = 0f;
            Assert.That(s.Hero.Sprinting, Is.True);
            Assert.That(Vector3.Angle(body.forward, pace), Is.LessThan(20f), "He runs where he looks.");
            Assert.That(Off(), Is.GreaterThan(50f));
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle));
            yield return Hold(60, default);
            Assert.That(Off(), Is.LessThan(8f));
        }

        [UnityTest]
        public IEnumerator RunningAwayNeverThrowsHimAtTheEnemy() => Run(Fleeing);

        private IEnumerator Fleeing(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(60, default);
            // The runway is only 8 m wide: short runs, the second one back to the middle.
            foreach (var way in new[] { Vector2.left, Vector2.right, Vector2.down })
            {
                yield return Hold(12, new GamepadState { leftStick = way });
                Assert.That(s.Hero.Sprinting, Is.False);
                var worst = -9f;
                for (var i = 0; i < 20; i++)
                {
                    yield return Hold(1, new GamepadState { leftStick = way }.WithButton(GamepadButton.East));
                    worst = Mathf.Max(worst, s.Hero.Velocity.z);
                }

                Assert.That(s.Hero.Sprinting, Is.True, $"Running {way} at {s.Hero.transform.localPosition}, {s.Hero.Current}.");
                Assert.That(worst, Is.LessThan(0.7f), $"Running {way}, the enemy is straight ahead.");
                Assert.That(Vector3.Dot(s.Hero.Velocity, new Vector3(way.x, 0f, way.y)), Is.GreaterThan(5f));
                Assert.That(s.Lock.Target, Is.SameAs(s.Middle));
                yield return Hold(40, default);
            }
        }

        [UnityTest]
        public IEnumerator EnemiesAreNotWallsToClimb() => Run(Pushing);

        private IEnumerator Pushing(Scene s)
        {
            // A creature a little higher up shows him the round top of its capsule; this one is a wall as far as rays can tell.
            s.Middle.GetComponent<CharacterController>().height = 4f;
            s.Middle.GetComponent<CharacterController>().center = Vector3.up * 2f;
            Physics.SyncTransforms();
            foreach (var locked in new[] { true, false })
            {
                if (locked) yield return Hold(2, Guard);
                yield return Hold(5, default);
                for (var i = 0; i < 100; i++)
                {
                    yield return Hold(1, new GamepadState { leftStick = Vector2.up });
                    Assert.That(s.Hero.Current, Is.EqualTo(PlayerMotor.State.Grounded));
                    Assert.That(s.Lock.Target, locked ? Is.SameAs(s.Middle) : Is.Null);
                }

                Assert.That(Vector3.Distance(s.Hero.transform.position, s.Middle.transform.position), Is.LessThan(1.2f), "He did get there.");
                yield return Hold(5, default);
                if (locked) yield return Hold(2, Guard);
                yield return Hold(5, default);
            }
        }

        [UnityTest]
        public IEnumerator PressingJumpTwiceInADodgeKeepsTheLock() => Run(DodgingTwice);

        private IEnumerator DodgingTwice(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(30, default);
            var jump = new GamepadState(GamepadButton.North);
            yield return Hold(2, jump);
            yield return Hold(8, default);
            Assert.That(s.Hero.Dodging, Is.True);
            yield return Hold(2, jump);
            for (var i = 0; i < 40; i++)
            {
                yield return Hold(1, default);
                Assert.That(s.Hero.Current, Is.Not.EqualTo(PlayerMotor.State.Gliding), "There is no drop to glide over.");
                Assert.That(s.Lock.Target, Is.SameAs(s.Middle));
            }
        }

        [UnityTest]
        public IEnumerator AimingTheBowNeverPassesTheLockOn() => Run(Aiming);

        private IEnumerator Aiming(Scene s)
        {
            Assert.That(s.Hero.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2)), true, true), Is.True);
            yield return Hold(2, Guard);
            yield return Hold(120, default);
            yield return Hold(30, new GamepadState { rightTrigger = 1f });
            Assert.That(s.Hero.BowAiming, Is.True);
            yield return Hold(6, new GamepadState { rightTrigger = 1f, rightStick = Vector2.right });
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "The stick is aiming.");
            s.Right.Heed(30f);
            s.Middle.Health.TakeDamage(99999f, Element.None);
            yield return Hold(60, new GamepadState { rightTrigger = 1f });
            Assert.That(s.Lock.Target, Is.Null, "It does not take the sight away from him either.");
            yield return Hold(40, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "Once he lowers the bow, it moves on.");
        }

        [UnityTest]
        public IEnumerator ScreenOpenedMidHoldEndsTheBorrowedLock() => Run(Interrupting);

        private IEnumerator Interrupting(Scene s)
        {
            yield return Hold(30, Guard);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle));
            s.Hero.Input.GameplayBlocked = true;
            yield return Hold(5, Guard);
            yield return Hold(5, default);
            s.Hero.Input.GameplayBlocked = false;
            yield return Hold(10, default);
            Assert.That(s.Lock.Target, Is.Null, "The button is up.");
            s.Hero.Input.GameplayBlocked = true;
            yield return Hold(20, Guard);
            Assert.That(s.Lock.Target, Is.Null);
            s.Hero.Input.GameplayBlocked = false;
            yield return Hold(20, Guard);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "Still down as the screen closes: the shield and the lock come together.");
            Assert.That(s.Hero.Input.GuardHeld, Is.True);
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Null);
        }

        [UnityTest]
        public IEnumerator ShieldRaisedAfterAKillDoesNotEndTheLock() => Run(GuardingOn);

        private IEnumerator GuardingOn(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(20, default);
            s.Right.Heed(30f);
            s.Middle.Health.TakeDamage(99999f, Element.None);
            yield return Hold(6, default);
            yield return Hold(30, Guard);
            Assert.That(s.Lock.Target, Is.SameAs(s.Right));
            yield return Hold(10, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "The lock was on when the first one fell.");
            yield return Hold(2, Guard);
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Null);
        }

        [UnityTest]
        public IEnumerator ClingingTargetDoesNotSpinTheHero() => Run(Clung);

        private IEnumerator Clung(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(40, default);
            s.Middle.Target = s.Hero.transform;
            yield return Hold(2, default);
            s.Middle.transform.position = s.Hero.transform.position - s.Hero.transform.forward * 0.5f;
            typeof(EnemyBrain).GetMethod("Latch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(s.Middle, null);
            var turned = 0f;
            var last = s.Hero.transform.eulerAngles.y;
            for (var i = 0; i < 40; i++)
            {
                yield return Hold(1, default);
                Assert.That(s.Middle.IsLatched, Is.True);
                turned += Mathf.Abs(Mathf.DeltaAngle(last, s.Hero.transform.eulerAngles.y));
                last = s.Hero.transform.eulerAngles.y;
            }

            Assert.That(turned, Is.LessThan(20f), "It hangs from his back and turns with him.");
        }

        [UnityTest]
        public IEnumerator WakingUpElsewhereEndsTheLock() => Run(Waking);

        private IEnumerator Waking(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(20, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle));
            s.Hero.Respawn();
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Null);
        }

        [UnityTest]
        public IEnumerator SweepWithTheBlowButtonDownStillPassesTheLockOn() => Run(SweepingMidBlow);

        private IEnumerator SweepingMidBlow(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(40, default);
            var blow = new GamepadState { rightTrigger = 1f };
            yield return Hold(4, blow);
            yield return Hold(3, new GamepadState { rightTrigger = 1f, rightStick = Vector2.right });
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "There is no bow to aim.");
            yield return Hold(60, default);
            Assert.That(s.Hero.Character.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 2)), true, true), Is.True);
            yield return Hold(3, blow);
            yield return Hold(3, new GamepadState { rightTrigger = 1f, rightStick = Vector2.left });
            Assert.That(s.Lock.Target, Is.SameAs(s.Right), "It may still turn into aiming.");
            yield return Hold(2, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Middle), "It was only a tap.");
        }

        [UnityTest]
        public IEnumerator JumpButtonStillDodgesWhileTheLockMovesOn() => Run(DodgingOn);

        private IEnumerator DodgingOn(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(30, default);
            s.Left.Heed(30f);
            s.Middle.Health.TakeDamage(99999f, Element.None);
            yield return Hold(5, default);
            Assert.That(s.Lock.Target, Is.Null);
            yield return Hold(2, new GamepadState(GamepadButton.North));
            Assert.That(s.Hero.Dodging, Is.True);
            yield return Hold(60, default);
            Assert.That(s.Lock.Target, Is.SameAs(s.Left));
        }

        [UnityTest]
        public IEnumerator HoldAfterTheLastEnemyFallsOnlyBorrowsTheNextOne() => Run(BorrowingOn);

        private IEnumerator BorrowingOn(Scene s)
        {
            yield return Hold(2, Guard);
            yield return Hold(30, default);
            s.Middle.Health.TakeDamage(99999f, Element.None);
            yield return Hold(5, default);
            // The others have not noticed him: nobody is left in this fight.
            yield return Hold(30, Guard);
            Assert.That(s.Lock.Target, Is.Not.Null);
            yield return Hold(3, default);
            Assert.That(s.Lock.Target, Is.Null);
        }
    }
}
