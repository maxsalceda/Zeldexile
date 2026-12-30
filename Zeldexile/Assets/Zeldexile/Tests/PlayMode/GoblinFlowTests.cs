using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Gameplay;

namespace Zeldexile.Tests
{
    /// <summary>The first creature of the game, from the first look to the dust and back.</summary>
    public sealed class GoblinFlowTests
    {
        private GameObject _root;
        private Health _prey;
        private EnemyBrain _brain;
        private GoblinActor _actor;

        private IEnumerator Stage(float distance)
        {
            _root = new GameObject("Goblin stage");
            // Far from anything another test may have left behind.
            _root.transform.position = new Vector3(900f, 200f, 900f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(_root.transform, false);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            floor.transform.localPosition = Vector3.down * 0.5f;
            var prey = new GameObject("Prey");
            prey.transform.SetParent(_root.transform, false);
            prey.transform.localPosition = Vector3.forward * distance;
            _prey = prey.AddComponent<Health>();
            _prey.SetMax(500f, true);
            Physics.SyncTransforms();
            _brain = GoblinCamp.Spawn(_root.transform, _root.transform.position + Vector3.up * 0.02f, 0f, prey.transform, EnemyTier.Red);
            _actor = _brain.GetComponent<GoblinActor>();
            Assert.That(_actor, Is.Not.Null, "The goblin model is missing from Resources.");
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.Destroy(_root);
        }

        [UnityTest]
        public IEnumerator NoticesChargesAndStrikes()
        {
            yield return Stage(6f);
            var foot = Bone("pe_E");
            float low = float.MaxValue, high = float.MinValue, swingAt = -1f;
            bool taunted = false, ran = false, swung = false;
            var start = _prey.Current;
            var limit = Time.time + 8f;
            while (_prey.Current >= start && Time.time < limit)
            {
                taunted |= _actor.Current == GoblinActor.Motion.Notice;
                if (_actor.Current == GoblinActor.Motion.Run)
                {
                    ran = true;
                    var z = _brain.transform.InverseTransformPoint(foot.position).z;
                    low = Mathf.Min(low, z);
                    high = Mathf.Max(high, z);
                }

                if (_brain.IsWindingUp && swingAt < 0f) swingAt = Time.time;
                swung |= _actor.Current == GoblinActor.Motion.AttackHigh;
                yield return null;
            }

            Assert.That(taunted, Is.True, "It shows that it saw the target.");
            Assert.That(ran, Is.True);
            Assert.That(high - low, Is.GreaterThan(0.25f), "The clip moves the legs.");
            Assert.That(swung, Is.True);
            Assert.That(_prey.Current, Is.LessThan(start));
            Assert.That(Time.time - swingAt, Is.InRange(0.5f, 0.8f), "The blow lands with the clip's contact.");
        }

        [UnityTest]
        public IEnumerator FallsTurnsToDustAndReturns()
        {
            yield return Stage(40f);
            var head = Bone("cabeca");
            var standing = head.position.y - _root.transform.position.y;
            Assert.That(standing, Is.InRange(0.8f, 1.5f));
            _brain.Health.TakeDamage(999f, Element.None);
            yield return new WaitForSeconds(1.9f);
            Assert.That(_actor.Current, Is.EqualTo(GoblinActor.Motion.Death));
            Assert.That(head.position.y - _root.transform.position.y, Is.LessThan(standing * 0.55f), "The body lies on the ground.");
            yield return new WaitForSeconds(2.2f);
            Assert.That(_actor.IsDust, Is.True);
            Assert.That(head.gameObject.activeInHierarchy, Is.False);
            _brain.Revive();
            yield return new WaitForSeconds(0.3f);
            Assert.That(head.gameObject.activeInHierarchy, Is.True);
            Assert.That(_brain.Health.Current, Is.EqualTo(_brain.Health.Max));
            Assert.That(head.position.y - _root.transform.position.y, Is.GreaterThan(standing * 0.8f));
        }

        [UnityTest]
        public IEnumerator TheWhiteArcherKeepsAwayAndItsArrowLands()
        {
            yield return Stage(10f);
            Object.Destroy(_brain.gameObject);
            yield return null;
            // Something for the arrow to meet: the prey of the other tests has no body.
            var body = _prey.gameObject.AddComponent<CapsuleCollider>();
            body.height = 1.8f;
            body.center = Vector3.up * 0.9f;
            // On the hero's own layer (Ignore Raycast): the arrow must not skip it like the camera does.
            _prey.gameObject.layer = 2;
            _brain = GoblinCamp.Spawn(_root.transform, _root.transform.position + Vector3.up * 0.02f, 0f, _prey.transform, EnemyTier.Red, 1, WeaponClass.Bow);
            _actor = _brain.GetComponent<GoblinActor>();
            Assert.That(_brain.IsArcher, Is.True);
            Assert.That(_brain.DisplayName, Is.EqualTo("Goblin arqueiro"));
            var arrows = 0;
            _brain.Loosed += () => arrows++;
            var drew = false;
            var before = _prey.Current;
            var limit = Time.time + 8f;
            while (_prey.Current >= before && Time.time < limit)
            {
                drew |= _actor.Current == GoblinActor.Motion.Bow;
                yield return null;
            }

            Assert.That(drew, Is.True, "It draws before it shoots.");
            Assert.That(arrows, Is.GreaterThan(0));
            Assert.That(_prey.Current, Is.LessThan(before), "The arrow lands.");
            Assert.That(Gap(), Is.GreaterThan(5f), "It did not come close to strike.");

            // Chased, it runs.
            _prey.transform.position = _brain.transform.position + Vector3.forward * 1.5f;
            yield return new WaitForSeconds(3.5f);
            Assert.That(Gap(), Is.GreaterThan(2.5f));
        }

        [UnityTest]
        public IEnumerator ACampAttacksTogetherButOnlyTwoPress()
        {
            yield return Stage(9f);
            var camp = new System.Collections.Generic.List<EnemyBrain> { _brain };
            for (var i = 1; i < 5; i++)
                camp.Add(GoblinCamp.Spawn(_root.transform, _root.transform.position + new Vector3((i - 2.5f) * 3f, 0.02f, -8f), 180f, _prey.transform, EnemyTier.Red));
            foreach (var goblin in camp) goblin.Group = 77;
            var most = 0;
            var until = Time.time + 7f;
            while (Time.time < until)
            {
                var pressing = 0;
                foreach (var goblin in camp) if (goblin.IsWindingUp) pressing++;
                most = Mathf.Max(most, pressing);
                yield return null;
            }

            foreach (var goblin in camp) Assert.That(goblin.IsAware, Is.True, "One saw it, all know.");
            Assert.That(most, Is.InRange(1, 3), "The others wait their turn.");
        }

        [UnityTest]
        public IEnumerator AttributesOfTheGearReachTheHero()
        {
            _root = new GameObject("Hero of the gear test");
            var health = _root.AddComponent<Health>();
            var hero = _root.AddComponent<Zeldexile.Player.PlayerCharacter>();
            yield return null;
            hero.Health = health;
            hero.Recalculate(true);
            var life = health.Max;
            var mana = hero.Mana.Max;
            var hat = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Head)
            {
                Traits = new ItemTraits(ItemRarity.Rare, "do Jatobá", new[] { new StatModifier(StatId.LifeBonus, 9f), new StatModifier(StatId.ManaBonus, 5f), new StatModifier(StatId.DefenseBonus, 2f) })
            };
            var bare = hero.Worn(ArmorSlot.Head);
            var bareMana = bare != null && bare.Inherent.Stat == StatId.ManaBonus ? bare.Inherent.Value : 0f;
            hero.GiveArmor(hat, true);
            Assert.That(health.Max, Is.EqualTo(life + 9f));
            Assert.That(hero.Mana.Max, Is.EqualTo(mana - bareMana + hat.Inherent.Value + 5f));
            hero.TakeOff(ArmorSlot.Head);
            Assert.That(health.Max, Is.EqualTo(life));

            var blade = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1)) { Traits = new ItemTraits(ItemRarity.Magic, "", new[] { new StatModifier(StatId.CriticalChance, 5f), new StatModifier(StatId.LifeOnKill, 2f) }) };
            hero.GiveWeapon(blade, true);
            Assert.That(hero.Stats.Get(StatId.CriticalChance), Is.EqualTo(blade.Inherent.Value + 5f));
            hero.Unequip(GearKind.Weapon);
            Assert.That(hero.Stats.Get(StatId.CriticalChance), Is.Zero);
        }

        private float Gap()
        {
            var gap = _prey.transform.position - _brain.transform.position;
            gap.y = 0f;
            return gap.magnitude;
        }

        private Transform Bone(string name)
        {
            foreach (var t in _actor.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            Assert.Fail("Missing bone " + name);
            return null;
        }
    }
}
