using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Plants that are a stem and a head of long leaves: the coconut palm of the lake shore, the buriti with its fans,
    /// the slender juçara of the old forest, the banana plant, the tree fern and the bamboo clump. Every leaf is one
    /// painted ribbon ("palmas", Tools/Arvores/pintar_flora.py) folded along its midrib, so it never shows as a flat
    /// card from the side; past the textured range it becomes a plain blade of the same reach. Every level draws the
    /// same random numbers, so a leaf keeps its place when the version changes.
    /// </summary>
    public static partial class StylizedTree
    {
        // Paintings of "palmas": upright strips of an eighth of the width, and one square split in two.
        private static readonly Rect CocoA = new Rect(0f, 0f, 0.125f, 1f), CocoB = new Rect(0.125f, 0f, 0.125f, 1f);
        private static readonly Rect FineFrond = new Rect(0.25f, 0f, 0.125f, 1f), FernFrond = new Rect(0.375f, 0f, 0.125f, 1f);
        private static readonly Rect FanLeaf = new Rect(0.5f, 0.5f, 0.25f, 0.5f), CaneLeaves = new Rect(0.5f, 0f, 0.25f, 0.5f);
        private static readonly Rect BananaA = new Rect(0.75f, 0f, 0.125f, 1f), BananaB = new Rect(0.875f, 0f, 0.125f, 1f);

        private struct Greens
        {
            public Color Dark, Mid, Light;
            public Greens(Color dark, Color mid, Color light) { Dark = dark; Mid = mid; Light = light; }
        }

        /// <summary>
        /// One long leaf from its foot: it leaves at an angle above the horizon (rise), bends down along its length
        /// (droop) and its two halves hang from the midrib (fold). All angles in radians.
        /// </summary>
        private static void Frond(Builder b, Level level, Vector3 foot, Vector3 outward, float rise, float droop, float length, float width, float fold,
            Rect uv, Greens g, Vector3 heart, float lit, float roll)
        {
            var side = Vector3.Cross(Vector3.up, outward).normalized;
            Vector3 Dir(float t)
            {
                var a = rise - droop * Mathf.Pow(t, 1.4f);
                return outward * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
            }

            if (level >= Level.Far)
            {
                // A plain blade bent once and folded like a roof, so it has a face to every side. Fewer of them
                // stand for the whole head further away: each is wider there.
                var mid = foot + Dir(0.2f) * (length * 0.45f);
                var tip = mid + Dir(0.75f) * (length * 0.5f);
                var whole = new Vector4(heart.x, heart.y, heart.z, 1f);
                var up = Vector3.Cross(Dir(0.4f), side).normalized;
                var away = (mid - heart).normalized * 0.5f;
                var wide = width * (level == Level.Far ? 0.62f : 0.95f);
                var eave = up * (wide * Mathf.Max(0.35f, Mathf.Sin(fold)));
                var tone = Shade(g.Dark, g.Mid, g.Light, lit + 0.1f);
                var shade = Shade(g.Dark, g.Mid, g.Light, lit - 0.12f);
                var k = b.Add(foot, (up + away).normalized, shade, whole, new Vector2(lit, -1f));
                b.Add(mid - side * wide - eave, (up - side * 0.7f + away).normalized, shade, whole, new Vector2(lit, -1f));
                b.Add(mid, (up + away).normalized, tone, whole, new Vector2(lit, -1f));
                b.Add(mid + side * wide - eave, (up + side * 0.7f + away).normalized, shade, whole, new Vector2(lit, -1f));
                b.Add(tip, (up + away).normalized, Shade(g.Dark, g.Mid, g.Light, lit + 0.2f), whole, new Vector2(lit, -1f));
                b.Triangles.Add(k); b.Triangles.Add(k + 1); b.Triangles.Add(k + 2);
                b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 3);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 4); b.Triangles.Add(k + 2);
                b.Triangles.Add(k + 2); b.Triangles.Add(k + 4); b.Triangles.Add(k + 3);
                return;
            }

            var segments = level == Level.Close ? 7 : level == Level.Near ? 5 : 3;
            var center = new Vector4(foot.x, foot.y, foot.z, 0f);
            var kind = 1f + roll * 0.99f;
            float cos = Mathf.Cos(fold), sin = Mathf.Sin(fold);
            var start = b.Vertices.Count;
            var p = foot;
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                if (i > 0) p += Dir((i - 0.5f) / segments) * (length / segments);
                var dir = Dir(t);
                var up = Vector3.Cross(dir, side).normalized;
                var away = (p - heart).normalized;
                var v = Mathf.Lerp(uv.yMin, uv.yMax, Mathf.Lerp(0.01f, 0.99f, t));
                var tip = 0.2f + 0.8f * t;
                for (var s = -1; s <= 1; s++)
                {
                    var at = p + side * (s * width * 0.5f * cos) - up * (Mathf.Abs(s) * width * 0.5f * sin);
                    var n = (up + side * (s * sin * 0.8f) + away * 0.35f).normalized;
                    var light = Mathf.Clamp01(lit + 0.24f * t + up.y * 0.10f - Mathf.Abs(s) * 0.05f);
                    var c = Shade(g.Dark, g.Mid, g.Light, light);
                    c.a = Mathf.Lerp(0.5f, 1f, t);
                    b.Add(at, n, c, center, new Vector2(light, -1f), new Vector4(Mathf.Lerp(uv.xMin, uv.xMax, 0.5f + s * 0.49f), v, tip, kind));
                }
            }

            for (var i = 0; i < segments; i++)
            {
                var k = start + i * 3;
                b.Triangles.Add(k); b.Triangles.Add(k + 3); b.Triangles.Add(k + 1);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 3); b.Triangles.Add(k + 4);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 4); b.Triangles.Add(k + 2);
                b.Triangles.Add(k + 2); b.Triangles.Add(k + 4); b.Triangles.Add(k + 5);
            }
        }

        /// <summary>A painted card that grows from its foot, bowed along its length; far away, a plain kite of the same reach.</summary>
        private static void Card(Builder b, Level level, Vector3 foot, Vector3 grow, Vector3 face, float length, float width, float bow, Rect uv, Greens g,
            Vector3 heart, float lit, float roll, float inset = 0f)
        {
            var across = Vector3.Cross(face, grow).normalized;
            if (level >= Level.Far)
            {
                // Only the painted part: the stalk is too thin to count.
                var from = foot + grow * (length * inset);
                var middle = foot + grow * (length * (inset + 1f) * 0.5f);
                var whole = new Vector4(heart.x, heart.y, heart.z, 1f);
                var n = (face + (middle - heart).normalized * 0.5f).normalized;
                var half = across * (width * 0.36f);
                var tone = Shade(g.Dark, g.Mid, g.Light, lit + 0.08f);
                var k = b.Add(from, n, tone, whole, new Vector2(lit, -1f));
                b.Add(middle - half, n, tone, whole, new Vector2(lit, -1f));
                b.Add(middle + half, n, tone, whole, new Vector2(lit, -1f));
                b.Add(foot + grow * (length * 0.94f), n, Shade(g.Dark, g.Mid, g.Light, lit + 0.2f), whole, new Vector2(lit, -1f));
                b.Triangles.Add(k); b.Triangles.Add(k + 1); b.Triangles.Add(k + 2);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 3); b.Triangles.Add(k + 2);
                return;
            }

            var rows = level == Level.Close ? 3 : level == Level.Near ? 2 : 1;
            var center = new Vector4(foot.x, foot.y, foot.z, 0f);
            var start = b.Vertices.Count;
            for (var j = 0; j <= rows; j++)
            for (var i = 0; i < 2; i++)
            {
                float u = i, v = j / (float)rows;
                var at = foot + across * ((u - 0.5f) * width) + grow * (v * length) + face * (Mathf.Sin(v * Mathf.PI) * bow * length);
                var light = Mathf.Clamp01(lit + (v - 0.5f) * 0.25f);
                var c = Shade(g.Dark, g.Mid, g.Light, light);
                c.a = Mathf.Lerp(0.5f, 1f, v);
                b.Add(at, (face + (at - heart).normalized * 0.4f + grow * ((v - 0.5f) * 0.3f)).normalized, c, center, new Vector2(light, -1f),
                    new Vector4(Mathf.Lerp(uv.xMin, uv.xMax, Mathf.Lerp(0.015f, 0.985f, u)), Mathf.Lerp(uv.yMin, uv.yMax, Mathf.Lerp(0.015f, 0.985f, v)),
                        0.2f + 0.8f * v, 1f + roll * 0.99f));
            }

            for (var j = 0; j < rows; j++)
            {
                var k = start + j * 2;
                b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 2); b.Triangles.Add(k + 3);
            }
        }

        private static Timber Stem(Level level, int sides, int rings, float bands, float knots, float swayFrom, float swayTo) => new Timber
        {
            Sides = level == Level.Close ? sides : level == Level.Near ? Mathf.Max(4, Mathf.RoundToInt(sides * 0.6f)) : level == Level.Mid ? Mathf.Max(3, sides / 2)
                : level == Level.Far ? 4 : 3,
            Rings = level <= Level.Near ? rings : level == Level.Mid ? Mathf.Max(3, rings / 3) : level == Level.Far ? 2 : 1,
            Knots = level <= Level.Mid ? knots : 0f, Bands = level <= Level.Near ? bands : 0f, SwayFrom = swayFrom, SwayTo = swayTo, ShadeTo = 0.85f
        };

        /// <summary>A small round body in plain colour: coconuts, the far foliage of a bamboo clump.</summary>
        private static void Ball(Builder b, Sphere sphere, Vector3 at, Vector3 radii, Color low, Color high, Vector4 center, Vector2 mark)
        {
            var start = b.Vertices.Count;
            foreach (var u in sphere.Vertices)
                b.Add(at + Vector3.Scale(u, radii), u, Color.Lerp(low, high, Mathf.Clamp01(u.y * 0.5f + 0.5f)), center, mark);
            for (var k = 0; k < sphere.Triangles.Count; k += 3)
                b.Tri(start + sphere.Triangles[k], start + sphere.Triangles[k + 1], start + sphere.Triangles[k + 2], at);
        }

        /// <summary>Which leaves of a head a level keeps: all near by, fewer and fewer further away.</summary>
        private static bool Kept(Level level, int i) =>
            level <= Level.Near || (level == Level.Mid ? i % 4 != 3 : level == Level.Far ? i % 2 == 0 : i % 3 == 0);

        // ---------------------------------------------------------------- palms

        /// <summary>Coconut palm (variants 0..2: young, tall, tall and leaning; 3 and 4, by the sea, bow low over the sand and turn up again): a slim ringed trunk that bows and a head of long arching fronds over its nuts.</summary>
        private static Mesh Coconut(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 4);
            var rng = new System.Random(5200 + variant * 61);
            var height = new[] { 7.2f, 9.4f, 11.2f, 5.6f, 7.6f }[variant];
            var girth = new[] { 0.19f, 0.21f, 0.23f, 0.21f, 0.22f }[variant];
            var a = Range(rng, 0f, 6.28f);
            var lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * new[] { 1.1f, 2.4f, 3.4f, 5.4f, 5.0f }[variant];
            var top = lean + Vector3.up * height;
            var b = new Builder();
            // It leaves the ground leaning and straightens toward the light.
            Wood(b, Stem(level, 10, 22, 0.2f, 0.04f, 0f, 0.5f)
                .Through(Vector3.down * 0.3f, girth * 1.9f).Through(lean * 0.05f + Vector3.up * 0.4f, girth * 1.45f)
                .Through(lean * (variant > 2 ? 0.44f : 0.34f) + Vector3.up * (height * (variant > 2 ? 0.27f : 0.3f)), girth * 1.05f)
                .Through(lean * (variant > 2 ? 0.86f : 0.78f) + Vector3.up * (height * (variant > 2 ? 0.63f : 0.68f)), girth * 0.95f)
                .Through(top - Vector3.up * 0.25f, girth * 0.85f).Through(top + Vector3.up * 0.1f, girth * 1.05f).Through(top + Vector3.up * 0.55f, girth * 0.15f),
                Rgb(0.34f, 0.30f, 0.25f), Rgb(0.58f, 0.52f, 0.43f));

            var g = new Greens(Rgb(0.11f, 0.30f, 0.13f), Rgb(0.25f, 0.52f, 0.17f), Rgb(0.50f, 0.74f, 0.25f));
            const int count = 21;
            var spin = Range(rng, 0f, 6.28f);
            var reach = new[] { 4.2f, 4.8f, 5.2f, 4.4f, 4.7f }[variant];
            for (var i = 0; i < count; i++)
            {
                // From the upright spear in the middle to the old fronds that hang below the head.
                var k = (i + 0.5f) / count;
                var az = spin + i * 2.39996f;
                var rise = Mathf.Lerp(1.25f, -0.45f, Mathf.Pow(k, 0.85f)) + Range(rng, -0.1f, 0.1f);
                var droop = Mathf.Lerp(0.9f, 1.4f, k) + Range(rng, -0.15f, 0.15f);
                var length = reach * Mathf.Lerp(0.78f, 1f, Mathf.Sin(k * Mathf.PI)) * Range(rng, 0.92f, 1.06f);
                var roll = (float)rng.NextDouble();
                if (!Kept(level, i)) continue;
                var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                Frond(b, level, top + outward * (girth * 0.5f) + Vector3.up * (0.3f - 0.4f * k), outward, rise, droop, length, length * 0.36f, 0.6f,
                    roll > 0.6f ? CocoB : CocoA, g, top, 0.34f + 0.2f * (1f - k), roll);
            }

            if (level <= Level.Mid)
            {
                var sphere = level == Level.Close ? UnitSphere(1) : level == Level.Near ? UnitSphere(0) : Octahedron();
                const int nuts = 7;
                for (var i = 0; i < nuts; i++)
                {
                    var na = spin + i * 2.2f;
                    var at = top + new Vector3(Mathf.Cos(na), 0f, Mathf.Sin(na)) * (girth * 1.3f) - Vector3.up * (0.2f + 0.15f * (i % 3));
                    var ripe = i % 3 == 0;
                    Ball(b, sphere, at, Vector3.one * 0.17f, ripe ? Rgb(0.30f, 0.22f, 0.12f) : Rgb(0.24f, 0.34f, 0.10f), ripe ? Rgb(0.56f, 0.44f, 0.24f) : Rgb(0.50f, 0.62f, 0.22f),
                        new Vector4(at.x, at.y, at.z, 0f), new Vector2(i / (float)nuts * 0.9f, 1f));
                }
            }

            return Finish(b, name);
        }

        /// <summary>Juçara (variants 0..1): the thinnest of the palms, a grey ringed pole, a green shaft and a small head of fine drooping fronds.</summary>
        private static Mesh Jucara(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(5400 + variant * 67);
            var height = new[] { 8.6f, 11.5f }[variant];
            var girth = new[] { 0.085f, 0.10f }[variant];
            var lean = new Vector3(Range(rng, -0.5f, 0.5f), 0f, Range(rng, -0.5f, 0.5f));
            var top = lean + Vector3.up * height;
            var shaft = lean * 0.9f + Vector3.up * (height - 1.2f);
            var b = new Builder();
            Wood(b, Stem(level, 8, 24, 0.16f, 0.02f, 0f, 0.5f)
                .Through(Vector3.down * 0.3f, girth * 1.5f).Through(lean * 0.1f + Vector3.up * 0.4f, girth * 1.1f)
                .Through(lean * 0.5f + Vector3.up * (height * 0.5f), girth).Through(shaft, girth * 0.9f), Rgb(0.40f, 0.38f, 0.34f), Rgb(0.66f, 0.63f, 0.56f));
            // The smooth green sheath of the leaves, where the heart of the palm is.
            if (level <= Level.Far)
                Wood(b, Stem(level, 8, 4, 0f, 0f, 0.5f, 0.55f).Through(shaft - Vector3.up * 0.05f, girth * 1.05f).Through(shaft + Vector3.up * 0.25f, girth * 1.5f)
                    .Through(Vector3.Lerp(shaft, top, 0.7f), girth * 1.3f).Through(top, girth * 0.7f), Rgb(0.26f, 0.44f, 0.18f), Rgb(0.44f, 0.62f, 0.26f));

            var g = new Greens(Rgb(0.11f, 0.30f, 0.14f), Rgb(0.24f, 0.50f, 0.18f), Rgb(0.48f, 0.72f, 0.26f));
            const int count = 12;
            var spin = Range(rng, 0f, 6.28f);
            for (var i = 0; i < count; i++)
            {
                var k = (i + 0.5f) / count;
                var az = spin + i * 2.39996f;
                var rise = Mathf.Lerp(1.2f, 0.0f, k) + Range(rng, -0.1f, 0.1f);
                var droop = Mathf.Lerp(1.3f, 1.9f, k) + Range(rng, -0.15f, 0.15f);
                var length = new[] { 2.5f, 2.9f }[variant] * Range(rng, 0.9f, 1.08f);
                var roll = (float)rng.NextDouble();
                if (!Kept(level, i)) continue;
                var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                Frond(b, level, top + outward * (girth * 0.4f), outward, rise, droop, length, length * 0.32f, 0.7f, FineFrond, g, top, 0.36f + 0.18f * (1f - k), roll);
            }

            return Finish(b, name);
        }

        /// <summary>Buriti (variants 0..1): a stout straight trunk and a round head of great fans on long stalks; the old ones hang.</summary>
        private static Mesh Buriti(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(5600 + variant * 71);
            var height = new[] { 7.8f, 10.4f }[variant];
            var girth = new[] { 0.24f, 0.28f }[variant];
            var lean = new Vector3(Range(rng, -0.4f, 0.4f), 0f, Range(rng, -0.4f, 0.4f));
            var top = lean + Vector3.up * height;
            var b = new Builder();
            Wood(b, Stem(level, 10, 20, 0.14f, 0.05f, 0f, 0.4f)
                .Through(Vector3.down * 0.3f, girth * 1.35f).Through(lean * 0.1f + Vector3.up * 0.5f, girth * 1.08f)
                .Through(lean * 0.55f + Vector3.up * (height * 0.55f), girth).Through(top - Vector3.up * 0.3f, girth * 0.92f)
                .Through(top + Vector3.up * 0.15f, girth * 1.15f).Through(top + Vector3.up * 0.6f, girth * 0.15f), Rgb(0.30f, 0.27f, 0.23f), Rgb(0.52f, 0.47f, 0.40f));

            var g = new Greens(Rgb(0.12f, 0.30f, 0.15f), Rgb(0.26f, 0.50f, 0.20f), Rgb(0.50f, 0.72f, 0.30f));
            const int count = 18;
            var spin = Range(rng, 0f, 6.28f);
            var size = new[] { 3.3f, 3.8f }[variant];
            for (var i = 0; i < count; i++)
            {
                var k = (i + 0.5f) / count;
                var az = spin + i * 2.39996f;
                var rise = Mathf.Lerp(1.35f, -0.6f, Mathf.Pow(k, 0.9f)) + Range(rng, -0.12f, 0.12f);
                var length = size * Range(rng, 0.88f, 1.08f);
                var roll = (float)rng.NextDouble();
                var droop = Range(rng, 0.35f, 0.75f);
                if (!Kept(level, i)) continue;
                var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                // The fan is folded along its stalk and bends at the tip: it shows a face from every side.
                Frond(b, level, top + outward * (girth * 0.5f) + Vector3.up * (0.3f - 0.35f * k), outward, rise, droop, length, length * 0.95f, 0.55f, FanLeaf, g, top,
                    0.34f + 0.22f * (1f - k), roll);
            }

            return Finish(b, name);
        }

        // ---------------------------------------------------------------- banana, tree fern, bamboo

        /// <summary>Banana plant (variants 0..1): a clump of thick green stems, each unrolling huge paddles that the wind has torn.</summary>
        private static Mesh Banana(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(5800 + variant * 73);
            var b = new Builder();
            var g = new Greens(Rgb(0.14f, 0.36f, 0.12f), Rgb(0.34f, 0.60f, 0.16f), Rgb(0.62f, 0.82f, 0.26f));
            var stems = 2 + variant;
            var spin = Range(rng, 0f, 6.28f);
            for (var s = 0; s < stems; s++)
            {
                var a = spin + s * Mathf.PI * 2f / stems + Range(rng, -0.3f, 0.3f);
                var away = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var foot = away * (stems > 1 ? Range(rng, 0.28f, 0.42f) : 0f);
                var height = Range(rng, 1.7f, 2.5f) * (s == 0 ? 1.1f : 0.85f);
                var top = foot + away * Range(rng, 0.1f, 0.35f) + Vector3.up * height;
                var girth = 0.13f * height / 2.2f;
                Wood(b, Stem(level, 8, 6, 0f, 0.03f, 0f, 0.3f)
                    .Through(foot + Vector3.down * 0.25f, girth * 1.35f).Through(Vector3.Lerp(foot, top, 0.4f), girth * 1.05f).Through(top, girth * 0.7f)
                    .Through(top + (top - foot).normalized * 0.3f, girth * 0.12f),
                    Rgb(0.30f, 0.36f, 0.16f), Rgb(0.50f, 0.62f, 0.24f));
                const int count = 8;
                var turn = Range(rng, 0f, 6.28f);
                for (var i = 0; i < count; i++)
                {
                    var k = (i + 0.5f) / count;
                    var az = turn + i * 2.39996f;
                    var rise = Mathf.Lerp(1.30f, 0.25f, k) + Range(rng, -0.1f, 0.1f);
                    var droop = Mathf.Lerp(0.6f, 1.3f, k) + Range(rng, -0.15f, 0.15f);
                    var length = height * Range(rng, 0.9f, 1.1f);
                    var roll = (float)rng.NextDouble();
                    if (!Kept(level, i)) continue;
                    var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                    Frond(b, level, top - Vector3.up * (0.25f * k), outward, rise, droop, length, length * 0.4f, 0.3f, roll > 0.45f ? BananaB : BananaA, g, top,
                        0.40f + 0.2f * (1f - k), roll);
                }
            }

            return Finish(b, name);
        }

        /// <summary>Tree fern (variants 0..1): a dark fibrous trunk and a funnel of great fronds that open level and droop at the tips.</summary>
        private static Mesh TreeFern(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(6000 + variant * 79);
            var height = new[] { 1.5f, 2.7f }[variant];
            var girth = 0.13f;
            var lean = new Vector3(Range(rng, -0.3f, 0.3f), 0f, Range(rng, -0.3f, 0.3f));
            var top = lean + Vector3.up * height;
            var b = new Builder();
            Wood(b, Stem(level, 8, 8, 0.12f, 0.14f, 0f, 0.3f)
                .Through(Vector3.down * 0.25f, girth * 1.5f).Through(lean * 0.4f + Vector3.up * (height * 0.5f), girth * 1.05f).Through(top, girth * 1.15f)
                .Through(top + Vector3.up * 0.22f, girth * 0.2f),
                Rgb(0.14f, 0.10f, 0.08f), Rgb(0.28f, 0.20f, 0.14f));
            var g = new Greens(Rgb(0.10f, 0.30f, 0.12f), Rgb(0.24f, 0.52f, 0.16f), Rgb(0.50f, 0.74f, 0.24f));
            const int count = 14;
            var spin = Range(rng, 0f, 6.28f);
            for (var i = 0; i < count; i++)
            {
                var k = (i + 0.5f) / count;
                var az = spin + i * 2.39996f;
                var rise = Mathf.Lerp(1.05f, 0.2f, k) + Range(rng, -0.1f, 0.1f);
                var droop = Mathf.Lerp(0.9f, 1.25f, k) + Range(rng, -0.12f, 0.12f);
                var length = new[] { 2.2f, 2.7f }[variant] * Range(rng, 0.85f, 1.08f);
                var roll = (float)rng.NextDouble();
                if (!Kept(level, i)) continue;
                var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                Frond(b, level, top + outward * (girth * 0.5f), outward, rise, droop, length, length * 0.34f, 0.32f, FernFrond, g, top, 0.36f + 0.2f * (1f - k), roll);
            }

            return Finish(b, name);
        }

        /// <summary>Bamboo (variants 0..1): a tight clump of jointed canes that part and bow at the top under their leaves.</summary>
        private static Mesh Bamboo(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(6200 + variant * 83);
            var b = new Builder();
            var g = new Greens(Rgb(0.16f, 0.36f, 0.12f), Rgb(0.36f, 0.58f, 0.16f), Rgb(0.64f, 0.80f, 0.28f));
            var canes = new[] { 15, 22 }[variant];
            var tall = new[] { 7.0f, 9.5f }[variant];
            var heart = Vector3.up * (tall * 0.7f);
            var far = level >= Level.Far;
            var sphere = far ? Octahedron() : null;
            for (var c = 0; c < canes; c++)
            {
                var a = Range(rng, 0f, 6.28f);
                var away = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var foot = away * Range(rng, 0.1f, 0.85f);
                var height = tall * Range(rng, 0.7f, 1.05f);
                var bow = Range(rng, 0.9f, 2.6f) * height / 9f;
                var girth = Range(rng, 0.045f, 0.07f);
                var ripe = (float)rng.NextDouble();
                // The first cane is the tallest and stays in every version: the clump keeps its height.
                if (c == 0) height = tall * 1.05f;
                var keep = level <= Level.Near || (level == Level.Mid ? c % 3 != 2 : level == Level.Far ? c % 4 == 0 : c % 6 == 0);
                var cane = Stem(level, 6, 9, 0.22f, 0f, 0f, 0.8f)
                    .Through(foot + Vector3.down * 0.2f, girth * 1.15f).Through(foot + away * (bow * 0.05f) + Vector3.up * (height * 0.35f), girth)
                    .Through(foot + away * (bow * 0.35f) + Vector3.up * (height * 0.72f), girth * 0.7f)
                    .Through(foot + away * bow + Vector3.up * height, girth * 0.25f);
                if (keep)
                    Wood(b, cane, Color.Lerp(Rgb(0.24f, 0.40f, 0.12f), Rgb(0.50f, 0.46f, 0.16f), ripe * 0.6f), Color.Lerp(Rgb(0.44f, 0.62f, 0.20f), Rgb(0.74f, 0.70f, 0.30f), ripe * 0.6f));
                const int sprays = 7;
                for (var i = 0; i < sprays; i++)
                {
                    var t = Mathf.Lerp(0.4f, 0.99f, (i + (float)rng.NextDouble()) / sprays);
                    var az = a + Range(rng, -2.2f, 2.2f);
                    var dip = Range(rng, -0.8f, 0.25f);
                    var size = Range(rng, 1.6f, 2.3f);
                    var roll = (float)rng.NextDouble();
                    if (!keep || (level >= Level.Mid && i % 2 == 1) || (level == Level.Far && i % 4 != 0) || (level == Level.Horizon && i != 6)) continue;
                    var at = Along(cane.Points, t);
                    var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
                    var grow = (outward * Mathf.Cos(dip) + Vector3.up * Mathf.Sin(dip)).normalized;
                    var light = 0.34f + 0.3f * t + (roll - 0.5f) * 0.1f;
                    if (far)
                    {
                        var c4 = new Vector4(heart.x, heart.y, heart.z, 1f);
                        var swell = level == Level.Horizon ? 1.7f : 1.25f;
                        Ball(b, sphere, at + grow * (size * 0.45f), new Vector3(size * 0.55f, size * 0.34f, size * 0.55f) * swell, Shade(g.Dark, g.Mid, g.Light, light - 0.15f),
                            Shade(g.Dark, g.Mid, g.Light, light + 0.2f), c4, new Vector2(light, -1f));
                        continue;
                    }

                    var face = Vector3.Cross(grow, Vector3.Cross(Vector3.up, outward)).normalized;
                    Card(b, level, at, grow, face, size * (level == Level.Mid ? 1.3f : 1f), size * (level == Level.Mid ? 1.3f : 1f), -0.16f, CaneLeaves, g, heart, light, roll);
                }
            }

            return Finish(b, name);
        }
    }
}
