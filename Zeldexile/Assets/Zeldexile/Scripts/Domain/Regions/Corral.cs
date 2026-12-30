using System;

namespace Zeldexile.Domain.Regions
{
    /// <summary>The pasture beside the tent of the hero: a fence with a gate, the mud the cattle make by the gate and by the water, and,
    /// outside, the horse, its saddle and the tent of the drover. Everything is told in metres to the east and to the north of
    /// the middle of the pasture.</summary>
    public static class Corral
    {
        public const float U = 528f, V = 105.5f;
        public const string Name = "Curral do Rosalino";

        /// <summary>The corners of the fence, from the right post of the gate around to the left one. The gate closes it.</summary>
        public static readonly P2[] Fence =
        {
            new P2(1.35f, 6.30f), new P2(4.3f, 6.15f), new P2(6.9f, 5.0f), new P2(8.2f, 2.4f), new P2(8.3f, -1.0f), new P2(6.9f, -4.0f), new P2(3.6f, -5.7f),
            new P2(-0.6f, -6.1f), new P2(-4.6f, -5.3f), new P2(-7.4f, -3.2f), new P2(-8.3f, 0.2f), new P2(-7.7f, 3.6f), new P2(-5.2f, 5.7f), new P2(-1.35f, 6.30f)
        };

        /// <summary>The herd: name, where each one starts, its size beside a grown cow and the colour of its red patches (a: how much of it).</summary>
        public static readonly (string Name, P2 At, float Yaw, float Size, float R, float G, float B, float A)[] Herd =
        {
            ("Moça", new P2(-3.4f, 1.6f), 118f, 1f, 1f, 1f, 1f, 0f), ("Fubá", new P2(2.4f, -2.6f), -62f, 0.97f, 0.86f, 0.62f, 0.34f, 0.72f),
            ("Jabuticaba", new P2(4.6f, 0.9f), 20f, 1.04f, 0.17f, 0.13f, 0.13f, 0.86f), ("Prosa", new P2(-1.6f, -2.4f), 74f, 0.74f, 0.80f, 0.42f, 0.20f, 0.55f)
        };

        /// <summary>Where the gate hangs and where it latches. It opens away from whoever pushes it.</summary>
        public static readonly P2 Hinge = new P2(-1.35f, 6.30f), Latch = new P2(1.35f, 6.30f);

        /// <summary>The tent of the drover: its door looks to the horse. What stands by it is told from it.</summary>
        public static readonly Encampment.Piece Tent = new Encampment.Piece(5.9f, 10.9f, 286f);
        /// <summary>Under the horse, which looks north to its hay; the hay, and the trestle with the saddle.</summary>
        public static readonly Encampment.Piece Horse = new Encampment.Piece(-4.5f, 8.35f, 4f), Trestle = new Encampment.Piece(-7.9f, 9.0f, 62f);
        /// <summary>Metres from the middle of the horse to its hay and to the rail it is tied to.</summary>
        public const float Manger = 1.44f, Rail = 1.98f;
        /// <summary>The bench of the drover, by his tent, with a view of the pasture.</summary>
        public static readonly (float x, float z, float yaw) Bench = (2.6f, 9.1f, 190f);
        /// <summary>The water, inside, along the fence.</summary>
        public static readonly Encampment.Piece Trough = new Encampment.Piece(4.5f, 4.75f, 12f);

        /// <summary>A piece of the corral as the villagers read it, from the first fire.</summary>
        public static Encampment.Piece FromFire(Encampment.Piece piece) =>
            new Encampment.Piece(U + piece.East - Encampment.U, V + piece.North - Encampment.V, piece.Yaw);

        /// <summary>Mud: middle, reach and how wet it is.</summary>
        private static readonly (float x, float z, float reach, float wet)[] Mire =
        {
            (0.1f, 5.2f, 1.75f, 0.85f), (3.4f, 3.7f, 1.75f, 1f), (5.4f, 3.3f, 1.20f, 1f), (1.7f, 4.4f, 1.15f, 0.9f), (-5.0f, -2.2f, 1.45f, 0.9f), (-3.6f, -3.0f, 1.00f, 0.8f)
        };

        /// <summary>Earth trodden dry: from the gate to the horse, to the saddle, to the tent and out to the road.</summary>
        private static readonly (float x0, float z0, float x1, float z1, float half)[] Trodden =
        {
            (0f, 6.0f, 0.1f, 9.4f, 0.80f), (0.1f, 9.4f, -2.6f, 9.6f, 0.60f), (-2.9f, 9.0f, -7.4f, 7.9f, 0.55f), (0.1f, 9.4f, 3.7f, 11.0f, 0.60f), (0.1f, 9.4f, -1.4f, 13.4f, 0.65f),
            (-4.6f, 7.0f, -4.4f, 9.7f, 0.95f), (4.6f, 11.2f, 6.9f, 10.6f, 1.25f)
        };

        /// <summary>Where nothing grows but the pasture: middle and radius, from the middle of the corral.</summary>
        internal static readonly (float x, float z, float radius)[] Bare = { (5.9f, 10.9f, 2.7f), (3.3f, 11.6f, 1.6f), (-4.5f, 8.6f, 2.3f), (-7.9f, 9.0f, 1.5f), (0f, 7.6f, 1.6f), (4.5f, 4.4f, 1.7f) };

        /// <summary>The reach of all this around the middle (m).</summary>
        public const float West = -11f, East = 11f, South = -8f, North = 15f;

        /// <summary>Metres to the fence from a point of the pasture; negative outside.</summary>
        public static float Within(float x, float z)
        {
            var p = new P2(x, z);
            var inside = false;
            var near = float.MaxValue;
            for (int i = 0, j = Fence.Length - 1; i < Fence.Length; j = i++)
            {
                P2 a = Fence[i], b = Fence[j];
                near = Math.Min(near, RegionMath.SegmentDistance(p, a, b, out _));
                if (a.v > z != b.v > z && x < (b.u - a.u) * (z - a.v) / (b.v - a.v) + a.u) inside = !inside;
            }
            return inside ? near : -near;
        }

        /// <summary>Metres from the edge of the bare earth of the corral at a point of the region: negative on it, 4 far away.</summary>
        public static float GroundEdge(P2 at)
        {
            float x = at.u - U, z = at.v - V;
            if (x < West || x > East || z < South || z > North) return 4f;
            var edge = MudEdge(x, z);
            var p = new P2(x, z);
            foreach (var (x0, z0, x1, z1, half) in Trodden)
                edge = Math.Min(edge, RegionMath.SegmentDistance(p, new P2(x0, z0), new P2(x1, z1), out _) - half);
            return Math.Min(4f, edge);
        }

        /// <summary>0 dry earth, 1 deep mud, at a point of the region.</summary>
        public static float Mud(P2 at)
        {
            float x = at.u - U, z = at.v - V;
            if (x < West || x > East || z < South || z > North) return 0f;
            var wet = 0f;
            foreach (var (mx, mz, reach, deep) in Mire)
                wet = Math.Max(wet, deep * RegionMath.SmoothStep(reach + 0.9f, reach - 0.5f, (float)Math.Sqrt((x - mx) * (x - mx) + (z - mz) * (z - mz)) + Ragged(x, z)));
            return wet;
        }

        private static float MudEdge(float x, float z)
        {
            // Pools that run into each other, not a row of discs.
            double sum = 0;
            foreach (var (mx, mz, reach, _) in Mire)
                sum += Math.Exp(-2.6 * (Math.Sqrt((x - mx) * (x - mx) + (z - mz) * (z - mz)) - reach));
            return (float)(-Math.Log(Math.Max(sum, 1e-9)) / 2.6) + Ragged(x, z);
        }

        private static float Ragged(float x, float z) => RegionMath.Noise(x * 0.9f + 31f, z * 0.9f - 17f, 8831) * 0.42f + RegionMath.Noise(x * 2.3f, z * 2.3f, 8832) * 0.16f;
    }
}
