using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The modelled trees of the valley. Trunk and limbs are the real ones of each model, with their own bark; the crown is
    /// made of sprays photographed from the model's leaves and laid where its leaves are, over a dark heart, so it moves in the
    /// wind and changes version spray by spray like the trees built in code (StylizedTree), whose mesh conventions it follows.
    /// One model may serve two species: each says its height and its colours, and the model gives the variation around them.
    /// Models and paintings: Art/Arvores through Tools/Arvores/modelos/refaz.sh.
    /// </summary>
    internal static class ModelledTree
    {
        /// <summary>The painting of their sprays, which tells a modelled species from the others (TreeSpecies.Leaves).</summary>
        internal const string Leaves = "Textures/arvores_folhas";
        private const string File = "Models/Nature/arvores", Bark = "Textures/arvores_casca", Relief = "Textures/arvores_relevo";
        private const float SheetColumns = 8f, SheetRows = 8f;

        private sealed class Shape
        {
            public Vector3[] At, Normal;
            /// <summary>What each point carries: place in the painting (2), colour (3) or light (1).</summary>
            public float[] Extra;
            public int Width;
            public int[] Order;
        }

        private struct Spray
        {
            public Vector3 At, Grow, Facing, Outward;
            public float Size, Light, Roll;
            public Color Tone;
        }

        private sealed class Model
        {
            public Color Bark, Crown;
            public int Sheet;
            public readonly Shape[] Wood = new Shape[5];
            public Shape Heart, HeartMid, Hull, HullFar;
            public readonly Spray[][] Sprays = new Spray[3][];
        }

        /// <summary>How a species wears a model.</summary>
        private sealed class Look
        {
            public string Model;
            /// <summary>Leaves of another model, where its own are blossoms.</summary>
            public string LeavesOf;
            public float Height;
            /// <summary>Breadth of the crown and trunk against the model's.</summary>
            public float Breadth = 1f;
            /// <summary>Metres added to the clean trunk under the crown, for the giants that carry it high.</summary>
            public float Bole;
            public bool Mirror;
            public Color Dark, Mid, Light;
            /// <summary>Flowers: the sun does not yellow them and their shade keeps the hue.</summary>
            public bool Bloom;
            /// <summary>Another blossom mixed in, spray by spray.</summary>
            public Color? Mixed;
            public float MixedShare;
            /// <summary>Null = the bark of the model.</summary>
            public Color? Bark;
        }

        private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

        private static Color Leaf(string slot, float r, float g, float b)
        {
            var c = NaturePalette.Slot(slot);
            return new Color(c.r * r, c.g * g, c.b * b, 1f);
        }

        private static Look Green(string model, float height, float r, float g, float b, bool mirror = false, float breadth = 1f, string leaves = null, Color? bark = null) => new Look
        {
            Model = model, Height = height, Mirror = mirror, Breadth = breadth, LeavesOf = leaves, Bark = bark,
            Dark = Leaf("leafdark", r, g, b), Mid = Leaf("leaf", r, g, b), Light = Leaf("leaflight", r, g, b)
        };

        private static Look Flowering(string model, float height, Color dark, Color mid, Color light, bool mirror = false, float breadth = 1f, Color? bark = null) => new Look
        {
            Model = model, Height = height, Mirror = mirror, Breadth = breadth, Bloom = true, Dark = dark, Mid = mid, Light = light, Bark = bark
        };

        private static Dictionary<string, Look> _looks;

        private static Dictionary<string, Look> Looks()
        {
            Color pinkDark = Rgb(0.80f, 0.34f, 0.50f), pinkMid = Rgb(1.00f, 0.56f, 0.72f), pinkLight = Rgb(1.00f, 0.80f, 0.90f);
            Color goldDark = Rgb(0.70f, 0.42f, 0.05f), goldMid = Rgb(0.98f, 0.74f, 0.10f), goldLight = Rgb(1.00f, 0.92f, 0.40f);
            Color lilacDark = Rgb(0.34f, 0.24f, 0.62f), lilacMid = Rgb(0.58f, 0.47f, 0.92f), lilacLight = Rgb(0.80f, 0.72f, 1.00f);
            Color paleDark = Rgb(0.82f, 0.42f, 0.56f), paleMid = Rgb(0.98f, 0.64f, 0.76f), paleLight = Rgb(1.00f, 0.85f, 0.90f);
            var looks = new Dictionary<string, Look>
            {
                ["arvore_copa_0"] = Green("m05", 9.7f, 1.02f, 1.02f, 0.95f),
                ["arvore_copa_1"] = Green("m12", 12.6f, 1.00f, 1.00f, 0.95f),
                ["arvore_copa_2"] = Green("m15", 12.0f, 0.95f, 0.98f, 1.00f),
                ["figueira_0"] = Green("m13", 16.5f, 0.82f, 0.92f, 0.88f, breadth: 1.08f),
                ["jequitiba_0"] = Green("m14", 16.2f, 0.92f, 1.00f, 1.02f),
                ["jequitiba_1"] = Green("m12", 18.8f, 0.90f, 0.98f, 1.00f, mirror: true),
                ["mangueira_0"] = Green("m09", 11.4f, 0.74f, 0.84f, 0.82f),
                ["mangueira_1"] = Green("m13", 13.7f, 0.76f, 0.84f, 0.80f, mirror: true),
                ["ipe_rosa_0"] = Flowering("m16", 8.3f, pinkDark, pinkMid, pinkLight),
                ["ipe_rosa_1"] = Flowering("m17", 9.6f, pinkDark, pinkMid, pinkLight),
                ["ipe_amarelo_0"] = Flowering("m08", 8.2f, goldDark, goldMid, goldLight),
                ["ipe_amarelo_1"] = Flowering("m11", 9.9f, goldDark, goldMid, goldLight),
                ["jacaranda_0"] = Flowering("m06", 9.1f, lilacDark, lilacMid, lilacLight, mirror: true),
                ["jacaranda_1"] = Flowering("m01", 10.6f, lilacDark, lilacMid, lilacLight, mirror: true),
                ["flamboyant_0"] = Flowering("m07", 8.2f, Rgb(0.60f, 0.12f, 0.05f), Rgb(0.94f, 0.28f, 0.08f), Rgb(1.00f, 0.54f, 0.16f)),
                ["flamboyant_1"] = Flowering("m02", 9.8f, Rgb(0.58f, 0.10f, 0.05f), Rgb(0.93f, 0.23f, 0.08f), Rgb(1.00f, 0.48f, 0.16f)),
                ["cajueiro_0"] = Green("m03", 6.0f, 1.06f, 0.99f, 0.86f, leaves: "m15"),
                ["cajueiro_1"] = Green("m17", 7.0f, 1.02f, 0.97f, 0.86f, mirror: true, leaves: "m13"),
                ["quaresmeira_0"] = Flowering("m04", 6.3f, Rgb(0.34f, 0.09f, 0.46f), Rgb(0.62f, 0.22f, 0.76f), Rgb(0.84f, 0.52f, 0.95f)),
                ["paineira_0"] = Flowering("m01", 14.5f, paleDark, paleMid, paleLight),
                ["paineira_1"] = Flowering("m06", 13.0f, paleDark, paleMid, paleLight),
                ["manaca_0"] = Flowering("m03", 4.8f, Rgb(0.62f, 0.38f, 0.62f), Rgb(0.93f, 0.62f, 0.80f), Rgb(1.00f, 0.90f, 0.96f)),
                ["sapucaia_0"] = Green("m10", 13.5f, 1f, 1f, 1f),
                ["arvore_seca_0"] = new Look { Model = "s16", Height = 7.4f, Bark = Rgb(0.50f, 0.47f, 0.43f) },
                ["arvore_seca_1"] = new Look { Model = "s09", Height = 11.4f, Bark = Rgb(0.53f, 0.50f, 0.46f) }
            };
            // Emergent trees of the forest: a tall clean trunk under the crown.
            looks["jequitiba_0"].Bole = 3.4f;
            looks["jequitiba_1"].Bole = 4f;
            looks["sapucaia_0"].Bole = 2f;
            // The manacá opens white and turns violet as it ages: both are on it at once.
            looks["manaca_0"].Mixed = Rgb(0.66f, 0.36f, 0.86f);
            looks["manaca_0"].MixedShare = 0.38f;
            // Young leaves of the sapucaia: rose and copper.
            var young = looks["sapucaia_0"];
            young.Dark = Rgb(0.42f, 0.20f, 0.15f);
            young.Mid = Rgb(0.76f, 0.42f, 0.28f);
            young.Light = Rgb(0.94f, 0.66f, 0.46f);
            return looks;
        }

        private static Dictionary<string, Model> _models;

        /// <summary>The mesh of a modelled species in one of its versions ("ipe_rosa_0_meio"), or null when the name is not one.</summary>
        internal static Mesh ForModel(string name)
        {
            var level = 1;
            var bare = name;
            for (var i = 0; i < TreeSpecies.Suffixes.Length; i++)
            {
                var suffix = TreeSpecies.Suffixes[i];
                if (suffix.Length == 0 || !name.EndsWith(suffix, StringComparison.Ordinal)) continue;
                level = i;
                bare = name.Substring(0, name.Length - suffix.Length);
                break;
            }

            _looks ??= Looks();
            if (!_looks.TryGetValue(bare, out var look)) return null;
            if (_models == null) Read();
            if (!_models.TryGetValue(look.Model, out var model)) return null;
            var b = new StylizedTree.Builder();
            var place = new Place(look);
            Timber(b, model, look, place, level);
            if (model.Heart != null) Crown(b, model, look, place, level);
            // The middle version shares its material with the closer ones, even where nothing on it is painted.
            if (level <= 2) b.Painted = true;
            return StylizedTree.Finish(b, name);
        }

        /// <summary>The paintings the material of these trees needs besides the sprays (InstancedNature.PaintedWith).</summary>
        internal static void Dress(Material material)
        {
            material.SetTexture("_TimberTone", Resources.Load<Texture2D>(Bark));
            material.SetTexture("_TimberRelief", Resources.Load<Texture2D>(Relief));
            material.SetFloat("_Modelled", 1f);
        }

        /// <summary>From heights of the tree to metres of the game.</summary>
        private readonly struct Place
        {
            public readonly float Height;
            private readonly float _x, _z, _bole;

            /// <summary>The middle of the crown.</summary>
            public Vector3 Middle => new Vector3(0f, Height * 0.62f + _bole, 0f);

            public Place(Look look)
            {
                Height = look.Height;
                _bole = look.Bole;
                _x = look.Height * look.Breadth * (look.Mirror ? -1f : 1f);
                _z = look.Height * look.Breadth;
            }

            public Vector3 Point(Vector3 p) => new Vector3(p.x * _x, p.y * Height + _bole * Mathf.Clamp01(p.y / 0.27f), p.z * _z);
            public Vector3 Direction(Vector3 d) => new Vector3(d.x * Mathf.Sign(_x), d.y, d.z);
            public bool Turned => _x < 0f;
        }

        private static void Triangles(StylizedTree.Builder b, Shape s, int start, bool turned)
        {
            for (var i = 0; i < s.Order.Length; i += 3)
            {
                b.Triangles.Add(start + s.Order[i]);
                b.Triangles.Add(start + s.Order[i + (turned ? 2 : 1)]);
                b.Triangles.Add(start + s.Order[i + (turned ? 1 : 2)]);
            }
        }

        private static void Timber(StylizedTree.Builder b, Model model, Look look, Place place, int level)
        {
            var s = model.Wood[level];
            var bark = look.Bark ?? model.Bark;
            var start = b.Vertices.Count;
            var center = new Vector4(0f, place.Height * 0.4f, 0f, 1f);
            for (var i = 0; i < s.At.Length; i++)
            {
                var p = s.At[i];
                // Limbs give with the crown they carry; the foot of the trunk stands still.
                var sway = Mathf.Clamp((p.y - 0.25f) * 0.55f + new Vector2(p.x, p.z).magnitude * 0.7f, 0f, 0.75f) * Mathf.Clamp01(p.y * 5f - 0.8f);
                if (s.Width == 2)
                {
                    b.Add(place.Point(p), place.Direction(s.Normal[i]), new Color(bark.r, bark.g, bark.b, sway), center, new Vector2(0.5f, -3f),
                        new Vector4(s.Extra[i * 2], s.Extra[i * 2 + 1], place.Turned ? -1f : 1f, -3f));
                    continue;
                }

                var c = new Color(bark.r * s.Extra[i * 3], bark.g * s.Extra[i * 3 + 1], bark.b * s.Extra[i * 3 + 2], sway);
                b.Add(place.Point(p), place.Direction(s.Normal[i]), c, center, new Vector2(0.5f, -3f));
            }

            Triangles(b, s, start, place.Turned);
        }

        private static Color Shade(Look look, float light)
        {
            light = Mathf.Clamp01(look.Bloom ? light * 0.88f + 0.14f : light);
            var c = light < 0.5f ? Color.Lerp(look.Dark, look.Mid, light * 2f) : Color.Lerp(look.Mid, look.Light, light * 2f - 1f);
            c.a = 1f;
            return c;
        }

        private static void Crown(StylizedTree.Builder b, Model model, Look look, Place place, int level)
        {
            var middle = place.Middle;
            var own = look.Bloom ? 2f : 1f;
            if (level >= 3)
            {
                // Far away the crown is a closed body without gaps: the shade between the sprays is in its colour, measured so the change at 150 m does not show.
                var hull = level == 3 ? model.Hull : model.HullFar;
                var from = b.Vertices.Count;
                var sunlit = look.Bloom ? new Color(0.97f, 0.87f, 0.92f, 1f) : new Color(0.84f, 0.86f, 0.95f, 1f);
                for (var i = 0; i < hull.At.Length; i++)
                {
                    var p = place.Point(hull.At[i]);
                    b.Add(p, Vector3.Lerp(place.Direction(hull.Normal[i]), (p - middle).normalized, 0.4f).normalized, Shade(look, hull.Extra[i]) * sunlit,
                        new Vector4(middle.x, middle.y, middle.z, own), new Vector2(hull.Extra[i], -1f));
                }

                Triangles(b, hull, from, place.Turned);
                return;
            }

            var heart = level == 2 ? model.HeartMid : model.Heart;
            var start = b.Vertices.Count;
            var leaf = model.Sprays[level == 2 ? 2 : 0][0].Size * place.Height;
            Color dark = look.Dark, deep = Color.Lerp(look.Dark, look.Mid, 0.22f);
            for (var i = 0; i < heart.At.Length; i++)
            {
                var light = heart.Extra[i];
                var c = light < 0.5f ? Color.Lerp(dark * 0.85f, deep, light * 2f) : Color.Lerp(deep, look.Mid, light * 2f - 1f);
                c.a = 1f;
                var p = place.Point(heart.At[i]);
                b.Add(p, Vector3.Lerp(place.Direction(heart.Normal[i]), (p - middle).normalized, 0.4f).normalized, c, new Vector4(middle.x, middle.y, middle.z, own),
                    new Vector2(light, -1f), new Vector4(0.62f / Mathf.Max(0.5f, leaf), 0f, 0f, -2f));
            }

            Triangles(b, heart, start, place.Turned);
            var sheet = look.LeavesOf != null && _models.TryGetValue(look.LeavesOf, out var other) ? other.Sheet : model.Sheet;
            if (level == 2) Layer(b, model.Sprays[2], look, place, middle, sheet, false);
            else
            {
                Layer(b, model.Sprays[0], look, place, middle, sheet, true);
                if (level == 0) Layer(b, model.Sprays[1], look, place, middle, sheet, true);
            }
        }

        private static void Layer(StylizedTree.Builder b, Spray[] sprays, Look look, Place place, Vector3 middle, int sheet, bool near)
        {
            const float margin = 0.012f;
            var rows = near ? 2 : 1;
            foreach (var s in sprays)
            {
                Vector3 at = place.Point(s.At), grow = place.Direction(s.Grow), facing = place.Direction(s.Facing);
                // Four paintings, each of them mirrored or not.
                var pick = Mathf.Min(7, (int)(s.Roll * 8f));
                var across = Vector3.Cross(facing, grow) * (pick > 3 ? 1f : -1f);
                float column = sheet % 2 * 4 + pick % 4, row = sheet / 2;
                var size = s.Size * place.Height;
                var normal = Vector3.Lerp(place.Direction(s.Outward), (at - middle).normalized, 0.35f).normalized;
                var center = new Vector4(at.x, at.y, at.z, look.Bloom ? 2f : 0f);
                var chance = Mathf.Repeat(s.Roll * 53.7f, 1f);
                var mixed = look.Mixed.HasValue && chance < look.MixedShare;
                var kind = (look.Bloom ? 2f : 1f) + Mathf.Repeat(s.Roll * 8f, 1f) * 0.99f;
                var start = b.Vertices.Count;
                for (var j = 0; j <= rows; j++)
                for (var i = 0; i < 2; i++)
                {
                    var v = j / (float)rows;
                    // The stem starts inside the mass, the middle arches out and the tip falls back.
                    var bulge = near ? (j == 1 ? 0.07f : j == 2 ? -0.06f : -0.04f) : 0f;
                    var offset = (across * (i - 0.5f) + grow * (v - 0.42f) + facing * bulge) * size;
                    var light = Mathf.Clamp01(s.Light + (v - 0.5f) * 0.26f);
                    var c = Shade(look, light);
                    if (mixed) c = Color.Lerp(c, look.Mixed.Value * (0.62f + 0.5f * light), 0.85f);
                    c = new Color(c.r * s.Tone.r, c.g * s.Tone.g, c.b * s.Tone.b, 1f);
                    b.Add(at + offset, (normal + offset / size * 0.18f).normalized, c, center, new Vector2(light, -1f),
                        new Vector4((column + Mathf.Lerp(margin, 1f - margin, i)) / SheetColumns, 1f - (row + 1f - Mathf.Lerp(margin, 1f - margin, v)) / SheetRows, 0.25f + 0.75f * v, kind));
                }

                for (var j = 0; j < rows; j++)
                {
                    var k = start + j * 2;
                    b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
                    b.Triangles.Add(k + 1); b.Triangles.Add(k + 2); b.Triangles.Add(k + 3);
                }
            }
        }

        private static void Read()
        {
            _models = new Dictionary<string, Model>();
            var file = Resources.Load<TextAsset>(File);
            if (file == null)
            {
                Debug.LogError("Faltam as árvores modeladas do vale (Tools/Arvores/modelos/refaz.sh).");
                return;
            }

            var d = file.bytes;
            var at = 0;
            int Whole() { var v = BitConverter.ToInt32(d, at); at += 4; return v; }
            float[] Numbers(int n) { var a = new float[n]; Buffer.BlockCopy(d, at, a, 0, n * 4); at += n * 4; return a; }
            Color Tone() { var c = Numbers(3); return new Color(c[0], c[1], c[2], 1f); }
            Vector3[] Points(int n)
            {
                var a = Numbers(n * 3);
                var p = new Vector3[n];
                for (var i = 0; i < n; i++) p[i] = new Vector3(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
                return p;
            }

            Shape Body()
            {
                int points = Whole(), triangles = Whole(), width = Whole();
                var s = new Shape { At = Points(points), Normal = Points(points), Width = width, Extra = Numbers(points * width), Order = new int[triangles * 3] };
                Buffer.BlockCopy(d, at, s.Order, 0, triangles * 12);
                at += triangles * 12;
                return s;
            }

            for (var count = Whole(); count > 0; count--)
            {
                var letters = Whole();
                var called = Encoding.ASCII.GetString(d, at, letters);
                at += letters;
                var m = new Model { Bark = Tone(), Crown = Tone(), Sheet = Whole() };
                for (var i = 0; i < 5; i++) m.Wood[i] = Body();
                _models[called] = m;
                if (Whole() == 0) continue;
                m.Heart = Body();
                m.HeartMid = Body();
                m.Hull = Body();
                m.HullFar = Body();
                for (var layer = 0; layer < 3; layer++)
                {
                    const int wide = 18;
                    var n = Whole();
                    var a = Numbers(n * wide);
                    var sprays = m.Sprays[layer] = new Spray[n];
                    for (var i = 0; i < n; i++)
                    {
                        var k = i * wide;
                        Vector3 V(int o) => new Vector3(a[k + o], a[k + o + 1], a[k + o + 2]);
                        sprays[i] = new Spray { At = V(0), Grow = V(3), Facing = V(6), Outward = V(9), Size = a[k + 12], Light = a[k + 13], Tone = new Color(a[k + 14], a[k + 15], a[k + 16]), Roll = a[k + 17] };
                    }
                }
            }
        }
    }
}
