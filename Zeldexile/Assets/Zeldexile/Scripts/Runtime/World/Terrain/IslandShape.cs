using UnityEngine;

namespace Zeldexile.World.Terrain
{
    /// <summary>
    /// Height of the prototype island at any (x, z), plus the color of each terrain face.
    /// The trials depend on these numbers:
    ///  - Mesa Alta: 26 m, more than base stamina can climb.
    ///  - Lake: the island is farther from every shore than base stamina can swim.
    ///  - Penhasco: 12 m, climbable.
    /// </summary>
    public static class IslandShape
    {
        public const float MinX = -80f, MaxX = 100f, MinZ = -80f, MaxZ = 80f;

        public const float WaterSurface = -0.4f;
        public const float LakeFloor = -4f;

        public static readonly Rect Mesa = Rect.MinMaxRect(-12f, -52f, 2f, -42f);
        public const float MesaHeight = 26f;
        public static readonly Rect Penhasco = Rect.MinMaxRect(-40f, 20f, -22f, 44f);
        public const float PenhascoHeight = 12f;
        public static readonly Rect Lake = Rect.MinMaxRect(12f, -29f, 68f, 29f);
        public static readonly Vector2 IslandCenter = new Vector2(40f, 0f);
        public const float IslandRadius = 2.5f;
        public const float IslandHeight = 0.6f;
        public static readonly Vector2 HillCenter = new Vector2(-5f, 29f);

        /// <summary>Areas kept nearly flat so trials, grass and buildings sit level.</summary>
        private static readonly Rect[] Flat =
        {
            Rect.MinMaxRect(-10f, -12f, 10f, 8f),   // spawn
            Rect.MinMaxRect(-16f, -54f, 14f, -26f), // grass field and mesa
            Rect.MinMaxRect(8f, -33f, 72f, 33f),    // lake shores
            Rect.MinMaxRect(66f, -20f, 94f, 16f),   // pillar gate
        };

        public static float Height(float x, float z)
        {
            var p = new Vector2(x, z);

            // Rolling ground, calmer near the trial areas.
            var flatten = 0f;
            foreach (var r in Flat) flatten = Mathf.Max(flatten, 1f - Smooth(0f, 10f, SignedDistance(p, r, 2f)));
            var rolling = (Mathf.PerlinNoise(x * 0.018f + 3.1f, z * 0.018f + 7.7f) - 0.45f) * 6f;
            var detail = (Mathf.PerlinNoise(x * 0.11f + 11f, z * 0.11f + 5f) - 0.5f) * 0.6f;
            var h = Mathf.Lerp(rolling + detail, detail * 0.5f, flatten);

            // Gentle hill (walkable).
            var hill = 1f - Smooth(0f, 9f, Vector2.Distance(p, HillCenter));
            h = Mathf.Max(h, 5f * hill * hill * (3f - 2f * hill));

            // Plateaus with cliff faces: full height inside the rect, falling off over a few meters at its edge.
            h = Plateau(h, p, Penhasco, PenhascoHeight, 2.5f, 3f);
            h = Plateau(h, p, Mesa, MesaHeight, 2.5f, 2f);

            // Lake basin and the island in the middle.
            var lake = 1f - Smooth(-3f, 0f, SignedDistance(p, Lake, 10f) + Warp(p, 4f));
            h = Mathf.Lerp(h, LakeFloor, lake);
            var island = 1f - Smooth(IslandRadius - 0.6f, IslandRadius + 1.2f, Vector2.Distance(p, IslandCenter));
            h = Mathf.Lerp(h, IslandHeight, island);

            // Mountains closing the world.
            var edge = Mathf.Min(Mathf.Min(x - MinX, MaxX - x), Mathf.Min(z - MinZ, MaxZ - z));
            var ridge = 1f - Smooth(2f, 16f, edge);
            h += ridge * (24f + Mathf.PerlinNoise(x * 0.07f, z * 0.07f) * 14f);
            return h;
        }

        // The path from the mesa bends around the cooking fire and dwindles at
        // the foot of the hill. Two shorter spurs lead to the shrine and beach.
        // Wear also controls the placement of grass, independently of mesh LOD.
        public static float Trail(float x, float z)
        {
            if (x < -8f || x > 11f || z < -26f || z > 21f) return 0f;
            var p = new Vector2(x, z);
            float edge = 0.71f * (Mathf.PerlinNoise(x * 0.61f + 7.8f, z * 0.68f + 29f) - 0.5f)
                       + 0.38f * (Mathf.PerlinNoise(x * 2.5f + 19f, z * 2.2f + 63f) - 0.5f);
            float width = 0.72f + 0.17f * Mathf.Cos(0.86f * z);
            float road = 1f - Smooth(-0.27f, 0.34f, Mathf.Abs(x - RoadX(z)) - width + edge);
            road *= Smooth(-26f, -22f, z) * (1f - Smooth(15.5f, 21f, z));
            if (z < -6f || z > 6f) return road;

            // Keep lips of turf between the separate places people stand.
            float fire = Vector2.Distance(p, new Vector2(3f, 1f)) - 1.59f;
            float prayer = new Vector2(x + 3.91f, (z - 2.53f) * 0.77f).magnitude - 1.03f;
            float turn = new Vector2(x * 0.73f, z + 1.67f).magnitude - 1.14f;
            float patch = Mathf.Min(fire, Mathf.Min(prayer, turn));
            float shrine = Track(p, new Vector2(-0.51f, -1.08f), new Vector2(-3.64f, 1.86f)) - 0.53f;
            float hearth = Track(p, new Vector2(0.2f, -1.44f), new Vector2(2.83f, 0.9f)) - 0.71f;
            float yard = 1f - Smooth(-0.23f, 0.33f, Mathf.Min(patch, Mathf.Min(shrine, hearth)) + edge);
            float beach = 1f - Smooth(0.14f, 0.77f, Mathf.Abs(z - 1.28f - 0.74f * Mathf.Sin(0.92f * x)) + edge);
            beach *= Smooth(3.2f, 4.25f, x) * (1f - Smooth(7.2f, 10.5f, x));
            return Mathf.Max(road, Mathf.Max(yard, beach));
        }

        private static float RoadX(float z) => 0.8f * Mathf.Sin(0.41f * z + 0.92f) - 0.18f * Mathf.Abs(z);

        private static float Track(Vector2 p, Vector2 a, Vector2 b)
        {
            var axis = b - a;
            return (p - a - axis * Mathf.Clamp01(Vector2.Dot(p - a, axis) / axis.sqrMagnitude)).magnitude;
        }

        private static float Shore(Vector2 p, float h)
        {
            float d = SignedDistance(p, Lake, 10f);
            if (d >= 9f) return 0f;
            // Follow the same inlets as the water, with a green cap on the islet.
            return (1f - Smooth(0.65f, 4.8f, d + Warp(p, 4f))) * (1f - Smooth(0.06f, IslandHeight, h));
        }

        // Refine the paint, never the collision grid. Each request is based on
        // the shared edge, so the two incident triangles always agree. A parent
        // edge has sqrt(2) times the length and its midpoint is half a child
        // edge away. The margin keeps every requested ancestor in range too.
        internal static bool RefinePaint(Vector3 p, float length)
        {
            float margin = length * 1.25f;
            if (Mathf.Abs(p.x) < 5.5f + margin && Mathf.Abs(p.z - 0.25f) < 3.85f + margin) return true;
            if (length <= 0.46f) return false;
            // RoadX changes by at most 0.508 m per metre along Z. Use the
            // shortest projected distance at that gradient for the verge.
            if (Mathf.Abs(p.z + 2.5f) < 23.5f + margin && Mathf.Abs(p.x - RoadX(p.z)) * 0.88f < 1.65f + margin)
                return true;
            if (Mathf.Abs(p.x - 7.5f) < 3.5f + margin && Mathf.Abs(p.z - 1.28f) < 1.95f + margin) return true;
            return length > 1.06f && Mathf.Abs(SignedDistance(new Vector2(p.x, p.z), Lake, 10f)) < 6f + margin;
        }

        /// <summary>Paint a continuous soil layer. Alpha exposes the shader's limestone.</summary>
        public static Color FaceColor(Vector3 center, float normalY, float variation)
        {
            var p = new Vector2(center.x, center.z);
            float h = center.y;
            float breeze = Mathf.PerlinNoise(51f + p.x * 0.19f + p.y * 0.14f, 16f + p.y * 0.29f - p.x * 0.2f);
            float straw = Smooth(0.31f, 0.71f, variation * 0.69f + breeze * 0.31f);
            var c = Color.Lerp(new Color(0.33f, 0.56f, 0.21f), new Color(0.58f, 0.75f, 0.24f), straw);
            c = Color.Lerp(c, new Color(0.69f, 0.76f, 0.29f), Smooth(1.1f, 8f, h) * (0.46f + 0.35f * straw));

            float sand = Shore(p, h);
            var beach = Color.Lerp(new Color(0.57f, 0.52f, 0.38f), new Color(0.92f, 0.81f, 0.56f),
                Smooth(WaterSurface - 0.09f, 0.09f, h + (breeze - 0.5f) * 0.23f));
            beach = Color.Lerp(beach, new Color(0.28f, 0.43f, 0.35f), Smooth(0.25f, 3.5f, WaterSurface - h));
            c = Color.Lerp(c, beach, sand);

            // Keep the grassy launch hill green even where its flank is steep.
            // Expose ochre ledges at altitude and cooler rock at the foot of a wall.
            float outcrop = Smooth(0.17f, 0.52f, 1f - normalY + (breeze - 0.5f) * 0.1f);
            float ridge = Smooth(26f, 34f, h);
            outcrop = Mathf.Max(outcrop, 0.84f * ridge) * Smooth(8f, 12f, Vector2.Distance(p, HillCenter)) * (1f - sand);
            var stone = Color.Lerp(new Color(0.27f, 0.36f, 0.42f), new Color(0.91f, 0.67f, 0.43f),
                Smooth(-2f, 32f, h + (variation - 0.5f) * 18f));
            c = Color.Lerp(c, stone, outcrop);

            float wear = Trail(p.x, p.y);
            if (wear > 0f)
            {
                float grit = Mathf.PerlinNoise(17.6f + p.x * 2.3f + p.y, 15.9f + p.y * 3.9f - p.x);
                var clay = Color.Lerp(new Color(0.60f, 0.42f, 0.27f), new Color(0.90f, 0.72f, 0.47f),
                    Smooth(0.17f, 0.81f, 0.58f * breeze + 0.42f * grit));
                float hearth = Vector2.Distance(p, new Vector2(3f, 1f)) + 0.22f * (grit - 0.5f);
                float pedestal = Mathf.Max(Mathf.Abs(p.x + 4f), Mathf.Abs(p.y - 3f));
                clay = Color.Lerp(new Color(0.23f, 0.17f, 0.14f), clay, Smooth(0.43f, 1.35f, hearth));
                clay *= 0.59f + 0.41f * Smooth(0.49f, 0.95f, pedestal);
                c = Color.Lerp(c, new Color(0.64f, 0.66f, 0.25f), Smooth(0f, 0.4f, wear));
                c = Color.Lerp(c, clay, Smooth(0.18f, 0.96f, wear));
            }
            c.a = 0.82f * outcrop;
            return c;
        }

        /// <summary>True where the terrain is green, gentle and dry: where decorative grass grows.</summary>
        public static bool IsGrassy(float x, float z)
        {
            const float e = 1f;
            var h = Height(x, z);
            var dx = Height(x + e, z) - Height(x - e, z);
            var dz = Height(x, z + e) - Height(x, z - e);
            var normalY = 1f / Mathf.Sqrt(1f + (dx * dx + dz * dz) / (4f * e * e));
            if (normalY < 0.85f || h < WaterSurface || h > 16f) return false;
            return Shore(new Vector2(x, z), h) < 0.36f && Trail(x, z) < 0.3f;
        }

        /// <summary>Low-frequency wobble added to shape edges so shores and cliffs are not straight lines.</summary>
        private static float Warp(Vector2 p, float amplitude) =>
            (Mathf.PerlinNoise(p.x * 0.07f + 41f, p.y * 0.07f + 13f) - 0.5f) * 2f * amplitude;

        private static float Plateau(float h, Vector2 p, Rect r, float top, float falloff, float warp)
        {
            var t = 1f - Smooth(-falloff, 0f, SignedDistance(p, r, 1.5f) + Warp(p, warp));
            return Mathf.Max(h, Mathf.Lerp(h, top, t));
        }

        /// <summary>Signed distance to a rounded rectangle (negative inside).</summary>
        public static float SignedDistance(Vector2 p, Rect r, float radius)
        {
            var half = r.size * 0.5f - Vector2.one * radius;
            var d = new Vector2(Mathf.Abs(p.x - r.center.x), Mathf.Abs(p.y - r.center.y)) - half;
            var outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
        }

        private static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    }
}
