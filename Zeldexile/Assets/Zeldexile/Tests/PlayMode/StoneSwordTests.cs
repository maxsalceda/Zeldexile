using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>The sword the Mapinguari guards: death to whoever pulls at it while he lives, and one sword only once he is dead.</summary>
    public sealed class StoneSwordTests
    {
        private RegionWorld _world;
        private StoneSword _sword;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            yield return null;
            for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            _world = RegionWorld.Current;
            _sword = StoneSword.Current;
            Assert.That(_sword, Is.Not.Null, "No sword on the mesa.");
            yield return null;
        }

        private IEnumerator Pull()
        {
            _world.Motor.StandAt(_sword.transform.position + Vector3.up * 0.05f, _sword.transform.eulerAngles.y);
            for (var t = 0f; t < 0.4f; t += Time.deltaTime) yield return null;
            Assert.That(Interactable.Nearest(_world.Motor.transform.position), Is.SameAs(_sword));
            _sword.Interact(_world.Player);
            for (var t = 0f; t < 7f && _sword.Busy; t += Time.deltaTime) yield return null;
            Assert.That(_sword.Busy, Is.False, "He is still held.");
            Assert.That(_world.Motor.Input.Led, Is.Null, "His hands were not given back.");
        }

        private int Swords => _world.Player.Gear.Items(GearKind.Weapon).Count(w => w.Traits?.Unique?.Id == SwordInStone.Id);

        [UnityTest]
        public IEnumerator WhileTheGuardianLivesItKillsAnyoneAndOnlyAfterHimItComesOut()
        {
            var hero = _world.Player;
            var deaths = 0;
            hero.Health.Died += _ => deaths++;
            Assert.That(_sword.Guarded);
            Assert.That(_sword.GetComponentInChildren<LootBeam>(), Is.Null, "It gives itself away.");

            hero.Health.SetMax(99999f, true);
            hero.Health.Defense = 9999;
            hero.Health.AddTemporary(400f);
            hero.Health.MakeInvulnerable(60f);
            yield return Pull();
            Assert.That(deaths, Is.EqualTo(1), "The ray has to end him, whatever he has.");
            Assert.That((_sword.Drawn, _sword.Blade != null, Swords), Is.EqualTo((false, true, 0)));

            _sword.Guardian.Health.TakeDamage(9999999f, Element.None, true);
            Assert.That(_sword.Guarded, Is.False);
            yield return Pull();
            Assert.That(deaths, Is.EqualTo(1));
            Assert.That((_sword.Drawn, _sword.Blade == null, Swords), Is.EqualTo((true, true, 1)));
            Assert.That(_world.Journey.Collect().drawn, Is.EqualTo(new[] { SwordInStone.Id }));

            // The Blood Moon brings him back, and never the sword.
            _sword.Guardian.Revive();
            yield return null;
            Assert.That(_sword.Blade, Is.Null);
            Assert.That(Interactable.Nearest(_sword.transform.position), Is.Not.SameAs(_sword));
        }

        [UnityTest]
        public IEnumerator WithNoRoomInTheBagItStaysInTheStone()
        {
            _sword.Guardian.Health.TakeDamage(9999999f, Element.None, true);
            var gear = _world.Player.Gear;
            while (gear.TryAdd(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1)))) { }
            yield return Pull();
            Assert.That((_sword.Drawn, _sword.Blade != null, Swords), Is.EqualTo((false, true, 0)));
        }
    }
}
