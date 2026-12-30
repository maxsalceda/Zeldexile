using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The undergrowth of the rain forest: low palms, heliconias, taioba and guaimbê, stands of fern, bromeliads, the
    /// lianas that hang from the giants, what climbs trunks and dresses wet rock, buttress roots, mossy logs, the litter
    /// of the floor and the leaning trees that close a cleft. Leaves come from one painting ("mata",
    /// Tools/Arvores/pintar_mata.py). Three versions each: the name alone (near), "_meio" and "_lod" (no painting).
    /// </summary>
    public static partial class StylizedTree
    {
        // Paintings of "mata": eight upright strips below, eight squares above.
        private static readonly Rect FernStrip = new Rect(0f, 0f, 0.125f, 0.5f), VineFull = new Rect(0.125f, 0f, 0.125f, 0.5f), VineThin = new Rect(0.25f, 0f, 0.125f, 0.5f);
        private static readonly Rect Beard = new Rect(0.375f, 0f, 0.125f, 0.5f), Blade = new Rect(0.5f, 0f, 0.125f, 0.5f), Paddle = new Rect(0.625f, 0f, 0.125f, 0.5f);
        private static readonly Rect WideFrond = new Rect(0.75f, 0f, 0.125f, 0.5f), BractSpike = new Rect(0.875f, 0f, 0.125f, 0.5f);
        private static readonly Rect Taioba = new Rect(0f, 0.5f, 0.25f, 0.25f), YoungTaioba = new Rect(0.25f, 0.5f, 0.25f, 0.25f);
        private static readonly Rect Guaimbe = new Rect(0.5f, 0.5f, 0.25f, 0.25f), Imbe = new Rect(0.75f, 0.5f, 0.25f, 0.25f);
        private static readonly Rect LeafMantle = new Rect(0f, 0.75f, 0.25f, 0.25f), FernMantle = new Rect(0.25f, 0.75f, 0.25f, 0.25f);
        private static readonly Rect ThickLitter = new Rect(0.5f, 0.75f, 0.25f, 0.25f), ThinLitter = new Rect(0.75f, 0.75f, 0.25f, 0.25f);

        private static readonly Greens Understory = new Greens(Rgb(0.09f, 0.29f, 0.14f), Rgb(0.21f, 0.50f, 0.17f), Rgb(0.47f, 0.73f, 0.24f));
        private static readonly Greens BroadGreens = new Greens(Rgb(0.10f, 0.33f, 0.15f), Rgb(0.25f, 0.57f, 0.19f), Rgb(0.54f, 0.80f, 0.27f));
        private static readonly Greens DeepGreens = new Greens(Rgb(0.07f, 0.26f, 0.14f), Rgb(0.16f, 0.44f, 0.18f), Rgb(0.37f, 0.64f, 0.23f));
        private static readonly Greens Lichen = new Greens(Rgb(0.28f, 0.38f, 0.27f), Rgb(0.45f, 0.56f, 0.37f), Rgb(0.66f, 0.74f, 0.50f));
        private static readonly Greens Dry = new Greens(Rgb(0.30f, 0.19f, 0.10f), Rgb(0.56f, 0.38f, 0.19f), Rgb(0.80f, 0.60f, 0.31f));
        private static readonly Greens Coral = new Greens(Rgb(0.74f, 0.27f, 0.10f), Rgb(0.96f, 0.46f, 0.14f), Rgb(1.00f, 0.80f, 0.28f));

        /// <summary>The mesh of a plant of the rain forest, or null when the name is not one of them.</summary>
        public static Mesh Rainforest(string name)
        {
            var level = name.EndsWith("_meio") ? Level.Mid : name.EndsWith("_lod") ? Level.Far : Level.Near;
            var bare = level == Level.Near ? name : name.Substring(0, name.LastIndexOf('_'));
            var cut = bare.LastIndexOf('_');
            if (cut < 0 || !int.TryParse(bare.Substring(cut + 1), out var variant)) return null;
            switch (bare.Substring(0, cut))
            {
                case "palmeirinha": return LowPalm(variant, level, name);
                case "heliconia": return Heliconia(variant, level, name);
                case "taioba": return BigLeaves(variant, level, name);
                case "guaimbe": return GuaimbeClump(variant, level, name);
                case "samambaial": return FernStand(variant, level, name);
                case "bromelia": return Bromeliad(variant, level, name);
                case "cipo": return Liana(variant, level, name);
                case "trepadeira": return Climber(variant, level, name);
                case "manto_de_parede": return WallMantle(variant, level, name);
                case "sapopema": return Buttress(variant, level, name);
                case "tronco_musgo": return MossyLog(variant, level, name);
                case "folhico": return level == Level.Near ? LitterPatch(variant, name) : null;
                case "arco_da_mata": return Arch(variant, level, name);
                default: return null;
            }
        }

        // ---------------------------------------------------------------- pieces

        /// <summary>A smooth green stalk: built like wood, without its bark.</summary>
        private static void Stalk(Builder b, Timber stem, Color low, Color high)
        {
            var from = b.Vertices.Count;
            Wood(b, stem, low, high);
            for (var i = from; i < b.Vertices.Count; i++)
            {
                b.Paint[i] = default;
                b.Marks[i] = default;
            }
        }

        private static Vector3 Around(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        /// <summary>
        /// A great leaf on a stalk of its own: the blade starts at the end of the stalk, runs outward and down, and its
        /// two halves rise from the midrib like open hands. joint: where the stalk meets the blade in the painting (0..1).
        /// </summary>
        private static void GreatLeaf(Builder b, Level level, Vector3 foot, Vector3 joint, Vector3 outward, float tilt, float droop, float length, float width,
            Rect uv, float split, Greens g, Vector3 heart, float lit, float roll, bool stalk = true)
        {
            var side = Vector3.Cross(Vector3.up, outward).normalized;
            if (stalk && level <= Level.Mid)
            {
                var knee = Vector3.Lerp(foot, joint, 0.55f) + Vector3.up * ((joint - foot).magnitude * 0.12f);
                Stalk(b, new Timber { Sides = level == Level.Near ? 4 : 3, Rings = level == Level.Near ? 4 : 2, Knots = 0f, SwayFrom = 0f, SwayTo = 0.7f }
                    .Through(foot, 0.019f).Through(knee, 0.015f).Through(joint, 0.010f), g.Dark * 1.25f, Color.Lerp(g.Mid, g.Light, 0.35f));
            }

            Vector3 Dir(float t)
            {
                var a = tilt - droop * Mathf.Max(0f, t);
                return outward * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
            }

            if (level >= Level.Far)
            {
                // Four corners and a crease: the outline of the leaf and nothing else.
                var whole = new Vector4(heart.x, heart.y, heart.z, 1f);
                var up = Vector3.Cross(Dir(0.3f), side).normalized;
                var middle = joint + Dir(0.2f) * (length * 0.25f);
                var k = b.Add(joint - Dir(0f) * (length * 0.14f), up, Shade(g.Dark, g.Mid, g.Light, lit - 0.05f), whole, new Vector2(lit, -1f));
                b.Add(middle - side * (width * 0.40f) + up * (width * 0.08f), (up - side * 0.4f).normalized, Shade(g.Dark, g.Mid, g.Light, lit), whole, new Vector2(lit, -1f));
                b.Add(middle + side * (width * 0.40f) + up * (width * 0.08f), (up + side * 0.4f).normalized, Shade(g.Dark, g.Mid, g.Light, lit + 0.12f), whole, new Vector2(lit, -1f));
                b.Add(middle + Dir(0.8f) * (length * 0.52f), up, Shade(g.Dark, g.Mid, g.Light, lit + 0.1f), whole, new Vector2(lit, -1f));
                b.Triangles.Add(k); b.Triangles.Add(k + 1); b.Triangles.Add(k + 2);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 3); b.Triangles.Add(k + 2);
                return;
            }

            var after = level == Level.Mid ? 2 : 4;
            var center = new Vector4(joint.x, joint.y, joint.z, 0f);
            var kind = 1f + roll * 0.99f;
            var start = b.Vertices.Count;
            var p = joint;
            for (var i = -1; i <= after; i++)
            {
                var t = i < 0 ? -0.36f : i / (float)after;
                var dir = Dir(t);
                if (i > 0) p += Dir((i - 0.5f) / after) * (length * (1f - split) / after);
                var at = i < 0 ? joint - Dir(0f) * (length * (split - 0.06f)) - Vector3.up * (length * 0.05f) : p;
                var up = Vector3.Cross(dir, side).normalized;
                // The hands close a little toward the tip and hang at the edges.
                var cup = i < 0 ? 0.05f : Mathf.Lerp(0.16f, -0.10f, t);
                var v = Mathf.Lerp(uv.yMin, uv.yMax, i < 0 ? 0.06f : Mathf.Lerp(split, 0.985f, t));
                for (var s = -1; s <= 1; s++)
                {
                    var light = Mathf.Clamp01(lit + 0.10f * t + up.y * 0.08f + s * 0.03f);
                    var c = Shade(g.Dark, g.Mid, g.Light, light);
                    c.a = Mathf.Lerp(0.7f, 1f, Mathf.Max(0f, t));
                    b.Add(at + side * (s * width * 0.5f) + up * (Mathf.Abs(s) * width * cup), (up - side * (s * cup * 1.6f) + (at - heart).normalized * 0.2f).normalized, c, center,
                        new Vector2(light, -1f), new Vector4(Mathf.Lerp(uv.xMin, uv.xMax, 0.5f + s * 0.49f), v, 0.35f + 0.65f * Mathf.Max(0f, t), kind));
                }
            }

            for (var i = 0; i <= after; i++)
            {
                var k = start + i * 3;
                b.Triangles.Add(k); b.Triangles.Add(k + 3); b.Triangles.Add(k + 1);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 3); b.Triangles.Add(k + 4);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 4); b.Triangles.Add(k + 2);
                b.Triangles.Add(k + 2); b.Triangles.Add(k + 4); b.Triangles.Add(k + 5);
            }
        }

        /// <summary>
        /// Something that hangs: painted sheet from its hold (top) down to its free end. The mantles are painted standing, so
        /// their top is the top of the painting; vines and beards are painted from the hold.
        /// </summary>
        private static void Hanging(Builder b, Level level, Vector3 hold, Vector3 down, Vector3 face, float length, float width, float bow, Rect uv, bool standing,
            Greens g, float lit, float roll, float sway = 1f)
        {
            var across = Vector3.Cross(face, down).normalized;
            var rows = level == Level.Near ? 3 : level == Level.Mid ? 2 : 1;
            var center = new Vector4(hold.x, hold.y, hold.z, level >= Level.Far ? 1f : 0f);
            var start = b.Vertices.Count;
            if (level >= Level.Far)
            {
                var half = across * (width * (standing ? 0.36f : 0.14f));
                var n = (face + Vector3.up * 0.4f).normalized;
                var out_ = face * (bow * length);
                var top = Shade(g.Dark, g.Mid, g.Light, lit + 0.10f);
                var low = Shade(g.Dark, g.Mid, g.Light, lit - 0.08f);
                b.Add(hold + down * (length * 0.10f) - half * 0.6f, n, top, center, new Vector2(lit, -1f));
                b.Add(hold + down * (length * 0.10f) + half * 0.6f, n, top, center, new Vector2(lit, -1f));
                b.Add(hold + down * (length * 0.55f) - half + out_, n, top, center, new Vector2(lit, -1f));
                b.Add(hold + down * (length * 0.55f) + half + out_, n, low, center, new Vector2(lit, -1f));
                b.Add(hold + down * (length * 0.92f), n, low, center, new Vector2(lit, -1f));
                b.Triangles.Add(start); b.Triangles.Add(start + 1); b.Triangles.Add(start + 2);
                b.Triangles.Add(start + 1); b.Triangles.Add(start + 3); b.Triangles.Add(start + 2);
                b.Triangles.Add(start + 2); b.Triangles.Add(start + 3); b.Triangles.Add(start + 4);
                return;
            }

            for (var j = 0; j <= rows; j++)
            for (var i = 0; i < 2; i++)
            {
                var t = j / (float)rows;
                var at = hold + across * ((i - 0.5f) * width) + down * (t * length) + face * (Mathf.Sin(t * Mathf.PI * 0.8f) * bow * length);
                var light = Mathf.Clamp01(lit + (0.35f - t) * 0.22f);
                var c = Shade(g.Dark, g.Mid, g.Light, light);
                c.a = Mathf.Lerp(0.15f, 1f, t) * sway;
                var v = Mathf.Lerp(0.015f, 0.985f, standing ? 1f - t : t);
                b.Add(at, (face + Vector3.up * (0.45f - 0.3f * t) + across * ((i - 0.5f) * 0.5f)).normalized, c, center, new Vector2(light, -1f),
                    new Vector4(Mathf.Lerp(uv.xMin, uv.xMax, Mathf.Lerp(0.015f, 0.985f, roll > 0.5f ? i : 1 - i)), Mathf.Lerp(uv.yMin, uv.yMax, v), (0.15f + 0.85f * t) * sway, 1f + roll * 0.99f));
            }

            for (var j = 0; j < rows; j++)
            {
                var k = start + j * 2;
                b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
                b.Triangles.Add(k + 1); b.Triangles.Add(k + 2); b.Triangles.Add(k + 3);
            }
        }

        /// <summary>A leafy vine from a hold down: lengths of painted strand crossed one after another, so it has body from every side.</summary>
        private static void Strand(Builder b, Level level, System.Random rng, Vector3 hold, float length, Rect uv, Greens g, float lit)
        {
            const float piece = 1.9f;
            var count = Mathf.Max(1, Mathf.RoundToInt(length / piece));
            var each = length / count;
            var turn = Range(rng, 0f, 6.28f);
            var p = hold;
            for (var i = 0; i < count; i++)
            {
                var away = Around(turn + i * 1.9f);
                var down = (Vector3.down + away * Range(rng, -0.05f, 0.05f)).normalized;
                var roll = (float)rng.NextDouble();
                if (level < Level.Far || i % 2 == 0)
                    Hanging(b, level, p, down, away, each * 1.06f * (level >= Level.Far ? 1.8f : 1f), each * 0.42f, 0.01f, uv, false, g, lit - 0.03f * i, roll, 0.4f + 0.6f * (i + 1f) / count);
                p += down * each;
            }
        }

        private static void Rosette(Builder b, Level level, System.Random rng, Vector3 at, Vector3 axis, float size, int blades, Greens g, bool bloom)
        {
            var turn = Quaternion.FromToRotation(Vector3.up, axis);
            var spin = Range(rng, 0f, 6.28f);
            for (var i = 0; i < blades; i++)
            {
                var k = (i + 0.5f) / blades;
                var rise = Mathf.Lerp(1.30f, 0.15f, k) + Range(rng, -0.1f, 0.1f);
                var length = size * Mathf.Lerp(0.72f, 1f, k) * Range(rng, 0.88f, 1.1f);
                var roll = (float)rng.NextDouble();
                if (!Kept(level, i)) continue;
                var outward = Around(spin + i * 2.39996f);
                // The painted frond is laid in the frame of the plant and then turned with it: it may grow out of a wall.
                var first = b.Vertices.Count;
                Frond(b, level, outward * (size * 0.05f), outward, rise, 0.95f, length, length * 0.27f, 0.42f, Blade, bloom && k < 0.32f ? Coral : g, Vector3.zero, 0.36f + 0.22f * (1f - k),
                    bloom && k < 0.32f ? 1.02f + roll * 0.9f : roll);
                for (var v = first; v < b.Vertices.Count; v++)
                {
                    b.Vertices[v] = at + turn * b.Vertices[v];
                    b.Normals[v] = turn * b.Normals[v];
                    var c = b.Centers[v];
                    var q = at + turn * new Vector3(c.x, c.y, c.z);
                    b.Centers[v] = new Vector4(q.x, q.y, q.z, c.w);
                }
            }
        }

        // ---------------------------------------------------------------- plants of the floor

        /// <summary>Low palm (variants 0..1: without a trunk, on a short cane): a rosette of broad ribbed fronds at the height of a man.</summary>
        private static Mesh LowPalm(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(8100 + variant * 53);
            var b = new Builder();
            var stems = variant == 0 ? 1 : 3;
            for (var s = 0; s < stems; s++)
            {
                var a = Range(rng, 0f, 6.28f);
                var foot = Around(a) * (stems > 1 ? 0.24f : 0f);
                var height = variant == 0 ? 0.12f : Range(rng, 0.45f, 1.15f);
                var top = foot + Around(a) * (height * 0.22f) + Vector3.up * height;
                if (variant == 1)
                    Wood(b, Stem(level, 6, 6, 0.18f, 0.03f, 0f, 0.4f).Through(foot + Vector3.down * 0.2f, 0.036f).Through(Vector3.Lerp(foot, top, 0.5f), 0.028f).Through(top, 0.024f),
                        Rgb(0.30f, 0.34f, 0.18f), Rgb(0.44f, 0.54f, 0.24f));
                var count = variant == 0 ? 13 : 7;
                var spin = Range(rng, 0f, 6.28f);
                for (var i = 0; i < count; i++)
                {
                    var k = (i + 0.5f) / count;
                    var rise = Mathf.Lerp(1.25f, 0.35f, k) + Range(rng, -0.1f, 0.1f);
                    var droop = Mathf.Lerp(0.8f, 1.25f, k) + Range(rng, -0.12f, 0.12f);
                    var length = (variant == 0 ? 1.75f : 1.15f) * Range(rng, 0.84f, 1.08f);
                    var roll = (float)rng.NextDouble();
                    if (!Kept(level, i)) continue;
                    var outward = Around(spin + i * 2.39996f);
                    Frond(b, level, top + outward * 0.03f, outward, rise, droop, length, length * 0.40f, 0.42f, WideFrond, Understory, top + Vector3.up * 0.4f, 0.36f + 0.2f * (1f - k), roll);
                }
            }

            return Finish(b, name);
        }

        /// <summary>Heliconia (variants 0..1): a clump of upright stems with long paddles and, among them, the zigzag spikes of orange bracts.</summary>
        private static Mesh Heliconia(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(8200 + variant * 59);
            var b = new Builder();
            var stems = variant == 0 ? 5 : 8;
            var heart = Vector3.up * 1.1f;
            for (var s = 0; s < stems; s++)
            {
                var a = s * 2.39996f + Range(rng, -0.3f, 0.3f);
                var away = Around(a);
                var foot = away * (0.10f + 0.50f * Mathf.Sqrt((s + 0.4f) / stems));
                var height = Range(rng, 0.85f, 1.35f) * (variant == 0 ? 0.88f : 1f);
                var lean = away * Range(rng, 0.08f, 0.28f);
                var top = foot + lean + Vector3.up * height;
                if (level <= Level.Mid)
                    Stalk(b, Stem(level, 6, 4, 0f, 0f, 0f, 0.6f).Through(foot + Vector3.down * 0.15f, 0.034f).Through(Vector3.Lerp(foot, top, 0.5f), 0.026f).Through(top, 0.014f),
                        Rgb(0.30f, 0.40f, 0.16f), Rgb(0.44f, 0.60f, 0.22f));
                const int leaves = 4;
                var turn = Range(rng, 0f, 6.28f);
                for (var i = 0; i < leaves; i++)
                {
                    var k = (i + 0.5f) / leaves;
                    var outward = Around(turn + i * Mathf.PI + Range(rng, -0.35f, 0.35f));
                    var rise = Mathf.Lerp(1.28f, 0.75f, k) + Range(rng, -0.08f, 0.08f);
                    var length = Range(rng, 1.05f, 1.4f) * (variant == 0 ? 0.9f : 1f);
                    var roll = (float)rng.NextDouble();
                    if (!Kept(level, i + s)) continue;
                    Frond(b, level, Vector3.Lerp(top, foot + lean * 0.4f + Vector3.up * height * 0.4f, k * 0.8f), outward, rise, Mathf.Lerp(0.5f, 1.0f, k), length, length * 0.30f, 0.28f, Paddle,
                        BroadGreens, heart, 0.38f + 0.2f * (1f - k), roll);
                }

                if (s % 3 != 1) continue;
                // The spike of bracts stands a little out of the leaves, two of them crossed.
                var bloom = foot + away * 0.10f + Vector3.up * (height * 0.55f);
                for (var i = 0; i < 2; i++)
                    if (level == Level.Near || i == 0)
                        Frond(b, level, bloom, Around(a + i * 1.57f), 1.42f, 0.35f, 0.95f, level >= Level.Far ? 0.14f : 0.30f, 0.12f, BractSpike, Coral, heart, 0.55f, 1.02f + 0.9f * (float)rng.NextDouble());
            }

            return Finish(b, name);
        }

        /// <summary>Taioba (variants 0..2: a wide clump, a tall one, a patch of young leaves): great hearts on long stalks, each facing the light.</summary>
        private static Mesh BigLeaves(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var rng = new System.Random(8300 + variant * 61);
            var b = new Builder();
            var count = new[] { 9, 8, 15 }[variant];
            var tall = new[] { 0.78f, 1.20f, 0.34f }[variant];
            var size = new[] { 0.80f, 0.94f, 0.44f }[variant];
            var heart = Vector3.up * (tall * 0.4f);
            var spin = Range(rng, 0f, 6.28f);
            for (var i = 0; i < count; i++)
            {
                var k = (i + 0.5f) / count;
                var outward = Around(spin + i * 2.39996f);
                var foot = outward * (variant == 2 ? 0.75f * Mathf.Sqrt(k) : 0.09f);
                var reach = variant == 2 ? 0.12f : Mathf.Lerp(0.18f, 0.72f, k);
                var height = tall * Mathf.Lerp(1.12f, 0.45f, variant == 2 ? (float)rng.NextDouble() : k * k) * Range(rng, 0.9f, 1.1f);
                var length = size * Mathf.Lerp(0.82f, 1.08f, k) * Range(rng, 0.85f, 1.12f);
                var roll = (float)rng.NextDouble();
                var tilt = Mathf.Lerp(0.30f, -0.45f, k) + Range(rng, -0.15f, 0.15f);
                if (level >= Level.Far && i % 3 == 2) continue;
                GreatLeaf(b, level, foot - Vector3.up * 0.06f, foot + outward * reach + Vector3.up * height, outward, tilt, 0.75f, length, length * 0.98f, variant == 2 ? YoungTaioba : Taioba, 0.36f,
                    BroadGreens, heart, 0.42f + 0.22f * (1f - k), roll);
            }

            return Finish(b, name);
        }

        /// <summary>Guaimbê (variants 0..1): deeply cut leaves that arch from one short stem and lie over each other.</summary>
        private static Mesh GuaimbeClump(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(8400 + variant * 67);
            var b = new Builder();
            var count = variant == 0 ? 11 : 8;
            var spin = Range(rng, 0f, 6.28f);
            var heart = Vector3.up * 0.3f;
            for (var i = 0; i < count; i++)
            {
                var k = (i + 0.5f) / count;
                var outward = Around(spin + i * 2.39996f);
                var reach = Mathf.Lerp(0.15f, 0.70f, k) * (variant == 0 ? 1f : 0.8f);
                var height = Mathf.Lerp(1.0f, 0.35f, k) * (variant == 0 ? 1f : 0.75f) * Range(rng, 0.9f, 1.1f);
                var length = Range(rng, 0.82f, 1.05f) * (variant == 0 ? 1f : 0.82f);
                var roll = (float)rng.NextDouble();
                if (level >= Level.Far && i % 3 == 2) continue;
                GreatLeaf(b, level, outward * 0.05f - Vector3.up * 0.05f, outward * reach + Vector3.up * height, outward, Mathf.Lerp(0.55f, -0.2f, k), 1.0f, length, length * 0.98f, Guaimbe, 0.26f,
                    DeepGreens, heart, 0.42f + 0.24f * (1f - k), roll);
            }

            return Finish(b, name);
        }

        /// <summary>A stand of ferns (variants 0..1): three crowns of arching fronds grown into each other, knee to waist high.</summary>
        private static Mesh FernStand(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(8500 + variant * 71);
            var b = new Builder();
            var crowns = 3 + variant;
            for (var c = 0; c < crowns; c++)
            {
                var foot = Around(c * 2.2f + variant) * (c == 0 ? 0.1f : Range(rng, 0.55f, 0.85f));
                var size = (c == 0 ? 1.25f : Range(rng, 0.75f, 1.05f)) * (variant == 0 ? 1f : 0.85f);
                var count = c == 0 ? 11 : 8;
                var spin = Range(rng, 0f, 6.28f);
                for (var i = 0; i < count; i++)
                {
                    var k = (i + 0.5f) / count;
                    var outward = Around(spin + i * 2.39996f);
                    var rise = Mathf.Lerp(1.30f, 0.55f, k) + Range(rng, -0.1f, 0.1f);
                    var length = size * Range(rng, 0.85f, 1.1f);
                    var roll = (float)rng.NextDouble();
                    if (!Kept(level, i)) continue;
                    Frond(b, level, foot + outward * 0.03f - Vector3.up * 0.04f, outward, rise, Mathf.Lerp(1.3f, 1.6f, k), length, length * 0.30f, 0.35f, FernStrip, Understory,
                        foot + Vector3.up * 0.2f, 0.38f + 0.2f * (1f - k), roll);
                }
            }

            return Finish(b, name);
        }

        /// <summary>Bromeliad (variants 0..2: green, banded silver, in flower): a cup of stiff blades that holds the rain.</summary>
        private static Mesh Bromeliad(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var rng = new System.Random(8600 + variant * 73);
            var b = new Builder();
            Rosette(b, level, rng, Vector3.zero, Vector3.up, variant == 0 ? 0.62f : 0.50f, variant == 1 ? 13 : 16, variant == 1 ? Lichen : BroadGreens, variant == 2);
            return Finish(b, name);
        }

        // ---------------------------------------------------------------- what hangs and climbs

        /// <summary>Height the lianas are built at: whoever hangs one stretches it to the branch.</summary>
        internal const float LianaHeight = 8f;

        /// <summary>
        /// Lianas that hang from a crown (variants 0..3: leafy strands, two woody ropes twisted together, a loop between two
        /// branches, bare cords with beards of moss). Built upward from the ground; the top is lost in the leaves.
        /// </summary>
        private static Mesh Liana(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 3);
            var rng = new System.Random(8700 + variant * 79);
            var b = new Builder();
            Color low = Rgb(0.27f, 0.21f, 0.14f), high = Rgb(0.44f, 0.35f, 0.24f);
            Timber Rope(int sides, int rings) => new Timber
            {
                Sides = level == Level.Near ? sides : 3, Rings = level == Level.Near ? rings : level == Level.Mid ? Mathf.Max(3, rings / 2) : Mathf.Max(2, rings / 4),
                Knots = 0.05f, SwayFrom = 0.7f, SwayTo = 0f
            };

            switch (variant)
            {
                case 0:
                    for (var i = 0; i < 5; i++)
                    {
                        var at = Around(i * 2.4f) * Range(rng, 0.15f, 1.3f);
                        var from = Range(rng, 0.7f, 3.4f);
                        var bend = Around(i * 1.7f) * 0.12f;
                        Wood(b, Rope(4, 6).Through(at + Vector3.up * from, 0.010f).Through(at + bend + Vector3.up * Mathf.Lerp(from, LianaHeight, 0.5f), 0.018f).Through(at + Vector3.up * LianaHeight, 0.022f), low, high);
                        Strand(b, level, rng, at + Vector3.up * LianaHeight, LianaHeight - from + 0.25f, i % 2 == 0 ? VineFull : VineThin, DeepGreens, 0.44f);
                    }
                    break;
                case 1:
                    for (var i = 0; i < 2; i++)
                    {
                        var rope = Rope(6, 26);
                        for (var k = 0; k <= 9; k++)
                        {
                            // It lies in a bow on the ground before it climbs.
                            var t = k / 9f;
                            var a = i * Mathf.PI + t * 11f;
                            var y = k == 0 ? -0.15f : k == 1 ? 0.35f : Mathf.Lerp(0.35f, LianaHeight, (t - 0.11f) / 0.89f);
                            var drift = new Vector3(0.75f * Mathf.Exp(-t * 7f) + 0.35f * Mathf.Sin(t * 5f), 0f, 0.30f * Mathf.Sin(t * 3.4f + 1f));
                            rope.Through(drift + Around(a) * 0.062f + Vector3.up * y, Mathf.Lerp(0.052f, 0.034f, t) * (i == 0 ? 1f : 0.75f));
                        }
                        Wood(b, rope, low, high);
                    }
                    for (var i = 0; i < 4; i++)
                        Hanging(b, level, new Vector3(Range(rng, -0.1f, 0.3f), Range(rng, 3f, 7f), Range(rng, -0.1f, 0.3f)), Vector3.down, Around(i * 1.8f), Range(rng, 0.9f, 1.5f), 0.5f, 0.05f, VineThin, false, DeepGreens, 0.42f, (float)rng.NextDouble());
                    break;
                case 2:
                {
                    var rope = Rope(5, 20);
                    for (var k = 0; k <= 8; k++)
                    {
                        var x = k / 4f - 1f;
                        rope.Through(new Vector3(x * 2.6f, Mathf.Lerp(3.1f, LianaHeight, Mathf.Pow(Mathf.Abs(x), 1.7f)), 0.35f * Mathf.Sin(x * 4f)), Mathf.Lerp(0.055f, 0.040f, Mathf.Abs(x)));
                    }
                    Wood(b, rope, low, high);
                    for (var i = 0; i < 9; i++)
                    {
                        var x = Mathf.Lerp(-0.8f, 0.8f, (i + (float)rng.NextDouble()) / 9f);
                        var hold = new Vector3(x * 2.6f, Mathf.Lerp(3.1f, LianaHeight, Mathf.Pow(Mathf.Abs(x), 1.7f)), 0.35f * Mathf.Sin(x * 4f));
                        Hanging(b, level, hold, Vector3.down, Around(1.57f + Range(rng, -0.7f, 0.7f)), Range(rng, 0.7f, 1.5f), 0.55f, 0.04f, i % 3 == 0 ? Beard : VineFull, false, i % 3 == 0 ? Lichen : DeepGreens, 0.45f, (float)rng.NextDouble());
                    }
                    break;
                }
                default:
                    for (var i = 0; i < 6; i++)
                    {
                        var at = Around(i * 2.1f) * Range(rng, 0.2f, 1.7f);
                        var from = Range(rng, 0.2f, 4.2f);
                        Wood(b, Rope(4, 8).Through(at + Vector3.up * from, 0.008f).Through(at + Around(i) * 0.2f + Vector3.up * Mathf.Lerp(from, LianaHeight, 0.35f), 0.016f)
                            .Through(at - Around(i) * 0.1f + Vector3.up * Mathf.Lerp(from, LianaHeight, 0.7f), 0.020f).Through(at + Vector3.up * LianaHeight, 0.026f), low, high);
                        Hanging(b, level, at + Vector3.up * Range(rng, 4.5f, 7f), Vector3.down, Around(i * 1.3f), Range(rng, 0.9f, 1.8f), 0.45f, 0.02f, Beard, false, Lichen, 0.46f, (float)rng.NextDouble());
                    }
                    break;
            }

            return Finish(b, name);
        }

        /// <summary>
        /// What grows on a trunk (variants 0..2: imbé climbing by its own stem, bromeliads in the bark, fern and beards of
        /// moss). Stands on y = 0 against the plane z = 0 and faces +z; the bark curves away behind its edges.
        /// </summary>
        private static Mesh Climber(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var rng = new System.Random(8800 + variant * 83);
            var b = new Builder();
            Vector3 Out(float a) => new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            if (variant == 0)
            {
                var stem = new Timber { Sides = level == Level.Near ? 5 : 3, Rings = level == Level.Near ? 12 : 4, Knots = 0.05f };
                for (var k = 0; k <= 5; k++) stem.Through(new Vector3(0.13f * Mathf.Sin(k * 1.7f), k * 0.62f - 0.1f, 0.01f), Mathf.Lerp(0.032f, 0.014f, k / 5f));
                Wood(b, stem, Rgb(0.26f, 0.30f, 0.14f), Rgb(0.36f, 0.46f, 0.18f));
                for (var i = 0; i < 15; i++)
                {
                    var t = (i + 0.4f) / 15f;
                    var side = i % 2 == 0 ? 1f : -1f;
                    var outward = Out(side * Range(rng, 0.25f, 1.25f));
                    var foot = new Vector3(0.13f * Mathf.Sin(t * 5f * 1.7f), t * 3.0f, 0.02f);
                    var length = Mathf.Lerp(0.62f, 0.36f, t) * Range(rng, 0.85f, 1.15f);
                    var roll = (float)rng.NextDouble();
                    if (level >= Level.Far && i % 3 == 1) continue;
                    GreatLeaf(b, level, foot, foot + outward * Range(rng, 0.10f, 0.22f) + Vector3.up * 0.10f, outward, Range(rng, -0.75f, -0.35f), 0.5f, length, length * 0.98f, Imbe, 0.30f, DeepGreens,
                        new Vector3(0f, foot.y, -0.5f), Range(rng, 0.36f, 0.58f), roll, level == Level.Near);
                }
            }
            else if (variant == 1)
            {
                for (var i = 0; i < 4; i++)
                {
                    var at = new Vector3(Range(rng, -0.28f, 0.28f), 0.35f + i * 0.72f + Range(rng, -0.15f, 0.15f), 0.02f);
                    Rosette(b, level, rng, at, (Out(at.x * 1.6f) + Vector3.up * 0.75f).normalized, Range(rng, 0.40f, 0.60f), 12, i == 1 ? Lichen : BroadGreens, i == 2);
                    Hanging(b, level, at + Vector3.up * 0.05f, Vector3.down, Out(at.x), Range(rng, 0.7f, 1.2f), 0.40f, 0.03f, Beard, false, Lichen, 0.42f, (float)rng.NextDouble(), 0.6f);
                }
            }
            else
            {
                for (var i = 0; i < 5; i++)
                {
                    var at = new Vector3(Range(rng, -0.30f, 0.30f), 0.75f + i * 0.58f, 0.03f);
                    var face = Out(at.x * 1.8f);
                    Hanging(b, level, at, (Vector3.down + face * 0.12f).normalized, face, Range(rng, 0.75f, 1.05f), Range(rng, 0.85f, 1.1f), 0.20f, i % 2 == 0 ? FernMantle : LeafMantle, true, Understory, 0.46f, (float)rng.NextDouble(), 0.5f);
                }
            }

            return Finish(b, name);
        }

        /// <summary>
        /// The green cover of a wet rock face, about 3 m wide and high (variants 0..2: leaves in layers, hanging fern and
        /// bromeliads, vines and beards that fall free). Stands on y = 0 against z = 0, faces +z.
        /// </summary>
        private static Mesh WallMantle(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var rng = new System.Random(8900 + variant * 89);
            var b = new Builder();
            void Sheet(Vector3 hold, float length, float width, float off, Rect uv, Greens g, float lit) =>
                Hanging(b, level, hold, (Vector3.down + Vector3.forward * off).normalized, (Vector3.forward + Vector3.right * Range(rng, -0.45f, 0.45f)).normalized, length, width, 0.09f, uv, true, g, lit,
                    (float)rng.NextDouble(), 0.45f);
            if (variant == 0)
            {
                // Lower rows first and further back, so each one hangs over the next.
                for (var row = 0; row < 3; row++)
                for (var i = 0; i < 3 - row % 2; i++)
                {
                    var x = (i - (2 - row % 2) * 0.5f) * 1.05f + Range(rng, -0.2f, 0.2f);
                    Sheet(new Vector3(x, 1.35f + row * 0.92f + Range(rng, -0.12f, 0.12f), 0.05f + row * 0.03f), Range(rng, 1.35f, 1.7f), Range(rng, 1.4f, 1.75f), 0.10f, row == 1 && i == 0 ? FernMantle : LeafMantle,
                        row == 1 ? Understory : DeepGreens, 0.38f + row * 0.06f);
                }
                for (var i = 0; i < 4; i++)
                    Strand(b, level, rng, new Vector3(Range(rng, -1.2f, 1.2f), Range(rng, 1.2f, 2.6f), 0.18f), Range(rng, 1.2f, 2.4f), VineFull, DeepGreens, 0.44f);
            }
            else if (variant == 1)
            {
                for (var i = 0; i < 6; i++)
                    Sheet(new Vector3(Range(rng, -1.2f, 1.2f), 0.95f + i * 0.42f, 0.04f), Range(rng, 1.0f, 1.35f), Range(rng, 1.15f, 1.5f), 0.28f, FernMantle, Understory, Range(rng, 0.40f, 0.54f));
                for (var i = 0; i < 4; i++)
                    Rosette(b, level, rng, new Vector3(Range(rng, -1.2f, 1.2f), Range(rng, 0.8f, 2.9f), 0.03f), new Vector3(Range(rng, -0.3f, 0.3f), 0.7f, 0.8f).normalized, Range(rng, 0.42f, 0.62f), 13, i == 0 ? Lichen : BroadGreens, i == 3);
                for (var i = 0; i < 3; i++)
                {
                    var outward = new Vector3(Range(rng, -0.6f, 0.6f), 0f, 1f).normalized;
                    var foot = new Vector3(Range(rng, -1f, 1f), Range(rng, 1.4f, 3f), 0f);
                    GreatLeaf(b, level, foot, foot + outward * 0.35f + Vector3.up * 0.15f, outward, -0.4f, 0.8f, 0.75f, 0.72f, Guaimbe, 0.26f, DeepGreens, foot - Vector3.forward, 0.46f, (float)rng.NextDouble());
                }
            }
            else
            {
                for (var i = 0; i < 8; i++)
                    Strand(b, level, rng, new Vector3(Range(rng, -1.35f, 1.35f), 3.2f + Range(rng, -0.5f, 0.3f), Range(rng, 0.10f, 0.35f)), Range(rng, 1.8f, 3.6f), i % 3 == 0 ? VineThin : VineFull, i % 2 == 0 ? DeepGreens : Understory, Range(rng, 0.40f, 0.54f));
                for (var i = 0; i < 4; i++)
                    Hanging(b, level, new Vector3(Range(rng, -1.2f, 1.2f), 3f, 0.12f), Vector3.down, Vector3.forward, Range(rng, 1.2f, 2.2f), 0.55f, 0.02f, Beard, false, Lichen, 0.46f, (float)rng.NextDouble());
                for (var i = 0; i < 3; i++) Sheet(new Vector3((i - 1) * 0.95f, 3.35f, 0.06f), 1.25f, 1.45f, 0.18f, i == 1 ? FernMantle : LeafMantle, Understory, 0.52f);
            }

            return Finish(b, name);
        }

        // ---------------------------------------------------------------- wood

        /// <summary>
        /// Buttress roots (variants 0..1): thin walls of wood that leave the trunk high up and run out over the ground, each with
        /// its own height, reach and bend. Built for a trunk of radius 1; the bottom goes well into the earth for the slopes.
        /// </summary>
        private static Mesh Buttress(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(9000 + variant * 97);
            var b = new Builder();
            var fins = 6 + variant;
            var steps = level == Level.Near ? 9 : level == Level.Mid ? 6 : 3;
            Color low = variant == 0 ? Rgb(0.28f, 0.26f, 0.20f) : Rgb(0.21f, 0.165f, 0.11f), high = variant == 0 ? Rgb(0.50f, 0.46f, 0.37f) : Rgb(0.41f, 0.33f, 0.23f);
            for (var f = 0; f < fins; f++)
            {
                var a = (f + Range(rng, -0.24f, 0.24f)) * Mathf.PI * 2f / fins;
                var outward = Around(a);
                var side = Vector3.Cross(Vector3.up, outward);
                var tall = Range(rng, 2.0f, 3.5f);
                var reach = Range(rng, 1.9f, 3.1f);
                var bend = Range(rng, -0.55f, 0.55f);
                var wave = Range(rng, 0f, 6.28f);
                var start = b.Vertices.Count;
                const float sunk = 1.3f;
                var run = 0f;
                var last = Vector3.zero;
                Vector3 Line(float t) => outward * Mathf.Lerp(0.72f, reach, t) + side * (bend * t * t + 0.10f * Mathf.Sin(wave + t * 5f) * t);
                for (var i = 0; i <= steps; i++)
                {
                    var t = i / (float)steps;
                    var at = Line(t);
                    var along = (Line(Mathf.Min(1f, t + 0.04f)) - Line(Mathf.Max(0f, t - 0.04f))).normalized;
                    var across = Vector3.Cross(Vector3.up, along);
                    // The crest falls in a hollow curve and creeps along the ground at its end.
                    var crest = tall * Mathf.Pow(1f - t, 1.75f) + 0.24f * (1f - t * t) - 0.10f;
                    var thick = Mathf.Lerp(0.30f, 0.13f, Mathf.Sqrt(t));
                    var foot = thick * 1.45f;
                    // The grain follows the crest down from the trunk and out along the ground.
                    var tip = at + Vector3.up * crest;
                    if (i > 0) run += Vector3.Distance(tip, last);
                    last = tip;
                    var rise = new Vector3(0f, 1f, 0f);
                    // A cross-section of five: foot, shoulder, crest, shoulder, foot.
                    for (var s = 0; s < 5; s++)
                    {
                        var x = s == 0 ? -foot : s == 1 ? -thick * 0.72f : s == 2 ? 0f : s == 3 ? thick * 0.72f : foot;
                        var y = s == 0 || s == 4 ? -sunk : s == 2 ? crest : Mathf.Max(-0.4f, crest - thick * 0.75f);
                        var n = s == 2 ? (rise + along * 0.7f).normalized : (across * Mathf.Sign(x) + rise * 0.18f).normalized;
                        var shade = Mathf.Lerp(0.80f, 1.12f, s == 2 ? 1f : 0.35f) * Mathf.Lerp(0.92f, 1.05f, t);
                        var c = Color.Lerp(low, high, Mathf.Clamp01((y + 0.2f) * 0.6f + 0.25f)) * shade;
                        c.a = 0f;
                        b.Add(at + across * x + rise * y, n, c, new Vector4(0f, 1f, 0f, 1f), new Vector2(0.5f, -3f), new Vector4((crest - y) * 0.55f + s * 0.02f + f * 0.37f, run * 0.36f, shade, -1f));
                    }
                }

                for (var i = 0; i < steps; i++)
                for (var s = 0; s < 4; s++)
                {
                    var k = start + i * 5 + s;
                    var inside = Line((i + 0.5f) / steps) - Vector3.up * 0.6f;
                    b.Tri(k, k + 5, k + 1, inside);
                    b.Tri(k + 1, k + 5, k + 6, inside);
                }

                var end = start + steps * 5;
                b.Tri(end, end + 1, end + 2, Line(0.8f) - Vector3.up * 0.3f);
                b.Tri(end, end + 2, end + 4, Line(0.8f) - Vector3.up * 0.3f);
                b.Tri(end + 4, end + 2, end + 3, Line(0.8f) - Vector3.up * 0.3f);
            }

            return Finish(b, name);
        }

        /// <summary>Fallen trunk under its garden (variants 0..1, the measures of "tronco_caido"): moss, ferns, bromeliads and vines along its back.</summary>
        private static Mesh MossyLog(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(9100 + variant * 101);
            var b = new Builder();
            var half = variant == 0 ? 2.1f : 2.8f;
            var girth = variant == 0 ? 0.30f : 0.38f;
            var axis = Vector3.up * (girth * 0.78f);
            Vector3 On(float x) => axis + new Vector3(x * half, 0.05f * Mathf.Sin(x * 3f), 0.10f * Mathf.Sin(x * 2.2f + variant));
            Wood(b, new Timber { Sides = level == Level.Near ? 11 : level == Level.Mid ? 7 : 5, Rings = level == Level.Near ? 14 : level == Level.Mid ? 7 : 3, Knots = 0.13f, Turn = variant * 3f, SwayTo = 0f }
                .Through(On(-1f), girth * 1.12f).Through(On(-0.5f), girth).Through(On(0.1f), girth * 0.95f).Through(On(0.6f), girth * 0.86f).Through(On(1f), girth * 0.70f),
                Rgb(0.24f, 0.27f, 0.14f), Rgb(0.36f, 0.36f, 0.20f));
            // The open end: pale rotten wood with a dark hollow.
            var cut = On(-1f);
            var ring = b.Vertices.Count;
            b.Add(cut + Vector3.right * 0.16f, Vector3.left, Rgb(0.12f, 0.09f, 0.06f), Vector4.zero, new Vector2(0.5f, 1f));
            for (var i = 0; i <= 9; i++)
            {
                var a = i * Mathf.PI * 2f / 9f;
                b.Add(cut + new Vector3(-0.03f, Mathf.Cos(a) * girth * 1.08f, Mathf.Sin(a) * girth * 1.08f), Vector3.left, Rgb(0.52f, 0.42f, 0.27f) * (i % 2 == 0 ? 1f : 0.86f), Vector4.zero, new Vector2(0.5f, 1f));
            }
            for (var i = 0; i < 9; i++) b.Tri(ring, ring + 1 + i, ring + 2 + i, cut + Vector3.right);
            // Stubs of the limbs it had.
            for (var i = 0; i < 2 && level <= Level.Mid; i++)
            {
                var from = On(i == 0 ? -0.15f : 0.55f);
                var to = from + new Vector3(0.18f, 0.45f, i == 0 ? 0.42f : -0.38f);
                Wood(b, new Timber { Sides = 5, Rings = 3, Knots = 0.08f, SwayTo = 0f }.Through(from, girth * 0.34f).Through(to, girth * 0.16f), Rgb(0.24f, 0.24f, 0.14f), Rgb(0.38f, 0.33f, 0.20f));
            }

            var count = variant == 0 ? 5 : 7;
            for (var i = 0; i < count; i++)
            {
                var x = Mathf.Lerp(-0.88f, 0.9f, (i + 0.25f + 0.5f * (float)rng.NextDouble()) / count);
                var top = On(x) + Vector3.up * (girth * 0.86f);
                var side = i % 2 == 0 ? 1f : -1f;
                if (i % 3 == 1) Rosette(b, level, rng, top, new Vector3(0f, 1f, side * 0.35f).normalized, Range(rng, 0.32f, 0.46f), 11, BroadGreens, i == 1);
                else
                    for (var k = 0; k < 6; k++)
                    {
                        var outward = Around(k * 2.39996f + i);
                        var length = Range(rng, 0.45f, 0.75f);
                        var roll = (float)rng.NextDouble();
                        if (!Kept(level, k)) continue;
                        Frond(b, level, top - Vector3.up * 0.05f, outward, Range(rng, 0.6f, 1.2f), 1.5f, length, length * 0.30f, 0.35f, FernStrip, Understory, top, 0.44f, roll);
                    }
                // Small leaves drape down one side.
                Hanging(b, level, On(x + 0.12f) + new Vector3(0f, girth * 0.98f, side * girth * 0.25f), (Vector3.down + Vector3.forward * (side * 0.75f)).normalized, new Vector3(0f, 0.5f, side).normalized,
                    girth * 2.6f, girth * 2.8f, 0.14f, LeafMantle, true, DeepGreens, 0.42f, (float)rng.NextDouble(), 0.3f);
            }

            return Finish(b, name);
        }

        /// <summary>A drift of dead leaves (variants 0..1), some lying flat in layers and a few curled on top. Follows the ground; never seen from afar.</summary>
        private static Mesh LitterPatch(int variant, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(9200 + variant * 103);
            var b = new Builder();
            // Five small drifts, each turned its own way: the leaves keep the size of a hand and no pattern repeats in sight.
            for (var layer = 0; layer < 5; layer++)
            {
                var size = Range(rng, 1.15f, 1.45f);
                var turn = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
                var shift = layer == 4 ? Vector3.zero : Around(layer * Mathf.PI * 0.5f + Range(rng, -0.35f, 0.35f)) * (variant == 0 ? 0.62f : 0.85f);
                var uv = (layer + variant) % 3 == 2 ? ThinLitter : ThickLitter;
                const int grid = 2;
                var start = b.Vertices.Count;
                for (var j = 0; j <= grid; j++)
                for (var i = 0; i <= grid; i++)
                {
                    float x = i / (float)grid - 0.5f, z = j / (float)grid - 0.5f;
                    var edge = Mathf.Clamp01(1f - 2f * Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
                    var at = turn * new Vector3(x, 0f, z) * size + shift + Vector3.up * (0.014f + 0.007f * layer + 0.035f * edge);
                    var light = Mathf.Clamp01(0.50f + Range(rng, -0.18f, 0.2f));
                    var c = Shade(Dry.Dark, Dry.Mid, Dry.Light, light);
                    // Here and there a leaf that is still yellow, or already the colour of the earth.
                    c = Color.Lerp(c, new Color(0.66f, 0.58f, 0.24f), 0.5f * (float)rng.NextDouble());
                    c.a = 0f;
                    // 3 and up in the painting's roll: it lies on the ground, so being seen edge-on must not thin it.
                    b.Add(at, Vector3.up, c, new Vector4(0f, 0f, 0f, OwnColour), new Vector2(light, -1f),
                        new Vector4(Mathf.Lerp(uv.xMin, uv.xMax, Mathf.Lerp(0.02f, 0.98f, x + 0.5f)), Mathf.Lerp(uv.yMin, uv.yMax, Mathf.Lerp(0.02f, 0.98f, z + 0.5f)), 0f, 3.1f + 0.15f * layer));
                }

                for (var j = 0; j < grid; j++)
                for (var i = 0; i < grid; i++)
                {
                    var k = start + j * (grid + 1) + i;
                    b.Triangles.Add(k); b.Triangles.Add(k + grid + 1); b.Triangles.Add(k + 1);
                    b.Triangles.Add(k + 1); b.Triangles.Add(k + grid + 1); b.Triangles.Add(k + grid + 2);
                }
            }

            return Finish(b, name);
        }

        // ---------------------------------------------------------------- the roof of a cleft

        /// <summary>
        /// A tree that grew out of the foot of a rock wall and leaned over the gap for light (variants 0..2). It stands at x = 0,
        /// arches toward +x and carries a flat roof of leaves over the way, seven metres up, with vines that fall from its rim.
        /// </summary>
        private static Mesh Arch(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            var rng = new System.Random(9300 + variant * 107);
            var b = new Builder();
            var tall = new[] { 6.6f, 7.8f, 5.9f }[variant];
            var span = new[] { 8.2f, 9.6f, 7.0f }[variant];
            var girth = new[] { 0.26f, 0.32f, 0.22f }[variant];
            Vector3 Bow(float t) => new Vector3(span * Mathf.Pow(t, 1.35f), tall * Mathf.Sin(Mathf.Min(1f, t * 1.12f) * Mathf.PI * 0.5f) - 0.5f * t * t, 0.7f * Mathf.Sin(t * 4f + variant * 2f));
            var trunk = new Timber { Sides = level == Level.Near ? 9 : level == Level.Mid ? 6 : 4, Rings = level == Level.Near ? 18 : level == Level.Mid ? 8 : 4, Knots = 0.12f, Turn = variant, SwayTo = 0.12f, ShadeTo = 0.7f };
            trunk.Through(new Vector3(-0.35f, -0.9f, 0f), girth * 1.7f);
            for (var i = 0; i <= 6; i++) trunk.Through(Bow(i / 6f), girth * Mathf.Lerp(1.1f, 0.30f, i / 6f));
            Wood(b, trunk, NaturePalette.Slot("barkdark"), Rgb(0.46f, 0.38f, 0.27f));

            var masses = new[] { 6, 7, 5 }[variant];
            var sphere = level >= Level.Far ? UnitSphere(1) : UnitSphere(level == Level.Near ? 1 : 0);
            var crown = Bow(0.72f) + Vector3.up * 0.8f;
            for (var m = 0; m < masses; m++)
            {
                var t = Mathf.Lerp(0.42f, 1.04f, (m + 0.3f) / masses);
                var side = m % 2 == 0 ? 1f : -1f;
                var from = Bow(Mathf.Min(1f, t));
                var middle = from + new Vector3(Range(rng, -0.3f, 0.5f), Range(rng, 0.7f, 1.3f), side * Range(rng, 0.7f, 1.9f));
                var radii = new Vector3(Range(rng, 1.7f, 2.3f), Range(rng, 0.85f, 1.15f), Range(rng, 1.8f, 2.5f));
                if (level <= Level.Mid)
                    Wood(b, new Timber { Sides = level == Level.Near ? 6 : 3, Rings = 4, Knots = 0.08f, SwayFrom = 0.1f, SwayTo = 0.3f }
                        .Through(Bow(t - 0.12f), girth * 0.42f).Through(Vector3.Lerp(from, middle, 0.45f) - Vector3.up * 0.1f, girth * 0.30f).Through(middle, girth * 0.12f), Rgb(0.32f, 0.27f, 0.18f), Rgb(0.44f, 0.37f, 0.25f));
                float Lit(Vector3 dir) => Mathf.Clamp01(0.50f + dir.y * 0.34f + (Noise(middle + dir * 2f) - 0.5f) * 0.3f);
                var center = new Vector4(crown.x, crown.y, crown.z, 1f);
                var start = b.Vertices.Count;
                var shrink = level >= Level.Far ? 1.02f : 0.72f;
                foreach (var u in sphere.Vertices)
                {
                    var bump = 1f + (Noise(u * 2.6f + middle) - 0.5f) * 0.45f;
                    var c = level >= Level.Far ? Shade(DeepGreens.Dark, BroadGreens.Mid, BroadGreens.Light, Lit(u)) : Shade(DeepGreens.Dark * 0.8f, DeepGreens.Dark, DeepGreens.Mid, Lit(u) * 0.7f);
                    c.a = 0.35f;
                    b.Add(middle + Vector3.Scale(u, radii) * (shrink * bump), u, c, center, new Vector2(Lit(u) * (level >= Level.Far ? 1f : 0.6f), -1f), level >= Level.Far ? Vector4.zero : new Vector4(0.45f, 0f, 0f, -2f));
                }
                for (var k = 0; k < sphere.Triangles.Count; k += 3)
                    b.Tri(start + sphere.Triangles[k], start + sphere.Triangles[k + 1], start + sphere.Triangles[k + 2], middle);
                if (level >= Level.Far) continue;

                var sheets = level == Level.Near ? 26 : 13;
                for (var i = 0; i < sheets; i++)
                {
                    var y = 1f - 2f * (i + 0.5f) / sheets;
                    var a = m + i * 2.39996f;
                    var r = Mathf.Sqrt(1f - y * y);
                    var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    var own = Gradient(dir, radii);
                    var down = Vector3.ProjectOnPlane(Vector3.down + new Vector3(dir.x, 0f, dir.z) * 0.8f, own);
                    if (down.sqrMagnitude < 0.02f) down = Vector3.ProjectOnPlane(Around(a), own);
                    down = (down.normalized + own * Range(rng, 0.0f, 0.3f)).normalized;
                    var size = Range(rng, 1.35f, 1.9f) * (level == Level.Mid ? 1.35f : 1f);
                    var at = middle + Vector3.Scale(dir, radii) * Range(rng, 0.86f, 1.04f) - down * (size * 0.45f);
                    Hanging(b, level, at, down, Vector3.ProjectOnPlane(own, down).normalized, size, size, 0.07f, i % 7 == 3 ? FernMantle : LeafMantle, true, i % 3 == 0 ? BroadGreens : Understory, Lit(dir) - 0.05f, (float)rng.NextDouble(), 0.6f);
                }
            }

            // Vines from the rim, longer at the sides than over the middle, where the hero walks.
            for (var i = 0; i < 11; i++)
            {
                var t = Mathf.Lerp(0.30f, 1f, (i + (float)rng.NextDouble()) / 11f);
                var hold = Bow(t) + new Vector3(0f, 0.2f, Range(rng, -2.4f, 2.4f));
                var length = Mathf.Min(hold.y - 3.0f, Range(rng, 1.2f, 3.4f)) * (Mathf.Abs(hold.z) > 1.5f ? 1.15f : 1f);
                if (length < 0.8f || (level >= Level.Far && i % 2 == 1)) continue;
                if (i % 4 == 2) Hanging(b, level, hold, Vector3.down, Around(i), length * 0.7f, 0.6f, 0.03f, Beard, false, Lichen, 0.46f, (float)rng.NextDouble());
                else Strand(b, level, rng, hold, length, i % 3 == 0 ? VineThin : VineFull, DeepGreens, 0.44f);
            }

            // Its trunk is a garden too.
            if (level <= Level.Mid)
                for (var i = 0; i < 4; i++)
                {
                    var at = Bow(0.20f + 0.17f * i) + Vector3.up * (girth * 0.7f);
                    Rosette(b, level, rng, at, new Vector3(-0.35f, 1f, i % 2 == 0 ? 0.5f : -0.5f).normalized, Range(rng, 0.40f, 0.60f), 12, i == 1 ? Lichen : BroadGreens, i == 2);
                    Hanging(b, level, at - Vector3.up * (girth * 1.2f), Vector3.down, Around(i * 1.1f), Range(rng, 0.8f, 1.3f), 0.45f, 0.02f, Beard, false, Lichen, 0.44f, (float)rng.NextDouble());
                }

            return Finish(b, name);
        }
    }
}
