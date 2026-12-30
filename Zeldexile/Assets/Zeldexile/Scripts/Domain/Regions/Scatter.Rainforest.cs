using System;

namespace Zeldexile.Domain.Regions
{
    // The undergrowth of the rain forest, only for a region by the sea (Scatter.Regions). None of it is solid and none asks
    // for room among the crowns: it grows under the giants. TerrainSample.Litter is 0 everywhere else.
    public static partial class ScatterCatalog
    {
        public const string LowPalm = "palmeirinha";
        public const string Heliconia = "heliconia";
        public const string Taioba = "taioba";
        public const string Guaimbe = "guaimbe";
        public const string FernStand = "samambaial";
        public const string Litter = "folhico";
        /// <summary>The fallen trunk of the closed forest: a "tronco_caido" under moss and bromeliads.</summary>
        public const string MossyLog = "tronco_musgo";

        private static ScatterLayer[] Rainforest() => new[]
        {
            new ScatterLayer
            {
                Id = LowPalm, Spacing = 3f, Variants = 2, MinScale = 0.75f, MaxScale = 1.3f, Free = true, Sprawl = 1.5f,
                PathClearance = 1.9f, MinNormalY = 0.72f, SinkMin = 0.02f, SinkMax = 0.06f, Patch = 24f, Share = 0.55f, Stray = 0.12f,
                Density = (s, ny) => Dry(s, 1.2f) * Under(s) * Thick(s) * Math.Max(s.Jungle * 0.72f, s.Forest * 0.09f)
            },
            new ScatterLayer
            {
                Id = Heliconia, Spacing = 2.4f, Variants = 2, MinScale = 0.8f, MaxScale = 1.2f, Free = true, Sprawl = 1.4f,
                PathClearance = 1.7f, MinNormalY = 0.74f, SinkMin = 0.02f, SinkMax = 0.06f, Patch = 13f, Share = 0.32f, Stray = 0.01f,
                Density = (s, ny) => Dry(s, 0.8f) * Under(s) * Math.Max(s.Jungle * (0.30f + 0.45f * Near(s.StreamDistance, 3f, 16f)),
                    Edge(s.Forest) * 0.28f)
            },
            new ScatterLayer
            {
                Id = Taioba, Spacing = 2.1f, Variants = 3, MinScale = 0.75f, MaxScale = 1.3f, Free = true, Sprawl = 1.2f,
                PathClearance = 1.4f, MinNormalY = 0.7f, SinkMin = 0.01f, SinkMax = 0.05f, Patch = 12f, Share = 0.36f, Stray = 0.03f,
                Density = (s, ny) => Dry(s, 0.4f) * Under(s) * Math.Max(s.Jungle * (0.24f + 0.40f * s.Moisture), s.Forest * 0.55f * Near(s.StreamDistance, 1.5f, 9f))
            },
            new ScatterLayer
            {
                Id = Guaimbe, Spacing = 2.5f, Variants = 2, MinScale = 0.8f, MaxScale = 1.35f, Free = true, Sprawl = 1.3f,
                PathClearance = 1.5f, MinNormalY = 0.66f, SinkMin = 0.01f, SinkMax = 0.05f, Patch = 17f, Share = 0.42f, Stray = 0.08f,
                Density = (s, ny) => Dry(s, 0.8f) * Under(s) * Thick(s) * Math.Max(s.Jungle * 0.58f, s.Forest * 0.06f)
            },
            new ScatterLayer
            {
                Id = FernStand, Spacing = 2.4f, Variants = 2, MinScale = 0.75f, MaxScale = 1.25f, Free = true, Sprawl = 1.1f,
                PathClearance = 1.0f, MinNormalY = 0.62f, SinkMin = 0.01f, SinkMax = 0.05f, Patch = 15f, Share = 0.5f, Stray = 0.1f,
                Density = (s, ny) => Dry(s, 0.5f) * Under(s) * Math.Max(s.Jungle * 0.48f, s.Forest * (0.05f + 0.35f * Near(s.StreamDistance, 1f, 8f)))
            },
            new ScatterLayer
            {
                Id = Litter, Spacing = 2.15f, Variants = 2, MinScale = 0.8f, MaxScale = 1.3f, Free = true,
                PathClearance = 0.5f, MinNormalY = 0.78f,
                Density = (s, ny) => Dry(s, 0.6f) * Under(s) * s.Litter * 0.68f
            }
        };

        /// <summary>The small ferns and the round bushes of every wood give room to the great leaves above them.</summary>
        private static void SettleInTheRainforest(ScatterLayer layer)
        {
            if (layer.Id != Fern && layer.Id != Bush) return;
            var density = layer.Density;
            var less = layer.Id == Fern ? 0.74f : 0.6f;
            layer.Density = (s, normalY) => density(s, normalY) * (1f - less * s.Jungle);
        }

        /// <summary>What grows in the shade keeps out of clearings, off the sand and off the closed rock.</summary>
        private static float Under(TerrainSample s) => (1f - s.Clearing) * (1f - s.Sand) * (1f - s.Barrier);

        /// <summary>The rhythm of the forest: walls of leaves here, a floor one sees through there, always thick by the water.</summary>
        private static float Thick(TerrainSample s) =>
            Math.Max(0.22f + 0.78f * RegionMath.SmoothStep(0.34f, 0.60f, s.Variation), Near(s.StreamDistance, 4f, 18f));
    }
}
