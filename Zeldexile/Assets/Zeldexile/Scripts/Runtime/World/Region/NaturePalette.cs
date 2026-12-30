using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Colors of the valley: model slots (baked into vertex colors of the instanced nature meshes) and the
    /// ground, picked to match the mockups — vivid but controlled greens, warm wood, pale limestone, clear water.
    /// One place to retune the look of the whole region.
    /// </summary>
    public static class NaturePalette
    {
        private static readonly Dictionary<string, Color> Slots = new Dictionary<string, Color>
        {
            { "bark", new Color(0.50f, 0.33f, 0.21f) },
            { "barkdark", new Color(0.36f, 0.24f, 0.16f) },
            { "leaf", new Color(0.29f, 0.57f, 0.22f) },
            { "leafdark", new Color(0.13f, 0.35f, 0.21f) },
            { "leaflight", new Color(0.54f, 0.77f, 0.28f) },
            { "cypress", new Color(0.16f, 0.40f, 0.22f) },
            { "orange", new Color(1.00f, 0.56f, 0.12f) },
            { "pear", new Color(0.96f, 0.80f, 0.24f) },
            { "cone", new Color(0.46f, 0.42f, 0.16f) },
            { "fruitleaf", new Color(0.30f, 0.58f, 0.20f) },
            { "stone", new Color(0.45f, 0.44f, 0.41f) },
            { "stonelight", new Color(0.53f, 0.51f, 0.47f) },
            { "stonedark", new Color(0.35f, 0.35f, 0.34f) },
            { "moss", new Color(0.44f, 0.60f, 0.23f) },
            { "woodcut", new Color(0.87f, 0.70f, 0.46f) },
            { "fern", new Color(0.30f, 0.60f, 0.24f) },
            { "reed", new Color(0.56f, 0.68f, 0.30f) },
            { "cattail", new Color(0.46f, 0.30f, 0.18f) },
            { "stem", new Color(0.34f, 0.58f, 0.22f) },
            { "petal", new Color(0.98f, 0.98f, 0.95f) },
            { "petalyellow", new Color(1.00f, 0.84f, 0.20f) },
            { "flowercenter", new Color(0.99f, 0.74f, 0.16f) },
            { "wood", new Color(0.66f, 0.44f, 0.24f) },
            { "wooddark", new Color(0.47f, 0.31f, 0.18f) },
            { "rope", new Color(0.82f, 0.72f, 0.52f) },
            { "litter", new Color(0.64f, 0.47f, 0.24f) },
            { "grass", new Color(0.42f, 0.68f, 0.26f) },
        };

        /// <summary>How much each slot moves in the wind (vertex alpha).</summary>
        public static float Sway(string slot)
        {
            switch (slot)
            {
                case "leaf":
                case "leafdark":
                case "leaflight":
                case "cypress":
                case "orange":
                case "pear":
                case "petal":
                case "petalyellow":
                case "flowercenter":
                case "reed":
                case "cattail":
                case "stem":
                case "fern":
                case "fruitleaf":
                    return 1f;
                case "bark":
                    return 0.15f;
                default:
                    return 0f;
            }
        }

        public static Color Slot(string slot) => Slots.TryGetValue(slot, out var c) ? c : new Color(1f, 0f, 1f);

        // ---------------- ground

        private static readonly Color GrassA = new Color(0.37f, 0.63f, 0.22f);
        private static readonly Color GrassB = new Color(0.47f, 0.71f, 0.26f);
        private static readonly Color GrassHigh = new Color(0.55f, 0.70f, 0.32f);
        private static readonly Color GrassDry = new Color(0.62f, 0.70f, 0.30f);
        private static readonly Color ForestFloor = new Color(0.27f, 0.46f, 0.19f);
        private static readonly Color ForestLitter = new Color(0.42f, 0.42f, 0.20f);
        private static readonly Color LeafMould = new Color(0.37f, 0.31f, 0.18f), LeafDrift = new Color(0.46f, 0.38f, 0.22f), WallMoss = new Color(0.27f, 0.42f, 0.16f);
        private static readonly Color Dirt = new Color(0.76f, 0.60f, 0.38f);
        private static readonly Color DirtEdge = new Color(0.62f, 0.56f, 0.32f);
        private static readonly Color Sand = new Color(0.90f, 0.83f, 0.60f);
        private static readonly Color SandWet = new Color(0.74f, 0.67f, 0.48f);
        /// <summary>The sand of the sea: paler than that of the lake, warm, a little darker where the tide has just been.</summary>
        internal static readonly Color SeaSand = new Color(0.94f, 0.87f, 0.69f);
        private static readonly Color SeaSandDamp = new Color(0.84f, 0.75f, 0.57f);
        private static readonly Color SeaBed = new Color(0.86f, 0.82f, 0.64f);
        private static readonly Color DuneTurf = new Color(0.52f, 0.62f, 0.29f);
        private static readonly Color LakeBedShallow = new Color(0.78f, 0.72f, 0.52f);
        private static readonly Color LakeBedDeep = new Color(0.46f, 0.50f, 0.36f);
        private static readonly Color LakeSilt = new Color(0.66f, 0.63f, 0.49f);
        private static readonly Color LakeAbyss = new Color(0.40f, 0.44f, 0.46f);
        private static readonly Color StreamBed = new Color(0.66f, 0.62f, 0.50f);
        private static readonly Color RockDark = new Color(0.58f, 0.60f, 0.62f);
        private static readonly Color Mud = new Color(0.48f, 0.44f, 0.30f);

        /// <summary>
        /// Soil color at a terrain point from the land data, its steepness and a hash; alpha is how rocky it is
        /// (0 soil, 1 bare stone). The terrain shader paints the stone itself, so the soil underneath stays clean.
        /// Paths read as packed earth with grassy, irregular edges; shores turn to sand. Below zero, alpha is how much of
        /// the ground is sand of the sea: the shader draws its ripples and its ragged edge (ZxSand, Meadow.cginc).
        /// </summary>
        public static Color Ground(in TerrainSample s, float h, float normalY, float hash)
        {
            // Water beds.
            if (s.Water == WaterKind.Lake)
            {
                var depth = Mathf.Clamp01(-h / 5f);
                var bed = Color.Lerp(LakeBedShallow, LakeBedDeep, depth);
                bed = Color.Lerp(bed, RockDark, s.RockyShore * 0.5f * (1f - Mathf.InverseLerp(4f, 12f, -h)));
                // Pale silt settles on the open floor and turns grey in the chasms; the drop-offs are bare stone.
                bed = Color.Lerp(bed, LakeSilt, Mathf.InverseLerp(12f, 21f, -h));
                bed = Color.Lerp(bed, LakeAbyss, Mathf.InverseLerp(26f, 37f, -h));
                var wall = Mathf.InverseLerp(0.87f, 0.72f, normalY + (hash - 0.5f) * 0.06f) * Mathf.InverseLerp(1.4f, 3f, -h);
                if (s.Sand > 0f)
                {
                    var seabed = Color.Lerp(Color.Lerp(SeaSandDamp, SeaBed, Mathf.InverseLerp(0.1f, 1f, -h)), bed, Mathf.InverseLerp(3f, 14f, -h) * 0.7f);
                    var c0 = Vary(Color.Lerp(bed, seabed, s.Sand), hash, 0.03f);
                    return wall > 0.02f ? WithRock(c0, wall) : new Color(c0.r, c0.g, c0.b, -s.Sand);
                }

                return WithRock(Vary(bed, hash, 0.08f), wall);
            }

            if (s.Water == WaterKind.Stream) return WithRock(Vary(Color.Lerp(StreamBed, RockDark, hash * 0.5f), hash, 0.1f), 0f);

            // Steep faces and cliffs: bare stone.
            var steep = Mathf.InverseLerp(0.8f, 0.62f, normalY);
            var rockiness = Mathf.Max(steep, Mathf.Max(s.Cliff, s.Falls * 0.7f));

            // Grass: lighter in the open, warmer on dry heights, darker under trees.
            var grass = Color.Lerp(GrassA, GrassB, Mathf.SmoothStep(0f, 1f, s.Variation));
            grass = Color.Lerp(grass, GrassHigh, Mathf.InverseLerp(30f, 90f, h) * 0.7f);
            grass = Color.Lerp(grass, GrassDry, (1f - s.Moisture) * 0.25f * (1f - s.Forest));
            var shade = Mathf.Max(s.Forest, s.SparseForest * 0.5f) * (1f - s.Clearing);
            var floor = Color.Lerp(ForestFloor, ForestLitter, hash > 0.72f ? 0.6f : 0f);
            grass = Color.Lerp(grass, floor, shade * 0.85f);
            if (s.Litter > 0f) grass = Color.Lerp(grass, Color.Lerp(WallMoss, Color.Lerp(LeafMould, LeafDrift, hash), Mathf.InverseLerp(0.76f, 0.90f, normalY)), s.Litter * 0.9f);
            var orchard = Mathf.Max(s.OrangeOrchard, s.PearOrchard);
            grass = Color.Lerp(grass, GrassDry, orchard * 0.12f);

            // Shores: sand on beaches, darker wet sand at the waterline, mud by reeds and streams.
            var nearLake = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 9f, s.LakeDistance));
            var beach = s.Beach * (1f - s.RockyShore) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 16f, s.LakeDistance)));
            var shore = Color.Lerp(Sand, SandWet, 1f - Mathf.InverseLerp(0.2f, 1.2f, h));
            var muddy = Mathf.Max(nearLake * (1f - s.Beach) * 0.55f, (1f - Mathf.InverseLerp(0f, 1.6f, s.StreamDistance)) * 0.6f);

            var c = grass;
            c = Color.Lerp(c, Mud, muddy * (1f - s.RockyShore));
            c = Color.Lerp(c, shore, beach);
            var stone = Mathf.Max(rockiness, nearLake * s.RockyShore);
            // The wet walls of the rain forest: moss from foot to rim, bare stone only in between.
            if (s.Litter > 0f && stone > 0f)
            {
                c = Color.Lerp(c, Color.Lerp(WallMoss, ForestFloor, hash * 0.6f), stone);
                stone *= 1f - s.Litter;
            }

            // By the sea the turf of the dune dries out and the sand takes over; the shader needs to know how much of it.
            var sandy = 0f;
            if (s.Sand > 0f || s.Restinga > 0f)
            {
                c = Color.Lerp(grass, DuneTurf, s.Restinga * 0.75f);
                c = Color.Lerp(c, Color.Lerp(SeaSandDamp, SeaSand, Mathf.InverseLerp(0.25f, 0.95f, h)), s.Sand);
                stone *= 1f - s.Sand * (1f - steep);
                // At the foot of a rock the ground between the stone and the beach is sand.
                c = Color.Lerp(c, SeaSand, stone * Mathf.InverseLerp(6f, 3f, h));
                sandy = s.Sand * (1f - Mathf.Clamp01(stone));
            }

            // Under paths: trampled, yellowed grass. The earth itself is the path strip drawn on top
            // (PathRibbonBuilder), whose smooth edge the terrain faces could not draw.
            if (s.Path > 0.02f)
            {
                var dirt = Color.Lerp(DirtEdge, Dirt, 0.35f);
                c = Color.Lerp(c, dirt, s.Path * 0.7f);
            }

            if (sandy > 0.01f && stone < 0.02f)
            {
                c = Vary(c, hash, 0.02f);
                return new Color(c.r, c.g, c.b, -sandy * (1f - s.Path * 0.6f));
            }

            return WithRock(Vary(c, hash, 0.045f), stone);
        }

        private static Color WithRock(Color c, float rock) => new Color(c.r, c.g, c.b, Mathf.Clamp01(rock));

        private static Color Vary(Color c, float hash, float amount)
        {
            var k = 1f + (hash - 0.5f) * 2f * amount;
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }
    }
}
