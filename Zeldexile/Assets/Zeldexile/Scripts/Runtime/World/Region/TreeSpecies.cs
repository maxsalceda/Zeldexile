using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// What the world needs to know to plant each tree of the scatter (ScatterCatalog.Trees): how many models it has,
    /// how thick and tall the trunk is to walk around, how far the plant reaches (for culling), the shade it leaves on
    /// the ground and the painting of its leaves. The meshes themselves are built by StylizedTree from the model name.
    /// </summary>
    public sealed class TreeSpecies
    {
        public string Layer;
        public int Variants = 1;
        /// <summary>Radius of the trunk collider for each variant, at scale 1.</summary>
        public float[] Trunk;
        /// <summary>Height of the trunk collider: the crown stays open to the camera and to gliding.</summary>
        public float Stem = 3f;
        /// <summary>Contact shade on the ground: reach (m) and strength.</summary>
        public float Shade = 1.8f, ShadeStrength = 0.45f;
        /// <summary>Leaf texture of its own (Resources path), or null for the common one.</summary>
        public string Leaves;
        /// <summary>What lies under it: 0 nothing, 1 the litter of the forest, 2 that of an orchard.</summary>
        public int Floor;
        /// <summary>Roots showing around the foot.</summary>
        public bool Roots = true;
        /// <summary>Petals a tree of scale 1 lets go of now and then, each once or twice a minute (BlossomPetals); 0 for a tree that sheds none.</summary>
        public int Petals;
        /// <summary>What it lets go of are leaves, not petals, and only some of the trees do.</summary>
        public bool DryLeaf;
        /// <summary>The two colours its petals (or leaves) go between, taken from the crown.</summary>
        public Color PetalLight, PetalDeep;

        private const string Blossoms = "Textures/copas_b", Fronds = "Textures/palmas", Modelled = ModelledTree.Leaves;

        public static readonly TreeSpecies[] All =
        {
            new TreeSpecies { Layer = ScatterCatalog.BroadTree, Variants = 3, Trunk = new[] { 0.25f, 0.45f, 0.47f }, Stem = 5f, Leaves = Modelled, Shade = 2.8f, ShadeStrength = 0.5f, Floor = 1,
                Petals = 6, DryLeaf = true, PetalLight = new Color(0.80f, 0.74f, 0.26f), PetalDeep = new Color(0.62f, 0.66f, 0.22f) },
            new TreeSpecies { Layer = ScatterCatalog.Cypress, Variants = 2, Trunk = new[] { 0.2f }, Stem = 2.6f },
            new TreeSpecies { Layer = ScatterCatalog.OrangeTree, Variants = 4, Trunk = new[] { 0.14f, 0.21f, 0.23f, 0.2f }, Stem = 2.6f, Floor = 2,
                Petals = 2, DryLeaf = true, PetalLight = new Color(0.74f, 0.76f, 0.26f), PetalDeep = new Color(0.56f, 0.66f, 0.22f) },
            new TreeSpecies { Layer = ScatterCatalog.PearTree, Variants = 4, Trunk = new[] { 0.14f, 0.21f, 0.23f, 0.2f }, Stem = 2.6f, Floor = 2,
                Petals = 2, DryLeaf = true, PetalLight = new Color(0.86f, 0.72f, 0.28f), PetalDeep = new Color(0.66f, 0.66f, 0.22f) },
            new TreeSpecies { Layer = ScatterCatalog.FigTree, Trunk = new[] { 0.95f }, Stem = 5f, Leaves = Modelled, Shade = 4.6f, ShadeStrength = 0.55f, Floor = 1,
                Petals = 6, DryLeaf = true, PetalLight = new Color(0.78f, 0.70f, 0.26f), PetalDeep = new Color(0.60f, 0.62f, 0.22f) },
            new TreeSpecies { Layer = ScatterCatalog.Jequitiba, Variants = 2, Trunk = new[] { 0.7f, 0.8f }, Stem = 9f, Leaves = Modelled, Shade = 3.2f, ShadeStrength = 0.5f, Floor = 1,
                Petals = 5, DryLeaf = true, PetalLight = new Color(0.84f, 0.58f, 0.24f), PetalDeep = new Color(0.72f, 0.60f, 0.22f) },
            new TreeSpecies { Layer = ScatterCatalog.MangoTree, Variants = 2, Trunk = new[] { 0.26f, 0.74f }, Stem = 4f, Leaves = Modelled, Shade = 3.6f, ShadeStrength = 0.55f, Floor = 1,
                Petals = 6, DryLeaf = true, PetalLight = new Color(0.72f, 0.60f, 0.24f), PetalDeep = new Color(0.56f, 0.56f, 0.20f) },
            new TreeSpecies { Layer = ScatterCatalog.Araucaria, Variants = 2, Trunk = new[] { 0.3f, 0.38f }, Stem = 6f, Shade = 1.6f, ShadeStrength = 0.4f, Leaves = "Textures/araucaria" },
            new TreeSpecies { Layer = ScatterCatalog.PinkIpe, Variants = 2, Trunk = new[] { 0.58f, 0.95f }, Stem = 3.5f, Shade = 2.6f, Leaves = Modelled,
                Petals = 5, PetalLight = new Color(1.00f, 0.80f, 0.90f), PetalDeep = new Color(0.96f, 0.52f, 0.72f) },
            new TreeSpecies { Layer = ScatterCatalog.YellowIpe, Variants = 2, Trunk = new[] { 0.36f, 0.21f }, Stem = 4f, Shade = 1.9f, ShadeStrength = 0.4f, Leaves = Modelled,
                Petals = 4, PetalLight = new Color(1.00f, 0.92f, 0.40f), PetalDeep = new Color(0.98f, 0.74f, 0.10f) },
            new TreeSpecies { Layer = ScatterCatalog.Jacaranda, Variants = 2, Trunk = new[] { 0.42f, 0.45f }, Stem = 4f, Shade = 2.6f, Leaves = Modelled,
                Petals = 4, PetalLight = new Color(0.80f, 0.72f, 1.00f), PetalDeep = new Color(0.58f, 0.47f, 0.92f) },
            new TreeSpecies { Layer = ScatterCatalog.Flamboyant, Variants = 2, Trunk = new[] { 0.26f, 0.42f }, Stem = 3.2f, Shade = 3.4f, ShadeStrength = 0.5f, Leaves = Modelled,
                Petals = 4, PetalLight = new Color(1.00f, 0.50f, 0.16f), PetalDeep = new Color(0.94f, 0.22f, 0.08f) },
            // Not of the scatter: one alone, by the Ponte da Saída (HiddenOutfit).
            new TreeSpecies { Layer = "corticeira", Trunk = new[] { 0.25f }, Stem = 2.1f, Shade = 2f, Leaves = Blossoms,
                Petals = 5, PetalLight = new Color(0.96f, 0.26f, 0.22f), PetalDeep = new Color(0.72f, 0.06f, 0.10f) },
            new TreeSpecies { Layer = ScatterCatalog.Willow, Variants = 2, Trunk = new[] { 0.36f, 0.44f }, Stem = 3.2f, Shade = 3f, ShadeStrength = 0.5f, Leaves = Blossoms,
                Petals = 3, DryLeaf = true, PetalLight = new Color(0.82f, 0.84f, 0.36f), PetalDeep = new Color(0.64f, 0.72f, 0.28f) },
            new TreeSpecies { Layer = ScatterCatalog.CashewTree, Variants = 2, Trunk = new[] { 0.9f, 0.68f }, Stem = 1.8f, Leaves = Modelled, Shade = 2.6f, ShadeStrength = 0.5f,
                Petals = 3, DryLeaf = true, PetalLight = new Color(0.84f, 0.56f, 0.24f), PetalDeep = new Color(0.68f, 0.58f, 0.22f) },
            new TreeSpecies { Layer = ScatterCatalog.CoconutPalm, Variants = 3, Trunk = new[] { 0.24f, 0.26f, 0.28f }, Stem = 5f, Shade = 1.2f, ShadeStrength = 0.3f, Leaves = Fronds, Roots = false },
            new TreeSpecies { Layer = ScatterCatalog.Buriti, Variants = 2, Trunk = new[] { 0.27f, 0.31f }, Stem = 6f, Shade = 1.3f, ShadeStrength = 0.3f, Leaves = Fronds, Roots = false },
            new TreeSpecies { Layer = ScatterCatalog.Embauba, Variants = 2, Trunk = new[] { 0.15f, 0.18f }, Stem = 5f, Shade = 1.2f, ShadeStrength = 0.3f, Leaves = Blossoms },
            new TreeSpecies { Layer = ScatterCatalog.Quaresmeira, Trunk = new[] { 0.28f }, Stem = 2.4f, Shade = 1.6f, ShadeStrength = 0.4f, Leaves = Modelled,
                Petals = 3, PetalLight = new Color(0.84f, 0.52f, 0.95f), PetalDeep = new Color(0.62f, 0.22f, 0.76f) },
            new TreeSpecies { Layer = ScatterCatalog.Jabuticaba, Trunk = new[] { 0.2f }, Stem = 1.8f, Shade = 1.7f },
            new TreeSpecies { Layer = ScatterCatalog.Jucara, Variants = 2, Trunk = new[] { 0.1f, 0.11f }, Stem = 6f, Shade = 0.8f, ShadeStrength = 0.25f, Leaves = Fronds, Roots = false },
            new TreeSpecies { Layer = ScatterCatalog.BananaPlant, Variants = 2, Trunk = new[] { 0.42f, 0.5f }, Stem = 1.8f, Shade = 1.4f, ShadeStrength = 0.4f, Leaves = Fronds, Roots = false },
            new TreeSpecies { Layer = ScatterCatalog.TreeFern, Variants = 2, Trunk = new[] { 0.15f }, Stem = 1.6f, Shade = 1.3f, ShadeStrength = 0.35f, Leaves = Fronds, Roots = false },
            new TreeSpecies { Layer = ScatterCatalog.Bamboo, Variants = 2, Trunk = new[] { 0.85f, 0.95f }, Stem = 4f, Shade = 1.6f, Leaves = Fronds, Roots = false },
            new TreeSpecies { Layer = ScatterCatalog.DeadTree, Variants = 2, Trunk = new[] { 0.44f, 0.2f }, Stem = 3.5f, Leaves = Modelled, Shade = 1f, ShadeStrength = 0.3f },
            new TreeSpecies { Layer = ScatterCatalog.SilkFloss, Variants = 2, Trunk = new[] { 0.65f, 0.65f }, Stem = 5f, Shade = 3.2f, ShadeStrength = 0.45f, Leaves = Modelled,
                Petals = 5, PetalLight = new Color(1.00f, 0.85f, 0.90f), PetalDeep = new Color(0.97f, 0.62f, 0.75f) },
            new TreeSpecies { Layer = ScatterCatalog.Sapucaia, Trunk = new[] { 0.22f }, Stem = 5f, Shade = 2.4f, ShadeStrength = 0.45f, Floor = 1, Leaves = Modelled,
                Petals = 3, DryLeaf = true, PetalLight = new Color(0.90f, 0.62f, 0.40f), PetalDeep = new Color(0.72f, 0.46f, 0.26f) },
            new TreeSpecies { Layer = ScatterCatalog.Manaca, Trunk = new[] { 0.7f }, Stem = 1.8f, Shade = 2f, ShadeStrength = 0.4f, Leaves = Modelled,
                Petals = 3, PetalLight = new Color(1.00f, 0.90f, 0.96f), PetalDeep = new Color(0.72f, 0.42f, 0.86f) }
        };

        private static Dictionary<string, TreeSpecies> _byLayer;

        public static TreeSpecies Of(string layer)
        {
            if (_byLayer == null)
            {
                _byLayer = new Dictionary<string, TreeSpecies>();
                foreach (var s in All) _byLayer[s.Layer] = s;
            }

            return layer != null && _byLayer.TryGetValue(layer, out var found) ? found : null;
        }

        /// <summary>The species of a model name such as "ipe_rosa_1" or "ipe_rosa_1_lod"; null when it is not a tree of the scatter.</summary>
        public static TreeSpecies OfModel(string model)
        {
            foreach (var suffix in Suffixes)
                if (suffix.Length > 0 && model.EndsWith(suffix, System.StringComparison.Ordinal))
                {
                    model = model.Substring(0, model.Length - suffix.Length);
                    break;
                }

            var cut = model.LastIndexOf('_');
            return cut > 0 && int.TryParse(model.Substring(cut + 1), out _) ? Of(model.Substring(0, cut)) : null;
        }

        /// <summary>The versions of a model, from the closest to the horizon.</summary>
        public static readonly string[] Suffixes = { "_perto", "", "_meio", "_lod", "_longe" };

        /// <summary>Every tree model of the scatter, without the version suffix.</summary>
        public static IEnumerable<string> Models()
        {
            foreach (var s in All)
                for (var v = 0; v < s.Variants; v++)
                    yield return s.Layer + "_" + v;
        }

        public float TrunkOf(int variant) => Trunk[variant % Trunk.Length];
    }
}
