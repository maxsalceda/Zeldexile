using System;

namespace Zeldexile.Domain.Regions
{
    // The plants of the sand and of the dune, and what the sea leaves on the beach. Only for a region by the sea: Sand and
    // Restinga are 0 everywhere else. What the tide draws in a line is not here: it follows the exact height (TideLine).
    public static partial class ScatterCatalog
    {
        /// <summary>Clusia and sea grape: low, round and glossy, shorn by the wind.</summary>
        public const string DuneShrub = "arbusto_praia";
        /// <summary>The palm without a trunk that holds the dune.</summary>
        public const string Guriri = "guriri";
        /// <summary>The creeper with lilac funnels that runs over the sand.</summary>
        public const string BeachCreeper = "salsa_da_praia";
        public const string DuneGrass = "capim_da_duna";
        public const string Driftwood = "madeira_do_mar";
        /// <summary>Great rounded blocks at the foot of the rocky points, in and out of the water.</summary>
        public const string SeaBoulder = "rocha_do_mar";
        /// <summary>Modelled stones (StoneGroups) standing alone in the water off the points.</summary>
        public const string SeaStack = "pedra_do_mar";
        /// <summary>Which modelled stone each variant of a sea stack is.</summary>
        public static readonly int[] SeaStacks = { 2, 0, 1, 6, 5 };

        /// <summary>The coconut palm by the sea has two more models, bowed low over the sand.</summary>
        public const int BowedPalm = 3;

        private static ScatterLayer[] Coast() => new[]
        {
            new ScatterLayer
            {
                Id = SeaStack, Spacing = 15f, Variants = SeaStacks.Length, MinScale = 1.3f, MaxScale = 2.3f, Radius = 2.6f, Free = true, AllowInWater = true,
                PathClearance = 4f, MinNormalY = 0.4f, SinkMin = 0.2f, SinkMax = 0.7f,
                Density = (s, ny) => s.StreamDistance < 14f ? 0f : s.RockyShore * Band(s.LakeDistance, -38f, -16f, -5f) * 0.6f
            },
            new ScatterLayer
            {
                Id = SeaBoulder, Spacing = 4.6f, Variants = 4, MinScale = 0.55f, MaxScale = 2.3f, Radius = 1.05f, Free = true, AllowInWater = true,
                PathClearance = 2f, MinNormalY = 0.6f, MaxTilt = 14f, SinkMin = 0.3f, SinkMax = 0.6f, Patch = 17f, Share = 0.85f, Stray = 0.25f,
                Density = (s, ny) => s.StreamDistance < 8f || s.H > 2.4f ? 0f : s.RockyShore * (1f - s.Barrier * 0.5f) * Band(s.LakeDistance, -15f, -1f, 15f)
            },
            new ScatterLayer
            {
                Id = Driftwood, Spacing = 13f, Variants = 3, MinScale = 0.7f, MaxScale = 1.25f, Radius = 0.9f, Free = true,
                PathClearance = 1.5f, MinNormalY = 0.85f, SinkMin = 0.03f, SinkMax = 0.1f,
                Density = (s, ny) => s.StreamDistance < 5f ? 0f : s.Sand * Band(s.LakeDistance, 7f, 12f, 30f) * 0.5f
            },
            new ScatterLayer
            {
                Id = DuneShrub, Spacing = 3.6f, Variants = 3, MinScale = 0.65f, MaxScale = 1.5f, Radius = 0.85f, Free = true,
                PathClearance = 1.2f, MinNormalY = 0.72f, Patch = 19f, Share = 0.5f, Stray = 0.1f,
                Density = (s, ny) => Dry(s, 3f) * (1f - s.Clearing) * s.Restinga * (1f - s.Sand) * 0.75f
            },
            new ScatterLayer
            {
                Id = Guriri, Spacing = 2.3f, Variants = 2, MinScale = 0.65f, MaxScale = 1.3f, Radius = 0.45f, Free = true,
                PathClearance = 0.8f, MinNormalY = 0.7f, Patch = 14f, Share = 0.45f, Stray = 0.06f,
                Density = (s, ny) => Dry(s, 3f) * (1f - s.Clearing) * s.Restinga * (1f - 0.75f * s.Sand) * 0.7f
            },
            new ScatterLayer
            {
                Id = BeachCreeper, Spacing = 1.35f, Variants = 3, MinScale = 0.75f, MaxScale = 1.35f, Free = true,
                PathClearance = 0.3f, MinNormalY = 0.8f, SinkMin = 0f, SinkMax = 0.02f, Patch = 12f, Share = 0.5f, Stray = 0.02f,
                Density = (s, ny) => Dry(s, 3f) * Math.Max(s.Restinga * (0.25f + 0.75f * s.Sand), s.Sand * Near(-s.LakeDistance, -24f, -16f) * 0.35f) * 0.8f
            },
            new ScatterLayer
            {
                Id = DuneGrass, Spacing = 1.05f, Variants = 2, MinScale = 0.6f, MaxScale = 1.25f, Free = true,
                PathClearance = 0.3f, MinNormalY = 0.7f, SinkMin = 0.01f, SinkMax = 0.04f, Patch = 8f, Share = 0.5f, Stray = 0.14f,
                Density = (s, ny) => Dry(s, 3f) * (1f - s.Forest) * s.Restinga * (0.35f + 0.65f * s.Sand) * 0.75f
            }
        };

        /// <summary>How much of a layer of the woods stands on the dune: the trees that flower or grow tall keep behind it, a few low ones come through.</summary>
        private static float BehindTheDune(string layer, in TerrainSample s)
        {
            switch (layer)
            {
                case Jequitiba: case FigTree: case MangoTree: case Flamboyant: case PinkIpe: case YellowIpe: case Jacaranda: case Quaresmeira:
                case SilkFloss: case Manaca: case Sapucaia: case Araucaria: case Cypress: case Willow: case Jucara: case TreeFern: case BananaPlant:
                case Bamboo: case Embauba: case OrangeTree: case PearTree: case Jabuticaba: case Buriti: case DeadTree:
                case Fern: case Log: case Stump: return Math.Max(0f, 1f - 1.6f * s.Restinga) * (1f - s.RockyShore * (1f - RegionMath.SmoothStep(12f, 30f, s.LakeDistance)));
                case BroadTree: case Bush: return 1f - 0.75f * s.Restinga;
                default: return 1f;
            }
        }

        /// <summary>Layers of the valley that live otherwise by the sea. Each call of Default gives new layers, so the valley's stay as they are.</summary>
        private static void SettleByTheSea(ScatterLayer layer)
        {
            switch (layer.Id)
            {
                case CoconutPalm:
                    // Groves with open beach between them, from the upper sand to behind the dune; never where the waves run.
                    layer.Variants = BowedPalm + 2;
                    layer.Patch = 41f;
                    layer.Share = 0.5f;
                    layer.Stray = 0.09f;
                    layer.Density = (s, ny) => Dry(s, 6f) * (s.LakeDistance < 17f ? 0f : 1f) * (1f - s.Clearing) * (1f - s.Forest) * (1f - s.RockyShore) *
                        Math.Max(Math.Max(s.Sand * Band(s.LakeDistance, 19f, 28f, 60f), s.Restinga) * 0.3f, s.Palms * 0.35f);
                    // Out on the sand they bow to the sea; behind the dune they stand like those of the valley.
                    layer.PickVariant = (s, v) => v >= BowedPalm && s.Sand < 0.35f ? v - BowedPalm : v;
                    break;
                case CashewTree:
                    layer.Share = 0.45f;
                    layer.Density = (s, ny) => Dry(s, 6f) * Bare(s) * (1f - s.Forest) * s.Restinga * (1f - s.Sand) * (1f - s.Sand) * 0.3f;
                    break;
            }
        }
    }
}
