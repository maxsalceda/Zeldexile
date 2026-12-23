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
    /// <summary>Drive the actual reader, controller, sword clips and skinned rig at 60 Hz.
    /// Every run starts at the centre of HeroRunway, with room for one full sidestep.</summary>
    public sealed class DodgeFlowTests
    {
        private enum Trial { Side, Retreat, Free, Cancel, FollowUp, Parry, Perfect }
        private Gamepad _pad, _previousPad;
        private Keyboard _keyboard, _previousKeyboard;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        [UnityTest] public IEnumerator LockedSidestepKeepsFacingOpponent() => Run(Trial.Side);
        [UnityTest] public IEnumerator LockedNeutralDodgeRetreats() => Run(Trial.Retreat);
        [UnityTest] public IEnumerator FreeDiagonalDodgeThenNormalJump() => Run(Trial.Free);
        [UnityTest] public IEnumerator DodgeCancelsSwingBeforeDamage() => Run(Trial.Cancel);
        [UnityTest] public IEnumerator DescendingAttackStartsOnceOnLanding() => Run(Trial.FollowUp);
        [UnityTest] public IEnumerator GuardAndJumpStillParry() => Run(Trial.Parry);
        [UnityTest] public IEnumerator PerfectDodgeSurvivesIncomingStrikeAndRecovers() => Run(Trial.Perfect);

        private IEnumerator Run(Trial trial)
        {
#if UNITY_EDITOR
            // Batch PlayMode has no focused Game View. By default keyboard events go
            // to the editor there, even when they come from a newly added keyboard.
            var settings = InputSystem.settings;
            _routing = settings.editorInputBehaviorInPlayMode;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _previousPad = Gamepad.current;
            _previousKeyboard = Keyboard.current;
            _pad = InputSystem.AddDevice<Gamepad>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            return HeroRunway.Run(0f, false, (motor, rig) => Drive(motor, rig, trial),
                maxFrames: trial == Trial.Perfect ? 16384 : trial == Trial.Parry ? 4096 : 540);
        }

        [TearDown]
        public void CleanUp()
        {
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
            if (_previousKeyboard != null && _previousKeyboard.added) _previousKeyboard.MakeCurrent();
            if (_previousPad != null && _previousPad.added) _previousPad.MakeCurrent();
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _routing;
            InputSystem.settings.backgroundBehavior = _background;
#endif
        }

        private static EnemyBrain Opponent(PlayerMotor motor, PlayerCombat combat)
        {
            var targeting = motor.gameObject.AddComponent<PlayerTargeting>();
            targeting.Input = motor.Input;
            motor.Targeting = combat.Targeting = targeting;
            var go = new GameObject("Passive opponent");
            go.transform.SetParent(motor.transform.parent, false);
            go.transform.localPosition = new Vector3(0f, 0.1f, 5.6f);
            var capsule = go.AddComponent<CharacterController>();
            capsule.radius = 0.4f;
            capsule.height = 1.6f;
            capsule.center = Vector3.up * 0.8f;
            var enemy = go.AddComponent<EnemyBrain>();
            enemy.Setup(EnemyFamily.Grunt, EnemyTier.Red, null);
            return enemy;
        }

        // A non-blocking target stays in striking range across the whole sidestep.
        // A missed hit must be due to cancellation, not the hero moving out of reach.
        private static Health StrikeTarget(PlayerMotor motor)
        {
            var go = new GameObject("Strike witness");
            go.transform.SetParent(motor.transform.parent, false);
            go.transform.localPosition = new Vector3(0f, 1f, 1.1f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(7f, 1.8f, 0.65f);
            box.isTrigger = true;
            var health = go.AddComponent<Health>();
            health.SetMax(100f, true);
            Physics.SyncTransforms();
            return health;
        }

        private IEnumerator Drive(PlayerMotor motor, CharacterRig rig, Trial trial)
        {
            PlayerInputReader.ScriptedMove = null;
            var combat = motor.GetComponent<PlayerCombat>();
            var body = motor.transform;
            var hero = motor.Character;
            hero.TakeUpArms();
            var locked = trial != Trial.Free;
            var enemy = locked ? Opponent(motor, combat) : null;
            for (var i = 0; i < 24; i++) yield return null;
            Assert.That(motor.IsGrounded, Is.True);

            if (locked)
            {
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.LeftShoulder));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
                for (var i = 0; i < 180 && combat.Sword != PlayerCombat.SwordState.Drawn; i++) yield return null;
                Assert.That(motor.Targeting.Target, Is.SameAs(enemy));
                Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Drawn));
                Assert.That(combat.ClipRunning, Is.False);
            }

            if (trial == Trial.Perfect)
            {
                // A sentinel stays alert at night. Give it a real weapon so its
                // durability establishes that Strike ran within reach of the hero.
                var weapon = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
                var before = weapon.Durability;
                var hp = hero.Health.Current;
                var initialScale = Time.timeScale;
                var dodges = 0;
                var swings = 0;
                motor.PerfectDodged += () => dodges++;
                enemy.Attacked += () => swings++;
                enemy.Setup(EnemyFamily.Sentinel, EnemyTier.Red, weapon);
                enemy.transform.rotation = Quaternion.LookRotation(-body.forward);
                var start = enemy.transform.position;
                enemy.Target = body;
                var deadline = Time.time + 3f;
                while (!enemy.IsWindingUp && Time.time < deadline) yield return null;
                Assert.That(swings, Is.EqualTo(1));
                Assert.That(Vector3.Distance(start, enemy.transform.position), Is.GreaterThan(3f));
                Assert.That(hero.CounterActive || hero.Health.IsInvulnerable, Is.False);

                // Evade late enough for the blow to reach the moving capsule.
                while (enemy.WindupRemaining > 0.12f && Time.time < deadline) yield return null;
                Assert.That(enemy.WindupRemaining, Is.InRange(0.06f, 0.13f));
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.North) { leftStick = Vector2.right });
                yield return null;
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
                while (enemy.IsWindingUp && Time.time < deadline) yield return null;
                Assert.That(dodges, Is.EqualTo(1));
                Assert.That(motor.Dodging && hero.CounterActive && hero.Health.IsInvulnerable, Is.True);
                Assert.That(weapon.Durability, Is.LessThan(before), "The enemy missed instead of testing invulnerability.");
                Assert.That(hero.Health.Current, Is.EqualTo(hp));

                // Use simulation time so the same check runs with or without slow motion.
                var recover = Time.time + 0.58f;
                while (Time.time < recover) yield return null;
                Assert.That(motor.IsGrounded && !motor.Dodging, Is.True);
                Assert.That(motor.Targeting.Target, Is.SameAs(enemy));
                Assert.That(combat.SwordInHand && !combat.ClipRunning, Is.True);
                Assert.That(Vector3.Angle(body.forward, enemy.transform.position - body.position), Is.LessThan(12f));
                Assert.That(rig.Hips.position.y - body.position.y, Is.InRange(0.60f, 1.05f));
                Assert.That(hero.Health.Current, Is.EqualTo(hp));
                Assert.That(dodges, Is.EqualTo(1));
                // A loaded scene may own a time-scale effect. Let it finish before
                // the next runway test without creating or modifying that service.
                enemy.Target = null;
                var timeout = Time.unscaledTime + 1.6f;
                while (Time.timeScale < initialScale && Time.unscaledTime < timeout) yield return null;
                yield break;
            }

            if (trial == Trial.Parry)
            {
                // Guard measures a real hold. Time.captureFramerate advances
                // game time at 60 Hz while the batch player can run at 2000+ fps.
                var start = Time.unscaledTime;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey));
                while (!combat.Guarding && Time.unscaledTime - start < 0.6f) yield return null;
                Assert.That(combat.Guarding, Is.True,
                    $"R={_keyboard[PlayerInputReader.GuardKey].isPressed} current={Keyboard.current == _keyboard} guard={motor.Input.GuardHeld} grounded={motor.IsGrounded}");
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey, Key.Space));
                yield return null;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey));
                yield return null;
                Assert.That(motor.IsGrounded && !motor.Dodging, Is.True);
                Assert.That(combat.TryIntercept(4, enemy.transform.position, out var through, out var perfect), Is.True);
                Assert.That(perfect, Is.True);
                Assert.That(through, Is.Zero);
                InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
                for (var i = 0; i < 12; i++) yield return null;
                yield break;
            }

            var durability = hero.Weapon.Durability;
            Health witness = null;
            if (trial == Trial.Cancel)
            {
                witness = StrikeTarget(motor);
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.West));
                yield return null;
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
                for (var i = 0; i < 4 && !combat.ClipRunning; i++) yield return null;
                Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack1));
                Assert.That(motor.Rooted(), Is.True);
            }

            var serial = combat.ClipSerial;
            var origin = body.position;
            var direction = trial == Trial.Retreat ? Vector3.back :
                trial == Trial.Free ? new Vector3(1f, 0f, 1f).normalized :
                trial == Trial.Cancel ? Vector3.left : Vector3.right;
            if (locked)
            {
                var stick = trial == Trial.Retreat ? Vector2.zero : new Vector2(direction.x, direction.z);
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.North) { leftStick = stick });
            }
            else InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.C, Key.D, Key.W));

            yield return null;
            InputSystem.QueueStateEvent(_pad, default(GamepadState));
            InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
            for (var i = 0; i < 4 && !motor.Dodging; i++) yield return null;
            Assert.That(motor.Dodging, Is.True,
                $"No dodge in {trial}. State={motor.Current} currentKeyboard={Keyboard.current == _keyboard} grounded={motor.IsGrounded}");
            Assert.That(hero.Health.IsInvulnerable, Is.True);
            Assert.That(Vector3.Dot(motor.DodgeDirection.normalized, direction), Is.GreaterThan(0.98f));
            var bones = rig.Direct.Skeleton;
            var left = bones.Bones[bones.IndexOf("LeftLeg")];
            var right = bones.Bones[bones.IndexOf("RightLeg")];
            var leftStart = left.localRotation;
            var rightStart = right.localRotation;
            var kneeTravel = 0f;
            var airborne = 0f;
            var peak = 0f;
            var worstFacing = 0f;
            var requested = false;
            while (!motor.IsGrounded && airborne < 0.65f)
            {
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
                Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);
                if (locked)
                {
                    Assert.That(motor.Targeting.Target, Is.SameAs(enemy));
                    var to = enemy.transform.position - body.position;
                    to.y = 0f;
                    worstFacing = Mathf.Max(worstFacing, Vector3.Angle(body.forward, to));
                }
                if (airborne > 0.06f)
                    Assert.That(combat.ClipRunning, Is.False, "A cut or buffered swing took over the airborne pose.");
                if (trial == Trial.FollowUp && !requested && airborne >= 0.19f && motor.Velocity.y < 0f)
                {
                    InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.West));
                    requested = true;
                }
                else if (requested) InputSystem.QueueStateEvent(_pad, default(GamepadState));

                var flex = Mathf.Max(Quaternion.Angle(leftStart, left.localRotation),
                    Quaternion.Angle(rightStart, right.localRotation));
                kneeTravel = Mathf.Max(kneeTravel, flex);
                peak = Mathf.Max(peak, body.position.y - origin.y);
                airborne += Time.deltaTime;
                yield return null;
            }

            Assert.That(motor.IsGrounded, Is.True);
            Assert.That(motor.Dodging, Is.False);
            var touchdown = body.position;
            for (var i = 0; i < 14; i++) yield return null;
            var travel = body.position - origin;
            travel.y = 0f;
            Debug.Log($"Dodge {trial} distance={travel.magnitude:F3} m, airborne={airborne:F3} s, rise={peak:F3} m, knee={kneeTravel:F1}°, yaw error={worstFacing:F1}°");
            Assert.That(airborne, Is.InRange(0.20f, 0.43f));
            Assert.That(kneeTravel, Is.GreaterThan(5f), "The final skinned legs never flexed.");
            Assert.That(peak, Is.InRange(0.06f, 0.48f));
            Assert.That(Vector3.Dot(travel, direction), Is.InRange(1.65f, 2.45f));
            Assert.That(Vector3.Angle(travel, direction), Is.LessThan(10f));
            Assert.That(Vector3.Distance(body.position, touchdown), Is.LessThan(0.35f), "Residual slide after landing.");
            Assert.That(worstFacing, Is.LessThan(25f));
            Assert.That(hero.Health.IsInvulnerable, Is.False);

            if (trial == Trial.FollowUp)
            {
                Assert.That(requested, Is.True);
                Assert.That(combat.ClipSerial, Is.EqualTo(serial + 1));
                Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack1));
                Assert.That(rig.Direct.Current, Is.SameAs(rig.BasicAttack1));
            }
            else if (trial == Trial.Cancel)
            {
                var until = Time.time + rig.BasicAttack1.Duration + 0.1f;
                while (Time.time < until) yield return null;
                Assert.That(combat.ClipSerial, Is.EqualTo(serial));
                Assert.That(witness.Current, Is.EqualTo(witness.Max), "A cancelled strike still dealt damage.");
                Assert.That(hero.Weapon.Durability, Is.EqualTo(durability));

                // Positive control against the same target after recovery.
                InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.West));
                yield return null;
                InputSystem.QueueStateEvent(_pad, default(GamepadState));
                until = Time.time + rig.BasicAttack1.Duration + 0.2f;
                while (witness.Current == witness.Max && Time.time < until) yield return null;
                Assert.That(witness.Current, Is.LessThan(witness.Max));
                Assert.That(hero.Weapon.Durability, Is.LessThan(durability));
            }
            else if (trial == Trial.Free)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                yield return null;
                InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
                yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
                Assert.That(motor.Dodging, Is.False);
                Assert.That(motor.Velocity.y, Is.GreaterThan(6f));
            }
        }
    }
}
