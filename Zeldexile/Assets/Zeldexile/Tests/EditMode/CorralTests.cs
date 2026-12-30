using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>The corral beside the tent of the hero: the herd stays in it, nobody walks through anybody, and the day goes by.</summary>
    public sealed class CorralTests
    {
        private static List<CattleMind> Herd() => Corral.Herd.Select((c, i) => new CattleMind(c.At, c.Yaw, c.Size, 417 + i * 17)).ToList();

        [Test]
        public void TheHerdStaysInsideAndApartForTwoDays()
        {
            var herd = Herd();
            var hour = 6f;
            float dt = 1f / 20f, within = 99f, gap = 99f, walked = 0f;
            var seen = new HashSet<CattleMind.Doing>();
            for (var k = 0; k < 20 * 60 * 24 * 2; k++)
            {
                hour = (hour + dt / 60f) % 24f;
                foreach (var cow in herd)
                {
                    var from = cow.At;
                    var yaw = cow.Yaw;
                    cow.Step(dt, hour, null, herd);
                    seen.Add(cow.Now);
                    walked += P2.Distance(from, cow.At);
                    var turn = Math.Abs(cow.Yaw - yaw);
                    Assert.That(Math.Min(turn, 360f - turn), Is.LessThanOrEqualTo(CattleMind.Turn * dt + 0.01f), "spins on its heels");
                    var f = CattleMind.Facing(cow.Yaw) * (CattleMind.Half * cow.Size);
                    foreach (var p in new[] { cow.At + f, cow.At, cow.At - f })
                    {
                        within = Math.Min(within, Corral.Within(p.u, p.v));
                        foreach (var other in herd) if (other != cow) gap = Math.Min(gap, other.Reach(p));
                    }
                }
            }

            Assert.That(within, Is.GreaterThan(0.15f), "through the fence");
            Assert.That(gap, Is.GreaterThan(0.3f), "through one another");
            Assert.That(walked, Is.GreaterThan(300f), "nobody walks");
            Assert.That(seen.Count, Is.EqualTo(Enum.GetValues(typeof(CattleMind.Doing)).Length), string.Join(", ", seen));
        }

        [TestCase(2f, true)]
        [TestCase(11f, false)]
        [TestCase(22f, true)]
        public void ACowIsFoundAsTheHourFindsIt(float hour, bool down)
        {
            foreach (var cow in Herd())
            {
                cow.Step(0.02f, 11f, null, new[] { cow });
                cow.Step(0.02f, hour, null, new[] { cow });
                Assert.That(cow.IsDown, Is.EqualTo(down));
            }
        }

        [Test]
        public void ACowStopsForWhoStandsInFrontOfIt()
        {
            var herd = Herd();
            var hero = new P2(0.4f, -0.4f);
            var near = 99f;
            for (var k = 0; k < 20 * 600; k++)
                foreach (var cow in herd)
                {
                    var before = cow.Reach(hero);
                    cow.Step(0.05f, 10f, hero, herd);
                    if (before > 0.95f) near = Math.Min(near, cow.Reach(hero));
                }
            Assert.That(near, Is.GreaterThan(0.85f));
        }

        [Test]
        public void TheGateClosesTheFenceAndThePiecesStandOutside()
        {
            Assert.That(P2.Distance(Corral.Fence[Corral.Fence.Length - 1], Corral.Hinge), Is.LessThan(0.01f));
            Assert.That(P2.Distance(Corral.Fence[0], Corral.Latch), Is.LessThan(0.01f));
            foreach (var piece in new[] { Corral.Horse, Corral.Trestle, Corral.Tent }) Assert.That(Corral.Within(piece.East, piece.North), Is.LessThan(-1f));
            Assert.That(Corral.Within(Corral.Trough.East, Corral.Trough.North), Is.GreaterThan(0.5f));
            Assert.That(Corral.Mud(new P2(Corral.U + 3.4f, Corral.V + 3.5f)), Is.GreaterThan(0.7f), "mud by the trough");
            Assert.That(Corral.Mud(new P2(Corral.U + 2f, Corral.V - 3.5f)), Is.LessThan(0.05f), "grass where they graze");
            Assert.That(Corral.GroundEdge(new P2(Encampment.U, Encampment.V)), Is.EqualTo(4f), "the camp keeps its own ground");
        }

        [Test]
        public void TheDroverNeverLeavesHisAnimals()
        {
            var who = Villagers.Find("rosalino");
            Assert.That(who, Is.Not.Null);
            Assert.That(Story.AnswerOf("rosalino"), Is.Not.Null);
            foreach (var post in who.Day.SelectMany(s => s.Posts).Append(who.Shelter))
            {
                Assert.That(P2.Distance(new P2(post.U, post.V), new P2(Corral.U, Corral.V)), Is.LessThan(14f));
                Assert.That(Corral.Within(post.U - Corral.U, post.V - Corral.V), Is.LessThan(0.2f));
            }
        }
    }
}
