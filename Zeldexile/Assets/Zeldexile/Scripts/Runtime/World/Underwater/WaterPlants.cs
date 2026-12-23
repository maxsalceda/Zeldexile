using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Region;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Underwater
{
    /// <summary>
    /// What grows and lies on the bed of a lake, built in code: Brazilian water plants in clumps, freshwater sponges,
    /// drowned trees and quartz. Leaves are single sheets drawn from both sides; the alpha of the vertices is how much
    /// the current moves them (Foliage.cginc, ZxCurrent). Origins at the root.
    /// </summary>
    internal static class WaterPlants
    {
        private const float Circle = 2f * Mathf.PI;

        private static Vector3 Ray(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        private static float Roll(int seed, int n) => RegionMath.Hash01(seed, n);

        private static void Sheet(Builder b, int a, int c, int d)
        {
            b.Triangles.Add(a);
            b.Triangles.Add(c);
            b.Triangles.Add(d);
        }

        /// <summary>How a plant of whorled leaves looks: elodea, cabomba, stonewort.</summary>
        private struct Whorled
        {
            public int Seed, Stems, Leaves;
            public float Height, Spread, Step, Leaf, Width, Droop, Bush;
            public Color Low, High, Tip;
        }

        /// <summary>Elódea: tall leafy cords that reach for the light.</summary>
        internal static Mesh Elodea(int variant, bool far) => Whorls(new Whorled
        {
            Seed = 4100 + variant * 31, Stems = 6 + variant, Leaves = 5, Height = 3.1f - variant * 0.5f, Spread = 0.36f, Step = 0.050f,
            Leaf = 0.092f, Width = 0.030f, Droop = 0.42f, Bush = 0.55f,
            Low = new Color(0.10f, 0.27f, 0.13f), High = new Color(0.32f, 0.66f, 0.20f), Tip = new Color(0.72f, 0.92f, 0.34f)
        }, far, "elodea");

        /// <summary>Cabomba: short feathery plumes, some of them wine red.</summary>
        internal static Mesh Cabomba(int variant, bool far) => Whorls(new Whorled
        {
            Seed = 4300 + variant * 17, Stems = 9, Leaves = 8, Height = 1.15f, Spread = 0.30f, Step = 0.052f,
            Leaf = 0.150f, Width = 0.020f, Droop = 0.62f, Bush = 0.85f,
            Low = variant == 0 ? new Color(0.12f, 0.34f, 0.20f) : new Color(0.33f, 0.12f, 0.16f),
            High = variant == 0 ? new Color(0.36f, 0.72f, 0.28f) : new Color(0.80f, 0.24f, 0.26f),
            Tip = variant == 0 ? new Color(0.80f, 0.95f, 0.45f) : new Color(1.00f, 0.52f, 0.40f)
        }, far, "cabomba");

        /// <summary>Carofícea (stonewort): a low brittle carpet, the plant that goes deepest.</summary>
        internal static Mesh Stonewort(bool far) => Whorls(new Whorled
        {
            Seed = 4500, Stems = 13, Leaves = 6, Height = 0.42f, Spread = 0.62f, Step = 0.052f,
            Leaf = 0.095f, Width = 0.013f, Droop = 0.95f, Bush = 0.80f,
            Low = new Color(0.20f, 0.32f, 0.20f), High = new Color(0.48f, 0.66f, 0.38f), Tip = new Color(0.78f, 0.88f, 0.58f)
        }, far, "carofícea");

        /// <summary>The stem itself, as two crossed threads.</summary>
        private static void Cord(Builder b, System.Func<float, Vector3> at, System.Func<float, Color> tint, float half, int rows, float turn)
        {
            for (var k = 0; k < 2; k++)
            {
                var side = Ray(turn + k * 1.571f) * half;
                for (var j = 0; j <= rows; j++)
                {
                    var t = (float)j / rows;
                    var c = tint(t) * 0.85f;
                    c.a = 1f;
                    var a = b.Add(at(t) - side, Vector3.up, c, Vector4.zero);
                    b.Add(at(t) + side, Vector3.up, c, Vector4.zero);
                    if (j == 0) continue;
                    Sheet(b, a - 2, a, a - 1);
                    Sheet(b, a - 1, a, a + 1);
                }
            }
        }

        private static Mesh Whorls(Whorled w, bool far, string name)
        {
            var b = new Builder();
            for (var s = 0; s < w.Stems; s++)
            {
                float R(int n) => Roll(w.Seed, s * 40 + n);
                var foot = Ray(s * 2.4f + R(0)) * (w.Spread * Mathf.Sqrt((s + 0.3f) / w.Stems));
                var height = w.Height * Mathf.Lerp(0.55f, 1f, R(1));
                var lean = Ray(s * 2.4f + R(2) * 2f) * (height * Mathf.Lerp(0.05f, 0.22f, R(3)));
                Vector3 At(float t) => foot + lean * (t * t) + Vector3.up * (height * t - 0.06f);
                var bright = Mathf.Lerp(0.86f, 1.12f, R(4));
                Color Tint(float t)
                {
                    var c = t < 0.8f ? Color.Lerp(w.Low, w.High, t / 0.8f) : Color.Lerp(w.High, w.Tip, (t - 0.8f) / 0.2f);
                    c *= bright;
                    c.a = 1f;
                    return c;
                }

                // From afar one large leaf stands for several: the cord keeps its feathery edge and its density.
                var step = far ? Mathf.Max(w.Step * 3.4f, height / 20f) : w.Step;
                var leaves = far ? 3 : w.Leaves;
                float leaf = far ? w.Leaf * 1.30f : w.Leaf, width = far ? w.Leaf * 0.62f : w.Width;
                Cord(b, At, Tint, far ? 0.012f : 0.006f, far ? 5 : 10, s * 1.3f);
                var whorls = Mathf.Max(3, Mathf.RoundToInt(height / step));
                for (var j = 0; j <= whorls; j++)
                {
                    var t = (float)j / whorls;
                    var centre = At(t);
                    var size = leaf * Mathf.Lerp(1f, 1f - w.Bush * 0.62f, t * t) * (j == 0 ? 0.5f : 1f) * (0.88f + 0.24f * Roll(w.Seed + 5, s * 97 + j));
                    // The last whorls close into a bud.
                    var lift = Mathf.Lerp(w.Droop, 1.9f, Mathf.InverseLerp(0.90f, 1f, t)) + (far ? 0.35f : 0f);
                    var c = Tint(t);
                    var tip = Color.Lerp(c, w.Tip, 0.35f);
                    var dark = c * (far ? 0.80f : 0.66f);
                    tip.a = dark.a = 1f;
                    for (var k = 0; k < leaves; k++)
                    {
                        // Each whorl turns against the one below and no two leaves reach alike, so no star shows from above.
                        var a = k * Circle / leaves + j * 2.399f + s;
                        var dir = Ray(a);
                        var side = Vector3.Cross(dir, Vector3.up) * (width * 0.5f);
                        var reach = (dir + Vector3.up * (lift + 0.35f * Mathf.Sin(a * 3f + j))).normalized * size;
                        var n = (Vector3.up * 0.9f + dir * 0.55f).normalized;
                        var root = b.Add(centre - side, n, dark, Vector4.zero);
                        b.Add(centre + side, n, dark, Vector4.zero);
                        b.Add(centre + reach, n, tip, Vector4.zero);
                        Sheet(b, root, root + 1, root + 2);
                    }
                }
            }
            return StylizedTree.Finish(b, name + (far ? "_lod" : ""));
        }

        /// <summary>Valisnéria: a tuft of long ribbons, the grass of the lake.</summary>
        internal static Mesh Ribbons(int variant, bool far)
        {
            var b = new Builder();
            var seed = 4700 + variant * 13;
            int blades = far ? 12 : 19, rows = far ? 3 : 7;
            for (var i = 0; i < blades; i++)
            {
                float R(int n) => Roll(seed, i * 20 + n);
                var dir = Ray(i * 2.4f + R(0));
                var side = Vector3.Cross(dir, Vector3.up);
                var foot = Ray(i * 2.4f) * (0.20f * Mathf.Sqrt(i / (float)blades));
                float height = (variant == 0 ? 0.85f : 1.45f) * Mathf.Lerp(0.55f, 1.1f, R(1)), curl = 0.18f + 0.55f * R(2);
                var low = new Color(0.13f, 0.33f, 0.16f);
                var high = Color.Lerp(new Color(0.36f, 0.70f, 0.24f), new Color(0.72f, 0.82f, 0.30f), R(3));
                for (var j = 0; j <= rows; j++)
                {
                    var t = (float)j / rows;
                    var at = foot + dir * (curl * height * t * t * t) + Vector3.up * (height * (t - 0.22f * curl * t * t * t) - 0.05f)
                             + side * (Mathf.Sin(t * 5f + i) * 0.03f * t);
                    var half = (far ? 0.024f : 0.019f) * (1f - 0.75f * t * t * t);
                    var n = (Vector3.up * (0.5f + t) + dir * 0.6f).normalized;
                    var c = Color.Lerp(low, high, t);
                    c.a = 1f;
                    var a = b.Add(at - side * half, (n - side * 0.35f).normalized, c, Vector4.zero);
                    b.Add(at + side * half, (n + side * 0.35f).normalized, c * new Color(0.88f, 0.88f, 0.88f, 1f), Vector4.zero);
                    if (j == 0) continue;
                    Sheet(b, a - 2, a, a - 1);
                    Sheet(b, a - 1, a, a + 1);
                }
            }
            return StylizedTree.Finish(b, "valisneria_" + variant + (far ? "_lod" : ""));
        }

        /// <summary>Espada-d'água: a rosette of broad folded leaves on long stalks.</summary>
        internal static Mesh Sword(int variant, bool far)
        {
            var b = new Builder();
            var seed = 4900 + variant * 11;
            int leaves = far ? 7 : 13, rows = far ? 4 : 8;
            for (var i = 0; i < leaves; i++)
            {
                float R(int n) => Roll(seed, i * 20 + n);
                var inner = (float)i / leaves;
                var dir = Ray(i * 2.4f + R(0) * 0.6f);
                var side = Vector3.Cross(dir, Vector3.up);
                float length = Mathf.Lerp(0.78f, 1.08f, R(1)) * Mathf.Lerp(0.8f, 1.1f, inner), open = Mathf.Lerp(0.95f, 0.28f, inner);
                var low = new Color(0.12f, 0.30f, 0.14f);
                var high = Color.Lerp(new Color(0.24f, 0.60f, 0.22f), new Color(0.70f, 0.42f, 0.24f), variant == 1 && inner > 0.55f ? 0.75f : R(2) * 0.25f);
                for (var j = 0; j <= rows; j++)
                {
                    var t = (float)j / rows;
                    var at = dir * (length * open * (0.25f * t + 0.75f * t * t)) + Vector3.up * (length * (t * (1.25f - open * 0.35f) - open * 0.42f * t * t * t) - 0.04f);
                    // A stalk, then the blade: widest a third of the way up it.
                    var blade = Mathf.InverseLerp(0.30f, 1f, t);
                    var half = t < 0.30f ? 0.012f : 0.012f + 0.092f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(blade, 0.72f))), 0.85f) * (1f - 0.2f * blade);
                    var n = (Vector3.up + dir * (0.8f * t - 0.5f)).normalized;
                    var c = Color.Lerp(low, high, Mathf.Clamp01(t * 1.4f));
                    c.a = Mathf.Lerp(0.2f, 0.8f, t);
                    var edge = c * 1.14f;
                    edge.a = c.a;
                    var wave = Vector3.up * (Mathf.Sin(t * 9f + i * 2f) * 0.010f);
                    var a = b.Add(at - side * half + wave, (n - side * 0.45f).normalized, edge, Vector4.zero);
                    b.Add(at - Vector3.up * half * 0.42f, n, c * new Color(0.8f, 0.8f, 0.8f, 1f), Vector4.zero);
                    b.Add(at + side * half - wave, (n + side * 0.45f).normalized, edge, Vector4.zero);
                    if (j == 0) continue;
                    for (var k = 0; k < 2; k++)
                    {
                        Sheet(b, a - 3 + k, a + k, a - 2 + k);
                        Sheet(b, a - 2 + k, a + k, a + 1 + k);
                    }
                }
            }
            return StylizedTree.Finish(b, "espada_" + variant + (far ? "_lod" : ""));
        }

        /// <summary>Cauxi, the freshwater sponge of the flooded forests: soft fingers and crusts with dark mouths.</summary>
        internal static Mesh Sponge(int variant)
        {
            var b = new Builder();
            var ball = StylizedTree.UnitSphere(2);
            var seed = 5100 + variant * 7;
            var skin = variant == 0 ? new Color(0.72f, 0.78f, 0.26f) : variant == 1 ? new Color(0.86f, 0.58f, 0.24f) : new Color(0.62f, 0.70f, 0.56f);
            for (var i = 0; i < 6; i++)
            {
                float R(int n) => Roll(seed, i * 20 + n);
                var tall = variant == 2 ? 0.10f : Mathf.Lerp(0.14f, 0.42f, R(0));
                var wide = variant == 2 ? Mathf.Lerp(0.14f, 0.26f, R(1)) : Mathf.Lerp(0.07f, 0.12f, R(1));
                var foot = Ray(i * 2.4f + R(2)) * (0.25f * Mathf.Sqrt(i / 6f) * (variant == 2 ? 1.3f : 1f));
                var lean = Ray(i * 2.4f) * (0.25f * R(3));
                var first = b.Vertices.Count;
                foreach (var v in ball.Vertices)
                {
                    // A finger: swollen near the top, with a sunken mouth.
                    var h = v.y * 0.5f + 0.5f;
                    var mouth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.86f, 0.99f, v.y));
                    var girth = wide * (0.72f + 0.42f * h) * (1f + 0.10f * Mathf.Sin(v.x * 9f + i) * Mathf.Sin(v.z * 8f + v.y * 6f));
                    var p = foot + new Vector3(v.x * girth, tall * h - 0.03f - mouth * tall * 0.24f, v.z * girth) + lean * (h * h * tall);
                    var c = Color.Lerp(skin * 0.55f, skin * 1.12f, h) * Mathf.Lerp(1f, 0.34f, mouth);
                    c.a = 0f;
                    b.Add(p, v, c, Vector4.zero);
                }
                for (var t = 0; t < ball.Triangles.Count; t += 3)
                    b.Tri(first + ball.Triangles[t], first + ball.Triangles[t + 1], first + ball.Triangles[t + 2], foot + Vector3.up * tall * 0.4f);
            }
            return StylizedTree.Finish(b, "cauxi_" + variant);
        }

        /// <summary>A tree of the forest the lake covered: bare, broken, hung with slimy threads. About 10 m tall.</summary>
        internal static Mesh DrownedTree(int variant, bool far)
        {
            var b = new Builder();
            var seed = 5300 + variant * 23;
            float R(int n) => Roll(seed, n);
            var wood = new Color(0.36f, 0.31f, 0.24f);
            var slime = new Color(0.27f, 0.42f, 0.20f);
            var sides = far ? 5 : 9;

            void Tube(Vector3 from, Vector3 to, Vector3 bow, float r0, float r1, int rows, int round, bool snapped)
            {
                var start = b.Vertices.Count;
                var axis = (to - from).normalized;
                var x = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var z = Vector3.Cross(x, axis);
                for (var j = 0; j <= rows; j++)
                {
                    var t = (float)j / rows;
                    var at = Vector3.Lerp(from, to, t) + bow * (4f * t * (1f - t));
                    var r = Mathf.Lerp(r0, r1, Mathf.Pow(t, 0.8f));
                    for (var i = 0; i < round; i++)
                    {
                        var a = i * Circle / round;
                        var n = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                        var groove = 1f + 0.13f * Mathf.Sin(a * 3f + t * 5f + variant) + 0.06f * Mathf.Sin(a * 5f - t * 9f);
                        // Torn ends stand up in splinters.
                        var tear = snapped && j == rows ? axis * (r1 * 2.4f * Roll(seed + 7, i + start)) : Vector3.zero;
                        var green = Mathf.Clamp01(n.y * 0.7f + 0.25f + 0.3f * Mathf.Sin(at.y * 1.7f + a));
                        var c = Color.Lerp(wood, slime, green * 0.62f) * Mathf.Lerp(0.78f, 1.12f, Roll(seed + 3, i * 7 + j));
                        c.a = 0f;
                        b.Add(at + n * (r * groove) + tear, n, c, Vector4.zero, new Vector2(0f, -3f));
                        if (j == 0) continue;
                        int p = start + j * round + i, q = start + j * round + (i + 1) % round;
                        Sheet(b, p - round, p, q);
                        Sheet(b, p - round, q, q - round);
                    }
                }
            }

            void Threads(Vector3 at, int count, int salt)
            {
                for (var i = 0; i < count; i++)
                {
                    float L(int n) => Roll(seed + salt, i * 9 + n);
                    var side = Ray(L(0) * Circle);
                    var foot = at + Ray(L(1) * Circle) * 0.12f;
                    var drop = Mathf.Lerp(0.35f, 1.15f, L(2));
                    var first = b.Vertices.Count;
                    for (var j = 0; j <= 3; j++)
                    {
                        var t = j / 3f;
                        var c = Color.Lerp(slime * 0.9f, new Color(0.56f, 0.70f, 0.32f), t);
                        c.a = t * 0.34f;
                        var half = 0.045f * (1f - t * 0.8f);
                        var p = foot - Vector3.up * (drop * t) + side * (0.1f * t * t);
                        b.Add(p - side * half, side * 0.3f + Vector3.up, c, Vector4.zero);
                        b.Add(p + side * half, side * 0.3f + Vector3.up, c, Vector4.zero);
                        if (j == 0) continue;
                        var a = first + j * 2;
                        Sheet(b, a - 2, a, a - 1);
                        Sheet(b, a - 1, a, a + 1);
                    }
                }
            }

            var height = 9.2f + 2.6f * R(0);
            var lean = Ray(R(1) * Circle) * (0.9f * R(2));
            var bow = Ray(R(3) * Circle) * 0.35f;
            Vector3 Trunk(float t) => lean * t + bow * (4f * t * (1f - t)) + Vector3.up * (height * t - 0.6f);
            Tube(Trunk(0f), Trunk(1f), bow, 0.40f, 0.13f, far ? 4 : 10, sides, true);
            // Roots grip the bed.
            for (var i = 0; i < (far ? 3 : 6); i++)
            {
                var dir = Ray(i * Circle / (far ? 3f : 6f) + R(4 + i));
                Tube(Vector3.up * 0.35f + dir * 0.18f, dir * Mathf.Lerp(0.9f, 1.5f, R(12 + i)) - Vector3.up * 0.35f, Vector3.up * 0.16f, 0.20f, 0.05f, 3, far ? 3 : 5, false);
            }
            var limbs = 6 + variant;
            for (var i = 0; i < limbs; i++)
            {
                var t = Mathf.Lerp(0.36f, 0.95f, (i + 0.5f * R(20 + i)) / limbs);
                var from = Trunk(t);
                var dir = Ray(i * 2.4f + R(30 + i));
                var length = Mathf.Lerp(2.6f, 1.0f, t) * Mathf.Lerp(0.55f, 1.15f, R(40 + i));
                var to = from + dir * length + Vector3.up * (length * Mathf.Lerp(0.15f, 0.75f, R(50 + i)));
                var thick = Mathf.Lerp(0.15f, 0.07f, t);
                Tube(from, to, Vector3.down * 0.12f * length, thick, thick * 0.35f, far ? 2 : 4, far ? 3 : 6, true);
                if (!far)
                {
                    var fork = Vector3.Lerp(from, to, 0.6f) - Vector3.up * 0.10f * length;
                    var other = Ray(i * 2.4f + R(30 + i) + (R(60 + i) > 0.5f ? 0.9f : -0.9f));
                    Tube(fork, fork + other * (length * 0.45f) + Vector3.up * (length * 0.30f), Vector3.zero, thick * 0.5f, thick * 0.18f, 2, 4, true);
                    Threads(Vector3.Lerp(from, to, 0.45f) - Vector3.up * 0.10f * length, 2, 70 + i);
                    Threads(Vector3.Lerp(from, to, 0.85f), 3, 90 + i);
                }
            }
            return StylizedTree.Finish(b, "afogada_" + variant + (far ? "_lod" : ""));
        }

        /// <summary>A cluster of quartz: six-sided points of clear stone. Alpha is how brightly each spot burns.</summary>
        internal static Mesh Quartz(int variant)
        {
            var b = new Builder();
            var seed = 5500 + variant * 19;
            var points = 7 + variant * 2;
            for (var i = 0; i < points; i++)
            {
                float R(int n) => Roll(seed, i * 20 + n);
                var main = i == 0;
                var dir = (Vector3.up * (main ? 2.6f : 1f) + Ray(i * 2.4f + R(0)) * (main ? 0.4f * R(1) : Mathf.Lerp(0.35f, 1.1f, R(1)))).normalized;
                var length = main ? 1.75f : Mathf.Lerp(0.45f, 1.25f, R(2));
                var radius = length * Mathf.Lerp(0.10f, 0.15f, R(3));
                var foot = Ray(i * 2.4f) * (main ? 0f : 0.24f + 0.2f * R(4)) - dir * 0.18f;
                var x = Vector3.Cross(dir, Vector3.right).normalized;
                var z = Vector3.Cross(x, dir);
                var spin = R(5) * Circle;
                Vector3 Corner(int k, float at, float r) => foot + dir * at + (x * Mathf.Cos(k * Circle / 6f + spin) + z * Mathf.Sin(k * Circle / 6f + spin)) * r;
                var shoulder = length * Mathf.Lerp(0.68f, 0.84f, R(6));
                var tip = foot + dir * length + x * (radius * 0.3f * (R(7) - 0.5f));
                for (var k = 0; k < 6; k++)
                {
                    void Face(float burn, params Vector3[] p)
                    {
                        var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                        var out_ = (p[0] + p[1] + p[2]) / 3f - (foot + dir * shoulder * 0.6f);
                        if (Vector3.Dot(n, out_) < 0f) n = -n;
                        var first = b.Vertices.Count;
                        for (var q = 0; q < p.Length; q++)
                        {
                            var h = Mathf.Clamp01(Vector3.Dot(p[q] - foot, dir) / length);
                            b.Add(p[q], n, new Color(h, R(8), burn, Mathf.Lerp(0.25f, 1f, h)), Vector4.zero);
                        }
                        b.Tri(first, first + 1, first + 2, foot + dir * shoulder * 0.6f);
                        if (p.Length == 4) b.Tri(first, first + 2, first + 3, foot + dir * shoulder * 0.6f);
                    }

                    var tone = Roll(seed + 5, i * 7 + k);
                    Face(tone, Corner(k, 0f, radius * 0.86f), Corner(k + 1, 0f, radius * 0.86f), Corner(k + 1, shoulder, radius), Corner(k, shoulder, radius));
                    Face(tone * 0.7f + 0.3f, Corner(k, shoulder, radius), Corner(k + 1, shoulder, radius), tip);
                }
            }
            return StylizedTree.Finish(b, "quartzo_" + variant);
        }
    }
}
