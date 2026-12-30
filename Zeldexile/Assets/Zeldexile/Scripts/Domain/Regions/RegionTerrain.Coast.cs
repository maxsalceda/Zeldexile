using System;

namespace Zeldexile.Domain.Regions
{
    // The sea, the ranges that close a border and the line shared with a neighbour region.
    public sealed partial class RegionTerrain
    {
        /// <summary>
        /// A region that starts where the neighbour's south edge ends: its north edge takes the heights and the cover of
        /// that row of the neighbour's ground. The row is copied, so the neighbour may be changed or built meanwhile.
        /// </summary>
        public static RegionTerrain Beside(RegionData data, HeightField neighbor)
        {
            var row = SouthRow(neighbor);
            return new RegionTerrain(data, row.Y, row.Cover);
        }

        private sealed class EdgeRow
        {
            public TerrainSample[] Samples;
            public float X, Z, Cell, Level;

            private bool On(float x, float z, out int i, out float t)
            {
                var f = (x - X) / Cell;
                i = (int)Math.Floor(f);
                t = f - i;
                if (i == Samples.Length - 1) (i, t) = (i - 1, 1f);
                return Math.Abs(z - Z) < 0.01f && f >= 0f && i < Samples.Length - 1;
            }

            public float? Y(float x, float z) => On(x, z, out var i, out var t) ? Level + RegionMath.Lerp(Samples[i].H, Samples[i + 1].H, t) : (float?)null;
            public TerrainSample? Cover(float x, float z) => On(x, z, out var i, out var t) ? Samples[t < 0.5f ? i : i + 1] : (TerrainSample?)null;
        }

        private static EdgeRow SouthRow(HeightField field)
        {
            var row = new EdgeRow { X = field.Data.originX, Z = field.Data.originZ, Cell = field.Cell, Level = field.Data.lakeLevel, Samples = new TerrainSample[field.CountU] };
            Array.Copy(field.Samples, row.Samples, field.CountU);
            return row;
        }

        /// <summary>The ranges stand on the finished land, so they are raised once hills and camps are known.</summary>
        private void RaiseRanges()
        {
            foreach (var data in Data.ranges)
            {
                float North(float u) => (_neighborEdgeY?.Invoke(Data.originX + RegionMath.Clamp(u, 0f, Data.sizeU), Data.originZ + Data.sizeV) - Data.lakeLevel) ?? data.levelNorth;
                _ranges.Add(new MountainRange(data, _seed, North, p => Relief(p, out _), Water));
            }
        }

        private float Water(P2 p)
        {
            var best = 999f;
            foreach (var stream in _streams) best = Math.Min(best, stream.Line.Nearest(p, out _));
            return best;
        }

        public System.Collections.Generic.IReadOnlyList<MountainRange> Ranges => _ranges;

        /// <summary>
        /// The coast: a slope of sand the waves run up, a berm, dry sand, a low dune and the first plants behind it; or,
        /// where a zone says rock, a cliff foot in the water.
        /// </summary>
        private void ApplySea(P2 p, ref TerrainSample s)
        {
            var sea = Data.lake;
            var sd = Polygon.SignedDistance(sea.shore, p);
            s.LakeDistance = sd;
            if (sd > sea.shoreBand + sea.beachWidth + 60f) return;
            sd += sea.shoreWarp * RegionMath.Fbm(p.u / 58f, p.v / 58f, _seed + 51, 2) + 0.9f * RegionMath.Fbm(p.u / 11f, p.v / 11f, _seed + 53, 2);
            s.LakeDistance = sd;
            var rocky = 0f;
            foreach (var z in sea.zones)
            {
                var w = 1f - RegionMath.SmoothStep(z.radius * 0.6f, z.radius, P2.Distance(p, new P2(z.u, z.v)));
                if (z.kind == "rochosa") rocky = Math.Max(rocky, w);
                else if (z.kind == "juncos") s.Reeds = Math.Max(s.Reeds, w);
            }

            // The foot of the range goes down into the water in bare rock.
            rocky = Math.Max(rocky, s.Barrier);
            s.RockyShore = rocky;
            s.Beach = 1f - rocky;
            var wide = sea.beachWidth * (1f + 0.35f * RegionMath.Fbm(p.u / 85f, p.v / 85f, _seed + 55, 2));
            if (sd < 0f)
            {
                var depth = RegionMath.Lerp(SandyBed(-sd), RockyBed(-sd), rocky * rocky);
                depth += 0.3f * RegionMath.Fbm(p.u / 17f, p.v / 17f, _seed + 61, 2) * RegionMath.SmoothStep(6f, 40f, -sd);
                s.H = Math.Min(s.H, -Math.Max(0.04f, Math.Min(depth, sea.maxDepth)));
                s.Water = WaterKind.Lake;
                s.WaterSurface = 0f;
                s.Sand = s.Beach;
                s.Cliff = 0f;
                s.Barrier *= 1f - RegionMath.SmoothStep(0f, 6f, -sd);
                return;
            }

            // Foreshore with the horns and bays the waves leave, a berm that is a small scarp in places, nearly level dry sand.
            var beach = 0.05f + 0.062f * Math.Min(sd, 15f) + 0.016f * Math.Max(0f, sd - 15f);
            beach += 0.2f * RegionMath.Fbm(p.u / 12f, p.v / 12f, _seed + 63, 2) * RegionMath.SmoothStep(2.5f, 7f, sd) * (1f - RegionMath.SmoothStep(16f, 26f, sd));
            var scarp = 13.5f + 3f * RegionMath.Fbm(p.u / 31f, p.v / 31f, _seed + 65, 2);
            var step = 0.55f * RegionMath.SmoothStep(-0.25f, 0.45f, RegionMath.Fbm(p.u / 47f, p.v / 47f, _seed + 67, 2));
            beach += step * (RegionMath.SmoothStep(scarp - 1.4f, scarp + 1.4f, sd) - 0.7f * RegionMath.SmoothStep(scarp + 2f, scarp + 11f, sd));
            // The dune: a crest that wanders, swells and is broken by the wind here and there, steeper on the side of the land.
            var hump = sd - wide - 5f - 4f * RegionMath.Fbm(p.u / 38f, p.v / 38f, _seed + 69, 2);
            hump /= hump < 0f ? 8.5f : 5.5f;
            var swell = RegionMath.Fbm(p.u / 26f, p.v / 26f, _seed + 57, 2);
            var dune = RegionMath.Lerp(0.25f, 1.5f + 1.5f * swell, RegionMath.SmoothStep(-0.42f, -0.1f, swell)) * (float)Math.Exp(-hump * hump);
            // Behind it the wind heaps sand around every tuft: hummocks with bare hollows between them.
            var heap = RegionMath.Fbm(p.u / 11f, p.v / 11f, _seed + 71, 2);
            var hummocks = RegionMath.SmoothStep(wide - 2f, wide + 8f, sd) * (1f - RegionMath.SmoothStep(wide + 20f, wide + 38f, sd));
            beach += Math.Max(0f, dune) + 0.95f * Math.Max(0f, heap + 0.12f) * hummocks;
            var back = RegionMath.SmoothStep(wide * 0.75f, wide + sea.shoreBand, sd);
            var sandy = RegionMath.Lerp(Math.Min(beach, Math.Max(s.H, beach * 0.6f)), s.H, back);
            var cliffy = RegionMath.Lerp(Math.Min(0.15f + sd * 1.15f, Math.Max(s.H, 0.4f)), s.H, RegionMath.SmoothStep(0f, 18f, sd));
            s.H = Math.Max(0.05f + sd * 0.02f, RegionMath.Lerp(sandy, cliffy, rocky));
            var ragged = 5f * RegionMath.Fbm(p.u / 9f, p.v / 9f, _seed + 59, 2);
            s.Sand = s.Beach * (1f - RegionMath.SmoothStep(wide - 3f, wide + 11f, sd + ragged));
            s.Sand = Math.Max(s.Sand, s.Beach * 0.85f * hummocks * RegionMath.SmoothStep(0.16f, 0.38f, -heap));
            s.Restinga = s.Beach * RegionMath.SmoothStep(wide - 9f, wide + 3f, sd + ragged) * (1f - RegionMath.SmoothStep(wide + 24f, wide + 44f, sd));
            // Sand lies at the foot of a point and does not climb it: above the beach the point is bare weathered rock,
            // torn into the turf of its back.
            var above = s.H - Math.Max(0f, sandy);
            var bare = RegionMath.SmoothStep(0.05f, 0.4f, rocky) * RegionMath.SmoothStep(0.5f, 1.8f, above + ragged * 0.12f);
            s.Sand *= 1f - bare;
            // A trace stays, so that the ground under the stone is coloured as sand and not as a lawn.
            s.Restinga = Math.Max(s.Restinga * (1f - bare), 0.02f * bare);
            var face = Math.Max(bare * (1f - RegionMath.SmoothStep(4f, 9f, above + ragged * 0.6f)), rocky * (1f - RegionMath.SmoothStep(5f, 11f, sd + ragged)));
            s.Cliff = Math.Max(s.Cliff, face);
            // The woods begin behind the dune.
            var woods = RegionMath.Lerp(RegionMath.SmoothStep(wide + 4f, wide + 34f, sd + ragged), RegionMath.SmoothStep(3f, 14f, sd), rocky);
            s.Forest *= woods;
            s.Jungle *= woods;
            s.SparseForest *= woods;
            s.Crag *= woods;
        }

        /// <summary>Wading water, the bar where the waves break, then the long slope down to the open bed.</summary>
        private float SandyBed(float x)
        {
            var bar = (x - 44f) / 9f;
            return Math.Min(0.052f * x, 1.35f) + 0.8f * RegionMath.SmoothStep(20f, 38f, x) - 0.75f * (float)Math.Exp(-bar * bar)
                   + 3f * RegionMath.SmoothStep(50f, 105f, x) + 7f * RegionMath.SmoothStep(95f, 210f, x) + 9f * RegionMath.SmoothStep(200f, 420f, x);
        }

        private static float RockyBed(float x) =>
            0.42f * Math.Min(x, 6f) + 5.2f * RegionMath.SmoothStep(5f, 52f, x) + 6f * RegionMath.SmoothStep(60f, 200f, x) + 7f * RegionMath.SmoothStep(200f, 420f, x);

        /// <summary>What grows and lies on both sides of the line is the same; it becomes the region's own away from it.</summary>
        private static void BlendCover(ref TerrainSample s, in TerrainSample edge, float t)
        {
            s.Variation = RegionMath.Lerp(edge.Variation, s.Variation, t);
            s.Moisture = RegionMath.Lerp(edge.Moisture, s.Moisture, t);
            s.Forest = RegionMath.Lerp(edge.Forest, s.Forest, t);
            s.SparseForest = RegionMath.Lerp(edge.SparseForest, s.SparseForest, t);
            s.Jungle = RegionMath.Lerp(edge.Jungle, s.Jungle, t);
            s.Rock = RegionMath.Lerp(edge.Rock, s.Rock, t);
            s.Cliff = RegionMath.Lerp(edge.Cliff, s.Cliff, t);
            s.Clearing = RegionMath.Lerp(edge.Clearing, s.Clearing, t);
            s.TallGrass = RegionMath.Lerp(edge.TallGrass, s.TallGrass, t);
            s.Flowers = RegionMath.Lerp(edge.Flowers, s.Flowers, t);
        }
    }
}
