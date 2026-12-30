using System;
using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;
using Random = System.Random;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The small things of the beaches of the south, all in plain vertex colours: the creeper with lilac funnels, the tufts
    /// that hold the dune, shells, starfish, weed left by the tide, fallen coconuts and the rounded blocks of the points.
    /// Same mesh conventions as <see cref="ForestFloor"/>.
    /// </summary>
    internal static class CoastLitter
    {
        private const float Circle = 2f * Mathf.PI;
        /// <summary>TEXCOORD1 with w = 2: the thing keeps its own colour instead of the tint of the grove.</summary>
        private static readonly Vector4 Own = new Vector4(0f, 0f, 0f, 2f);

        public static Mesh ForModel(string name)
        {
            var far = name.EndsWith("_lod", StringComparison.Ordinal);
            var bare = far ? name.Substring(0, name.Length - 4) : name;
            var cut = bare.LastIndexOf('_');
            if (cut < 0 || !int.TryParse(bare.Substring(cut + 1), out var variant)) return null;
            switch (bare.Substring(0, cut))
            {
                case "salsa_da_praia": return Creeper(name, variant, far);
                case "capim_da_duna": return Tuft(name, variant, far);
                case "rocha_do_mar": return Boulder(name, variant, far);
                case "alga_da_praia": return far ? null : Weed(name, variant);
                case "coco_caido": return far ? null : Coconut(name, variant);
                case "concha_da_praia": return far ? null : Shell(name, variant);
                case "estrela_do_mar": return far ? null : Starfish(name, variant);
                default: return null;
            }
        }

        private static Vector3 Ray(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        private static Color Rgb(float r, float g, float b, float sway = 0f) => new Color(r, g, b, sway);
        private static float Roll(Random rng, float min, float max) => StylizedTree.Range(rng, min, max);

        private static void Face(Builder b, int a, int c, int d)
        {
            b.Triangles.Add(a);
            b.Triangles.Add(c);
            b.Triangles.Add(d);
        }

        private static void Both(Builder b, int a, int c, int d)
        {
            Face(b, a, c, d);
            Face(b, a, d, c);
        }

        // ---------------------------------------------------------------- plants

        /// <summary>
        /// A mat of runners from one root: round leaves notched at the tip stand along them two by two, and funnels open
        /// between. Small enough to lie on the back of a dune; colonies are many of them over each other.
        /// </summary>
        private static Mesh Creeper(string name, int variant, bool far)
        {
            var b = new Builder();
            var rng = new Random(8100 + variant * 17);
            var runners = new[] { 7, 9, 5 }[variant % 3];
            var turn = Roll(rng, 0f, Circle);
            Color deep = Rgb(0.13f, 0.36f, 0.14f), fresh = Rgb(0.40f, 0.66f, 0.24f), vine = Rgb(0.52f, 0.33f, 0.22f);
            for (var r = 0; r < runners; r++)
            {
                var a = turn + (r + Roll(rng, -0.3f, 0.3f)) * Circle / runners;
                var length = Roll(rng, 0.75f, variant == 2 ? 1.75f : 1.35f);
                var bend = Roll(rng, -0.9f, 0.9f);
                Vector3 At(float t) => Ray(a + bend * t * t) * (length * t) + Vector3.up * (0.012f + 0.014f * Mathf.Sin(t * 11f + r));
                if (!far)
                {
                    var last = 0;
                    for (var i = 0; i <= 5; i++)
                    {
                        var t = i / 5f;
                        var side = Vector3.Cross(Vector3.up, (At(t + 0.04f) - At(t)).normalized) * (0.011f - 0.006f * t);
                        var k = b.Add(At(t) - side, Vector3.up, vine, Own);
                        b.Add(At(t) + side, Vector3.up, vine * 1.15f, Own);
                        if (i > 0)
                        {
                            Both(b, last, k, k + 1);
                            Both(b, last, k + 1, last + 1);
                        }
                        last = k;
                    }
                }

                var pairs = Mathf.RoundToInt(length * (far ? 3.4f : 7.2f));
                for (var i = 0; i < pairs; i++)
                {
                    var t = (i + 0.6f + Roll(rng, -0.25f, 0.25f)) / pairs;
                    var p = At(t);
                    for (var s = -1; s <= 1; s += 2)
                    {
                        var out_ = Ray(a + bend * t * t + s * Roll(rng, 0.7f, 1.6f));
                        var size = Mathf.Lerp(0.078f, 0.045f, t * t) * Roll(rng, 0.8f, 1.25f) * (far ? 1.75f : 1f);
                        var height = Roll(rng, 0.02f, 0.075f);
                        var tilt = (Vector3.up + out_ * Roll(rng, -0.5f, 0.35f)).normalized;
                        var tone = Color.Lerp(deep, fresh, Mathf.Clamp01(Roll(rng, 0.2f, 0.8f) + t * 0.3f));
                        Leaf(b, p + out_ * (size * 0.75f) + Vector3.up * height, out_, tilt, size, tone, far);
                    }
                }

                var flowers = variant == 2 ? 1 : 1 + r % 2;
                for (var i = 0; i < flowers; i++)
                {
                    var p = At(Roll(rng, 0.3f, 0.9f)) + Ray(Roll(rng, 0f, Circle)) * 0.05f + Vector3.up * Roll(rng, 0.07f, 0.12f);
                    Funnel(b, p, (Vector3.up + Ray(Roll(rng, 0f, Circle)) * 0.55f).normalized, Roll(rng, 0.042f, 0.056f) * (far ? 1.3f : 1f), far);
                }
            }

            return StylizedTree.Finish(b, name);
        }

        private static void Leaf(Builder b, Vector3 at, Vector3 along, Vector3 up, float size, Color tone, bool far)
        {
            along = Vector3.ProjectOnPlane(along, up).normalized;
            var side = Vector3.Cross(up, along);
            var light = Color.Lerp(tone, Rgb(0.74f, 0.86f, 0.46f), 0.24f);
            var hub = b.Add(at - along * size * 0.1f - up * (size * 0.14f), up, tone * 0.82f, Own);
            if (far)
            {
                b.Add(at - along * size, up, tone, Own);
                b.Add(at + side * size, (up + side * 0.3f).normalized, light, Own);
                b.Add(at + along * size, up, light, Own);
                b.Add(at - side * size, (up - side * 0.3f).normalized, tone, Own);
                for (var i = 0; i < 4; i++) Face(b, hub, hub + 1 + (i + 1) % 4, hub + 1 + i);
                return;
            }

            // Two lobes folded along the vein: the notch at the tip is what tells this creeper.
            var x = new[] { 0f, 0.80f, 1.02f, 0.62f, 0f, -0.62f, -1.02f, -0.80f };
            var z = new[] { -0.95f, -0.62f, 0.12f, 0.88f, 0.52f, 0.88f, 0.12f, -0.62f };
            for (var i = 0; i < 8; i++)
            {
                var n = (up - side * (x[i] * 0.42f)).normalized;
                b.Add(at + side * (x[i] * size) + along * (z[i] * size) + up * (Mathf.Abs(x[i]) * size * 0.20f), n, x[i] > 0f ? light : tone, Own);
            }
            for (var i = 0; i < 8; i++) Face(b, hub, hub + 1 + (i + 1) % 8, hub + 1 + i);
        }

        private static void Funnel(Builder b, Vector3 at, Vector3 up, float size, bool far)
        {
            var side = Vector3.Cross(up, Vector3.forward).normalized;
            var front = Vector3.Cross(side, up);
            Color throat = Rgb(0.56f, 0.18f, 0.50f), petal = Rgb(0.90f, 0.56f, 0.86f), rim = Rgb(0.98f, 0.78f, 0.95f);
            var points = far ? 5 : 10;
            var hub = b.Add(at - up * (size * 0.85f), up, throat, Own);
            for (var i = 0; i < points; i++)
            {
                var a = i * Circle / points;
                var ray = side * Mathf.Cos(a) + front * Mathf.Sin(a);
                var lobe = far || i % 2 == 0 ? 1f : 0.88f;
                if (!far) b.Add(at - up * (size * 0.18f) + ray * (size * 0.52f), (up - ray * 0.7f).normalized, petal, Own);
                b.Add(at + ray * (size * lobe) + up * (size * 0.04f), (up - ray * 0.3f).normalized, i % 2 == 0 ? rim : petal, Own);
            }

            for (var i = 0; i < points; i++)
            {
                var j = (i + 1) % points;
                if (far)
                {
                    Both(b, hub, hub + 1 + j, hub + 1 + i);
                    continue;
                }
                int p = hub + 1 + i * 2, q = hub + 1 + j * 2;
                Both(b, hub, q, p);
                Both(b, p, q, q + 1);
                Both(b, p, q + 1, p + 1);
            }
        }

        /// <summary>A tuft of the dune: thin blades that arch away from each other, straw among the green; one kind carries ears.</summary>
        private static Mesh Tuft(string name, int variant, bool far)
        {
            var b = new Builder();
            var rng = new Random(8300 + variant * 29);
            var blades = far ? 11 : 30;
            for (var i = 0; i < blades; i++)
            {
                var a = i * 2.39996f + Roll(rng, -0.3f, 0.3f);
                var k = (i + 0.5f) / blades;
                var ray = Ray(a);
                var side = Vector3.Cross(Vector3.up, ray);
                var length = Roll(rng, 0.45f, 0.9f) * Mathf.Lerp(1.05f, 0.75f, k);
                var lean = Mathf.Lerp(0.12f, 1.0f, k) + Roll(rng, -0.1f, 0.15f);
                var width = (far ? 0.022f : 0.0095f) * Roll(rng, 0.8f, 1.25f);
                var straw = Roll(rng, 0f, 1f);
                Color low = Rgb(0.33f, 0.40f, 0.20f), high = Color.Lerp(Rgb(0.60f, 0.71f, 0.38f), Rgb(0.87f, 0.80f, 0.52f), straw > 0.6f ? 0.9f : straw * 0.6f);
                var steps = far ? 2 : 4;
                var last = 0;
                var foot = ray * (0.02f + 0.07f * k);
                for (var j = 0; j <= steps; j++)
                {
                    var t = j / (float)steps;
                    var bow = lean * (0.35f + 0.9f * t);
                    var p = foot + (ray * Mathf.Sin(bow) + Vector3.up * Mathf.Cos(bow)) * (length * t) - Vector3.up * 0.03f;
                    var n = (ray * 0.35f + Vector3.up).normalized;
                    var c = Color.Lerp(low, high, 0.15f + 0.85f * t);
                    c.a = t * t * 0.9f;
                    var w = side * (width * (1f - 0.9f * t * t));
                    var v = b.Add(p - w, n, c, Vector4.zero);
                    b.Add(p + w, n, c * 1.06f, Vector4.zero);
                    if (j > 0)
                    {
                        Both(b, last, v, v + 1);
                        Both(b, last, v + 1, last + 1);
                    }
                    last = v;
                }
            }

            if (variant == 1 && !far)
                for (var i = 0; i < 5; i++)
                {
                    var ray = Ray(i * 2.1f + 0.4f);
                    var top = ray * Roll(rng, 0.1f, 0.24f) + Vector3.up * Roll(rng, 0.85f, 1.08f);
                    Color stalk = Rgb(0.70f, 0.68f, 0.40f), ear = Rgb(0.90f, 0.80f, 0.55f, 0.9f);
                    var side = Vector3.Cross(Vector3.up, ray) * 0.004f;
                    var k = b.Add(ray * 0.03f - side, Vector3.up, stalk, Vector4.zero);
                    b.Add(ray * 0.03f + side, Vector3.up, stalk, Vector4.zero);
                    stalk.a = 0.8f;
                    b.Add(top - side, Vector3.up, stalk, Vector4.zero);
                    b.Add(top + side, Vector3.up, stalk, Vector4.zero);
                    Both(b, k, k + 1, k + 2);
                    Both(b, k + 1, k + 3, k + 2);
                    var dir = (top - ray * 0.03f).normalized;
                    for (var s = 0; s < 3; s++)
                    {
                        var across = Quaternion.AngleAxis(s * 60f, Vector3.up) * Vector3.right * 0.010f;
                        var e = b.Add(top - dir * 0.02f, Vector3.up, ear * 0.85f, Vector4.zero);
                        b.Add(top + dir * 0.05f - across, Vector3.up, ear, Vector4.zero);
                        b.Add(top + dir * 0.05f + across, Vector3.up, ear, Vector4.zero);
                        b.Add(top + dir * 0.13f, Vector3.up, ear, Vector4.zero);
                        Both(b, e, e + 1, e + 2);
                        Both(b, e + 1, e + 3, e + 2);
                    }
                }

            return StylizedTree.Finish(b, name);
        }

        // ---------------------------------------------------------------- what the sea leaves

        /// <summary>Weed thrown up by a wave: flat ribbons and bladders, tangled along x.</summary>
        private static Mesh Weed(string name, int variant)
        {
            var b = new Builder();
            var rng = new Random(8500 + variant * 31);
            var tones = new[] { Rgb(0.30f, 0.21f, 0.10f), Rgb(0.42f, 0.32f, 0.13f), Rgb(0.24f, 0.29f, 0.12f), Rgb(0.45f, 0.24f, 0.17f), Rgb(0.36f, 0.42f, 0.17f) };
            var strands = new[] { 26, 17, 34 }[variant % 3];
            var reach = new[] { 0.7f, 0.5f, 0.9f }[variant % 3];
            for (var i = 0; i < strands; i++)
            {
                var x = (Roll(rng, -1f, 1f) + Roll(rng, -1f, 1f)) * 0.5f;
                var p = new Vector3(x * reach, Roll(rng, 0.008f, 0.05f) * (1.1f - Mathf.Abs(x)), Roll(rng, -0.12f, 0.12f) + Mathf.Sin(x * 4f) * 0.05f);
                var a = Roll(rng, -0.75f, 0.75f) + (rng.Next(2) == 0 ? Mathf.PI : 0f);
                var length = Roll(rng, 0.16f, 0.42f);
                var width = Roll(rng, 0.006f, 0.017f);
                var c = tones[rng.Next(tones.Length)] * Roll(rng, 0.8f, 1.25f);
                var curl = Roll(rng, -2.2f, 2.2f);
                var last = 0;
                const int steps = 5;
                for (var j = 0; j <= steps; j++)
                {
                    var t = j / (float)steps;
                    var ray = Ray(a + curl * t);
                    if (j > 0) p += ray * (length / steps);
                    var side = Vector3.Cross(Vector3.up, ray) * (width * (1f - 0.6f * t * t));
                    var q = p + Vector3.up * (0.012f * Mathf.Sin(t * 9f + i));
                    var n = (Vector3.up + side.normalized * 0.4f).normalized;
                    var tone = c * (0.85f + 0.3f * t);
                    tone.a = 0f;
                    var k = b.Add(q - side, n, tone, Own);
                    b.Add(q + side + Vector3.up * 0.006f, n, tone * 1.2f, Own);
                    if (j > 0)
                    {
                        Both(b, last, k, k + 1);
                        Both(b, last, k + 1, last + 1);
                    }
                    last = k;
                }

                if (i % 4 == 0) Ball(b, p + Vector3.up * 0.012f, Vector3.one * Roll(rng, 0.010f, 0.017f), c * 1.1f, c * 1.7f, 0);
            }

            return StylizedTree.Finish(b, name);
        }

        private static void Ball(Builder b, Vector3 at, Vector3 radii, Color low, Color high, int detail, Func<Vector3, float> shape = null)
        {
            var sphere = StylizedTree.UnitSphere(detail);
            var start = b.Vertices.Count;
            foreach (var u in sphere.Vertices)
            {
                var c = Color.Lerp(low, high, Mathf.Clamp01(u.y * 0.55f + 0.5f));
                c.a = 0f;
                b.Add(at + Vector3.Scale(u, radii) * (shape?.Invoke(u) ?? 1f), Vector3.Scale(u, new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z)).normalized, c, Own);
            }

            for (var k = 0; k < sphere.Triangles.Count; k += 3)
                b.Tri(start + sphere.Triangles[k], start + sphere.Triangles[k + 1], start + sphere.Triangles[k + 2], at);
        }

        /// <summary>Coconuts (variants 0..3): dry, green, sprouting, and a husk split open.</summary>
        private static Mesh Coconut(string name, int variant)
        {
            var b = new Builder();
            // Three soft ribs run from the stem to the tip, lying on its side.
            float Husk(Vector3 u) => 1f + 0.055f * Mathf.Cos(Mathf.Atan2(u.y, u.z) * 3f) * (1f - u.x * u.x) - 0.05f * Mathf.Max(0f, u.x);
            Color low = Rgb(0.32f, 0.21f, 0.12f), high = Rgb(0.66f, 0.49f, 0.29f);
            switch (variant)
            {
                case 1:
                    Ball(b, Vector3.up * 0.12f, new Vector3(0.19f, 0.145f, 0.15f), Rgb(0.24f, 0.34f, 0.10f), Rgb(0.60f, 0.70f, 0.27f), 2, Husk);
                    Ball(b, new Vector3(-0.185f, 0.125f, 0f), new Vector3(0.022f, 0.05f, 0.05f), Rgb(0.40f, 0.33f, 0.16f), Rgb(0.62f, 0.53f, 0.28f), 1);
                    break;
                case 2:
                    Ball(b, Vector3.up * 0.09f, new Vector3(0.18f, 0.14f, 0.145f), low * 0.9f, high * 0.92f, 2, Husk);
                    // The palm to come: three blades out of the end of the husk.
                    for (var i = 0; i < 3; i++)
                    {
                        var ray = (Ray(i * 2.1f + 0.5f) * 0.42f + Vector3.up).normalized;
                        var side = Vector3.Cross(ray, Vector3.forward).normalized;
                        Color dark = Rgb(0.26f, 0.48f, 0.15f, 0.1f), light = Rgb(0.60f, 0.80f, 0.30f, 0.7f);
                        var foot = new Vector3(0.13f, 0.15f, 0f);
                        var length = 0.42f + 0.1f * i;
                        var k = b.Add(foot, Vector3.up, dark, Vector4.zero);
                        b.Add(foot + ray * (length * 0.5f) - side * 0.045f, (Vector3.up + side * 0.4f).normalized, light, Vector4.zero);
                        b.Add(foot + ray * (length * 0.5f) - Vector3.up * 0.012f, Vector3.up, dark * 1.3f, Vector4.zero);
                        b.Add(foot + ray * (length * 0.5f) + side * 0.045f, (Vector3.up - side * 0.4f).normalized, light, Vector4.zero);
                        b.Add(foot + ray * length + Ray(i * 2.1f + 0.5f) * 0.08f, Vector3.up, light, Vector4.zero);
                        Both(b, k, k + 1, k + 2);
                        Both(b, k, k + 2, k + 3);
                        Both(b, k + 1, k + 4, k + 2);
                        Both(b, k + 2, k + 4, k + 3);
                    }
                    break;
                case 3:
                    // Half a nut, mouth up: husk, a thin dark shell and the white flesh.
                    var rings = new[] { (0.02f, -0.02f, low), (0.11f, 0.01f, low), (0.155f, 0.07f, high), (0.158f, 0.115f, high * 1.1f), (0.118f, 0.118f, low * 0.7f), (0.112f, 0.116f, Rgb(0.98f, 0.96f, 0.90f)), (0.085f, 0.06f, Rgb(0.93f, 0.91f, 0.85f)), (0f, 0.035f, Rgb(0.84f, 0.82f, 0.77f)) };
                    for (var j = 0; j < rings.Length; j++)
                    {
                        var (radius, height, tone) = rings[j];
                        var start = b.Vertices.Count;
                        for (var i = 0; i < 14; i++)
                        {
                            var ray = Ray(i * Circle / 14f);
                            var n = j < 4 ? (ray - Vector3.up * (0.6f - 0.25f * j)).normalized : j == 4 ? Vector3.up : (Vector3.up - ray * 0.6f).normalized;
                            var ragged = 0.012f * Mathf.Sin(i * 2.7f) * (j == 3 || j == 4 ? 1f : 0f);
                            tone.a = 0f;
                            b.Add(ray * radius + Vector3.up * (height + ragged), n, tone * (0.94f + 0.12f * ((i * 7) % 5) / 5f), Own);
                            if (j == 0) continue;
                            int p = start + i, q = start + (i + 1) % 14;
                            Both(b, p - 14, q - 14, p);
                            Both(b, p, q - 14, q);
                        }
                    }
                    break;
                default:
                    Ball(b, Vector3.up * 0.11f, new Vector3(0.18f, 0.14f, 0.145f), low, high, 2, Husk);
                    Ball(b, new Vector3(-0.175f, 0.115f, 0f), new Vector3(0.022f, 0.045f, 0.045f), low, low * 1.4f, 1);
                    break;
            }

            // Fibres along the husk.
            if (variant != 3)
                for (var i = 0; i < b.Vertices.Count; i++)
                {
                    var p = b.Vertices[i];
                    if (b.Colors[i].a > 0f) continue;
                    var c = b.Colors[i] * (1f + (StylizedTree.Noise(new Vector3(p.x * 9f, p.y * 55f, p.z * 55f)) - 0.5f) * 0.32f);
                    c.a = 0f;
                    b.Colors[i] = c;
                }

            return StylizedTree.Finish(b, name);
        }

        /// <summary>Shells (variants 0..3): a scallop, a whelk, an open cockle and a sand dollar.</summary>
        private static Mesh Shell(string name, int variant)
        {
            var b = new Builder();
            switch (variant)
            {
                case 0:
                    Valve(b, Vector3.zero, Quaternion.Euler(0f, 0f, 0f), 0.085f, 13, 0.34f, Rgb(1.0f, 0.93f, 0.82f), Rgb(0.94f, 0.58f, 0.47f), 0.10f);
                    break;
                case 1:
                {
                    // A cone turned on its axis, each whorl swelling over the last, lying on its side with the mouth to the light.
                    const int around = 12, along = 26;
                    for (var j = 0; j <= along; j++)
                    {
                        var t = j / (float)along;
                        var whorl = Mathf.Repeat(t * 5f, 1f);
                        var radius = Mathf.Lerp(0.055f, 0.002f, Mathf.Pow(t, 0.8f)) * (0.80f + 0.26f * Mathf.Sin(whorl * Mathf.PI)) * (t < 0.12f ? Mathf.Lerp(0.35f, 1f, t / 0.12f) : 1f);
                        var c = Color.Lerp(Rgb(0.80f, 0.58f, 0.40f), Rgb(0.99f, 0.93f, 0.82f), Mathf.Sin(whorl * Mathf.PI));
                        var start = b.Vertices.Count;
                        for (var i = 0; i < around; i++)
                        {
                            var a = i * Circle / around;
                            var knob = 1f + 0.08f * Mathf.Max(0f, Mathf.Sin(a * 4f)) * Mathf.Sin(whorl * Mathf.PI) * (1f - t);
                            var n = new Vector3(0.35f, Mathf.Sin(a), Mathf.Cos(a));
                            b.Add(new Vector3((t - 0.42f) * 0.20f, 0.044f * (1f - t * 0.75f) + Mathf.Sin(a) * radius * knob, Mathf.Cos(a) * radius * knob), n.normalized,
                                i % 3 == 0 ? c * 0.93f : c, Own);
                        }

                        if (j == 0) continue;
                        for (var i = 0; i < around; i++)
                        {
                            int p = start + i, q = start + (i + 1) % around;
                            b.Tri(p - around, q - around, p, new Vector3((t - 0.42f) * 0.20f, 0.02f, 0f));
                            b.Tri(p, q - around, q, new Vector3((t - 0.42f) * 0.20f, 0.02f, 0f));
                        }
                    }
                    Ball(b, new Vector3(-0.055f, 0.048f, 0.034f), new Vector3(0.034f, 0.022f, 0.022f), Rgb(0.90f, 0.52f, 0.48f), Rgb(1f, 0.74f, 0.68f), 1);
                    break;
                }
                case 2:
                    Valve(b, new Vector3(0f, 0f, 0.002f), Quaternion.Euler(-14f, 0f, 0f), 0.055f, 9, 0.5f, Rgb(0.97f, 0.93f, 0.95f), Rgb(0.70f, 0.56f, 0.76f), 0.05f);
                    Valve(b, new Vector3(0f, 0f, -0.002f), Quaternion.Euler(-9f, 172f, 0f), 0.053f, 9, 0.5f, Rgb(0.98f, 0.95f, 0.94f), Rgb(0.76f, 0.62f, 0.80f), 0.05f);
                    break;
                default:
                {
                    var hub = b.Add(Vector3.up * 0.020f, Vector3.up, Rgb(0.88f, 0.84f, 0.76f), Own);
                    const int points = 30;
                    for (var j = 0; j < 3; j++)
                    for (var i = 0; i < points; i++)
                    {
                        var a = i * Circle / points;
                        var ray = Ray(a);
                        // Five petals pressed into the disc.
                        var petal = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f)), 3f);
                        var c = Color.Lerp(Rgb(0.95f, 0.91f, 0.83f), Rgb(0.68f, 0.58f, 0.50f), j == 0 ? petal * 0.9f : j == 1 ? petal * 0.35f : 0.12f);
                        b.Add(ray * new[] { 0.026f, 0.042f, 0.062f }[j] + Vector3.up * new[] { 0.018f, 0.013f, 0.0f }[j], (Vector3.up + ray * (0.15f + 0.3f * j)).normalized, c, Own);
                        int p = hub + 1 + j * points + i, q = hub + 1 + j * points + (i + 1) % points;
                        if (j == 0) Face(b, hub, q, p);
                        else
                        {
                            Face(b, p - points, q - points, p);
                            Face(b, p, q - points, q);
                        }
                    }
                    break;
                }
            }

            return StylizedTree.Finish(b, name);
        }

        /// <summary>One valve of a shell, dome up: ribs that open from the hinge like a fan.</summary>
        private static void Valve(Builder b, Vector3 hinge, Quaternion turn, float size, int ribs, float dome, Color pale, Color deep, float relief)
        {
            var columns = ribs * 2;
            const int rows = 6;
            var start = b.Vertices.Count;
            Vector3 Point(float s, float t)
            {
                var a = Mathf.Lerp(-1.18f, 1.18f, s);
                var rib = 1f + relief * 0.35f * Mathf.Cos(s * ribs * Circle) * t;
                var reach = size * 2f * t * (0.80f + 0.20f * Mathf.Cos(a)) * rib;
                var height = size * dome * Mathf.Sin(Mathf.Clamp01(t * 0.92f + 0.05f) * Mathf.PI) * Mathf.Cos(a * 0.8f) + size * relief * 0.9f * Mathf.Cos(s * ribs * Circle) * t * (1.1f - t);
                return hinge + turn * new Vector3(Mathf.Sin(a) * reach, height + 0.002f, Mathf.Cos(a) * reach - size);
            }

            for (var j = 0; j <= rows; j++)
            for (var i = 0; i <= columns; i++)
            {
                float s = i / (float)columns, t = 0.04f + 0.96f * j / rows;
                var du = Point(Mathf.Min(1f, s + 0.02f), t) - Point(Mathf.Max(0f, s - 0.02f), t);
                var dv = Point(s, t + 0.03f) - Point(s, t - 0.03f);
                var n = Vector3.Cross(dv, du).normalized;
                if (n.y < 0f) n = -n;
                var ring = 0.5f + 0.5f * Mathf.Sin(t * 19f);
                var c = Color.Lerp(pale, deep, Mathf.Clamp01((1f - t) * 0.5f + ring * 0.32f + (i % 2) * 0.22f));
                b.Add(Point(s, t), n, c, Own);
                if (i == 0 || j == 0) continue;
                var k = start + j * (columns + 1) + i;
                Both(b, k, k - 1, k - columns - 2);
                Both(b, k, k - columns - 2, k - columns - 1);
            }
        }

        /// <summary>A starfish (variants 0..1) with one arm bent: ridged arms, a row of pale beads down each.</summary>
        private static Mesh Starfish(string name, int variant)
        {
            var b = new Builder();
            var body = variant == 0 ? Rgb(0.93f, 0.52f, 0.20f) : Rgb(0.63f, 0.42f, 0.66f);
            var under = body * 0.62f;
            under.a = 0f;
            var bead = variant == 0 ? Rgb(1f, 0.86f, 0.60f) : Rgb(0.94f, 0.82f, 0.93f);
            var top = b.Add(Vector3.up * 0.034f, Vector3.up, Color.Lerp(body, bead, 0.35f), Own);
            const float reach = 0.15f;
            for (var i = 0; i < 5; i++)
            {
                var a = i * Circle / 5f;
                var bend = new[] { 0.25f, -0.1f, 0.5f, 0.05f, -0.32f }[i];
                var last = 0;
                const int steps = 6;
                for (var j = 0; j <= steps; j++)
                {
                    var t = j / (float)steps;
                    var ray = Ray(a + bend * t * t * 0.7f);
                    var side = Vector3.Cross(Vector3.up, ray);
                    var p = ray * (reach * (0.16f + 0.84f * t));
                    var half = Mathf.Lerp(0.036f, 0.007f, Mathf.Pow(t, 0.8f));
                    var high = Mathf.Lerp(0.031f, 0.008f, t);
                    var k = b.Add(p - side * half, (Vector3.up * 0.5f - side).normalized, under, Own);
                    b.Add(p - side * (half * 0.55f) + Vector3.up * (high * 0.75f), (Vector3.up - side * 0.6f).normalized, body, Own);
                    b.Add(p + Vector3.up * high, Vector3.up, j % 2 == 0 ? Color.Lerp(body, bead, 0.75f) : body * 1.06f, Own);
                    b.Add(p + side * (half * 0.55f) + Vector3.up * (high * 0.75f), (Vector3.up + side * 0.6f).normalized, body, Own);
                    b.Add(p + side * half, (Vector3.up * 0.5f + side).normalized, under, Own);
                    if (j == 0) { Both(b, top, k + 1, k + 2); Both(b, top, k + 2, k + 3); Both(b, top, k, k + 1); Both(b, top, k + 3, k + 4); }
                    else
                        for (var s = 0; s < 4; s++)
                        {
                            Both(b, last + s, k + s, k + s + 1);
                            Both(b, last + s, k + s + 1, last + s + 1);
                        }
                    last = k;
                }
            }

            return StylizedTree.Finish(b, name);
        }

        // ---------------------------------------------------------------- rock of the points

        /// <summary>
        /// Blocks rounded by the sea (variants 0..3): one great smooth mass, split here and there along a clean joint, with
        /// smaller ones leaning on it. Dark and slick at the foot, pale and dry above. Its grain is that of the other boulders.
        /// </summary>
        private static Mesh Boulder(string name, int variant, bool far)
        {
            var b = new Builder();
            var parts = new[]
            {
                new[] { (new Vector3(0f, 0.55f, 0f), new Vector3(1.25f, 0.95f, 1.05f)), (new Vector3(1.15f, 0.2f, 0.5f), new Vector3(0.62f, 0.5f, 0.55f)) },
                new[] { (new Vector3(0f, 0.75f, 0f), new Vector3(1.0f, 1.25f, 0.95f)), (new Vector3(-0.85f, 0.25f, 0.55f), new Vector3(0.72f, 0.55f, 0.66f)), (new Vector3(0.75f, 0.1f, -0.75f), new Vector3(0.5f, 0.42f, 0.5f)) },
                new[] { (new Vector3(0f, 0.3f, 0f), new Vector3(1.5f, 0.72f, 1.2f)) },
                new[] { (new Vector3(-0.35f, 0.45f, 0f), new Vector3(1.0f, 0.86f, 1.05f)), (new Vector3(0.72f, 0.4f, 0.2f), new Vector3(0.8f, 0.78f, 0.86f)), (new Vector3(0.1f, 1.18f, 0.05f), new Vector3(0.72f, 0.5f, 0.66f)) }
            }[variant % 4];
            for (var k = 0; k < parts.Length; k++)
            {
                var (at, size) = parts[k];
                var seed = 8700 + variant * 41 + k * 7;
                var rng = new Random(seed);
                var turn = Quaternion.Euler(Roll(rng, -12f, 12f), Roll(rng, 0f, 360f), Roll(rng, -12f, 12f));
                var cuts = new Vector3[3];
                var depths = new float[3];
                for (var c = 0; c < 3; c++)
                {
                    cuts[c] = (Ray(Roll(rng, 0f, Circle)) + Vector3.up * Roll(rng, -0.2f, 0.7f)).normalized;
                    depths[c] = Roll(rng, 0.80f, 0.94f);
                }

                var sphere = StylizedTree.UnitSphere(far ? 2 : k == 0 || variant == 3 ? 4 : 3);
                var local = new Vector3[sphere.Vertices.Count];
                for (var v = 0; v < local.Length; v++)
                {
                    var u = sphere.Vertices[v];
                    // Between a ball and a box: corners long worn away, still a block and not a pebble.
                    var box = Mathf.Pow(Mathf.Pow(Mathf.Abs(u.x), 2.7f) + Mathf.Pow(Mathf.Abs(u.y), 2.7f) + Mathf.Pow(Mathf.Abs(u.z), 2.7f), -1f / 2.7f);
                    var p = u * box * (0.90f + 0.22f * (StylizedTree.Noise(u * 1.5f + Vector3.one * seed) - 0.5f) + 0.07f * (StylizedTree.Noise(u * 4.1f + Vector3.one * (seed + 3)) - 0.5f));
                    for (var c = 0; c < 3; c++)
                    {
                        var over = Vector3.Dot(p, cuts[c]) - depths[c];
                        if (over > 0f) p -= cuts[c] * (over * 0.85f);
                    }
                    local[v] = turn * Vector3.Scale(p, size);
                }

                var normals = new Vector3[local.Length];
                for (var t = 0; t < sphere.Triangles.Count; t += 3)
                {
                    int i0 = sphere.Triangles[t], i1 = sphere.Triangles[t + 1], i2 = sphere.Triangles[t + 2];
                    var face = Vector3.Cross(local[i1] - local[i0], local[i2] - local[i0]);
                    if (Vector3.Dot(face, local[i0] + local[i1] + local[i2]) < 0f) face = -face;
                    normals[i0] += face;
                    normals[i1] += face;
                    normals[i2] += face;
                }

                var start = b.Vertices.Count;
                var center = new Vector4(at.x, at.y, at.z, 1f);
                for (var v = 0; v < local.Length; v++)
                {
                    var p = at + local[v];
                    var n = normals[v].normalized;
                    var high = Mathf.Clamp01((p.y + 0.1f) / 1.5f);
                    var streak = StylizedTree.Noise(new Vector3(p.x * 3f, p.y * 0.7f, p.z * 3f) + Vector3.one * seed) - 0.5f;
                    var c = Color.Lerp(Rgb(0.30f, 0.31f, 0.30f), Rgb(0.52f, 0.49f, 0.45f), Mathf.SmoothStep(0f, 1f, high * 2.2f + streak * 0.35f)) * (1f + streak * 0.14f);
                    c.a = 0f;
                    b.Add(p, n, c, center, new Vector2(0f, -4f));
                }

                for (var t = 0; t < sphere.Triangles.Count; t += 3)
                    b.Tri(start + sphere.Triangles[t], start + sphere.Triangles[t + 1], start + sphere.Triangles[t + 2], at);
            }

            return StylizedTree.Finish(b, name);
        }
    }
}
