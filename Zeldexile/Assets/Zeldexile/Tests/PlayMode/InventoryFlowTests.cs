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

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(3840, 2160)]
        [TestCase(3440, 1440)]
        [TestCase(1024, 768)]
        [TestCase(1280, 1024)]
        public void ThePlateLeavesHalfOfTheScreenToTheGame(int width, int height)
        {
            var plate = UI.GameHud.GearPlate(width, height);
            Assert.That(plate.x, Is.GreaterThanOrEqualTo(width * 0.5f), "Half of the screen is the game's.");
            Assert.That(plate.xMax, Is.LessThanOrEqualTo(width));
            Assert.That(plate.y >= 0f && plate.yMax <= height, Is.True);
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
                var piece = new ArmorPiece(ArmorCatalog.Cowhand, slot);
                _hero.GiveArmor(piece);
                _hero.Wear(piece);
                Assert.That(_hero.Worn(slot), Is.SameAs(piece));
                Assert.That(piece.Defense, Is.GreaterThan(0), slot + " protects nothing.");
                sum += piece.Defense;
            }

            Assert.That(_hero.Defense - bare, Is.EqualTo(sum));
            _hero.TakeOff(ArmorSlot.Feet);
            Assert.That(_hero.Worn(ArmorSlot.Feet), Is.Null);
            Assert.That(_hero.Wardrobe.Count(p => p.Set == ArmorCatalog.Cowhand && p.Slot == ArmorSlot.Feet), Is.EqualTo(1));
        }

        private int Cell(object item)
        {
            var cells = _hero.BagCells;
            for (var i = 0; i < cells.Count; i++) if (ReferenceEquals(cells[i], item)) return i;
            return -1;
        }

        [Test]
        public void ThingsStayInTheCellWhereTheyWereLeft()
        {
            MaterialDefinition fruit = MaterialCatalog.Find("maca"), wood = MaterialCatalog.Find("lenha"), flint = MaterialCatalog.Find("pederneira");
            int woodAt = Cell(wood), flintAt = Cell(flint), hole = Cell(fruit);
            Assert.That(_hero.MoveInBag(fruit, 40), Is.True);
            Assert.That((Cell(fruit), Cell(wood), Cell(flint)), Is.EqualTo((40, woodAt, flintAt)), "Only the one moved moves.");

            // More of what is there joins its pile; something new takes the first hole.
            _hero.AddMaterial(fruit, 2);
            Assert.That(Cell(fruit), Is.EqualTo(40));
            var hat = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Head);
            _hero.GiveArmor(hat);
            Assert.That(Cell(hat), Is.EqualTo(hole));

            Assert.That(_hero.MoveInBag(hat, 40), Is.True);
            Assert.That((Cell(hat), Cell(fruit)), Is.EqualTo((40, hole)), "They trade places.");

            // What an item replaces takes its cell; one that leaves only opens a hole.
            _hero.Wear(hat);
            Assert.That(Cell(hat), Is.EqualTo(-1));
            var other = new ArmorPiece(ArmorCatalog.Jacaranda, ArmorSlot.Head);
            _hero.GiveArmor(other);
            _hero.MoveInBag(other, 33);
            _hero.Wear(other);
            Assert.That(Cell(hat), Is.EqualTo(33));
            _hero.DiscardMaterial(fruit, _hero.Count(fruit));
            Assert.That((Cell(wood), Cell(flint), Cell(hat)), Is.EqualTo((woodAt, flintAt, 33)));
        }

        [Test]
        public void TheBagHoldsFiftyThings()
        {
            int Filled() => _hero.BagCells.Count(cell => cell != null);
            ArmorPiece hat = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Head), worn = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Head);
            _hero.GiveArmor(worn, wear: true);
            while (Filled() < 49) Assert.That(_hero.GiveArmor(new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Feet)), Is.True);
            Assert.That(_hero.GiveArmor(hat), Is.True, "The fiftieth fits.");

            var pear = MaterialCatalog.All.First(m => _hero.Count(m) == 0);
            Assert.That(_hero.GiveArmor(new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Feet)), Is.False);
            Assert.That(_hero.GiveFlask(new FlaskItem(FlaskCatalog.Life)), Is.False);
            Assert.That(_hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.TwoHanded, 1)), equip: false), Is.EqualTo(_hero.Weapon != null));
            Assert.That(_hero.AddMaterial(pear, 1), Is.False);
            Assert.That(_hero.AddMaterial(MaterialCatalog.Find("maca"), 1), Is.True, "One more on a pile takes no cell.");
            _hero.TakeOff(ArmorSlot.Head);
            Assert.That(_hero.Head, Is.SameAs(worn), "There is no cell to put it in.");
            _hero.Wear(hat);
            Assert.That((_hero.Head, Filled()), Is.EqualTo((hat, 50)), "Trading places needs no room.");
            Assert.That(_hero.DiscardArmor(hat), Is.True, "What is worn can be let go of with the bag full.");
            Assert.That(_hero.MoveInBag(worn, 50), Is.False);
        }

        [Test]
        public void TheArrowsAreInTheBag()
        {
            int Quiver() => Cell(ArrowPile.One);
            Assert.That(Quiver(), Is.GreaterThanOrEqualTo(0));
            _hero.MoveInBag(ArrowPile.One, 30);
            var saved = new SavedHero();
            _hero.Save(saved);
            while (_hero.SpendArrow()) { }
            Assert.That(Quiver(), Is.EqualTo(-1));
            _hero.Restore(JsonUtility.FromJson<SavedHero>(JsonUtility.ToJson(saved)));
            Assert.That((_hero.Arrows, Quiver()), Is.EqualTo((saved.arrows, 30)));
        }

        [Test]
        public void TheJourneyKeepsTheCells()
        {
            MaterialDefinition fruit = MaterialCatalog.Find("maca"), wood = MaterialCatalog.Find("lenha");
            var hat = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Head);
            var flask = new FlaskItem(FlaskCatalog.Life);
            var club = Give(WeaponClass.OneHanded);
            _hero.Unequip(club);
            _hero.GiveArmor(hat);
            _hero.GiveFlask(flask, silent: true);
            _hero.MoveInBag(club, 20);
            _hero.MoveInBag(hat, 31);
            _hero.MoveInBag(flask, 42);
            _hero.MoveInBag(fruit, 47);
            var before = _hero.BagCells.Select(c => c?.GetType()).ToArray();
            var saved = new SavedHero();
            _hero.Save(saved);
            var text = JsonUtility.ToJson(saved);
            _hero.MoveInBag(fruit, 3);
            _hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            Assert.That(_hero.BagCells.Select(c => c?.GetType()).ToArray(), Is.EqualTo(before));
            Assert.That(Cell(fruit), Is.EqualTo(47));

            // A journey from before the cells were kept: everything there, in a row.
            foreach (var list in new[] { "weaponCells", "wardrobeCells", "flaskCells", "materialCells" })
                text = System.Text.RegularExpressions.Regex.Replace(text, "\"" + list + "\":\\[[^\\]]*\\],", "");
            Assert.That(text, Does.Not.Contain("Cells"));
            _hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            Assert.That(_hero.BagCells, Has.No.Null);
            Assert.That(_hero.BagCells.Count, Is.EqualTo(before.Count(t => t != null)));
            Assert.That(Cell(wood), Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void TheJourneyKeepsBothHands()
        {
            WeaponInstance sword = Give(WeaponClass.OneHanded, 2), club = Give(WeaponClass.OneHanded);
            var boots = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Feet);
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

        private static ArmorPiece Jumpsuit() => new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Legs, 1);
        private (ArmorPiece, ArmorPiece) Dressed => (_hero.Body, _hero.Legs);
        private ArmorPiece[] AllClothes => _hero.Wardrobe.Concat(Armor.Slots.Select(_hero.Worn)).Where(p => p != null).ToArray();

        [Test]
        public void AJumpsuitTakesTheChestAndClosesTheLegs()
        {
            ArmorPiece shirt = _hero.Body, trousers = _hero.Legs, suit = Jumpsuit(), coat = new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body);
            _hero.GiveArmor(suit);
            _hero.GiveArmor(coat);
            _hero.MoveInBag(suit, 25);
            var all = AllClothes;
            var bare = _hero.Defense - shirt.Defense - trousers.Defense;
            Assert.That(_hero.ReplacedBy(suit), Is.EquivalentTo(new[] { shirt, trousers }));

            _hero.Wear(suit);
            Assert.That(Dressed, Is.EqualTo((suit, (ArmorPiece)null)));
            Assert.That(_hero.LegsTaken, Is.True);
            Assert.That(_hero.Defense, Is.EqualTo(bare + suit.Defense), "Once, not twice.");
            Assert.That(Cell(shirt), Is.EqualTo(25), "The shirt takes the cell the jumpsuit left.");
            Assert.That(Cell(trousers), Is.GreaterThanOrEqualTo(0));
            _hero.Wear(suit);
            Assert.That(AllClothes, Is.EquivalentTo(all));

            // The last thing asked for stays, as with the weapons.
            _hero.Wear(trousers);
            Assert.That(Dressed, Is.EqualTo(((ArmorPiece)null, trousers)));
            Assert.That(_hero.LegsTaken, Is.False);
            _hero.Wear(suit);
            foreach (var top in new[] { shirt, coat })
            {
                _hero.Wear(top);
                Assert.That(Dressed, Is.EqualTo((top, (ArmorPiece)null)));
                Assert.That(Cell(suit), Is.GreaterThanOrEqualTo(0));
                _hero.Wear(suit);
                Assert.That(Dressed, Is.EqualTo((suit, (ArmorPiece)null)), "Never with the coat.");
            }

            _hero.TakeOff(ArmorSlot.Legs);
            Assert.That(_hero.Body, Is.SameAs(suit), "There is nothing in the closed place to take off.");
            _hero.TakeOff(ArmorSlot.Body);
            Assert.That(Dressed, Is.EqualTo(((ArmorPiece)null, (ArmorPiece)null)));
            Assert.That(AllClothes, Is.EquivalentTo(all), "Nothing lost, nothing twice.");
        }

        [Test]
        public void FoundClothesNeverTakeAJumpsuitOff()
        {
            ArmorPiece suit = Jumpsuit(), trousers = new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Legs);
            Assert.That(_hero.HasPlaceFor(suit), Is.False);
            _hero.TakeOff(ArmorSlot.Body);
            Assert.That(_hero.HasPlaceFor(suit), Is.False, "The trousers are still on.");
            _hero.TakeOff(ArmorSlot.Legs);
            Assert.That(_hero.HasPlaceFor(suit), Is.True);
            _hero.GiveArmor(suit, wear: true);
            Assert.That(_hero.HasPlaceFor(trousers), Is.False);
            Assert.That(_hero.HasPlaceFor(new ArmorPiece(ArmorCatalog.Cowhand, ArmorSlot.Feet)), Is.True);
        }

        /// <summary>Every pouch at its limit and clothes until the bag takes no more.</summary>
        private void Fill()
        {
            foreach (var cls in new[] { WeaponClass.OneHanded, WeaponClass.Bow, WeaponClass.Shield })
                while (_hero.GiveWeapon(new WeaponInstance(WeaponCatalog.ForTier(cls, 1)), silent: true)) { }
            for (var i = 0; i < 70; i++) _hero.GiveArmor(new ArmorPiece(ArmorCatalog.Cowhand, Armor.Slots[i % 5]));
        }

        [Test]
        public void AFullBagLosesNothing()
        {
            var suit = Jumpsuit();
            Assert.That(_hero.GiveArmor(suit), Is.True);
            Fill();
            Assert.That(_hero.HasRoom(), Is.False);
            var all = AllClothes;
            ArmorPiece shirt = _hero.Body, trousers = _hero.Legs;
            // The jumpsuit sends two pieces back and frees one cell: without another one, everything stays as it is.
            _hero.Wear(suit);
            Assert.That((_hero.Body, _hero.Legs), Is.EqualTo((shirt, trousers)));
            Assert.That(AllClothes, Is.EquivalentTo(all));
            _hero.DiscardArmor(_hero.Wardrobe.Last());
            all = AllClothes;
            for (var i = 0; i < 3; i++)
            {
                _hero.Wear(suit);
                Assert.That(Cell(shirt) >= 0 && Cell(trousers) >= 0, Is.True);
                Assert.That(AllClothes, Is.EquivalentTo(all));
                _hero.Wear(shirt);
                _hero.Wear(trousers);
                Assert.That(AllClothes, Is.EquivalentTo(all));
            }
        }

        [TestCase(true, false)]
        [TestCase(true, true)]
        [TestCase(false, true)]
        public void AnOldJourneyOpensWithTheJumpsuitOnTheChest(bool shirted, bool full)
        {
            if (full) Fill();
            // Written the old way: the jumpsuit after the shirt or coat, in the place of the trousers.
            var saved = new SavedHero();
            _hero.Save(saved);
            var coat = new ArmorPiece(ArmorCatalog.BlueMacaw, ArmorSlot.Body, 3);
            ItemForge.Raise(coat, ItemRarity.Rare, new System.Random(4), 2);
            saved.worn.Clear();
            if (shirted) saved.worn.Add(SavedArmor.Of(coat));
            saved.worn.Add(SavedArmor.Of(Jumpsuit()));
            var stored = saved.wardrobe.Count;
            var cells = saved.wardrobeCells.ToArray();
            _hero.Restore(JsonUtility.FromJson<SavedHero>(JsonUtility.ToJson(saved)));

            Assert.That((_hero.Body?.IsJumpsuit, _hero.Body?.Level, _hero.Legs), Is.EqualTo(((bool?)true, (int?)1, (ArmorPiece)null)));
            Assert.That(_hero.Wardrobe.Count, Is.EqualTo(stored + (shirted ? 1 : 0)));
            for (var i = 0; i < stored; i++) Assert.That(Cell(_hero.Wardrobe[i]), Is.EqualTo(cells[i]), "What was in the bag stays where it was.");
            if (shirted)
            {
                var back = _hero.Wardrobe[stored];
                Assert.That((back.Name, back.Level, back.Traits.Rolled.Count), Is.EqualTo((coat.Name, 3, coat.Traits.Rolled.Count)));
                Assert.That(Cell(back), Is.GreaterThanOrEqualTo(0));
            }

            // And once more, now as it is written today.
            var again = new SavedHero();
            _hero.Save(again);
            Assert.That(again.worn.Single().slot, Is.EqualTo("Legs"), "The id in the file is the same as ever.");
            _hero.Restore(JsonUtility.FromJson<SavedHero>(JsonUtility.ToJson(again)));
            Assert.That(_hero.Body.IsJumpsuit && _hero.Legs == null, Is.True);
            Assert.That(_hero.Wardrobe.Count, Is.EqualTo(again.wardrobe.Count));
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
