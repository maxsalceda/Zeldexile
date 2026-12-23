using System;
using NUnit.Framework;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>The cut of a dirt road keeps the measures of real ones: beds a cart's width apart, a high crown, nothing too steep to walk.</summary>
    public sealed class RoadProfileTests
    {
        private static RoadProfile Road(string kind, bool loop = false, bool footOnly = false) =>
            new RoadProfile(new PathData { id = "teste", kind = kind, loop = loop, footOnly = footOnly }, 400f, 4711);

        [TestCase("principal", 2f, 0.07f)]
        [TestCase("secundaria", 1.3f, 0.045f)]
        public void WheelsRunBelowTheCrownAndTheBanks(string kind, float half, float least)
        {
            var road = Road(kind);
            float sum = 0f, deepest = 0f;
            var count = 0;
            for (var s = 0f; s < 400f; s += 0.45f)
            {
                var c = road.At(s, half, 0f);
                Assert.That(c.Plus - c.Minus, Is.EqualTo(RoadProfile.Gauge).Within(0.20f), "Two wheels of one cart.");
                // A stray cart may have pressed the very middle.
                float middle = (c.Plus + c.Minus) * 0.5f, crown = 0f;
                for (var x = -0.24f; x <= 0.25f; x += 0.08f) crown = Math.Max(crown, road.Height(c, middle + x, 0f));
                foreach (var bed in new[] { c.Plus, c.Minus })
                {
                    var floor = road.Height(c, bed, 0.4f);
                    var bank = road.Height(c, Math.Sign(bed) * (road.Reach(c, bed > 0f) + 0.08f), 0.7f);
                    Assert.That(floor, Is.LessThan(crown - 0.02f), $"No bed at {s} m.");
                    Assert.That(floor, Is.LessThan(bank), $"No bank at {s} m.");
                    Assert.That(floor, Is.GreaterThanOrEqualTo(0f), "Earth under the ground it lies on.");
                    Assert.That(road.Bed(c, bed), Is.GreaterThan(0.33f), $"No mark at {s} m.");
                    Assert.That(road.Turf(c, bed, 0.4f), Is.EqualTo(0f), "Grass where the wheels pass.");
                    sum += crown - floor;
                    deepest = Math.Max(deepest, crown - floor);
                    count++;
                }
            }

            Assert.That(sum / count, Is.GreaterThan(least), "Beds too shallow to be seen.");
            Assert.That(deepest, Is.LessThan(0.17f), "Beds deeper than those of a road in use.");
        }

        [TestCase("principal", 2f)]
        [TestCase("secundaria", 1.3f)]
        [TestCase("acesso", 1f)]
        public void NothingOnTheRoadIsTooSteepToWalkAndItsEdgeMeetsTheMeadow(string kind, float half)
        {
            var road = Road(kind);
            var bare = half * 1.05f;
            for (var s = 0f; s < 400f; s += 0.9f)
            {
                var c = road.At(s, half, 0.15f);
                Assert.That(road.Height(c, bare * 1.55f, 1.55f), Is.EqualTo(0f));
                Assert.That(road.Height(c, -bare * 1.55f, -1.55f), Is.EqualTo(0f));
                var last = 0f;
                for (var x = -bare * 1.5f; x <= bare * 1.5f; x += 0.05f)
                {
                    var h = road.Height(c, x, x / bare);
                    Assert.That(h, Is.InRange(0f, 0.19f));
                    if (x > -bare * 1.49f) Assert.That(Math.Abs(h - last) / 0.05f, Is.LessThan(1.12f), $"A wall at {s} m, {x} m across.");
                    last = h;
                }
            }
        }

        [TestCase("principal", 2f)]
        [TestCase("secundaria", 1.3f)]
        public void NoTwoStretchesOfABedAreAlike(string kind, float half)
        {
            var road = Road(kind);
            float narrowest = 9f, widest = 0f, changed = 0f, last = 0f, strays = 0f;
            for (var s = 0f; s < 400f; s += 0.5f)
            {
                var c = road.At(s, half, 0f);
                var wide = c.InPlus + c.OutPlus;
                narrowest = Math.Min(narrowest, wide);
                widest = Math.Max(widest, wide);
                if (s > 0f) changed += Math.Abs(wide - last);
                last = wide;
                strays += Math.Max(c.StrayA, c.StrayB) > 0.02f && Math.Abs(c.ShiftA) + Math.Abs(c.ShiftB) > 0.25f ? 0.5f : 0f;
            }

            Assert.That(narrowest, Is.LessThan(0.09f), "No stretch where the carts keep to one line.");
            Assert.That(widest, Is.GreaterThan(0.45f), "No stretch where they spread out.");
            Assert.That(changed / 400f, Is.GreaterThan(0.05f), "The width barely changes along the way.");
            Assert.That(strays, Is.GreaterThan(100f), "Too few carts leave the beds.");
        }

        [Test]
        public void ALoopMeetsItsOwnBeginning()
        {
            var road = Road("principal", loop: true);
            RoadProfile.Section first = road.At(0f, 2f, 0f), last = road.At(400f, 2f, 0f);
            for (var x = -2f; x <= 2f; x += 0.1f)
                Assert.That(road.Height(last, x, x / 2.1f), Is.EqualTo(road.Height(first, x, x / 2.1f)).Within(0.006f));
        }

        [Test]
        public void OnlyFeetClimbToThePeakAndToTheBells()
        {
            Assert.That(Road("secundaria", footOnly: true).Use, Is.EqualTo(RoadUse.Foot));
            Assert.That(Road("secundaria").Use, Is.EqualTo(RoadUse.Farm));
            var path = Road("acesso");
            var c = path.At(12f, 1f, 0f);
            Assert.That(path.Height(c, c.Plus, 0f), Is.LessThan(path.Height(c, c.Plus + 0.55f, 0.6f)), "A footpath is worn in the middle.");
        }
    }
}
