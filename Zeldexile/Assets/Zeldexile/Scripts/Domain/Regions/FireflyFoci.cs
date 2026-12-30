using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>One gathering of fireflies: a handful of them over a few metres of good ground.</summary>
    public readonly struct FireflyFocus
    {
        public readonly float U, V, Radius;
        public readonly int Count;

        public FireflyFocus(float u, float v, float radius, int count)
        {
            U = u; V = v; Radius = radius; Count = count;
        }
    }

    /// <summary>
    /// Fireflies gather in a few spots and leave the rest of the night dark. The region is split in wide squares and
    /// each one may hold a single focus, on its best ground: the edge of a wood, a bank, a flower meadow.
    /// </summary>
    public static class FireflyFoci
    {
        private const float Square = 125f;
        private const int Tries = 14;
        /// <summary>Two foci never blend into one another.</summary>
        public const float Apart = 70f;

        public static List<FireflyFocus> Find(HeightField field)
        {
            var foci = new List<FireflyFocus>();
            var data = field.Data;
            var across = (int)Math.Ceiling(data.sizeU / Square);
            var along = (int)Math.Ceiling(data.sizeV / Square);
            for (var z = 0; z < along; z++)
            for (var x = 0; x < across; x++)
            {
                float R(int salt) => RegionMath.Hash01(data.seed, 7400 + salt, x, z);
                // About half of the squares stay dark.
                if (R(0) > 0.52f) continue;
                float best = 0.45f, bu = 0f, bv = 0f;
                for (var i = 0; i < Tries; i++)
                {
                    var u = (x + R(10 + i * 2)) * Square;
                    var v = (z + R(11 + i * 2)) * Square;
                    if (u < 12f || v < 12f || u > data.sizeU - 12f || v > data.sizeV - 12f) continue;
                    var score = Ground(field, u, v);
                    if (score <= best) continue;
                    best = score;
                    bu = u;
                    bv = v;
                }

                if (best <= 0.45f) continue;
                var close = false;
                foreach (var other in foci)
                    if ((other.U - bu) * (other.U - bu) + (other.V - bv) * (other.V - bv) < Apart * Apart) close = true;
                if (!close) foci.Add(new FireflyFocus(bu, bv, 5f + 3.5f * R(1), 9 + (int)(R(2) * 8f)));
            }

            return foci;
        }

        /// <summary>How much fireflies like a spot, 0 to 1.</summary>
        private static float Ground(HeightField field, float u, float v)
        {
            ref var s = ref field.Nearest(u, v);
            if (s.Water != WaterKind.None || s.Sand > 0.1f || field.NormalY(u, v) < 0.86f) return 0f;
            var wood = Math.Max(s.Forest, s.SparseForest * 0.7f);
            var edge = 1f - Math.Abs(wood - 0.55f) * 1.4f;
            var bank = Math.Min(Math.Abs(s.LakeDistance), Math.Max(0f, s.StreamDistance)) < 10f ? 0.9f : 0f;
            return Math.Max(Math.Max(edge, bank), s.Flowers * 0.95f) * (1f - Math.Max(s.Rock, s.Cliff));
        }
    }
}
