using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>The creatures and the wildlife of the Mata da Juçara stand where their kind may, on the real ground of the region.</summary>
    public sealed class SouthCreaturesTests
    {
        private RegionData _data;
        private RegionTerrain _terrain;
        private HeightField _field;

        private static RegionData Read(string id) => JsonUtility.FromJson<RegionData>(File.ReadAllText($"Assets/Zeldexile/Resources/World/Regions/{id}.json"));
        private static double Gap(float u, float v, float x, float y) => Math.Sqrt((u - x) * (u - x) + (v - y) * (v - y));

        [OneTimeSetUp]
        public void Raise()
        {
            _data = Read(RegionIds.South);
            _terrain = RegionTerrain.Beside(_data, new HeightField(new RegionTerrain(Read(RegionIds.Valley))));
            _field = new HeightField(_terrain);
        }

        [Test]
        public void RockGuardsEveryCampButForOneWayIn()
        {
            Assert.That(GoblinCampSites.Of(RegionIds.South), Is.Not.Empty);
            foreach (var site in GoblinCampSites.Of(RegionIds.South))
            {
                var ground = site.Ground;
                Assert.That(ground.U, Is.EqualTo(site.U), site.Id + ": its rock is raised somewhere else");
                Assert.That(site.Members.Length, Is.GreaterThanOrEqualTo(5), site.Id);
                Assert.That(site.Members.Any(m => m.Weapon == WeaponClass.Bow), site.Id + ": no archer");
                for (var z = 0f; z < ground.GateEnd + 6f; z += 0.5f)
                    foreach (var x in new[] { -1.5f, 0f, 1.5f })
                    {
                        P2 a = ground.At(x, z), b = ground.At(x, z + 0.5f);
                        Assert.That(Math.Abs(_field.Height(b.u, b.v) - _field.Height(a.u, a.v)), Is.LessThan(0.42f), $"{site.Id}: a step on the way in at {z} m");
                    }

                int guarded = 0, around = 0;
                for (var angle = 0f; angle < 360f; angle += 5f)
                {
                    var w = angle * Mathf.Deg2Rad;
                    if (Mathf.Cos(w) > 0f && Mathf.Abs(Mathf.Sin(w)) * ground.Inner < ground.GateHalf + 4f) continue;
                    around++;
                    var steepest = 0f;
                    for (var r = ground.Inner - 1f; r < ground.Outer; r += 0.5f)
                    {
                        P2 a = ground.At(Mathf.Sin(w) * r, Mathf.Cos(w) * r), b = ground.At(Mathf.Sin(w) * (r + 1f), Mathf.Cos(w) * (r + 1f));
                        steepest = Mathf.Max(steepest, Mathf.Abs(_field.Height(b.u, b.v) - _field.Height(a.u, a.v)));
                    }

                    if (steepest > 1.19f) guarded++;
                }

                Assert.That(guarded, Is.GreaterThanOrEqualTo(around * 0.9f), $"{site.Id}: open on {around - guarded} of {around} sides");
                foreach (var member in site.Members)
                {
                    var w = member.Angle * Mathf.Deg2Rad;
                    var at = ground.At(Mathf.Sin(w) * member.Radius, Mathf.Cos(w) * member.Radius);
                    Assert.That(_field.NormalY(at.u, at.v), Is.GreaterThan(0.96f), site.Id + ": a goblin stands on a slope");
                }
            }
        }

        [Test]
        public void BugiosLiveInClosedWoods()
        {
            var layers = ScatterCatalog.Of(_data);
            var trees = new Scatterer(_terrain, _field, layers, Scatterer.ReservesOf(_data)).Run().Where(p => ScatterCatalog.IsTree(layers[p.Layer].Id)).ToArray();
            foreach (var band in BugioSites.Of(RegionIds.South))
            {
                var here = _terrain.Sample(band.U, band.V);
                Assert.That(here.Jungle, Is.GreaterThan(0.8f), band.Id);
                Assert.That(here.PathDistance, Is.GreaterThan(9f), band.Id);
                Assert.That(trees.Count(p => Gap(p.U, p.V, band.U, band.V) < 25), Is.GreaterThanOrEqualTo(24), band.Id + ": trees within 25 m");
                for (var a = 0; a < 12; a++)
                    Assert.That(Math.Abs(_terrain.Sample(band.U + (float)Math.Sin(a * Math.PI / 6) * 6f, band.V + (float)Math.Cos(a * Math.PI / 6) * 6f).H - here.H), Is.LessThan(2f), band.Id);
            }
        }

        [Test]
        public void GelecasKeepToFreshWaterAndFlamirubusFindTheirShore()
        {
            foreach (var pool in GelecaSites.Of(RegionIds.South))
            {
                var taken = new List<P2>();
                while (taken.Count < pool.Count && GelecaSites.TryShore(_terrain, pool, taken, 2.6f, out var at)) taken.Add(at);
                Assert.That(taken.Count, Is.EqualTo(pool.Count), pool.Id);
                foreach (var at in taken) Assert.That(_terrain.Sample(at.u, at.v).LakeDistance, Is.GreaterThan(12f), pool.Id + " is by the sea");
            }

            foreach (var flock in FlamirubuSites.Of(RegionIds.South))
            {
                Assert.That(flock.Count, Is.InRange(3, 5), flock.Id);
                var taken = new List<P2>();
                while (taken.Count < flock.Count && FlamirubuSites.TryShore(_terrain, flock, taken, out var at)) taken.Add(at);
                Assert.That(taken.Count, Is.EqualTo(flock.Count), flock.Id);
                foreach (var pool in GelecaSites.Of(RegionIds.South)) Assert.That(Gap(pool.U, pool.V, flock.U, flock.V), Is.GreaterThan(40), flock.Id + " / " + pool.Id);
            }
        }

        [Test]
        public void NamesAndNumbersNeverMeetThoseOfTheValley()
        {
            var seen = new HashSet<string>();
            foreach (var region in new[] { RegionIds.Valley, RegionIds.South })
            {
                foreach (var id in GoblinCampSites.Of(region).Select(s => s.Id).Concat(BugioSites.Of(region).Select(s => s.Id)).Concat(GelecaSites.Of(region).Select(s => s.Id))
                             .Concat(FlamirubuSites.Of(region).Select(s => s.Id)).Concat(AndiraSites.Of(region).Select(s => s.Id)).Concat(DormideiraSites.Of(region).Select(s => s.Id)))
                    Assert.That(seen.Add(id), id);
            }

            Assert.That(GoblinCampSites.GroupsAfter(RegionIds.South), Is.GreaterThanOrEqualTo(GoblinCampSites.Of(RegionIds.Valley).Count));
            Assert.That(GoblinCampSites.GroupsAfter(RegionIds.South) + GoblinCampSites.Of(RegionIds.South).Count, Is.LessThan(40), "40 are the Trolls, 41 the ruin");
            Assert.That(FlamirubuSites.FirstGroupOf(RegionIds.South), Is.GreaterThanOrEqualTo(FlamirubuSites.FirstGroup + FlamirubuSites.Of(RegionIds.Valley).Count));
        }

        [Test]
        public void SwarmsHauntTheWoodsAndPlantsAreFew()
        {
            foreach (var haunt in AndiraSites.Of(RegionIds.South))
            {
                Assert.That(haunt.Count, Is.GreaterThan(AndiraSites.WaveSize), haunt.Id);
                Assert.That(haunt.Cave, Is.False, haunt.Id);
                Assert.That(_terrain.Sample(haunt.U, haunt.V).Jungle, Is.GreaterThan(0.6f), haunt.Id);
            }

            foreach (var clump in DormideiraSites.Of(RegionIds.South)) Assert.That(clump.Count, Is.InRange(1, 5), clump.Id);
        }

        [Test]
        public void ACrabHidesFromWhoComesNearAndNeverStraysFromItsHole()
        {
            var holes = 0;
            for (var j = 0; j < _data.sizeV / SandCrabs.Cell; j++)
            for (var i = 0; i < _data.sizeU / SandCrabs.Cell; i++)
                if (SandCrabs.TryHole(_field, i, j, out _, out _)) holes++;
            Assert.That(holes, Is.InRange(150, 1500));

            var crab = SandCrab.At(100f, 100f, 77);
            var wasOut = false;
            for (var k = 0; k < 60 * 240; k++)
            {
                // Somebody stands beside the hole for ten seconds out of every sixty.
                var close = k % 3600 < 600;
                crab.Step(1f / 60f, close ? 3f : 30f, 0f);
                Assert.That(Gap(crab.U, crab.V, 100f, 100f), Is.LessThan(SandCrab.Range + 0.2f));
                if (k % 3600 == 590) Assert.That(crab.Risen, Is.LessThan(0.01f), "still out with somebody beside it");
                wasOut |= crab.Risen > 0.99f;
            }

            Assert.That(wasOut, "it never came out");
        }
    }
}
