using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>Two hands and five pieces of clothing: what fits beside what, what goes back to the bag, and the second weapon at work.</summary>
    public sealed class InventoryFlowTests
    {
        private GameObject _root;
        private PlayerCharacter _hero;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Herói em teste");
            _root.AddComponent<Health>();
            _hero = _root.AddComponent<PlayerCharacter>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private WeaponInstance Give(WeaponClass cls, int tier = 1)
        {
            var weapon = new WeaponInstance(WeaponCatalog.ForTier(cls, tier));
            Assert.That(_hero.GiveWeapon(weapon, silent: true), Is.True, "The pouch is full.");
            return weapon;
        }

        private void Bare()
        {
            _hero.Unequip(_hero.OffHand);
            _hero.Unequip(_hero.Weapon);
            Assert.That(_hero.Weapon == null && _hero.OffHand == null, Is.True);
        }

        [Test]
        public void TwoWeaponsOnlyWhenBothAreOneHanded()
        {
            WeaponInstance sword = Give(WeaponClass.OneHanded, 2), club = Give(WeaponClass.OneHanded), great = Give(WeaponClass.TwoHanded), spear = Give(WeaponClass.Spear);
            Bare();
            _hero.Equip(sword);
            _hero.Equip(club, true);
            Assert.That((_hero.Weapon, _hero.SecondWeapon, _hero.Shield), Is.EqualTo((sword, club, (WeaponInstance)null)));
            Assert.That(_hero.BothHandsTaken, Is.False);

            foreach (var heavy in new[] { great, spear })
            {
                _hero.Equip(heavy);
                Assert.That(_hero.Weapon, Is.SameAs(heavy));
                Assert.That(_hero.OffHand, Is.Null, "Nothing stays beside a weapon that takes both hands.");
                Assert.That(_hero.BothHandsTaken, Is.True);
                Assert.That(_hero.Gear.Contains(club), Is.True, "It goes back to the bag, not away.");

                // Asked for in the left hand it still takes both.
                _hero.Equip(sword);
                _hero.Equip(club, true);
                _hero.Equip(heavy, true);
                Assert.That((_hero.Weapon, _hero.OffHand), Is.EqualTo((heavy, (WeaponInstance)null)));
                _hero.Equip(sword);
                _hero.Equip(club, true);
            }
        }

        [Test]
        public void AShieldTakesTheSecondHand()
        {
            WeaponInstance sword = Give(WeaponClass.OneHanded, 2), club = Give(WeaponClass.OneHanded), great = Give(WeaponClass.TwoHanded), shield = Give(WeaponClass.Shield);
            Bare();
            _hero.Equip(sword);
            _hero.Equip(club, true);
            _hero.Equip(shield);
            Assert.That((_hero.Weapon, _hero.Shield, _hero.SecondWeapon), Is.EqualTo((sword, shield, (WeaponInstance)null)));
            _hero.Equip(great);
            Assert.That((_hero.Weapon, _hero.Shield), Is.EqualTo((great, (WeaponInstance)null)));
            _hero.Equip(shield);
            Assert.That((_hero.Weapon, _hero.Shield), Is.EqualTo(((WeaponInstance)null, shield)), "The last thing asked for stays.");
        }

        [Test]
        public void TheHandsTradeAndTheSecondTakesOver()
        {
            WeaponInstance sword = Give(WeaponClass.OneHanded, 2), club = Give(WeaponClass.OneHanded);
            Bare();
            _hero.Equip(sword);
            _hero.Equip(club, true);
            _hero.Equip(sword, true);
            Assert.That((_hero.Weapon, _hero.SecondWeapon), Is.EqualTo((club, sword)));
            _hero.Equip(sword);
            Assert.That((_hero.Weapon, _hero.SecondWeapon), Is.EqualTo((sword, club)));
            _hero.Unequip(sword);
            Assert.That((_hero.Weapon, _hero.SecondWeapon), Is.EqualTo((club, (WeaponInstance)null)), "A lone weapon is held in the right hand.");
        }

        [Test]
        public void GlovesAndBootsAreWornAndCount()
        {
            foreach (var slot in Armor.Slots) _hero.TakeOff(slot);
            var bare = _hero.Defense;
            var sum = 0;
            foreach (var slot in Armor.Slots)
            {
                var piece = new ArmorPiece(ArmorCatalog.Cold, slot);
                _hero.GiveArmor(piece);
                _hero.Wear(piece);
                Assert.That(_hero.Worn(slot), Is.SameAs(piece));
                Assert.That(piece.Defense, Is.GreaterThan(0), slot + " protects nothing.");
                sum += piece.Defense;
            }

            Assert.That(_hero.Defense - bare, Is.EqualTo(sum));
            _hero.TakeOff(ArmorSlot.Feet);
            Assert.That(_hero.Worn(ArmorSlot.Feet), Is.Null);
            Assert.That(_hero.Wardrobe.Count(p => p.Set == ArmorCatalog.Cold && p.Slot == ArmorSlot.Feet), Is.EqualTo(1));
        }

        [Test]
        public void TheJourneyKeepsBothHands()
        {
            WeaponInstance sword = Give(WeaponClass.OneHanded, 2), club = Give(WeaponClass.OneHanded);
            var boots = new ArmorPiece(ArmorCatalog.Cold, ArmorSlot.Feet);
            _hero.Equip(sword);
            _hero.Equip(club, true);
            _hero.GiveArmor(boots, wear: true);
            var saved = new SavedHero();
            _hero.Save(saved);
            var text = JsonUtility.ToJson(saved);

            Bare();
            _hero.TakeOff(ArmorSlot.Feet);
            _hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            Assert.That((_hero.Weapon.Definition, _hero.SecondWeapon?.Definition), Is.EqualTo((sword.Definition, club.Definition)));
            Assert.That(_hero.Worn(ArmorSlot.Feet)?.Name, Is.EqualTo(boots.Name));

            // A journey written before the second hand existed: no such field, and maybe a shield beside a greatsword.
            Bare();
            WeaponInstance great = Give(WeaponClass.TwoHanded), shield = Give(WeaponClass.Shield);
            saved = new SavedHero();
            _hero.Save(saved);
            saved.weapon = saved.weapons.FindIndex(w => w.id == great.Definition.Id);
            saved.shield = saved.weapons.FindIndex(w => w.id == shield.Definition.Id);
            text = JsonUtility.ToJson(saved).Replace("\"second\":-1,", "");
            Assert.That(text, Does.Not.Contain("\"second\""));
            _hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            Assert.That(_hero.Weapon.Definition, Is.EqualTo(great.Definition));
            Assert.That(_hero.OffHand, Is.Null);
            Assert.That(_hero.Gear.Items(GearKind.Shield).Any(s => s.Definition == shield.Definition), Is.True, "The shield was lost.");
        }

        [UnityTest] public IEnumerator TheSecondWeaponHangsAtTheRightAndHitsAtHalfStrength() => HeroRunway.Run(0f, false, Duel, 700);

        private static IEnumerator Duel(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var second = SecondBlade.Attach(motor.GetComponent<HeroPresenter>());
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(second.Blade, Is.Null, "Nothing hangs there without a second weapon.");
            WeaponInstance sword = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 3)), other = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 2));
            hero.GiveWeapon(sword, equip: true);
            hero.GiveWeapon(other);
            hero.Equip(other, true);
            for (var i = 0; i < 10; i++) yield return null;

            var body = motor.transform;
            Vector3 mine = body.InverseTransformPoint(second.Scabbard.position), first = body.InverseTransformPoint(motor.GetComponent<HeroPresenter>().Scabbard.transform.position);
            Assert.That(first.x, Is.LessThan(-0.05f), "The first scabbard hangs on the left.");
            Assert.That(mine.x, Is.EqualTo(-first.x).Within(0.05f));
            Assert.That(mine.y, Is.EqualTo(first.y).Within(0.05f));
            Assert.That(Vector3.Distance(second.Blade.position, second.Scabbard.position), Is.LessThan(0.002f));

            var post = new GameObject("Alvo") { layer = 0 };
            post.transform.SetParent(body.parent, true);
            post.transform.position = body.position + body.forward * 1.1f;
            post.AddComponent<CapsuleCollider>().center = Vector3.up;
            var health = post.AddComponent<Health>();
            health.SetMax(9000f, true);
            var blows = new List<float>();
            health.Damaged += (_, amount, _) => blows.Add(amount);
            Physics.SyncTransforms();

            // The first press draws, the next one strikes.
            PlayerInputReader.ScriptedAttackPress = true;
            for (var i = 0; i < 150 && second.Reach < 1f; i++) yield return null;
            Assert.That(second.Reach, Is.EqualTo(1f), "The second weapon never reached the hand.");
            yield return null;
            var fist = rig.WristL.TransformPoint(rig.HoldL.Value.position);
            Assert.That(Vector3.Distance(second.Blade.position, fist), Is.LessThan(0.005f), "It is not in the left fist.");
            for (var i = 0; i < 90; i++) yield return null;
            blows.Clear();
            PlayerInputReader.ScriptedAttackPress = true;
            var inside = 0;
            for (var i = 0; i < 90; i++)
            {
                yield return null;
                Vector3 a = second.Blade.position + second.Blade.forward * 0.12f, b = second.Blade.position + second.Blade.forward * 0.85f;
                if (Mathf.Min(Air(a, b, rig.KneeL.position, rig.AnkleL.position), Air(a, b, rig.LegL.position, rig.KneeL.position)) < 0.055f) inside++;
            }

            Assert.That(inside, Is.LessThan(6), "The left blade goes through the left leg.");
            Assert.That(blows.Count, Is.GreaterThanOrEqualTo(2).And.Matches<int>(n => n % 2 == 0), "Each cut lands twice: " + string.Join(", ", blows));
            Assert.That(sword.Durability, Is.LessThan(sword.MaxDurability));
            Assert.That(other.Durability, Is.LessThan(other.MaxDurability), "The second weapon wears too.");

            hero.Unequip(other);
            yield return null;
            Assert.That(second.Blade, Is.Null);
            Assert.That(second.Scabbard, Is.Null);
        }

        /// <summary>The least distance between two lines, sampled along the first.</summary>
        private static float Air(Vector3 a, Vector3 b, Vector3 from, Vector3 to)
        {
            var least = float.MaxValue;
            for (var i = 0; i <= 30; i++)
            {
                var p = Vector3.Lerp(a, b, i / 30f);
                var t = Mathf.Clamp01(Vector3.Dot(p - from, to - from) / (to - from).sqrMagnitude);
                least = Mathf.Min(least, Vector3.Distance(p, Vector3.Lerp(from, to, t)));
            }

            return least;
        }
    }
}
