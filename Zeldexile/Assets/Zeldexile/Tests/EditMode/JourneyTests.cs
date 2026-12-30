using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>What a saved journey writes comes back the same, and what this version does not know does no harm.</summary>
    public sealed class JourneyTests
    {
        private static T Again<T>(T thing) => JsonUtility.FromJson<T>(JsonUtility.ToJson(thing));

        [Test]
        public void EveryWeaponComesBackAsWornAsItWas()
        {
            var dice = new System.Random(3);
            foreach (var definition in Enumerable.Range(0, 25).Select(i => WeaponCatalog.ForTier((WeaponClass)(i % 5), i / 5)).Append(WeaponCatalog.MacawStaff))
            {
                var weapon = new WeaponInstance(definition);
                ItemForge.Raise(weapon, ItemRarity.Rare, dice, 2);
                WeaponCatalog.RollModifier(weapon, dice, true);
                weapon.Worn(weapon.MaxDurability * 0.37f, 0f);
                var back = Again(SavedWeapon.Of(weapon)).Back();
                Assert.That(back, Is.Not.Null, definition.Id);
                Assert.That(back.Definition, Is.SameAs(weapon.Definition));
                Assert.That(back.Durability, Is.EqualTo(weapon.Durability).Within(0.001f), definition.Id);
                Assert.That(back.MaxDurability, Is.EqualTo(weapon.MaxDurability), definition.Id);
                Assert.That(back.Attack, Is.EqualTo(weapon.Attack), definition.Id);
                Assert.That(back.Name, Is.EqualTo(weapon.Name));
                Assert.That(back.ModifierText, Is.EqualTo(weapon.ModifierText));
                Assert.That(back.YellowModifier, Is.EqualTo(weapon.YellowModifier));
                Assert.That(back.Rarity, Is.EqualTo(weapon.Rarity));
                Assert.That(back.Traits?.Rolled.Select(r => (r.Stat, r.Value)), Is.EqualTo(weapon.Traits?.Rolled.Select(r => (r.Stat, r.Value))));
            }
        }

        [Test]
        public void EveryArmorAndDishComesBack()
        {
            var dice = new System.Random(5);
            foreach (var set in ArmorCatalog.All)
                foreach (var slot in Armor.Slots)
                {
                    var piece = new ArmorPiece(set, slot, 2);
                    if (!set.Has(slot))
                    {
                        Assert.That(Again(SavedArmor.Of(piece)).Back(), Is.Null, set.Id + slot + " is not in the game.");
                        continue;
                    }

                    ItemForge.Raise(piece, slot == ArmorSlot.Head ? ItemRarity.Magic : ItemRarity.Rare, dice, 1);
                    var back = Again(SavedArmor.Of(piece)).Back();
                    Assert.That((back.Set, back.Slot, back.Level, back.Defense, back.Name), Is.EqualTo((piece.Set, piece.Slot, piece.Level, piece.Defense, piece.Name)));
                }

            var plain = Again(SavedArmor.Of(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Body))).Back();
            Assert.That(plain.Traits, Is.Null, "plain clothes came back with attributes");

            var dish = Cooking.Cook(new[] { MaterialCatalog.Find("maca"), MaterialCatalog.Find("cogumelo") }, true);
            var plate = Again(SavedDish.Of(dish)).Back();
            Assert.That(plate.Describe(), Is.EqualTo(dish.Describe()));
            Assert.That((plate.Name, plate.Kind, plate.Critical), Is.EqualTo((dish.Name, dish.Kind, dish.Critical)));
        }

        [Test]
        public void UniqueItemsAndOldRaritiesComeBack()
        {
            foreach (var one in Uniques.All)
            {
                var item = one.Forge();
                var traits = item.Weapon != null ? Again(SavedWeapon.Of(item.Weapon)).Back().Traits
                    : item.Flask != null ? Again(SavedFlask.Of(item.Flask)).Back().Traits : Again(SavedArmor.Of(item.Armor)).Back().Traits;
                Assert.That(traits.Unique, Is.SameAs(one));
                Assert.That(traits.Rolled, Is.EqualTo(one.Gives));
            }

            // A unique weapon that left the game on 28/12/2026: the plain one of the same model stays.
            var gone = SavedWeapon.Of(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 3)));
            gone.traits = new SavedTraits { rarity = "Unique", unique = "lingua_do_boitata" };
            var left = Again(gone).Back();
            Assert.That((left.Rarity, left.Definition), Is.EqualTo((ItemRarity.Common, WeaponCatalog.ForTier(WeaponClass.OneHanded, 3))));

            // Written by the game before 22/12/2026.
            ItemTraits Old(string rarity, params string[] stats)
            {
                var saved = new SavedTraits { rarity = rarity, epithet = rarity == "Common" ? "" : "da Onça" };
                foreach (var stat in stats) saved.rolled.Add(new SavedStat { stat = stat, value = 5f });
                return Again(saved).Back();
            }

            Assert.That(Old("Common", "LifeBonus").Rarity, Is.EqualTo(ItemRarity.Magic), "one modifier is no longer common");
            Assert.That(Old("Enchanted", "AttackPercent", "ManaBonus").Rarity, Is.EqualTo(ItemRarity.Magic));
            Assert.That(Old("Rare", "AttackPercent", "ManaBonus", "LifeOnKill").Rarity, Is.EqualTo(ItemRarity.Rare));
            var legendary = Old("Legendary", "AttackPercent", "ManaBonus", "LifeOnKill", "CriticalChance");
            Assert.That((legendary.Rarity, legendary.Rolled.Count, legendary.Epithet), Is.EqualTo((ItemRarity.Rare, 4, "da Onça")));

            // Written before 28/12/2026, in the time of the runes: their damage counts as attack.
            var ardent = Old("Magic", "RuneDamagePercent", "CriticalChance");
            Assert.That((ardent.Rarity, ardent.Rolled.Count, ardent.Of(StatId.AttackPercent)), Is.EqualTo((ItemRarity.Magic, 2, 5f)));
            var both = Old("Rare", "RuneDamagePercent", "AttackPercent", "ManaBonus", "CriticalChance");
            Assert.That((both.Rarity, both.Rolled.Count, both.Of(StatId.AttackPercent)), Is.EqualTo((ItemRarity.Rare, 3, 10f)));
        }

        [Test]
        public void ThingsThisVersionDoesNotKnowAreLeftOut()
        {
            Assert.That(new SavedWeapon { id = "espada_do_futuro" }.Back(), Is.Null);
            Assert.That(new SavedWeapon().Back(), Is.Null);
            Assert.That(new SavedArmor { set = "nada", slot = "Head" }.Back(), Is.Null);
            Assert.That(new SavedArmor { set = ArmorCatalog.OldClothes.Id, slot = "Tail" }.Back(), Is.Null);
            Assert.That(new SavedDish { name = "Sopa", kind = "Sopa" }.Back(), Is.Null);
            // A number is not a name: it would mean something else after the list changes.
            Assert.That(Saved.TryName("2", out StatId _), Is.False);
            Assert.That(Saved.TryName("", out FoodEffect _), Is.False);

            var log = new QuestLog(_ => 0);
            var saved = new SavedQuests();
            saved.accepted.Add("missao_que_saiu_do_jogo");
            saved.accepted.Add(QuestCatalog.All[0].Id);
            log.Restore(saved);
            Assert.That(log.Started.Select(q => q.Id), Is.EqualTo(new[] { QuestCatalog.All[0].Id }));
        }

        [Test]
        public void QuestsComeBackInSilence()
        {
            var bag = new Dictionary<string, int>();
            var log = new QuestLog(id => bag.TryGetValue(id, out var n) ? n : 0);
            foreach (var quest in QuestCatalog.All) log.Accept(quest);
            log.Defeated(QuestCatalog.Goblin);
            log.Witnessed(QuestCatalog.Bell);
            log.FoundBell();
            log.FoundBell();
            var ready = QuestCatalog.All.First(q => log.StateOf(q) == QuestState.Ready);
            log.Finish(ready);

            var other = new QuestLog(id => bag.TryGetValue(id, out var n) ? n : 0);
            var said = 0;
            other.Moved += (_, __) => said++;
            other.Restore(Again(log.Save()));
            Assert.That(said, Is.Zero, "opening a journey announced quests again");
            foreach (var quest in QuestCatalog.All)
            {
                Assert.That(other.StateOf(quest), Is.EqualTo(log.StateOf(quest)), quest.Id);
                Assert.That(other.Progress(quest), Is.EqualTo(log.Progress(quest)), quest.Id);
            }
            Assert.That(other.Witnessed(QuestCatalog.Bell), Is.False, "the same sight counted twice");
        }

        [Test]
        public void TheWorldStaysAsHardAsItWas()
        {
            var world = new WorldLevel();
            for (var i = 0; i < 14; i++) world.RegisterKill(EnemyFamily.Goblin);
            for (var i = 0; i < 5; i++) world.RegisterKill(EnemyFamily.Bugio);
            var other = new WorldLevel();
            other.RegisterKill(EnemyFamily.Slime);
            other.Restore(world.Save());
            Assert.That(other.Points, Is.EqualTo(world.Points));
            Assert.That(other.Kills(EnemyFamily.Goblin), Is.EqualTo(world.Kills(EnemyFamily.Goblin)));
            Assert.That(other.Kills(EnemyFamily.Slime), Is.Zero);
            Assert.That(other.Promote(EnemyTier.Red), Is.EqualTo(world.Promote(EnemyTier.Red)));
        }

        [Test]
        public void TheForecastIsKept()
        {
            var slots = new[] { WeatherKind.Rain, WeatherKind.Storm, WeatherKind.Cloudy };
            var table = WeatherTable.Temperate(new System.Random(1));
            const double now = 77.3;
            table.Restore(now, slots);
            Assert.That(table.At(now), Is.EqualTo(WeatherKind.Rain));
            Assert.That(table.At(now + WeatherTable.HoursPerSlot), Is.EqualTo(WeatherKind.Storm));
            Assert.That(table.At(now + 2 * WeatherTable.HoursPerSlot), Is.EqualTo(WeatherKind.Cloudy));
        }

        [Test]
        public void ThePouchNeverShrinksBelowItsStart()
        {
            var gear = new GearInventory();
            var start = gear.Slots(GearKind.Weapon);
            gear.TryAdd(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 0)));
            gear.Reset(GearKind.Weapon, 0);
            Assert.That(gear.Slots(GearKind.Weapon), Is.EqualTo(start));
            Assert.That(gear.Items(GearKind.Weapon), Is.Empty);
            gear.Reset(GearKind.Weapon, 9999);
            Assert.That(gear.Slots(GearKind.Weapon), Is.LessThan(100));
        }

        [Test]
        public void TheTitleSaysWhereItStopped()
        {
            var journey = new JourneyData { playedSeconds = 2 * 3600 + 5 * 60 + 9 };
            journey.sky.totalHours = 2 * 24 + 14.5;
            Assert.That(journey.Moment, Is.EqualTo("Dia 3, 14:30"));
            Assert.That(journey.Played, Is.EqualTo("2 h 05 min"));
            journey.playedSeconds = 130;
            Assert.That(journey.Played, Is.EqualTo("2 min"));
        }
    }
}
