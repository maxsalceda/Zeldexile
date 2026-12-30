using System;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The Troll da Lapa in numbers: what the den of the cave holds before any body is on screen.</summary>
    public sealed class TrollTests
    {
        [Test]
        public void ItIsBigAndHitsHardInEveryTier()
        {
            var life = new[] { 90, 270, 810, 2430 };
            var blow = new[] { 12, 26, 46, 80 };
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            {
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Troll, tier), Is.EqualTo(life[(int)tier]), tier.ToString());
                Assert.That(EnemyStats.AttackOf(EnemyFamily.Troll, tier), Is.EqualTo(blow[(int)tier]), tier.ToString());
                // Two of them took the place of three goblins: each has to be worth more than anything else that walks the valley.
                foreach (var family in new[] { EnemyFamily.Goblin, EnemyFamily.Bugio, EnemyFamily.Slime, EnemyFamily.Flamirubu })
                {
                    Assert.That(EnemyStats.HealthOf(EnemyFamily.Troll, tier), Is.GreaterThan(EnemyStats.HealthOf(family, tier)), family + " " + tier);
                    Assert.That(EnemyStats.AttackOf(EnemyFamily.Troll, tier), Is.GreaterThan(EnemyStats.AttackOf(family, tier)), family + " " + tier);
                }

                // The boss of the mesa stays far above.
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Troll, tier), Is.LessThan(EnemyStats.HealthOf(EnemyFamily.Mapinguari, tier)), tier.ToString());
                Assert.That(EnemyStats.AttackOf(EnemyFamily.Troll, tier), Is.LessThan(EnemyStats.AttackOf(EnemyFamily.Mapinguari, tier)), tier.ToString());
            }
        }

        [Test]
        public void AKillIsWorthFourPointsUntilTheCap()
        {
            Assert.That(EnemyStats.ScalePoints(EnemyFamily.Troll), Is.EqualTo(4));
            Assert.That(EnemyStats.ScalePoints(EnemyFamily.Troll), Is.GreaterThan(EnemyStats.ScalePoints(EnemyFamily.Bugio)));
            Assert.That(EnemyStats.ScalePoints(EnemyFamily.Troll), Is.LessThan(EnemyStats.ScalePoints(EnemyFamily.Giant)));

            var world = new WorldLevel();
            world.RegisterKill(EnemyFamily.Troll);
            Assert.That(world.Kills(EnemyFamily.Troll), Is.EqualTo(1));
            Assert.That(world.Points, Is.EqualTo(4));
            for (var i = 0; i < WorldLevel.KillCap * 2; i++) world.RegisterKill(EnemyFamily.Troll);
            Assert.That(world.Kills(EnemyFamily.Troll), Is.EqualTo(WorldLevel.KillCap));
            Assert.That(world.Points, Is.EqualTo(4 * WorldLevel.KillCap));
        }

        [Test]
        public void ItIsCalledTrollDaLapa()
        {
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Troll), Is.EqualTo("Troll da Lapa"));
            Assert.That(EnemyStats.DisplayName(EnemyFamily.Troll, EnemyTier.Red), Is.EqualTo("Troll da Lapa"));
            Assert.That(EnemyStats.DisplayName(EnemyFamily.Troll, EnemyTier.Blue), Is.EqualTo("Troll da Lapa azul"));
            Assert.That(EnemyStats.DisplayName(EnemyFamily.Troll, EnemyTier.Black), Is.EqualTo("Troll da Lapa negro"));
            Assert.That(EnemyStats.DisplayName(EnemyFamily.Troll, EnemyTier.Silver), Is.EqualTo("Troll da Lapa prateado"));
        }

        [Test]
        public void ItLeavesATusk()
        {
            var tusk = MaterialCatalog.Find("presa_de_troll");
            Assert.That(tusk, Is.Not.Null);
            Assert.That(tusk.Name, Is.EqualTo("Presa de troll"));
            Assert.That(tusk.IsMonsterPart, Is.True);
            Assert.That(tusk.SellPrice, Is.GreaterThan(0));
            // What else it may carry out of the rock it lives in.
            Assert.That(MaterialCatalog.Find("pederneira"), Is.Not.Null);
            Assert.That(MaterialCatalog.Find("ambar"), Is.Not.Null);
        }

        [Test]
        public void TheFamilyCameAfterTheOthersAndMovedNone()
        {
            // The number of a family is its place in the list: a new one in the middle would turn every later creature
            // into another one wherever the number is kept.
            var before = new[]
            {
                EnemyFamily.Grunt, EnemyFamily.Brute, EnemyFamily.Agile, EnemyFamily.Scout, EnemyFamily.Elite, EnemyFamily.Giant, EnemyFamily.Golem,
                EnemyFamily.Sentinel, EnemyFamily.Goblin, EnemyFamily.Bugio, EnemyFamily.Slime, EnemyFamily.Mapinguari, EnemyFamily.Flamirubu
            };
            for (var i = 0; i < before.Length; i++) Assert.That((int)before[i], Is.EqualTo(i), before[i].ToString());
            Assert.That((int)EnemyFamily.Troll, Is.EqualTo(before.Length));
            Assert.That(Enum.IsDefined(typeof(EnemyFamily), "Troll"), Is.True);
        }

        [Test]
        public void ASavedJourneyKnowsItByName()
        {
            Assert.That(Saved.TryName("Troll", out EnemyFamily family), Is.True);
            Assert.That(family, Is.EqualTo(EnemyFamily.Troll));

            var world = new WorldLevel();
            world.RegisterKill(EnemyFamily.Troll);
            world.RegisterKill(EnemyFamily.Troll);
            var saved = world.Save();
            Assert.That(saved.Exists(kill => kill.id == "Troll" && kill.count == 2), Is.True);
            var other = new WorldLevel();
            other.Restore(saved);
            Assert.That(other.Kills(EnemyFamily.Troll), Is.EqualTo(2));
            Assert.That(other.Points, Is.EqualTo(world.Points));
        }
    }
}
