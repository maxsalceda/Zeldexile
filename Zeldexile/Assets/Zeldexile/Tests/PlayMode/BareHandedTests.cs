using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// Fighting with nothing in the hand, on the island: punch, punch, kick; the heavy attack is the kick; no kick leaves the
    /// air; and a blow already on its way dies when the hand takes up a weapon.
    /// </summary>
    public sealed class BareHandedTests
    {
        private PrototypeWorld _world;
        private PlayerCombat _combat;
        private CharacterAnimator _animator;
        private PlayerMotor _motor;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("Prototype");
            yield return null;
            _world = Object.FindAnyObjectByType<PrototypeWorld>();
            Assert.That(_world, Is.Not.Null);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            _combat = _world.Player.GetComponent<PlayerCombat>();
            _animator = _world.Player.GetComponent<CharacterAnimator>();
            _motor = _world.Player.GetComponent<PlayerMotor>();
            yield return new WaitForSeconds(1f);
            Assert.That(_world.Player.Weapon, Is.Null, "o herói começa de mãos vazias");
            Assert.That(_motor.IsGrounded, Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PlayerInputReader.ScriptedMove = null;
            PlayerInputReader.ScriptedAttackPress = PlayerInputReader.ScriptedHeavyPress = PlayerInputReader.ScriptedJump = false;
            var ours = new[]
            {
                "Zeldexile", "Mundo", "Jogador", "Câmera", "HUD", "Efeitos", "Loot", "Sol", "Corrente de ar",
                "Plataforma de gelo", "Projétil", "Arco", "Atmosfera", "Game feel", "Grama densa", "Clima", "Raio"
            };
            foreach (var go in Object.FindObjectsByType<GameObject>())
                if (go != null && go.transform.parent == null &&
                    (ours.Contains(go.name) || go.name.StartsWith("Arma:") || go.name.StartsWith("Material:")))
                    Object.Destroy(go);
            yield return null;
        }

        private IEnumerator Blow(bool heavy = false)
        {
            for (var t = 0f; _animator.ActionPlaying && t < 3f; t += Time.deltaTime) yield return null;
            // Pressed again until it goes: the next blow is taken a moment after the last one ends.
            for (var t = 0f; !_animator.ActionPlaying && t < 0.5f; t += Time.deltaTime)
            {
                if (heavy) PlayerInputReader.ScriptedHeavyPress = true;
                else PlayerInputReader.ScriptedAttackPress = true;
                yield return null;
            }

            PlayerInputReader.ScriptedHeavyPress = PlayerInputReader.ScriptedAttackPress = false;
            Assert.That(_animator.ActionPlaying, Is.True, "o golpe não saiu");
        }

        /// <summary>Something to hit, right in front of him.</summary>
        private Health Dummy()
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Alvo de treino";
            ball.GetComponent<Collider>().isTrigger = true;
            ball.transform.position = _motor.transform.position + _motor.transform.forward * 1.1f + Vector3.up;
            ball.transform.localScale = Vector3.one * 0.5f;
            var health = ball.AddComponent<Health>();
            health.SetMax(50f, true);
            Physics.SyncTransforms();
            return health;
        }

        [UnityTest]
        public IEnumerator Combo_IsTwoPunchesAndAKick_AndEachOneLands()
        {
            var dummy = Dummy();
            foreach (var expected in new[] { ActionKind.Punch, ActionKind.Punch, ActionKind.Kick })
            {
                yield return Blow();
                Assert.That(_animator.CurrentAction, Is.EqualTo(expected));
                Assert.That(_combat.PendingHits, Is.EqualTo(1));
                var before = dummy.Current;
                if (expected == ActionKind.Kick) break;
                for (var t = 0f; _combat.PendingHits > 0 && t < 2f; t += Time.deltaTime) yield return null;
                Assert.That(dummy.Current, Is.LessThan(before), "o soco não acertou");
            }

            Assert.That(_combat.Kicking, Is.True);
            var whole = dummy.Current;
            var stood = _motor.transform.position;
            PlayerInputReader.ScriptedMove = Vector2.up;
            yield return new WaitForSeconds(0.3f);
            var slid = Vector3.ProjectOnPlane(_motor.transform.position - stood, Vector3.up).magnitude;
            Assert.That(slid, Is.LessThan(0.25f), "o pé de apoio desliza no chute");
            for (var t = 0f; _combat.PendingHits > 0 && t < 2f; t += Time.deltaTime) yield return null;
            Assert.That(dummy.Current, Is.LessThan(whole), "o chute não acertou");
            Object.Destroy(dummy.gameObject);
        }

        [UnityTest]
        public IEnumerator Heavy_IsTheKick_AndOnlyFromTheGround()
        {
            yield return Blow(heavy: true);
            Assert.That(_animator.CurrentAction, Is.EqualTo(ActionKind.Kick));
            for (var t = 0f; _animator.ActionPlaying && t < 3f; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.3f);

            PlayerInputReader.ScriptedJump = true;
            for (var i = 0; i < 30 && _motor.IsGrounded; i++) yield return null;
            Assert.That(_motor.IsGrounded, Is.False, "o herói não saltou");
            PlayerInputReader.ScriptedHeavyPress = true;
            yield return null;
            yield return null;
            Assert.That(_combat.PendingHits, Is.Zero, "chutou no ar");
            Assert.That(_combat.Kicking, Is.False);
        }

        [UnityTest]
        public IEnumerator Blow_DiesWhenTheHandTakesUpAWeapon()
        {
            yield return Blow(heavy: true);
            Assert.That(_combat.PendingHits, Is.EqualTo(1));
            var dummy = Dummy();
            _world.Player.TakeUpArms();
            for (var t = 0f; _combat.PendingHits > 0 && t < 2f; t += Time.deltaTime) yield return null;
            Assert.That(_combat.PendingHits, Is.Zero);
            Assert.That(dummy.Current, Is.EqualTo(dummy.Max), "o chute acertou com a força da arma nova");
            Object.Destroy(dummy.gameObject);
        }
    }
}
