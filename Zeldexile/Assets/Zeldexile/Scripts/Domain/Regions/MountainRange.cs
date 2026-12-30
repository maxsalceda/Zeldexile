using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// A wall of rock between two regions: talus at the foot, two cliffs with a broken shelf between them and a crown
    /// of peaks. Nobody goes over it. The only ways through are its clefts, narrow gorges whose floor eases from the
    /// land of one side to the land of the other.
    /// </summary>
    public sealed class MountainRange
    {
        private sealed class Cleft
        {
            public CleftData Data;
            public Polyline Line;
            /// <summary>Height of the ground where it opens to the north and to the south.</summary>
            public float From, To;
        }

        private readonly RangeData _data;
        private readonly Polyline _spine;
        private readonly List<Cleft> _clefts = new List<Cleft>();
        private readonly int _seed;
        private readonly Func<float, float> _north;
        private readonly float _reach;
        private readonly Func<P2, float> _water;

        /// <param name="north">Height of the neighbour's land along the border, by U.</param>
        /// <param name="south">The region's own land, before the range.</param>
        /// <param name="water">Distance to the nearest stream: beside its falls the wall keeps to one plain cut.</param>
        public MountainRange(RangeData data, int seed, Func<float, float> north, Func<P2, float> south, Func<P2, float> water = null)
        {
            _water = water;
            _data = data;
            _seed = seed;
            _north = north;
            _spine = new Polyline(data.points);
            _reach = Math.Max(data.footNorth, data.footSouth) * 1.5f + 30f;
            foreach (var c in data.clefts)
            {
                var line = new Polyline(c.points);
                _clefts.Add(new Cleft { Data = c, Line = line, From = north(c.points[0].u), To = south(c.points[c.points.Length - 1]) });
            }
        }

        /// <summary>The land with the range on it.</summary>
        /// <param name="land">Height of the region's own land here.</param>
        /// <param name="cliff">Raised to 1 on the walls.</param>
        /// <param name="rock">Raised where the mountain is bare or strewn with stone.</param>
        /// <param name="barrier">0..1 where the rock closes the way: no hand holds there and no foot stands.</param>
        public float Shape(P2 p, float land, ref float cliff, ref float rock, out float barrier)
        {
            barrier = 0f;
            var bent = new P2(p.u + 13f * RegionMath.Fbm(p.u / 72f, p.v / 72f, _seed + 7100, 2), p.v + 13f * RegionMath.Fbm(p.u / 72f, p.v / 72f, _seed + 7150, 2));
            var d = _spine.Nearest(bent, out var along);
            if (d > _reach) return Passage(p, land, land, ref cliff, ref rock, ref barrier);
            var on = _spine.At(along, out var dir);
            var left = dir.Left;
            var north = (bent.u - on.u) * left.u + (bent.v - on.v) * left.v > 0f;
            var side = north ? d : -d;
            // The valley lies higher than the coast: the mountain stands between the two levels.
            var ground = RegionMath.Lerp(land, _north(p.u), RegionMath.SmoothStep(-0.55f * _data.footSouth, 0.6f * _data.footNorth, side));

            var foot = (north ? _data.footNorth : _data.footSouth) * (1f + 0.2f * RegionMath.Fbm(along / 95f, north ? 3.7f : 9.1f, _seed + 7200, 2));
            // Spurs and gullies, then the breaks of the rock.
            var wild = _water == null ? 1f : RegionMath.SmoothStep(22f, 60f, _water(p));
            var rib = 1f - Math.Abs(RegionMath.Fbm(along / 15f, north ? 2.3f : 6.1f, _seed + 7370, 2)) * 2f;
            var a = d + 0.17f * foot * RegionMath.Fbm(p.u / 47f, p.v / 47f, _seed + 7300, 2) + 3.2f * RegionMath.Fbm(p.u / 12f, p.v / 12f, _seed + 7350, 2) - 2.6f * wild * rib;
            var t = RegionMath.Clamp01(1f - a / foot);
            if (t > 0f)
            {
                var tall = _data.height * RegionMath.Clamp(0.92f + 0.62f * RegionMath.Fbm(along / 118f, 1.7f, _seed + 7400, 3), 0.62f, 1.4f);
                var e = t + 0.05f * RegionMath.Fbm(p.u / 23f, p.v / 23f, _seed + 7450, 2) * RegionMath.SmoothStep(0.12f, 0.3f, t);
                var spire = 1f - Math.Abs(RegionMath.Noise(p.u / 33f, p.v / 33f, _seed + 7500));
                var tooth = 1f - Math.Abs(RegionMath.Noise(p.u / 14f, p.v / 14f, _seed + 7550));
                // The shelf comes and goes: here a broad ledge, there one tall wall from foot to crown.
                var merge = wild * RegionMath.SmoothStep(-0.12f, 0.22f, RegionMath.Fbm(along / 62f, north ? 5.9f : 1.3f, _seed + 7560, 2));
                var level = 0.11f * wild * RegionMath.Fbm(along / 41f, north ? 7.7f : 3.1f, _seed + 7580, 2);
                var rise = tall * (Profile(e, merge, level, out var wall) + 0.30f * spire * spire * RegionMath.SmoothStep(0.62f, 0.95f, e)
                                   + 0.13f * wild * tooth * tooth * RegionMath.SmoothStep(0.66f, 0.8f, e));
                var h = ground + rise;
                cliff = Math.Max(cliff, wall);
                rock = Math.Max(rock, RegionMath.SmoothStep(0.10f, 0.26f, e) * (wall > 0f ? 1f : e < 0.62f ? 0.62f : 0.9f));
                // Closed from the first bare rock on, where the wall starts.
                barrier = RegionMath.SmoothStep(0.23f, 0.29f, e);
                return Passage(p, h, ground, ref cliff, ref rock, ref barrier);
            }

            return Passage(p, ground, ground, ref cliff, ref rock, ref barrier);
        }

        /// <summary>Share of the height at a share of the way in: talus, wall, shelf, wall, crown.</summary>
        /// <param name="merge">1 where the shelf is only a slanting break of one wall.</param>
        /// <param name="level">How much higher or lower than usual the shelf lies.</param>
        private static float Profile(float e, float merge, float level, out float wall)
        {
            var shelf = 0.50f + level;
            var ends = RegionMath.Lerp(0.55f, 0.43f, merge);
            var top = RegionMath.Lerp(0.66f, 0.56f, merge);
            var step = shelf + RegionMath.Lerp(0.07f, 0.12f, merge);
            wall = e > 0.285f && e < 0.385f || e > ends + 0.005f && e < top + 0.005f || merge > 0.6f && e >= 0.385f && e <= ends + 0.005f ? 1f : 0f;
            if (e < 0.28f) return 0.17f * e * e / (0.28f * 0.28f) * 0.6f + 0.17f * e / 0.28f * 0.4f;
            if (e < 0.38f) return RegionMath.Lerp(0.17f, shelf, RegionMath.SmoothStep(0.28f, 0.38f, e));
            if (e < ends) return RegionMath.Lerp(shelf, step, (e - 0.38f) / (ends - 0.38f));
            if (e < top) return RegionMath.Lerp(step, 0.86f, RegionMath.SmoothStep(ends, top, e));
            return 0.86f + 0.14f * RegionMath.Clamp01((e - top) / (1f - top));
        }

        /// <summary>Cuts the clefts through the mountain: a floor one walks on and walls that lean in as they climb.</summary>
        private float Passage(P2 p, float h, float ground, ref float cliff, ref float rock, ref float barrier)
        {
            foreach (var c in _clefts)
            {
                var d = c.Line.Nearest(p, out var s);
                var data = c.Data;
                if (d > data.floor * 1.6f + data.flare + data.wall + 6f) continue;
                var ends = Math.Min(s, c.Line.Length - s);
                var half = data.floor * (1f + 0.26f * RegionMath.Fbm(s / 21f, data.floor, _seed + 7600, 2)) + data.flare * (1f - RegionMath.SmoothStep(0f, 46f, ends));
                var x = d + 2.4f * RegionMath.Fbm(p.u / 10f, p.v / 10f, _seed + 7650, 2);
                var level = RegionMath.Lerp(c.From, c.To, RegionMath.SmoothStep(0f, 1f, s / c.Line.Length)) + 0.5f * RegionMath.Fbm(p.u / 13f, p.v / 13f, _seed + 7700, 2);
                // The gorge runs out into the land at both mouths.
                level = RegionMath.Lerp(ground, level, RegionMath.SmoothStep(0f, 24f, ends));
                var up = RegionMath.SmoothStep(half, half + data.wall, x);
                // Steep at the foot, a ledge at half height, open to the sky above.
                var k = up <= 0f ? 0f : 0.55f * RegionMath.SmoothStep(0f, 0.34f, up) + 0.45f * RegionMath.SmoothStep(0.5f, 1f, up);
                if (k >= 1f) continue;
                var cut = RegionMath.Lerp(level, h, k);
                if (h - level > 3f && k > 0.03f)
                {
                    if (k < 0.5f || k > 0.62f) cliff = Math.Max(cliff, 1f);
                    rock = Math.Max(rock, 0.9f);
                }
                else if (k <= 0.03f)
                {
                    cliff *= k / 0.03f;
                    rock = Math.Min(rock, 0.16f);
                }

                barrier *= RegionMath.SmoothStep(0.04f, 0.16f, k);
                h = cut;
            }

            return h;
        }

        /// <summary>The line the peaks were drawn on.</summary>
        public Polyline Spine => _spine;

        /// <summary>Between the walls of a cleft, up to where they already stand high.</summary>
        public bool InCleft(P2 p)
        {
            foreach (var c in _clefts)
                if (c.Line.Nearest(p, out _) < c.Data.floor * 1.2f + c.Data.wall * 0.7f) return true;
            return false;
        }

        /// <summary>The nearest cleft and how far its middle is; null when the range has none.</summary>
        public CleftData ClosestCleft(P2 p, out float distance)
        {
            distance = float.MaxValue;
            CleftData best = null;
            foreach (var c in _clefts)
            {
                var d = c.Line.Nearest(p, out _);
                if (d >= distance) continue;
                distance = d;
                best = c.Data;
            }

            return best;
        }
    }
}
