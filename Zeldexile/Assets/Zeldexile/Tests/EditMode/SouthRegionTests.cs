using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The Mata da Juçara beside the valley, without running the game: the shared border, the size of land and sea, the
    /// beaches, the range that opens only at its two clefts, the roads and what is planted.
    /// </summary>
    public sealed class SouthRegionTests
    {
        private static RegionData _valley, _data;
        private static HeightField _host, _field;
        private static RegionTerrain _terrain;
        private static ShedField _shed;

        private static RegionData Load(string id) =>
            JsonUtility.FromJson<RegionData>(File.ReadAllText(Path.Combine(Application.dataPath, "Zeldexile/Resources/World/Regions/" + id + ".json")));

        [OneTimeSetUp]
        public void Raise()
        {
            _valley = Load(RegionIds.Valley);
            _data = Load(RegionIds.South);
            _host = new HeightField(new RegionTerrain(_valley));
            _terrain = RegionTerrain.Beside(_data, _host);
            _field = new HeightField(_terrain);
            _shed = ShedField.Of(_terrain, _field);
        }

        [Test]
        public void BothRegionsShareTheAtlasWithoutOverlap()
        {
            var atlas = new WorldAtlas(new WorldGrid());
            atlas.Add(_valley);
            atlas.Add(_data);
            Assert.That(atlas.SectorsOf(_valley).Count(), Is.EqualTo(25));
            Assert.That(atlas.SectorsOf(_data).Count(), Is.EqualTo(40), "1000 x 1500 m, starting in the middle of a row");
            Assert.That(atlas.RegionAt(atlas.Grid.SectorAt(500f, -10f)), Is.SameAs(_data));
            Assert.That(atlas.RegionAt(atlas.Grid.SectorAt(500f, 10f)), Is.SameAs(_valley));
        }

        [Test]
        public void TheSharedBorderIsTheSameOnEveryCorner()
        {
            Assert.That(_field.CountU, Is.EqualTo(_host.CountU));
            var top = _field.CountV - 1;
            for (var i = 0; i < _field.CountU; i++)
            {
                var north = _valley.lakeLevel + _host.At(i, 0).H;
                Assert.That(_data.lakeLevel + _field.At(i, top).H, Is.EqualTo(north).Within(1e-3f), $"x = {i * _field.Cell}");
                Assert.That(_field.MainDiagonal(i, top), Is.EqualTo(_host.MainDiagonal(i, 0)), "The triangles must alternate across the line.");
            }
        }

        [Test]
        public void OneSquareKilometreOfLandAndHalfOfSea()
        {
            int sea = 0, all = 0;
            for (var j = 0; j < _field.CountV - 1; j++)
            for (var i = 0; i < _field.CountU - 1; i++)
            {
                all++;
                if (_field.At(i, j).Water == WaterKind.Lake) sea++;
            }

            var cell = _field.Cell * _field.Cell / 1e6f;
            TestContext.WriteLine($"terra {(all - sea) * cell:0.000} km², mar {sea * cell:0.000} km²");
            Assert.That((all - sea) * cell, Is.InRange(0.95f, 1.05f));
            Assert.That(sea * cell, Is.InRange(0.45f, 0.55f));
        }

        /// <summary>Coming from the water on any of the three open sides, what one meets is mostly sand.</summary>
        [Test]
        public void TheEdgesAreBeach()
        {
            foreach (var side in new[] { "oeste", "leste", "sul" })
            {
                int sand = 0, shores = 0;
                for (var at = side == "sul" ? 220f : 420f; at <= (side == "sul" ? 760f : 1180f); at += 10f)
                for (var step = 0f; step < 700f; step += _field.Cell)
                {
                    var p = side == "oeste" ? new P2(step, at) : side == "leste" ? new P2(_data.sizeU - step, at) : new P2(at, step);
                    if (_field.Nearest(p.u, p.v).LakeDistance < 4f) continue;
                    shores++;
                    if (_field.Nearest(p.u, p.v).Sand > 0.5f) sand++;
                    break;
                }

                Assert.That(shores, Is.GreaterThan(30), side);
                Assert.That(sand / (float)shores, Is.GreaterThan(0.75f), $"{side}: {sand} of {shores} landings are sand");
            }
        }

        /// <summary>Everything that is not closed rock counts as passable here, however steep: a walker, a climber and a jumper at once.</summary>
        [Test]
        public void TheRangeOpensOnlyAtItsTwoClefts()
        {
            var clefts = _data.ranges[0].clefts;
            Assert.That(clefts.Length, Is.EqualTo(2));
            Assert.That(Crosses(), Is.True, "Nobody can go through.");
            Assert.That(Crosses(clefts[1]), Is.True, clefts[0].id + " alone does not let one through.");
            Assert.That(Crosses(clefts[0]), Is.True, clefts[1].id + " alone does not let one through.");
            Assert.That(Crosses(clefts[0], clefts[1]), Is.False, "The range leaks beside its clefts.");
        }

        private static bool Crosses(params CleftData[] plugged)
        {
            var plugs = plugged.Select(c => (new Polyline(c.points), c.floor + c.wall)).ToArray();
            bool Open(int i, int j)
            {
                if (_shed.Sheds(i, j)) return false;
                var p = new P2(i * _field.Cell, j * _field.Cell);
                // The plug stands in the narrows; the mouths may join the land beside them.
                return p.v > 1455f || p.v < 1310f || plugs.All(plug => plug.Item1.Nearest(p, out _) > plug.Item2);
            }

            var seen = new bool[_field.CountU, _field.CountV];
            var queue = new Queue<(int i, int j)>();
            void Enter(int i, int j)
            {
                if (i < 0 || j < 0 || i >= _field.CountU || j >= _field.CountV || seen[i, j] || !Open(i, j)) return;
                seen[i, j] = true;
                queue.Enqueue((i, j));
            }

            for (var i = 0; i < _field.CountU; i++) Enter(i, _field.CountV - 1);
            while (queue.Count > 0)
            {
                var (i, j) = queue.Dequeue();
                if (j * _field.Cell < 1230f) return true;
                for (var y = -1; y <= 1; y++) for (var x = -1; x <= 1; x++) Enter(i + x, j + y);
            }

            return false;
        }

        /// <summary>From anywhere on the closed rock there is a way out that never goes over the ridge.</summary>
        [Test]
        public void WhoeverLandsOnTheRangeIsShedToHisOwnSide()
        {
            int closed = 0, over = 0, held = 0;
            var worst = 0f;
            for (var j = 0; j < _field.CountV; j++)
            for (var i = 0; i < _field.CountU; i++)
            {
                if (!_shed.Sheds(i, j)) continue;
                closed++;
                P2 p = new P2(i * _field.Cell, j * _field.Cell), at = p;
                var side = _shed.SideOf(p.u, p.v);
                var steps = 0;
                var high = _field.At(i, j).H;
                var climb = 0f;
                var deep = high;
                while (_shed.Near(at.u, at.v) && _shed.Way(at.u, at.v, out var way, out _) && steps++ < 400)
                {
                    at += way * _field.Cell;
                    var h = _field.Bare(at.u, at.v);
                    deep = Mathf.Min(deep, h);
                    climb = Mathf.Max(climb, h - deep);
                }

                Assert.That(steps, Is.LessThan(400), $"No way out from {p}");
                if (climb > 3f) held++;
                worst = Mathf.Max(worst, climb);
                if (side != 0 && _shed.SideOf(at.u, at.v) == -side && _terrain.Ranges.All(r => !r.InCleft(at)))
                {
                    over++;
                    TestContext.WriteLine($"{p} -> {at}");
                }
            }

            TestContext.WriteLine($"{closed} cantos de rocha fechada, {over} saem do outro lado, {held} sobem mais de 3 m, maior subida no caminho {worst:0.0} m, maior buraco tapado {_shed.Filled:0.0} m");
            Assert.That(closed, Is.GreaterThan(5000));
            Assert.That(over, Is.EqualTo(0));
            // Straight steps cut a corner of the rock here and there; a real hollow would show from all around it.
            Assert.That(held, Is.LessThan(closed / 200), "Hollows deeper than a hop would hold him.");
            Assert.That(worst, Is.LessThan(6f));
        }

        [Test]
        public void TheRangeReachesBothEdgesOfTheWorld()
        {
            foreach (var i in new[] { 0, _field.CountU - 1 })
            {
                var thick = 0;
                for (var j = 0; j < _field.CountV; j++) if (_shed.Sheds(i, j)) thick++;
                Assert.That(thick * _field.Cell, Is.GreaterThan(60f), $"u = {i * _field.Cell}");
            }
        }

        [Test]
        public void RoadsAreGradedDryAndOpen()
        {
            for (var k = 0; k < _terrain.PathCount; k++)
            {
                var line = _terrain.PathLineOf(k);
                var data = _terrain.PathDataOf(k);
                var last = float.NaN;
                for (var s = 0f; s <= line.Length; s += 2f)
                {
                    var p = line.At(s, out _);
                    if (_terrain.Bridges.Any(b => RegionMath.SegmentDistance(p, b.A, b.B, out _) < 5f)) { last = float.NaN; continue; }
                    var h = _field.Height(p.u, p.v);
                    if (!float.IsNaN(last)) Assert.That(Mathf.Abs(h - last) / 2f, Is.LessThan(data.kind == "acesso" ? 0.4f : 0.31f), $"{data.id} at {p}");
                    last = h;
                    Assert.That(_shed.Near(p.u, p.v), Is.False, $"{data.id} runs into the closed rock at {p}");
                    if (data.kind != "acesso") Assert.That(_field.Nearest(p.u, p.v).Water, Is.EqualTo(WaterKind.None), $"{data.id} goes through water at {p}");
                }
            }
        }

        /// <summary>The road of the valley and the road of the cleft are one: same place, same width, same height.</summary>
        [Test]
        public void TheRoadGoesOnAcrossTheBorder()
        {
            var south = _data.paths.First(p => p.points[0].v >= _data.sizeV - 0.01f);
            var north = _valley.paths.First(p => p.points[p.points.Length - 1].v <= 0.01f);
            Assert.That(north.points[north.points.Length - 1].u, Is.EqualTo(south.points[0].u).Within(0.01f));
            Assert.That(north.width, Is.EqualTo(south.width));
            Assert.That(north.kind, Is.EqualTo(south.kind));
            Assert.That(north.meets && south.meets, "Both have to know that they are one road.");
            var u = south.points[0].u;
            for (var x = -3f; x <= 3f; x += 0.5f)
                Assert.That(_data.lakeLevel + _field.Bare(u + x, _data.sizeV), Is.EqualTo(_valley.lakeLevel + _host.Bare(u + x, 0f)).Within(2e-3f));
        }

        [Test]
        public void TheJungleCleftCanBeWalked()
        {
            var line = new Polyline(_data.ranges[0].clefts[1].points);
            var last = float.NaN;
            for (var s = 0f; s <= line.Length; s += 1.5f)
            {
                var p = line.At(s, out _);
                var h = _field.Height(p.u, p.v);
                if (!float.IsNaN(last)) Assert.That(Mathf.Abs(h - last) / 1.5f, Is.LessThan(0.8f), $"A step at {p}");
                last = h;
            }
        }

        [Test]
        public void NothingSolidGrowsOnTheRoadsOrInTheSea()
        {
            var layers = ScatterCatalog.Of(_data);
            var scatterer = new Scatterer(_terrain, _field, layers, Scatterer.ReservesOf(_data));
            var trees = 0;
            var ids = new HashSet<string>();
            foreach (var one in scatterer.Run())
            {
                Assert.That(ids.Add(scatterer.IdOf(one)), Is.True, "Duplicated id " + scatterer.IdOf(one));
                var layer = layers[one.Layer];
                if (!ScatterCatalog.IsTree(layer.Id)) continue;
                trees++;
                var s = _terrain.Sample(one.U, one.V);
                Assert.That(s.PathDistance, Is.GreaterThan(0f), $"{layer.Id} on a road at {one.U}, {one.V}");
                Assert.That(s.LakeDistance, Is.GreaterThan(-1f), $"{layer.Id} in the sea at {one.U}, {one.V}");
            }

            TestContext.WriteLine($"{trees} árvores");
            Assert.That(trees, Is.GreaterThan(5000), "The region is a forest.");
        }

        /// <summary>The valley has no sea and no range, so it plants exactly what it always planted.</summary>
        [Test]
        public void TheValleyKeepsItsOwnPlants()
        {
            Assert.That(ScatterCatalog.Of(_valley).Select(l => l.Id), Is.EqualTo(ScatterCatalog.Default().Select(l => l.Id)));
            Assert.That(ShedField.Of(new RegionTerrain(_valley), _host), Is.Null);
            Assert.That(_host.Samples.All(s => s.Sand == 0f && s.Barrier == 0f && s.Restinga == 0f));
        }

        /// <summary>The cleft of the jungle is found, not told: no place, sign or road carries its name.</summary>
        [Test]
        public void NobodyAnnouncesTheJungleCleft()
        {
            var cleft = _data.ranges[0].clefts[1];
            var told = new[] { _valley, _data }.SelectMany(d => d.pois.Select(p => p.name + p.note).Concat(d.landmarks.Select(l => l.name + l.note)).Concat(d.paths.Select(p => p.name)));
            foreach (var text in told) Assert.That(text, Does.Not.Contain("Caipora"));
            Assert.That(_data.paths.SelectMany(p => p.points).All(q => P2.Distance(q, cleft.points[3]) > 40f));
        }
    }
}
