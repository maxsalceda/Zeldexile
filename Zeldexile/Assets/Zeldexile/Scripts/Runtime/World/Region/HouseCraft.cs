using System;
using System.Collections.Generic;
using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Raises the walls and roofs of the taverns, manors and barns, stone by stone and board by board, in metres around
    /// the middle of the house: x to its right, z to its front door, y up from the ground. Touches nothing of the engine
    /// but its maths, so every house of the region is raised on its own thread while the rest of the valley loads.
    /// </summary>
    internal sealed partial class HouseCraft
    {
        /// <summary>The house from up close, and the plain one seen from far away.</summary>
        internal readonly Builder Near = new Builder(), Far = new Builder();
        /// <summary>What stops feet, arrows and the camera.</summary>
        internal readonly List<Vector3> HullPoints = new List<Vector3>();
        internal readonly List<int> HullTriangles = new List<int>();
        private readonly System.Random _rng;

        internal HouseCraft(int seed) => _rng = new System.Random(seed);

        // Vertex alpha picks the finish in House.shader.
        private const float Bare = 0f, Rock = 0.1f, Clay = 0.2f, Lime = 0.3f, Pane = 0.4f, Metal = 0.5f, Paint = 0.6f;
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector3 Y => Vector3.up;
        private static Color C(float r, float g, float b, float finish) => new Color(r, g, b, finish);
        private static Color Tint(Color c, float t) => new Color(c.r * t, c.g * t, c.b * t, c.a);
        private float Roll(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());

        private static readonly Color Oak = C(0.42f, 0.25f, 0.135f, Bare), Pine = C(0.66f, 0.45f, 0.26f, Bare), Dark = C(0.27f, 0.155f, 0.09f, Bare);
        private static readonly Color Iron = C(0.17f, 0.18f, 0.20f, Metal), White = C(0.86f, 0.81f, 0.70f, Lime);

        // ---------------------------------------------------------------- solids

        private void Quad(Builder b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, Color c, Vector3 along, float drift = 0f)
        {
            var across = Vector3.Cross(n, along);
            Vector2 Place(Vector3 p) => new Vector2(Vector3.Dot(p, across) + drift, Vector3.Dot(p, along) + drift);
            var k = b.Add(p0, n, c, default, Place(p0));
            b.Add(p1, n, c, default, Place(p1));
            b.Add(p2, n, c, default, Place(p2));
            b.Add(p3, n, c, default, Place(p3));
            // The diagonals still tell which way it looks when two corners meet, as at the top of a gable.
            if (Vector3.Dot(Vector3.Cross(p2 - p0, p3 - p1), n) > 0f) b.Triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            else b.Triangles.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
        }

        /// <summary>A stone, board or tile lying on a surface: its face between four corners in order, with worn edges
        /// and sides going down into the wall. No back.</summary>
        private void Slab(Builder b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, float depth, float bevel, Color c, Vector3 along, float pillow = 0f)
        {
            var corners = new[] { p0, p1, p2, p3 };
            var middle = (p0 + p1 + p2 + p3) * 0.25f;
            var inside = middle - n * (depth * 0.6f);
            var across = Vector3.Cross(n, along);
            var drift = Roll(0f, 20f);
            Vector2 Place(Vector3 p) => new Vector2(Vector3.Dot(p, across) + drift, Vector3.Dot(p, along) + drift);
            var first = b.Vertices.Count;
            for (var i = 0; i < 4; i++)
            {
                var e = (corners[(i + 1) % 4] - corners[i]).normalized;
                var f = (corners[(i + 3) % 4] - corners[i]).normalized;
                var p = corners[i] + (e + f) * bevel;
                var normal = pillow > 0f ? (n - (e + f).normalized * pillow).normalized : n;
                b.Add(p, normal, c, default, Place(p));
            }
            for (var i = 0; i < 4; i++)
            {
                Vector3 a = corners[i], d = corners[(i + 1) % 4];
                var e = (d - a).normalized;
                var side = Vector3.Cross(e, n);
                if (Vector3.Dot(side, (a + d) * 0.5f - middle) < 0f) side = -side;
                // The skin folds over the edge without a seam, and the joint keeps its own shade.
                var fold = new Vector2(Vector3.Dot(side, across), Vector3.Dot(side, along));
                var shade = Tint(c, 0.62f);
                b.Add(a + e * bevel - n * bevel, side, c, default, Place(a + e * bevel) + fold * bevel);
                b.Add(d - e * bevel - n * bevel, side, c, default, Place(d - e * bevel) + fold * bevel);
                b.Add(d - e * bevel - n * depth, side, shade, default, Place(d - e * bevel) + fold * depth);
                b.Add(a + e * bevel - n * depth, side, shade, default, Place(a + e * bevel) + fold * depth);
            }
            void Four(int q, int r, int s, int t)
            {
                b.Tri(q, r, s, inside);
                b.Tri(q, s, t, inside);
            }
            Four(first, first + 1, first + 2, first + 3);
            for (var i = 0; i < 4; i++)
            {
                int s = first + 4 + i * 4, before = first + 4 + (i + 3) % 4 * 4;
                Four(first + i, first + (i + 1) % 4, s + 1, s);
                Four(s, s + 1, s + 2, s + 3);
                b.Tri(first + i, s, before + 1, inside);
                Four(s, s + 3, before + 2, before + 1);
            }
        }

        /// <summary>A squared timber or dressed stone with all its faces. The grain runs along its longest side.</summary>
        private void Block(Builder b, Vector3 centre, Vector3 half, Quaternion turn, float bevel, Color c, float rough = 0f)
        {
            var first = b.Vertices.Count;
            var grain = half.y >= half.x && half.y >= half.z ? 1 : half.z >= half.x ? 2 : 0;
            var drift = Roll(0f, 20f);
            var shift = new Vector3[8];
            if (rough > 0f) for (var i = 0; i < 8; i++) shift[i] = V(Roll(-rough, rough), Roll(-rough, rough), Roll(-rough, rough));
            c = Tint(c, Roll(0.92f, 1.08f));
            for (var a = 0; a < 3; a++)
            for (var s = -1; s <= 1; s += 2)
            {
                int u = (a + 1) % 3, w = (a + 2) % 3;
                var n = Vector3.zero;
                n[a] = s;
                for (var k = 0; k < 4; k++)
                {
                    int su = k == 0 || k == 3 ? -1 : 1, sw = k < 2 ? -1 : 1;
                    var p = Vector3.zero;
                    p[a] = s * half[a];
                    p[u] = su * (half[u] - bevel);
                    p[w] = sw * (half[w] - bevel);
                    var corner = Vector3.zero;
                    corner[a] = s;
                    corner[u] = su;
                    corner[w] = sw;
                    if (rough > 0f) p += shift[(corner.x > 0 ? 1 : 0) + (corner.y > 0 ? 2 : 0) + (corner.z > 0 ? 4 : 0)];
                    // End grain is tighter than the length of the board; stone is the same all round.
                    var tight = c.a > 0.05f && c.a < 0.35f ? 1f : 3f;
                    var along = a == grain ? p[u] * tight : p[grain];
                    b.Add(centre + turn * p, turn * n, c, default, new Vector2((a == grain ? p[w] * tight : u == grain ? p[w] : p[u]) + drift + a * 3.1f + s * 0.7f, along + drift));
                }
            }

            int At(int a, int s, int sx, int sy, int sz)
            {
                var signs = V(sx, sy, sz);
                int u = (a + 1) % 3, w = (a + 2) % 3;
                var k = signs[w] < 0 ? signs[u] < 0 ? 0 : 1 : signs[u] < 0 ? 3 : 2;
                return first + (a * 2 + (s > 0 ? 1 : 0)) * 4 + k;
            }

            for (var f = 0; f < 6; f++)
            {
                var q = first + f * 4;
                b.Tri(q, q + 1, q + 2, centre);
                b.Tri(q, q + 2, q + 3, centre);
            }
            if (bevel <= 0f) return;
            for (var a = 0; a < 3; a++)
            {
                int u = (a + 1) % 3, w = (a + 2) % 3;
                for (var su = -1; su <= 1; su += 2)
                for (var sw = -1; sw <= 1; sw += 2)
                {
                    Vector3 lo = Vector3.zero, hi = Vector3.zero;
                    lo[a] = -1;
                    hi[a] = 1;
                    lo[u] = hi[u] = su;
                    lo[w] = hi[w] = sw;
                    int p = At(u, su, (int)lo.x, (int)lo.y, (int)lo.z), q = At(u, su, (int)hi.x, (int)hi.y, (int)hi.z);
                    int r = At(w, sw, (int)hi.x, (int)hi.y, (int)hi.z), t = At(w, sw, (int)lo.x, (int)lo.y, (int)lo.z);
                    if (bevel > 0.012f)
                    {
                        // The worn edge carries the skin of one face over to the other instead of squeezing both into it.
                        Vector2 at = b.Marks[p], to = b.Marks[q];
                        var inner = b.Marks[first + (u * 2 + (su > 0 ? 1 : 0)) * 4] + b.Marks[first + (u * 2 + (su > 0 ? 1 : 0)) * 4 + 2];
                        var step = to - at;
                        var over = new Vector2(-step.y, step.x).normalized * (bevel * 1.4f);
                        if (Vector2.Dot(over, inner * 0.5f - at) > 0f) over = -over;
                        r = b.Add(b.Vertices[r], b.Normals[r], b.Colors[r], default, to + over);
                        t = b.Add(b.Vertices[t], b.Normals[t], b.Colors[t], default, at + over);
                    }
                    b.Tri(p, q, r, centre);
                    b.Tri(p, r, t, centre);
                }
            }
            for (var k = 0; k < 8; k++)
            {
                int sx = (k & 1) * 2 - 1, sy = (k >> 1 & 1) * 2 - 1, sz = (k >> 2) * 2 - 1;
                b.Tri(At(0, sx, sx, sy, sz), At(1, sy, sx, sy, sz), At(2, sz, sx, sy, sz), centre);
            }
        }

        /// <summary>A timber from a to b. up: where its height looks.</summary>
        private void Beam(Builder b, Vector3 from, Vector3 to, float width, float height, Color c, Vector3 up, float bevel = 0.018f)
        {
            var axis = to - from;
            Block(b, (from + to) * 0.5f, V(width * 0.5f, height * 0.5f, axis.magnitude * 0.5f), Quaternion.LookRotation(axis, up), Mathf.Min(bevel, Mathf.Min(width, height) * 0.3f), c);
        }

        private void Hull(Vector3 centre, Vector3 half, Quaternion turn)
        {
            var k = HullPoints.Count;
            for (var i = 0; i < 8; i++) HullPoints.Add(centre + turn * V((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z));
            foreach (var t in new[] { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5, 2, 6, 7, 2, 7, 3, 0, 1, 5, 0, 5, 4 }) HullTriangles.Add(k + t);
        }

        private void HullTo(Vector3 min, Vector3 max) => Hull((min + max) * 0.5f, (max - min) * 0.5f, Quaternion.identity);

        // ---------------------------------------------------------------- walls

        private enum HoleKind { Door, Window, Hearth }

        private struct Hole
        {
            public float X0, X1, Y0, Y1;
            public HoleKind Kind;
            public float Middle => (X0 + X1) * 0.5f;
        }

        /// <summary>A straight wall seen from outside: Right runs along it, Out leaves the house. Rise adds a gable.</summary>
        private sealed class Wall
        {
            public Vector3 Foot, Right, Out;
            public float Length, Height, Rise, Thick;
            public readonly List<Hole> Holes = new List<Hole>();

            public Wall(Vector3 outward, float reach, float length, float height, float rise, float thick)
            {
                Out = outward;
                Right = Vector3.Cross(outward, Vector3.up);
                Length = length;
                Height = height;
                Rise = rise;
                Thick = thick;
                Foot = outward * reach - Right * (length * 0.5f);
            }

            public float Top(float x) => Height + Rise * (1f - Mathf.Abs(x / Length * 2f - 1f));
            public Vector3 At(float x, float y, float o = 0f) => Foot + Right * x + Vector3.up * y + Out * o;
            /// <summary>How much of the gable is missing at a height, from each end.</summary>
            public float Cut(float y) => y <= Height || Rise <= 0f ? 0f : (y - Height) / Rise * Length * 0.5f;

            /// <summary>An opening around a place along the wall, measured from its middle towards the house's right (or front).</summary>
            public void Open(HoleKind kind, float place, float width, float y0, float y1)
            {
                var x = Length * 0.5f + place * (Right.x + Right.z > 0f ? 1f : -1f);
                Holes.Add(new Hole { X0 = x - width * 0.5f, X1 = x + width * 0.5f, Y0 = y0, Y1 = y1, Kind = kind });
            }

            public List<float> Bands(float from, float to)
            {
                var list = new SortedSet<float> { from, to };
                foreach (var h in Holes)
                {
                    if (h.Y0 > from && h.Y0 < to) list.Add(h.Y0);
                    if (h.Y1 > from && h.Y1 < to) list.Add(h.Y1);
                }
                if (Rise > 0f && Height > from && Height < to) list.Add(Height);
                return new List<float>(list);
            }

            /// <summary>Stretches of the wall without openings at a height.</summary>
            public List<(float a, float b, bool left, bool right)> Free(float y, float cut)
            {
                var list = new List<(float, float, bool, bool)>();
                var at = cut;
                var edge = true;
                var holes = Holes.FindAll(h => h.Y0 < y && h.Y1 > y);
                holes.Sort((p, q) => p.X0.CompareTo(q.X0));
                foreach (var h in holes)
                {
                    if (h.X0 > at + 0.01f) list.Add((at, h.X0, edge, false));
                    at = h.X1;
                    edge = false;
                }
                if (Length - cut > at + 0.01f) list.Add((at, Length - cut, edge, true));
                return list;
            }
        }

        /// <summary>Field stones in uneven courses over a bed of mortar.</summary>
        private void Masonry(Wall w, float from, float to, Color stone, Color mortar, float size = 1f)
        {
            Plain(Near, w, 0f, mortar, false, from, to);
            var bands = w.Bands(from, to);
            for (var i = 0; i + 1 < bands.Count; i++)
            {
                var rows = Mathf.Max(1, Mathf.RoundToInt((bands[i + 1] - bands[i]) / (0.31f * size)));
                var heights = Shares(rows, 0.30f);
                var y = bands[i];
                for (var r = 0; r < rows; r++)
                {
                    float y0 = y, y1 = y += heights[r] * (bands[i + 1] - bands[i]);
                    foreach (var (a, b, _, _) in w.Free((y0 + y1) * 0.5f, w.Cut(y1)))
                    {
                        var count = Mathf.Max(1, Mathf.RoundToInt((b - a) / (0.50f * size)));
                        var widths = Shares(count, 0.55f);
                        var x = a;
                        for (var k = 0; k < count; k++)
                        {
                            float x0 = x, x1 = x += widths[k] * (b - a);
                            const float gap = 0.013f;
                            var bulge = Roll(0.018f, 0.062f);
                            Vector3 Corner(float px, float py, float dx, float dy) =>
                                w.At(px + dx * (gap + Roll(0f, 0.035f)), py + dy * (gap + Roll(0f, 0.03f)), bulge + Roll(-0.012f, 0.012f));
                            var tone = Tint(stone, Roll(0.76f, 1.20f));
                            var hue = (float)_rng.NextDouble();
                            if (hue < 0.16f) tone = Color.Lerp(tone, C(0.60f, 0.45f, 0.29f, Rock), 0.5f);
                            else if (hue < 0.30f) tone = Color.Lerp(tone, C(0.34f, 0.38f, 0.42f, Rock), 0.55f);
                            Slab(Near, Corner(x0, y0, 1f, 1f), Corner(x1, y0, -1f, 1f), Corner(x1, y1, -1f, -1f), Corner(x0, y1, 1f, -1f), w.Out,
                                bulge + 0.02f, Mathf.Min(0.055f, (y1 - y0) * 0.22f), tone, Y, 0.42f);
                        }
                    }
                }
            }
        }

        private float[] Shares(int count, float uneven)
        {
            var list = new float[count];
            var sum = 0f;
            for (var i = 0; i < count; i++) sum += list[i] = Roll(1f - uneven, 1f + uneven);
            for (var i = 0; i < count; i++) list[i] /= sum;
            return list;
        }

        /// <summary>A smooth coat over one side of a wall, with its openings left out.</summary>
        private void Plain(Builder b, Wall w, float off, Color c, bool inward, float from, float to, bool upright = true)
        {
            var bands = w.Bands(from, to);
            var n = inward ? -w.Out : w.Out;
            var along = upright ? Y : w.Right;
            for (var i = 0; i + 1 < bands.Count; i++)
            {
                float y0 = bands[i], y1 = bands[i + 1], c0 = w.Cut(y0), c1 = w.Cut(y1);
                foreach (var (p, q, left, right) in w.Free((y0 + y1) * 0.5f, c0))
                    Quad(b, w.At(p, y0, off), w.At(left ? Mathf.Min(c1, w.Length * 0.5f) : p, y1, off), w.At(right ? Mathf.Max(w.Length - c1, w.Length * 0.5f) : q, y1, off), w.At(q, y0, off), n, c, along);
            }
        }

        /// <summary>The cut faces of the openings through the thickness of the wall.</summary>
        private void Reveals(Builder b, Wall w, Color c)
        {
            foreach (var h in w.Holes)
            {
                if (h.Kind == HoleKind.Hearth) continue;
                Quad(b, w.At(h.X0, h.Y0), w.At(h.X0, h.Y1), w.At(h.X0, h.Y1, -w.Thick), w.At(h.X0, h.Y0, -w.Thick), w.Right, c, Y);
                Quad(b, w.At(h.X1, h.Y0), w.At(h.X1, h.Y1), w.At(h.X1, h.Y1, -w.Thick), w.At(h.X1, h.Y0, -w.Thick), -w.Right, c, Y);
                Quad(b, w.At(h.X0, h.Y1), w.At(h.X1, h.Y1), w.At(h.X1, h.Y1, -w.Thick), w.At(h.X0, h.Y1, -w.Thick), -Y, c, w.Right);
                Quad(b, w.At(h.X0, h.Y0), w.At(h.X1, h.Y0), w.At(h.X1, h.Y0, -w.Thick), w.At(h.X0, h.Y0, -w.Thick), Y, c, w.Right);
            }
        }

        /// <summary>Upright boards with a batten over every joint, as the araucaria houses of the south wear them. No two were
        /// sawn or nailed alike: widths and depths vary, the tall ones are pieced and some were replaced.</summary>
        private void Boarding(Wall w, float from, float off, Color board, Color batten, float width, bool inward = false, bool battens = true)
        {
            var n = inward ? -w.Out : w.Out;
            var dir = inward ? -1f : 1f;
            var cuts = new SortedSet<float> { 0f, w.Length };
            if (w.Rise > 0f) cuts.Add(w.Length * 0.5f);
            foreach (var h in w.Holes)
            {
                cuts.Add(h.X0);
                cuts.Add(h.X1);
            }
            void Nail(float x, float y, float o)
            {
                if (inward) return;
                const float r = 0.0065f;
                o += 0.0015f;
                Quad(Near, w.At(x - r, y - r, o), w.At(x - r, y + r, o), w.At(x + r, y + r, o), w.At(x + r, y - r, o), n, Tint(Iron, Roll(0.6f, 1.1f)), Y);
            }
            var list = new List<float>(cuts);
            for (var i = 0; i + 1 < list.Count; i++)
            {
                var count = Mathf.Max(1, Mathf.RoundToInt((list[i + 1] - list[i]) / width));
                var shares = Shares(count, inward ? 0.12f : 0.22f);
                var next = list[i];
                for (var k = 0; k < count; k++)
                {
                    float x0 = next, x1 = next += shares[k] * (list[i + 1] - list[i]), mid = (x0 + x1) * 0.5f;
                    var holes = w.Holes.FindAll(h => h.X0 < mid && h.X1 > mid);
                    holes.Sort((p, q) => p.Y0.CompareTo(q.Y0));
                    var y = from;
                    void Piece(float y0, float a, float b)
                    {
                        var lift = off + dir * Roll(0f, inward ? 0.010f : 0.022f);
                        float g0 = Roll(0.003f, 0.008f), g1 = Roll(0.003f, 0.008f);
                        var tone = Tint(board, Roll(0.86f, 1.10f));
                        if (!inward && _rng.Next(17) == 0) tone = Color.Lerp(tone, Tint(board, 0.62f), 0.7f);
                        Slab(Near, w.At(x0 + g0, y0, lift), w.At(x1 - g1, y0, lift), w.At(x1 - g1, b, lift), w.At(x0 + g0, a, lift), n, 0.042f, 0.007f, tone, Y);
                        foreach (var t in new[] { y0 + 0.07f, Mathf.Min(a, b) - 0.07f })
                        {
                            Nail(x0 + 0.06f, t + Roll(-0.012f, 0.012f), lift);
                            Nail(x1 - 0.06f, t + Roll(-0.012f, 0.012f), lift);
                        }
                    }
                    void Board(float y0, float y1, bool top)
                    {
                        if (y1 - y0 < 0.03f) return;
                        float a = top ? w.Top(x0) - 0.02f : y1, b = top ? w.Top(x1) - 0.02f : y1;
                        var joint = y0 + (Mathf.Min(a, b) - y0) * Roll(0.34f, 0.66f);
                        if (Mathf.Min(a, b) - y0 > 2.3f)
                        {
                            Piece(y0, joint - 0.004f, joint - 0.004f);
                            Piece(joint + 0.004f, a, b);
                        }
                        else Piece(y0, a, b);
                        if (!battens || k == 0 && i == 0) return;
                        float half = Roll(0.030f, 0.037f), proud = off + (inward ? -0.030f : 0.054f), lean = Roll(-0.004f, 0.004f);
                        Slab(Near, w.At(x0 - half, y0, proud), w.At(x0 + half, y0, proud), w.At(x0 + half + lean, a, proud), w.At(x0 - half + lean, a, proud), n, 0.05f, 0.011f, Tint(batten, Roll(0.90f, 1.08f)), Y);
                        for (var t = y0 + 0.16f; t < a - 0.05f; t += Roll(0.52f, 0.68f)) Nail(x0 + lean * (t - y0) / Mathf.Max(0.1f, a - y0), t, proud);
                    }
                    foreach (var h in holes)
                    {
                        Board(y, h.Y0, false);
                        y = h.Y1;
                    }
                    Board(y, w.Top(mid), true);
                }
            }
        }

        private void HullQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n)
        {
            var k = HullPoints.Count;
            HullPoints.AddRange(new[] { p0, p1, p2, p3 });
            var facing = Vector3.Dot(Vector3.Cross(p2 - p0, p3 - p1), n) > 0f;
            void Tri(int a, int b, int c)
            {
                if (Vector3.Cross(HullPoints[k + b] - HullPoints[k + a], HullPoints[k + c] - HullPoints[k + a]).sqrMagnitude > 1e-8f) HullTriangles.AddRange(facing ? new[] { k + a, k + b, k + c } : new[] { k + a, k + c, k + b });
            }
            Tri(0, 1, 2);
            Tri(0, 2, 3);
        }

        /// <summary>Walls as the feet and the camera feel them: one skin around the doors, hearths and, where they really open, the windows.</summary>
        private void HullWall(Wall whole, bool windows)
        {
            var w = new Wall(whole.Out, 0f, whole.Length, whole.Height, whole.Rise, whole.Thick) { Foot = whole.Foot };
            w.Holes.AddRange(whole.Holes.FindAll(h => windows || h.Kind != HoleKind.Window));
            const float foot = -0.3f;
            var bands = w.Bands(foot, w.Height + w.Rise);
            for (var i = 0; i + 1 < bands.Count; i++)
            {
                float y0 = bands[i], y1 = bands[i + 1], c0 = w.Cut(y0), c1 = w.Cut(y1);
                foreach (var (p, q, left, right) in w.Free((y0 + y1) * 0.5f, c0))
                foreach (var o in new[] { 0f, -w.Thick })
                    HullQuad(w.At(p, y0, o), w.At(left ? Mathf.Min(c1, w.Length * 0.5f) : p, y1, o), w.At(right ? Mathf.Max(w.Length - c1, w.Length * 0.5f) : q, y1, o), w.At(q, y0, o), o < 0f ? -w.Out : w.Out);
            }
            foreach (var h in w.Holes)
            {
                float y0 = Mathf.Max(h.Y0, foot);
                HullQuad(w.At(h.X0, y0), w.At(h.X0, h.Y1), w.At(h.X0, h.Y1, -w.Thick), w.At(h.X0, y0, -w.Thick), w.Right);
                HullQuad(w.At(h.X1, y0), w.At(h.X1, h.Y1), w.At(h.X1, h.Y1, -w.Thick), w.At(h.X1, y0, -w.Thick), -w.Right);
                HullQuad(w.At(h.X0, h.Y1), w.At(h.X1, h.Y1), w.At(h.X1, h.Y1, -w.Thick), w.At(h.X0, h.Y1, -w.Thick), -Y);
                HullQuad(w.At(h.X0, y0), w.At(h.X1, y0), w.At(h.X1, y0, -w.Thick), w.At(h.X0, y0, -w.Thick), Y);
            }
            HullQuad(w.At(0f, foot), w.At(0f, w.Height), w.At(0f, w.Height, -w.Thick), w.At(0f, foot, -w.Thick), -w.Right);
            HullQuad(w.At(w.Length, foot), w.At(w.Length, w.Height), w.At(w.Length, w.Height, -w.Thick), w.At(w.Length, foot, -w.Thick), w.Right);
            var middle = w.Length * 0.5f;
            foreach (var (a, b) in new[] { (0f, middle), (middle, w.Length) }) HullQuad(w.At(a, w.Top(a)), w.At(b, w.Top(b)), w.At(b, w.Top(b), -w.Thick), w.At(a, w.Top(a), -w.Thick), Y);
        }

        /// <summary>Big dressed stones alternating up the four corners.</summary>
        private void Quoins(float width, float depth, float height, Color c)
        {
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
            {
                var y = 0f;
                for (var k = 0; y < height - 0.1f; k++)
                {
                    var h = Mathf.Min(Roll(0.30f, 0.38f), height - y);
                    var wide = k % 2 == 0;
                    float hx = (wide ? 0.34f : 0.21f) * Roll(0.92f, 1.08f), hz = (wide ? 0.21f : 0.34f) * Roll(0.92f, 1.08f);
                    Block(Near, V(sx * (width * 0.5f + 0.055f - hx), y + h * 0.5f, sz * (depth * 0.5f + 0.055f - hz)), V(hx, h * 0.5f - 0.008f, hz), Quaternion.identity, 0.03f, Tint(c, Roll(0.88f, 1.12f)), 0.010f);
                    y += h;
                }
            }
        }

        // ---------------------------------------------------------------- openings

        /// <summary>An arch of wedge stones over an opening, on both faces of the wall.</summary>
        private void Arch(Wall w, Hole h, Color c)
        {
            float half = (h.X1 - h.X0) * 0.5f, rise = half * 0.42f, radius = (half * half + rise * rise) / (2f * rise);
            var centre = new Vector2(h.Middle, h.Y1 - radius);
            var span = Mathf.Asin(half / radius);
            const int wedges = 9;
            for (var k = 0; k < wedges; k++)
            {
                Vector2 Ray(float t, float reach) { var a = Mathf.Lerp(-span * 1.22f, span * 1.22f, t); return centre + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * reach; }
                float t0 = k / (float)wedges + 0.006f, t1 = (k + 1) / (float)wedges - 0.006f;
                var outer = radius + rise + (k == wedges / 2 ? 0.40f : 0.31f + Roll(-0.02f, 0.03f));
                Vector2 a0 = Ray(t0, radius), a1 = Ray(t1, radius), b1 = Ray(t1, outer), b0 = Ray(t0, outer);
                var tone = Tint(c, Roll(0.86f, 1.12f));
                foreach (var side in new[] { 1f, -1f })
                {
                    var o = side > 0f ? 0.075f : -w.Thick - 0.05f;
                    Slab(Near, w.At(a0.x, a0.y, o), w.At(a1.x, a1.y, o), w.At(b1.x, b1.y, o), w.At(b0.x, b0.y, o), w.Out * side, w.Thick * 0.5f + 0.06f, 0.022f, tone, Y, 0.12f);
                }
            }
        }

        /// <summary>A sash on its hinges: which part of the moving meshes it is, and how it swings into the house.</summary>
        internal struct Sash
        {
            public Vector3 Hinge;
            public float Turn;
            public int First, End, Pane, PaneEnd;
        }

        /// <summary>A window that opens: two leaves in the thickness of a wall.</summary>
        internal sealed class Casement
        {
            public Vector3 Middle, Size, Out;
            public readonly Sash[] Leaves = new Sash[2];
            /// <summary>Furniture stands where the leaves would swing: this one stays shut.</summary>
            public bool Stuck;
        }

        /// <summary>The leaves of every window, closed, and the glass in them.</summary>
        internal readonly Builder Sashes = new Builder(), Panes = new Builder();
        internal readonly List<Casement> Casements = new List<Casement>();

        private void WindowIn(Wall w, Hole h, Color frame, Color shutter, Color sill, bool shutters, bool stoneSill)
        {
            var up = w.Out;
            var stone = w.Thick > 0.3f;
            float o = -Mathf.Min(0.16f, w.Thick * 0.5f), width = h.X1 - h.X0;
            void Bar(Builder b, float x0, float y0, float x1, float y1, float at, float thick, float deep, Color c) => Beam(b, w.At(x0, y0, at), w.At(x1, y1, at), thick, deep, c, up, 0.008f);
            // The fixed frame, with the rebate the leaves close against.
            foreach (var x in new[] { h.X0 + 0.035f, h.X1 - 0.035f }) Bar(Near, x, h.Y0, x, h.Y1, o, 0.08f, 0.15f, frame);
            foreach (var y in new[] { h.Y0 + 0.030f, h.Y1 - 0.035f }) Bar(Near, h.X0, y, h.X1, y, o, 0.08f, 0.16f, frame);
            foreach (var x in new[] { h.X0 + 0.082f, h.X1 - 0.082f }) Bar(Near, x, h.Y0 + 0.06f, x, h.Y1 - 0.06f, o + 0.028f, 0.022f, 0.03f, Tint(frame, 0.92f));

            // Two leaves that open into the room, each with its small panes.
            var plane = o - 0.030f;
            var casement = new Casement { Middle = w.At(h.Middle, (h.Y0 + h.Y1) * 0.5f, -w.Thick * 0.5f), Size = V(width, h.Y1 - h.Y0, w.Thick), Out = w.Out };
            for (var s = 0; s < 2; s++)
            {
                float hinge = s == 0 ? h.X0 + 0.078f : h.X1 - 0.078f, meet = h.Middle + (s == 0 ? -0.002f : 0.002f), y0 = h.Y0 + 0.073f, y1 = h.Y1 - 0.078f;
                float a = Mathf.Min(hinge, meet), b = Mathf.Max(hinge, meet);
                var leaf = new Sash { Hinge = w.At(hinge, 0f, plane - 0.018f), First = Sashes.Vertices.Count, Pane = Panes.Vertices.Count };
                var closed = w.Right * (meet - hinge);
                leaf.Turn = (Vector3.Dot(Quaternion.Euler(0f, 90f, 0f) * closed, w.Out) < 0f ? 1f : -1f) * (stone ? 86f : 97f);
                const float stile = 0.052f;
                foreach (var x in new[] { a + stile * 0.5f, b - stile * 0.5f }) Bar(Sashes, x, y0, x, y1, plane, stile, 0.042f, frame);
                foreach (var y in new[] { y0 + 0.032f, y1 - stile * 0.5f }) Bar(Sashes, a + 0.01f, y, b - 0.01f, y, plane, y < h.Middle ? 0.064f : stile, 0.040f, frame);
                int across = b - a > 0.44f ? 2 : 1, rows = Mathf.Max(2, Mathf.RoundToInt((y1 - y0) / 0.36f));
                float g0 = a + stile, g1 = b - stile, r0 = y0 + 0.064f, r1 = y1 - stile;
                for (var k = 1; k < across; k++) Bar(Sashes, Mathf.Lerp(g0, g1, k / (float)across), r0, Mathf.Lerp(g0, g1, k / (float)across), r1, plane, 0.022f, 0.032f, frame);
                for (var k = 1; k < rows; k++) Bar(Sashes, g0, Mathf.Lerp(r0, r1, k / (float)rows), g1, Mathf.Lerp(r0, r1, k / (float)rows), plane, 0.022f, 0.030f, frame);
                for (var i = 0; i < across; i++)
                for (var j = 0; j < rows; j++)
                {
                    float x0 = Mathf.Lerp(g0, g1, i / (float)across), x1 = Mathf.Lerp(g0, g1, (i + 1f) / across), t0 = Mathf.Lerp(r0, r1, j / (float)rows), t1 = Mathf.Lerp(r0, r1, (j + 1f) / rows);
                    // Hand-laid panes: each one catches the sky at its own angle.
                    var tilt = (w.Out + w.Right * Roll(-0.022f, 0.022f) + Y * Roll(-0.022f, 0.022f)).normalized;
                    var first = Panes.Vertices.Count;
                    Quad(Panes, w.At(x0, t0, plane), w.At(x0, t1, plane), w.At(x1, t1, plane), w.At(x1, t0, plane), w.Out, C(0f, 0f, Roll(0f, 1f), Pane), Y);
                    for (var v = first; v < Panes.Vertices.Count; v++)
                    {
                        Panes.Normals[v] = tilt;
                        Panes.Marks[v] = new Vector2(v - first < 2 ? 0f : 1f, v - first == 0 || v - first == 3 ? 0f : 1f);
                    }
                }
                if (s == 1) Bar(Sashes, h.Middle, y0 + 0.01f, h.Middle, y1 - 0.01f, plane + 0.024f, 0.034f, 0.012f, Tint(frame, 0.93f));
                // Hinges, and a bolt with its knob on the inner side of the first leaf.
                foreach (var y in new[] { y0 + 0.17f, y1 - 0.17f }) Bar(Sashes, hinge, y - 0.04f, hinge, y + 0.04f, plane - 0.022f, 0.018f, 0.018f, Iron);
                if (s == 0)
                {
                    float bolt = meet - 0.024f, grip = Mathf.Lerp(y0, y1, 0.44f);
                    Bar(Sashes, bolt, y0 + 0.05f, bolt, y1 - 0.05f, plane - 0.026f, 0.012f, 0.012f, Iron);
                    Bar(Sashes, bolt - 0.045f, grip, bolt + 0.012f, grip, plane - 0.040f, 0.016f, 0.020f, Iron);
                }
                leaf.End = Sashes.Vertices.Count;
                leaf.PaneEnd = Panes.Vertices.Count;
                casement.Leaves[s] = leaf;
            }
            Casements.Add(casement);

            if (!stone)
            {
                // Casing on both sides of the wall: jambs, a head with its drip moulding, a sill on two brackets.
                foreach (var s in new[] { 1f, -1f })
                {
                    var q = s > 0f ? 0.055f : -w.Thick - 0.02f;
                    var deep = s > 0f ? 0.07f : 0.04f;
                    foreach (var x in new[] { h.X0 - 0.05f, h.X1 + 0.05f }) Beam(Near, w.At(x, h.Y0 - 0.05f, q), w.At(x, h.Y1 + 0.02f, q), 0.11f, deep, frame, up, 0.012f);
                    Beam(Near, w.At(h.X0 - 0.13f, h.Y1 + 0.07f, q), w.At(h.X1 + 0.13f, h.Y1 + 0.07f, q), 0.13f, deep + 0.01f, frame, up, 0.012f);
                }
                Beam(Near, w.At(h.X0 - 0.20f, h.Y1 + 0.155f, 0.085f), w.At(h.X1 + 0.20f, h.Y1 + 0.155f, 0.085f), 0.045f, 0.15f, frame, up, 0.014f);
                Beam(Near, w.At(h.X0 - 0.165f, h.Y1 + 0.118f, 0.080f), w.At(h.X1 + 0.165f, h.Y1 + 0.118f, 0.080f), 0.034f, 0.10f, Tint(frame, 0.94f), up, 0.010f);
                foreach (var x in new[] { h.X0 - 0.04f, h.X1 + 0.04f }) Block(Near, w.At(x, h.Y0 - 0.135f, 0.075f), V(0.032f, 0.055f, 0.045f), Quaternion.LookRotation(w.Out, Y), 0.014f, frame);
                Beam(Near, w.At(h.X0 - 0.14f, h.Y0 - 0.050f, 0.055f), w.At(h.X1 + 0.14f, h.Y0 - 0.050f, 0.055f), 0.060f, 0.20f, sill, up, 0.018f);
            }
            else
            {
                // Dressed stones up the jambs, an oak lintel through the wall, a stone sill that throws the rain off.
                foreach (var s in new[] { -1f, 1f })
                {
                    var y = h.Y0 - 0.02f;
                    var x = s < 0f ? h.X0 : h.X1;
                    for (var k = 0; y < h.Y1 - 0.04f; k++)
                    {
                        float tall = Mathf.Min(Roll(0.21f, 0.30f), h.Y1 + 0.02f - y), wide = (k % 2 == 0 ? 0.27f : 0.17f) * Roll(0.9f, 1.1f), lift = Roll(0.068f, 0.082f);
                        Slab(Near, w.At(x - s * 0.012f, y + 0.005f, lift), w.At(x + s * wide, y + 0.005f, lift), w.At(x + s * wide, y + tall - 0.005f, lift), w.At(x - s * 0.012f, y + tall - 0.005f, lift), w.Out, 0.17f, 0.020f, Tint(sill, Roll(0.86f, 1.10f)), Y, 0.16f);
                        y += tall;
                    }
                }
                Beam(Near, w.At(h.X0 - 0.26f, h.Y1 + 0.10f, -w.Thick * 0.5f + 0.045f), w.At(h.X1 + 0.26f, h.Y1 + 0.10f, -w.Thick * 0.5f + 0.045f), 0.22f, w.Thick + 0.15f, Oak, up, 0.03f);
                Beam(Near, w.At(h.X0 - 0.16f, h.Y0 - 0.045f, -0.06f), w.At(h.X1 + 0.16f, h.Y0 - 0.045f, -0.06f), 0.11f, 0.40f, sill, up, 0.022f);
            }
            Beam(Near, w.At(h.X0 - 0.06f, h.Y0 - 0.02f, -w.Thick - 0.02f), w.At(h.X1 + 0.06f, h.Y0 - 0.02f, -w.Thick - 0.02f), 0.05f, 0.14f, Oak, up, 0.012f);
            if (!shutters) return;
            for (var s = -1; s <= 1; s += 2)
            {
                float leaf = width * 0.5f, x0 = s < 0 ? h.X0 - leaf - 0.10f : h.X1 + 0.10f, y0 = h.Y0 - 0.02f, y1 = h.Y1 + 0.02f, lift = stone ? 0.125f : 0.130f;
                var hinge = s < 0 ? x0 + leaf : x0;
                if (stone)
                {
                    for (var k = 0; k < 3; k++)
                    {
                        float a = x0 + leaf * k / 3f + 0.004f, b = x0 + leaf * (k + 1) / 3f - 0.004f;
                        Slab(Near, w.At(a, y0, lift), w.At(b, y0, lift), w.At(b, y1, lift), w.At(a, y1, lift), w.Out, 0.035f, 0.007f, Tint(shutter, Roll(0.90f, 1.08f)), Y);
                    }
                    foreach (var y in new[] { y0 + 0.16f, y1 - 0.16f }) Beam(Near, w.At(x0 + 0.015f, y, lift + 0.014f), w.At(x0 + leaf - 0.015f, y, lift + 0.014f), 0.095f, 0.032f, Tint(shutter, 0.86f), up, 0.009f);
                    Beam(Near, w.At(s < 0 ? x0 + 0.04f : x0 + leaf - 0.04f, y0 + 0.22f, lift + 0.012f), w.At(hinge + s * 0.05f, y1 - 0.22f, lift + 0.012f), 0.075f, 0.026f, Tint(shutter, 0.90f), up, 0.008f);
                }
                else
                {
                    // Louvres: tilted slats in a frame, with the dark behind them.
                    Quad(Near, w.At(x0 + 0.03f, y0 + 0.03f, lift - 0.020f), w.At(x0 + 0.03f, y1 - 0.03f, lift - 0.020f), w.At(x0 + leaf - 0.03f, y1 - 0.03f, lift - 0.020f), w.At(x0 + leaf - 0.03f, y0 + 0.03f, lift - 0.020f), w.Out, Tint(shutter, 0.28f), Y);
                    foreach (var x in new[] { x0 + 0.030f, x0 + leaf - 0.030f }) Beam(Near, w.At(x, y0, lift), w.At(x, y1, lift), 0.058f, 0.040f, shutter, up, 0.009f);
                    var rails = new[] { y0 + 0.035f, (y0 + y1) * 0.5f, y1 - 0.035f };
                    foreach (var y in rails) Beam(Near, w.At(x0 + 0.05f, y, lift), w.At(x0 + leaf - 0.05f, y, lift), 0.070f, 0.036f, shutter, up, 0.008f);
                    var slope = (w.Out * 0.78f + Y * 0.62f).normalized;
                    for (var r = 0; r < 2; r++)
                    {
                        float from = rails[r] + 0.035f, to = rails[r + 1] - 0.035f;
                        var slats = Mathf.Max(3, Mathf.RoundToInt((to - from) / 0.052f));
                        for (var k = 0; k < slats; k++)
                        {
                            float b0 = Mathf.Lerp(from, to, k / (float)slats), b1 = Mathf.Lerp(from, to, (k + 1.12f) / slats);
                            Quad(Near, w.At(x0 + 0.055f, b0, lift + 0.013f), w.At(x0 + 0.055f, b1, lift - 0.017f), w.At(x0 + leaf - 0.055f, b1, lift - 0.017f), w.At(x0 + leaf - 0.055f, b0, lift + 0.013f), slope, Tint(shutter, Roll(0.93f, 1.05f)), w.Right, Roll(0f, 9f));
                            Quad(Near, w.At(x0 + 0.055f, b0, lift + 0.013f), w.At(x0 + leaf - 0.055f, b0, lift + 0.013f), w.At(x0 + leaf - 0.055f, b0 - 0.006f, lift + 0.009f), w.At(x0 + 0.055f, b0 - 0.006f, lift + 0.009f), (w.Out - Y * 0.5f).normalized, Tint(shutter, 0.66f), w.Right);
                        }
                    }
                }
                foreach (var y in new[] { y0 + 0.16f, y1 - 0.16f })
                {
                    var face = lift + (stone ? 0.034f : 0.026f);
                    Slab(Near, w.At(hinge - s * 0.02f, y - 0.014f, face), w.At(hinge + s * leaf * 0.55f, y - 0.009f, face), w.At(hinge + s * leaf * 0.55f, y + 0.009f, face), w.At(hinge - s * 0.02f, y + 0.014f, face), w.Out, 0.02f, 0.003f, Iron, w.Right);
                    // The pin it hangs from, driven into the wall.
                    Beam(Near, w.At(hinge - s * 0.03f, y - 0.045f, lift), w.At(hinge - s * 0.03f, y + 0.045f, lift), 0.026f, 0.026f, Iron, up, 0.006f);
                    Beam(Near, w.At(hinge - s * 0.03f, y - 0.03f, lift), w.At(hinge - s * 0.03f, y - 0.03f, 0f), 0.02f, 0.02f, Iron, Y, 0.004f);
                }
            }
        }

        /// <summary>The pane, seen from both sides; the red of the colour tells the shader which one.</summary>
        private void Glass(Builder b, Wall w, Hole h, float o)
        {
            Quad(b, w.At(h.X0, h.Y0, o + 0.006f), w.At(h.X0, h.Y1, o + 0.006f), w.At(h.X1, h.Y1, o + 0.006f), w.At(h.X1, h.Y0, o + 0.006f), w.Out, C(0f, 0f, 0f, Pane), Y);
            Quad(b, w.At(h.X0, h.Y0, o - 0.006f), w.At(h.X0, h.Y1, o - 0.006f), w.At(h.X1, h.Y1, o - 0.006f), w.At(h.X1, h.Y0, o - 0.006f), -w.Out, C(1f, 1f, 1f, Pane), Y);
        }

        private void DoorFrame(Wall w, Hole h, Color frame)
        {
            var o = -Mathf.Min(0.12f, w.Thick * 0.5f);
            foreach (var x in new[] { h.X0 + 0.05f, h.X1 - 0.05f }) Beam(Near, w.At(x, h.Y0 - 0.03f, o), w.At(x, h.Y1, o), 0.12f, 0.20f, frame, w.Out, 0.016f);
            Beam(Near, w.At(h.X0 - 0.02f, h.Y1 - 0.05f, o), w.At(h.X1 + 0.02f, h.Y1 - 0.05f, o), 0.14f, 0.21f, frame, w.Out, 0.016f);
        }

        // ---------------------------------------------------------------- roofs

        internal enum Tiles { Colonial, Scales, Shingles }

        /// <summary>Lays tiles over a slope. top: one end of its upper edge; along, down: unit directions of the slope.</summary>
        private void Cover(Vector3 top, Vector3 along, Vector3 down, float width, float length, Tiles kind, Color c, bool soffit = true)
        {
            var n = Vector3.Cross(along, down).normalized;
            if (n.y < 0f) n = -n;
            Vector3 At(float x, float s, float lift) => top + along * x + down * s + n * lift;
            if (soffit)
            {
                var boards = Mathf.Max(1, Mathf.RoundToInt(length / 0.27f));
                for (var k = 0; k < boards; k++)
                {
                    float a = k * length / boards, b = (k + 1) * length / boards;
                    Quad(Near, At(0f, a, -0.085f), At(width, a, -0.085f), At(width, b, -0.085f), At(0f, b, -0.085f), -n, Tint(Pine, Roll(0.66f, 0.86f)), along, Roll(0f, 9f));
                }
                Quad(Far, At(0f, 0f, -0.085f), At(width, 0f, -0.085f), At(width, length, -0.085f), At(0f, length, -0.085f), -n, Tint(Pine, 0.74f), along);
                // Board edges close the sandwich at the eaves and the gables.
                Quad(Near, At(0f, length, -0.085f), At(width, length, -0.085f), At(width, length, 0.01f), At(0f, length, 0.01f), down, Tint(Oak, 0.9f), along);
                foreach (var x in new[] { 0f, width }) Quad(Near, At(x, 0f, -0.085f), At(x, length, -0.085f), At(x, length, 0.01f), At(x, 0f, 0.01f), x > 0f ? along : -along, Tint(Oak, 0.9f), down);
            }

            // Far away: courses with a shaded lower edge.
            var courses = Mathf.Max(2, Mathf.RoundToInt(length / 0.55f));
            var patches = Mathf.Max(2, Mathf.RoundToInt(width / 1.6f));
            for (var r = 0; r < courses; r++)
            for (var p = 0; p < patches; p++)
            {
                float s0 = r * length / courses, s1 = (r + 1) * length / courses, x0 = p * width / patches, x1 = (p + 1) * width / patches;
                var tilt = (n + down * 0.10f).normalized;
                Quad(Far, At(x0, s0, 0.03f), At(x1, s0, 0.03f), At(x1, s1, 0.09f), At(x0, s1, 0.09f), tilt, Tint(c, Roll(0.83f, 0.99f) * (kind == Tiles.Colonial ? 0.90f : 0.96f)), along);
            }

            if (kind == Tiles.Colonial)
            {
                var columns = Mathf.RoundToInt(width / 0.262f);
                var rows = Mathf.RoundToInt(length / 0.37f);
                float pitch = width / columns, step = length / rows;
                for (var k = 0; k <= columns; k++)
                {
                    // The channels between the barrels carry the water, in their own shade.
                    var x = k * pitch;
                    var dark = Tint(c, 0.52f);
                    var first = Near.Vertices.Count;
                    for (var e = 0; e < 2; e++)
                    for (var q = -1; q <= 1; q++)
                        Near.Add(At(Mathf.Clamp(x + q * pitch * 0.5f, 0f, width), e * (length + 0.02f), q == 0 ? 0.004f : 0.045f), (n - along * (q * 0.5f)).normalized, dark, default, new Vector2(x + q * pitch * 0.5f, e * length));
                    var under = At(x, length * 0.5f, -1f);
                    for (var q = 0; q < 2; q++)
                    {
                        Near.Tri(first + q, first + q + 1, first + q + 4, under);
                        Near.Tri(first + q, first + q + 4, first + q + 3, under);
                    }
                }
                for (var k = 0; k < columns; k++)
                for (var r = 0; r < rows; r++)
                {
                    float x = (k + 0.5f) * pitch + Roll(-0.010f, 0.010f), s0 = r * step - 0.03f, s1 = (r + 1) * step + 0.035f + Roll(-0.012f, 0.012f), skew = Roll(-0.009f, 0.009f);
                    var tone = Baked(c);
                    var drift = new Vector2(Roll(0f, 20f), Roll(0f, 20f));
                    var first = Near.Vertices.Count;
                    for (var e = 0; e < 2; e++)
                    for (var q = 0; q < 6; q++)
                    {
                        float a = Mathf.PI * q / 5f, rad = e == 0 ? 0.093f : 0.113f;
                        var dir = along * -Mathf.Cos(a) + n * Mathf.Sin(a);
                        Near.Add(At(x + (e == 0 ? -skew : skew), e == 0 ? s0 : s1, e == 0 ? 0.004f : 0.026f) + dir * rad, dir, tone, default, drift + new Vector2(a * rad, e * (step + 0.065f)));
                    }
                    var core = At(x, (s0 + s1) * 0.5f, 0f);
                    for (var q = 0; q < 5; q++)
                    {
                        Near.Tri(first + q, first + q + 1, first + q + 7, core);
                        Near.Tri(first + q, first + q + 7, first + q + 6, core);
                    }
                }
                return;
            }

            var broad = kind == Tiles.Scales ? 0.255f : 0.21f;
            var show = kind == Tiles.Scales ? 0.25f : 0.29f;
            var cols = Mathf.RoundToInt(width / broad);
            var lines = Mathf.RoundToInt(length / show);
            broad = width / cols;
            show = length / lines;
            Quad(Near, At(0f, 0f, 0.002f), At(width, 0f, 0.002f), At(width, length, 0.002f), At(0f, length, 0.002f), n, Tint(c, 0.5f), along);
            for (var r = 0; r < lines; r++)
            for (var k = -(r % 2); k < cols; k++)
            {
                float x0 = (k + r % 2 * 0.5f) * broad + 0.004f, x1 = x0 + broad - 0.008f, s0 = r * show - 0.05f, s1 = (r + 1) * show + (kind == Tiles.Scales ? 0.03f : Roll(-0.01f, 0.05f));
                x0 = Mathf.Max(0f, x0);
                x1 = Mathf.Min(width, x1);
                if (x1 - x0 < 0.05f) continue;
                float mid = (x0 + x1) * 0.5f, half = (x1 - x0) * 0.5f, low = Roll(0.040f, 0.052f);
                var tone = Baked(c);
                var tilt = (n + down * 0.13f + along * Roll(-0.05f, 0.05f)).normalized;
                var rim = kind == Tiles.Scales
                    ? new[] { new Vector2(x0, s0), new Vector2(x1, s0), new Vector2(x1, s1 - 0.075f), new Vector2(mid + half * 0.52f, s1), new Vector2(mid - half * 0.52f, s1), new Vector2(x0, s1 - 0.075f) }
                    : new[] { new Vector2(x0, s0), new Vector2(x1, s0), new Vector2(x1, s1), new Vector2(x0, s1) };
                var first = Near.Vertices.Count;
                var core = At(mid, (s0 + s1) * 0.5f, -0.2f);
                var drift = new Vector2(Roll(0f, 20f), Roll(0f, 20f));
                foreach (var p in rim) Near.Add(At(p.x, p.y, p.y < s0 + 0.01f ? 0.006f : low), tilt, tone, default, p + drift);
                for (var q = 2; q < rim.Length; q++) Near.Tri(first, first + q - 1, first + q, core);
                for (var q = 2; q + 1 < rim.Length; q++)
                {
                    Vector2 p = rim[q], t = rim[q + 1];
                    var edge = (down * (p.x - t.x) + along * (t.y - p.y) * 0.8f).normalized;
                    var e = Near.Vertices.Count;
                    var deep = Tint(tone, 0.72f);
                    Near.Add(At(p.x, p.y, low), edge, deep, default, p + drift);
                    Near.Add(At(t.x, t.y, low), edge, deep, default, t + drift);
                    Near.Add(At(t.x, t.y, low - 0.026f), edge, deep, default, t + drift + Vector2.up * 0.026f);
                    Near.Add(At(p.x, p.y, low - 0.026f), edge, deep, default, p + drift + Vector2.up * 0.026f);
                    Near.Tri(e, e + 1, e + 2, core);
                    Near.Tri(e, e + 2, e + 3, core);
                }
            }
        }

        /// <summary>No two tiles left the kiln alike; a few are nearly black, a few were replaced last year.</summary>
        private Color Baked(Color c)
        {
            var hue = (float)_rng.NextDouble();
            var tone = Tint(c, Roll(0.80f, 1.14f));
            if (hue < 0.09f) return Tint(c, 0.62f);
            if (hue > 0.93f) return Color.Lerp(tone, new Color(tone.r * 1.25f, tone.g * 1.3f, tone.b * 1.3f, c.a), 0.8f);
            return tone;
        }

        /// <summary>The ridge: a line of big barrel tiles bedded in lime.</summary>
        private void Ridge(Vector3 from, Vector3 to, Color c, float radius = 0.14f)
        {
            var axis = (to - from).normalized;
            var side = Vector3.Cross(Y, axis);
            var length = (to - from).magnitude;
            var count = Mathf.RoundToInt(length / 0.40f);
            for (var pass = 0; pass < 2; pass++)
            {
                var b = pass == 0 ? Near : Far;
                var pieces = pass == 0 ? count : 1;
                for (var k = 0; k < pieces; k++)
                {
                    float s0 = k * length / pieces - 0.02f, s1 = (k + 1) * length / pieces + 0.03f;
                    var tone = pass == 0 ? Baked(c) : Tint(c, 0.95f);
                    var drift = Roll(0f, 20f);
                    var first = b.Vertices.Count;
                    for (var e = 0; e < 2; e++)
                    for (var q = 0; q < 7; q++)
                    {
                        var a = Mathf.PI * (q / 6f * 1.16f - 0.08f);
                        var dir = side * -Mathf.Cos(a) + Y * Mathf.Sin(a);
                        b.Add(from + axis * (e == 0 ? s0 : s1) + dir * (radius * (e == 0 ? 0.90f : 1.06f)), dir, tone, default, new Vector2(a * radius + drift, (e == 0 ? s0 : s1) + drift));
                    }
                    var core = from + axis * ((s0 + s1) * 0.5f);
                    for (var q = 0; q < 6; q++)
                    {
                        b.Tri(first + q, first + q + 1, first + q + 8, core);
                        b.Tri(first + q, first + q + 8, first + q + 7, core);
                    }
                }
            }
        }

        /// <summary>Lambrequins: the sawn lace that hangs from the eaves of the houses of Paraná.</summary>
        private void Lace(Vector3 from, Vector3 to, Vector3 n, Color c, float unit = 0.27f)
        {
            var axis = to - from;
            var count = Mathf.Max(1, Mathf.RoundToInt(axis.magnitude / unit));
            axis /= count;
            var shape = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.105f), new Vector2(0.88f, 0.125f), new Vector2(0.84f, 0.185f), new Vector2(0.68f, 0.20f), new Vector2(0.61f, 0.255f),
                new Vector2(0.5f, 0.30f), new Vector2(0.39f, 0.255f), new Vector2(0.32f, 0.20f), new Vector2(0.16f, 0.185f), new Vector2(0.12f, 0.125f), new Vector2(0f, 0.105f)
            };
            for (var k = 0; k < count; k++)
            for (var s = -1; s <= 1; s += 2)
            {
                var foot = from + axis * k + n * (s * 0.011f);
                var first = Near.Vertices.Count;
                var tone = Tint(c, s > 0 ? 1f : 0.82f);
                var drift = new Vector2(Roll(0f, 20f), Roll(0f, 20f));
                Near.Add(foot + axis * 0.5f - Y * 0.08f, n * s, tone, default, drift + new Vector2(0.5f * unit, 0.08f));
                foreach (var p in shape) Near.Add(foot + axis * p.x - Y * p.y, n * s, tone, default, drift + new Vector2(p.x * unit, p.y));
                for (var q = 1; q <= shape.Length; q++) Near.Tri(first, first + q, first + q % shape.Length + 1, foot + axis * 0.5f - n * s);
            }
            Quad(Far, from, to, to - Y * 0.17f, from - Y * 0.17f, n, Tint(c, 0.95f), Y);
        }

        // ---------------------------------------------------------------- inside

        /// <summary>A floor of long boards, seen from above and (over an open room) from below.</summary>
        private void Boards(float x0, float x1, float z0, float z1, float y, Color c, bool under, bool alongX = true)
        {
            var span = alongX ? z1 - z0 : x1 - x0;
            var count = Mathf.Max(1, Mathf.RoundToInt(span / 0.24f));
            for (var k = 0; k < count; k++)
            {
                float a = (alongX ? z0 : x0) + span * k / count, b = (alongX ? z0 : x0) + span * (k + 1) / count - 0.007f, from = alongX ? x0 : z0, to = alongX ? x1 : z1;
                var cut = from + (to - from) * Roll(0.25f, 0.75f);
                foreach (var (s, e) in new[] { (from, cut - 0.004f), (cut + 0.004f, to) })
                {
                    var tone = Tint(c, Roll(0.82f, 1.10f));
                    Vector3 P(float along, float across, float h) => alongX ? V(along, h, across) : V(across, h, along);
                    Quad(Near, P(s, a, y), P(s, b, y), P(e, b, y), P(e, a, y), Y, tone, alongX ? Vector3.right : Vector3.forward, Roll(0f, 9f));
                    if (under) Quad(Near, P(s, a, y - 0.05f), P(s, b + 0.007f, y - 0.05f), P(e, b + 0.007f, y - 0.05f), P(e, a, y - 0.05f), -Y, Tint(tone, 0.8f), alongX ? Vector3.right : Vector3.forward, Roll(0f, 9f));
                }
            }
            // The dark between the boards.
            // On the ground it runs on under the walls, so no daylight comes in along their foot.
            float past = under ? 0f : 0.09f;
            Quad(Near, V(x0 - past, y - 0.012f, z0 - past), V(x0 - past, y - 0.012f, z1 + past), V(x1 + past, y - 0.012f, z1 + past), V(x1 + past, y - 0.012f, z0 - past), Y, Tint(Dark, 0.4f), Vector3.right);
        }

        /// <summary>Stairs along x, from the lower landing at x0 to the upper one at x1, with a rail on the open side.</summary>
        private void Stairs(float x0, float x1, float z, float width, float y0, float y1, float rail, Color c)
        {
            var steps = Mathf.RoundToInt((y1 - y0) / 0.21f);
            var dir = Mathf.Sign(x1 - x0);
            Vector3 low = V(x0, y0, z), high = V(x1, y1, z);
            for (var k = 1; k <= steps; k++)
            {
                float t = (k - 0.5f) / steps;
                Block(Near, V(Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, (float)k / steps) - 0.03f, z), V(Mathf.Abs(x1 - x0) / steps * 0.5f + 0.025f, 0.028f, width * 0.5f), Quaternion.identity, 0.010f, c);
            }
            for (var s = -1; s <= 1; s += 2) Beam(Near, low + V(dir * 0.05f, 0.02f, s * width * 0.5f), high + V(-dir * 0.02f, -0.12f, s * width * 0.5f), 0.055f, 0.26f, Tint(c, 0.8f), Y);
            var posts = 4;
            for (var k = 0; k <= posts; k++)
            {
                var p = Vector3.Lerp(low, high, k / (float)posts) + Vector3.forward * (rail * width * 0.5f);
                Beam(Near, p, p + Y * (k == 0 ? 1.05f : 0.92f), k == 0 || k == posts ? 0.085f : 0.045f, k == 0 || k == posts ? 0.085f : 0.045f, Tint(c, 0.85f), Vector3.forward);
            }
            Beam(Near, low + V(0f, 0.95f, rail * width * 0.5f), high + V(0f, 0.95f, rail * width * 0.5f), 0.075f, 0.06f, c, Y);
            var axis = high - low;
            var turn = Quaternion.LookRotation(axis, Y);
            Hull((low + high) * 0.5f - turn * Y * 0.10f, V(width * 0.5f, 0.10f, axis.magnitude * 0.5f + 0.04f), turn);
            Hull((low + high) * 0.5f + V(0f, 0.55f, rail * (width * 0.5f + 0.03f)), V(0.03f, 0.45f, axis.magnitude * 0.5f), turn);
        }

        /// <summary>A rail with turned balusters between two points of a floor.</summary>
        private void Rail(Vector3 a, Vector3 b, Color c, float height = 0.95f, bool cross = false)
        {
            var axis = b - a;
            var side = Vector3.Cross(Y, axis.normalized);
            Beam(Near, a + Y * height, b + Y * height, 0.085f, 0.06f, c, Y);
            Beam(Near, a + Y * 0.12f, b + Y * 0.12f, 0.06f, 0.05f, c, Y);
            Beam(Far, a + Y * height, b + Y * height, 0.085f, 0.07f, c, Y, 0f);
            var count = Mathf.Max(2, Mathf.RoundToInt(axis.magnitude / (cross ? 0.95f : 0.16f)));
            for (var k = 0; k < count; k++)
            {
                if (cross)
                {
                    Vector3 p = a + axis * k / count, q = a + axis * (k + 1) / count;
                    Beam(Near, p + Y * 0.14f, q + Y * (height - 0.03f), 0.04f, 0.055f, c, side);
                    Beam(Near, q + Y * 0.14f, p + Y * (height - 0.03f), 0.035f, 0.055f, c, side);
                    if (k > 0) Beam(Near, p + Y * 0.12f, p + Y * height, 0.05f, 0.05f, c, side);
                    continue;
                }
                var at = a + axis * ((k + 0.5f) / count);
                Beam(Near, at + Y * 0.12f, at + Y * height, 0.036f, 0.036f, c, side, 0.008f);
            }
            Hull((a + b) * 0.5f + Y * (height * 0.5f), V(0.04f, height * 0.5f, axis.magnitude * 0.5f), Quaternion.LookRotation(axis, Y));
        }
    }
}
