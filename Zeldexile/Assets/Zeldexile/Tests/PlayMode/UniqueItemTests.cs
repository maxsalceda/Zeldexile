using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>The rule of each unique item, and of those that wait for a model (Docs/Lore.md, section 12), in the hands of the hero and against a creature.</summary>
    public sealed class UniqueItemTests
    {
        private Keyboard _keyboard, _previous;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _routing;
        private InputSettings.BackgroundBehavior _background;
#endif

        [UnityTest] public IEnumerator SwordOfFireBurns() => Run((hero, combat, enemy) =>
        {
            Arm(hero, WeaponClass.OneHanded, (StatId.BurningBlows, 1f));
            combat.ResolveSwing(hero.Weapon, 1f, false);
            Assert.That(enemy.Health.IsBurning, Is.True);
        });

        [UnityTest] public IEnumerator HungryBladeGivesLifeAndTakesTheFlask() => Run((hero, combat, enemy) =>
        {
            Arm(hero, WeaponClass.TwoHanded, (StatId.LifeOnHit, 3f), (StatId.FlaskLifePercent, -60f));
            hero.Health.TakeDamage(20f, Element.None, true);
            var life = hero.Health.Current;
            combat.ResolveSwing(hero.Weapon, 1f, false);
            Assert.That(hero.Health.Current, Is.EqualTo(life + 3f));
            Assert.That(hero.Stats.Multiplier(StatId.FlaskLifePercent), Is.EqualTo(0.4f).Within(0.001f));
        });

        [UnityTest] public IEnumerator BareHandsOfBesouroHitHard() => Run((hero, combat, enemy) =>
        {
            hero.Unequip(GearKind.Weapon);
            hero.Unequip(GearKind.Shield);
            combat.ResolveSwing(null, 1f, false); // the first blow finds it unaware, and hits harder
            enemy.Health.HealFully();
            combat.ResolveSwing(null, 1f, false);
            var plain = enemy.Health.Max - enemy.Health.Current;
            enemy.Health.HealFully();
            Take(hero, "punhos_de_besouro");
            combat.ResolveSwing(null, 1f, false);
            Assert.That(enemy.Health.Max - enemy.Health.Current, Is.GreaterThan(plain + 10f));
            Assert.That(hero.AttackPercent(true), Is.EqualTo(hero.AttackPercent(false) - 30f));
        });

        [UnityTest] public IEnumerator ThreeSistersFlyForOneArrow() => Run((hero, combat, enemy) =>
        {
            Arm(hero, WeaponClass.Bow, (StatId.ExtraArrows, 2f));
            var arrows = hero.Arrows;
            var before = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            combat.Shoot();
            var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Except(before).ToArray();
            Assert.That((shot.Length, hero.Arrows), Is.EqualTo((3, arrows - 1)));
            foreach (var one in shot) UnityEngine.Object.Destroy(one.gameObject);
        });

        [UnityTest] public IEnumerator ShellGivesTheBlowBack() => Run((hero, combat, enemy) =>
        {
            Arm(hero, WeaponClass.Shield, (StatId.BlockReturn, 60f));
        }, (hero, combat, enemy) =>
        {
            Assert.That(combat.Guarding, Is.True);
            var life = enemy.Health.Current;
            Assert.That(combat.TryIntercept(10, enemy.transform.position, out var through, out var perfect), Is.True);
            Assert.That((through, perfect), Is.EqualTo((0, false)));
            Assert.That(life - enemy.Health.Current, Is.EqualTo(6f));
        });

        [UnityTest] public IEnumerator ClothesChangeTheirRules() => Run((hero, combat, enemy) =>
        {
            foreach (var id in new[] { "gibao_do_misterioso", "perneira_da_mula", "rastro_do_curupira" }) Take(hero, id);
            Assert.That(hero.Health.Fireproof, Is.True);
            Assert.That(hero.Health.Loudness, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(hero.Stats.CostFactor(StatId.SprintCostReduction), Is.EqualTo(0.4f).Within(0.001f));
            var calm = hero.AttackPercent(true);
            hero.Health.TakeDamage(Mathf.Floor(hero.Health.Max * 0.5f), Element.None, true);
            Assert.That(hero.AttackPercent(true), Is.EqualTo(calm + 30f).Within(2f));
            Assert.That(hero.UniquesFound.Count, Is.EqualTo(3));
        });

        private static void Take(PlayerCharacter hero, string id)
        {
            hero.GiveArmor(Uniques.Find(id).Forge().Armor, true);
        }

        private static void Arm(PlayerCharacter hero, WeaponClass cls, params (StatId stat, float value)[] rule)
        {
            var weapon = new WeaponInstance(WeaponCatalog.ForTier(cls, 3)) { Traits = new ItemTraits(ItemRarity.Rare, "", rule.Select(r => new StatModifier(r.stat, r.value))) };
            Assert.That(hero.GiveWeapon(weapon, true), Is.True);
        }

        private IEnumerator Run(Action<PlayerCharacter, PlayerCombat, EnemyBrain> act, Action<PlayerCharacter, PlayerCombat, EnemyBrain> guarding = null)
        {
#if UNITY_EDITOR
            var settings = InputSystem.settings;
            _routing = settings.editorInputBehaviorInPlayMode;
            _background = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _previous = Keyboard.current;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            return HeroRunway.Run(0f, false, (motor, rig) => Drive(motor, act, guarding), maxFrames: 4096);
        }

        private IEnumerator Drive(PlayerMotor motor, Action<PlayerCharacter, PlayerCombat, EnemyBrain> act, Action<PlayerCharacter, PlayerCombat, EnemyBrain> guarding)
        {
            PlayerInputReader.ScriptedMove = null;
            var combat = motor.GetComponent<PlayerCombat>();
            var go = new GameObject("Passive opponent");
            go.transform.SetParent(motor.transform.parent, false);
            go.transform.position = motor.transform.position + motor.transform.forward * 1.2f + Vector3.up * 0.1f;
            var capsule = go.AddComponent<CharacterController>();
            capsule.radius = 0.4f;
            capsule.height = 1.6f;
            capsule.center = Vector3.up * 0.8f;
            var enemy = go.AddComponent<EnemyBrain>();
            enemy.Setup(EnemyFamily.Brute, EnemyTier.Silver, null);
            for (var i = 0; i < 24; i++) yield return null;
            act(motor.Character, combat, enemy);
            if (guarding == null) yield break;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(PlayerInputReader.GuardKey));
            var start = Time.unscaledTime;
            while (!combat.Guarding && Time.unscaledTime - start < 0.6f) yield return null;
            guarding(motor.Character, combat, enemy);
            InputSystem.QueueStateEvent(_keyboard, default(KeyboardState));
            for (var i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void CleanUp()
        {
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_previous != null && _previous.added) _previous.MakeCurrent();
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _routing;
            InputSystem.settings.backgroundBehavior = _background;
#endif
        }
    }
}
