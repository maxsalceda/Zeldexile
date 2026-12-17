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

        private struct Lobe
        {
            public Vector3 Center;
            public Vector3 Radii;
        }

        internal sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector4> Centers = new List<Vector4>();
            /// <summary>TEXCOORD0: x = a fruit's rank among the tree's fruit (0..1), y = 1 on fruit, 0 elsewhere.</summary>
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
                var reach = crownRadius * Range(rng, spec.Reach - 0.06f, spec.Reach + 0.06f);
                var r = crownRadius * Range(rng, spec.LobeSize - 0.05f, spec.LobeSize + 0.05f);
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * reach, crownHeight * Range(rng, -0.28f, 0.18f), Mathf.Sin(a) * reach),
                    Radii = new Vector3(r, r * Range(rng, 0.72f, 0.86f), r)
                });
            }

            for (var i = 0; i < spec.Tops; i++)
            {
                var a = turn + 0.6f + i * Mathf.PI * 2f / spec.Tops;
                var r = crownRadius * Range(rng, 0.4f, 0.48f);
                var off = spec.Tops > 1 ? crownRadius * 0.28f : 0f;
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * off, crownHeight * Range(rng, 0.42f, 0.55f), Mathf.Sin(a) * off),
                    Radii = new Vector3(r, r * 0.8f, r)
                });
            }

            for (var i = 0; i < spec.Hangs; i++)
            {
                var a = turn + 1.9f + i * Mathf.PI * 2f / Mathf.Max(1, spec.Hangs);
                var r = crownRadius * Range(rng, 0.32f, 0.38f);
                lobes.Add(new Lobe
                {
                    Center = crown + new Vector3(Mathf.Cos(a) * crownRadius * 0.62f, -crownHeight * 0.42f, Mathf.Sin(a) * crownRadius * 0.62f),
                    Radii = new Vector3(r, r * 0.75f, r)
                });
            }

            var b = new Builder();
            var bark = NaturePalette.Slot("bark");
            bark.a = NaturePalette.Sway("bark");
            var barkDark = NaturePalette.Slot("barkdark");
            barkDark.a = 0f;

            // Trunk: flared roots, a slight bend toward the lean, then limbs fanning into the side lobes.
            var sides = far ? 5 : 8;
            var trunkPoints = new List<Vector3>();
            var trunkRadii = new List<float>();
            for (var k = 0; k <= 4; k++)
            {
                var t = k / 4f;
                trunkPoints.Add(new Vector3(lean.x * t * t, trunkHeight * t * 1.05f - 0.15f, lean.z * t * t));
                trunkRadii.Add(trunkRadius * (k == 0 ? spec.Flare : Mathf.Lerp(1.15f, 0.62f, t)));
            }

            if (spec.Trunk) Tube(b, trunkPoints, trunkRadii, sides, barkDark, bark);
            if (!far && spec.Limbs)
            {
                var scale = crownRadius / 4.8f;
                for (var i = 1; i <= ring; i++)
                {
                    var end = Vector3.Lerp(top, lobes[i].Center, 0.72f) + Vector3.down * 0.3f * scale;
                    var start = top + Vector3.down * Range(rng, 0.4f, 1.1f) * trunkHeight / 3.9f;
                    var mid = Vector3.Lerp(start, end, 0.5f) + Vector3.up * 0.35f * scale;
                    Tube(b, new List<Vector3> { start, mid, end },
                        new List<float> { trunkRadius * 0.45f, trunkRadius * 0.3f, trunkRadius * 0.14f }, 5, bark, bark);
                }
            }

            var detail = far ? 1 : 2;
            foreach (var lobe in lobes) AddLobe(b, lobe, lobes, crown, crownRadii, detail, far, spec);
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
            var sphere = UnitSphere(far ? 1 : 2);
            var count = far ? spec.FruitCount / 2 : spec.FruitCount;
            var placed = 0;
            var taken = new List<Vector3>();
            for (var attempt = 0; placed < count && attempt < count * 40; attempt++)
            {
                var lobe = lobes[rng.Next(lobes.Count)];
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
                    var surface = LobeSurface(lobe, dir, far, out var normal);
                    var at = surface + normal * size * 0.45f;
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
                            var swell = 1f + 0.32f * Mathf.Pow(0.5f - 0.5f * u.y, 2f);
                            q = new Vector3(q.x * swell, q.y, q.z * swell);
                        }
                        b.Add(at + q, u, color, new Vector4(at.x, at.y, at.z, 0.4f), mark);
                    }

                    for (var t = 0; t < sphere.Triangles.Count; t += 3)
                        b.Tri(start + sphere.Triangles[t], start + sphere.Triangles[t + 1], start + sphere.Triangles[t + 2], at);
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

        /// <summary>A point on a lobe's displaced surface along a unit direction, and its outward normal.</summary>
        private static Vector3 LobeSurface(Lobe lobe, Vector3 dir, bool far, out Vector3 normal)
        {
            var raw = lobe.Center + Vector3.Scale(dir, lobe.Radii);
            var bump = (Noise(raw * 0.42f) - 0.5f) * 0.34f + (Noise(raw * 1.25f + Vector3.one * 7.1f) - 0.5f) * 0.2f;
            normal = new Vector3(dir.x / lobe.Radii.x, dir.y / lobe.Radii.y, dir.z / lobe.Radii.z).normalized;
            return lobe.Center + Vector3.Scale(dir, lobe.Radii) * (1f + bump * (far ? 0.6f : 1f));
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
            var tiers = far ? 4 : new[] { 6, 7 }[variant];
            var segments = far ? 7 : 14;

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
                var apex = new Vector3(Range(rng, -0.06f, 0.06f), y0 + tall, Range(rng, -0.06f, 0.06f));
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
                    var tip = s % 2 == 0 ? 1f : 0.8f;
                    var rr = radius * tip * (1f + (Noise(new Vector3(a * 3f, i * 5.3f, variant)) - 0.5f) * 0.18f);
                    var rimPos = radial * rr + Vector3.up * (y0 - (tip > 0.9f ? radius * 0.14f : 0f));
                    var waistPos = radial * rr * 0.58f + Vector3.up * (y0 + tall * 0.42f);
                    var underPos = radial * radius * 0.22f + Vector3.up * (y0 + tall * 0.12f);
                    rim[s] = b.Add(rimPos, PineNormal(rimPos, radial, 0.35f, center, whole), Shade(dark, mid, light, 0.35f + t * 0.35f), outline);
                    waist[s] = b.Add(waistPos, PineNormal(waistPos, radial, 0.6f, center, whole), Shade(dark, mid, light, 0.6f + t * 0.35f), outline);
                    under[s] = b.Add(underPos, Vector3.down, Shade(dark, mid, light, 0.05f), outline);
                }

                var peak = b.Add(apex, Vector3.up, Shade(dark, mid, light, 1f), outline);
                for (var s = 0; s < segments; s++)
                {
                    var n = (s + 1) % segments;
                    b.Tri(rim[s], waist[s], rim[n], axis);
                    b.Tri(rim[n], waist[s], waist[n], axis);
                    b.Tri(waist[s], peak, waist[n], axis);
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
            var lumps = far ? 0.6f : 1f;

            var index = new int[sphere.Vertices.Count];
            var positions = new Vector3[sphere.Vertices.Count];
            for (var k = 0; k < sphere.Vertices.Count; k++)
            {
                var u = sphere.Vertices[k];
                var raw = lobe.Center + Vector3.Scale(u, lobe.Radii);
                var bump = (Noise(raw * 0.42f) - 0.5f) * 0.34f + (Noise(raw * 1.25f + Vector3.one * 7.1f) - 0.5f) * 0.2f;
                var p = lobe.Center + Vector3.Scale(u, lobe.Radii) * (1f + bump * lumps);
                positions[k] = p;

                var own = new Vector3(u.x / lobe.Radii.x, u.y / lobe.Radii.y, u.z / lobe.Radii.z).normalized;
                var whole = new Vector3((p.x - crown.x) / crownRadii.x, (p.y - crown.y) / crownRadii.y, (p.z - crown.z) / crownRadii.z).normalized;
                var n = Vector3.Lerp(own, whole, 0.72f).normalized;

                // Underside and inner pockets darker, the sunny top lighter.
                var height = Mathf.Clamp01((p.y - (crown.y - crownRadii.y)) / (2f * crownRadii.y));
                var depth = Mathf.Clamp01(new Vector3((p.x - crown.x) / crownRadii.x, (p.y - crown.y) / crownRadii.y, (p.z - crown.z) / crownRadii.z).magnitude);
                var k01 = Mathf.Clamp01(0.15f + height * 0.6f + whole.y * 0.2f + (depth - 0.75f) * 0.6f);
                var c = k01 < 0.5f ? Color.Lerp(dark, mid, k01 * 2f) : Color.Lerp(mid, light, (k01 - 0.5f) * 2f);
                c.a = 1f;
                index[k] = b.Add(p, n, c, center);
                if (far || k % 5 != 0 || depth < 0.74f || Buried(p, lobe, all)) continue;
                // Paired leaf fans interrupt the round outer silhouette. Keep crown normals
                // and attach at the same wind weight as their supporting branches.
                var tangent = Vector3.Cross(own, Vector3.up).normalized;
                var axis = Vector3.Cross(tangent, own);
                var size = Mathf.Clamp(spec.CrownRadius * 0.119f, 0.12f, 0.49f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var spread = axis * (0.35f + bump * 3f) + tangent * (side * 0.8f);
                    var end = p + size * (spread + own * 0.48f - Vector3.up * 0.18f);
                    var width = Vector3.Cross(own, spread).normalized * (size * 0.34f);
                    var middle = Vector3.Lerp(p, end, 0.51f) + own * size * 0.15f;
                    var tint = Color.Lerp(c, light, side > 0 ? 0.31f : 0.15f);
                    tint.a = 1f;
                    var left = b.Add(middle - width, n, c, center);
                    var right = b.Add(middle + width, n, tint, center);
                    var tip = b.Add(end, n, tint, center);
                    b.Tri(index[k], left, right, lobe.Center);
                    b.Tri(left, right, tip, lobe.Center);
                }
            }

            var tris = sphere.Triangles;
            for (var t = 0; t < tris.Count; t += 3)
            {
                // Faces buried inside another lobe never show: skip them.
                if (Buried(positions[tris[t]], lobe, all) && Buried(positions[tris[t + 1]], lobe, all) && Buried(positions[tris[t + 2]], lobe, all)) continue;
                b.Tri(index[tris[t]], index[tris[t + 1]], index[tris[t + 2]], lobe.Center);
            }
        }

        private static bool Buried(Vector3 p, Lobe self, List<Lobe> all)
        {
            foreach (var other in all)
            {
                if (other.Center == self.Center) continue;
                var d = p - other.Center;
                var e = new Vector3(d.x / other.Radii.x, d.y / other.Radii.y, d.z / other.Radii.z);
                if (e.sqrMagnitude < 0.8f) return true;
            }

            return false;
        }

        /// <summary>Closed tube through points with a radius per point; root color at the base, tip color above.</summary>
        private static void Tube(Builder b, List<Vector3> points, List<float> radii, int sides, Color baseColor, Color color)
        {
            var rings = new List<int>();
            for (var i = 0; i < points.Count; i++)
            {
                var prev = points[Mathf.Max(0, i - 1)];
                var next = points[Mathf.Min(points.Count - 1, i + 1)];
                var dir = (next - prev).normalized;
                var side = Vector3.Cross(dir, Vector3.forward);
                if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.right);
                side.Normalize();
                var up = Vector3.Cross(side, dir).normalized;
                var mid = (points[0] + points[points.Count - 1]) * 0.5f;
                var center = new Vector4(mid.x, mid.y, mid.z, 1f);
                var c = i == 0 ? baseColor : color;
                rings.Add(b.Vertices.Count);
                for (var s = 0; s < sides; s++)
                {
                    var a = s * Mathf.PI * 2f / sides;
                    var radial = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    b.Add(points[i] + radial * radii[i], radial, c, center);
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
