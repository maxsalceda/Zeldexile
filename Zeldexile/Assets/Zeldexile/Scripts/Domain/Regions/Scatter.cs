using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Zeldexile.Domain.Regions
{
    /// <summary>One placed object: which layer and model variant, where, and how it is turned and scaled.</summary>
    public struct ScatterInstance
    {
        public int Layer;
        public int Variant;
        public float U;
        public float V;
        /// <summary>Ground height above the lake at the instance.</summary>
        public float H;
        /// <summary>Degrees around the vertical.</summary>
        public float Yaw;
        public float Scale;
        /// <summary>Tilt in degrees (logs lie along the slope, rocks lean), around Yaw's right axis.</summary>
        public float Tilt;
        /// <summary>How far the base sits below the ground (rocks look embedded).</summary>
        public float Sink;
        /// <summary>Jitter cell of the layer grid. With the region and layer ids it makes a stable object id.</summary>
        public int CellU;
        public int CellV;
    }

    /// <summary>A family of objects scattered by rules over the region.</summary>
    public sealed class ScatterLayer
    {
        public string Id;
        /// <summary>Spacing of the jitter grid (one candidate per cell).</summary>
        public float Spacing;
        public int Variants = 1;
        public float MinScale = 1f;
        public float MaxScale = 1f;
        /// <summary>Footprint radius at scale 1, for the shared occupancy of solid objects (0 = not solid).</summary>
        public float Radius;
        /// <summary>
        /// Clear distance kept from path edges. A low, wide crown keeps well back: over a road it would swallow the
        /// camera that follows the hero, which nothing holds out of the leaves.
        /// </summary>
        public float PathClearance = 1f;
        public float MinNormalY = 0.75f;
        public float MaxTilt;
        public float SinkMin;
        public float SinkMax;
        public bool AllowInWater;
        /// <summary>Probability (0..1) of keeping the candidate at this spot.</summary>
        public Func<TerrainSample, float, float> Density;
        /// <summary>Optional: chooses the variant from the spot (e.g. orchard fruit kind).</summary>
        public Func<TerrainSample, int, int> PickVariant;
        /// <summary>Trees: the candidate falls anywhere in its cell, so no row or column of the grid can be read.</summary>
        public bool Free;
        /// <summary>Room a tree keeps around itself at scale 1 (trees stand at least the sum of both apart); 0 = none.</summary>
        public float Crown;
        /// <summary>
        /// How far from the trunk its leaves reach at the height the camera flies, at scale 1; 0 for a crown that starts
        /// above the lens. Measured from the models (CampSkyTests keeps the numbers honest).
        /// </summary>
        public float LowLeaves;
        /// <summary>Height of its lowest leaves at scale 1, for a tree that lifts them over the camera once it is big.</summary>
        public float LeavesFrom;
        /// <summary>Reach at scale 1 of the leaves of a tall soft plant, which keeps them out of the way through a closed cleft (JungleWay).</summary>
        public float Sprawl;
        /// <summary>Size in metres of the stands a species grows in (0 = everywhere alike), the share of the land they
        /// take and how much of it grows outside them.</summary>
        public float Patch;
        public float Share = 0.5f;
        public float Stray = 0.08f;
        /// <summary>Set as whole groups of modelled stones instead of one by one (StoneGroups).</summary>
        public bool Grouped;
    }

    /// <summary>
    /// The scattering rules of the start region: trees, orchards, bushes, rocks, logs, branches, ferns, reeds and
    /// flowers, each placed from altitude, slope, moisture, distance to water and paths, and the cover areas.
    /// Deterministic: the same region data always produces the same objects, and nothing depends on other regions.
    /// </summary>
    public static partial class ScatterCatalog
    {
        public const string BroadTree = "arvore_copa";
        public const string Cypress = "cipreste";
        public const string OrangeTree = "laranjeira";
        public const string PearTree = "pereira";
        public const string FigTree = "figueira";
        public const string Jequitiba = "jequitiba";
        public const string MangoTree = "mangueira";
        public const string Araucaria = "araucaria";
        public const string PinkIpe = "ipe_rosa";
        public const string YellowIpe = "ipe_amarelo";
        public const string Jacaranda = "jacaranda";
        public const string Flamboyant = "flamboyant";
        public const string Willow = "chorao";
        public const string CashewTree = "cajueiro";
        public const string CoconutPalm = "coqueiro";
        public const string Buriti = "buriti";
        public const string Embauba = "embauba";
        public const string Quaresmeira = "quaresmeira";
        public const string Jabuticaba = "jabuticabeira";
        public const string Jucara = "jucara";
        public const string BananaPlant = "bananeira";
        public const string TreeFern = "samambaiacu";
        public const string Bamboo = "bambu";
        public const string DeadTree = "arvore_seca";
        public const string SilkFloss = "paineira";
        public const string Manaca = "manaca";
        public const string Sapucaia = "sapucaia";

        /// <summary>Every layer that is a tree (a trunk to walk around, a crown overhead), tallest first.</summary>
        public static readonly string[] Trees =
        {
            FigTree, Jequitiba, MangoTree, BroadTree, Araucaria, Cypress, PinkIpe, YellowIpe, Jacaranda, Flamboyant, Willow, CashewTree,
            CoconutPalm, Buriti, Embauba, Quaresmeira, Jabuticaba, OrangeTree, PearTree, Jucara, BananaPlant, TreeFern, Bamboo, DeadTree,
            SilkFloss, Sapucaia, Manaca
        };

        public static bool IsTree(string layer) => Array.IndexOf(Trees, layer) >= 0;
        public const string Bush = "arbusto";
        public const string Boulder = "rocha_grande";
        /// <summary>Standing stones, stacked slabs and split blocks of the broken ground.</summary>
        public const string Crag = "penedo";
        public const string Rock = "rocha";
        /// <summary>Stone lying on the land, with its own shape to climb on.</summary>
        public static bool IsStone(string layer) => layer == Boulder || layer == Crag || layer == Rock;
        /// <summary>Modelled stones in groups (StoneGroups).</summary>
        public const string Outcrop = "pedra";
        public const string Pebble = "seixo";
        public const string Log = "tronco_caido";
        public const string Branch = "galho";
        public const string Stump = "toco";
        public const string Fern = "samambaia";
        public const string Reed = "junco";
        public const string FlowerWhite = "flor_branca";
        public const string FlowerYellow = "flor_amarela";

        /// <summary>Layers in placement order: big solids first, so smaller ones fill around them.</summary>
        public static ScatterLayer[] Default()
        {
            return new[]
            {
                new ScatterLayer
                {
                    Id = Boulder, Spacing = 20f, Variants = 3, MinScale = 2.6f, MaxScale = 5.5f, Radius = 0.85f,
                    PathClearance = 2.5f, MinNormalY = 0f, MaxTilt = 12f, SinkMin = 0.25f, SinkMax = 0.45f,
                    Density = (s, ny) => Dry(s, 2f) * Math.Max(Math.Max(s.Rock * 0.75f, s.RockyShore * 0.5f * Near(s.LakeDistance, 2f, 30f)),
                        Math.Max(s.Cliff * 0.9f, (1f - ny) * 0.9f + s.Falls * 0.6f))
                },
                new ScatterLayer
                {
                    Id = Crag, Spacing = 11f, Variants = 4, MinScale = 1.5f, MaxScale = 4.6f, Radius = 1f, Free = true,
                    PathClearance = 3f, MinNormalY = 0.6f, MaxTilt = 9f, SinkMin = 0.18f, SinkMax = 0.36f,
                    Density = (s, ny) => Dry(s, 4f) * (1f - s.Clearing) * Math.Max(s.Crag * 0.42f, Open(s) * (1f - Orchard(s)) * 0.035f)
                },
                // Trees, tallest first: each one takes its room and the smaller ones fill what is left. None of them
                // keeps to the grid: a candidate falls anywhere in its cell, most cells stay empty and neighbours must
                // leave each other room, so stands thicken and thin like growth, never in rows.
                new ScatterLayer
                {
                    Id = FigTree, Spacing = 30f, MinScale = 0.9f, MaxScale = 1.15f, Radius = 2.4f, Crown = 7f, LowLeaves = 8.3f, Free = true,
                    PathClearance = 3f, MinNormalY = 0.86f,
                    Density = (s, ny) => Dry(s, 8f) * Bare(s) * Math.Max(s.Jungle * 0.42f, Math.Max(s.Forest * 0.10f, Open(s) * 0.035f))
                },
                new ScatterLayer
                {
                    Id = Jequitiba, Spacing = 14f, Variants = 2, MinScale = 0.85f, MaxScale = 1.25f, Radius = 1.4f, Crown = 4.2f, LowLeaves = 7.1f, LeavesFrom = 6f, Free = true,
                    PathClearance = 2.4f, MinNormalY = 0.8f, Patch = 90f, Share = 0.6f,
                    Density = (s, ny) => Dry(s, 5f) * Bare(s) * Math.Max(s.Jungle * 0.62f, s.Forest * 0.13f)
                },
                new ScatterLayer
                {
                    Id = MangoTree, Spacing = 12f, Variants = 2, MinScale = 0.85f, MaxScale = 1.2f, Radius = 1.3f, Crown = 4.6f, LowLeaves = 7.1f, Free = true,
                    PathClearance = 3.4f, MinNormalY = 0.84f, Patch = 70f, Share = 0.5f, Stray = 0.2f,
                    Density = (s, ny) => Dry(s, 4f) * Bare(s) * Math.Max(s.Jungle * 0.24f, Math.Max(s.Forest * 0.10f, Math.Max(s.SparseForest * 0.10f, Open(s) * 0.03f)))
                },
                new ScatterLayer
                {
                    Id = BroadTree, Spacing = 6.5f, Variants = 3, MinScale = 0.8f, MaxScale = 1.35f, Radius = 1.2f, Crown = 2.7f, LowLeaves = 5.9f, Free = true,
                    PathClearance = 2.2f, MinNormalY = 0.8f, Patch = 60f, Share = 0.75f, Stray = 0.3f,
                    Density = (s, ny) => Dry(s, 3f) * Shade(s) * Bare(s) *
                        Math.Max(s.Forest * 0.52f * (1f - s.Jungle * 0.3f), Math.Max(s.SparseForest * 0.19f, Math.Max(s.WoodedShore * 0.2f * Near(s.LakeDistance, 4f, 40f), 0.006f)))
                },
                new ScatterLayer
                {
                    Id = Araucaria, Spacing = 8f, Variants = 2, MinScale = 0.8f, MaxScale = 1.3f, Radius = 0.9f, Crown = 2.6f, LowLeaves = 5.7f, LeavesFrom = 5.4f, Free = true,
                    PathClearance = 2f, MinNormalY = 0.78f, Patch = 80f, Share = 0.45f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * (High(s) * (0.10f + s.Forest * 0.25f + s.SparseForest * 0.2f + s.Rock * 0.08f) + s.Forest * (1f - s.Jungle) * 0.03f)
                },
                new ScatterLayer
                {
                    Id = Cypress, Spacing = 6f, Variants = 2, MinScale = 0.8f, MaxScale = 1.3f, Radius = 0.8f, Crown = 1.8f, LowLeaves = 3.4f, Free = true,
                    PathClearance = 1.8f, MinNormalY = 0.75f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * (1f - s.Jungle) * (1f - s.Palms) * Clump(s, 0.55f) *
                        Math.Max(s.Forest * 0.18f, Math.Max(s.SparseForest * 0.22f, Math.Max(s.Rock * 0.2f, 0.16f * Near(s.LakeDistance, 8f, 60f) * (1f - s.Beach))))
                },
                new ScatterLayer
                {
                    Id = PinkIpe, Spacing = 7f, Variants = 2, MinScale = 0.85f, MaxScale = 1.3f, Radius = 1f, Crown = 3.2f, LowLeaves = 5.8f, Free = true,
                    PathClearance = 2f, MinNormalY = 0.8f, Patch = 55f, Share = 0.4f, Stray = 0.15f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * (1f - s.Jungle) *
                        Math.Max(s.Blossom * 0.7f, Math.Max(s.Forest * 0.035f, Math.Max(s.SparseForest * 0.08f, Open(s) * (0.03f + 0.04f * Near(s.PathDistance, 4f, 18f)))))
                },
                new ScatterLayer
                {
                    Id = YellowIpe, Spacing = 7f, Variants = 2, MinScale = 0.85f, MaxScale = 1.25f, Radius = 0.9f, Crown = 2.6f, LowLeaves = 4.3f, Free = true,
                    PathClearance = 2f, MinNormalY = 0.78f, Patch = 65f, Share = 0.3f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * (1f - s.Jungle) *
                        Math.Max(s.Blossom * 0.16f, Math.Max(s.SparseForest * 0.08f, Math.Max(s.Rock * 0.05f, Open(s) * 0.03f)))
                },
                new ScatterLayer
                {
                    Id = Jacaranda, Spacing = 8f, Variants = 2, MinScale = 0.85f, MaxScale = 1.25f, Radius = 1f, Crown = 3.4f, LowLeaves = 5.7f, Free = true,
                    PathClearance = 2f, MinNormalY = 0.82f, Patch = 75f, Share = 0.3f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * (1f - s.Jungle) *
                        Math.Max(s.Blossom * 0.2f, Math.Max(s.SparseForest * 0.07f, Open(s) * (0.05f + 0.05f * Near(s.PathDistance, 4f, 20f))))
                },
                new ScatterLayer
                {
                    Id = Flamboyant, Spacing = 9f, Variants = 2, MinScale = 0.85f, MaxScale = 1.2f, Radius = 1.1f, Crown = 4.2f, LowLeaves = 6.3f, Free = true,
                    PathClearance = 4f, MinNormalY = 0.84f, Patch = 85f, Share = 0.35f, Stray = 0.03f,
                    Density = (s, ny) => Dry(s, 4f) * Bare(s) * (1f - s.Forest) * Math.Max(s.Blossom * 0.14f, Open(s) * 0.09f)
                },
                new ScatterLayer
                {
                    Id = Willow, Spacing = 7f, Variants = 2, MinScale = 0.85f, MaxScale = 1.25f, Radius = 0.9f, Crown = 3f, LowLeaves = 6.9f, Free = true,
                    PathClearance = 3.5f, MinNormalY = 0.72f, Patch = 45f, Share = 0.65f, Stray = 0.15f,
                    Density = (s, ny) => (1f - s.Clearing) * (1f - s.Beach * 0.9f) * (1f - s.RockyShore) * (1f - Orchard(s)) * Math.Max(
                        Band(s.LakeDistance, 2.5f, 5f, 16f) * (0.3f + s.WoodedShore * 0.4f + s.Reeds * 0.3f), Band(s.StreamDistance, 1.6f, 3f, 10f) * 0.75f)
                },
                new ScatterLayer
                {
                    Id = CashewTree, Spacing = 7f, Variants = 2, MinScale = 0.85f, MaxScale = 1.25f, Radius = 1f, Crown = 2.8f, LowLeaves = 5.8f, Free = true,
                    PathClearance = 4.5f, MinNormalY = 0.8f, Patch = 50f, Share = 0.35f,
                    Density = (s, ny) => Dry(s, 6f) * Bare(s) * (1f - s.Forest) *
                        Math.Max(s.Beach * Near(s.LakeDistance, 8f, 50f) * 0.3f, Math.Max(s.Rock * 0.06f, Open(s) * 0.03f))
                },
                new ScatterLayer
                {
                    Id = CoconutPalm, Spacing = 5f, Variants = 3, MinScale = 0.8f, MaxScale = 1.25f, Radius = 0.55f, Crown = 1.6f, LowLeaves = 4.7f, Free = true,
                    PathClearance = 1.5f, MinNormalY = 0.7f, Patch = 30f, Share = 0.6f, Stray = 0.25f,
                    Density = (s, ny) => Dry(s, 1.5f) * (1f - s.Clearing) * (1f - s.Forest) * (1f - s.RockyShore) *
                        Math.Max(Band(s.LakeDistance, 1.5f, 4f, 30f) * s.Beach * 0.8f, s.Palms * 0.8f * Near(s.LakeDistance, 6f, 70f))
                },
                new ScatterLayer
                {
                    Id = Buriti, Spacing = 5f, Variants = 2, MinScale = 0.8f, MaxScale = 1.25f, Radius = 0.6f, Crown = 1.8f, LowLeaves = 3.4f, Free = true,
                    PathClearance = 1.5f, MinNormalY = 0.7f, Patch = 40f, Share = 0.55f, Stray = 0.06f,
                    Density = (s, ny) => (1f - s.Clearing) * (1f - s.Beach) * (1f - s.RockyShore) * Math.Max(
                        Band(s.LakeDistance, 1.5f, 3f, 18f) * Math.Max(s.Reeds * 0.8f, s.Palms * 0.4f), Band(s.StreamDistance, 1.2f, 2.5f, 9f) * 0.5f * (1f - s.Falls))
                },
                new ScatterLayer
                {
                    Id = Embauba, Spacing = 5.5f, Variants = 2, MinScale = 0.8f, MaxScale = 1.25f, Radius = 0.5f, Crown = 1.6f, LowLeaves = 3.6f, Free = true,
                    PathClearance = 1.5f, MinNormalY = 0.76f, Patch = 35f, Share = 0.45f,
                    Density = (s, ny) => Dry(s, 2f) * Bare(s) * Math.Max(Edge(s.Forest) * 0.22f, Math.Max(s.Jungle * 0.13f, s.SparseForest * 0.05f))
                },
                new ScatterLayer
                {
                    Id = Quaresmeira, Spacing = 6f, MinScale = 0.8f, MaxScale = 1.25f, Radius = 0.6f, Crown = 1.8f, LowLeaves = 3.5f, Free = true,
                    PathClearance = 1.6f, MinNormalY = 0.76f, Patch = 45f, Share = 0.35f,
                    Density = (s, ny) => Dry(s, 2f) * Bare(s) * (1f - s.Jungle) *
                        Math.Max(Edge(s.Forest) * 0.16f, Math.Max(s.Blossom * 0.12f, Math.Max(s.SparseForest * 0.05f, Open(s) * 0.012f)))
                },
                new ScatterLayer
                {
                    Id = Jabuticaba, Spacing = 6f, MinScale = 0.85f, MaxScale = 1.2f, Radius = 0.7f, Crown = 1.8f, LowLeaves = 3.0f, Free = true,
                    PathClearance = 1.6f, MinNormalY = 0.82f, Patch = 40f, Share = 0.4f,
                    Density = (s, ny) => Dry(s, 3f) * (1f - s.Clearing) * (1f - s.Forest) *
                        Math.Max(Edge(Orchard(s)) * 0.2f, Math.Max(Orchard(s) * 0.03f, Open(s) * 0.008f))
                },
                new ScatterLayer
                {
                    Id = OrangeTree, Spacing = 5f, Variants = 4, MinScale = 0.85f, MaxScale = 1.2f, Radius = 1f, Crown = 2.1f, LowLeaves = 3.6f, Free = true,
                    PathClearance = 1.8f, MinNormalY = 0.82f, Patch = 38f, Share = 0.8f, Stray = 0.35f,
                    Density = (s, ny) => Dry(s, 4f) * (1f - s.Clearing) * Math.Max(Smooth(s.OrangeOrchard, 0.25f, 0.6f) * 0.46f,
                        0.012f * (1f - s.Forest) * Near(s.PathDistance, 3f, 14f))
                },
                new ScatterLayer
                {
                    Id = PearTree, Spacing = 5f, Variants = 4, MinScale = 0.85f, MaxScale = 1.2f, Radius = 1f, Crown = 2.1f, LowLeaves = 3.2f, Free = true,
                    PathClearance = 1.8f, MinNormalY = 0.82f, Patch = 38f, Share = 0.8f, Stray = 0.35f,
                    Density = (s, ny) => Dry(s, 4f) * (1f - s.Clearing) * Math.Max(Smooth(s.PearOrchard, 0.25f, 0.6f) * 0.46f,
                        0.009f * (1f - s.Forest) * Near(s.PathDistance, 3f, 14f))
                },
                new ScatterLayer
                {
                    Id = Jucara, Spacing = 4f, Variants = 2, MinScale = 0.8f, MaxScale = 1.3f, Radius = 0.35f, Crown = 0.9f, Free = true,
                    PathClearance = 1.2f, MinNormalY = 0.72f, Patch = 28f, Share = 0.5f,
                    Density = (s, ny) => Dry(s, 1.5f) * Bare(s) * Math.Max(s.Jungle * 0.3f, s.Forest * s.Moisture * 0.07f)
                },
                new ScatterLayer
                {
                    Id = BananaPlant, Spacing = 4f, Variants = 2, MinScale = 0.8f, MaxScale = 1.2f, Radius = 0.6f, Crown = 1.1f, LowLeaves = 3.0f, Free = true,
                    PathClearance = 1.4f, MinNormalY = 0.75f, Patch = 26f, Share = 0.45f, Stray = 0.03f,
                    Density = (s, ny) => (1f - s.Clearing) * (1f - Orchard(s)) * (1f - s.Beach) * Math.Max(Dry(s, 1.5f) * s.Jungle * 0.12f,
                        Band(s.StreamDistance, 1.5f, 3f, 11f) * 0.26f * (0.4f + s.Forest))
                },
                new ScatterLayer
                {
                    Id = TreeFern, Spacing = 4f, Variants = 2, MinScale = 0.8f, MaxScale = 1.25f, Radius = 0.4f, Crown = 1f, LowLeaves = 2.8f, Free = true,
                    PathClearance = 1.2f, MinNormalY = 0.7f, Patch = 24f, Share = 0.45f,
                    Density = (s, ny) => Dry(s, 1f) * Bare(s) * Math.Max(s.Jungle * (0.10f + 0.18f * s.Moisture), s.Forest * s.Moisture * 0.06f * Near(s.StreamDistance, 2f, 14f))
                },
                new ScatterLayer
                {
                    Id = Bamboo, Spacing = 5f, Variants = 2, MinScale = 0.85f, MaxScale = 1.2f, Radius = 1.1f, Crown = 1.8f, LowLeaves = 4.1f, Free = true,
                    PathClearance = 2f, MinNormalY = 0.66f, Patch = 55f, Share = 0.55f, Stray = 0.05f,
                    Density = (s, ny) => (1f - s.Clearing) * (1f - s.Beach) * (1f - Orchard(s)) * Math.Max(Band(s.StreamDistance, 2f, 4f, 13f) * 0.8f,
                        Math.Max(Band(s.LakeDistance, 3f, 6f, 20f) * s.WoodedShore * 0.5f, Dry(s, 2f) * s.Jungle * 0.05f))
                },
                new ScatterLayer
                {
                    Id = DeadTree, Spacing = 14f, Variants = 2, MinScale = 0.8f, MaxScale = 1.3f, Radius = 0.8f, Crown = 1.2f, LowLeaves = 4.6f, Free = true,
                    PathClearance = 1.8f, MinNormalY = 0.7f,
                    Density = (s, ny) => Dry(s, 3f) * (1f - s.Clearing) * (1f - Orchard(s)) * Math.Max(s.Rock * 0.2f, Math.Max(s.Forest * 0.012f, Open(s) * 0.006f))
                },
                // The last to come take the room that is left: no tree that was already here moves for them.
                new ScatterLayer
                {
                    Id = SilkFloss, Spacing = 11f, Variants = 2, MinScale = 0.85f, MaxScale = 1.15f, Radius = 1.2f, Crown = 3.6f, LowLeaves = 7.6f, Free = true,
                    PathClearance = 8f, MinNormalY = 0.8f, Patch = 80f, Share = 0.55f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * (1f - s.Jungle) *
                        Math.Max(s.Blossom * 0.30f, Math.Max(s.Forest * 0.08f, Math.Max(s.SparseForest * 0.07f, Open(s) * 0.016f)))
                },
                new ScatterLayer
                {
                    Id = Sapucaia, Spacing = 9f, MinScale = 0.85f, MaxScale = 1.2f, Radius = 0.9f, Crown = 2.6f, LowLeaves = 4.3f, Free = true,
                    PathClearance = 2.4f, MinNormalY = 0.78f, Patch = 70f, Share = 0.4f,
                    Density = (s, ny) => Dry(s, 3f) * Bare(s) * Math.Max(s.Forest * 0.14f, Math.Max(s.Jungle * 0.18f, Math.Max(s.SparseForest * 0.10f, Open(s) * 0.02f)))
                },
                new ScatterLayer
                {
                    Id = Manaca, Spacing = 6f, MinScale = 0.8f, MaxScale = 1.25f, Radius = 0.7f, Crown = 2f, LowLeaves = 4.7f, Free = true,
                    PathClearance = 1.8f, MinNormalY = 0.74f, Patch = 45f, Share = 0.35f,
                    Density = (s, ny) => Dry(s, 2f) * Bare(s) *
                        Math.Max(Edge(s.Forest) * 0.10f, Math.Max(s.Blossom * 0.10f, Math.Max(s.Jungle * 0.07f, Math.Max(s.SparseForest * 0.03f, Open(s) * 0.004f))))
                },
                new ScatterLayer
                {
                    Id = Log, Spacing = 24f, Variants = 2, MinScale = 0.8f, MaxScale = 1.3f, Radius = 1.6f,
                    PathClearance = 2f, MinNormalY = 0.82f, MaxTilt = 4f, SinkMin = 0.05f, SinkMax = 0.15f,
                    Density = (s, ny) => Dry(s, 1.5f) * Math.Max(s.Forest * 0.45f, Math.Max(s.SparseForest * 0.25f, 0.35f * Near(s.StreamDistance, 1.5f, 10f) * Math.Max(s.Forest, s.SparseForest)))
                },
                new ScatterLayer
                {
                    Id = Stump, Spacing = 26f, Variants = 1, MinScale = 0.8f, MaxScale = 1.3f, Radius = 0.5f,
                    PathClearance = 1.5f, MinNormalY = 0.8f, SinkMin = 0.05f, SinkMax = 0.1f,
                    Density = (s, ny) => Dry(s, 2f) * Math.Max(s.Forest * 0.35f, s.SparseForest * 0.2f)
                },
                new ScatterLayer
                {
                    Id = Rock, Spacing = 7f, Variants = 3, MinScale = 0.7f, MaxScale = 1.8f, Radius = 0.7f,
                    PathClearance = 1.2f, MinNormalY = 0.35f, MaxTilt = 18f, SinkMin = 0.12f, SinkMax = 0.3f,
                    Density = (s, ny) => (s.Water == WaterKind.None ? 1f : 0.5f) * Math.Max(Math.Max(s.Rock * 0.55f, s.Falls * 0.7f),
                        Math.Max(0.45f * Near(s.StreamDistance, -0.5f, 4f), Math.Max(s.RockyShore * 0.5f * Near(s.LakeDistance, -2f, 12f), 0.03f + (1f - ny) * 0.6f)))
                },
                new ScatterLayer
                {
                    Id = Bush, Spacing = 4.5f, Variants = 3, MinScale = 0.7f, MaxScale = 1.4f, Radius = 0.7f,
                    PathClearance = 1f, MinNormalY = 0.7f,
                    Density = (s, ny) => Dry(s, 1.5f) * (1f - s.Clearing * 0.7f) * Math.Max(Math.Max(Edge(s.Forest) * 0.6f, s.Jungle * 0.75f),
                        Math.Max(s.SparseForest * 0.18f, Math.Max(s.Rock * 0.2f, Math.Max(0.3f * Near(s.StreamDistance, 1f, 8f), 0.025f))))
                },
                new ScatterLayer
                {
                    Id = Pebble, Spacing = 2.6f, Variants = 3, MinScale = 0.25f, MaxScale = 0.7f, PathClearance = -0.6f,
                    MinNormalY = 0.4f, MaxTilt = 25f, SinkMin = 0.04f, SinkMax = 0.12f, AllowInWater = true,
                    Density = (s, ny) => Math.Max(Math.Max(s.Rock * 0.25f, 0.3f * Near(s.StreamDistance, -1.5f, 3f)),
                        Math.Max(0.25f * Near(Math.Abs(s.LakeDistance), 0f, 6f) * (s.Beach + s.RockyShore), Math.Max(s.Path * 0.06f, 0.008f)))
                },
                new ScatterLayer
                {
                    Id = Branch, Spacing = 5f, Variants = 3, MinScale = 0.7f, MaxScale = 1.3f, PathClearance = 0.4f,
                    MinNormalY = 0.75f, MaxTilt = 6f,
                    Density = (s, ny) => Dry(s, 1f) * Math.Max(s.Forest * 0.3f, Math.Max(s.SparseForest * 0.15f, Orchard(s) * 0.05f))
                },
                new ScatterLayer
                {
                    Id = Fern, Spacing = 2.4f, Variants = 2, MinScale = 0.7f, MaxScale = 1.3f, PathClearance = 0.4f,
                    MinNormalY = 0.6f,
                    Density = (s, ny) => Dry(s, 0.6f) * Math.Max(s.Jungle * 0.8f,
                        Math.Max(s.Forest * s.Moisture * 0.7f, 0.45f * Near(s.StreamDistance, 0.6f, 6f) * (0.4f + s.Forest + s.SparseForest)) * Clump(s, 0.35f))
                },
                new ScatterLayer
                {
                    Id = Reed, Spacing = 1.5f, Variants = 2, MinScale = 0.7f, MaxScale = 1.25f, PathClearance = 0.6f,
                    MinNormalY = 0.6f, AllowInWater = true,
                    Density = (s, ny) => Math.Max(
                        (0.15f + s.Reeds * 0.75f) * Band(s.LakeDistance, -4f, -0.5f, 1.5f) * (1f - s.Beach * 0.8f) * (1f - s.RockyShore),
                        0.32f * Band(s.StreamDistance, -1.2f, 0f, 1.2f)) * Clump(s, 0.3f)
                },
                new ScatterLayer
                {
                    Id = FlowerWhite, Spacing = 1.7f, Variants = 2, MinScale = 0.7f, MaxScale = 1.2f, PathClearance = 0.2f,
                    MinNormalY = 0.82f,
                    Density = (s, ny) => Dry(s, 0.5f) * Meadow(s) * (s.Flowers * 0.55f + 0.05f) * Clump(s, 0.4f)
                },
                new ScatterLayer
                {
                    Id = FlowerYellow, Spacing = 1.9f, Variants = 2, MinScale = 0.7f, MaxScale = 1.2f, PathClearance = 0.2f,
                    MinNormalY = 0.82f,
                    Density = (s, ny) => Dry(s, 0.5f) * Meadow(s) * (s.Flowers * 0.4f + 0.04f + Orchard(s) * 0.05f) * Clump(s, 0.55f)
                },
                // Last of all: the outcrops take the room that is left and nothing planted before them moves.
                new ScatterLayer { Id = Outcrop, Grouped = true, Spacing = StoneGroups.Cell, Variants = StoneGroups.Stones.Length, Radius = 1f, PathClearance = 1.1f, MinNormalY = 0.74f }
            };
        }

        private static float Dry(TerrainSample s, float fromWater) =>
            s.Water != WaterKind.None ? 0f : RegionMath.SmoothStep(0f, fromWater, Math.Min(s.LakeDistance, s.StreamDistance));

        private static float Orchard(TerrainSample s) => Math.Max(s.OrangeOrchard, s.PearOrchard);
        private static float Shade(TerrainSample s) => 1f - s.Cliff * 0.8f;
        /// <summary>Kept clear by people: no tree in a clearing or among the rows of an orchard.</summary>
        private static float Bare(TerrainSample s) => (1f - s.Clearing) * (1f - Orchard(s));
        /// <summary>Fields: outside the woods and off the rock.</summary>
        private static float Open(TerrainSample s) => (1f - Math.Max(s.Forest, s.SparseForest)) * (1f - s.Rock * 0.7f) * (1f - s.Cliff);
        /// <summary>The hillsides above the meadows, where the air is cooler.</summary>
        private static float High(TerrainSample s) => RegionMath.SmoothStep(20f, 42f, s.H);
        private static float Meadow(TerrainSample s) => (1f - s.Forest * 0.85f) * (1f - s.Rock * 0.7f) * (1f - s.Cliff);
        private static float Edge(float forest) => RegionMath.Clamp01(forest * (1f - forest) * 4f);
        private static float Smooth(float x, float a, float b) => RegionMath.SmoothStep(a, b, x);
        /// <summary>1 at distance a or less, falling to 0 at b.</summary>
        private static float Near(float d, float a, float b) => 1f - RegionMath.SmoothStep(a, b, d);
        /// <summary>1 between lo and mid, fading to 0 at hi; 0 below lo.</summary>
        private static float Band(float d, float lo, float mid, float hi) =>
            d < lo ? 0f : d < mid ? RegionMath.SmoothStep(lo, mid, d) : 1f - RegionMath.SmoothStep(mid, hi, d);
        /// <summary>Groups small plants into patches using the low-frequency variation.</summary>
        private static float Clump(TerrainSample s, float threshold) => RegionMath.SmoothStep(threshold - 0.15f, threshold + 0.15f, s.Variation);
    }

    /// <summary>Runs the scatter layers over a region.</summary>
    public sealed class Scatterer
    {
        /// <summary>A spot kept free of solid objects (spawn, a landmark tree, a camp).</summary>
        public struct Reserve
        {
            public P2 Center;
            public float Radius;
            /// <summary>Not even small plants grow here (the sheet of a waterfall).</summary>
            public bool Bare;
            /// <summary>Only the sky is kept: no leaf at the height of the camera, whatever stands on the ground.</summary>
            public bool Sky;
        }

        private readonly HeightField _field;
        private readonly RegionTerrain _terrain;
        private readonly ScatterLayer[] _layers;
        private readonly List<Reserve> _reserved;
        private readonly JungleWay _way;
        private readonly Dictionary<long, List<(P2 p, float r)>> _solids = new Dictionary<long, List<(P2, float)>>();
        private readonly Dictionary<long, List<(P2 p, float r)>> _crowns = new Dictionary<long, List<(P2, float)>>();
        private const float SolidCell = 6f;
        /// <summary>How far behind the hero the camera follows, and a little more.</summary>
        private const float CameraRoom = 6f;
        /// <summary>Height of the lens of who looks down on a fight.</summary>
        private const float CameraTop = 5f;
        private const float CrownCell = 8f;

        public IReadOnlyList<ScatterLayer> Layers => _layers;

        public Scatterer(RegionTerrain terrain, HeightField field, ScatterLayer[] layers, List<Reserve> reserved)
        {
            _terrain = terrain;
            _field = field;
            _layers = layers;
            _reserved = reserved ?? new List<Reserve>();
            _way = JungleWay.Of(terrain);
        }

        /// <summary>Every instance of every layer, in a fixed order.</summary>
        /// <summary>Ground the region keeps open: the entrance and around its landmarks.</summary>
        public static List<Reserve> ReservesOf(RegionData data)
        {
            var reserved = new List<Reserve> { new Reserve { Center = new P2(data.spawn.u, data.spawn.v), Radius = 16f } };
            foreach (var poi in data.pois)
            {
                var radius = poi.kind == "arvore_ancia" ? 36f : poi.kind == "mirante" ? 9f : poi.kind == "clareira" ? 10f : 0f;
                if (radius > 0f) reserved.Add(new Reserve { Center = new P2(poi.u, poi.v), Radius = radius });
            }

            // Nothing big stands between a waterfall and whoever arrives at its pool.
            foreach (var stream in data.streams)
                for (var i = 0; i + 1 < stream.points.Length; i++)
                {
                    var at = stream.points[i];
                    if (at.fall <= 0f) continue;
                    var lip = new P2(at.u, at.v);
                    var down = (new P2(stream.points[i + 1].u, stream.points[i + 1].v) - lip).Normalized;
                    reserved.Add(new Reserve { Center = lip + down * 1.6f, Radius = at.width * 0.5f, Bare = true });
                    foreach (var d in new[] { 2.5f, 8f })
                        reserved.Add(new Reserve { Center = lip + down * d, Radius = at.width * 0.5f + 0.5f });
                }

            foreach (var camp in GoblinCampSites.Of(data.id))
                reserved.Add(new Reserve { Center = new P2(camp.U, camp.V), Radius = CampSite.Clearing });
            // Nothing blocks the only way into a camp.
            foreach (var camp in GoblinCampSites.Of(data.id))
                for (var z = camp.Ground.Inner; z < camp.Ground.GateEnd + 9f; z += 4f)
                    reserved.Add(new Reserve { Center = camp.Ground.At(0f, z), Radius = camp.Ground.GateHalf + 1.5f });
            foreach (var troop in BugioSites.Of(data.id))
                reserved.Add(new Reserve { Center = new P2(troop.U, troop.V), Radius = BugioTroopSite.Clearing });
            foreach (var site in ValleySites.Of(data.id))
                reserved.Add(new Reserve { Center = new P2(site.U, site.V), Radius = site.Clearing });
            if (data.id == "vale_inicial")
                reserved.Add(new Reserve { Center = new P2(MapinguariFight.HomeU, MapinguariFight.HomeV), Radius = MapinguariFight.Clearing });
            foreach (var building in BuildingSites.Of(data.id))
            {
                reserved.Add(new Reserve { Center = new P2(building.U, building.V), Radius = building.Clearing });
                // Not a flower comes through the floor.
                var half = 0.5f * Math.Min(building.Width, building.Depth);
                foreach (var side in new[] { -1f, 0f, 1f })
                    reserved.Add(new Reserve
                    {
                        Center = building.At(side * Math.Max(0f, building.Width * 0.5f - half), side * Math.Max(0f, building.Depth * 0.5f - half)),
                        // Out to the corners of the walls.
                        Radius = half * 1.45f, Bare = true
                    });
            }

            // Under the closed woods of the south the ferns are as tall as a goblin: where creatures live the floor is trodden,
            // in a blot of a few circles.
            if (data.id == RegionIds.South)
            {
                void Tread(float u, float v, float radius)
                {
                    reserved.Add(new Reserve { Center = new P2(u, v), Radius = radius, Bare = true });
                    for (var k = 0; k < 4; k++)
                    {
                        float a = u + k * 1.7f, r = radius * (0.55f + 0.12f * k);
                        reserved.Add(new Reserve { Center = new P2(u + (float)Math.Sin(a) * r, v + (float)Math.Cos(a) * r), Radius = radius * 0.62f, Bare = true });
                    }
                }

                foreach (var camp in GoblinCampSites.Of(data.id)) Tread(camp.U, camp.V, 6.4f);
                foreach (var troop in BugioSites.Of(data.id)) Tread(troop.U, troop.V, 3.4f);
            }

            // Around a camp the camera swings behind the hero, and nothing holds it out of the leaves.
            foreach (var camp in GoblinCampSites.Of(data.id))
                reserved.Add(new Reserve { Center = new P2(camp.U, camp.V), Radius = CampSite.Clearing + CameraRoom, Sky = true });
            foreach (var site in ValleySites.Of(data.id))
                if (site.Kind == ValleySiteKind.Encampment || site.Kind == ValleySiteKind.TravellersRest || site.Kind == ValleySiteKind.DroverCamp || site.Kind == ValleySiteKind.Corral ||
                    site.Kind == ValleySiteKind.GorgeRest || site.Kind == ValleySiteKind.FishingRanch || site.Kind == ValleySiteKind.GathererCamp)
                    reserved.Add(new Reserve { Center = new P2(site.U, site.V), Radius = site.Clearing + CameraRoom, Sky = true });

            if (data.id == RegionIds.South)
            {
                // The fallen side of the hill of shells is seen from the trail; at the mouth of the gorge no root reaches the wheel marks.
                reserved.Add(new Reserve { Center = new P2(SouthSites.MoundU - 12f, SouthSites.MoundV), Radius = 10f, Sky = true });
                reserved.Add(new Reserve { Center = new P2(470f, 1492f), Radius = 7.5f, Sky = true });
                // An open stretch of the eastern beach, and the clear water in front of it.
                reserved.Add(new Reserve { Center = SouthSites.OpenBeach, Radius = 26f, Bare = true });
                for (var k = 0; k <= 10; k++) reserved.Add(new Reserve { Center = SouthSites.LaneFrom + (SouthSites.LaneTo - SouthSites.LaneFrom) * (k / 10f), Radius = 8f, Bare = true });
            }

            if (data.id == "vale_inicial")
            {
                reserved.Add(new Reserve { Center = new P2(RuinSites.U, RuinSites.V), Radius = RuinSites.Clearing });
                reserved.Add(new Reserve { Center = new P2(354f, 212f), Radius = 14f });
                reserved.Add(new Reserve { Center = new P2(LapaSite.MouthU, LapaSite.MouthV - 5f), Radius = 12f });
                reserved.Add(new Reserve { Center = new P2(LapaSite.WellU, LapaSite.WellV), Radius = 9f, Bare = true });
                foreach (var (u, v, radius) in Encampment.Bare) reserved.Add(new Reserve { Center = new P2(u, v), Radius = radius, Bare = true });
                foreach (var (x, z, radius) in Corral.Bare) reserved.Add(new Reserve { Center = new P2(Corral.U + x, Corral.V + z), Radius = radius, Bare = true });
            }

            return reserved;
        }

        /// <summary>
        /// Solid layers go one after the other, because each keeps off what the ones before it have set. A loose layer (no
        /// radius) neither asks nor takes room: those run beside them. The list keeps the order of the layers either way.
        /// </summary>
        public List<ScatterInstance> Run()
        {
            var sets = new List<ScatterInstance>[_layers.Length];
            var loose = new List<int>();
            for (var l = 0; l < _layers.Length; l++)
            {
                sets[l] = new List<ScatterInstance>();
                if (!_layers[l].Grouped && _layers[l].Radius <= 0f) loose.Add(l);
            }

            var beside = Task.Run(() => Parallel.ForEach(loose, l => Place(sets[l], l)));
            for (var l = 0; l < _layers.Length; l++)
            {
                if (_layers[l].Grouped) PlaceGroups(sets[l], l, RegionMath.HashString(_layers[l].Id));
                else if (_layers[l].Radius > 0f) Place(sets[l], l);
            }

            beside.GetAwaiter().GetResult();
            var result = new List<ScatterInstance>();
            foreach (var set in sets) result.AddRange(set);
            return result;
        }

        private void Place(List<ScatterInstance> result, int l)
        {
            var data = _field.Data;
            var layer = _layers[l];
            var salt = RegionMath.HashString(layer.Id);
            var cellsU = (int)Math.Ceiling(data.sizeU / layer.Spacing);
            var cellsV = (int)Math.Ceiling(data.sizeV / layer.Spacing);
            for (var cv = 0; cv < cellsV; cv++)
            for (var cu = 0; cu < cellsU; cu++)
            {
                var r0 = RegionMath.Hash01(data.seed, salt, cu, cv);
                var r1 = RegionMath.Hash01(data.seed, salt + 1, cu, cv);
                var u = (layer.Free ? cu + r0 : cu + 0.1f + r0 * 0.8f) * layer.Spacing;
                var v = (layer.Free ? cv + r1 : cv + 0.1f + r1 * 0.8f) * layer.Spacing;
                // Keep solids off the outermost meters: a future neighbor owns the other side of the seam.
                if (u < 1f || v < 1f || u > data.sizeU - 1f || v > data.sizeV - 1f) continue;
                if (layer.Radius > 0f && (u < 2.5f || v < 2.5f || u > data.sizeU - 2.5f || v > data.sizeV - 2.5f)) continue;

                ref var s = ref _field.Nearest(u, v);
                if (!layer.AllowInWater && s.Water != WaterKind.None) continue;
                var ny = _field.NormalY(u, v);
                if (ny < layer.MinNormalY) continue;
                // Paths stay clear of the whole footprint of solid objects, not just their centers.
                var scale = RegionMath.Lerp(layer.MinScale, layer.MaxScale, RegionMath.Hash01(data.seed, salt + 3, cu, cv));
                var footprint = layer.Radius * scale;
                if (s.PathDistance < PathHalfWidth(s.PathKind) + layer.PathClearance + footprint) continue;
                if (NearBridge(u, v, (layer.Radius > 0f ? 6f : 2.5f) + footprint)) continue;
                if (_terrain.Ranges.Count > 0 && (ScatterCatalog.IsStone(layer.Id) ? Hangs(u, v, Math.Max(footprint * 1.4f, 1.5f), 0.5f) : s.Barrier > 0f && layer.Radius > 0f && Hangs(u, v, Math.Max(footprint, 1.5f), 0.9f))) continue;
                if (_way != null && (_way.Closed(new P2(u, v), footprint, scale * Math.Max(layer.Sprawl, layer.LeavesFrom * scale < CameraTop ? layer.LowLeaves : 0f)) || _way.Weighed(new P2(u, v), layer, scale))) continue;

                var density = layer.Density(s, ny);
                if (density <= 0f) continue;
                if (layer.Patch > 0f) density *= Stand(layer, salt, u, v);
                if (RegionMath.Hash01(data.seed, salt + 2, cu, cv) >= density) continue;

                var p = new P2(u, v);
                if (Bare(p)) continue;
                var room = layer.Crown * scale;
                if (layer.Radius > 0f)
                {
                    if (Reserved(p, footprint) || !FreeOfSolids(p, footprint)) continue;
                    if (room > 0f && !FreeOfCrowns(p, room)) continue;
                    AddSolid(p, footprint);
                    if (room > 0f) AddCrown(p, room);
                    if (layer.Id == ScatterCatalog.Log && data.lake != null && data.lake.sea)
                    {
                        // The rain forest is thick with fallen logs, longer than the room they ask for: both ends count too.
                        var lies = RegionMath.Hash01(data.seed, salt + 5, cu, cv) * 6.2832f;
                        var end = new P2((float)Math.Cos(lies), -(float)Math.Sin(lies)) * (2.2f * scale);
                        AddSolid(p + end, 0.8f * scale);
                        AddSolid(p - end, 0.8f * scale);
                    }
                }

                // Asked last, once its room is taken: the tree is gone and every other one stays where it was.
                if (layer.LowLeaves > 0f && layer.LeavesFrom * scale < CameraTop && OverACamp(p, layer.LowLeaves * scale)) continue;

                var variant = (int)(RegionMath.Hash01(data.seed, salt + 4, cu, cv) * layer.Variants) % layer.Variants;
                if (layer.PickVariant != null) variant = layer.PickVariant(s, variant);
                result.Add(new ScatterInstance
                {
                    Layer = l,
                    Variant = variant,
                    U = u,
                    V = v,
                    H = _field.Height(u, v),
                    Yaw = RegionMath.Hash01(data.seed, salt + 5, cu, cv) * 360f,
                    Scale = scale,
                    Tilt = (RegionMath.Hash01(data.seed, salt + 6, cu, cv) * 2f - 1f) * layer.MaxTilt,
                    Sink = RegionMath.Lerp(layer.SinkMin, layer.SinkMax, RegionMath.Hash01(data.seed, salt + 7, cu, cv)) * scale,
                    CellU = cu,
                    CellV = cv
                });
            }
        }

        private void PlaceGroups(List<ScatterInstance> result, int l, int salt)
        {
            var data = _field.Data;
            var layer = _layers[l];
            var shy = StoneGroups.Shy(_terrain);
            var leaders = new List<(P2 at, int stone)>();
            var cellsU = (int)Math.Ceiling(data.sizeU / layer.Spacing);
            var cellsV = (int)Math.Ceiling(data.sizeV / layer.Spacing);
            for (var cv = 0; cv < cellsV; cv++)
            for (var cu = 0; cu < cellsU; cu++)
            {
                var k = salt + 10;
                float Roll() => RegionMath.Hash01(data.seed, k++, cu, cv);
                var middle = new P2((cu + Roll()) * layer.Spacing, (cv + Roll()) * layer.Spacing);
                if (middle.u < 6f || middle.v < 6f || middle.u > data.sizeU - 6f || middle.v > data.sizeV - 6f) continue;
                ref var s = ref _field.Nearest(middle.u, middle.v);
                if (Math.Max(s.OrangeOrchard, s.PearOrchard) > 0.1f || s.Clearing > 0.3f) continue;
                var recipe = StoneGroups.For(s);
                if (Roll() >= recipe.Chance) continue;

                var count = 0;
                var first = (int)(Roll() * recipe.Heads.Length);
                var size = RegionMath.Lerp(0.88f, recipe.Largest, Roll());
                var group = new List<(P2 at, float reach)>();
                var head = -1;
                var headYaw = Roll() * 360f;
                // A smaller leader fits where the first choice does not.
                for (var t = 0; t < recipe.Heads.Length && head < 0; t++)
                {
                    var stone = recipe.Heads[(first + t) % recipe.Heads.Length];
                    var seen = false;
                    foreach (var other in leaders) seen |= other.stone == stone && P2.Distance(other.at, middle) < StoneGroups.Again;
                    if (seen || !SetStone(result, l, stone, middle, size, headYaw, cu, cv, count, shy, group)) continue;
                    head = stone;
                    count++;
                }

                if (head < 0) continue;
                leaders.Add((middle, head));
                var reach = StoneGroups.Stones[head].Reach * size;
                // Fallen pieces gather on one side: downhill, or wherever the leader leans.
                var du = _field.Height(middle.u + 2f, middle.v) - _field.Height(middle.u - 2f, middle.v);
                var dv = _field.Height(middle.u, middle.v + 2f) - _field.Height(middle.u, middle.v - 2f);
                var side = du * du + dv * dv > 0.16f ? (float)Math.Atan2(-dv, -du) : Roll() * 6.2832f;
                var mates = 1 + (int)(Roll() * (reach > 2.2f ? 3f : 1.6f));
                var chips = 2 + (int)(Roll() * (reach > 2.2f ? 5f : 3f));
                for (var m = 0; m < mates + chips; m++)
                {
                    var chip = m >= mates;
                    var from = chip ? recipe.Chips : recipe.Mates;
                    var stone = from[(int)(Roll() * from.Length) % from.Length];
                    var scale = RegionMath.Lerp(0.75f, 1.2f, Roll());
                    var own = StoneGroups.Stones[stone].Reach * scale;
                    var wide = (Roll() + Roll() - 1f) * (chip ? 2.9f : 1.9f);
                    var away = chip ? reach + own * 0.6f + Roll() * Roll() * (2f + reach) : reach * 0.88f + own * (0.7f + 0.5f * Roll());
                    var turn = Roll() * 360f;
                    var at = new P2(middle.u + (float)Math.Cos(side + wide) * away, middle.v + (float)Math.Sin(side + wide) * away);
                    if (SetStone(result, l, stone, at, scale, turn, cu, cv, count, shy, group)) count++;
                }

                foreach (var (at, room) in group) AddSolid(at, room * 0.85f);
            }
        }

        private bool SetStone(List<ScatterInstance> result, int l, int stone, P2 p, float scale, float yaw, int cu, int cv, int order,
            List<(P2 at, float room)> shy, List<(P2 at, float reach)> group)
        {
            var layer = _layers[l];
            var shape = StoneGroups.Stones[stone];
            var reach = shape.Reach * scale;
            if (p.u < reach + 1f || p.v < reach + 1f || p.u > _field.Data.sizeU - reach - 1f || p.v > _field.Data.sizeV - reach - 1f) return false;
            ref var s = ref _field.Nearest(p.u, p.v);
            if (s.Water != WaterKind.None || Math.Min(s.LakeDistance, s.StreamDistance) < reach * 0.6f || s.Falls > 0.3f || Math.Max(s.OrangeOrchard, s.PearOrchard) > 0.1f) return false;
            if (_field.NormalY(p.u, p.v) < layer.MinNormalY) return false;
            if (s.PathDistance < PathHalfWidth(s.PathKind) + layer.PathClearance + reach) return false;
            if (_way != null && _way.Closed(p, reach, 0f)) return false;
            if (NearBridge(p.u, p.v, 6f + reach) || Bare(p) || Reserved(p, reach) || !FreeOfSolids(p, reach)) return false;
            foreach (var (at, room) in shy) if (P2.Distance(p, at) < room + reach) return false;
            // Inside a group the stones lean on each other, but none swallows another.
            foreach (var (at, room) in group) if (P2.Distance(p, at) < Math.Max(room, reach) * 0.8f + Math.Min(room, reach) * 0.3f) return false;

            // Down to where the ground falls lowest under its edge: no side is left hanging.
            var h = _field.Height(p.u, p.v);
            var along = (_field.Height(p.u + reach, p.v) - _field.Height(p.u - reach, p.v)) / (2f * reach);
            var across = (_field.Height(p.u, p.v + reach) - _field.Height(p.u, p.v - reach)) / (2f * reach);
            var sink = 0f;
            for (var i = 0; i < 12; i++)
            {
                var a = i * 0.5236f;
                float du = (float)Math.Cos(a) * reach * 0.85f, dv = (float)Math.Sin(a) * reach * 0.85f;
                sink = Math.Max(sink, h + shape.Follow * (along * du + across * dv) - _field.Height(p.u + du, p.v + dv));
            }

            sink += shape.Height * scale * 0.07f;
            if (sink > shape.Height * scale * 0.5f) return false;
            group.Add((p, reach));
            result.Add(new ScatterInstance { Layer = l, Variant = stone, U = p.u, V = p.v, H = h, Yaw = yaw, Scale = scale, Sink = sink, CellU = cu * 16 + order, CellV = cv });
            return true;
        }

        /// <summary>Stable id of an instance: region, layer and grid cell. Survives any change to other layers or regions.</summary>
        public string IdOf(ScatterInstance i) => $"{_field.Data.id}/{_layers[i.Layer].Id}/{i.CellU}_{i.CellV}";

        public static float PathHalfWidth(PathKind kind)
        {
            switch (kind)
            {
                case PathKind.Main: return 2.2f;
                case PathKind.Secondary: return 1.4f;
                case PathKind.Access: return 1.1f;
                default: return 0f;
            }
        }

        /// <summary>On the wall of a range: half of it would stick out into the air. Shelves and crowns still carry stones and trees.
        /// A stone is wider than the room it asks for and has no roots: it wants flatter ground (<paramref name="fall"/>, metres per metre).</summary>
        private bool Hangs(float u, float v, float reach, float fall)
        {
            var h = _field.Height(u, v);
            for (var i = 0; i < 8; i++)
            {
                var a = i * 0.7854f;
                if (h - _field.Height(u + (float)Math.Cos(a) * reach, v + (float)Math.Sin(a) * reach) > reach * fall) return true;
            }

            return false;
        }

        private bool NearBridge(float u, float v, float clearance)
        {
            var p = new P2(u, v);
            foreach (var b in _terrain.Bridges)
                if (RegionMath.SegmentDistance(p, b.A, b.B, out _) < b.Data.width * 0.5f + clearance)
                    return true;
            return false;
        }

        private bool Bare(P2 p)
        {
            foreach (var r in _reserved)
                if (r.Bare && P2.Distance(p, r.Center) < r.Radius)
                    return true;
            return false;
        }

        private bool Reserved(P2 p, float radius)
        {
            foreach (var r in _reserved)
                if (!r.Sky && P2.Distance(p, r.Center) < r.Radius + radius)
                    return true;
            return false;
        }

        private bool OverACamp(P2 p, float leaves)
        {
            foreach (var r in _reserved)
                if (r.Sky && P2.Distance(p, r.Center) < r.Radius + leaves)
                    return true;
            return false;
        }

        private bool FreeOfSolids(P2 p, float radius)
        {
            var cx = (int)Math.Floor(p.u / SolidCell);
            var cz = (int)Math.Floor(p.v / SolidCell);
            for (var z = cz - 2; z <= cz + 2; z++)
            for (var x = cx - 2; x <= cx + 2; x++)
            {
                if (!_solids.TryGetValue(Key(x, z), out var list)) continue;
                foreach (var (q, r) in list)
                    if (P2.Distance(p, q) < r + radius)
                        return false;
            }

            return true;
        }

        private void AddSolid(P2 p, float radius)
        {
            var key = Key((int)Math.Floor(p.u / SolidCell), (int)Math.Floor(p.v / SolidCell));
            if (!_solids.TryGetValue(key, out var list)) _solids[key] = list = new List<(P2, float)>();
            list.Add((p, radius));
        }

        /// <summary>How well a species does at a spot: 1 inside its own stands, Stray outside, soft between.</summary>
        private float Stand(ScatterLayer layer, int salt, float u, float v)
        {
            var k = RegionMath.Fbm(u / layer.Patch, v / layer.Patch, _field.Data.seed + salt * 31 + 977, 2) * 0.5f + 0.5f;
            var edge = 0.5f + (0.5f - layer.Share) * 0.62f;
            return RegionMath.Lerp(layer.Stray, 1f, RegionMath.SmoothStep(edge - 0.07f, edge + 0.07f, k));
        }

        private bool FreeOfCrowns(P2 p, float room)
        {
            var cx = (int)Math.Floor(p.u / CrownCell);
            var cz = (int)Math.Floor(p.v / CrownCell);
            for (var z = cz - 2; z <= cz + 2; z++)
            for (var x = cx - 2; x <= cx + 2; x++)
            {
                if (!_crowns.TryGetValue(Key(x, z), out var list)) continue;
                foreach (var (q, r) in list)
                    if (P2.Distance(p, q) < r + room)
                        return false;
            }

            return true;
        }

        private void AddCrown(P2 p, float room)
        {
            var key = Key((int)Math.Floor(p.u / CrownCell), (int)Math.Floor(p.v / CrownCell));
            if (!_crowns.TryGetValue(key, out var list)) _crowns[key] = list = new List<(P2, float)>();
            list.Add((p, room));
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    }
}
