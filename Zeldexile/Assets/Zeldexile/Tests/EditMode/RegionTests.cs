using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The start region's data and rules, without running the game: size and grid, the sector registry,
    /// the edge contract with a future neighbor, coherent water, graded paths and bridges, deterministic scatter.
    /// </summary>
    public sealed class RegionTests
    {
        private static RegionData _data;
        private static RegionTerrain _terrain;
        private static HeightField _field;

        private static RegionData LoadVale()
        {
            var path = Path.Combine(Application.dataPath, "Zeldexile/Resources/World/Regions/vale_inicial.json");
            return JsonUtility.FromJson<RegionData>(File.ReadAllText(path));
        }

        /// <summary>
        /// The owner asked for broken ground and camps the land protects: rock all around each of them, one way in
        /// that can be walked, and roads and brooks where they were.
        /// </summary>
        [Test]
        public void RockGuardsEveryGoblinCampButForOneWayIn()
        {
            foreach (var site in Zeldexile.Domain.GoblinCampSites.Of(_data.id))
            {
                var ground = site.Ground;
                for (var z = 0f; z < ground.GateEnd + 6f; z += 0.5f)
                    foreach (var x in new[] { -1.5f, 0f, 1.5f })
                    {
                        P2 a = ground.At(x, z), b = ground.At(x, z + 0.5f);
                        Assert.That(Mathf.Abs(_field.Height(b.u, b.v) - _field.Height(a.u, a.v)), Is.LessThan(0.42f), $"{site.Id}: a step on the way in at {z} m");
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

                    // 50 degrees: steeper than anybody walks.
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
        public void GoblinsLeaveAndReturnByTheMouthOfTheirCamp()
        {
            foreach (var site in Zeldexile.Domain.GoblinCampSites.Of(_data.id))
            {
                var ground = site.Ground;
                for (var angle = 0; angle < 360; angle += 15)
                foreach (var outwards in new[] { true, false })
                {
                    var w = angle * Mathf.Deg2Rad;
                    var outside = ground.At(Mathf.Sin(w) * (ground.Outer + 12f), Mathf.Cos(w) * (ground.Outer + 12f));
                    var home = ground.At(-4f, -3f);
                    P2 at = outwards ? home : outside, goal = outwards ? outside : home;
                    var walked = 0f;
                    while (P2.Distance(at, goal) > 0.3f && walked < 260f)
                    {
                        var next = ground.Next(at, goal);
                        var step = next - at;
                        var length = P2.Distance(at, next);
                        at = at + step * (0.1f / Mathf.Max(0.1f, length));
                        walked += 0.1f;
                        ground.Local(at.u, at.v, out var x, out var z);
                        var r = Mathf.Sqrt(x * x + z * z);
                        if (r > ground.Inner + 0.6f && r < ground.Outer * 0.85f)
                            Assert.That(z > 0f && Mathf.Abs(x) < ground.GateHalf + 1.5f, Is.True, $"{site.Id}: over the rock at ({x:0.0}, {z:0.0}), going {(outwards ? "out" : "home")} by {angle}");
                    }

                    Assert.That(walked, Is.LessThan(250f), $"{site.Id}: never arrives, going {(outwards ? "out" : "home")} by {angle}");
                }
            }
        }

        /// <summary>No wide plain is left: from almost anywhere in the fields some rock or slope stands within sixty metres.</summary>
        [Test]
        public void TheOpenCountryIsBroken()
        {
            int spots = 0, plain = 0;
            for (var v = 60f; v < 700f; v += 20f)
            for (var u = 40f; u < 960f; u += 20f)
            {
                if (_field.Nearest(u, v).LakeDistance < 10f) continue;
                spots++;
                var near = false;
                for (var r = 5f; r <= 60f && !near; r += 5f)
                for (var a = 0; a < 16 && !near; a++)
                {
                    float x = u + Mathf.Cos(a * Mathf.PI / 8f) * r, y = v + Mathf.Sin(a * Mathf.PI / 8f) * r;
                    near = _field.Contains(x, y) && _field.Nearest(x, y).Water == WaterKind.None && _field.NormalY(x, y) < 0.8f;
                }

                if (!near) plain++;
            }

            Assert.That(plain / (float)spots, Is.LessThan(0.1f), $"{plain} of {spots} spots are in the middle of a plain");
        }

        [Test]
        public void SitesStandOnOpenFirmGroundOffTheRoads()
        {
            var sites = ValleySites.Of(_data.id);
            Assert.That(sites.Count, Is.GreaterThan(40));
            foreach (var site in sites)
            {
                var name = $"{site.Kind} ({site.U}, {site.V})";
                var s = _terrain.Sample(site.U, site.V);
                Assert.That(s.PathDistance, Is.GreaterThan(2.9f), name + " blocks a road");
                if (!site.Shore)
                {
                    Assert.That(s.Water, Is.EqualTo(WaterKind.None), name + " is in the water");
                    Assert.That(_field.NormalY(site.U, site.V), Is.GreaterThan(0.94f), name + " is on a slope");
                }
                foreach (var camp in Zeldexile.Domain.GoblinCampSites.Of(_data.id))
                    Assert.That(P2.Distance(new P2(site.U, site.V), new P2(camp.U, camp.V)), Is.GreaterThan(site.Clearing + 12f), name + " is inside a goblin camp");
                foreach (var other in sites)
                    if (other != site && other.Kind != ValleySiteKind.Jaguar && !AtTheGate(site, other) && !AtTheGate(other, site))
                        Assert.That(P2.Distance(new P2(site.U, site.V), new P2(other.U, other.V)), Is.GreaterThan(Math.Max(site.Clearing, other.Clearing)), name + " overlaps " + other.Kind);
            }
        }

        [Test]
        public void TheRoadPassesTheFirstCampFree()
        {
            foreach (var lamp in Encampment.Lamps)
            {
                float u = Encampment.U + lamp.East, v = Encampment.V + lamp.North;
                Assert.That(_terrain.Sample(u, v).PathDistance, Is.GreaterThan(2.9f), $"The lamp at {u}, {v} is on the road.");
            }
        }

        /// <summary>Nobody has to walk around a jar: not on the road, not on the trodden paths, not at the feet of who works there.</summary>
        [Test]
        public void TheJarsOfTheFirstCampStandOutOfTheWay()
        {
            var jars = Encampment.Jars;
            Assert.That(new HashSet<string>(System.Array.ConvertAll(jars, j => j.model)).Count, Is.EqualTo(4), "Every jar of the set stands somewhere.");
            for (var i = 0; i < jars.Length; i++)
            {
                float east = jars[i].at.East, north = jars[i].at.North, u = Encampment.U + east, v = Encampment.V + north;
                var name = $"{jars[i].model} at {east:0.0}, {north:0.0}";
                Assert.That(_terrain.Sample(u, v).PathDistance, Is.GreaterThan(2.9f), name + " is on the road");
                Assert.That(_field.NormalY(u, v), Is.GreaterThan(0.99f), name + " would not stand still");
                foreach (var (e0, n0, e1, n1, half) in Encampment.Trodden)
                {
                    float dx = e1 - e0, dn = n1 - n0, t = Math.Max(0f, Math.Min(1f, ((east - e0) * dx + (north - n0) * dn) / (dx * dx + dn * dn)));
                    Assert.That(P2.Distance(new P2(east, north), new P2(e0 + dx * t, n0 + dn * t)), Is.GreaterThan(half + 0.25f), name + " is on a path");
                }
                foreach (var who in Zeldexile.Domain.Villagers.All)
                foreach (var hour in who.Day)
                foreach (var post in hour.Posts)
                    Assert.That(P2.Distance(new P2(u, v), new P2(post.U, post.V)), Is.GreaterThan(0.8f), $"{name} is at the feet of {who.Id}");
                for (var k = 0; k < i; k++)
                    Assert.That(P2.Distance(new P2(east, north), new P2(jars[k].at.East, jars[k].at.North)), Is.GreaterThan(0.44f), name + " touches another");
            }
        }

        /// <summary>The lamp of the road stands on the edge of the first camp, on purpose.</summary>
        private static bool AtTheGate(ValleySite lamp, ValleySite camp) =>
            lamp.Kind == ValleySiteKind.Lamp && camp.Kind == ValleySiteKind.Encampment && P2.Distance(new P2(lamp.U, lamp.V), new P2(camp.U, camp.V)) > 14f;

        /// <summary>Under every wall the ground is level: no gap below the stones, no hill inside the parlour.</summary>
        [Test]
        public void HousesStandOnLevelDryGroundClearOfEverything()
        {
            var houses = BuildingSites.Of(_data.id);
            int taverns = 0, manors = 0;
            foreach (var house in houses)
            {
                if (house.Kind == BuildingKind.Tavern) taverns++;
                if (house.Kind == BuildingKind.Manor) manors++;
                var middle = _field.Height(house.U, house.V);
                for (var x = -1f; x <= 1f; x += 0.25f)
                for (var z = -1f; z <= 1f; z += 0.25f)
                {
                    var p = house.At(x * house.Width * 0.5f, z * house.Depth * 0.5f);
                    Assert.That(_terrain.Sample(p.u, p.v).Water, Is.EqualTo(WaterKind.None), house.Name + " is in the water");
                    Assert.That(_field.Height(p.u, p.v), Is.EqualTo(middle).Within(0.06f), $"{house.Name} stands on a slope at {x}, {z}");
                }
                foreach (var other in houses)
                    if (other != house) Assert.That(P2.Distance(new P2(house.U, house.V), new P2(other.U, other.V)), Is.GreaterThan(house.Clearing + other.Clearing - 4f), house.Name + " touches " + other.Name);
                foreach (var site in ValleySites.Of(_data.id))
                {
                    house.Local(site.U, site.V, out var x, out var z);
                    Assert.That(Math.Abs(x) < house.Width * 0.5f + 1.5f && Math.Abs(z) < house.Depth * 0.5f + 1.5f, Is.False, $"{site.Kind} ({site.U}, {site.V}) is in the way of {house.Name}");
                }
                foreach (var camp in Zeldexile.Domain.GoblinCampSites.Of(_data.id))
                    Assert.That(P2.Distance(new P2(house.U, house.V), new P2(camp.U, camp.V)), Is.GreaterThan(house.Clearing + 25f), house.Name + " has goblins for neighbours");
            }
            Assert.That(taverns, Is.GreaterThanOrEqualTo(3));
            Assert.That(manors, Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void NothingGrowsThroughAFloorNorInTheCourtOfTheRuins()
        {
            var layers = ScatterCatalog.Default();
            foreach (var i in new Scatterer(_terrain, _field, layers, Scatterer.ReservesOf(_data)).Run())
            {
                foreach (var house in BuildingSites.Of(_data.id))
                {
                    house.Local(i.U, i.V, out var x, out var z);
                    Assert.That(Math.Abs(x) < house.Width * 0.5f && Math.Abs(z) < house.Depth * 0.5f, Is.False, $"{layers[i.Layer].Id} grows inside {house.Name}");
                }
                if (layers[i.Layer].Radius > 0f)
                    Assert.That(P2.Distance(new P2(i.U, i.V), new P2(RuinSites.U, RuinSites.V)), Is.GreaterThan(15f), $"{layers[i.Layer].Id} stands in the ruins");
            }
        }

        /// <summary>Every place has a drawing on the map and every plank points to a place that is really there.</summary>
        [Test]
        public void SignpostsPointToRealPlaces()
        {
            foreach (var house in BuildingSites.Of(_data.id))
                Assert.That(Array.Exists(_data.landmarks, l => l.name == house.Name && P2.Distance(new P2(l.u, l.v), new P2(house.U, house.V)) < 1f), house.Name + " is not on the map");
            foreach (var name in new[] { LapaSite.Name, RuinSites.Name })
                Assert.That(Array.Exists(_data.landmarks, l => l.name == name), name + " is not on the map");

            var posts = 0;
            foreach (var site in ValleySites.Of(_data.id))
            {
                if (site.Kind != ValleySiteKind.Signpost) continue;
                posts++;
                var planks = Signage.At(_data, site.U, site.V);
                Assert.That(planks.Count, Is.InRange(3, 4), $"Signpost at {site.U}, {site.V}");
                foreach (var plank in planks)
                {
                    double a = plank.Bearing * Math.PI / 180.0;
                    float u = site.U + (float)Math.Sin(a) * plank.Distance, v = site.V + (float)Math.Cos(a) * plank.Distance;
                    var there = Array.Exists(_data.landmarks, l => l.name == plank.Name && P2.Distance(new P2(l.u, l.v), new P2(u, v)) < 1f)
                        || Array.Exists(_data.pois, l => l.name == plank.Name && P2.Distance(new P2(l.u, l.v), new P2(u, v)) < 1f)
                        || Array.Exists(Signage.Ways, l => l.Region == _data.id && l.Name == plank.Name && P2.Distance(new P2(l.U, l.V), new P2(u, v)) < 1f);
                    Assert.That(there, plank + " leads nowhere");
                }
            }
            Assert.That(posts, Is.GreaterThan(9));
            Assert.That(new Signage.Plank { Name = "X", Bearing = 359f, Distance = 94f }.ToString(), Is.EqualTo("Norte: X, 90 m"));
        }

        /// <summary>The owner asked for a few gatherings of fireflies, not a valley full of them.</summary>
        [Test]
        public void FirefliesKeepToAFewGatherings()
        {
            var foci = FireflyFoci.Find(_field);
            Assert.That(foci.Count, Is.InRange(5, 16));
            for (var i = 0; i < foci.Count; i++)
            {
                Assert.That(foci[i].Count, Is.LessThanOrEqualTo(30));
                for (var j = 0; j < i; j++)
                    Assert.That(P2.Distance(new P2(foci[i].U, foci[i].V), new P2(foci[j].U, foci[j].V)), Is.GreaterThanOrEqualTo(FireflyFoci.Apart - 0.1f));
            }
        }

        /// <summary>One can still wade in from the beach; past the shelf the lake is truly deep.</summary>
        [Test]
        public void TheLakeIsDeepBehindAShelfToWadeOn()
        {
            float deepest = 0f, shelf = 0f;
            for (var j = 0; j < _field.CountV; j++)
            for (var i = 0; i < _field.CountU; i++)
            {
                ref var s = ref _field.At(i, j);
                if (s.Water != WaterKind.Lake) continue;
                deepest = Math.Max(deepest, -s.H);
                if (s.Beach > 0.6f && s.LakeDistance > -7f) shelf = Math.Max(shelf, -s.H);
            }
            TestContext.WriteLine($"deepest {deepest:F1} m, beach shelf {shelf:F1} m");
            Assert.That(deepest, Is.InRange(36f, 42f));
            Assert.That(shelf, Is.LessThan(1.6f), "The beach drops off right at the shore.");
        }

        [Test]
        public void LakeSitesRestOnTheBedAndStayUnderwater()
        {
            var sites = LakeSites.For(_data.id);
            Assert.That(sites.Count, Is.GreaterThan(50));
            foreach (var site in sites)
            {
                var name = $"{site.Kind} ({site.U}, {site.V})";
                Assert.That(_terrain.Sample(site.U, site.V).Water, Is.EqualTo(WaterKind.Lake), name + " is out of the lake");
                var tall = site.Kind == LakeSiteKind.BellTower ? 14.7f : site.Kind == LakeSiteKind.Needle ? 9f : site.Kind == LakeSiteKind.RockArch ? 8f : site.Kind == LakeSiteKind.Guardian ? 4f : 1.8f;
                Assert.That(-_field.Height(site.U, site.V) - tall * site.Scale, Is.GreaterThan(0.4f), name + " breaks the surface");
                foreach (var other in sites)
                    if (other != site && site.Footprint > 2f && other.Footprint > 2f && !(site.Kind == LakeSiteKind.Wall || other.Kind == LakeSiteKind.Wall))
                        Assert.That(P2.Distance(new P2(site.U, site.V), new P2(other.U, other.V)), Is.GreaterThan(Math.Max(site.Footprint, other.Footprint)), name + " stands inside " + other.Kind);
            }
        }

        [OneTimeSetUp]
        public void Bake()
        {
            _data = LoadVale();
            _terrain = new RegionTerrain(_data);
            _field = new HeightField(_terrain);
        }

        [Test]
        public void EnvelopeIsOneSquareKilometerOnTheGrid()
        {
            Assert.That(_data.sizeU, Is.EqualTo(1000f));
            Assert.That(_data.sizeV, Is.EqualTo(1000f));
            Assert.That((_field.CountU - 1) * _field.Cell, Is.EqualTo(1000f).Within(1e-3f));
            Assert.That((_field.CountV - 1) * _field.Cell, Is.EqualTo(1000f).Within(1e-3f));
            Assert.That(WorldGrid.DefaultSectorSize % _data.cellSize, Is.EqualTo(0f), "Cells must tile a sector exactly.");
            Assert.That(_data.originX % WorldGrid.DefaultSectorSize, Is.EqualTo(0f));
            Assert.That(_data.originZ % WorldGrid.DefaultSectorSize, Is.EqualTo(0f));
        }

        [Test]
        public void SectorIdsAreStableAndAcceptNegativeCoordinates()
        {
            var grid = new WorldGrid();
            Assert.That(grid.SectorAt(0f, 0f).Id, Is.EqualTo("s0_0"));
            Assert.That(grid.SectorAt(999.9f, 999.9f).Id, Is.EqualTo("s4_4"));
            Assert.That(grid.SectorAt(-0.1f, 250f).Id, Is.EqualTo("s-1_1"));
            Assert.That(grid.SectorAt(-200f, -200.1f).Id, Is.EqualTo("s-1_-2"));
            Assert.That(SectorCoord.TryParse("s-3_12", out var c) && c.X == -3 && c.Z == 12, Is.True);
        }

        [Test]
        public void AtlasRegistersTwentyFiveSectorsAndOpenNeighbors()
        {
            var atlas = new WorldAtlas(new WorldGrid());
            atlas.Add(_data);
            var sectors = new List<SectorCoord>(atlas.SectorsOf(_data));
            Assert.That(sectors.Count, Is.EqualTo(25));
            Assert.That(atlas.RegionAt(new SectorCoord(2, 2)), Is.SameAs(_data));
            var open = new List<SectorCoord>(atlas.OpenNeighbors(_data));
            Assert.That(open, Does.Contain(new SectorCoord(2, 5)), "North side can grow.");
            Assert.That(open, Does.Contain(new SectorCoord(-1, 3)), "West side can grow into negative sectors.");
            Assert.That(open.Count, Is.EqualTo(20));
        }

        [Test]
        public void ANorthNeighborJoinsWithoutSeamOrMovingAnything()
        {
            var atlas = new WorldAtlas(new WorldGrid());
            atlas.Add(_data);
            var scatterBefore = new Scatterer(_terrain, _field, ScatterCatalog.Default(), null).Run();

            // A test region north of the valley: flat-ish ground, different seed and lake level.
            var north = new RegionData
            {
                id = "teste_norte", seed = 99, originX = 0f, originZ = 1000f, sizeU = 1000f, sizeV = 400f,
                lakeLevel = 35f, cellSize = 2.5f, lake = null,
                relief = new ReliefData { baseHeight = 40f, rollAmplitude = 3f, edgeBand = 60f },
                hills = new[] { new HillData { id = "x", u = 500f, v = 300f, radius = 200f, height = 30f } }
            };
            atlas.Add(north);
            Assert.That(atlas.RegionAt(new SectorCoord(2, 5)), Is.SameAs(north));
            Assert.Throws<InvalidOperationException>(() => atlas.Add(new RegionData { id = "sobreposta", originX = 800f, originZ = 800f, sizeU = 400f, sizeV = 400f }));

            // The contract: an existing region answers for every point of its own border, corners included.
            float? ValeEdge(float x, float z)
            {
                var u = x - _data.originX;
                var v = z - _data.originZ;
                if (u < 0f || v < 0f || u > _data.sizeU || v > _data.sizeV) return null;
                return _field.WorldY(u, v);
            }

            var northField = new HeightField(new RegionTerrain(north, ValeEdge));
            var top = _field.CountV - 1;
            for (var i = 0; i < _field.CountU; i++)
            {
                var vale = _data.lakeLevel + _field.At(i, top).H;
                var other = north.lakeLevel + northField.At(i, 0).H;
                Assert.That(other, Is.EqualTo(vale).Within(1e-3f), $"Seam at x = {i * _field.Cell}");
            }

            // The valley's objects and ids did not change.
            var scatterAfter = new Scatterer(_terrain, _field, ScatterCatalog.Default(), null).Run();
            Assert.That(scatterAfter.Count, Is.EqualTo(scatterBefore.Count));
            for (var k = 0; k < scatterBefore.Count; k += 97)
            {
                Assert.That(scatterAfter[k].U, Is.EqualTo(scatterBefore[k].U));
                Assert.That(scatterAfter[k].V, Is.EqualTo(scatterBefore[k].V));
            }
        }

        [Test]
        public void StreamsNeverRunUphillAndMeetTheLakeAtItsLevel()
        {
            for (var i = 0; i < _terrain.StreamCount; i++)
            {
                var line = _terrain.StreamLineOf(i);
                var previous = float.MaxValue;
                for (var s = 0f; s <= line.Length; s += 1f)
                {
                    var ws = _terrain.StreamSurface(i, s, out _, out _);
                    Assert.That(ws, Is.LessThanOrEqualTo(previous + 1e-3f), $"{_terrain.StreamDataOf(i).id} rises at s = {s}");
                    previous = ws;
                }

                var d = _terrain.StreamDataOf(i);
                if (d.feedsLake) Assert.That(_terrain.StreamSurface(i, line.Length, out _, out _), Is.EqualTo(0f).Within(0.01f));
                if (d.leavesLake) Assert.That(_terrain.StreamSurface(i, 0f, out _, out _), Is.EqualTo(0f).Within(0.01f));
            }
        }

        /// <summary>The middle of a channel is water from end to end: no bar of sand cuts a stream in two.</summary>
        [Test]
        public void NoSandCrossesTheStreams()
        {
            var dry = new List<string>();
            for (var i = 0; i < _terrain.StreamCount; i++)
            {
                var line = _terrain.StreamLineOf(i);
                for (var s = 1f; s < line.Length - 1f; s += 0.5f)
                {
                    var p = line.At(s, out var dir);
                    if (!_field.Contains(p.u, p.v) || _field.Nearest(p.u, p.v).LakeDistance < 1f) continue;
                    var ws = _terrain.StreamSurface(i, s, out var width, out _);
                    var before = _terrain.StreamSurface(i, s - 2f, out _, out _);
                    var after = _terrain.StreamSurface(i, s + 2f, out _, out _);
                    for (var r = -0.6f; r <= 0.61f; r += 0.3f)
                    {
                        var q = p + dir.Left * (width * 0.5f * r);
                        var over = _field.Height(q.u, q.v) - ws;
                        if (over > 0.02f)
                            dry.Add(FormattableString.Invariant($"{_terrain.StreamDataOf(i).id};{s:F1};{r:F1};{p.u:F1};{p.v:F1};{over:F2};{before - ws:F2};{ws - after:F2}"));
                    }
                }
            }
            var folder = Path.Combine(Application.dataPath, "..", "Logs", "vale");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "riachos-secos.csv"), dry);
            Assert.That(dry.Count, Is.EqualTo(0), "sand above the water, see Logs/vale/riachos-secos.csv");
        }

        [Test]
        public void StreamsAreSunkIntoTheirBanks()
        {
            for (var i = 0; i < _terrain.StreamCount; i++)
            {
                var line = _terrain.StreamLineOf(i);
                var dry = 0;
                var total = 0;
                for (var s = 4f; s <= line.Length - 4f; s += 4f)
                {
                    var p = line.At(s, out var dir);
                    if (_field.Nearest(p.u, p.v).LakeDistance < 4f) continue;
                    var ws = _terrain.StreamSurface(i, s, out var width, out _);
                    var side = dir.Left * (width * 0.5f + 3f);
                    var l = _field.Height(p.u + side.u, p.v + side.v);
                    var r = _field.Height(p.u - side.u, p.v - side.v);
                    total++;
                    if (Mathf.Min(l, r) < ws + 0.15f) dry++;
                }

                // Junctions with another stream or a fall's lip may dip below the water line for a sample or two.
                Assert.That(dry, Is.LessThanOrEqualTo(Mathf.Max(2, total / 15)), $"{_terrain.StreamDataOf(i).id}: {dry}/{total} samples where a bank is under the water");
            }
        }

        [Test]
        public void PathsAreGradedAndDry()
        {
            for (var i = 0; i < _terrain.PathCount; i++)
            {
                var line = _terrain.PathLineOf(i);
                var data = _terrain.PathDataOf(i);
                var prev = float.NaN;
                var steepest = 0f;
                var wet = 0;
                for (var s = 0f; s <= line.Length; s += 2f)
                {
                    var p = line.At(s, out _);
                    if (OnBridge(p)) { prev = float.NaN; continue; }
                    var h = _field.Height(p.u, p.v);
                    if (!float.IsNaN(prev)) steepest = Mathf.Max(steepest, Mathf.Abs(h - prev) / 2f);
                    prev = h;
                    if (_field.Nearest(p.u, p.v).Water != WaterKind.None) wet++;
                }

                // Access paths may ford a stream; the rest stay dry. Main circuit under ~16 degrees, hill trails under ~17.
                var limit = data.kind == "acesso" ? 0.4f : data.kind == "secundaria" ? 0.31f : 0.29f;
                Assert.That(steepest, Is.LessThan(limit), $"{data.id}: steepest step {Mathf.Atan(steepest) * Mathf.Rad2Deg:0.0} degrees");
                if (data.kind != "acesso") Assert.That(wet, Is.EqualTo(0), $"{data.id} goes through water");
            }
        }

        [Test]
        public void BridgesClearTheWaterAndMeetTheirPaths()
        {
            Assert.That(_terrain.Bridges.Count, Is.GreaterThanOrEqualTo(3));
            foreach (var b in _terrain.Bridges)
            {
                Assert.That(b.StreamId, Is.Not.Null, $"{b.Data.id} crosses no stream");
                Assert.That(b.Deck - 0.35f - b.WaterSurface, Is.GreaterThanOrEqualTo(b.Data.clearance - 0.01f), b.Data.id);
                Assert.That(b.Data.width, Is.InRange(2.5f, 4f), b.Data.id);
                foreach (var end in new[] { b.A, b.B })
                    Assert.That(Mathf.Abs(_field.Height(end.u, end.v) - b.Deck), Is.LessThan(0.5f), $"{b.Data.id}: step at its end {end}");
            }
        }

        [Test]
        public void CoverIsCloseToThePlan()
        {
            var cover = CoverStats.Measure(_field);
            TestContext.WriteLine($"campo {cover[0]:P1}, bosque {cover[1]:P1}, pomar {cover[2]:P1}, água {cover[3]:P1}, rocha {cover[4]:P1}");
            Assert.That(cover[(int)Cover.Meadow], Is.InRange(0.38f, 0.56f));
            Assert.That(cover[(int)Cover.Forest], Is.InRange(0.15f, 0.25f));
            Assert.That(cover[(int)Cover.Orchard], Is.InRange(0.10f, 0.20f));
            Assert.That(cover[(int)Cover.Water], Is.InRange(0.08f, 0.14f));
            Assert.That(cover[(int)Cover.Rock], Is.InRange(0.12f, 0.24f));
        }

        [Test]
        public void ScatterIsDeterministicWithStableIds()
        {
            var a = new Scatterer(_terrain, _field, ScatterCatalog.Default(), null);
            var b = new Scatterer(_terrain, _field, ScatterCatalog.Default(), null);
            var ra = a.Run();
            var rb = b.Run();
            Assert.That(ra.Count, Is.EqualTo(rb.Count));
            Assert.That(ra.Count, Is.GreaterThan(20000));
            var ids = new HashSet<string>();
            foreach (var i in ra) Assert.That(ids.Add(a.IdOf(i)), Is.True, "Duplicated id " + a.IdOf(i));
            Assert.That(a.IdOf(ra[123]), Is.EqualTo(b.IdOf(rb[123])));
        }

        /// <summary>The owner asked for at least twenty kinds of tree, more of them, and none standing in rows.</summary>
        [Test]
        public void TheValleyGrowsManyKindsOfTreeAndNoneInRows()
        {
            var layers = ScatterCatalog.Default();
            var scatter = new Scatterer(_terrain, _field, layers, Scatterer.ReservesOf(_data)).Run();
            var count = new Dictionary<string, int>();
            var trees = new List<ScatterInstance>();
            foreach (var i in scatter)
            {
                var id = layers[i.Layer].Id;
                if (!ScatterCatalog.IsTree(id)) continue;
                count[id] = count.TryGetValue(id, out var n) ? n + 1 : 1;
                trees.Add(i);
            }

            foreach (var kind in count.OrderByDescending(k => k.Value)) TestContext.WriteLine($"{kind.Key} {kind.Value}");
            foreach (var id in ScatterCatalog.Trees) Assert.That(count.TryGetValue(id, out var n) ? n : 0, Is.GreaterThanOrEqualTo(25), id);
            Assert.That(ScatterCatalog.Trees.Length, Is.GreaterThanOrEqualTo(20));
            Assert.That(trees.Count, Is.GreaterThan(4000));

            // On a grid, however shaken, each tree sits in the same part of its own square: here every part is as likely.
            foreach (var layer in layers)
            {
                if (!ScatterCatalog.IsTree(layer.Id) || count[layer.Id] < 150) continue;
                var bins = new int[25];
                foreach (var i in trees)
                {
                    if (layers[i.Layer] != layer) continue;
                    var fu = i.U / layer.Spacing - (float)Math.Floor(i.U / layer.Spacing);
                    var fv = i.V / layer.Spacing - (float)Math.Floor(i.V / layer.Spacing);
                    bins[Math.Min(4, (int)(fu * 5f)) * 5 + Math.Min(4, (int)(fv * 5f))]++;
                }

                foreach (var b in bins) Assert.That(b / (float)count[layer.Id], Is.LessThan(0.11f), layer.Id + " stands in rows");
            }

            // No two trunks grow into each other, whatever their kind.
            for (var a = 0; a < trees.Count; a++)
            for (var b = a + 1; b < trees.Count; b++)
            {
                float du = trees[a].U - trees[b].U, dv = trees[a].V - trees[b].V;
                var apart = layers[trees[a].Layer].Radius * trees[a].Scale + layers[trees[b].Layer].Radius * trees[b].Scale;
                if (du * du + dv * dv < apart * apart)
                    Assert.Fail($"{layers[trees[a].Layer].Id} and {layers[trees[b].Layer].Id} grow into each other at ({trees[a].U:0},{trees[a].V:0})");
            }

            // Coconut palms keep to the lake; the old forest, the flowering groves and the tall grass exist.
            foreach (var i in trees)
                if (layers[i.Layer].Id == ScatterCatalog.CoconutPalm)
                    Assert.That(_field.Nearest(i.U, i.V).LakeDistance, Is.LessThan(75f), $"A coconut palm far from the lake at ({i.U:0},{i.V:0})");
            float jungle = 0f, blossom = 0f, grass = 0f, palms = 0f;
            for (var v = 5f; v < _data.sizeV; v += 10f)
            for (var u = 5f; u < _data.sizeU; u += 10f)
            {
                var s = _field.Nearest(u, v);
                jungle += s.Jungle;
                blossom += s.Blossom;
                grass += s.TallGrass;
                palms += s.Palms;
            }

            Assert.That(jungle * 100f, Is.GreaterThan(30000f), "m2 of dense forest");
            Assert.That(blossom * 100f, Is.GreaterThan(10000f), "m2 of flowering grove");
            Assert.That(grass * 100f, Is.GreaterThan(15000f), "m2 of tall grass");
            Assert.That(palms * 100f, Is.GreaterThan(5000f), "m2 of palm grove");
        }

        /// <summary>The modelled stones come in groups, off the roads and away from whoever lives there, and move nothing that already grew.</summary>
        [Test]
        public void OutcropsFillTheValleyAndMoveNothing()
        {
            var layers = ScatterCatalog.Default();
            var reserves = Scatterer.ReservesOf(_data);
            var all = new Scatterer(_terrain, _field, layers, reserves).Run();
            var before = new Scatterer(_terrain, _field, layers.Where(l => !l.Grouped).ToArray(), reserves).Run();
            for (var i = 0; i < before.Count; i++)
                Assert.That((all[i].U, all[i].V, all[i].Yaw, all[i].Scale), Is.EqualTo((before[i].U, before[i].V, before[i].Yaw, before[i].Scale)));
            var stones = all.Skip(before.Count).ToList();
            Assert.That(stones.Count, Is.InRange(900, 2200));
            Assert.That(stones.Select(s => s.Variant).Distinct().Count(), Is.EqualTo(StoneGroups.Stones.Length), "Every stone is used.");
            foreach (var s in stones)
            {
                var shape = StoneGroups.Stones[s.Variant];
                var reach = shape.Reach * s.Scale;
                var at = new P2(s.U, s.V);
                var where = $"{shape.Name} at ({s.U:0},{s.V:0})";
                var here = _field.Nearest(s.U, s.V);
                Assert.That(here.Water, Is.EqualTo(WaterKind.None), where);
                Assert.That(here.PathDistance - Scatterer.PathHalfWidth(here.PathKind) - reach, Is.GreaterThan(1f), where + " is on a road");
                Assert.That(s.Sink, Is.InRange(0f, shape.Height * s.Scale * 0.5f), where);
                foreach (var r in reserves) if (!r.Sky) Assert.That(P2.Distance(at, r.Center), Is.GreaterThan(r.Radius + reach - 0.01f), where + " is on kept ground");
                foreach (var h in Zeldexile.Domain.HiddenSites.Of(_data.id)) Assert.That(P2.Distance(at, new P2(h.U, h.V)), Is.GreaterThan(8f), where);
            }
        }

        [Test]
        public void SolidObjectsKeepOffPathsAndBridges()
        {
            var layers = ScatterCatalog.Default();
            var scatter = new Scatterer(_terrain, _field, layers, null).Run();
            foreach (var i in scatter)
            {
                var layer = layers[i.Layer];
                if (layer.Radius <= 0f) continue;
                var s = _field.Nearest(i.U, i.V);
                var clear = s.PathDistance - Scatterer.PathHalfWidth(s.PathKind) - layer.Radius * i.Scale;
                Assert.That(clear, Is.GreaterThan(0.5f), $"{layer.Id} at ({i.U:0},{i.V:0}) overlaps a path");
            }
        }

        [Test]
        public void SpawnIsFlatDryAndOnThePath()
        {
            var s = _field.Nearest(_data.spawn.u, _data.spawn.v);
            Assert.That(s.Water, Is.EqualTo(WaterKind.None));
            Assert.That(_field.NormalY(_data.spawn.u, _data.spawn.v), Is.GreaterThan(0.95f));
            Assert.That(s.PathDistance, Is.LessThan(6f));
        }

        /// <summary>Every coordinate ever written depends on this: the Central Bridge is 0, 0, 100.</summary>
        [Test]
        public void MilestoneZeroIsTheMiddleOfTheCentralBridge()
        {
            foreach (var b in _terrain.Bridges)
            {
                if (b.Data.id != "ponte_central") continue;
                var mid = P2.Lerp(b.A, b.B, 0.5f);
                var up = _data.lakeLevel + b.Deck;
                var cds = WorldCoords.FromEngine(_data.originX + mid.u, up, _data.originZ + mid.v, 0f);
                Assert.That(cds.X, Is.EqualTo(0f).Within(0.01f));
                Assert.That(cds.Y, Is.EqualTo(0f).Within(0.01f));
                Assert.That(cds.Z.Value, Is.EqualTo(100f).Within(0.01f), $"deck at engine height {up:F4}");
                return;
            }
            Assert.Fail("The Central Bridge is gone.");
        }

        [Test]
        public void CoordinatesReadAndWrite()
        {
            string Read(string text) => Cds.TryParse(text, out var c) ? c.ToString() : null;
            Assert.That(Read("10,15,8,35"), Is.EqualTo("10.00, 15.00, 8.00, 35.0"));
            Assert.That(Read(" -10.5, 15 , 8 "), Is.EqualTo("-10.50, 15.00, 8.00"));
            Assert.That(Read("10 -15"), Is.EqualTo("10.00, -15.00"));
            Assert.That(Read("vector4(1.5, 2.0, 103.25, -90)"), Is.EqualTo("1.50, 2.00, 103.25, 270.0"));
            Assert.That(Read("vec3(1, 2, 3)"), Is.EqualTo("1.00, 2.00, 3.00"));
            Assert.That(Read("0,0,100,360"), Is.EqualTo("0.00, 0.00, 100.00, 0.0"));
            foreach (var wrong in new[] { "", "10", "1,2,3,4,5", "a,b", "1,,2", "1,2,x", "1e9,0" }) Assert.That(Read(wrong), Is.Null, wrong);

            var c = WorldCoords.FromEngine(500f, 60f, 400f, -1f);
            Assert.That(c.Y, Is.LessThan(0f), "South of the bridge");
            Assert.That(c.X, Is.GreaterThan(0f), "East of the bridge");
            Assert.That(WorldCoords.EngineX(c), Is.EqualTo(500f).Within(1e-3f));
            Assert.That(WorldCoords.EngineZ(c), Is.EqualTo(400f).Within(1e-3f));
            Assert.That(WorldCoords.EngineY(c.Z.Value), Is.EqualTo(60f).Within(1e-3f));
            Assert.That(c.H.Value, Is.EqualTo(1f).Within(1e-3f));
            // As in FiveM, headings turn counterclockwise: the engine's east (yaw 90) is written 270.
            Assert.That(WorldCoords.FromEngine(0f, 0f, 0f, 90f).H.Value, Is.EqualTo(270f).Within(1e-3f));
            Assert.That(WorldCoords.EngineYaw(270f), Is.EqualTo(90f).Within(1e-3f));
            Assert.That(WorldCoords.EngineYaw(0f), Is.EqualTo(0f).Within(1e-3f));
        }

        private static bool OnBridge(P2 p)
        {
            foreach (var b in _terrain.Bridges)
                if (RegionMath.SegmentDistance(p, b.A, b.B, out var t) < 2.5f && t > 0.01f && t < 0.99f)
                    return true;
            return false;
        }
    }
}
