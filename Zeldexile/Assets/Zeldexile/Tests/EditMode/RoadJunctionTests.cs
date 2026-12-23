using System;
using NUnit.Framework;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>Where roads meet, carts leave marks from every road to every other one, and the tangle gives way smoothly to the roads.</summary>
    public sealed class RoadJunctionTests
    {
        private static RegionTerrain Meadow() => new RegionTerrain(new RegionData
        {
            id = "teste", sizeU = 100f, sizeV = 100f, cellSize = 2.5f, seed = 77,
            paths = new[]
            {
                new PathData { id = "estrada", kind = "principal", width = 4f, points = new[] { At(5f, 50f), At(95f, 50f) } },
                new PathData { id = "ramal", kind = "secundaria", width = 2.6f, points = new[] { At(50f, 50f), At(50f, 95f) } },
                new PathData { id = "porta", kind = "acesso", width = 1.7f, points = new[] { At(20f, 50f), At(20f, 30f) } }
            }
        });

        private static P2 At(float u, float v) => new P2(u, v);

        [Test]
        public void EveryMeetingIsFoundOnce()
        {
            var found = RoadJunction.Find(Meadow());
            Assert.That(found.Count, Is.EqualTo(2));
            Assert.That(found[0].Courses.Count, Is.GreaterThanOrEqualTo(5), "Carts turn to every side.");
            Assert.That(found[1].Courses, Is.Empty, "No cart turns into a footpath.");
        }

        [Test]
        public void CartsCutBothCornersOfAMeeting()
        {
            var meeting = RoadJunction.Find(Meadow())[0];
            // On the diagonal of each corner, outside the beds of both roads.
            foreach (var side in new[] { -1f, 1f })
            {
                var marks = 0;
                var inside = false;
                for (var d = 1.6f; d < 6f; d += 0.05f)
                {
                    meeting.At(50f + side * d * 0.7071f, 50f + d * 0.7071f, out _, out var bed, out _, out _);
                    if (bed > 0.5f && !inside) marks++;
                    inside = bed > 0.5f;
                }

                Assert.That(marks, Is.GreaterThanOrEqualTo(2), $"Too few marks across the corner {side}.");
            }
        }

        [Test]
        public void TheTangleIsNeverTooSteepAndItsShareFadesOut()
        {
            foreach (var meeting in RoadJunction.Find(Meadow()))
            {
                Assert.That(meeting.Share(meeting.Node.u, meeting.Node.v), Is.EqualTo(1f));
                Assert.That(meeting.Share(meeting.Node.u + meeting.Outer, meeting.Node.v), Is.EqualTo(0f));
                for (var v = -meeting.Outer; v < meeting.Outer; v += 0.1f)
                {
                    var last = -1f;
                    for (var u = -meeting.Outer; u < meeting.Outer; u += 0.1f)
                    {
                        meeting.At(meeting.Node.u + u, meeting.Node.v + v, out var height, out var bed, out var turf, out var traffic);
                        Assert.That(height, Is.InRange(0f, 0.19f));
                        Assert.That(bed, Is.InRange(0f, 1.7f));
                        Assert.That(turf, Is.InRange(0f, 1f));
                        Assert.That(traffic, Is.InRange(0f, 1f));
                        if (last >= 0f) Assert.That(Math.Abs(height - last) / 0.1f, Is.LessThan(1.12f), $"A wall at {u}, {v}.");
                        last = height;
                    }
                }
            }
        }

        [Test]
        public void TheSamePlaceIsAlwaysTheSame()
        {
            RoadJunction a = RoadJunction.Find(Meadow())[0], b = RoadJunction.Find(Meadow())[0];
            for (var d = -8f; d < 8f; d += 0.37f)
            {
                a.At(50f + d, 51.2f, out var one, out _, out _, out _);
                b.At(50f + d, 51.2f, out var other, out _, out _, out _);
                Assert.That(one, Is.EqualTo(other));
            }
        }
    }
}
