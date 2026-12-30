using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The rest of the valley's trees, named after trees of Brazil (Docs/Lore.md). Most are crowned trees like the
    /// first ones, each with its own bearing: the ipês and the jacarandá flower over a dark crooked trunk, the
    /// flamboyant is a flat red umbrella, the mango a heavy dome, the jequitibá stands above the forest, the fig
    /// spreads from buttresses, the embaúba holds a few hands of leaves on a pale pole, the cashew crawls, the
    /// jabuticaba fruits on its bark, the willow weeps and the dead tree is wood alone. The young araucaria is a
    /// candelabra, kin to the ancient one. Palms, banana, tree fern and bamboo are in StylizedTreePalm.
    /// Flowers and odd leaves come from "copas_b", fronds from "palmas" (Tools/Arvores/pintar_flora.py).
    /// </summary>
    public static partial class StylizedTree
    {
        private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

        private static Mesh Flora(string family, int variant, Level level, string name)
        {
            switch (family)
            {
                case "ipe_rosa": return Crowned(Ipe(variant, false), level, name);
                case "ipe_amarelo": return Crowned(Ipe(variant, true), level, name);
                case "jacaranda": return Crowned(Jacaranda(variant), level, name);
                case "flamboyant": return Crowned(Flamboyant(), level, name);
                case "corticeira": return Crowned(CoralTree(), level, name);
                case "mangueira": return Crowned(Mango(variant), level, name);
                case "jequitiba": return Crowned(Jequitiba(variant), level, name);
                case "figueira": return Crowned(Fig(), level, name);
                case "embauba": return Crowned(Embauba(variant), level, name);
                case "cajueiro": return Crowned(Cashew(variant), level, name);
                case "jabuticabeira": return Crowned(Jabuticaba(), level, name);
                case "quaresmeira": return Crowned(Quaresmeira(), level, name);
                case "chorao": return Crowned(Willow(variant), level, name);
                case "arvore_seca": return Crowned(Snag(variant), level, name);
                case "araucaria": return Candelabra(variant, level, name);
                case "coqueiro": return Coconut(variant, level, name);
                case "buriti": return Buriti(variant, level, name);
                case "jucara": return Jucara(variant, level, name);
                case "bananeira": return Banana(variant, level, name);
                case "samambaiacu": return TreeFern(variant, level, name);
                case "bambu": return Bamboo(variant, level, name);
                default: return null;
            }
        }

        // ---------------------------------------------------------------- flowering trees

        /// <summary>Ipê: in flower it drops every leaf. The pink one is wide over a dark crooked trunk; the yellow one slimmer and upright.</summary>
        private static CrownSpec Ipe(int variant, bool yellow)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = (yellow ? 3100 : 3000) + variant * 41,
                TrunkHeight = (yellow ? new[] { 3.6f, 4.4f } : new[] { 2.6f, 3.3f })[variant],
                TrunkRadius = (yellow ? new[] { 0.22f, 0.26f } : new[] { 0.30f, 0.36f })[variant],
                CrownRadius = (yellow ? new[] { 2.7f, 3.2f } : new[] { 3.9f, 4.7f })[variant],
                Squash = yellow ? 0.84f : new[] { 0.62f, 0.70f }[variant],
                Lean = yellow ? 0.35f : 0.75f, Crook = yellow ? 0.22f : 0.45f, Flare = 1.35f,
                Ring = (yellow ? 5 : 6) + variant, Tops = yellow ? 2 : 3, Hangs = yellow ? 1 : 2,
                Reach = yellow ? 0.56f : 0.64f, LobeSize = 0.41f, Core = 0.44f,
                TuftSize = yellow ? 1.05f : 1.3f, Tuft = new Vector2(1f, 0f),
                BloomShare = 4f, BloomTuft = Vector2.zero,
                BloomDark = yellow ? Rgb(0.70f, 0.42f, 0.05f) : Rgb(0.70f, 0.30f, 0.50f),
                BloomMid = yellow ? Rgb(0.98f, 0.74f, 0.10f) : Rgb(0.96f, 0.52f, 0.72f),
                BloomLight = yellow ? Rgb(1.00f, 0.92f, 0.40f) : Rgb(1.00f, 0.80f, 0.90f),
                Dark = Leaf("leafdark"), Mid = Leaf("leaf"), Light = Leaf("leaflight"),
                BarkLow = yellow ? Rgb(0.28f, 0.24f, 0.21f) : Rgb(0.15f, 0.10f, 0.10f),
                BarkHigh = yellow ? Rgb(0.50f, 0.45f, 0.38f) : Rgb(0.28f, 0.20f, 0.18f),
                Fruit = "petal", FruitCount = yellow ? 40 : 64, FruitSize = yellow ? 0.09f : 0.11f,
                Petal = yellow ? Rgb(1.00f, 0.90f, 0.34f) : Rgb(1.00f, 0.80f, 0.90f)
            };
        }

        /// <summary>Jacarandá: a wide airy crown of feathery leaves, most of it lilac.</summary>
        private static CrownSpec Jacaranda(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 3200 + variant * 43,
                TrunkHeight = new[] { 3.4f, 4.2f }[variant], TrunkRadius = new[] { 0.30f, 0.36f }[variant],
                CrownRadius = new[] { 4.2f, 5.0f }[variant], Squash = 0.62f, Lean = 0.4f, Crook = 0.3f, Flare = 1.4f,
                Ring = 7, Tops = 3, Hangs = 2, Reach = 0.66f, LobeSize = 0.38f, Core = 0.36f,
                TuftSize = 1.3f, Tuft = new Vector2(1f, 0f),
                BloomShare = 0.8f, BloomTuft = Vector2.zero,
                BloomDark = Rgb(0.34f, 0.24f, 0.62f), BloomMid = Rgb(0.58f, 0.47f, 0.92f), BloomLight = Rgb(0.80f, 0.72f, 1.00f),
                Dark = Leaf("leafdark", 0.9f, 0.95f, 0.9f), Mid = Leaf("leaf", 0.85f, 0.9f, 0.85f), Light = Leaf("leaflight", 0.76f, 0.84f, 0.85f),
                BarkLow = Rgb(0.26f, 0.21f, 0.19f), BarkHigh = Rgb(0.44f, 0.37f, 0.32f),
                Fruit = "petal", FruitCount = 44, FruitSize = 0.09f, Petal = Rgb(0.84f, 0.78f, 1.00f)
            };
        }

        /// <summary>Flamboyant: a low, very wide umbrella, red over fine green leaves, on a pale buttressed trunk; high enough to walk and look under.</summary>
        private static CrownSpec Flamboyant() => new CrownSpec
        {
            Seed = 3300, TrunkHeight = 3.7f, TrunkRadius = 0.42f, CrownRadius = 6.2f, Squash = 0.42f, Lean = 0.3f, Crook = 0.3f,
            Flare = 1.7f, Toes = 7, Ring = 8, Tops = 3, Hangs = 0, Reach = 0.70f, LobeSize = 0.36f, Core = 0.5f,
            TuftSize = 1.45f, Tuft = new Vector2(1f, 0f),
            BloomShare = 0.8f, BloomTuft = Vector2.zero,
            BloomDark = Rgb(0.60f, 0.09f, 0.05f), BloomMid = Rgb(0.94f, 0.22f, 0.08f), BloomLight = Rgb(1.00f, 0.50f, 0.16f),
            Dark = Leaf("leafdark", 0.85f, 0.9f, 0.85f), Mid = Leaf("leaf", 0.8f, 0.86f, 0.8f), Light = Leaf("leaflight", 0.72f, 0.82f, 0.8f),
            BarkLow = Rgb(0.40f, 0.35f, 0.30f), BarkHigh = Rgb(0.60f, 0.54f, 0.46f)
        };

        /// <summary>Corticeira (ceibo, mulungu-do-litoral): low and crooked, at home on river banks, its deep red flowers in claws among the
        /// leaves. Only one stands in the valley (HiddenOutfit).</summary>
        private static CrownSpec CoralTree() => new CrownSpec
        {
            Seed = 3451, TrunkHeight = 2.1f, TrunkRadius = 0.25f, CrownRadius = 2.7f, Squash = 0.72f, Lean = 0.7f, Crook = 0.55f, Flare = 1.5f,
            Ring = 6, Tops = 2, Hangs = 2, Reach = 0.60f, LobeSize = 0.42f, Core = 0.46f,
            TuftSize = 1.0f, Tuft = new Vector2(1f, 0f),
            BloomShare = 0.72f, BloomTuft = Vector2.zero,
            BloomDark = Rgb(0.42f, 0.02f, 0.07f), BloomMid = Rgb(0.78f, 0.07f, 0.11f), BloomLight = Rgb(0.96f, 0.26f, 0.22f),
            Dark = Leaf("leafdark", 0.9f, 0.95f, 0.9f), Mid = Leaf("leaf", 0.88f, 0.94f, 0.85f), Light = Leaf("leaflight", 0.84f, 0.92f, 0.8f),
            BarkLow = Rgb(0.27f, 0.20f, 0.16f), BarkHigh = Rgb(0.47f, 0.38f, 0.30f),
            Fruit = "petal", FruitCount = 34, FruitSize = 0.10f, Petal = Rgb(0.90f, 0.16f, 0.15f)
        };

        /// <summary>Quaresmeira: a small tree, purple over its leaves.</summary>
        private static CrownSpec Quaresmeira() => new CrownSpec
        {
            Seed = 3400, TrunkHeight = 2.2f, TrunkRadius = 0.17f, CrownRadius = 2.2f, Squash = 0.9f, Lean = 0.3f, Crook = 0.2f, Flare = 1.25f,
            Ring = 5, Tops = 2, Hangs = 1, Reach = 0.54f, LobeSize = 0.44f, Core = 0.5f,
            TuftSize = 0.9f, Tuft = new Vector2(1f, 0f),
            BloomShare = 0.66f, BloomTuft = Vector2.zero,
            BloomDark = Rgb(0.34f, 0.09f, 0.46f), BloomMid = Rgb(0.62f, 0.22f, 0.76f), BloomLight = Rgb(0.84f, 0.52f, 0.95f),
            Dark = Leaf("leafdark", 0.9f, 0.95f, 1f), Mid = Leaf("leaf", 0.82f, 0.9f, 0.95f), Light = Leaf("leaflight", 0.74f, 0.84f, 0.95f),
            Fruit = "petal", FruitCount = 30, FruitSize = 0.085f, Petal = Rgb(0.82f, 0.50f, 0.96f)
        };

        // ---------------------------------------------------------------- green trees

        /// <summary>Mango: a short thick trunk under a heavy, dark, closed dome that almost reaches the ground.</summary>
        private static CrownSpec Mango(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 3500 + variant * 47,
                TrunkHeight = new[] { 2.4f, 3.0f }[variant], TrunkRadius = new[] { 0.55f, 0.70f }[variant],
                CrownRadius = new[] { 5.6f, 6.8f }[variant], Squash = new[] { 0.90f, 0.82f }[variant], Lean = 0.2f, Flare = 1.7f,
                Ring = 7 + variant, Tops = 3, Hangs = 3, Reach = 0.52f, LobeSize = 0.50f, Core = 0.66f,
                TuftSize = 1.55f, Tuft = new Vector2(1f, 0f), LimbFrom = 0.38f, LimbTo = 0.62f,
                Dark = Leaf("leafdark", 0.80f, 0.85f, 0.85f), Mid = Leaf("leaf", 0.72f, 0.82f, 0.80f), Light = Leaf("leaflight", 0.80f, 0.90f, 0.75f),
                BarkLow = Rgb(0.22f, 0.17f, 0.14f), BarkHigh = Rgb(0.38f, 0.30f, 0.24f)
            };
        }

        /// <summary>Jequitibá: the giant of the old forest, a clean straight trunk carrying its crown above every other.</summary>
        private static CrownSpec Jequitiba(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 3600 + variant * 53,
                TrunkHeight = new[] { 11.5f, 14.0f }[variant], TrunkRadius = new[] { 0.80f, 0.95f }[variant],
                CrownRadius = new[] { 5.4f, 6.4f }[variant], Squash = new[] { 0.72f, 0.66f }[variant], Lean = 0.5f, Flare = 1.8f, Toes = 7,
                Ring = 7, Tops = 3, Hangs = 1, Reach = 0.62f, LobeSize = 0.42f, Core = 0.5f, TuftSize = 1.5f,
                Dark = Leaf("leafdark", 0.92f, 1f, 1.05f), Mid = Leaf("leaf", 0.92f, 1f, 1f), Light = Leaf("leaflight", 0.95f, 1f, 0.95f),
                BarkLow = Rgb(0.32f, 0.19f, 0.15f), BarkHigh = Rgb(0.52f, 0.34f, 0.25f)
            };
        }

        /// <summary>Fig: the widest tree of the valley, low limbs leaving a huge trunk of deep buttresses.</summary>
        private static CrownSpec Fig() => new CrownSpec
        {
            Seed = 3700, TrunkHeight = 4.2f, TrunkRadius = 1.30f, CrownRadius = 9.5f, Squash = 0.60f, Lean = 0.3f, Flare = 1.75f, Toes = 9,
            Ring = 9, Tops = 4, Hangs = 3, Reach = 0.62f, LobeSize = 0.40f, Core = 0.55f,
            TuftSize = 1.9f, Tuft = new Vector2(1f, 0f), LimbFrom = 0.36f, LimbTo = 0.62f,
            Dark = Leaf("leafdark", 0.85f, 0.92f, 0.90f), Mid = Leaf("leaf", 0.80f, 0.90f, 0.85f), Light = Leaf("leaflight", 0.85f, 0.94f, 0.82f),
            BarkLow = Rgb(0.36f, 0.33f, 0.30f), BarkHigh = Rgb(0.58f, 0.54f, 0.48f)
        };

        /// <summary>Embaúba: a pale ringed pole with a few arms, each holding large hand-shaped leaves, silver below.</summary>
        private static CrownSpec Embauba(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 3800 + variant * 59,
                TrunkHeight = new[] { 6.0f, 7.6f }[variant], TrunkRadius = new[] { 0.15f, 0.18f }[variant],
                CrownRadius = new[] { 2.4f, 2.9f }[variant], Squash = 0.72f, Lean = 0.5f, Crook = 0.2f, Flare = 1.1f,
                Ring = 4 + variant, Tops = 1, Hangs = 0, Reach = 0.80f, LobeSize = 0.34f, Core = 0.26f,
                TuftSize = 1.2f, Tuft = new Vector2(0f, 1f), Blobs = true,
                Dark = Rgb(0.18f, 0.36f, 0.24f), Mid = Rgb(0.38f, 0.58f, 0.36f), Light = Rgb(0.62f, 0.78f, 0.62f),
                BarkLow = Rgb(0.52f, 0.52f, 0.47f), BarkHigh = Rgb(0.78f, 0.78f, 0.71f)
            };
        }

        /// <summary>Cashew: low and sprawling, its crooked limbs leave the trunk near the ground; the skirt clears a walking hero's head.</summary>
        private static CrownSpec Cashew(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 3900 + variant * 61,
                TrunkHeight = new[] { 1.7f, 2.1f }[variant], TrunkRadius = new[] { 0.32f, 0.38f }[variant],
                CrownRadius = new[] { 3.6f, 4.3f }[variant], Squash = 0.55f, Lean = 1.0f, Crook = 0.4f, Flare = 1.3f,
                Ring = 6 + variant, Tops = 2, Hangs = 1, Reach = 0.66f, LobeSize = 0.42f, Core = 0.5f,
                TuftSize = 1.2f, Tuft = new Vector2(0f, 1f), LimbFrom = 0.30f, LimbTo = 0.60f,
                Dark = Leaf("leafdark", 1.0f, 1.0f, 0.9f), Mid = Leaf("leaf", 1.04f, 0.98f, 0.85f), Light = Leaf("leaflight", 0.98f, 0.95f, 0.85f),
                BarkLow = Rgb(0.30f, 0.24f, 0.20f), BarkHigh = Rgb(0.48f, 0.40f, 0.33f)
            };
        }

        /// <summary>Jabuticaba: small and round, with a smooth pale trunk covered in black fruit.</summary>
        private static CrownSpec Jabuticaba() => new CrownSpec
        {
            Seed = 4000, TrunkHeight = 1.5f, TrunkRadius = 0.20f, CrownRadius = 2.3f, Squash = 0.9f, Lean = 0.2f, Crook = 0.15f, Flare = 1.2f,
            Ring = 5, Tops = 2, Hangs = 1, Reach = 0.50f, LobeSize = 0.48f, Core = 0.62f,
            TuftSize = 0.7f, Tuft = new Vector2(1f, 0f), LimbFrom = 0.28f, LimbTo = 0.55f, Berries = 96,
            Dark = Leaf("leafdark", 0.85f, 0.9f, 0.95f), Mid = Leaf("leaf", 0.82f, 0.9f, 0.95f), Light = Leaf("leaflight", 0.88f, 0.94f, 0.95f),
            BarkLow = Rgb(0.46f, 0.38f, 0.31f), BarkHigh = Rgb(0.72f, 0.62f, 0.50f)
        };

        /// <summary>Willow of the water's edge: a dome whose long strands fall almost to the ground.</summary>
        private static CrownSpec Willow(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 4050 + variant * 67,
                TrunkHeight = new[] { 2.8f, 3.4f }[variant], TrunkRadius = new[] { 0.36f, 0.44f }[variant],
                CrownRadius = new[] { 3.8f, 4.6f }[variant], Squash = 0.8f, Lean = 0.5f, Crook = 0.3f, Flare = 1.5f,
                Ring = 7, Tops = 3, Hangs = 0, Reach = 0.60f, LobeSize = 0.40f, Core = 0.45f,
                TuftSize = 1.3f, Tuft = new Vector2(1f, 0f), Weep = 1.15f, WeepTuft = new Vector2(1f, 1f),
                Dark = Rgb(0.17f, 0.37f, 0.17f), Mid = Rgb(0.34f, 0.58f, 0.24f), Light = Rgb(0.52f, 0.74f, 0.36f),
                BarkLow = Rgb(0.24f, 0.20f, 0.17f), BarkHigh = Rgb(0.42f, 0.36f, 0.30f)
            };
        }

        /// <summary>A dead tree: grey wood, crooked, every limb bare.</summary>
        private static CrownSpec Snag(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            return new CrownSpec
            {
                Seed = 4080 + variant * 71,
                TrunkHeight = new[] { 3.2f, 4.6f }[variant], TrunkRadius = new[] { 0.26f, 0.34f }[variant],
                CrownRadius = new[] { 2.6f, 3.2f }[variant], Squash = 0.9f, Lean = 0.8f, Crook = 0.5f, Flare = 1.4f,
                Ring = 5, Tops = 2, Hangs = 0, Reach = 0.7f, LobeSize = 0.4f, Core = 0.5f, TuftSize = 1f, Bare = true,
                BarkLow = Rgb(0.34f, 0.31f, 0.28f), BarkHigh = Rgb(0.62f, 0.58f, 0.52f)
            };
        }

        // ---------------------------------------------------------------- parts of some crowns

        /// <summary>The fall of a weeping crown: long painted strands hanging from the rim of its outer masses.</summary>
        private static void Curtains(Builder b, Layout plan, Level level)
        {
            var spec = plan.Spec;
            var rng = new System.Random(spec.Seed + 517);
            var near = level <= Level.Near;
            const int per = 7;
            var rows = near ? 4 : 2;
            const float margin = 0.015f;
            for (var l = 1; l < plan.Lobes.Count; l++)
            {
                var lobe = plan.Lobes[l];
                // Only the masses of the rim weep: the ring and its shelves.
                if (lobe.Drape || (l > spec.Ring && l < plan.Large)) continue;
                var away = Vector3.ProjectOnPlane(lobe.Center - plan.Crown, Vector3.up);
                var facing = Mathf.Atan2(away.z, away.x);
                for (var i = 0; i < per; i++)
                {
                    var a = facing + Range(rng, -1.5f, 1.5f);
                    var hang = Range(rng, 0.65f, 1.1f);
                    var reach = Range(rng, 0.55f, 0.95f);
                    var drop = Range(rng, 0.1f, 0.5f);
                    var turn = Range(rng, -0.7f, 0.7f);
                    var roll = (float)rng.NextDouble();
                    var wide = Range(rng, 1.0f, 1.3f);
                    // Every level draws the same numbers; the further ones keep fewer strands, each wider.
                    if (level == Level.Near && i >= 5 || level == Level.Mid && i >= 3) continue;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var top = lobe.Center + Vector3.Scale(dir, lobe.Radii) * reach - Vector3.up * lobe.Radii.y * drop;
                    var fall = Mathf.Min(spec.CrownRadius * spec.Weep * hang, top.y - 0.35f);
                    if (fall < 0.9f) continue;
                    var width = Mathf.Max(spec.TuftSize * 1.1f, fall * 0.42f) * wide * (near ? 1f : 1.35f);
                    var across = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, Vector3.up) * Vector3.Cross(Vector3.up, dir);
                    var painting = roll > 0.5f ? 1f : 0f;
                    var center = new Vector4(top.x, top.y, top.z, 0f);
                    var basis = 0.36f + (Noise(top * 0.9f) - 0.5f) * 0.3f;
                    var start = b.Vertices.Count;
                    for (var j = 0; j <= rows; j++)
                    for (var k = 0; k < 2; k++)
                    {
                        float u = k, t = j / (float)rows;
                        var p = top + across * ((u - 0.5f) * width) - Vector3.up * (fall * t) + dir * (Mathf.Sin(t * Mathf.PI) * fall * 0.05f);
                        var light = Mathf.Clamp01(basis + t * 0.3f);
                        b.Add(p, (dir + Vector3.up * 0.35f + across * ((u - 0.5f) * 0.3f)).normalized, Shade(spec.Dark, spec.Mid, spec.Light, light), center,
                            new Vector2(light, -1f), new Vector4((spec.WeepTuft.x * 2f + painting + Mathf.Lerp(margin, 1f - margin, u)) * spec.Cells.x,
                                (spec.WeepTuft.y + Mathf.Lerp(margin, 1f - margin, t)) * spec.Cells.y, 0.15f + 0.85f * t, 1f + roll * 0.99f));
                    }

                    for (var j = 0; j < rows; j++)
                    {
                        var k = start + j * 2;
                        b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
                        b.Triangles.Add(k + 1); b.Triangles.Add(k + 2); b.Triangles.Add(k + 3);
                    }
                }
            }
        }

        /// <summary>Far crowns of open trees: each mass a small closed body, so the gaps between them stay open.</summary>
        private static void Blobs(Builder b, Layout plan, Level level, Sphere shape = null)
        {
            var spec = plan.Spec;
            var sphere = shape ?? (level == Level.Far ? UnitSphere(0) : Octahedron());
            var sunlit = new Color(1.14f, 1.06f, 0.82f, 1f);
            for (var l = 0; l < plan.Lobes.Count; l++)
            {
                var lobe = plan.Lobes[l];
                // At the horizon only the large masses count, and a full ring hides the one in the middle.
                if (lobe.Drape || (level == Level.Horizon && (l >= plan.Large || (l == 0 && spec.Ring >= 5)))) continue;
                var center = new Vector4(plan.Crown.x, plan.Crown.y, plan.Crown.z, lobe.Bloom ? OwnColour : 1f);
                var start = b.Vertices.Count;
                foreach (var u in sphere.Vertices)
                {
                    var p = lobe.Center + Vector3.Scale(u, lobe.Radii) * 0.95f;
                    var own = Gradient(u, lobe.Radii);
                    var light = Mathf.Clamp01((Exposure(plan, lobe, p, own, out var whole) - 0.5f) * 1.3f + 0.5f);
                    var tone = lobe.Bloom ? Shade(spec.BloomDark, spec.BloomMid, spec.BloomLight, light) : Shade(spec.Dark, spec.Mid, spec.Light, light) * sunlit;
                    b.Add(p, Vector3.Lerp(own, whole, 0.5f).normalized, tone, center, new Vector2(light, -1f));
                }

                for (var t = 0; t < sphere.Triangles.Count; t += 3)
                    b.Tri(start + sphere.Triangles[t], start + sphere.Triangles[t + 1], start + sphere.Triangles[t + 2], lobe.Center);
            }
        }

        /// <summary>Small dark fruit grown straight from the bark, from the foot up to where the limbs leave.</summary>
        private static void Berries(Builder b, Layout plan, Level level)
        {
            var spec = plan.Spec;
            var stem = plan.Stem;
            if (stem == null) return;
            var rng = new System.Random(spec.Seed + 133);
            var sphere = level == Level.Close ? UnitSphere(0) : Octahedron();
            Color skin = Rgb(0.10f, 0.05f, 0.13f), shine = Rgb(0.36f, 0.22f, 0.44f);
            for (var i = 0; i < spec.Berries; i++)
            {
                var t = Range(rng, 0.10f, 0.60f);
                var axis = Along(stem.Points, t);
                var dir = (Along(stem.Points, t + 0.02f) - axis).normalized;
                var side = Vector3.Cross(dir, Vector3.right);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.forward);
                var radial = Quaternion.AngleAxis(Range(rng, 0f, 360f), dir) * side.normalized;
                var size = Range(rng, 0.028f, 0.042f);
                var at = axis + radial * (RadiusAlong(stem.Radii, t) * 1.03f + size * 0.5f);
                var mark = new Vector2((i + 0.5f) / spec.Berries, 1f);
                var center = new Vector4(at.x, at.y, at.z, 0f);
                var start = b.Vertices.Count;
                foreach (var u in sphere.Vertices)
                    b.Add(at + u * size, u, Color.Lerp(skin, shine, Mathf.Clamp01(u.y * 0.6f + 0.25f) * 0.6f), center, mark);
                for (var k = 0; k < sphere.Triangles.Count; k += 3)
                    b.Tri(start + sphere.Triangles[k], start + sphere.Triangles[k + 1], start + sphere.Triangles[k + 2], at);
            }
        }

        // ---------------------------------------------------------------- young araucaria

        /// <summary>
        /// The araucaria before it grows old: a straight dark trunk and, only near the top, whorls of level limbs
        /// that turn up at the tip into a tuft of hard leaves. The same leaves as the ancient tree of the valley.
        /// </summary>
        private static Mesh Candelabra(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(4100 + variant * 53);
            var height = new[] { 10.5f, 13.5f }[variant];
            var girth = new[] { 0.30f, 0.38f }[variant];
            var reach = new[] { 3.4f, 4.3f }[variant];
            var spec = new CrownSpec
            {
                Seed = 4100 + variant * 53, TrunkHeight = height, TrunkRadius = girth, CrownRadius = reach, Ring = 0,
                TuftSize = 1.2f, Tuft = Vector2.zero, Cells = new Vector2(0.5f, 1f), HeartScale = 1.6f, Blobs = true,
                Dark = Leaf("leafdark", 0.72f, 0.86f, 0.92f), Mid = Leaf("leaf", 0.74f, 0.82f, 0.80f), Light = Leaf("leaflight", 0.86f, 0.94f, 0.86f)
            };
            Color low = Rgb(0.19f, 0.14f, 0.14f), high = Rgb(0.36f, 0.27f, 0.25f);
            var lean = new Vector3(Range(rng, -0.4f, 0.4f), 0f, Range(rng, -0.4f, 0.4f));
            var top = lean + Vector3.up * height;
            var plan = new Layout
            {
                Spec = spec, Top = top, Crown = lean * 0.85f + Vector3.up * (height * 0.80f), Radii = new Vector3(reach, height * 0.24f, reach),
                Turn = Range(rng, 0f, 6.28f)
            };
            Lobe Mass(Vector3 c, Vector3 r)
            {
                var lobe = new Lobe { Center = c, Radii = r };
                Surface(lobe);
                plan.Lobes.Add(lobe);
                return lobe;
            }

            Mass(top + Vector3.up * 0.15f, new Vector3(reach * 0.36f, reach * 0.21f, reach * 0.36f));
            var arms = new List<(Vector3 from, Vector3 dir, float span, Lobe lobe)>();
            // What each whorl is from the horizon: one flat disc.
            var whorls = new Layout { Spec = spec, Top = top, Crown = plan.Crown, Radii = plan.Radii, Turn = plan.Turn };
            whorls.Lobes.Add(plan.Lobes[0]);
            var tiers = 3 + variant;
            for (var t = 0; t < tiers; t++)
            {
                var k = t / (float)(tiers - 1);
                var from = top * Mathf.Lerp(0.60f, 0.93f, k);
                var span = reach * Mathf.Lerp(1f, 0.52f, k);
                var count = 6 + t % 2 - (t == tiers - 1 ? 1 : 0);
                var spin = plan.Turn + t * 0.55f;
                var disc = new Lobe { Center = from + Vector3.up * (span * 0.16f), Radii = new Vector3(span * 1.1f, span * 0.3f, span * 1.1f) };
                Surface(disc);
                whorls.Lobes.Add(disc);
                for (var i = 0; i < count; i++)
                {
                    var a = spin + (i + Range(rng, -0.18f, 0.18f)) * Mathf.PI * 2f / count;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var size = span * Range(rng, 0.30f, 0.36f);
                    var at = from + dir * (span * Range(rng, 0.9f, 1.05f)) + Vector3.up * (span * Range(rng, 0.10f, 0.22f));
                    arms.Add((from, dir, span, Mass(at, new Vector3(size, size * 0.62f, size))));
                }
            }

            plan.Large = plan.Lobes.Count;
            whorls.Large = whorls.Lobes.Count;
            var b = new Builder();
            var near = level <= Level.Near;
            var far = level >= Level.Far;
            var trunk = new Timber
            {
                Sides = far ? (level == Level.Far ? 5 : 3) : level == Level.Close ? 14 : near ? 9 : 7, Rings = far ? (level == Level.Far ? 3 : 1) : near ? 14 : 6,
                Flare = far ? 0f : 0.5f, FlareHeight = 0.9f, Toes = 5, Turn = plan.Turn, Knots = far ? 0f : 0.05f, SwayTo = 0.3f, ShadeTo = 0.7f
            };
            trunk.Through(Vector3.down * 0.3f, girth * 1.15f).Through(top * 0.25f, girth).Through(top * 0.6f, girth * 0.8f)
                .Through(top * 0.9f, girth * 0.52f).Through(top, girth * 0.3f);
            Wood(b, trunk, low, high);
            if (level != Level.Horizon)
                foreach (var arm in arms)
                {
                    var thick = girth * 0.3f * Mathf.Lerp(0.7f, 1f, arm.span / reach);
                    var end = arm.lobe.Center - Vector3.up * (arm.lobe.Radii.y * 0.3f);
                    var limb = new Timber { Sides = far ? 3 : level == Level.Close ? 6 : 4, Rings = far ? 1 : near ? 6 : 3, Knots = 0f, SwayFrom = 0.2f, SwayTo = 0.6f, ShadeTo = 0.7f }
                        .Through(arm.from - Vector3.up * 0.1f, thick * 1.2f);
                    // Level, sagging a little under its own weight, then up into the tuft.
                    if (!far)
                        limb.Through(arm.from + arm.dir * (arm.span * 0.45f) - Vector3.up * (arm.span * 0.05f), thick)
                            .Through(arm.from + arm.dir * (arm.span * 0.85f) + Vector3.up * (arm.span * 0.01f), thick * 0.7f);
                    Wood(b, limb.Through(end, thick * 0.4f), high * 0.9f, high);
                }

            if (level <= Level.Mid)
            {
                Core(b, plan, level);
                Tufts(b, plan, level);
            }
            else Blobs(b, level == Level.Far ? plan : whorls, level, Octahedron());
            return Finish(b, name);
        }
    }
}
