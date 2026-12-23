using UnityEngine;

namespace Zeldexile.World.Region
{
    public static partial class StylizedTree
    {
        /// <summary>
        /// A conifer of the anime highlands (variants 0..1): a full-length trunk carrying whorls of painted boughs that
        /// leave it, droop and lift their tips, longer and lower toward the foot, around a dark inner spire.
        /// </summary>
        private static Mesh Pine(int variant, Level level, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(700 + variant * 13);
            var height = new[] { 9f, 12f }[variant];
            var reach = new[] { 2.3f, 2.8f }[variant];
            var bottom = height * 0.15f;
            var lean = new Vector3(Range(rng, -0.12f, 0.12f), 0f, Range(rng, -0.12f, 0.12f));
            Vector3 Axis(float y) => new Vector3(lean.x * y / height, y, lean.z * y / height) + lean * (Mathf.Sin(y * 0.7f) * 0.3f);
            // Full skirts that narrow in a gentle bow to a thin leader.
            float Spread(float y)
            {
                var t = Mathf.InverseLerp(bottom, height, y);
                return reach * Mathf.Pow(1f - t, 0.86f) * Mathf.SmoothStep(0.72f, 1f, t * 5f) + 0.12f;
            }

            var b = new Builder();
            var low = NaturePalette.Slot("barkdark");
            var dark = Leaf("cypress", 0.74f, 0.78f, 0.72f);
            var mid = Leaf("cypress", 1.14f, 1.08f, 0.82f);
            var light = Leaf("leaf", 0.98f, 1.04f, 0.86f);
            var heart = Axis(height * 0.45f);

            if (level >= Level.Far)
            {
                var far = level == Level.Far;
                Wood(b, new Timber { Sides = far ? 4 : 3, Rings = 1, Knots = 0f }
                    .Through(Vector3.down * 0.2f, 0.3f).Through(Axis(height * 0.3f), 0.2f), low, low);
                int skirts = far ? 5 : 2, segments = far ? 8 : 5;
                for (var i = 0; i < skirts; i++)
                {
                    var y0 = Mathf.Lerp(bottom * 0.75f, height * 0.80f, i / (float)skirts);
                    var y1 = Mathf.Min(height, y0 + (height - bottom) / skirts * (far ? 1.75f : 1.5f));
                    if (i == skirts - 1) y1 = height * 1.01f;
                    var axis = Axis((y0 + y1) * 0.45f);
                    var rim = new int[segments];
                    var tone = 0.38f + 0.3f * i / skirts;
                    for (var s = 0; s < segments; s++)
                    {
                        var a = i * 0.7f + s * Mathf.PI * 2f / segments;
                        var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var whorl = Noise(new Vector3(a * 3f, i * 5.3f, variant)) - 0.5f;
                        var p = Axis(y0) + radial * (Spread(y0 + height * 0.03f) * (0.98f + whorl * 0.3f)) + Vector3.up * (whorl * 0.5f);
                        rim[s] = b.Add(p, (radial + Vector3.up * 0.35f).normalized, Shade(dark, mid, light, tone + whorl * 0.2f), Vector4.zero, new Vector2(tone, -1f));
                    }
                    var peak = b.Add(Axis(y1), Vector3.up, Shade(dark, mid, light, tone + 0.22f), Vector4.zero, new Vector2(tone + 0.22f, -1f));
                    var under = b.Add(Axis(y0 + 0.2f), Vector3.down, dark, Vector4.zero, new Vector2(0f, -1f));
                    for (var s = 0; s < segments; s++)
                    {
                        var n = (s + 1) % segments;
                        b.Tri(rim[s], peak, rim[n], axis);
                        b.Tri(rim[s], rim[n], under, axis);
                    }
                }
                return Finish(b, name);
            }

            var near = level <= Level.Near;
            Wood(b, new Timber { Sides = near ? 10 : 6, Rings = near ? 10 : 4, Flare = 0.45f, FlareHeight = 0.8f, Toes = 4, Knots = 0.05f, SwayTo = 0.6f, ShadeTo = 0.5f }
                .Through(Vector3.down * 0.3f, 0.30f).Through(Axis(height * 0.2f), 0.24f)
                .Through(Axis(height * 0.6f), 0.13f).Through(Axis(height * 0.98f), 0.02f), low, NaturePalette.Slot("bark") * 0.9f);

            // The inner spire keeps daylight from crossing the tree.
            var sides = near ? 8 : 5;
            var foot = new int[sides];
            var deep = Color.Lerp(dark, mid, 0.25f) * 0.85f;
            deep.a = 1f;
            for (var s = 0; s < sides; s++)
            {
                var a = s * Mathf.PI * 2f / sides;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                foot[s] = b.Add(Axis(bottom * 1.35f) + radial * (reach * 0.17f), radial, deep, Vector4.zero, new Vector2(0.05f, -1f));
            }
            var spire = b.Add(Axis(height * 0.93f), Vector3.up, dark, Vector4.zero, new Vector2(0.15f, -1f));
            for (var s = 0; s < sides; s++) b.Tri(foot[s], spire, foot[(s + 1) % sides], Axis(height * 0.4f));

            var whorls = near ? new[] { 20, 25 }[variant] : new[] { 9, 11 }[variant];
            var turn = Range(rng, 0f, 6.28f);
            for (var i = 0; i < whorls; i++)
            {
                var t = i / (whorls - 1f);
                // Closer together toward the top.
                var y = Mathf.Lerp(bottom, height * 0.955f, 1f - Mathf.Pow(1f - t, 1.18f));
                var spread = Spread(y);
                var boughs = Mathf.Max(4, Mathf.RoundToInt(Mathf.Lerp(near ? 9f : 7f, 4f, t)));
                // Up close a second ring of short, steep boughs clothes the trunk behind the long ones.
                var inner = near && t < 0.85f ? level == Level.Close ? boughs * 2 - 3 : boughs - 2 : 0;
                for (var k = 0; k < boughs + inner; k++)
                {
                    var young = k >= boughs;
                    // Their own dice: however many there are, the long boughs stay the same in every version.
                    var dice = young ? new System.Random(9000 + variant * 5003 + i * 131 + k - boughs) : rng;
                    var a = turn + i * 2.39996f + (young ? (k - boughs) * 2.39996f : k * Mathf.PI * 2f / boughs) + Range(dice, -0.28f, 0.28f);
                    var length = spread * Range(dice, 0.74f, 1.22f) * (young ? (k - boughs) % 2 == 0 ? 0.56f : 0.78f : 1.05f);
                    var root = Axis(y + Range(dice, -0.30f, 0.30f));
                    var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    // Young boughs near the top still point up; old ones hang and turn up again at the end.
                    var droop = Mathf.Lerp(0.62f, -0.70f, t * t) + Range(dice, -0.20f, 0.20f) + (young ? 0.45f : 0f);
                    // Each bough rolls a little around its own stem.
                    var side = Quaternion.AngleAxis(Range(dice, -20f, 20f), radial) * Vector3.Cross(Vector3.up, radial);
                    var width = length * (young ? 0.62f : near ? 0.42f : 0.58f) * Mathf.Lerp(1f, 1.15f, t);
                    var roll = (float)dice.NextDouble();
                    var tone = (young ? 0.22f : 0.36f) + 0.26f * t + Range(dice, -0.13f, 0.13f);
                    var steps = near && !young ? 3 : 2;
                    var start = b.Vertices.Count;
                    for (var j = 0; j <= steps; j++)
                    {
                        var v = j / (float)steps;
                        var spine = root + radial * (length * v) + Vector3.down * (length * droop * (v * 1.25f - v * v * 0.62f));
                        // A roof section: the middle is the ridge, the sides fall.
                        for (var e = -1; e <= 1; e++)
                        {
                            var p = spine + side * (e * width) - Vector3.up * (e == 0 ? 0f : width * 0.62f);
                            var d = p - heart;
                            var round = new Vector3(d.x / reach, d.y / height * 1.3f, d.z / reach).normalized;
                            var n = ((radial + Vector3.up * 0.75f + side * (e * 0.35f)).normalized + round * 0.7f).normalized;
                            var exposure = Mathf.Clamp01(tone + v * 0.36f - 0.12f);
                            b.Add(p, n, Shade(dark, mid, light, exposure), new Vector4(root.x, root.y, root.z, 0f), new Vector2(exposure, -1f),
                                new Vector4(0.625f + (roll > 0.5f ? 0.25f : 0f) + e * 0.118f, 0.5f + Mathf.Lerp(0.008f, 0.492f, v), v, 1f + roll * 0.99f));
                        }
                    }

                    for (var j = 0; j < steps; j++)
                    for (var e = 0; e < 2; e++)
                    {
                        var q = start + j * 3 + e;
                        b.Triangles.Add(q); b.Triangles.Add(q + 3); b.Triangles.Add(q + 1);
                        b.Triangles.Add(q + 1); b.Triangles.Add(q + 3); b.Triangles.Add(q + 4);
                    }
                }
            }

            return Finish(b, name);
        }
    }
}
