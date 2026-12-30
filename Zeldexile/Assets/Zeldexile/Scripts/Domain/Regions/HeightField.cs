using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The region's terrain baked on its grid (one sample per grid corner). Heights read back here match the
    /// rendered mesh exactly: the same triangles, with the diagonal alternating by world cell parity.
    /// Neighboring sectors and regions share their edge samples, so seams have no gaps.
    /// </summary>
    public sealed class HeightField
    {
        public readonly RegionData Data;
        public readonly float Cell;
        /// <summary>Grid corners per row (cells + 1).</summary>
        public readonly int CountU;
        public readonly int CountV;
        public readonly TerrainSample[] Samples;
        /// <summary>World cell index of the first corner (for the diagonal parity shared by every region).</summary>
        private readonly int _parityU, _parityV;

        public HeightField(RegionTerrain terrain)
        {
            Data = terrain.Data;
            Cell = Data.cellSize;
            CountU = (int)Math.Round(Data.sizeU / Cell) + 1;
            CountV = (int)Math.Round(Data.sizeV / Cell) + 1;
            _parityU = (int)Math.Round(Data.originX / Cell);
            _parityV = (int)Math.Round(Data.originZ / Cell);
            Samples = new TerrainSample[CountU * CountV];
            // Rows are independent (the terrain model is read-only once built): bake them on every core.
            System.Threading.Tasks.Parallel.For(0, CountV, j =>
            {
                for (var i = 0; i < CountU; i++)
                    Samples[j * CountU + i] = terrain.Sample(i * Cell, j * Cell);
            });
            SinkStreams(terrain);
        }

        /// <summary>
        /// The channel is carved at the grid corners only, and a narrow brook may pass between them, or drop a step
        /// inside one cell: the triangles would then stand above the water as a bar of sand. Lower their corners
        /// until the middle of every channel is under its own surface. The region's edge is a contract and stays.
        /// </summary>
        private void SinkStreams(RegionTerrain terrain)
        {
            const float under = 0.07f;
            for (var pass = 0; pass < 4; pass++)
            for (var k = 0; k < terrain.StreamCount; k++)
            {
                var line = terrain.StreamLineOf(k);
                for (var s = 0f; s <= line.Length; s += 0.5f)
                {
                    var p = line.At(s, out var dir);
                    if (!Contains(p.u, p.v) || Nearest(p.u, p.v).LakeDistance < 1f) continue;
                    var ws = terrain.StreamSurface(k, s, out var width, out _);
                    for (var lane = -3; lane <= 3; lane++)
                    {
                        var q = p + dir.Left * (width * 0.5f * 0.22f * lane);
                        if (!Contains(q.u, q.v)) continue;
                        var ford = Nearest(q.u, q.v).PathDistance < 4f && !Bridged(terrain, q);
                        var over = Bare(q.u, q.v) - (ws - (ford ? 0f : under));
                        if (over <= 0f) continue;
                        Press(q.u, q.v, over, ws);
                        if (ford) Ramp(q.u, q.v);
                    }
                }
            }
        }

        private static bool Bridged(RegionTerrain terrain, P2 q)
        {
            foreach (var bridge in terrain.Bridges)
                if (RegionMath.SegmentDistance(q, bridge.A, bridge.B, out _) < 5f) return true;
            return false;
        }

        /// <summary>A path fords the brook ankle-deep: its banks come down to the water in a slope that can be walked.</summary>
        private void Ramp(float u, float v)
        {
            const float grade = 0.3f;
            var ci = (int)Math.Round(u / Cell);
            var cj = (int)Math.Round(v / Cell);
            for (var j = Math.Max(1, cj - 3); j <= Math.Min(CountV - 2, cj + 3); j++)
            for (var i = Math.Max(1, ci - 3); i <= Math.Min(CountU - 2, ci + 3); i++)
            {
                ref var bank = ref At(i, j);
                if (bank.PathDistance > 3f || bank.StreamDistance < 0f || bank.LakeDistance < 1f) continue;
                for (var y = -1; y <= 1; y++)
                for (var x = -1; x <= 1; x++)
                {
                    var most = At(i + x, j + y).H + grade * Cell * (x != 0 && y != 0 ? 1.414f : 1f);
                    if (bank.H > most) bank.H = most;
                }
            }
        }

        /// <summary>Lowers the triangle under (u, v) by a depth at that point, most at the corners nearest to it.</summary>
        private void Press(float u, float v, float by, float surface)
        {
            Locate(u, v, out var i, out var j, out var fx, out var fz);
            float a, b, c, d;
            if (MainDiagonal(i, j)) (a, b, c, d) = fz > fx ? (1f - fz, fz - fx, fx, 0f) : (1f - fx, 0f, fz, fx - fz);
            else (a, b, c, d) = fx + fz < 1f ? (1f - fx - fz, fz, 0f, fx) : (0f, 1f - fx, fx + fz - 1f, 1f - fz);
            var share = a * a + b * b + c * c + d * d;
            void Lower(int x, int y, float weight)
            {
                if (weight <= 0f || x <= 0 || y <= 0 || x >= CountU - 1 || y >= CountV - 1) return;
                ref var corner = ref At(x, y);
                corner.H -= by * weight / share;
                if (corner.Water != WaterKind.None || corner.H > surface - 0.02f || corner.StreamDistance > 0f) return;
                corner.Water = WaterKind.Stream;
                corner.WaterSurface = surface;
            }

            Lower(i, j, a);
            Lower(i, j + 1, b);
            Lower(i + 1, j + 1, c);
            Lower(i + 1, j, d);
        }

        public ref TerrainSample At(int i, int j) => ref Samples[Clamp(j, CountV) * CountU + Clamp(i, CountU)];

        /// <summary>True when the triangle split of cell (i, j) runs from its (0,0) corner to its (1,1) corner.</summary>
        public bool MainDiagonal(int i, int j) => (((i + _parityU) + (j + _parityV)) & 1) == 0;

        /// <summary>Cells without ground: the mouths of the cave.</summary>
        private HashSet<int> _holes;

        public void Cut(int i, int j) => (_holes ??= new HashSet<int>()).Add(j * CountU + i);
        public bool IsCut(int i, int j) => _holes != null && _holes.Contains(j * CountU + i);

        /// <summary>What is left of one triangle of a cut cell: points as weights of its three corners, and the triangles between them.</summary>
        public sealed class Remnant
        {
            /// <summary>0 or 1: which triangle of the cell, in the order the ground is built.</summary>
            public int Half;
            public float[] Weights;
            public ushort[] Triangles;
        }

        private readonly Dictionary<int, List<Remnant>> _remnants = new Dictionary<int, List<Remnant>>();
        private static readonly List<Remnant> Nothing = new List<Remnant>();

        public void Keep(int i, int j, Remnant piece)
        {
            if (!_remnants.TryGetValue(j * CountU + i, out var list)) _remnants[j * CountU + i] = list = new List<Remnant>();
            list.Add(piece);
        }

        public IReadOnlyList<Remnant> RemnantsOf(int i, int j) => _remnants.TryGetValue(j * CountU + i, out var list) ? list : Nothing;

        /// <summary>True over the mouths of the cave, where the ground was taken away.</summary>
        public bool IsHole(float u, float v)
        {
            if (_holes == null || !IsCut((int)(u / Cell), (int)(v / Cell))) return false;
            Locate(u, v, out var i, out var j, out var fx, out var fz);
            foreach (var piece in RemnantsOf(i, j))
            {
                // Corners of the half this piece was cut from, on the unit cell.
                float au = 0f, av = 0f, bu = 0f, bv = 1f, cu = 1f, cv = 1f;
                if (MainDiagonal(i, j))
                {
                    if (piece.Half == 1) (bu, bv, cu, cv) = (1f, 1f, 1f, 0f);
                }
                else if (piece.Half == 0) (cu, cv) = (1f, 0f);
                else (au, av, bu, bv, cu, cv) = (0f, 1f, 1f, 1f, 1f, 0f);

                (float u, float v) At(int k)
                {
                    k = piece.Triangles[k] * 3;
                    float a = piece.Weights[k], b = piece.Weights[k + 1], c = piece.Weights[k + 2];
                    return (a * au + b * bu + c * cu, a * av + b * bv + c * cv);
                }

                for (var t = 0; t < piece.Triangles.Length; t += 3)
                {
                    var (pu, pv) = At(t);
                    var (qu, qv) = At(t + 1);
                    var (ru, rv) = At(t + 2);
                    float x = (qu - pu) * (fz - pv) - (qv - pv) * (fx - pu), y = (ru - qu) * (fz - qv) - (rv - qv) * (fx - qu), z = (pu - ru) * (fz - rv) - (pv - rv) * (fx - ru);
                    if (x >= -1e-6f && y >= -1e-6f && z >= -1e-6f || x <= 1e-6f && y <= 1e-6f && z <= 1e-6f) return false;
                }
            }

            return true;
        }

        public bool Contains(float u, float v) => u >= 0f && v >= 0f && u <= Data.sizeU && v <= Data.sizeV;

        /// <summary>The earth laid over this ground by the roads (RoadGround): metres above the triangles at a point, 0 away from them.</summary>
        public Func<float, float, float> Laid;

        /// <summary>What is walked on at (u, v), above the lake: the rendered triangles and the earth of the roads over them.</summary>
        public float Height(float u, float v) => Laid == null ? Bare(u, v) : Bare(u, v) + Laid(u, v);

        /// <summary>Ground height above the lake at (u, v), on the rendered triangles alone.</summary>
        public float Bare(float u, float v)
        {
            Locate(u, v, out var i, out var j, out var fx, out var fz);
            var a = At(i, j).H;
            var b = At(i, j + 1).H;
            var c = At(i + 1, j + 1).H;
            var d = At(i + 1, j).H;
            if (MainDiagonal(i, j))
                return fz > fx ? a + (c - b) * fx + (b - a) * fz : a + (d - a) * fx + (c - d) * fz;
            return fx + fz < 1f ? a + (d - a) * fx + (b - a) * fz : c + (b - c) * (1f - fx) + (d - c) * (1f - fz);
        }

        /// <summary>Upward component of the ground normal (1 flat, 0 vertical), from the cell's triangle.</summary>
        public float NormalY(float u, float v)
        {
            const float e = 0.6f;
            var dx = (Bare(u + e, v) - Bare(u - e, v)) / (2f * e);
            var dz = (Bare(u, v + e) - Bare(u, v - e)) / (2f * e);
            return 1f / (float)Math.Sqrt(1f + dx * dx + dz * dz);
        }

        /// <summary>The nearest baked sample (cover, water, path data).</summary>
        public ref TerrainSample Nearest(float u, float v) =>
            ref At((int)Math.Round(u / Cell), (int)Math.Round(v / Cell));

        public float WorldY(float u, float v) => Data.lakeLevel + Height(u, v);

        private void Locate(float u, float v, out int i, out int j, out float fx, out float fz)
        {
            var gx = RegionMath.Clamp(u / Cell, 0f, CountU - 1.0001f);
            var gz = RegionMath.Clamp(v / Cell, 0f, CountV - 1.0001f);
            i = (int)Math.Floor(gx);
            j = (int)Math.Floor(gz);
            fx = gx - i;
            fz = gz - j;
        }

        private static int Clamp(int x, int count) => x < 0 ? 0 : x >= count ? count - 1 : x;
    }

    /// <summary>Dominant land cover of each cell, counted once, for the region's coverage report.</summary>
    public enum Cover
    {
        Meadow,
        Forest,
        Orchard,
        Water,
        Rock
    }

    public static class CoverStats
    {
        public static Cover Classify(in TerrainSample s, float normalY)
        {
            if (s.Water != WaterKind.None) return Cover.Water;
            if (normalY < 0.72f || s.Cliff > 0.5f || s.Rock > 0.55f || s.RockyShore > 0.6f && s.LakeDistance < 25f) return Cover.Rock;
            var orchard = Math.Max(s.OrangeOrchard, s.PearOrchard);
            var forest = Math.Max(s.Forest, s.SparseForest * 0.85f) * (1f - s.Clearing);
            if (orchard > 0.45f && orchard >= forest) return Cover.Orchard;
            if (forest > 0.45f) return Cover.Forest;
            return Cover.Meadow;
        }

        /// <summary>Share of the region (0..1) under each cover, indexed by (int)Cover.</summary>
        public static float[] Measure(HeightField field)
        {
            var counts = new float[5];
            var total = 0f;
            for (var j = 0; j < field.CountV - 1; j++)
            for (var i = 0; i < field.CountU - 1; i++)
            {
                var u = (i + 0.5f) * field.Cell;
                var v = (j + 0.5f) * field.Cell;
                counts[(int)Classify(field.Nearest(u, v), field.NormalY(u, v))]++;
                total++;
            }

            for (var k = 0; k < counts.Length; k++) counts[k] /= total;
            return counts;
        }
    }
}
