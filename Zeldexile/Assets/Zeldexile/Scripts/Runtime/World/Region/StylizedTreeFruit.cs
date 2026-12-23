using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    public static partial class StylizedTree
    {
        /// <summary>TEXCOORD2.w of each fruit's skin: the shader paints rind, speckled pear or cone scales by it.</summary>
        private const float Rind = 0.2f, Pear = 0.3f, Cone = 0.4f;

        /// <summary>
        /// Fruit hanging among the leaves: each one is set into the skin of a mass, under a sprig of its own that falls
        /// over its shoulders, with another behind it. Each fruit carries its rank, and the foliage shader shows only as
        /// many as a tree's own density allows (some trees laden, some nearly bare); the sprigs stay as foliage.
        /// </summary>
        private static void AddFruit(Builder b, System.Random rng, Layout plan, Level level)
        {
            var spec = plan.Spec;
            var lobes = plan.Lobes;
            var petal = spec.Fruit == "petal";
            var cone = spec.Fruit == "cone";
            var pear = spec.Fruit == "pear";
            var size = spec.FruitSize * (petal || cone ? 1f : Mathf.Clamp(spec.CrownRadius / 2.2f, 1f, 1.2f));
            // Far fruit is a speck of color: eight faces, two in three left out, the rest a little larger.
            var speck = level == Level.Far;
            if (petal && speck) return;
            var sphere = speck ? Octahedron() : UnitSphere(level == Level.Close ? 2 : level == Level.Near ? 1 : 0);
            var count = spec.FruitCount;
            var placed = 0;
            var taken = new List<Vector3>();
            for (var attempt = 0; placed < count && attempt < count * 40; attempt++)
            {
                var lobe = lobes[cone ? rng.Next(lobes.Count) : rng.Next(lobes.Count - spec.Ring)];
                var a = Range(rng, 0f, Mathf.PI * 2f);
                var y = cone ? Range(rng, 0.1f, 0.7f) : petal ? Range(rng, -0.1f, 0.85f) : Range(rng, -0.65f, 0.4f);
                var group = cone || petal ? 1 : rng.NextDouble() < 0.35 ? 1 : rng.Next(2, 4);
                for (var g = 0; g < group && placed < count; g++)
                {
                    // Cluster mates sit on the same lobe, a fruit's width or so apart.
                    var spread = g == 0 ? 0f : 2.6f * size / Mathf.Max(0.3f, lobe.Radii.x);
                    var ga = a + Range(rng, -spread, spread);
                    var gy = Mathf.Clamp(y + Range(rng, -spread, spread * 0.4f), -0.75f, 0.85f);
                    var r = Mathf.Sqrt(Mathf.Max(0f, 1f - gy * gy));
                    var dir = new Vector3(Mathf.Cos(ga) * r, gy, Mathf.Sin(ga) * r);
                    if (!LobeSurface(lobe, dir, out var surface)) continue;
                    var normal = Gradient(dir, lobe.Radii);
                    // As deep as the sprays are loose: half of it behind their tips, hanging a little.
                    var at = surface + normal * (petal ? spec.TuftSize * 0.30f : cone ? size * 1.2f : size * 0.60f + spec.TuftSize * 0.19f)
                        - (petal || cone ? Vector3.zero : Vector3.up * size * 0.7f);
                    if (Buried(at, lobe, lobes) || Crowded(at, taken, size * 2.15f)) continue;
                    taken.Add(at);
                    var mark = new Vector2((placed + 0.5f) / Mathf.Max(1, count), 1f);
                    placed++;
                    if (speck && placed % 3 != 0) continue;
                    if (petal)
                    {
                        Blossom(b, at, (normal + Vector3.up * 0.4f).normalized, size, mark, level);
                        continue;
                    }

                    Body(b, sphere, at, size * (speck ? 1.55f : 1f), normal, mark, spec, pear ? Pear : cone ? Cone : Rind, speck);
                    if (speck || cone) continue;
                    var light = Mathf.Clamp01(Exposure(plan, lobe, at, normal, out var whole));
                    var out_ = Vector3.ProjectOnPlane(normal, Vector3.up);
                    out_ = out_.sqrMagnitude > 0.01f ? out_.normalized : Vector3.right;
                    var neck = at + Vector3.up * size * (pear ? 1.62f : 0.98f);
                    if (level <= Level.Near) Stalk(b, neck, size, out_, mark);
                    Spray Sprig(Vector3 p, Vector3 grow, Vector3 face, float s, float l) => new Spray
                    {
                        At = p, Grow = grow.normalized, Facing = Vector3.ProjectOnPlane(face, grow).normalized,
                        Normal = Vector3.Lerp(normal, whole, 0.4f).normalized, Size = s, Light = l, Roll = (float)rng.NextDouble()
                    };
                    var aside = Vector3.Cross(out_, Vector3.up) * Range(rng, -0.7f, 0.7f);
                    // One sprig falls over its shoulders like a roof of leaves...
                    Tuft(b, plan, Sprig(neck + Vector3.up * size * 0.25f + out_ * size * 0.25f, out_ - Vector3.up * 0.42f + aside, Vector3.up + out_ * 0.6f, size * Range(rng, 4.4f, 5.4f), light + 0.10f), level <= Level.Near);
                    // ...and one hangs behind, so the fruit is seen against leaves and not stuck on the crown.
                    if (level <= Level.Near)
                        Tuft(b, plan, Sprig(at - out_ * size * 1.15f, -Vector3.up + aside * 0.8f, out_ + Vector3.up * 0.2f, size * Range(rng, 5f, 6f), light - 0.16f), true);
                }
            }
        }

        /// <summary>The same fruit off the tree: what lies on the grass is what hung above it.</summary>
        internal static Mesh LooseFruit(bool pear)
        {
            var b = new Builder();
            LayFruit(b, Vector3.zero, pear, Quaternion.identity, 0f);
            return Finish(b, pear ? "Pera caída" : "Laranja caída");
        }

        /// <summary>Lays a fruit on a surface at a point: an orange sits, a pear lies on its belly.</summary>
        internal static void LayFruit(Builder b, Vector3 foot, bool pear, Quaternion turn, float roll)
        {
            var spec = Orchard(pear, 1);
            var size = spec.FruitSize * Mathf.Clamp(spec.CrownRadius / 2.2f, 1f, 1.2f);
            var mark = new Vector2(0f, 1f);
            var start = b.Vertices.Count;
            Body(b, UnitSphere(2), Vector3.zero, size, Vector3.up, mark, spec, pear ? Pear : Rind, false);
            Stalk(b, Vector3.up * size * (pear ? 1.62f : 0.98f), size, Vector3.right, mark);
            var lie = turn * Quaternion.Euler(0f, 0f, pear ? -78f : -24f + roll * 40f);
            var low = float.MaxValue;
            for (var i = start; i < b.Vertices.Count; i++) low = Mathf.Min(low, (lie * b.Vertices[i]).y);
            for (var i = start; i < b.Vertices.Count; i++)
            {
                b.Vertices[i] = foot + lie * b.Vertices[i] - Vector3.up * low;
                b.Normals[i] = lie * b.Normals[i];
                b.Centers[i] = new Vector4(foot.x, foot.y, foot.z, b.Centers[i].w);
            }
        }

        private static void Body(Builder b, Sphere sphere, Vector3 at, float size, Vector3 outward, Vector2 mark, CrownSpec spec, float skin, bool speck)
        {
            var color = NaturePalette.Slot(spec.Fruit);
            // Each fruit leans its own way and ripens at its own pace.
            var roll = Hash((int)(mark.x * 997f), spec.Seed, 17);
            color = Color.Lerp(color, skin == Pear ? new Color(0.80f, 0.78f, 0.20f) : skin == Rind ? new Color(1f, 0.45f, 0.07f) : color, roll * 0.6f);
            var hang = Quaternion.Euler((roll - 0.5f) * 26f, roll * 720f, (Hash((int)(mark.x * 997f), spec.Seed, 29) - 0.5f) * 26f);
            var start = b.Vertices.Count;
            foreach (var u in sphere.Vertices)
            {
                var q = u;
                var n = u;
                if (skin == Pear)
                {
                    // Round belly, waist and a narrow neck.
                    var neck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, 0.70f, u.y));
                    var wide = Mathf.Lerp(1.04f, 0.56f, neck);
                    q = new Vector3(u.x * wide, u.y * (u.y > 0f ? 1.66f : 0.95f), u.z * wide);
                    n = new Vector3(u.x, u.y * 0.8f + 0.22f * neck, u.z).normalized;
                }
                else if (skin == Rind)
                {
                    // Slightly flat, with the dimple where the stem comes in.
                    q = new Vector3(u.x, u.y * 0.94f - 0.13f * Mathf.Exp(-(1f - u.y) * 14f), u.z);
                }
                else q = new Vector3(u.x * 0.95f, u.y * 1.12f, u.z * 0.95f);

                q = hang * q * size;
                n = hang * n;
                // The crown keeps the light from the side that faces it and from under the sprig.
                var open = speck ? 1f : Mathf.Clamp01(0.80f + 0.26f * Vector3.Dot(n, outward) - 0.16f * Mathf.Max(0f, u.y));
                var c = color * (open * (0.94f + 0.12f * roll));
                c.a = 1f;
                b.Add(at + q, n, c, new Vector4(at.x, at.y, at.z, 0.25f), mark, speck ? default : new Vector4(u.x, u.y, u.z, skin));
            }

            for (var t = 0; t < sphere.Triangles.Count; t += 3)
                b.Tri(start + sphere.Triangles[t], start + sphere.Triangles[t + 1], start + sphere.Triangles[t + 2], at);
        }

        // The stem and the small green star it opens into on top of the fruit.
        private static void Stalk(Builder b, Vector3 neck, float size, Vector3 outward, Vector2 mark)
        {
            var center = new Vector4(neck.x, neck.y - size, neck.z, 0f);
            var node = neck + Vector3.up * size * 0.75f - outward * size * 0.22f;
            var side = Vector3.Cross(outward, Vector3.up);
            var wood = Color.Lerp(Leaf("barkdark"), Leaf("leafdark"), 0.45f);
            var start = b.Vertices.Count;
            for (var i = 0; i < 3; i++)
            {
                var a = i * 2f * Mathf.PI / 3f;
                var d = outward * Mathf.Cos(a) + side * Mathf.Sin(a);
                b.Add(neck - Vector3.up * size * 0.12f + d * (0.10f * size), d, wood, center, mark);
                b.Add(node + d * (0.07f * size), d, wood, center, mark);
            }
            for (var i = 0; i < 3; i++)
            {
                int k = start + 2 * i, next = start + 2 * ((i + 1) % 3);
                b.Tri(k, k + 1, next, neck);
                b.Tri(k + 1, next + 1, next, neck);
            }

            var green = Leaf("fruitleaf", 0.8f, 0.9f, 0.8f);
            for (var i = 0; i < 5; i++)
            {
                float a = i * 1.2566f, w = 0.45f;
                Vector3 Round(float angle, float r, float y) => neck + (outward * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * (r * size) + Vector3.up * y * size;
                var k = b.Add(Round(a - w, 0.09f, 0.03f), Vector3.up, green * 0.8f, center, mark);
                b.Add(Round(a + w, 0.09f, 0.03f), Vector3.up, green * 0.8f, center, mark);
                b.Add(Round(a, 0.36f, -0.01f), Vector3.up, green, center, mark);
                b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
            }
        }

        // Five cupped petals around a yellow heart. The painted material draws both sides of a sheet.
        private static void Blossom(Builder b, Vector3 at, Vector3 up, float size, Vector2 mark, Level level)
        {
            var side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var front = Vector3.Cross(side, up);
            var center = new Vector4(at.x, at.y, at.z, 0f);
            var petal = NaturePalette.Slot("petal");
            var blush = new Color(0.98f, 0.80f, 0.86f, 1f);
            petal.a = 1f;
            Vector3 P(float a, float r, float h) => at + (side * Mathf.Cos(a) + front * Mathf.Sin(a)) * (r * size) + up * (h * size);
            var turn = mark.x * 40f;
            for (var i = 0; i < 5; i++)
            {
                var a = turn + i * 1.2566f;
                var n = (up + (P(a, 1f, 0f) - at).normalized * 0.35f).normalized;
                var k = b.Add(at, up, blush * 0.86f, center, mark);
                b.Add(P(a - 0.50f, 0.78f, 0.22f), n, petal, center, mark);
                b.Add(P(a, 1.12f, 0.20f), n, petal, center, mark);
                b.Add(P(a + 0.50f, 0.78f, 0.22f), n, petal, center, mark);
                b.Triangles.Add(k); b.Triangles.Add(k + 2); b.Triangles.Add(k + 1);
                b.Triangles.Add(k); b.Triangles.Add(k + 3); b.Triangles.Add(k + 2);
            }
            if (level > Level.Near) return;
            var gold = NaturePalette.Slot("petalyellow");
            gold.a = 1f;
            var start = b.Add(at + up * size * 0.34f, up, gold, center, mark);
            for (var i = 0; i < 5; i++) b.Add(P(i * 1.2566f, 0.24f, 0.12f), up, gold * 0.82f, center, mark);
            for (var i = 0; i < 5; i++) b.Tri(start, start + 1 + i, start + 1 + (i + 1) % 5, at);
        }

        private static bool Crowded(Vector3 p, List<Vector3> taken, float gap)
        {
            foreach (var q in taken)
                if ((p - q).sqrMagnitude < gap * gap) return true;
            return false;
        }

        // Intersect the actual triangles, not the analytic ellipsoid: the latter can leave
        // floating fruit on large trees, especially where a low-poly face cuts across a bulge.
        private static bool LobeSurface(Lobe lobe, Vector3 direction, out Vector3 surface)
        {
            var ray = Vector3.Scale(direction, lobe.Radii);
            var tris = UnitSphere(1).Triangles;
            for (var i = 0; i < tris.Count; i += 3)
            {
                var a = lobe.Surface[tris[i]];
                var ab = lobe.Surface[tris[i + 1]] - a;
                var ac = lobe.Surface[tris[i + 2]] - a;
                var h = Vector3.Cross(ray, ac);
                var det = Vector3.Dot(ab, h);
                if (Mathf.Abs(det) < 1e-7f) continue;
                var v = lobe.Center - a;
                var u = Vector3.Dot(v, h) / det;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(v, ab);
                var w = Vector3.Dot(ray, q) / det;
                if (w < 0f || u + w > 1f || Vector3.Dot(ac, q) / det <= 0f) continue;
                surface = a + ab * u + ac * w;
                return true;
            }
            surface = default;
            return false;
        }

        private static Sphere Octahedron()
        {
            var s = new Sphere();
            s.Vertices.AddRange(new[] { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down });
            for (var i = 0; i < 4; i++) s.Triangles.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % 4, 5, 1 + (i + 1) % 4, 1 + i });
            return s;
        }
    }
}
