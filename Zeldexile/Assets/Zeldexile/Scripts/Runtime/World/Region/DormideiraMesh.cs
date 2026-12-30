using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The body of the Dormideira-brava, built once for each of its three shapes: a rosette of toothed leaves, two shut
    /// buds, a thorny neck and a trap of two cupped lobes fringed with long teeth. Every part is modelled around the bone
    /// that carries it (the neck around its own line), and its colours are drawn by the shader from its place on the part.
    /// Vertex: uv = place on the part; uv2.x = part, uv2.y = its own number; colour r = ink line, g = how open to the sky.
    /// </summary>
    internal static class DormideiraMesh
    {
        internal const int Shapes = 3, Neck = 7, Leaves = 9, Buds = 2;
        internal const int Head = Neck, Upper = Neck + 1, Lower = Neck + 2, FirstLeaf = Neck + 3, FirstBud = FirstLeaf + Leaves, Bones = FirstBud + Buds;
        /// <summary>Length of the neck as it is modelled, and of a jaw from its hinge to the lip (m, size 1).</summary>
        internal const float NeckLength = 0.84f, JawLength = 0.37f;

        internal enum Part { Stem, Thorn, Outside, Lip, Inside, Tooth, Dew, Calyx, LeafTop, LeafUnder }

        /// <summary>Where a leaf or a bud leaves the foot: yaw and rise in degrees.</summary>
        internal struct Limb { internal float Yaw, Rise; }

        internal sealed class Shape
        {
            internal Mesh Mesh;
            internal Limb[] Leaf, Bud;
        }

        private static readonly Shape[] Made = new Shape[Shapes];

        internal static Shape Of(int which)
        {
            which = Mathf.Abs(which) % Shapes;
            return Made[which] != null && Made[which].Mesh != null ? Made[which] : Made[which] = Build(which);
        }

        // ---------------------------------------------------------------- gathering vertices

        private static readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
        private static readonly List<Vector2> Place = new List<Vector2>(), Kind = new List<Vector2>();
        private static readonly List<Color> Tone = new List<Color>();
        private static readonly List<BoneWeight> Weight = new List<BoneWeight>();
        private static readonly List<int> T = new List<int>();
        private static int _start, _corner;

        private static BoneWeight On(int bone) => new BoneWeight { boneIndex0 = bone, weight0 = 1f };

        private static int Add(Vector3 p, Vector2 place, Part part, float own, float ink, float open, BoneWeight weight)
        {
            P.Add(p);
            N.Add(Vector3.zero);
            Place.Add(place);
            Kind.Add(new Vector2((int)part, own));
            Tone.Add(new Color(ink, open, 0f, 1f));
            Weight.Add(weight);
            return P.Count - 1;
        }

        private static void Quad(int a, int b, int c, int d)
        {
            T.Add(a); T.Add(b); T.Add(c);
            T.Add(a); T.Add(c); T.Add(d);
        }

        private static void Open()
        {
            _start = P.Count;
            _corner = T.Count;
        }

        /// <summary>Smooth normals over what was added since Open: vertices at the same place share theirs.</summary>
        private static void Close()
        {
            var sums = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 20000f), Mathf.RoundToInt(p.y * 20000f), Mathf.RoundToInt(p.z * 20000f));
            for (var i = _corner; i < T.Count; i += 3)
            {
                Vector3 a = P[T[i]], b = P[T[i + 1]], c = P[T[i + 2]];
                var face = Vector3.Cross(b - a, c - a);
                foreach (var p in new[] { a, b, c })
                {
                    sums.TryGetValue(Key(p), out var had);
                    sums[Key(p)] = had + face;
                }
            }
            for (var i = _start; i < P.Count; i++) N[i] = sums.TryGetValue(Key(P[i]), out var n) && n.sqrMagnitude > 1e-20f ? n.normalized : Vector3.up;
        }

        // ---------------------------------------------------------------- parts

        /// <summary>A round, tapering thing along a line: necks, thorns, teeth, stalks. Closed at the tip.</summary>
        private static void Tube(Vector3[] line, float[] girth, int sides, Part part, float own, float ink, System.Func<int, BoneWeight> weight, System.Func<int, float> open)
        {
            Open();
            var rows = line.Length;
            var side = Vector3.zero;
            for (var j = 0; j < rows; j++)
            {
                var along = (line[Mathf.Min(j + 1, rows - 1)] - line[Mathf.Max(j - 1, 0)]).normalized;
                side = side == Vector3.zero ? Vector3.Cross(along, Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.right).normalized : Vector3.ProjectOnPlane(side, along).normalized;
                var other = Vector3.Cross(along, side);
                for (var i = 0; i <= sides; i++)
                {
                    var a = i * Mathf.PI * 2f / sides;
                    // The seam ends exactly where it began, so both ends share a normal.
                    if (i == sides) a = 0f;
                    Add(line[j] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * girth[j], new Vector2(i / (float)sides, j / (rows - 1f)), part, own, ink, open(j), weight(j));
                }
            }
            for (var j = 1; j < rows; j++)
            for (var i = 0; i < sides; i++)
            {
                int a = _start + (j - 1) * (sides + 1) + i, b = a + sides + 1;
                Quad(a, a + 1, b + 1, b);
            }
            Close();
        }

        private static void Ball(Vector3 middle, Vector3 radii, int sides, int rows, Part part, float own, float ink, int bone, float open, float front = 1f)
        {
            Open();
            for (var j = 0; j <= rows; j++)
            {
                var up = j * Mathf.PI / rows;
                for (var i = 0; i <= sides; i++)
                {
                    var a = i == sides ? 0f : i * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(up) * Mathf.Cos(a), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Sin(a));
                    Add(middle + Vector3.Scale(new Vector3(d.x, d.y, d.z > 0f ? d.z * front : d.z), radii), new Vector2(d.x, d.z), part, own, ink, open, On(bone));
                }
            }
            for (var j = 0; j < rows; j++)
            for (var i = 0; i < sides; i++)
            {
                int a = _start + j * (sides + 1) + i, b = a + sides + 1;
                Quad(a, a + 1, b + 1, b);
            }
            Close();
        }

        private const float Wide = 0.172f, Deep = 0.128f, Broadest = 0.44f;

        /// <summary>Half the width of a lobe at s, from the hinge (0) to the lip in front (1).</summary>
        private static float WidthAt(float s) => s >= Broadest ? Wide * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((s - Broadest) / (1f - Broadest), 2f)))
            : Wide * (1f - 0.42f * Mathf.Pow((Broadest - s) / Broadest, 2f));

        private static float RowAt(float k)
        {
            const float turn = 0.42f;
            return k < turn ? Broadest * k / turn : Broadest + (1f - Broadest) * Mathf.Sin((k - turn) / (1f - turn) * Mathf.PI * 0.5f);
        }

        /// <summary>A point of the cup of the upper jaw; the lower one is its mirror. The lip waves a little.</summary>
        private static Vector3 Cup(float s, float t, float thick)
        {
            var w = WidthAt(s);
            var dome = Deep * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(t), 2.3f)), 0.72f) * Mathf.Pow(w / Wide, 0.85f) * (0.80f + 0.32f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(s * 0.9f + 0.12f)));
            var shrink = 1f - thick * 3.2f;
            return new Vector3(t * w * shrink, Mathf.Max(0f, dome - thick) + 0.006f * Mathf.Sin(s * 17f + t * 2f) * Mathf.Pow(Mathf.Abs(t), 6f), JawLength * s * (1f - thick * 1.2f * s));
        }

        /// <summary>One jaw around the hinge line, hollow side toward the other one. size 1 for the trap; the buds are small and shut.</summary>
        private static void Jaw(int bone, bool lower, float size, Matrix4x4 set, float own, bool fringe)
        {
            var flip = lower ? -1f : 1f;
            Vector3 Put(Vector3 p) => set.MultiplyPoint3x4(new Vector3(p.x, p.y * flip, p.z) * size);
            int rows = fringe ? 16 : 9, across = fringe ? 14 : 8;
            const float thick = 0.017f;
            Open();
            // Outside, inside and the fat lip between them, each with vertices of its own so their colours meet in a clean edge.
            void Sheet(Part part, float inner, bool turned)
            {
                var first = P.Count;
                for (var j = 0; j <= rows; j++)
                for (var i = 0; i <= across; i++)
                {
                    var s = RowAt(j / (float)rows);
                    // Closer together toward the rim, where the cup turns.
                    var t = Mathf.Sin((i / (float)across * 2f - 1f) * Mathf.PI * 0.5f);
                    Add(Put(Cup(s, t, inner)), new Vector2(t, s), part, own, part == Part.Outside ? 1f : 0f, part == Part.Inside ? Mathf.Lerp(0.45f, 1f, Mathf.Max(s, Mathf.Abs(t) * 0.8f)) : 1f, On(bone));
                }
                for (var j = 0; j < rows; j++)
                for (var i = 0; i < across; i++)
                {
                    int a = first + j * (across + 1) + i, b = a + across + 1;
                    if (turned != lower) Quad(a, a + 1, b + 1, b);
                    else Quad(a, b, b + 1, a + 1);
                }
            }
            Sheet(Part.Outside, 0f, false);
            Sheet(Part.Inside, thick, true);

            // The lip follows the rim from one end of the hinge round the front to the other.
            var rim = new List<(float s, float t)>();
            for (var j = 0; j <= rows; j++) rim.Add((RowAt(j / (float)rows), 1f));
            for (var j = rows - 1; j >= 0; j--) rim.Add((RowAt(j / (float)rows), -1f));
            var lip = P.Count;
            for (var j = 0; j < rim.Count; j++)
            {
                var (s, t) = rim[j];
                Vector3 outer = Cup(s, t, 0f), inside = Cup(s, t, thick);
                var away = new Vector3(outer.x, 0f, (s - Broadest) * JawLength).normalized;
                var fat = (outer + inside) * 0.5f + away * 0.011f - Vector3.up * 0.008f;
                for (var i = 0; i < 3; i++) Add(Put(i == 0 ? outer : i == 1 ? fat : inside), new Vector2(i * 0.5f, j / (rim.Count - 1f)), Part.Lip, own, i == 0 ? 1f : 0.4f, 1f, On(bone));
            }
            for (var j = 1; j < rim.Count; j++)
            for (var i = 0; i < 2; i++)
            {
                int a = lip + (j - 1) * 3 + i, b = a + 3;
                if (lower) Quad(a, a + 1, b + 1, b);
                else Quad(a, b, b + 1, a + 1);
            }
            Close();

            // Teeth, longest in front. Those of one jaw fall between those of the other.
            var count = fringe ? 19 : 9;
            for (var k = 0; k < count; k++)
            {
                var q = (k + (lower ? 0.5f : 0f)) / count;
                if (lower && k == count - 1) continue;
                // Around the rim: q 0 and 1 are the hinge, 0.5 the middle of the front.
                var round = Mathf.Lerp(0.14f, 0.86f, (q * count + (lower ? 0f : 0.5f)) / count);
                var right = round < 0.5f;
                var s = RowAt(Mathf.Clamp01((right ? round : 1f - round) * 2f));
                var t = right ? 1f : -1f;
                var root = Cup(s, t, thick * 0.4f);
                var away = new Vector3(root.x * 1.2f, 0f, Mathf.Max(0f, s - 0.30f) * JawLength).normalized;
                var length = (fringe ? Mathf.Lerp(0.055f, 0.118f, Mathf.Pow(s, 1.5f)) : 0.075f) * (1f + 0.16f * Mathf.Sin(k * 5.3f + own));
                var line = new Vector3[5];
                var girth = new float[5];
                for (var j = 0; j < 5; j++)
                {
                    var g = j / 4f;
                    // Out of the lip, down over the other jaw and in again at the point.
                    line[j] = Put(root + away * (length * (0.52f * g - 0.36f * g * g) + 0.006f) - Vector3.up * (length * (0.55f * g + 0.40f * g * g) - 0.002f));
                    girth[j] = size * 0.0098f * Mathf.Pow(1f - g, 0.75f) + 0.0004f;
                }
                Tube(line, girth, 6, Part.Tooth, k, 0.55f, _ => On(bone), _ => 1f);
            }

            if (!fringe) return;
            // Dew that draws the flies: drops on the inside of the lip, and three hairs that feel what steps in.
            for (var k = 0; k < 7; k++)
            {
                var round = Mathf.Lerp(0.20f, 0.80f, k / 6f) + 0.02f * Mathf.Sin(k * 7f + own);
                var right = round < 0.5f;
                var s = RowAt(Mathf.Clamp01((right ? round : 1f - round) * 2f));
                var at = Cup(s * 0.95f, (right ? 1f : -1f) * 0.90f, thick);
                Ball(Put(at - Vector3.up * 0.004f), Vector3.one * (0.0092f + 0.0030f * Mathf.Sin(k * 3.7f)), 7, 5, Part.Dew, k, 0f, bone, 1f);
            }
            for (var k = 0; k < 3; k++)
            {
                var at = Cup(0.40f + 0.13f * (k % 2), (k - 1) * 0.40f, thick);
                var tip = at - Vector3.up * 0.052f + new Vector3((k - 1) * 0.008f, 0f, 0.012f);
                Tube(new[] { Put(at), Put((at + tip) * 0.5f + Vector3.forward * 0.004f), Put(tip) }, new[] { 0.0042f, 0.0030f, 0.0022f }, 5, Part.Thorn, 9f, 0f, _ => On(bone), _ => 0.9f);
                Ball(Put(tip), Vector3.one * 0.0080f, 7, 5, Part.Dew, k + 11, 0f, bone, 1f);
            }
        }

        /// <summary>A leaf that leaves the foot along +Z, arches and rests its point near the ground. Toothed, folded along the rib.</summary>
        private static void Leaf(int bone, float length, float width, float arch, float own)
        {
            const int rows = 22, across = 6;
            Vector3 At(int j, int i, float down)
            {
                var s = j / (float)rows;
                var t = i / (across * 0.5f) - 1f;
                var broad = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(s * 0.985f + 0.012f), 0.78f)), 0.85f);
                // Every other row is a notch: a saw along the edge, fading at both ends.
                var saw = Mathf.Abs(t) > 0.99f ? (j % 2 == 0 ? 1.10f : 0.86f) : 1f;
                var w = width * Mathf.Max(0.10f * (1f - s), broad) * Mathf.Lerp(1f, saw, Mathf.Clamp01(broad * 1.6f));
                var bend = arch * s;
                var y = length * (arch > 0.01f ? 0.60f * Mathf.Sin(s * Mathf.PI * 0.93f) * 0.42f * arch : 0f);
                var sweep = length * 0.10f * Mathf.Sin(s * 2.6f + own * 1.7f) * s;
                // The rib is the bottom of the fold, and the blade curls down again toward the edge.
                y += w * (0.62f * Mathf.Abs(t) - 0.46f * t * t) + 0.010f * Mathf.Sin(s * 13f + own * 3f + t * 1.6f) * Mathf.Abs(t) * broad;
                return new Vector3(t * w + sweep, y - down + 0.012f * (1f - s), length * s * (1f - 0.06f * bend));
            }
            Open();
            for (var under = 0; under < 2; under++)
            {
                var first = P.Count;
                for (var j = 0; j <= rows; j++)
                for (var i = 0; i <= across; i++)
                {
                    var s = j / (float)rows;
                    var t = i / (across * 0.5f) - 1f;
                    var edge = Mathf.Abs(t) > 0.99f || j == rows;
                    Add(At(j, i, under == 1 && !edge ? 0.0055f : under == 1 ? 0.0012f : 0f), new Vector2(t, s), under == 1 ? Part.LeafUnder : Part.LeafTop, own, under == 0 ? 0.85f : 0.55f,
                        Mathf.Lerp(0.50f, 1f, Mathf.Clamp01(s * 2.6f)), On(bone));
                }
                for (var j = 0; j < rows; j++)
                for (var i = 0; i < across; i++)
                {
                    int a = first + j * (across + 1) + i, b = a + across + 1;
                    if (under == 0) Quad(a, b, b + 1, a + 1);
                    else Quad(a, a + 1, b + 1, b);
                }
            }
            Close();
        }

        // ---------------------------------------------------------------- the whole plant

        private static BoneWeight Along(float y)
        {
            var k = Mathf.Clamp(y / NeckLength * (Neck - 1), 0f, Neck - 1.001f);
            var i = (int)k;
            return new BoneWeight { boneIndex0 = i, weight0 = 1f - (k - i), boneIndex1 = i + 1, weight1 = k - i };
        }

        private static Shape Build(int which)
        {
            foreach (var list in new System.Collections.IList[] { P, N, Place, Kind, Tone, Weight, T }) list.Clear();
            var rng = new System.Random(7301 + which * 97);
            float Pick(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var shape = new Shape { Leaf = new Limb[Leaves], Bud = new Limb[Buds] };

            // The neck: swollen at the foot, thin under the head, with a few hooked thorns.
            const int rings = 25;
            var line = new Vector3[rings];
            var girth = new float[rings];
            for (var j = 0; j < rings; j++)
            {
                var s = j / (rings - 1f);
                // It goes on into the ground, so no slope shows where it ends.
                line[j] = Vector3.up * Mathf.Lerp(-0.13f, NeckLength, s);
                s = Mathf.Max(0f, line[j].y / NeckLength);
                girth[j] = Mathf.Lerp(0.043f, 0.029f, s) + 0.030f * Mathf.Exp(-s * 13f) + 0.012f * Mathf.Exp(-Mathf.Pow((s - 1f) * 9f, 2f)) + 0.0028f * Mathf.Sin(s * 40f + which);
            }
            Tube(line, girth, 12, Part.Stem, which, 1f, j => Along(line[j].y), j => Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(j / 6f)));
            for (var k = 0; k < 11; k++)
            {
                var y = NeckLength * Mathf.Lerp(0.16f, 0.86f, (k + Pick(-0.3f, 0.3f)) / 10f);
                var turn = Quaternion.Euler(0f, k * 137.5f + which * 40f, 0f);
                var from = Mathf.Lerp(0.043f, 0.029f, y / NeckLength) * 0.8f;
                var long1 = Pick(0.030f, 0.046f);
                Vector3 Out(float r, float up) => turn * new Vector3(0f, 0f, from + r) + Vector3.up * (y + up);
                Tube(new[] { Out(0f, 0f), Out(long1 * 0.55f, long1 * 0.12f), Out(long1, long1 * 0.62f) }, new[] { 0.0115f, 0.0066f, 0.0006f }, 6, Part.Thorn, k, 0.5f, _ => Along(y), _ => 1f);
            }

            // The trap, and the calyx its lobes are hinged in.
            Jaw(Upper, false, 1f, Matrix4x4.identity, which, true);
            Jaw(Lower, true, 1f, Matrix4x4.identity, which + 0.5f, true);
            // Round behind and nearly flat in front, where it is the bottom of the throat.
            Ball(new Vector3(0f, 0f, -0.012f), new Vector3(0.106f, 0.092f, 0.066f), 18, 14, Part.Calyx, which, 1f, Head, 0.9f, 0.40f);
            for (var k = 0; k < 6; k++)
            {
                // Sepals that clasp it from behind. Those above and below go with their lobe when it opens.
                var jaw = k == 0 || k == 5 ? Upper : k == 2 || k == 3 ? Lower : Head;
                var reach = jaw == Head ? 0.026f : 0.060f;
                var turn = Quaternion.Euler(0f, 0f, k * 60f + 30f);
                Vector3 Bend(float r, float z) => turn * new Vector3(0f, r, z);
                Tube(new[] { Bend(0.024f, -0.074f), Bend(0.082f, -0.050f), Bend(0.114f, 0.004f), Bend(0.128f, reach) }, new[] { 0.018f, 0.024f, 0.017f, 0.0008f }, 7, Part.Thorn, k + 20, 0.8f,
                    j => jaw == Head || j == 0 ? On(Head) : j == 1 ? new BoneWeight { boneIndex0 = Head, weight0 = 0.5f, boneIndex1 = jaw, weight1 = 0.5f } : On(jaw), _ => 1f);
            }

            // Five broad leaves on the ground and four shorter ones over them.
            for (var k = 0; k < Leaves; k++)
            {
                var low = k < 5;
                shape.Leaf[k] = new Limb { Yaw = low ? k * 72f + Pick(-13f, 13f) : (k - 5) * 90f + 38f + Pick(-14f, 14f), Rise = low ? Pick(-4f, 2f) : Pick(24f, 36f) };
                Leaf(FirstLeaf + k, low ? Pick(0.60f, 0.76f) : Pick(0.38f, 0.48f), low ? Pick(0.112f, 0.134f) : Pick(0.066f, 0.080f), low ? Pick(0.55f, 0.75f) : Pick(0.7f, 0.9f), k + which * 10);
            }

            // Buds: shut traps on short stalks.
            for (var k = 0; k < Buds; k++)
            {
                shape.Bud[k] = new Limb { Yaw = 118f + k * 130f + Pick(-20f, 20f), Rise = 0f };
                var high = Pick(0.24f, 0.38f);
                var stalk = new Vector3[8];
                var thin = new float[8];
                for (var j = 0; j < 8; j++)
                {
                    var s = j / 7f;
                    stalk[j] = new Vector3(0f, high * Mathf.Sin(s * 1.75f), 0.03f + 0.17f * s * s);
                    thin[j] = Mathf.Lerp(0.019f, 0.012f, s);
                }
                Tube(stalk, thin, 8, Part.Stem, which + 3 + k, 0.8f, _ => On(FirstBud + k), j => 0.55f + 0.06f * j);
                var size = Pick(0.34f, 0.44f);
                var set = Matrix4x4.TRS(stalk[7], Quaternion.Euler(Pick(-48f, -18f), 0f, Pick(-14f, 14f)), Vector3.one);
                Jaw(FirstBud + k, false, size, set, 5 + k, false);
                Jaw(FirstBud + k, true, size, set, 5.5f + k, false);
                Ball(set.MultiplyPoint3x4(Vector3.zero), Vector3.one * (0.094f * size), 10, 7, Part.Calyx, 5 + k, 0.8f, FirstBud + k, 0.8f);
            }

            var mesh = new Mesh { name = "Dormideira-brava " + which };
            mesh.SetVertices(P);
            mesh.SetNormals(N);
            mesh.SetColors(Tone);
            mesh.SetUVs(0, Place);
            mesh.SetUVs(1, Kind);
            mesh.SetTriangles(T, 0);
            mesh.boneWeights = Weight.ToArray();
            // Everything but the neck is modelled at its own bone.
            var binds = new Matrix4x4[Bones];
            for (var i = 0; i < Bones; i++) binds[i] = i < Neck ? Matrix4x4.Translate(Vector3.down * (NeckLength * i / (Neck - 1f))) : Matrix4x4.identity;
            mesh.bindposes = binds;
            mesh.bounds = new Bounds(Vector3.up * 0.5f, new Vector3(2.8f, 2.2f, 2.8f));
            mesh.UploadMeshData(false);
            shape.Mesh = mesh;
            return shape;
        }
    }
}
