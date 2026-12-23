using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The meetings of the roads as ground. The columns of a strip follow the wheels of its own road and cannot show marks
    /// that cross it, so where carts turn (RoadJunction) a fine square net lies on the terrain instead and the strips give
    /// way to it. The rows and diagonals of the net run along those of the terrain: it hugs the ground without a cut.
    /// </summary>
    internal sealed class RoadTangle
    {
        // Half of what a cart sweeps, and how far a strip still runs under the net before it ends.
        private const float Sweep = 1.30f, Margin = 0.4f;
        private const float Rim = 1.6f;

        private readonly RegionTerrain _terrain;
        private readonly HeightField _field;
        private readonly List<RoadJunction> _junctions;
        private readonly List<bool[]> _covers = new List<bool[]>();
        private readonly int[] _fromU, _fromV, _count;
        internal readonly List<RoadStrip> Near = new List<RoadStrip>(), Far = new List<RoadStrip>();

        internal RoadTangle(RegionTerrain terrain, HeightField field, List<RoadJunction> junctions)
        {
            _terrain = terrain;
            _field = field;
            _junctions = junctions;
            _fromU = new int[junctions.Count];
            _fromV = new int[junctions.Count];
            _count = new int[junctions.Count];
            for (var i = 0; i < junctions.Count; i++)
            {
                var j = junctions[i];
                _fromU[i] = Mathf.FloorToInt((j.Node.u - j.Outer) / RoadJunction.Step);
                _fromV[i] = Mathf.FloorToInt((j.Node.v - j.Outer) / RoadJunction.Step);
                _count[i] = Mathf.CeilToInt(j.Outer * 2f / RoadJunction.Step) + 1;
            }
        }

        private int Nearest(float u, float v)
        {
            var best = -1;
            var least = float.MaxValue;
            for (var i = 0; i < _junctions.Count; i++)
            {
                if (!_junctions[i].Holds(u, v)) continue;
                float du = u - _junctions[i].Node.u, dv = v - _junctions[i].Node.v, d = du * du + dv * dv;
                if (d >= least) continue;
                least = d;
                best = i;
            }

            return best;
        }

        /// <summary>The squares of the shared drawing that belong to a meeting, and how much (0..1).</summary>
        internal IEnumerable<(int, float)> Shares(int width, int height, float texel)
        {
            foreach (var j in _junctions)
            {
                int fromX = Mathf.Max(0, Mathf.FloorToInt((j.Node.u - j.Outer) / texel)), toX = Mathf.Min(width - 1, Mathf.CeilToInt((j.Node.u + j.Outer) / texel));
                int fromY = Mathf.Max(0, Mathf.FloorToInt((j.Node.v - j.Outer) / texel)), toY = Mathf.Min(height - 1, Mathf.CeilToInt((j.Node.v + j.Outer) / texel));
                for (var y = fromY; y <= toY; y++)
                for (var x = fromX; x <= toX; x++)
                    yield return (y * width + x, j.Share((x + 0.5f) * texel, (y + 0.5f) * texel));
            }
        }

        /// <summary>How much grass holds an island between the courses, 0 away from every meeting.</summary>
        internal float Grass(float u, float v)
        {
            var i = Nearest(u, v);
            if (i < 0) return 0f;
            _junctions[i].At(u, v, out _, out _, out var turf, out _);
            return turf * _junctions[i].Share(u, v);
        }

        internal void At(float u, float v, int seed, out float height, out float bed, out float turf, out float traffic)
        {
            var i = Nearest(u, v);
            if (i >= 0)
            {
                _junctions[i].At(u, v, out height, out bed, out turf, out traffic);
                return;
            }

            // Two roads side by side, far from where they part: beaten down, barely uneven.
            height = 0.036f + 0.017f * RegionMath.Noise(u / 1.9f, v / 1.9f, seed + 401) + 0.008f * RegionMath.Noise(u / 0.8f, v / 0.8f, seed + 402);
            bed = 0.30f;
            turf = traffic = 0f;
        }

        /// <summary>The squares of the shared drawing that the courses open, and how far their earth is there, in half widths.</summary>
        internal Dictionary<int, float> Open(int width, int height, float texel)
        {
            var opened = new Dictionary<int, float>();
            const float reach = 2.6f;
            foreach (var junction in _junctions)
            foreach (var course in junction.Courses)
                for (var n = 1; n < course.Length; n++)
                {
                    P2 a = course[n - 1], b = course[n];
                    var span = Sweep * reach;
                    int fromX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.u, b.u) - span) / texel)), toX = Mathf.Min(width - 1, Mathf.CeilToInt((Mathf.Max(a.u, b.u) + span) / texel));
                    int fromY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.v, b.v) - span) / texel)), toY = Mathf.Min(height - 1, Mathf.CeilToInt((Mathf.Max(a.v, b.v) + span) / texel));
                    for (var y = fromY; y <= toY; y++)
                    for (var x = fromX; x <= toX; x++)
                    {
                        var d = RegionMath.SegmentDistance(new P2((x + 0.5f) * texel, (y + 0.5f) * texel), a, b, out _) / Sweep;
                        if (d > reach) continue;
                        var i = y * width + x;
                        if (!opened.TryGetValue(i, out var known) || d < known) opened[i] = d;
                    }
                }

            return opened;
        }

        /// <summary>True well inside the net: what lies under it is not seen.</summary>
        internal bool Covers(float u, float v)
        {
            for (var i = 0; i < _covers.Count; i++)
            {
                int x = Mathf.FloorToInt(u / RoadJunction.Step) - _fromU[i], y = Mathf.FloorToInt(v / RoadJunction.Step) - _fromV[i];
                if (x >= 0 && y >= 0 && x < _count[i] && y < _count[i] && _covers[i][y * _count[i] + x]) return true;
            }

            return false;
        }

        /// <summary>Lays the nets once the drawing of all the roads is known.</summary>
        internal void Lay(RoadMap map, float lift)
        {
            var near = new RoadStrip[_junctions.Count];
            var far = new RoadStrip[_junctions.Count];
            var covers = new bool[_junctions.Count][];
            Parallel.For(0, _junctions.Count * 2, k =>
            {
                var i = k / 2;
                if (k % 2 == 0) near[i] = Net(i, RoadJunction.Step, map, lift, out covers[i]);
                else far[i] = Net(i, RoadJunction.Step * 2.5f, map, lift, out _);
            });
            _covers.AddRange(covers);
            for (var i = 0; i < near.Length; i++)
            {
                if (near[i].SoilFaces == 0) continue;
                Near.Add(near[i]);
                Far.Add(far[i]);
            }
        }

        private RoadStrip Net(int index, float step, RoadMap map, float lift, out bool[] covers)
        {
            var junction = _junctions[index];
            var strip = new RoadStrip("Encontro de estradas");
            var ground = new PathRibbonBuilder.GroundColors(_field);
            var each = Mathf.RoundToInt(_field.Cell / step);
            var fine = step <= RoadJunction.Step;
            int fromU = fine ? _fromU[index] : Mathf.FloorToInt((junction.Node.u - junction.Outer) / step), fromV = fine ? _fromV[index] : Mathf.FloorToInt((junction.Node.v - junction.Outer) / step);
            var count = fine ? _count[index] : Mathf.CeilToInt(junction.Outer * 2f / step) + 1;
            var corners = count + 1;
            var apart = new float[corners * corners];
            for (var y = 0; y < corners; y++)
            for (var x = 0; x < corners; x++)
            {
                float u = (fromU + x) * step, v = (fromV + y) * step;
                var far = map.At(u, v, out var meet);
                apart[y * corners + x] = meet > 0.997f && _field.Contains(u, v) && Nearest(u, v) == index ? far : -1f;
            }

            var made = new Dictionary<int, int>();
            var laid = new bool[count * count];
            for (var y = 0; y < count; y++)
            for (var x = 0; x < count; x++)
            {
                int k = y * corners + x;
                float a = apart[k], b = apart[k + corners], c = apart[k + corners + 1], d = apart[k + 1];
                if (a < 0f || b < 0f || c < 0f || d < 0f || Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)) > Rim) continue;
                int i = Mathf.FloorToInt((fromU + x) / (float)each), j = Mathf.FloorToInt((fromV + y) / (float)each);
                if (_field.IsCut(i, j) || _field.Nearest((fromU + x + 0.5f) * step, (fromV + y + 0.5f) * step).Water != WaterKind.None) continue;
                laid[y * count + x] = true;
                int p = Corner(x, y), q = Corner(x, y + 1), r = Corner(x + 1, y + 1), s = Corner(x + 1, y);
                if (_field.MainDiagonal(i, j))
                {
                    strip.Add(p, q, r, 0);
                    strip.Add(p, r, s, 0);
                }
                else
                {
                    strip.Add(p, q, s, 0);
                    strip.Add(q, r, s, 0);
                }
            }

            strip.Soil = strip.Vertices.Count;
            strip.SoilFaces = strip.Faces.Count;
            strip.Settle(map, this, _terrain.Data.seed);
            covers = fine ? Inside(laid, count, Mathf.RoundToInt(Margin / step)) : null;
            return strip;

            int Corner(int x, int y)
            {
                if (made.TryGetValue(y * corners + x, out var known)) return known;
                float u = (fromU + x) * step, v = (fromV + y) * step;
                var at = new P2(u, v);
                var camp = TrailWear.CampEdge(_field, at);
                var calm = RegionMath.SmoothStep(0.1f, 1.7f, camp);
                foreach (var span in _terrain.Bridges)
                    calm *= RegionMath.SmoothStep(0.4f, 4.5f, RegionMath.SegmentDistance(at, span.A, span.B, out _) - BridgeBuilder.Overlap);
                strip.Vertices.Add(new Vector3(u, _field.Bare(u, v) + lift * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(0.7f, 1.55f, apart[y * corners + x])), v));
                strip.Normals.Add(PathRibbonBuilder.Normal(_field, u, v));
                strip.Colors.Add(ground.At(u, v));
                strip.Marks.Add(new Vector4(0f, 0f, camp, 0f));
                strip.Relief.Add(new Vector4(0f, 0f, 0f, calm));
                return made[y * corners + x] = strip.Vertices.Count - 1;
            }
        }

        // The squares with nothing but net for so many squares around.
        private static bool[] Inside(bool[] laid, int count, int margin)
        {
            var inside = (bool[])laid.Clone();
            for (var pass = 0; pass < 2; pass++)
            {
                var from = (bool[])inside.Clone();
                int step = pass == 0 ? 1 : count;
                for (var y = 0; y < count; y++)
                for (var x = 0; x < count; x++)
                {
                    int along = pass == 0 ? x : y, i = y * count + x;
                    if (!from[i]) continue;
                    if (along < margin || along >= count - margin)
                    {
                        inside[i] = false;
                        continue;
                    }

                    for (var k = 1; k <= margin && inside[i]; k++) inside[i] = from[i - k * step] && from[i + k * step];
                }
            }

            return inside;
        }
    }
}
