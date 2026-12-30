using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    public sealed class ReactionTests
    {
        [Test]
        public void FireIgnitesGrass()
        {
            var r = ElementalReactions.React(SurfaceKind.Grass, Element.Fire);
            Assert.That(r.Ignites, Is.True);
            Assert.That(r.NewSurface, Is.EqualTo(SurfaceKind.BurningGrass));
        }

        [Test]
        public void IceOnWaterMakesPlatformAndLightningElectrifies()
        {
            Assert.That(ElementalReactions.React(SurfaceKind.Water, Element.Ice).CreatesIcePlatform, Is.True);
            Assert.That(ElementalReactions.React(SurfaceKind.Water, Element.Lightning).Electrifies, Is.True);
        }

        [Test]
        public void LightningConductsOnlyThroughMetal()
        {
            Assert.That(ElementalReactions.React(SurfaceKind.Metal, Element.Lightning).Conducts, Is.True);
            Assert.That(ElementalReactions.React(SurfaceKind.Stone, Element.Lightning).Conducts, Is.False);
        }

        [Test]
        public void IcePutsOutFireAndFireMeltsIce()
        {
            Assert.That(ElementalReactions.React(SurfaceKind.BurningGrass, Element.Ice).NewSurface, Is.EqualTo(SurfaceKind.Grass));
            Assert.That(ElementalReactions.React(SurfaceKind.Ice, Element.Fire).NewSurface, Is.EqualTo(SurfaceKind.Water));
        }
    }

    public sealed class HeartTests
    {
        [Test]
        public void StartsWithFortyPointsAndGrowsToOneHundredAndEight()
        {
            var life = new LifeModel();
            Assert.That(life.Max, Is.EqualTo(40));
            for (var i = 0; i < 40; i++) life.AddContainer();
            Assert.That(life.Containers, Is.EqualTo(LifeModel.MaxHearts));
            Assert.That(life.Max, Is.EqualTo(108));
        }

        [Test]
        public void TemporaryHeartsAreLostFirst()
        {
            var life = new LifeModel();
            life.AddTemporary(8);
            life.Damage(10);
            Assert.That(life.Temporary, Is.EqualTo(0));
            Assert.That(life.Current, Is.EqualTo(38));
            life.Heal(100);
            Assert.That(life.Current, Is.EqualTo(40));
        }
    }

    public sealed class StaminaTests
    {
        [Test]
        public void OneWheelIsAThousandUnitsAndVesselsAddAFifth()
        {
            var s = new StaminaModel();
            Assert.That(s.Max, Is.EqualTo(1000f));
            for (var i = 0; i < 20; i++) s.AddVessel();
            Assert.That(s.Vessels, Is.EqualTo(StaminaModel.MaxVessels));
            Assert.That(s.Wheels, Is.EqualTo(3f));
        }

        [Test]
        public void EmptyingStaminaExhaustsUntilFull()
        {
            var s = new StaminaModel { RegenDelay = 0f, RegenPerSecond = 300f };
            Assert.That(s.Drain(1500f), Is.False);
            Assert.That(s.Exhausted, Is.True);
            Assert.That(s.CanSpend, Is.False);

            s.Tick(1f);
            Assert.That(s.Exhausted, Is.True, "Still exhausted while refilling.");
            s.Tick(10f);
            Assert.That(s.Exhausted, Is.False);
            Assert.That(s.Current, Is.EqualTo(1000f));
        }

        [Test]
        public void RegenWaitsForDelayAndRefillsAWheelInAboutTwentySeconds()
        {
            var s = new StaminaModel { RegenDelay = 0.5f };
            s.Drain(900f);
            s.Tick(0.25f);
            Assert.That(s.Current, Is.EqualTo(100f));
            s.Tick(0.25f);
            s.Tick(3f);
            Assert.That(s.Current, Is.LessThan(1000f));
            s.Tick(15.5f);
            Assert.That(s.Current, Is.EqualTo(1000f));
        }

        [Test]
        public void TemporaryStaminaIsSpentFirstAndNeverRegenerates()
        {
            var s = new StaminaModel { RegenDelay = 0f };
            s.AddTemporary(500f);
            s.Drain(300f);
            Assert.That(s.Temporary, Is.EqualTo(200f));
            Assert.That(s.Current, Is.EqualTo(1000f));
            s.Tick(5f);
            Assert.That(s.Temporary, Is.EqualTo(200f));
        }
    }

    public sealed class WeaponTests
    {
        [Test]
        public void CurveGrowsByTierAndClassMultipliersApply()
        {
            var sword = WeaponCatalog.ForTier(WeaponClass.OneHanded, 2);
            var claymore = WeaponCatalog.ForTier(WeaponClass.TwoHanded, 2);
            var spear = WeaponCatalog.ForTier(WeaponClass.Spear, 2);
            Assert.That(sword.Attack, Is.EqualTo(18));
            Assert.That(claymore.Attack, Is.EqualTo(27));
            Assert.That(spear.Attack, Is.EqualTo(13));
            for (var tier = 1; tier <= 4; tier++)
                Assert.That(WeaponCatalog.ForTier(WeaponClass.OneHanded, tier).Attack,
                    Is.GreaterThan(WeaponCatalog.ForTier(WeaponClass.OneHanded, tier - 1).Attack));
        }

        [Test]
        public void EveryHitWearsTheWeaponAndTheLastHitDealsDouble()
        {
            var weapon = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 0)); // 4 attack, 8 durability
            HitResult last = default;
            for (var i = 0; i < 8; i++) last = weapon.Strike();
            Assert.That(weapon.IsBroken, Is.True);
            Assert.That(last.Broke, Is.True);
            Assert.That(last.Damage, Is.EqualTo(8));
            Assert.That(weapon.Strike().Damage, Is.EqualTo(0), "A broken weapon does nothing.");
        }

        [Test]
        public void ThrowingBreaksAndDamagedThrowsAreCritical()
        {
            var fresh = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            Assert.That(fresh.Throw().Damage, Is.EqualTo(10));
            Assert.That(fresh.IsBroken, Is.True);

            var worn = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            worn.Wear(worn.MaxDurability - 2);
            Assert.That(worn.BadlyDamaged, Is.True);
            Assert.That(worn.Throw().Damage, Is.EqualTo(20));
        }

        [Test]
        public void AnchorWeaponsRestInsteadOfBreaking()
        {
            var sword = new WeaponInstance(new WeaponDefinition("ancora", "Âncora", WeaponClass.OneHanded, 4, 28, 40, WeaponMaterial.Metal, anchor: true));
            for (var i = 0; i < 40; i++) sword.Strike();
            Assert.That(sword.IsBroken, Is.False);
            Assert.That(sword.IsResting, Is.True);
            sword.TickRecharge(WeaponInstance.AnchorRechargeSeconds);
            Assert.That(sword.IsUsable, Is.True);
            Assert.That(sword.Durability, Is.EqualTo(40f));
        }

        [Test]
        public void ShieldBlocksUpToItsGuardAndWears()
        {
            var shield = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Shield, 1)); // guard 20, durability 20
            Assert.That(shield.Block(12, out _), Is.EqualTo(0));
            Assert.That(shield.Durability, Is.EqualTo(19f));
            Assert.That(shield.Block(30, out _), Is.EqualTo(10));
            Assert.That(shield.Durability, Is.EqualTo(17f));
        }
    }

    public sealed class DamageRuleTests
    {
        [Test]
        public void DefenseSubtractsButNeverBelowAQuarterHeart()
        {
            Assert.That(DamageRules.Taken(36, 9), Is.EqualTo(27));
            Assert.That(DamageRules.Taken(20, 60), Is.EqualTo(1));
        }

        [Test]
        public void FallDamageCurve()
        {
            Assert.That(DamageRules.FallDamage(5f), Is.EqualTo(0));
            Assert.That(DamageRules.FallDamage(10f), Is.EqualTo(4));
            Assert.That(DamageRules.FallDamage(18f), Is.EqualTo(12));
            Assert.That(DamageRules.FallDamage(31f), Is.EqualTo(int.MaxValue));
        }
    }

    public sealed class InventoryTests
    {
        [Test]
        public void PouchesStartSmallAndFillUp()
        {
            var gear = new GearInventory();
            Assert.That(gear.Slots(GearKind.Weapon), Is.EqualTo(6));
            for (var i = 0; i < 6; i++) Assert.That(gear.TryAdd(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1))), Is.True);
            Assert.That(gear.TryAdd(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1))), Is.False);
            Assert.That(gear.TryAdd(new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1))), Is.True, "Bows have their own pouch.");
        }

        [Test]
        public void SeedCostsAddUpToOneHundredSeventy()
        {
            Assert.That(GearInventory.SumOfAllCosts(), Is.EqualTo(GearInventory.TotalSeedsForMax));
            var gear = new GearInventory();
            var seeds = 1000;
            while (gear.Upgrade(GearKind.Weapon, ref seeds)) { }
            Assert.That(gear.Slots(GearKind.Weapon), Is.EqualTo(16));
            Assert.That(seeds, Is.EqualTo(1000 - 79));
        }
    }

    public sealed class EnemyTests
    {
        [Test]
        public void HealthTriplesPerTierAndKillsHardenTheWorld()
        {
            Assert.That(EnemyStats.HealthOf(EnemyFamily.Grunt, EnemyTier.Red), Is.EqualTo(12));
            Assert.That(EnemyStats.HealthOf(EnemyFamily.Grunt, EnemyTier.Silver), Is.EqualTo(400));
            Assert.That(EnemyStats.HealthOf(EnemyFamily.Elite, EnemyTier.Red), Is.EqualTo(1500));

            var world = new WorldLevel();
            for (var i = 0; i < 50; i++) world.RegisterKill(EnemyFamily.Grunt);
            Assert.That(world.Points, Is.EqualTo(10), "Only the first ten kills of a family count.");
            for (var i = 0; i < 10; i++) world.RegisterKill(EnemyFamily.Elite);
            Assert.That(world.Points, Is.EqualTo(110));
            Assert.That(WorldLevel.TierFor(world.Points), Is.EqualTo(EnemyTier.Blue));
            Assert.That(world.Promote(EnemyTier.Black), Is.EqualTo(EnemyTier.Black), "Never demotes.");
        }

        [Test]
        public void GoblinIsTheGentleFirstCreature()
        {
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Goblin), Is.EqualTo("Goblin do Mato"));
            foreach (EnemyTier tier in System.Enum.GetValues(typeof(EnemyTier)))
            {
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Goblin, tier), Is.LessThanOrEqualTo(EnemyStats.HealthOf(EnemyFamily.Brute, tier)));
                if (tier > EnemyTier.Red)
                    Assert.That(EnemyStats.HealthOf(EnemyFamily.Goblin, tier), Is.GreaterThan(EnemyStats.HealthOf(EnemyFamily.Goblin, tier - 1)));
            }

            Assert.That(MaterialCatalog.Find("ourico_castanha"), Is.Not.Null);
            Assert.That(MaterialCatalog.Find("lasca_ferrugem"), Is.Not.Null);
        }

        [Test]
        public void BugioSitsBetweenTheGoblinAndTheBrute()
        {
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Bugio), Is.EqualTo("Bugio Ruivo"));
            foreach (EnemyTier tier in System.Enum.GetValues(typeof(EnemyTier)))
            {
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Bugio, tier), Is.GreaterThan(EnemyStats.HealthOf(EnemyFamily.Goblin, tier)));
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Bugio, tier), Is.LessThan(EnemyStats.HealthOf(EnemyFamily.Brute, tier)));
                Assert.That(EnemyStats.AttackOf(EnemyFamily.Bugio, tier), Is.GreaterThan(EnemyStats.AttackOf(EnemyFamily.Goblin, tier)));
            }

            Assert.That(MaterialCatalog.Find("pinha_araucaria"), Is.Not.Null);
            Assert.That(MaterialCatalog.Find("barba_de_velho"), Is.Not.Null);
            // The lookout band must be within a howl of the goblin camp of the woods.
            var camp = System.Linq.Enumerable.First(GoblinCampSites.Of("vale_inicial"), c => c.Id == "acampamento_do_bosque");
            var band = System.Linq.Enumerable.First(BugioSites.Of("vale_inicial"), b => b.Id == "vigias_do_acampamento");
            var du = camp.U - band.U;
            var dv = camp.V - band.V;
            Assert.That(System.Math.Sqrt(du * du + dv * dv), Is.LessThan(band.Howl - 3f));
        }

        [Test]
        public void GelecaIsTheWeakestCreatureAndLivesOnTheShoreByDay()
        {
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Slime), Is.EqualTo("Geleca do Aguapé"));
            foreach (EnemyTier tier in System.Enum.GetValues(typeof(EnemyTier)))
            {
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Slime, tier), Is.LessThan(EnemyStats.HealthOf(EnemyFamily.Goblin, tier)));
                Assert.That(EnemyStats.AttackOf(EnemyFamily.Slime, tier), Is.LessThan(EnemyStats.AttackOf(EnemyFamily.Goblin, tier)));
            }

            Assert.That(MaterialCatalog.Find("gota_de_geleca"), Is.Not.Null);
            Assert.That(MaterialCatalog.Find("flor_de_aguape"), Is.Not.Null);
            Assert.That(GelecaSites.IsOut(new GameClock(12.0)), Is.True);
            Assert.That(GelecaSites.IsOut(new GameClock(17.9)), Is.True);
            Assert.That(GelecaSites.IsOut(new GameClock(18.5)), Is.False);
            Assert.That(GelecaSites.IsOut(new GameClock(2.0)), Is.False);

            Assert.That(GelecaSites.IsShore(new Zeldexile.Domain.Regions.TerrainSample { LakeDistance = 3f, StreamDistance = 999f }), Is.True);
            Assert.That(GelecaSites.IsShore(new Zeldexile.Domain.Regions.TerrainSample { LakeDistance = 30f, StreamDistance = 2f }), Is.True);
            Assert.That(GelecaSites.IsShore(new Zeldexile.Domain.Regions.TerrainSample { LakeDistance = 30f, StreamDistance = 999f }), Is.False);
            Assert.That(GelecaSites.IsShore(new Zeldexile.Domain.Regions.TerrainSample { LakeDistance = -2f, StreamDistance = 999f, Water = Zeldexile.Domain.Regions.WaterKind.Lake }), Is.False);
            Assert.That(GelecaSites.IsShore(new Zeldexile.Domain.Regions.TerrainSample { LakeDistance = 3f, StreamDistance = 999f, Falls = 0.8f }), Is.False);
            Assert.That(GelecaSites.Of("vale_inicial").Count, Is.GreaterThanOrEqualTo(6));

            // It drinks five points of life, one a second.
            Assert.That(GelecaSites.DrainTotal, Is.EqualTo(5f));
            Assert.That(GelecaSites.DrainPerSecond, Is.EqualTo(1f));
            Assert.That(GelecaSites.MaxClinging, Is.EqualTo(2));
        }

        [Test]
        public void HitsToKillStayInTheIntendedRange()
        {
            // Phase-matched weapon vs the grunt of the same phase: 2 to 12 hits.
            var tiers = new[] { (1, EnemyTier.Red), (2, EnemyTier.Blue), (3, EnemyTier.Black), (4, EnemyTier.Silver) };
            foreach (var (weaponTier, enemyTier) in tiers)
            {
                var attack = WeaponCatalog.ForTier(WeaponClass.OneHanded, weaponTier).Attack;
                var hits = (int)System.Math.Ceiling(EnemyStats.HealthOf(EnemyFamily.Grunt, enemyTier) / (float)attack);
                Assert.That(hits, Is.InRange(2, 12), $"tier {weaponTier} vs {enemyTier}: {hits} hits");
            }
        }
    }

    public sealed class CookingTests
    {
        private static MaterialDefinition M(string id) => MaterialCatalog.Find(id);

        [Test]
        public void CookingDoublesHealingAndFiveIsTheLimit()
        {
            var dish = Cooking.Cook(new[] { M("maca"), M("maca") });
            Assert.That(dish.HealPoints, Is.EqualTo(8));
            Assert.That(Cooking.Cook(new[] { M("maca"), M("maca"), M("maca"), M("maca"), M("maca"), M("maca") }), Is.Null);
        }

        [Test]
        public void TwoDifferentEffectsCancelEachOther()
        {
            var one = Cooking.Cook(new[] { M("pimenta") });
            Assert.That(one.Effect, Is.EqualTo(FoodEffect.Spicy));
            Assert.That(one.Level, Is.EqualTo(1));
            var mixed = Cooking.Cook(new[] { M("pimenta"), M("melancia") });
            Assert.That(mixed.Effect, Is.EqualTo(FoodEffect.None));
        }

        [Test]
        public void PotencyRaisesTheLevelWithinTheEffectsCap()
        {
            var three = Cooking.Cook(new[] { M("pimenta"), M("pimenta"), M("pimenta") });
            Assert.That(three.Level, Is.EqualTo(2));
            var five = Cooking.Cook(new[] { M("pimenta"), M("pimenta"), M("pimenta"), M("pimenta"), M("pimenta") });
            Assert.That(five.Level, Is.EqualTo(2), "Thermal resistances cap at level 2.");
            var mighty = Cooking.Cook(new[] { M("banana"), M("banana"), M("banana"), M("banana"), M("banana"), });
            Assert.That(mighty.Level, Is.EqualTo(3));
            Assert.That(mighty.DurationSeconds, Is.EqualTo(50 + 4 * 30));
        }

        [Test]
        public void ElixirsNeedACritterAndAMonsterPart()
        {
            Assert.That(Cooking.Cook(new[] { M("grilo"), M("chifre_cascudo") }).Kind, Is.EqualTo(DishKind.Elixir));
            Assert.That(Cooking.Cook(new[] { M("grilo") }).Kind, Is.EqualTo(DishKind.Dubious));
            Assert.That(Cooking.Cook(new[] { M("maca"), M("chifre_cascudo") }).Kind, Is.EqualTo(DishKind.Dubious));
            Assert.That(Cooking.Cook(new[] { M("maca"), M("pederneira") }).Kind, Is.EqualTo(DishKind.RockHard));
        }

        [Test]
        public void HeartyHealsFullyAndAddsYellowHearts()
        {
            var dish = Cooking.Cook(new[] { M("duriao"), M("duriao") });
            Assert.That(dish.HealPoints, Is.EqualTo(-1));
            Assert.That(dish.TemporaryHeartPoints, Is.EqualTo(8));
        }

        [Test]
        public void CriticalAddsTimeAndDurationsCapAtThirtyMinutes()
        {
            var dish = Cooking.Cook(new[] { M("pimenta"), M("escama_dragao"), M("escama_dragao"), M("escama_dragao"), M("escama_dragao") }, critical: true);
            Assert.That(dish.DurationSeconds, Is.EqualTo(150 + 4 * 300 + Cooking.CriticalBonusSeconds));
            Assert.That(dish.DurationSeconds, Is.LessThanOrEqualTo(Cooking.MaxDurationSeconds));
            Assert.That(Cooking.InBloodMoonWindow(23.75f, true), Is.True);
            Assert.That(Cooking.InBloodMoonWindow(23.75f, false), Is.False);
        }
    }

    public sealed class ArmorTests
    {
        [Test]
        public void DefenseCurveAndSetBonusAtLevelTwo()
        {
            Assert.That(Armor.DefenseFor(3, 0), Is.EqualTo(3));
            Assert.That(Armor.DefenseFor(3, 4), Is.EqualTo(20));
            // No set of the game keeps the cold out yet.
            var set = new ArmorSetDefinition("teste", "Teste", 3, new StatModifier(StatId.ColdResistance, 1f), new StatModifier(StatId.Unfreezable, 1f),
                new[] { "a", "b", "c", "d", "e" }, new int[5]);
            var head = new ArmorPiece(set, ArmorSlot.Head, 2);
            var body = new ArmorPiece(set, ArmorSlot.Body, 2);
            var legs = new ArmorPiece(set, ArmorSlot.Legs, 1);
            Assert.That(Armor.SetBonusActive(head, body, legs), Is.False);
            legs.Level = 2;
            Assert.That(Armor.SetBonusActive(head, body, legs), Is.True);

            var stats = new StatBlock();
            Armor.AddStats(stats, head, body, legs);
            Assert.That(stats.Level(StatId.ColdResistance), Is.EqualTo(2), "Three cold pieces cap at level 2.");
            Assert.That(stats.Get(StatId.Unfreezable), Is.EqualTo(1f));
            Assert.That(Armor.TotalDefense(head, body, legs), Is.EqualTo(24));
        }

        [Test]
        public void AnyThreePiecesOfASetGiveItsBonus()
        {
            var set = ArmorCatalog.CoralTree;
            ArmorPiece Of(ArmorSetDefinition from, ArmorSlot slot) => new ArmorPiece(from, slot, 2);
            Assert.That(Armor.Slots, Is.EquivalentTo(System.Enum.GetValues(typeof(ArmorSlot))));
            Assert.That(Armor.ActiveSet(Of(set, ArmorSlot.Body), Of(set, ArmorSlot.Hands), Of(set, ArmorSlot.Feet)), Is.SameAs(set));
            Assert.That(Armor.ActiveSet(Of(set, ArmorSlot.Body), Of(set, ArmorSlot.Hands), Of(ArmorCatalog.Jacaranda, ArmorSlot.Feet)), Is.Null);
            Assert.That(Armor.ActiveSet(null, Of(set, ArmorSlot.Body), null, Of(set, ArmorSlot.Hands), null), Is.Null);
            foreach (var one in ArmorCatalog.All)
            {
                Assert.That(ArmorCatalog.SlotsOf(one).Select(slot => one.PieceNames[(int)slot]), Is.Unique.And.Not.Empty, one.Id + " needs a name for each piece.");
                foreach (var slot in Armor.Slots) Assert.That(ArmorCatalog.SlotsOf(one).Contains(slot), Is.EqualTo(one.Has(slot)), one.Id + slot);
            }
        }

        [Test]
        public void AJumpsuitIsOnePieceInTwoPlaces()
        {
            var macaw = ArmorCatalog.BlueMacaw;
            var suit = new ArmorPiece(macaw, ArmorSlot.Legs, 2);
            Assert.That((suit.IsJumpsuit, suit.Place, suit.KindName), Is.EqualTo((true, ArmorSlot.Body, "Macacão")));
            Assert.That(suit.Covers(ArmorSlot.Body) && suit.Covers(ArmorSlot.Legs), Is.True);
            Assert.That(suit.Covers(ArmorSlot.Feet), Is.False);
            var marked = 0;
            foreach (var set in ArmorCatalog.All)
                foreach (var slot in Armor.Slots)
                    if (new ArmorPiece(set, slot) is var piece && piece.IsJumpsuit) marked++;
                    else Assert.That(piece.Place, Is.EqualTo(slot), piece.Name);
            Assert.That(marked, Is.EqualTo(1));

            // Defense, attribute and the count of the set: once.
            ArmorPiece gloves = new ArmorPiece(macaw, ArmorSlot.Hands, 2), boots = new ArmorPiece(macaw, ArmorSlot.Feet, 2);
            Assert.That(Armor.TotalDefense(null, suit, null, gloves, boots), Is.EqualTo(suit.Defense + gloves.Defense + boots.Defense));
            Assert.That(Armor.ActiveSet(null, suit, null, gloves, null), Is.Null, "Two pieces, not three.");
            Assert.That(Armor.ActiveSet(null, suit, null, gloves, boots), Is.SameAs(macaw));

            // Another one needs only the mark, even with its model on the chest.
            var made = new ArmorSetDefinition("teste", "Teste", 3, default, default, new[] { "a", "b", "c", "d", "e" }, new int[5], jumpsuit: ArmorSlot.Body);
            var other = new ArmorPiece(made, ArmorSlot.Body);
            Assert.That((other.IsJumpsuit, other.Place, other.Covers(ArmorSlot.Legs)), Is.EqualTo((true, ArmorSlot.Body, true)));
            ArmorPiece Of(ArmorSlot slot) => new ArmorPiece(made, slot);
            Assert.That(Armor.Whole(made, Of(ArmorSlot.Head), other, null, Of(ArmorSlot.Hands), Of(ArmorSlot.Feet)), Is.True);
            Assert.That(Armor.Whole(made, Of(ArmorSlot.Head), other, null, null, Of(ArmorSlot.Feet)), Is.False);
        }

        [Test]
        public void TheWaveAsksForTheWholeOutfitAndGrowsWithTheRun()
        {
            ArmorPiece[] Of(ArmorSetDefinition last) => Armor.Slots.Select(s => new ArmorPiece(s == ArmorSlot.Feet ? last : ArmorCatalog.Jacaranda, s)).ToArray();
            Assert.That(Armor.Whole(ArmorCatalog.Jacaranda, Of(ArmorCatalog.Jacaranda)), Is.True);
            Assert.That(Armor.Whole(ArmorCatalog.Jacaranda, Of(ArmorCatalog.Basic)), Is.False);
            Assert.That(Armor.Whole(ArmorCatalog.Jacaranda, null, null, null, null, null), Is.False);
            Assert.That(WaveRun.Breaks(0.1f), Is.False);
            Assert.That(WaveRun.Breaks(1f), Is.True);
            Assert.That(WaveRun.Damage(9f), Is.EqualTo(WaveRun.Damage(2f)).And.GreaterThan(WaveRun.Damage(0.5f)));
            Assert.That(WaveRun.Radius, Is.EqualTo(3f));
        }

        [Test]
        public void OnlyOneHandedWeaponsArePaired()
        {
            WeaponInstance Of(WeaponClass cls) => new WeaponInstance(WeaponCatalog.ForTier(cls, 1));
            Assert.That(WeaponInstance.Pair(Of(WeaponClass.OneHanded), Of(WeaponClass.OneHanded)), Is.True);
            Assert.That(WeaponInstance.Pair(Of(WeaponClass.OneHanded), Of(WeaponClass.Shield)), Is.True);
            Assert.That(WeaponInstance.Pair(null, Of(WeaponClass.Shield)), Is.True);
            foreach (var heavy in new[] { WeaponClass.TwoHanded, WeaponClass.Spear })
            {
                Assert.That(WeaponInstance.Pair(Of(heavy), Of(WeaponClass.OneHanded)), Is.False);
                Assert.That(WeaponInstance.Pair(Of(WeaponClass.OneHanded), Of(heavy)), Is.False);
                Assert.That(WeaponInstance.Pair(Of(heavy), Of(WeaponClass.Shield)), Is.False);
            }
        }
    }

    public sealed class VitalsAndKeysTests
    {
        [Test]
        public void ManaPaysWholeCostsAndComesBack()
        {
            var mana = new ManaModel();
            Assert.That(mana.Spend(30f), Is.True);
            Assert.That(mana.Spend(30f), Is.False, "Nothing is paid on credit.");
            Assert.That(mana.Current, Is.EqualTo(10f));
            mana.Tick(5f);
            Assert.That(mana.Current, Is.EqualTo(20f));
            mana.Tick(1000f);
            Assert.That(mana.IsFull, Is.True);
        }

        [Test]
        public void EnergyShieldTakesTheHitFirstAndWaitsToRecharge()
        {
            var ward = new EnergyShieldModel();
            ward.SetMax(6f, true);
            Assert.That(ward.Absorb(4f), Is.EqualTo(0f));
            Assert.That(ward.Absorb(5f), Is.EqualTo(3f), "What the shield cannot take reaches life.");
            ward.Tick(EnergyShieldModel.RechargeDelay - 0.5f);
            Assert.That(ward.Current, Is.EqualTo(0f));
            ward.Absorb(1f);
            ward.Tick(EnergyShieldModel.RechargeDelay - 0.5f);
            Assert.That(ward.Current, Is.EqualTo(0f), "A hit on an empty shield still restarts the wait.");
            ward.Tick(0.5f);
            ward.Tick(EnergyShieldModel.RechargeSeconds);
            Assert.That(ward.Current, Is.EqualTo(6f));
        }

        [Test]
        public void FlaskSpendsChargesAndEarnsThemBack()
        {
            var flask = new FlaskItem(FlaskCatalog.Life);
            Assert.That(flask.LifeShare, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(flask.Use(), Is.True);
            Assert.That(flask.Use(), Is.False, "One sip at a time.");
            var given = 0f;
            for (var i = 0; i < 20; i++) given += flask.Tick(0.1f);
            Assert.That(given, Is.EqualTo(1f).Within(0.001f), "The parts of a sip add up to one.");
            Assert.That(flask.Use() && flask.Tick(2f) > 0f && flask.Use(), Is.True);
            Assert.That(flask.Charges, Is.EqualTo(0));
            flask.Tick(2f);
            Assert.That(flask.Use(), Is.False);
            flask.Gain(flask.KillGain);
            Assert.That(flask.Charges, Is.EqualTo(0));
            flask.Gain(flask.KillGain);
            Assert.That(flask.Charges, Is.EqualTo(1));
            flask.Gain(10f);
            Assert.That(flask.Charges, Is.EqualTo(flask.Sips));
        }

        [Test]
        public void KeysChosenInTheTimeOfTheRunesStay()
        {
            Assert.That(KeyLayout.Read("-2,-1,31,18", null), Is.EqualTo(new[] { -2, -1, 31, 18 }));
            const string Old = "-2,-1,41,42,43,44,31,18";
            var usual = new[] { -2, -1, 31, 18 };
            Assert.That(KeyLayout.Read(Old, null), Is.EqualTo(usual), "Two blows, four runes, two flasks.");
            Assert.That(KeyLayout.Read(Old, "pesado,golpe,brasa,geada,faisca,lufada"), Is.EqualTo(usual));
            Assert.That(KeyLayout.Read(Old, "lufada,golpe,brasa,geada,faisca,pesado"), Is.EqualTo(new[] { 44, -1, 31, 18 }), "The blow stays where the player had put it.");
            foreach (var sat in new[] { "golpe,,brasa,geada,faisca,lufada", ",pesado,brasa,geada,faisca,lufada", ",,,,,", "lixo" })
                Assert.That(KeyLayout.Read(Old, sat).Distinct().Count(), Is.EqualTo(4), sat + ": both blows need a key of their own.");
            foreach (var damaged in new[] { null, "", "lixo", "1,2,3", "1,2,x,4" }) Assert.That(KeyLayout.Read(damaged, null), Is.Null);
        }
    }

    public sealed class ItemTests
    {
        private static int Explicit(DroppedItem item) =>
            (item.Traits?.Rolled.Count ?? 0) + (item.Weapon != null && item.Weapon.Modifier != WeaponModifier.None ? 1 : 0);

        private static void Fits(DroppedItem item)
        {
            var many = Explicit(item);
            var prefixes = item.Traits?.Count(AffixSide.Prefix) ?? 0;
            var suffixes = item.Traits?.Count(AffixSide.Suffix) ?? 0;
            switch (item.Rarity)
            {
                case ItemRarity.Common: Assert.That(many, Is.Zero, "A common item is a clean base."); break;
                case ItemRarity.Magic:
                    Assert.That(many, Is.InRange(1, 2));
                    Assert.That((prefixes <= 1, suffixes <= 1), Is.EqualTo((true, true)));
                    break;
                case ItemRarity.Rare:
                    Assert.That(many, Is.InRange(ItemForge.FewestInRare, 6));
                    Assert.That((prefixes <= 3, suffixes <= 3), Is.EqualTo((true, true)));
                    break;
            }

            if (item.Traits == null || item.Rarity == ItemRarity.Unique) return;
            Assert.That(item.Traits.Rolled.Select(m => m.Stat).Distinct().Count(), Is.EqualTo(item.Traits.Rolled.Count), "No modifier twice.");
            foreach (var m in item.Traits.Rolled)
            {
                Assert.That(m.Value, Is.GreaterThan(0f));
                Assert.That(m.Stat, Is.Not.EqualTo(StatId.EnergyShield), "Nothing gives energy shield for now.");
            }
        }

        [Test]
        public void RarityDecidesHowManyModifiers()
        {
            var table = new ItemDropTable(new System.Random(3));
            var most = new int[4];
            for (var i = 0; i < 6000; i++)
            {
                var item = table.Create(i % 4, i % ItemDropTable.Places, (ItemRarity)(i / 8 % 3));
                Assert.That(item.Rarity, Is.EqualTo((ItemRarity)(i / 8 % 3)));
                Fits(item);
                most[(int)item.Rarity] = System.Math.Max(most[(int)item.Rarity], Explicit(item));
            }

            Assert.That((most[0], most[1], most[2]), Is.EqualTo((0, 2, 6)));
        }

        [Test]
        public void EveryRarityDropsAndUniquesOnlyOnce()
        {
            var table = new ItemDropTable(new System.Random(11));
            var count = new int[4];
            var names = new List<string>();
            for (var i = 0; i < 4000; i++)
            {
                var item = table.Create(i % 4);
                count[(int)item.Rarity]++;
                if (item.Rarity == ItemRarity.Unique) names.Add(item.Name);
            }

            Assert.That(names, Is.Unique);
            Assert.That(names, Is.EquivalentTo(Uniques.All.Where(u => !u.Placed).Select(u => u.Name)), "In the end each one comes, once; the sword of the stone never does.");
            Assert.That(count[0], Is.GreaterThan(count[1]));
            Assert.That(count[1], Is.GreaterThan(count[2]));
            Assert.That(count[2], Is.GreaterThan(count[3]));
            Assert.That(table.Create(2, 3, ItemRarity.Unique).Rarity, Is.EqualTo(ItemRarity.Rare), "None left: a rare one instead.");
        }

        [Test]
        public void ItemsRiseFromCommonToMagicToRareAndKeepWhatTheyHave()
        {
            var dice = new System.Random(4);
            for (var i = 0; i < 600; i++)
            {
                var weapon = new WeaponInstance(WeaponCatalog.ForTier((WeaponClass)(i % 5), i % 6));
                // Some come out of the hardened world with a bonus: one modifier already.
                if (i % 3 == 0) WeaponCatalog.RollModifier(weapon, dice, i % 2 == 0);
                var item = new DroppedItem { Weapon = weapon };
                Fits(item);
                if (weapon.Rarity == ItemRarity.Common) Assert.That(ItemForge.Raise(weapon, ItemCraft.Next(weapon.Rarity).Value, dice, 1), Is.True);
                Assert.That(weapon.Rarity, Is.EqualTo(ItemRarity.Magic));
                Fits(item);
                var had = weapon.Traits?.Rolled.ToArray() ?? new StatModifier[0];
                Assert.That(ItemForge.Raise(weapon, ItemCraft.Next(weapon.Rarity).Value, dice, 1), Is.True);
                Assert.That(weapon.Rarity, Is.EqualTo(ItemRarity.Rare));
                Fits(item);
                Assert.That(had, Is.SubsetOf(weapon.Traits.Rolled), "Raising never takes anything away.");
                Assert.That(ItemCraft.Next(weapon.Rarity), Is.Null);
                Assert.That(ItemForge.Raise(weapon, ItemRarity.Unique, dice, 3), Is.False, "Nobody makes a unique item.");
            }

            for (var power = 0; power < 4; power++)
                foreach (var to in new[] { ItemRarity.Magic, ItemRarity.Rare })
                    foreach (var (id, count) in ItemCraft.Cost(to, power))
                    {
                        Assert.That(MaterialCatalog.Find(id), Is.Not.Null, id);
                        Assert.That(count, Is.GreaterThan(0));
                    }
        }

        [Test]
        public void UniqueItemsAreFixedAndNeverChange()
        {
            Assert.That(Uniques.All.Select(u => u.Id), Is.Unique);
            Assert.That(Uniques.All.Select(u => u.Place).Distinct(), Is.EquivalentTo(new[] { 1, 2, 3, 6, 7, ItemDropTable.FlaskPlace }), "The head and the other weapons wait for models.");
            Assert.That(Uniques.All.Any(u => WeaponCatalog.All.Contains(u.Weapon)), Is.False, "A unique weapon needs a model of its own.");
            foreach (var one in Uniques.All)
            {
                // The owner of the game has not chosen yet what the sword of the stone gives.
                if (one.Id != SwordInStone.Id)
                {
                    Assert.That(one.Gives.Count, Is.GreaterThan(1), one.Id);
                    Assert.That(one.Gives.Any(m => m.Value < 0f), Is.True, one.Id + " asks for nothing in return.");
                }

                foreach (var m in one.Gives) Assert.That(StatBlock.Describe(m.Stat, m.Value), Does.Not.StartWith(m.Stat.ToString()));
                var item = one.Forge();
                Assert.That((item.Rarity, item.Name), Is.EqualTo((ItemRarity.Unique, one.Name)));
                Assert.That(ItemCraft.Next(item.Rarity), Is.Null);
                var dice = new System.Random(1);
                Assert.That(item.Weapon != null ? ItemForge.Raise(item.Weapon, ItemRarity.Rare, dice, 3) : item.Flask != null
                    ? ItemForge.Raise(item.Flask, ItemRarity.Rare, dice, 3) : ItemForge.Raise(item.Armor, ItemRarity.Rare, dice, 3), Is.False);
            }

            var axe = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.TwoHanded, 3)) { Traits = ItemTraits.Of(Uniques.All[0]) };
            for (var i = 0; i < axe.MaxDurability; i++) axe.Strike();
            Assert.That((axe.IsBroken, axe.IsResting), Is.EqualTo((false, true)), "There is no second one: it rests instead of breaking.");
        }

        [Test]
        public void NamesAgreeWithTheItem()
        {
            string Named(StatId stat, string type) => new ItemTraits(ItemRarity.Magic, "", new[] { new StatModifier(StatId.CriticalChance, 3f), new StatModifier(stat, 5f) }).Named(type);
            Assert.That(Named(StatId.ArrowDamagePercent, "Arco real"), Is.EqualTo("Arco real certeiro do Gavião"));
            Assert.That(Named(StatId.LifeBonus, "Túnica do campo"), Is.EqualTo("Túnica do campo robusta do Gavião"));
            Assert.That(Named(StatId.ManaBonus, "Luvas de couro"), Is.EqualTo("Luvas de couro enluaradas do Gavião"));
        }

        [Test]
        public void LowLifeAndSlowWearCount()
        {
            var stats = new StatBlock();
            stats.Add(Uniques.Find("gibao_do_misterioso").Forge().Armor.Traits);
            Assert.That((stats.AttackPercent(true, 1f), stats.AttackPercent(true, 0.5f), stats.AttackPercent(false, 0f)), Is.EqualTo((0f, 30f, 60f)));
            var bow = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 1)) { Traits = new ItemTraits(ItemRarity.Magic, "", new[] { new StatModifier(StatId.WearReduction, 20f) }) };
            bow.Wear(1f);
            Assert.That(bow.Durability, Is.EqualTo(bow.MaxDurability - 0.8f).Within(0.001f));
            stats.Clear();
            stats.Add(bow.Traits);
            Assert.That(stats.Get(StatId.WearReduction), Is.Zero, "It is about that bow alone.");
        }

        [Test]
        public void EvenPlainItemsGiveSomething()
        {
            foreach (WeaponClass cls in System.Enum.GetValues(typeof(WeaponClass)))
                for (var tier = 0; tier < 5; tier++)
                    Assert.That(InherentTraits.Of(WeaponCatalog.ForTier(cls, tier)).Value, Is.GreaterThan(0f));
            foreach (var set in ArmorCatalog.All)
                foreach (var slot in ArmorCatalog.SlotsOf(set))
                    Assert.That(new ArmorPiece(set, slot).Inherent.Value, Is.GreaterThan(0f), set.Id);
        }

        [Test]
        public void DropsAreRareButAlwaysComeInTheEnd()
        {
            foreach (EnemyFamily family in System.Enum.GetValues(typeof(EnemyFamily)))
                Assert.That(ItemDropTable.BaseChance(family, EnemyTier.Red), Is.InRange(0.05, 0.3), "Any creature can drop an item.");
            var table = new ItemDropTable(new System.Random(11));
            int items = 0, dry = 0, longest = 0;
            for (var i = 0; i < 5000; i++)
            {
                if (table.Roll(EnemyFamily.Goblin, EnemyTier.Red) != null) { items++; dry = 0; }
                else longest = System.Math.Max(longest, ++dry);
            }

            Assert.That(items / 5000.0, Is.InRange(0.08, 0.20));
            Assert.That(longest, Is.LessThan(60));
        }
    }

    public sealed class CampTests
    {
        [Test]
        public void CampsHaveFiveGoblinsOrMoreAndAnArcher()
        {
            var sites = GoblinCampSites.Of("vale_inicial");
            Assert.That(sites.Count, Is.GreaterThan(0));
            foreach (var site in sites)
            {
                Assert.That(site.Members.Length, Is.GreaterThanOrEqualTo(5), site.Id);
                Assert.That(site.Members.Count(m => m.Weapon == WeaponClass.Bow), Is.GreaterThanOrEqualTo(1), site.Id);
            }
        }
    }
}
