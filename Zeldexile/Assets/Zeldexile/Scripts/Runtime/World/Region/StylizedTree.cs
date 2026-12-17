using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Trees built in code, in the look of anime open worlds. Broadleaf, orchard and ancient trees have a trunk with
    /// a few limbs and one crown of overlapping lumpy lobes whose normals bend toward the normal of the whole crown,
    /// so light and shadow fall on it as one soft cloud; orchard trees carry their fruit on the crown's surface.
    /// Pines are stacked serrated tiers on a thin trunk. Vertex colors darken undersides and lighten tops. Same mesh
    /// conventions as <see cref="NatureMeshes"/> (vertex color = slot color, alpha = wind sway, TEXCOORD1 = part
    /// center for the outline). Far versions keep the silhouette with far fewer triangles.
    /// </summary>
    public static class StylizedTree
    {
        public const string Prefix = "arvore_copa_";

        private sealed class Lobe
        {
            public Vector3 Center;
            public Vector3 Radii;
            public Vector3[] Surface;
        }

        internal sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector4> Centers = new List<Vector4>();
            /// <summary>UV0.y: foliage -1, spray -2, wood -3, fruit/stem 1, fruit leaf 2.
            /// UV0.x: local light, tip weight, or the shared rank of the fruit assembly.</summary>
            public readonly List<Vector2> Marks = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();

            public int Add(Vector3 p, Vector3 n, Color c, Vector4 center, Vector2 mark = default)
            {
                Vertices.Add(p);
                Normals.Add(n);
                Colors.Add(c);
                Centers.Add(center);
                Marks.Add(mark);
                return Vertices.Count - 1;
            }

            /// <summary>A triangle wound so its front faces away from a point inside the part.</summary>
            public void Tri(int a, int b, int c, Vector3 inside)
            {
                var face = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                var outward = (Vertices[a] + Vertices[b] + Vertices[c]) / 3f - inside;
                Triangles.Add(a);
                if (Vector3.Dot(face, outward) >= 0f)
                {
                    Triangles.Add(b);
                    Triangles.Add(c);
                }
                else
                {
                    Triangles.Add(c);
                    Triangles.Add(b);
                }
            }
        }

        /// <summary>Everything that shapes one crowned tree.</summary>
        private sealed class CrownSpec
        {
            public int Seed;
            public float TrunkHeight, TrunkRadius, CrownRadius, Squash = 0.74f, Lean = 0.35f, Flare = 1.55f;
            public int Ring = 6, Tops = 3, Hangs = 2;
            public float Reach = 0.56f, LobeSize = 0.45f, Core = 0.62f;
            public bool Limbs = true;
            public bool Trunk = true;
            public string Fruit;
            public int FruitCount;
            public float FruitSize = 0.13f;
            public Color Dark, Mid, Light;
        }

        /// <summary>The mesh for a nature model name built in code, or null when the name is not one of them.</summary>
        public static Mesh ForModel(string name)
        {
            if (name == "raiz") return Root(name);
            var far = name.EndsWith("_lod");
            var bare = far ? name.Substring(0, name.Length - 4) : name;
            if (bare == "arvore_ancia") return Crowned(Ancient(), far, name);
            var cut = bare.LastIndexOf('_');
            if (cut < 0 || !int.TryParse(bare.Substring(cut + 1), out var variant)) return null;
            switch (bare.Substring(0, cut + 1))
            {
                case Prefix: return Crowned(Broadleaf(variant), far, name);
                case "laranjeira_": return Crowned(Orchard(false, variant), far, name);
                case "pereira_": return Crowned(Orchard(true, variant), far, name);
                case "cipreste_": return Pine(variant, far, name);
                case "arbusto_": return Crowned(Bush(variant), far, name);
                default: return null;
            }
        }

        private static Color Leaf(string slot, float r = 1f, float g = 1f, float b = 1f)
        {
            var c = NaturePalette.Slot(slot);
            return new Color(c.r * r, c.g * g, c.b * b, 1f);
        }

        private static CrownSpec Broadleaf(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            return new CrownSpec
            {
                Seed = 500 + variant * 31,
                TrunkHeight = new[] { 3.4f, 3.9f, 4.6f }[variant],
                TrunkRadius = new[] { 0.42f, 0.5f, 0.62f }[variant],
                CrownRadius = new[] { 4.0f, 4.8f, 5.6f }[variant],
                Ring = 6 + variant % 2,
                Dark = Leaf("leafdark"), Mid = Leaf("leaf"), Light = Leaf("leaflight")
            };
        }

        /// <summary>Orchard trees (variants 0..3: young, round, open, leaning), smaller and rounder, with fruit.</summary>
        private static CrownSpec Orchard(bool pear, int variant)
        {
            variant = Mathf.Clamp(variant, 0, 3);
            var height = new[] { 3.4f, 5.0f, 4.6f, 5.2f }[variant] * (pear ? 1.05f : 1f);
            var crown = new[] { 1.05f, 1.6f, 1.5f, 1.4f }[variant] * (pear ? 0.9f : 1f) * 1.5f;
            return new CrownSpec
            {
                Seed = (pear ? 100 : 0) + variant * 7 + 11,
                TrunkHeight = height * 0.4f,
                TrunkRadius = new[] { 0.14f, 0.21f, 0.23f, 0.2f }[variant],
                CrownRadius = crown,
                Squash = pear ? 0.95f : 0.8f,
                Lean = variant == 3 ? 0.55f : 0.12f,
                Flare = 1.3f,
                Ring = new[] { 3, 5, 6, 4 }[variant],
                Reach = variant == 2 ? 0.66f : 0.52f,
                LobeSize = 0.5f,
                Core = 0.66f,
                Tops = variant == 0 ? 1 : 2,
                Hangs = variant == 0 ? 0 : 1,
                Fruit = pear ? "pear" : "orange",
                FruitCount = new[] { 10, 34, 26, 18 }[variant],
                // Citrus leaves are deep and glossy; pear leaves a lighter, yellower green.
                Dark = pear ? Leaf("leafdark", 1.05f, 1.05f, 0.9f) : Leaf("leafdark", 0.85f, 0.9f, 0.95f),
                Mid = pear ? Leaf("leaf", 1.12f, 1.05f, 0.9f) : Leaf("leaf", 0.82f, 0.9f, 0.95f),
                Light = pear ? Leaf("leaflight", 1.06f, 1.02f, 0.85f) : Leaf("leaflight", 0.88f, 0.94f, 0.95f)
            };
        }

        /// <summary>Bushes (variants 0..2): a low crown of a few lobes sitting on the ground; the last one blossoms.</summary>
        private static CrownSpec Bush(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            return new CrownSpec
            {
                Seed = 1500 + variant * 3,
                TrunkHeight = 0f,
                CrownRadius = new[] { 0.8f, 0.95f, 1.1f }[variant],
                Squash = 0.66f,
                Lean = 0.05f,
                Ring = new[] { 3, 4, 5 }[variant],
                Reach = 0.55f,
                LobeSize = 0.52f,
                Core = 0.7f,
                Tops = 1,
                Hangs = 0,
                Limbs = false,
                Trunk = false,
                Fruit = variant == 2 ? "petal" : null,
                FruitCount = 12,
                FruitSize = 0.08f,
                Dark = Leaf("leafdark", 1f, 1.05f, 1f), Mid = Leaf("leaf"), Light = Leaf("leaflight")
            };
        }

        /// <summary>The ancient orange tree of the meadow: a landmark many times an orchard tree.</summary>
        private static CrownSpec Ancient()
        {
            var spec = Orchard(false, 1);
            spec.Seed = 977;
            spec.TrunkHeight = 5.2f;
            spec.TrunkRadius = 1.0f;
            spec.CrownRadius = 8.5f;
            spec.Squash = 0.7f;
            spec.Lean = 0.6f;
            spec.Flare = 1.8f;
            spec.Ring = 8;
            spec.Tops = 4;
            spec.Hangs = 3;
            spec.LobeSize = 0.42f;
            spec.FruitCount = 70;
            return spec;
        }

        private static Mesh Crowned(CrownSpec spec, bool far, string name)
        {
            var rng = new System.Random(spec.Seed);
            var trunkHeight = spec.TrunkHeight;
            var trunkRadius = spec.TrunkRadius;
            var crownRadius = spec.CrownRadius;
            var crownHeight = crownRadius * spec.Squash;

            var lean = new Vector3(Range(rng, -spec.Lean, spec.Lean), 0f, Range(rng, -spec.Lean, spec.Lean));
            var top = new Vector3(lean.x, trunkHeight, lean.z);
            var crown = top + Vector3.up * crownHeight * 0.85f;
            var crownRadii = new Vector3(crownRadius, crownHeight, crownRadius);

            // Crown layout: a big core, a ring of side lobes, a few on top and some hanging lower.
            var lobes = new List<Lobe> { new Lobe { Center = crown, Radii = crownRadii * spec.Core } };
            var ring = spec.Ring;
            var turn = Range(rng, 0f, Mathf.PI * 2f);
            for (var i = 0; i < ring; i++)
            {
                var a = turn + i * Mathf.PI * 2f / ring + Range(rng, -0.25f, 0.25f);
                var reach = crownRadius * Range(rng, spec.Reach - 0.11f, spec.Reach + 0.14f);
                var r = crownRadius * Range(rng, spec.LobeSize - 0.08f, spec.LobeSize + 0.07f);
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * reach, crownHeight * Range(rng, -0.36f, 0.25f), Mathf.Sin(a) * reach),
                    Radii = new Vector3(r * Range(rng, 0.91f, 1.14f), r * Range(rng, 0.54f, 0.78f), r)
                });
            }

            for (var i = 0; i < spec.Tops; i++)
            {
                var a = turn + 0.6f + i * Mathf.PI * 2f / spec.Tops;
                var r = crownRadius * Range(rng, 0.4f, 0.48f);
                var off = spec.Tops > 1 ? crownRadius * Range(rng, 0.17f, 0.4f) : 0f;
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * off, crownHeight * Range(rng, 0.36f, 0.62f), Mathf.Sin(a) * off),
                    Radii = new Vector3(r, r * 0.72f, r * 0.87f)
                });
            }

            for (var i = 0; i < spec.Hangs; i++)
            {
                var a = turn + 1.9f + i * Mathf.PI * 2f / Mathf.Max(1, spec.Hangs);
                var r = crownRadius * Range(rng, 0.32f, 0.38f);
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * crownRadius * 0.56f, -crownHeight * 0.43f, Mathf.Sin(a) * crownRadius * 0.56f),
                    Radii = new Vector3(r, r * 0.57f, r)
                });
            }

            // Secondary shelves overhang the lower margins. At distance the same peaks,
            // clearances and fruit anchors remain, only the leaf sprays disappear.
            for (var i = 1; i <= ring; i++)
            {
                var host = lobes[i];
                var outwards = Vector3.ProjectOnPlane(host.Center - crown, Vector3.up).normalized;
                var side = Vector3.Cross(outwards, Vector3.up);
                var drop = Range(rng, -0.6f, 0.35f);
                var offset = outwards * 0.61f + side * (i % 2 == 0 ? 0.37f : -0.42f) + Vector3.up * drop;
                lobes.Add(new Lobe
                {
                    Center = host.Center + Vector3.Scale(host.Radii, offset),
                    Radii = Vector3.Scale(host.Radii, new Vector3(0.59f, 0.53f, 0.6f))
                });
            }

            var b = new Builder();
            var bark = NaturePalette.Slot("bark");
            bark.a = NaturePalette.Sway("bark");
            var barkDark = NaturePalette.Slot("barkdark");
            barkDark.a = 0f;

            if (spec.Trunk)
            {
                // A counterbend below the fork and low root ridges break the straight pole.
                var bend = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * trunkRadius * 0.52f;
                var trunk = new List<Vector3>
                {
                    Vector3.down * Mathf.Max(0.26f, trunkRadius),
                    bend * 0.17f + Vector3.up * trunkHeight * 0.11f,
                    bend + top * 0.41f,
                    top * 0.7f + bend * 0.24f,
                    top,
                    Vector3.Lerp(top, crown, 0.6f)
                };
                Tube(b, trunk, new List<float> { trunkRadius * spec.Flare, trunkRadius * 1.09f,
                    trunkRadius * 0.91f, trunkRadius * 0.79f, trunkRadius * 0.54f, trunkRadius * 0.23f },
                    far ? 5 : 9, barkDark, bark);

                var limbs = new System.Random(spec.Seed + 311);
                for (var i = 1; spec.Limbs && i <= ring; i++)
                {
                    var end = lobes[i].Center;
                    var start = Vector3.Lerp(trunk[3], top, Range(limbs, 0.05f, 0.87f));
                    var twist = Vector3.Cross(Vector3.up, end - start).normalized * Range(limbs, -0.16f, 0.16f) * crownRadius;
                    var elbow = Vector3.Lerp(start, end, 0.48f) + twist - Vector3.up * crownHeight * 0.09f;
                    var tip = Vector3.Lerp(elbow, end, 0.62f) + Vector3.up * crownHeight * 0.08f;
                    var radius = trunkRadius * Range(limbs, 0.38f, 0.54f);
                    if (far)
                    {
                        if (i % 2 == 0) continue;
                        Tube(b, new List<Vector3> { start, elbow, end },
                            new List<float> { radius, radius * 0.7f, radius * 0.23f }, 3, barkDark, bark);
                        continue;
                    }
                    Tube(b, new List<Vector3> { start, elbow, tip, end },
                        new List<float> { radius, radius * 0.74f, radius * 0.4f, radius * 0.15f }, 5, barkDark, bark);
                    var fork = end - twist * 0.75f - Vector3.up * lobes[i].Radii.y * 0.29f;
                    Tube(b, new List<Vector3> { elbow, Vector3.Lerp(elbow, fork, 0.54f) - twist * 0.32f, fork },
                        new List<float> { radius * 0.44f, radius * 0.29f, radius * 0.08f }, 3, barkDark, bark);
                }
            }

            var largeCount = lobes.Count - ring;
            for (var i = 0; i < lobes.Count; i++)
                AddLobe(b, lobes[i], lobes, crown, crownRadii, i < largeCount ? 1 : 0, far, spec);
            if (spec.Fruit != null) AddFruit(b, rng, lobes, spec, far);
            return Finish(b, name);
        }

        /// <summary>
        /// Fruit resting on the crown: each one sits on the lobe's real (lumpy) surface and sinks a little into the
        /// leaves, clusters included, so none floats or hides. Each fruit carries its rank, and the foliage shader
        /// shows only as many as a tree's own density allows (some trees laden, some nearly bare).
        /// </summary>
        private static void AddFruit(Builder b, System.Random rng, List<Lobe> lobes, CrownSpec spec, bool far)
        {
            var pear = spec.Fruit == "pear";
            var color = NaturePalette.Slot(spec.Fruit);
            color.a = 1f;
            var size = spec.FruitSize * Mathf.Clamp(spec.CrownRadius / 2.2f, 1f, 1.6f);
            var radii = pear ? new Vector3(size * 0.85f, size * 1.15f, size * 0.85f) : Vector3.one * size;
            var sphere = UnitSphere(far ? 0 : 1);
            var count = spec.FruitCount;
            var placed = 0;
            var taken = new List<Vector3>();
            for (var attempt = 0; placed < count && attempt < count * 40; attempt++)
            {
                var lobe = lobes[rng.Next(lobes.Count - spec.Ring)];
                var a = Range(rng, 0f, Mathf.PI * 2f);
                var y = Range(rng, -0.6f, 0.45f);
                var group = rng.NextDouble() < 0.35 ? 1 : rng.Next(2, 4);
                for (var g = 0; g < group && placed < count; g++)
                {
                    // Cluster mates sit on the same lobe, a fruit's width or so apart.
                    var spread = g == 0 ? 0f : 2.2f * size / Mathf.Max(0.3f, lobe.Radii.x);
                    var ga = a + Range(rng, -spread, spread);
                    var gy = Mathf.Clamp(y + Range(rng, -spread, spread * 0.4f), -0.75f, 0.55f);
                    var r = Mathf.Sqrt(Mathf.Max(0f, 1f - gy * gy));
                    var dir = new Vector3(Mathf.Cos(ga) * r, gy, Mathf.Sin(ga) * r);
                    if (!LobeSurface(lobe, dir, out var surface)) continue;
                    var normal = new Vector3(dir.x / lobe.Radii.x, dir.y / lobe.Radii.y, dir.z / lobe.Radii.z).normalized;
                    var at = surface + normal * size * 0.59f - Vector3.up * size * 0.15f;
                    if (Buried(at, lobe, lobes) || Crowded(at, taken, size * 2.1f)) continue;
                    taken.Add(at);
                    var mark = new Vector2((placed + 0.5f) / Mathf.Max(1, count), 1f);
                    var start = b.Vertices.Count;
                    foreach (var u in sphere.Vertices)
                    {
                        // Pears swell smoothly toward the bottom (no crease at the waist).
                        var q = Vector3.Scale(u, radii);
                        if (pear)
                        {
                            var swell = 1f - 0.27f * u.y - 0.22f * Mathf.Max(0f, u.y);
                            q = new Vector3(q.x * swell, q.y, q.z * swell);
                        }
                        var shade = color * (0.84f + 0.16f * u.y + 0.07f * Hash(placed, spec.Seed, 17));
                        shade.a = 1f;
                        b.Add(at + q, u, shade, new Vector4(at.x, at.y, at.z, 0.25f), mark);
                    }

                    for (var t = 0; t < sphere.Triangles.Count; t += 3)
                        b.Tri(start + sphere.Triangles[t], start + sphere.Triangles[t + 1], start + sphere.Triangles[t + 2], at);
                    if (!far && spec.Trunk) FruitStem(b, at, radii.y, normal, mark);
                    placed++;
                }
            }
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

        private static void FruitStem(Builder b, Vector3 at, float height, Vector3 n, Vector2 mark)
        {
            var outward = Vector3.ProjectOnPlane(n, Vector3.up).normalized;
            var side = Vector3.Cross(outward, Vector3.up);
            var stalk = Leaf("barkdark");
            var basePoint = at + Vector3.up * (0.85f * height);
            var node = at + (Vector3.up * 1.35f - outward * 0.23f) * height;
            var center = new Vector4(at.x, at.y, at.z, 0f);
            var start = b.Vertices.Count;
            for (var i = 0; i < 3; i++)
            {
                var a = i * 2f * Mathf.PI / 3f;
                var d = outward * Mathf.Cos(a) + side * Mathf.Sin(a);
                b.Add(basePoint + d * (0.11f * height), d, stalk, center, mark);
                b.Add(node + d * (0.07f * height), d, stalk, center, mark);
            }
            for (var i = 0; i < 3; i++)
            {
                var k = start + 2 * i;
                var next = start + 2 * ((i + 1) % 3);
                b.Tri(k, k + 1, next, basePoint);
                b.Tri(k + 1, next + 1, next, basePoint);
            }
            var tip = node + (side * (mark.x > 0.5f ? 1.35f : -1.35f) + outward * 0.47f - Vector3.up * 0.27f) * height;
            Blade(b, node, tip, (outward - Vector3.up) * (height * 0.29f), (outward + Vector3.up).normalized,
                Leaf("leafdark"), Leaf("fruitleaf"), center, new Vector2(mark.x, 2f));
        }

        // The same vertex normals on both faces keep the painted leaf color continuous at grazing angles.
        private static void Blade(Builder b, Vector3 root, Vector3 tip, Vector3 width, Vector3 normal,
            Color baseColor, Color tipColor, Vector4 center, Vector2 mark)
        {
            var mid = Vector3.Lerp(root, tip, 0.46f) + normal * width.magnitude * 0.42f;
            var start = b.Add(root, normal, baseColor, center, mark);
            if (mark.y < 0f) mark.x = 0.48f;
            var left = b.Add(mid - width, normal, Color.Lerp(baseColor, tipColor, 0.45f), center, mark);
            var right = b.Add(mid + width, normal, tipColor, center, mark);
            if (mark.y < 0f) mark.x = 1f;
            var end = b.Add(tip, normal, tipColor, center, mark);
            b.Triangles.Add(start); b.Triangles.Add(left); b.Triangles.Add(right);
            b.Triangles.Add(left); b.Triangles.Add(end); b.Triangles.Add(right);
            b.Triangles.Add(start); b.Triangles.Add(right); b.Triangles.Add(left);
            b.Triangles.Add(left); b.Triangles.Add(right); b.Triangles.Add(end);
        }

        /// <summary>
        /// A pine of the anime highlands (variants 0..1): a thin trunk carrying stacked cone tiers with serrated,
        /// slightly drooping rims, darker under each tier, its shading bent toward the shape of the whole tree.
        /// </summary>
        private static Mesh Pine(int variant, bool far, string name)
        {
            variant = Mathf.Clamp(variant, 0, 1);
            var rng = new System.Random(700 + variant * 13);
            var height = new[] { 9f, 12f }[variant];
            var baseRadius = new[] { 2.1f, 2.6f }[variant];
            var tiers = new[] { 6, 7 }[variant];
            var segments = far ? 6 : 12;

            var b = new Builder();
            var bark = NaturePalette.Slot("barkdark");
            bark.a = 0f;
            Tube(b, new List<Vector3> { new Vector3(0f, -0.2f, 0f), new Vector3(0f, height * 0.45f, 0f) },
                new List<float> { 0.26f, 0.16f }, far ? 4 : 6, bark, bark);

            var dark = Leaf("cypress", 0.62f, 0.72f, 0.95f);
            var mid = Leaf("cypress", 0.95f, 1f, 1f);
            var light = Leaf("leaf", 0.9f, 0.95f, 0.85f);
            var center = new Vector3(0f, height * 0.55f, 0f);
            var whole = new Vector3(baseRadius, height * 0.5f, baseRadius);
            var outline = new Vector4(center.x, center.y, center.z, 1f);
            var bottom = height * 0.16f;
            var spacing = (height * 0.92f - bottom) / tiers;
            var turn = Range(rng, 0f, Mathf.PI * 2f);
            for (var i = 0; i < tiers; i++)
            {
                var t = tiers > 1 ? i / (tiers - 1f) : 0f;
                var y0 = bottom + i * spacing;
                var tall = spacing * (i == tiers - 1 ? 2.4f : 1.9f);
                var radius = Mathf.Lerp(baseRadius, baseRadius * 0.28f, t) * Range(rng, 0.92f, 1.08f);
                var offset = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * (t * t * baseRadius * 0.14f);
                var apex = new Vector3(Range(rng, -0.06f, 0.06f), y0 + tall, Range(rng, -0.06f, 0.06f)) + offset;
                var axis = new Vector3(0f, y0 + tall * 0.4f, 0f);
                var twist = turn + i * 0.7f;

                // Rings: serrated rim (alternating long and short tips, the long ones drooping), a bulge partway up,
                // and the closed underside back to the trunk.
                var rim = new int[segments];
                var waist = new int[segments];
                var under = new int[segments];
                for (var s = 0; s < segments; s++)
                {
                    var a = twist + s * Mathf.PI * 2f / segments;
                    var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var tip = s % 2 == 0 || far ? 1f : 0.69f;
                    var whorl = Noise(new Vector3(a * 3f, i * 5.3f, variant)) - 0.5f;
                    var rr = radius * tip * (1f + whorl * 0.35f);
                    var rimPos = radial * rr + Vector3.up * (y0 - radius * ((tip > 0.9f ? 0.16f : 0f) + whorl * 0.32f)) + offset;
                    var waistPos = radial * rr * 0.58f + Vector3.up * (y0 + tall * 0.42f) + offset;
                    var underPos = radial * radius * 0.22f + Vector3.up * (y0 + tall * 0.12f) + offset;
                    var lum = 0.36f + t * 0.36f + whorl * 0.22f;
                    rim[s] = b.Add(rimPos, PineNormal(rimPos, radial, 0.35f, center, whole), Shade(dark, mid, light, lum), outline, new Vector2(lum, -1f));
                    waist[s] = b.Add(waistPos, PineNormal(waistPos, radial, 0.6f, center, whole), Shade(dark, mid, light, lum + 0.2f), outline, new Vector2(lum + 0.2f, -1f));
                    if (far) continue;
                    under[s] = b.Add(underPos, Vector3.down, dark, outline, new Vector2(0.05f, -1f));

                    // Drooping sprays fan out along the long branches. Draw their
                    // tips back up towards the light, breaking the conical silhouette.
                    var side = Vector3.Cross(Vector3.up, radial);
                    var spray = new Vector4(rimPos.x, rimPos.y, rimPos.z, 0f);
                    var baseTint = Shade(dark, mid, light, lum - 0.12f);
                    float length = radius * (0.26f + whorl * 0.10f);
                    for (int j = -1; j <= 1; j++)
                    {
                        var root = Vector3.Lerp(rimPos, waistPos, j == 0 ? 0.12f : 0.30f);
                        var dir = radial * (j == 0 ? 1.0f : 0.66f) + side * (j * 0.63f + whorl * 0.23f);
                        var end = root + length * (dir - Vector3.up * (0.72f + whorl * 0.33f));
                        var normal = (dir + Vector3.up * 1.14f).normalized;
                        var width = Vector3.Cross(Vector3.up, dir).normalized * (length * 0.40f);
                        var tint = Shade(dark, mid, light, lum + 0.21f + whorl * 0.17f);
                        Blade(b, root, end, width, normal, baseTint, tint, spray, new Vector2(0f, -2f));
                    }
                }

                var peak = b.Add(apex, Vector3.up, light, outline, new Vector2(1f, -1f));
                var bottomCap = far ? b.Add(new Vector3(0f, y0, 0f), Vector3.down, dark, outline, new Vector2(0f, -1f)) : -1;
                for (var s = 0; s < segments; s++)
                {
                    var n = (s + 1) % segments;
                    b.Tri(rim[s], waist[s], rim[n], axis);
                    b.Tri(rim[n], waist[s], waist[n], axis);
                    b.Tri(waist[s], peak, waist[n], axis);
                    if (far)
                    {
                        b.Tri(rim[s], rim[n], bottomCap, axis);
                        continue;
                    }
                    b.Tri(rim[s], rim[n], under[s], axis + Vector3.up * tall);
                    b.Tri(rim[n], under[n], under[s], axis + Vector3.up * tall);
                }
            }

            return Finish(b, name);
        }

        private static Vector3 PineNormal(Vector3 p, Vector3 radial, float up, Vector3 center, Vector3 whole)
        {
            var own = (radial + Vector3.up * up).normalized;
            var round = new Vector3((p.x - center.x) / whole.x, (p.y - center.y) / whole.y, (p.z - center.z) / whole.z).normalized;
            return Vector3.Lerp(own, round, 0.45f).normalized;
        }

        private static Color Shade(Color dark, Color mid, Color light, float k)
        {
            k = Mathf.Clamp01(k);
            var c = k < 0.5f ? Color.Lerp(dark, mid, k * 2f) : Color.Lerp(mid, light, (k - 0.5f) * 2f);
            c.a = 1f;
            return c;
        }

        internal static Mesh Finish(Builder b, string name)
        {
            var mesh = new Mesh { name = "Natureza " + name };
            if (b.Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(b.Vertices);
            mesh.SetNormals(b.Normals);
            mesh.SetColors(b.Colors);
            mesh.SetUVs(0, b.Marks);
            mesh.SetUVs(1, b.Centers);
            mesh.SetTriangles(b.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }

        private static void AddLobe(Builder b, Lobe lobe, List<Lobe> all, Vector3 crown, Vector3 crownRadii, int detail, bool far, CrownSpec spec)
        {
            var dark = spec.Dark;
            var mid = spec.Mid;
            var light = spec.Light;
            var sphere = UnitSphere(detail);
            var center = new Vector4(crown.x, crown.y, crown.z, 1f);
            var index = new int[sphere.Vertices.Count];
            var inside = new uint[sphere.Vertices.Count];
            var positions = lobe.Surface = new Vector3[sphere.Vertices.Count];
            var lobeTone = Noise(lobe.Center * 2.8f);
            for (var k = 0; k < sphere.Vertices.Count; k++)
            {
                var u = sphere.Vertices[k];
                var raw = lobe.Center + Vector3.Scale(u, lobe.Radii);
                var grain = Noise(raw * 1.31f + Vector3.one * 7.1f);
                var bump = (Noise(raw * 0.61f) - 0.5f) * 0.34f + (grain - 0.5f) * 0.26f;
                var p = lobe.Center + Vector3.Scale(u, lobe.Radii) * (1f + bump);
                positions[k] = p;
                for (var i = 0; i < all.Count && i < 32; i++)
                    if (all[i] != lobe && RadiusSquared(p, all[i]) < 0.52f) inside[k] |= 1u << i;

                var own = new Vector3(u.x / lobe.Radii.x, u.y / lobe.Radii.y, u.z / lobe.Radii.z).normalized;
                var radial = new Vector3((p.x - crown.x) / crownRadii.x, (p.y - crown.y) / crownRadii.y, (p.z - crown.z) / crownRadii.z);
                var whole = radial.normalized;
                var n = Vector3.Lerp(own, whole, 0.54f).normalized;
                var depth = Mathf.Clamp01(radial.magnitude);
                var lightness = Mathf.Clamp01(0.52f + radial.y * 0.23f + own.y * 0.19f + (depth - 0.78f) * 0.52f
                    + (grain - 0.5f) * 0.27f + (lobeTone - 0.5f) * 0.26f);
                var c = Shade(dark, mid, light, lightness);
                index[k] = b.Add(p, n, c, center, new Vector2(lightness, -1f));
                if (far || depth < 0.63f || Buried(p, lobe, all)) continue;
                var seed = Hash(k, spec.Seed, Mathf.RoundToInt(lobe.Center.x * 113f));
                if (seed > (detail == 0 ? 0.51f : 0.34f)) continue;

                // Asymmetric sprays start on mesh vertices. Their stems follow the wind with
                // the lobe; only the tips receive additional flutter in the foliage shader.
                var tangent = Vector3.Cross(own, Mathf.Abs(own.y) > 0.97f ? Vector3.right : Vector3.up).normalized;
                var size = Mathf.Clamp(spec.CrownRadius * 0.17f, 0.13f, 0.62f) * (0.81f + grain * 0.52f);
                var axis = Vector3.Cross(tangent, own);
                var spray = new Vector4(p.x, p.y, p.z, 0f);
                for (var j = -1; j <= 1; j++)
                {
                    var spread = 0.77f * j + 1.3f * (seed - 0.22f);
                    var direction = own * (0.65f - Mathf.Abs(spread) * 0.21f) + tangent * spread
                        + axis * (0.29f + bump * 2.3f) - Vector3.up * (0.15f + 0.24f * (1f - lightness));
                    var tip = p + direction * size * (j == 0 ? 1.24f : 0.92f);
                    var vein = (n + Vector3.up * 0.42f + tangent * spread * 0.29f).normalized;
                    var width = Vector3.Cross(vein, direction).normalized * size * (j == 0 ? 0.32f : 0.23f);
                    var tint = Shade(dark, mid, light, lightness + 0.08f + 0.16f * seed + j * 0.055f);
                    Blade(b, p, tip, width, vein, c, tint, spray, new Vector2(0f, -2f));
                }
            }

            var tris = sphere.Triangles;
            for (var t = 0; t < tris.Count; t += 3)
            {
                // Only drop a face if the SAME lobe encloses all three corners. Removing
                // corners buried in different lobes cuts daylight holes through the crown.
                if ((inside[tris[t]] & inside[tris[t + 1]] & inside[tris[t + 2]]) != 0) continue;
                b.Tri(index[tris[t]], index[tris[t + 1]], index[tris[t + 2]], lobe.Center);
            }
        }

        private static float RadiusSquared(Vector3 p, Lobe lobe)
        {
            var d = p - lobe.Center;
            var r = lobe.Radii;
            return new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).sqrMagnitude;
        }

        private static bool Buried(Vector3 p, Lobe self, List<Lobe> all)
        {
            foreach (var other in all)
                if (other != self && RadiusSquared(p, other) < 0.88f) return true;

            return false;
        }

        // +Z runs from buried tip to trunk collar. ForestFloor scales the axis to
        // each slope, while the flared section retains the trunk's radial scale.
        private static Mesh Root(string name)
        {
            var b = new Builder();
            var spine = new List<Vector3>
            {
                Vector3.zero, new Vector3(0.19f, -0.07f, 0.35f),
                new Vector3(-0.06f, -0.27f, 0.69f), Vector3.forward
            };
            Tube(b, spine, new List<float> { 0.075f, 0.26f, 0.45f, 0.39f }, 5,
                NaturePalette.Slot("barkdark"), NaturePalette.Slot("bark"));
            return Finish(b, name);
        }

        /// <summary>Tapered wood through points. Parallel transport keeps ridges from twisting through bends.</summary>
        private static void Tube(Builder b, List<Vector3> points, List<float> radii, int sides, Color baseColor, Color color)
        {
            var rings = new List<int>();
            var side = Vector3.right;
            for (var i = 0; i < points.Count; i++)
            {
                var prev = points[Mathf.Max(0, i - 1)];
                var next = points[Mathf.Min(points.Count - 1, i + 1)];
                var dir = (next - prev).normalized;
                side = Vector3.ProjectOnPlane(side, dir);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.forward);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.up);
                side.Normalize();
                var up = Vector3.Cross(side, dir).normalized;
                var mid = (points[0] + points[points.Count - 1]) * 0.5f;
                var center = new Vector4(mid.x, mid.y, mid.z, 1f);
                var c = Color.Lerp(baseColor, color, Mathf.Clamp01(i * 0.58f));
                if (points[0].y < 0f || points[points.Count - 1].y < 0f) c.a *= Mathf.Clamp01(points[i].y);
                rings.Add(b.Vertices.Count);
                for (var s = 0; s < sides; s++)
                {
                    var a = s * Mathf.PI * 2f / sides;
                    var radial = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    var ridge = Hash(s, sides, 6);
                    var shade = c * (0.80f + ridge * 0.27f);
                    shade.a = c.a;
                    b.Add(points[i] + radial * radii[i] * (0.93f + ridge * 0.14f), radial, shade, center, new Vector2(ridge, -3f));
                }
            }

            for (var i = 0; i < rings.Count - 1; i++)
            for (var s = 0; s < sides; s++)
            {
                var a0 = rings[i] + s;
                var a1 = rings[i] + (s + 1) % sides;
                var b0 = rings[i + 1] + s;
                var b1 = rings[i + 1] + (s + 1) % sides;
                var axis = (points[i] + points[i + 1]) * 0.5f;
                b.Tri(a0, b0, a1, axis);
                b.Tri(a1, b0, b1, axis);
            }
            // Seal both ends, including exposed tips and the underside on ledges.
            var last = rings.Count - 1;
            for (var i = 1; i < sides - 1; i++)
            {
                b.Tri(rings[0], rings[0] + i, rings[0] + i + 1, points[1]);
                b.Tri(rings[last], rings[last] + i, rings[last] + i + 1, points[last - 1]);
            }
        }

        // ---------------------------------------------------------------- unit icosphere

        internal sealed class Sphere
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
        }

        private static readonly Dictionary<int, Sphere> Spheres = new Dictionary<int, Sphere>();

        internal static Sphere UnitSphere(int subdivisions)
        {
            if (Spheres.TryGetValue(subdivisions, out var cached)) return cached;
            var s = new Sphere();
            var t = (1f + Mathf.Sqrt(5f)) / 2f;
            foreach (var v in new[]
                     {
                         new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                         new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                         new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
                     })
                s.Vertices.Add(v.normalized);
            s.Triangles.AddRange(new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            });

            for (var level = 0; level < subdivisions; level++)
            {
                var midpoints = new Dictionary<long, int>();
                var next = new List<int>(s.Triangles.Count * 4);
                int Mid(int a, int c)
                {
                    var key = a < c ? ((long)a << 32) | (uint)c : ((long)c << 32) | (uint)a;
                    if (midpoints.TryGetValue(key, out var m)) return m;
                    s.Vertices.Add(((s.Vertices[a] + s.Vertices[c]) * 0.5f).normalized);
                    midpoints[key] = s.Vertices.Count - 1;
                    return s.Vertices.Count - 1;
                }

                for (var i = 0; i < s.Triangles.Count; i += 3)
                {
                    int a = s.Triangles[i], b2 = s.Triangles[i + 1], c = s.Triangles[i + 2];
                    int ab = Mid(a, b2), bc = Mid(b2, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b2, bc, ab, c, ca, bc, ab, bc, ca });
                }

                s.Triangles.Clear();
                s.Triangles.AddRange(next);
            }

            Spheres[subdivisions] = s;
            return s;
        }

        // ---------------------------------------------------------------- noise

        internal static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                var h = x * 374761393 + y * 668265263 + z * 2147483647;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>Smooth 3D value noise in 0..1.</summary>
        internal static float Noise(Vector3 p)
        {
            var x = Mathf.FloorToInt(p.x);
            var y = Mathf.FloorToInt(p.y);
            var z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            var a = Mathf.Lerp(Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx), Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx), fy);
            var c = Mathf.Lerp(Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx), fy);
            return Mathf.Lerp(a, c, fz);
        }
    }
}
