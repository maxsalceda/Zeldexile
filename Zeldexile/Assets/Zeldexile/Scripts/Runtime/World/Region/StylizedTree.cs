using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Trees built in code, in the look of anime open worlds. Wood is smooth and tapered: a flared trunk, limbs that
    /// leave it at different heights and fork (StylizedTreeWood). Broadleaf and orchard crowns are masses of
    /// painted leaf sprays over a leafy dark core, lit by normals that bend toward the whole crown (StylizedTreeCrown);
    /// orchard trees carry their fruit among them (StylizedTreeFruit). Conifers are whorls of drooping boughs
    /// (StylizedTreePine). The ancient araucaria is not one of them: it is a model (AncientTree).
    /// Each tree has five versions with the same layout: "_perto" (a second layer of small sprays), near, "_meio" (fewer, larger sprays), "_lod" (one closed
    /// hull, no textures) and "_longe" (a few dozen triangles). Same mesh conventions as <see cref="NatureMeshes"/>
    /// (vertex color = slot color, alpha = wind sway, TEXCOORD1 = part center); TEXCOORD2 places the textures.
    /// </summary>
    public static partial class StylizedTree
    {
        public const string Prefix = "arvore_copa_";

        /// <summary>How much of a tree is built. The layout (masses, limbs, fruit spots) never changes between them.</summary>
        private enum Level { Close, Near, Mid, Far, Horizon }

        private sealed class Lobe
        {
            public Vector3 Center;
            public Vector3 Radii;
            public Vector3[] Surface;
            /// <summary>In flower: it wears the colours and the painting of the blossom, and keeps them in any grove.</summary>
            public bool Bloom;
            /// <summary>The fall of a weeping crown: only the far hull is drawn around it; near by, hanging strands stand there.</summary>
            public bool Drape;
        }

        internal sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector4> Centers = new List<Vector4>();
            /// <summary>UV0.y: foliage -1, spray -2 (ferns, ivy), wood -3, fruit/stem 1, fruit leaf 2.
            /// UV0.x: local light, tip weight, or the shared rank of the fruit assembly.</summary>
            public readonly List<Vector2> Marks = new List<Vector2>();
            /// <summary>TEXCOORD2, read only by tree materials: xy = texture place; z = free tip weight (leaves) or
            /// shade (wood); w = 1 + own roll for a leaf spray, -1 for bark,
            /// -2 for the leafy heart of a crown (x = repeats per metre), 0 for none.</summary>
            public readonly List<Vector4> Paint = new List<Vector4>();
            public readonly List<int> Triangles = new List<int>();
            public bool Painted;

            public int Add(Vector3 p, Vector3 n, Color c, Vector4 center, Vector2 mark = default, Vector4 paint = default)
            {
                Paint.Add(paint);
                if (paint.w != 0f) Painted = true;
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
            /// <summary>Cell of the tuft texture (column, row) and the size of a tuft in metres.</summary>
            public Vector2 Tuft;
            public float TuftSize;
            /// <summary>Size of one painting in its texture, how upright the sprays stand (0 = like shingles) and how
            /// large the leaves laid on the dark heart are.</summary>
            public Vector2 Cells = new Vector2(0.25f, 0.5f);
            public float HeartScale = 1f;
            /// <summary>Paintings side by side for this kind of leaf: 2, or 1 when the species has a single one.</summary>
            public int Paintings = 2;
            /// <summary>Bark of its own (foot and top); none = the common brown.</summary>
            public Color? BarkLow, BarkHigh;
            /// <summary>Sideways kinks of the trunk, in metres, and the stretch of it the limbs leave from.</summary>
            public float Crook, LimbFrom = 0.47f, LimbTo = 0.66f;
            /// <summary>Buttresses at the foot; 0 = by the girth.</summary>
            public int Toes;
            /// <summary>Share of the masses in flower (the high ones first), their three tones and their painting.</summary>
            public float BloomShare;
            public Color BloomDark, BloomMid, BloomLight;
            public Vector2 BloomTuft;
            /// <summary>Blossoms ("petal" fruit) of this colour instead of white.</summary>
            public Color? Petal;
            /// <summary>An open crown: far away each mass stays on its own instead of one closed hull.</summary>
            public bool Blobs;
            /// <summary>Strands hanging from the rim, as a share of the crown radius, and their painting.</summary>
            public float Weep;
            public Vector2 WeepTuft;
            /// <summary>No leaves at all: a dead tree.</summary>
            public bool Bare;
            /// <summary>Fruit that grows on the bark of the trunk.</summary>
            public int Berries;
        }

        /// <summary>The mesh for a nature model name built in code, or null when the name is not one of them.</summary>
        public static Mesh ForModel(string name)
        {
            if (name == "raiz") return Root(name);
            var modelled = ModelledTree.ForModel(name);
            if (modelled != null) return modelled;
            var far = name.EndsWith("_perto") ? Level.Close : name.EndsWith("_meio") ? Level.Mid : name.EndsWith("_lod") ? Level.Far
                : name.EndsWith("_longe") ? Level.Horizon : Level.Near;
            var bare = far == Level.Near ? name : name.Substring(0, name.LastIndexOf('_'));
            var cut = bare.LastIndexOf('_');
            if (cut < 0 || !int.TryParse(bare.Substring(cut + 1), out var variant)) return null;
            switch (bare.Substring(0, cut + 1))
            {
                case Prefix: return Crowned(Broadleaf(variant), far, name);
                case "laranjeira_": return Crowned(Orchard(false, variant), far, name);
                case "pereira_": return Crowned(Orchard(true, variant), far, name);
                case "cipreste_": return Pine(variant, far, name);
                case "arbusto_": return Crowned(Bush(variant), far, name);
                default: return Flora(bare.Substring(0, cut), variant, far, name) ?? Coastal(bare.Substring(0, cut), variant, far, name);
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
                // Round, tall and wide: three silhouettes of the same wood.
                Squash = new[] { 0.78f, 0.96f, 0.66f }[variant],
                Reach = new[] { 0.60f, 0.56f, 0.66f }[variant],
                LobeSize = 0.42f,
                Core = 0.50f,
                TuftSize = new[] { 1.30f, 1.36f, 1.46f }[variant],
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
                LobeSize = 0.46f,
                Core = 0.56f,
                Tuft = pear ? new Vector2(0f, 1f) : new Vector2(1f, 0f),
                TuftSize = new[] { 0.68f, 0.84f, 0.84f, 0.78f }[variant],
                Tops = variant == 0 ? 1 : 2,
                Hangs = variant == 0 ? 0 : 1,
                Fruit = pear ? "pear" : "orange",
                FruitCount = new[] { 14, 52, 42, 30 }[variant],
                FruitSize = pear ? 0.105f : 0.10f,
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
                TuftSize = 0.50f,
                Tops = 1,
                Hangs = 0,
                Limbs = false,
                Trunk = false,
                Fruit = variant == 2 ? "petal" : null,
                FruitCount = 26,
                FruitSize = 0.075f,
                Dark = Leaf("leafdark", 1f, 1.05f, 1f), Mid = Leaf("leaf"), Light = Leaf("leaflight")
            };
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
            if (b.Painted) mesh.SetUVs(2, b.Paint);
            mesh.SetTriangles(b.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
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
                if (other != self && !other.Drape && RadiusSquared(p, other) < 0.88f) return true;

            return false;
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
