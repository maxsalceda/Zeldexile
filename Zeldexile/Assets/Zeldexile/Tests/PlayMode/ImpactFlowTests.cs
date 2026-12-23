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
    public sealed class ImpactFlowTests
    {
        private Keyboard _keyboard, _previousKeyboard;
        private Gamepad _pad, _previousPad;

#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        [SetUp]
        public void SetUp()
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
        }

        [TearDown]
        public void TearDown()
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

        private enum Strike { Arrow, Blade, Block, Partial, Parry }

        [UnityTest] public IEnumerator ArrowFromLeftLeansRight() => Run(Strike.Arrow);
        [UnityTest] public IEnumerator BladeFromRightLeansLeft() => Run(Strike.Blade);
        [UnityTest] public IEnumerator ShieldAbsorbsWholeStrike() => Run(Strike.Block);
        [UnityTest] public IEnumerator ShieldLeaksOnlyExcessBeforeArmor() => Run(Strike.Partial);
        [UnityTest] public IEnumerator PerfectGuardStunsWithoutWear() => Run(Strike.Parry);

        private IEnumerator Run(Strike kind) =>
            HeroRunway.Run(0f, false, (motor, rig) => Receive(motor, rig, kind), maxFrames: 4096);

        private static EnemyBrain Sentinel(PlayerMotor motor, Vector3 offset, WeaponInstance blade)
        {
            var go = new GameObject("Impact test sentinel");
            go.transform.SetParent(motor.transform.parent, false);
            go.transform.SetPositionAndRotation(motor.transform.position + offset, Quaternion.LookRotation(-offset));
            var controller = go.AddComponent<CharacterController>();
            controller.radius = 0.4f;
            controller.height = 1.6f;
            controller.center = Vector3.up * 0.8f;
            var enemy = go.AddComponent<EnemyBrain>();
            enemy.Setup(EnemyFamily.Sentinel, EnemyTier.Red, blade);
            enemy.Target = motor.transform;
            return enemy;
        }

        private IEnumerator Receive(PlayerMotor motor, CharacterRig rig, Strike kind)
        {
            PlayerInputReader.ScriptedMove = null;
            var body = motor.transform;
            var hero = motor.Character;
            hero.TakeUpArms();
            // These strikes measure the guard and the armor; the energy shield would take them first.
            hero.Health.Ward.SetMax(0f, false);
            var combat = motor.GetComponent<PlayerCombat>();
            var guarding = kind == Strike.Parry || kind == Strike.Block || kind == Strike.Partial;
            var arrow = kind == Strike.Arrow;
            var parry = kind == Strike.Parry;
            // Also exercise the conversion of a world impulse to the posed skeleton.
            if (arrow) body.rotation = Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < 40; i++) yield return null;
            Assert.That(motor.IsGrounded, Is.True);
            if (guarding)
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey));
                var cutoff = Time.unscaledTime + 0.65f;
                while (!combat.Guarding && Time.unscaledTime < cutoff) yield return null;
                Assert.That(combat.Guarding, Is.True);
            }

            var health = hero.Health;
            var hp = health.Current;
            var shield = hero.Shield;
            var durability = shield.Durability;
            var blade = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded,
                kind == Strike.Partial ? 2 : 1));
            var attack = blade.Attack;
            int hits = 0, parries = 0;
            health.Damaged += (_, amount, element) => hits++;
            combat.Acted += action => { if (action == ActionKind.Parry) parries++; };
            var origin = body.position;
            var axis = body.right;
            var skeleton = rig.Direct.Skeleton;
            var head = skeleton.Bones[skeleton.IndexOf("Head")];
            var hips = skeleton.Bones[skeleton.Hips];
            float Lateral() => Vector3.Dot(axis, head.position - hips.position);
            var rest = Lateral();
            var limit = Time.time + 2f;
            if (arrow)
            {
                var stats = new SkillStats
                {
                    Shape = SkillShape.Projectile, Element = Element.None, Damage = attack,
                    Speed = 45f, Range = 10f, Radius = 0.5f, Force = 1f
                };
                var shot = Projectile.Launch(stats, origin + Vector3.up - axis * 2.5f, axis, null);
                shot.transform.SetParent(body.parent, true);
                while (hits == 0 && Time.time < limit)
                {
                    rest = Lateral();
                    yield return null;
                }
            }
            else
            {
                var enemy = Sentinel(motor, (guarding ? body.forward : axis) * 1.5f, blade);
                while (!enemy.IsWindingUp && Time.time < limit) yield return null;
                Assert.That(enemy.IsWindingUp, Is.True);
                var pressed = false;
                while (enemy.IsWindingUp && Time.time < limit)
                {
                    if (parry && !pressed && enemy.WindupRemaining <= 0.12f)
                    {
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey, Key.Space));
                        pressed = true;
                    }
                    else if (pressed && _keyboard.spaceKey.isPressed)
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey));
                    rest = Lateral();
                    yield return null;
                }
                Assert.That(enemy.IsWindingUp, Is.False);
                Assert.That(enemy.IsStunned, Is.EqualTo(parry));
                Assert.That(blade.Durability, Is.EqualTo(blade.MaxDurability - (parry ? 0f : 1f)));
                enemy.Target = null;
            }

            var through = !guarding ? attack : parry ? 0 : Mathf.Max(0, attack - shield.Guard);
            var damage = through == 0 ? 0 : DamageRules.Taken(through, hero.Defense);
            var wear = !guarding || parry ? 0 : through == 0 ? 1 : 2;
            Assert.That(damage > 0, Is.EqualTo(kind != Strike.Block && !parry));
            Assert.That(hits, Is.EqualTo(damage > 0 ? 1 : 0));
            Assert.That(health.Current, Is.EqualTo(hp - damage));
            Assert.That(shield.Durability, Is.EqualTo(durability - wear));
            Assert.That(parries, Is.EqualTo(parry ? 1 : 0));
            Assert.That(motor.IsGrounded && !motor.Dodging, Is.True);

            // Measure the final pose relative to the pelvis, so shifting the
            // capsule or translating the entire rig cannot fake a reaction.
            var contact = Time.time;
            var peak = 0f;
            do
            {
                var x = Lateral() - rest;
                if (Time.time - contact < 0.30f && Mathf.Abs(x) > Mathf.Abs(peak)) peak = x;
                Assert.That(motor.IsGrounded, Is.True);
                yield return null;
            } while (Time.time - contact < 0.8f);

            InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
            var residual = Lateral() - rest;
            Debug.Log($"Impact {kind}: HP lost={damage}, wear={wear}, lateral={peak:F4}m, residual={residual:F4}m");
            if (!guarding)
            {
                Assert.That(arrow ? peak : -peak, Is.InRange(0.010f, 0.28f), "Wrong or missing lateral response.");
                Assert.That(Mathf.Abs(residual), Is.LessThan(0.018f), "Upper body stayed tilted.");
            }
            Assert.That(Vector3.Distance(origin, body.position), Is.LessThan(0.02f));
            Assert.That(health.Current, Is.EqualTo(hp - damage));
            Assert.That(shield.Durability, Is.EqualTo(durability - wear));
            yield return null;
        }

        [UnityTest] public IEnumerator HitDuringGamepadSwingDoesNotRestartTheClip() =>
            HeroRunway.Run(0f, false, Swing, maxFrames: 480);

        private IEnumerator Swing(PlayerMotor motor, CharacterRig rig)
        {
            PlayerInputReader.ScriptedMove = null;
            var combat = motor.GetComponent<PlayerCombat>();
            var hero = motor.Character;
            hero.TakeUpArms();
            var weapon = hero.Weapon;
            var durability = weapon.Durability;
            for (int i = 0; i < 24; i++) yield return null;
            var target = new GameObject("Sword witness");
            target.transform.SetParent(motor.transform.parent, false);
            target.transform.localPosition = new Vector3(0f, 1f, 1.2f);
            target.AddComponent<BoxCollider>().isTrigger = true;
            var witness = target.AddComponent<Health>();
            witness.SetMax(100f, true);
            var strikes = 0;
            witness.Damaged += (_, amount, element) => strikes++;
            InputSystem.QueueStateEvent(_pad, new GamepadState(GamepadButton.West));
            yield return null;
            InputSystem.QueueStateEvent(_pad, default(GamepadState));
            var limit = Time.time + 3f;
            while (combat.CurrentClip != PlayerCombat.ClipAction.Attack1 && Time.time < limit) yield return null;
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Attack1));
            Assert.That(strikes, Is.Zero);
            var serial = combat.ClipSerial;
            var hp = hero.Health.Current;
            hero.Health.Ward.SetMax(0f, false);
            hero.Health.TakeDamage(3, Element.None, true, Vector3.left);
            var end = Time.time + rig.BasicAttack1.Duration + 0.2f;
            while (Time.time < end) yield return null;
            var expected = Mathf.Max(1, rig.BasicAttack1.Strikes.Count);
            Assert.That(hero.Health.Current, Is.EqualTo(hp - 3f));
            Assert.That(strikes, Is.EqualTo(expected));
            Assert.That(weapon.Durability, Is.EqualTo(durability - expected));
            Assert.That(combat.ClipSerial, Is.EqualTo(serial));
            Assert.That(combat.ClipRunning, Is.False);
            Assert.That(motor.Rooted(), Is.False);
        }

        [UnityTest] public IEnumerator WalkThroughDamageAndIgnoreHitsDuringGrace() =>
            HeroRunway.Run(0f, false, Walk);

        private IEnumerator Walk(PlayerMotor motor, CharacterRig rig)
        {
            PlayerInputReader.ScriptedMove = null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W, Key.V));
            for (int i = 0; i < 40; i++) yield return null;
            var body = motor.transform;
            var start = body.position;
            var pace = motor.Velocity.z;
            Assert.That(pace, Is.InRange(1.4f, 1.8f));
            var health = motor.Character.Health;
            var hp = health.Current;
            health.Ward.SetMax(0f, false);
            health.AddTemporary(2f);
            health.MakeInvulnerable(0.18f);
            int hits = 0;
            health.Damaged += (_, amount, element) => hits++;
            health.TakeDamage(50, Element.Ice, true, body.right);
            Assert.That(health.Current, Is.EqualTo(hp));
            Assert.That(health.IsFrozen, Is.False);
            Assert.That(health.Temporary, Is.EqualTo(2f));
            Assert.That(hits, Is.Zero);

            var before = start;
            var landed = false;
            var end = Time.time + 1.1f;
            while (Time.time < end)
            {
                if (!landed && !health.IsInvulnerable)
                {
                    health.TakeDamage(5, Element.None, true, -body.right);
                    landed = true;
                }
                yield return null;
                var p = body.position;
                Assert.That(motor.IsGrounded, Is.True);
                Assert.That(p.z - before.z, Is.EqualTo(pace * Time.deltaTime).Within(0.005f));
                Assert.That(p.x, Is.EqualTo(start.x).Within(0.005f));
                Assert.That(p.y, Is.EqualTo(start.y).Within(0.01f));
                before = p;
            }
            InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
            Assert.That(hits, Is.EqualTo(1));
            Assert.That(health.Temporary, Is.Zero);
            Assert.That(health.Current, Is.EqualTo(hp - 3f));
            Assert.That(body.position.z - start.z, Is.GreaterThan(1.5f));
        }
    }
}
