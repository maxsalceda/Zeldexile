using System;
using System.Collections.Generic;
using NUnit.Framework;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    public sealed class DormideiraTests
    {
        [Test]
        public void ItBitesOnlyWhoComesVeryClose()
        {
            Assert.That(DormideiraSites.Bite, Is.InRange(1, 10), "a warning, not a death");
            Assert.That(DormideiraSites.Reach, Is.LessThan(DormideiraSites.Notice * 0.5f), "it turns to you well before it bites");
            Assert.That(DormideiraSites.CoilSeconds, Is.GreaterThan(0.3f), "there is time to step away");
            // The largest plant, reaching at full stretch, still does not touch the road.
            Assert.That(DormideiraSites.PathRoom, Is.GreaterThan((DormideiraSites.Reach + 0.22f) * 1.2f + 2.5f));
        }

        [Test]
        public void ClumpsAreFewAndFarFromTheStart()
        {
            var seen = new HashSet<string>();
            foreach (var clump in DormideiraSites.Of("vale_inicial"))
            {
                Assert.That(seen.Add(clump.Id), clump.Id);
                Assert.That(clump.Count, Is.InRange(1, 5), clump.Id);
                Assert.That(Math.Sqrt((clump.U - Encampment.U) * (clump.U - Encampment.U) + (clump.V - Encampment.V) * (clump.V - Encampment.V)), Is.GreaterThan(60), clump.Id);
            }
            Assert.That(seen.Count, Is.GreaterThan(5));
            Assert.That(DormideiraSites.Of("outra"), Is.Empty);
        }

        [Test]
        public void ItGrowsOnDrySoilOffTheRoads()
        {
            var good = new TerrainSample { Water = WaterKind.None, PathDistance = 20f, LakeDistance = 30f, StreamDistance = 4f };
            Assert.That(DormideiraSites.CanGrow(good), Is.True);
            var road = good;
            road.PathDistance = 3f;
            Assert.That(DormideiraSites.CanGrow(road), Is.False);
            var wet = good;
            wet.Water = WaterKind.Lake;
            Assert.That(DormideiraSites.CanGrow(wet), Is.False);
            var wall = good;
            wall.Cliff = 0.8f;
            Assert.That(DormideiraSites.CanGrow(wall), Is.False);
        }
    }
}
