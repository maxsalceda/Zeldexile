using System;
using System.Collections.Generic;
using NUnit.Framework;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    public sealed class FlamirubuTests
    {
        [Test]
        public void ItIsOutOnlyByDay()
        {
            Assert.That(FlamirubuSites.IsOut(new GameClock(6.1)), Is.True);
            Assert.That(FlamirubuSites.IsOut(new GameClock(12)), Is.True);
            Assert.That(FlamirubuSites.IsOut(new GameClock(17.9)), Is.True);
            Assert.That(FlamirubuSites.IsOut(new GameClock(18.1)), Is.False);
            Assert.That(FlamirubuSites.IsOut(new GameClock(26)), Is.False);
        }

        [Test]
        public void ItStandsBetweenTheGoblinAndTheBugio()
        {
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Flamirubu), Is.EqualTo("Flamirubu"));
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            {
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Flamirubu, tier), Is.GreaterThan(EnemyStats.HealthOf(EnemyFamily.Goblin, tier)));
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Flamirubu, tier), Is.LessThan(EnemyStats.HealthOf(EnemyFamily.Bugio, tier)));
                Assert.That(EnemyStats.AttackOf(EnemyFamily.Flamirubu, tier), Is.GreaterThan(0), "every peck takes life");
            }

            Assert.That(MaterialCatalog.Find("pena_de_flamirubu"), Is.Not.Null);
            Assert.That(MaterialCatalog.Find("bico_de_gancho"), Is.Not.Null);
        }

        [Test]
        public void FlocksLiveInGroupsAwayFromTheGelecas()
        {
            var seen = new HashSet<string>();
            foreach (var flock in FlamirubuSites.Of("vale_inicial"))
            {
                Assert.That(seen.Add(flock.Id), flock.Id);
                Assert.That(flock.Count, Is.InRange(3, 5), flock.Id);
                foreach (var pool in GelecaSites.Of("vale_inicial"))
                    Assert.That(Math.Sqrt((pool.U - flock.U) * (pool.U - flock.U) + (pool.V - flock.V) * (pool.V - flock.V)), Is.GreaterThan(40), flock.Id + " / " + pool.Id);
            }
        }

        [Test]
        public void ItWadesButDoesNotSwim()
        {
            Assert.That(FlamirubuSites.CanStand(new TerrainSample { Water = WaterKind.None, H = 3f }), Is.True);
            Assert.That(FlamirubuSites.CanStand(new TerrainSample { Water = WaterKind.Lake, WaterSurface = 0f, H = -0.3f }), Is.True);
            Assert.That(FlamirubuSites.CanStand(new TerrainSample { Water = WaterKind.Lake, WaterSurface = 0f, H = -0.9f }), Is.False);
        }
    }
}
