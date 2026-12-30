using System;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    public sealed class MapinguariTests
    {
        [Test]
        public void ItIsTheStrongestBodyOfTheValley()
        {
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Mapinguari), Is.EqualTo("Mapinguari"));
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            foreach (var family in new[] { EnemyFamily.Goblin, EnemyFamily.Bugio, EnemyFamily.Slime, EnemyFamily.Brute })
            {
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Mapinguari, tier), Is.GreaterThan(EnemyStats.HealthOf(family, tier)));
                Assert.That(EnemyStats.AttackOf(EnemyFamily.Mapinguari, tier), Is.GreaterThanOrEqualTo(EnemyStats.AttackOf(family, tier)));
            }
        }

        [Test]
        public void EveryCutOfTheSwordTakesAtLeastThreeHundredThroughAnyArmor()
        {
            foreach (GiantMove move in Enum.GetValues(typeof(GiantMove)))
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            foreach (var defense in new[] { 0, 8, 40, 120, 400 })
            {
                if (!MapinguariFight.IsSword(move)) continue;
                var attack = MapinguariFight.AttackOf(move, EnemyStats.AttackOf(EnemyFamily.Mapinguari, tier), defense);
                Assert.That(DamageRules.Taken(attack, defense), Is.GreaterThanOrEqualTo(300), move + " " + defense);
            }

            Assert.That(MapinguariFight.RayPerSecond, Is.EqualTo(30f));
            for (var i = -3; i < 12; i++) Assert.That(MapinguariFight.Greet(i), Is.Not.Empty);
        }

        [Test]
        public void EveryDistanceHasAnAnswerAndNoBlowComesTwiceInARow()
        {
            for (var d = 0f; d <= 7.9f; d += 0.1f)
            {
                Assert.That(MapinguariFight.Choose(d, false, null, 0.99), Is.Not.Null, "a " + d + " m");
                foreach (GiantMove last in Enum.GetValues(typeof(GiantMove)))
                    for (var roll = 0.0; roll < 1.0; roll += 0.13)
                        Assert.That(MapinguariFight.Choose(d, false, last, roll), Is.Not.EqualTo(last));
            }

            for (var roll = 0.0; roll < 1.0; roll += 0.1)
                Assert.That(MapinguariFight.Choose(3f, true, null, roll), Is.EqualTo(GiantMove.Spin).Or.EqualTo(GiantMove.Stomp));
        }

        [Test]
        public void EachBlowWarnsBeforeItHurts()
        {
            foreach (GiantMove move in Enum.GetValues(typeof(GiantMove)))
            {
                var blow = MapinguariFight.Blow(move);
                Assert.That(blow.Move, Is.EqualTo(move));
                Assert.That(blow.From, Is.GreaterThanOrEqualTo(0.6f));
                Assert.That(blow.To, Is.GreaterThan(blow.From).And.LessThan(blow.Seconds));
            }
        }

        [Test]
        public void ThePrismSplitsInManyDirectionsAndMovesWithoutJumps()
        {
            foreach (PrismDance dance in Enum.GetValues(typeof(PrismDance)))
            foreach (var furious in new[] { false, true })
            foreach (var aim in new[] { 1f, 13f, 60f })
            {
                var n = PrismPattern.Rays(dance, furious);
                Assert.That(n, Is.InRange(7, PrismPattern.Most));
                for (var i = 0; i < n; i++)
                {
                    var (x, z) = Ground(dance, i, n, 0f, aim);
                    for (var k = 0.005f; k <= 1f; k += 0.005f)
                    {
                        PrismPattern.Foot(dance, i, n, k, aim, out _, out var radius);
                        Assert.That(radius, Is.InRange(PrismPattern.Nearest - 0.01f, PrismPattern.Farthest));
                        // Metres on the ground, not degrees: close to the giant a short step is a wide angle.
                        var (nx, nz) = Ground(dance, i, n, k, aim);
                        Assert.That(Math.Sqrt((nx - x) * (nx - x) + (nz - z) * (nz - z)), Is.LessThan(1.0));
                        (x, z) = (nx, nz);
                    }
                }
            }
        }

        [Test]
        public void TheRayTurnsInACircleWhileItSweepsFromSideToSide()
        {
            Assert.That(PrismPattern.Sweep(0f), Is.EqualTo(-PrismPattern.Side).Within(0.01f));
            Assert.That(PrismPattern.Sweep(0.5f), Is.EqualTo(PrismPattern.Side).Within(0.01f));
            Assert.That(PrismPattern.Sweep(1f), Is.EqualTo(-PrismPattern.Side).Within(0.01f));
            var n = PrismPattern.Rays(PrismDance.Sweep, false);
            for (var k = 0f; k <= 1f; k += 0.05f)
            {
                var (cx, cz) = Ground(PrismDance.Sweep, 0, n, k);
                for (var i = 1; i < n; i++)
                {
                    var (x, z) = Ground(PrismDance.Sweep, i, n, k);
                    Assert.That(Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)), Is.EqualTo(3.6).Within(0.02));
                }
            }
        }

        private static (double x, double z) Ground(PrismDance dance, int i, int n, float k, float aim = 13f)
        {
            PrismPattern.Foot(dance, i, n, k, aim, out var angle, out var radius);
            return (Math.Sin(angle * Math.PI / 180) * radius, Math.Cos(angle * Math.PI / 180) * radius);
        }

        [Test]
        public void TheSwordWaitsBehindHimAndIsLikeNoOther()
        {
            double du = SwordInStone.U - MapinguariFight.HomeU, dv = SwordInStone.V - MapinguariFight.HomeV;
            Assert.That(Math.Sqrt(du * du + dv * dv), Is.InRange(8.0, MapinguariFight.Clearing - 1.0));
            Assert.That(SwordInStone.V, Is.InRange(MapinguariFight.HomeV, MapinguariFight.NorthV - 5f));
            var one = Uniques.Find(SwordInStone.Id);
            Assert.That((one.Placed, one.Weapon.Class, one.Forge().Rarity), Is.EqualTo((true, WeaponClass.TwoHanded, ItemRarity.Unique)));
            Assert.That(WeaponCatalog.All, Has.No.Member(one.Weapon), "nobody sells or drops a plain one");
            Assert.That(MapinguariFight.DoomWarning + MapinguariFight.DoomBurn, Is.LessThan(1f), "no time to walk away");
        }

        [Test]
        public void ItsHomeIsOnTheMesa()
        {
            Assert.That(MapinguariFight.HomeU, Is.InRange(MapinguariFight.WestU + 5f, MapinguariFight.EastU - 5f));
            Assert.That(MapinguariFight.HomeV, Is.InRange(MapinguariFight.SouthV + 5f, MapinguariFight.NorthV - 5f));
        }
    }
}
