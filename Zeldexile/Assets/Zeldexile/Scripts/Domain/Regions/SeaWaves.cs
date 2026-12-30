using System;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The shape of the sea in time: waves that come in parallel to the coast, rise and break over the bar and run up the
    /// sand, and a low swell on the open water. Sea.cginc draws exactly these formulas: change both together, or whoever
    /// swims, wades or floats leaves the surface that is seen.
    /// </summary>
    public static class SeaWaves
    {
        /// <summary>Seconds between one wave and the next.</summary>
        public const float Period = 7.5f;
        /// <summary>Highest the waves run up the sand, in metres over the still water.</summary>
        public const float RunUp = 0.52f;
        /// <summary>Height of a strong wave where it breaks.</summary>
        public const float Breaker = 0.46f;
        /// <summary>Past this distance from the sand there is only the open swell.</summary>
        public const float Coast = 120f;
        /// <summary>Metres from the border of the region over which every wave dies: at the border itself the sea is flat.</summary>
        public const float CalmFrom = 34f, CalmTo = 2f;

        /// <summary>
        /// Height over the still water at a world point. Off: metres out from the waterline (negative on the sand);
        /// swell: 1, or less where the sea dies out; rock: 1 on a rocky shore.
        /// </summary>
        public static float Height(float x, float z, float off, float swell, float rock, float t)
        {
            if (swell <= 0f) return 0f;
            return swell * (Roller(x, z, off, rock, t) + Open(x, z, t) * RegionMath.SmoothStep(14f, 80f, off)
                            + Swash(x, z, t) * (1f - 0.45f * rock) * (1f - RegionMath.SmoothStep(1f, 11f, off)));
        }

        /// <summary>How many waves lie between here and the sand; they close up as the water gets shallow.</summary>
        private static float Beat(float off)
        {
            off = Math.Max(0f, off);
            return off / 26f + 0.4f * (1f - (float)Math.Exp(-off / 9f));
        }

        /// <summary>Early or late, in waves: no crest is a ruler laid along the beach.</summary>
        private static float Drift(float x, float z) =>
            0.22f * Sin(x * 0.021f + z * 0.013f + 0.7f) + 0.17f * Sin(z * 0.027f - x * 0.017f) + 0.07f * Sin(x * 0.063f - z * 0.047f);

        /// <summary>Every wave is strong in some places and weak in others.</summary>
        private static float Strength(float x, float z, float n) =>
            (0.66f + 0.34f * Sin(x * 0.046f + z * 0.031f + n * 2.4f) * Sin(z * 0.052f - x * 0.027f + n * 1.7f + 1.1f)) * (0.84f + 0.16f * Sin(n * 0.9f));

        private static float Roller(float x, float z, float off, float rock, float t)
        {
            if (off <= 0f || off >= 96f) return 0f;
            var c = t / Period + Beat(off) + Drift(x, z);
            var n = (float)Math.Floor(c);
            var f = c - n;
            var fall = 1f - RegionMath.SmoothStep(0.24f, 1f, f);
            var shape = RegionMath.SmoothStep(0f, 0.24f, f) * fall * fall;
            var tall = Breaker * (1f - RegionMath.SmoothStep(50f, 92f, off)) * RegionMath.Lerp(0.6f, 1f, RegionMath.SmoothStep(30f, 47f, off))
                       * RegionMath.SmoothStep(0f, 9f, off) * (1f - 0.6f * rock);
            return (shape * Strength(x, z, n) - 0.16f) * tall;
        }

        private static float Open(float x, float z, float t) =>
            0.105f * Sin(x * 0.17f + z * 0.09f + t * 1.05f) + 0.07f * Sin(z * 0.25f - x * 0.11f - t * 1.25f + 1.7f) + 0.04f * Sin(x * 0.26f - z * 0.17f + t * 1.5f);

        /// <summary>Level of the sheet of water that climbs the sand and drains back.</summary>
        public static float Swash(float x, float z, float t)
        {
            var c = t / Period + Drift(x, z) - 0.10f;
            var n = (float)Math.Floor(c);
            var f = c - n;
            return Reach(x, z, n) * RegionMath.SmoothStep(0.10f, 0.42f, f) * (1f - RegionMath.SmoothStep(0.44f, 1f, f));
        }

        /// <summary>How high wave n climbs here: the edge comes in lobes.</summary>
        public static float Reach(float x, float z, float n) =>
            RunUp * Strength(x, z, n) * (0.76f + 0.24f * Sin(x * 0.31f + z * 0.22f + n * 2.1f) * Sin(z * 0.35f - x * 0.19f + n * 1.3f));

        /// <summary>How much of the waves is left near the border of a region, from the distance to it.</summary>
        public static float Calm(float border) => RegionMath.SmoothStep(CalmTo, CalmFrom, border);

        private static float Sin(float a) => (float)Math.Sin(a);
    }
}
