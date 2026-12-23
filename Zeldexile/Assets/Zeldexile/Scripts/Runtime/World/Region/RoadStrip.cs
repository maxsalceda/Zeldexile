using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The mesh of one road while it is being made. Plain data, so every road is worked out on its own thread:
    /// PathRibbonBuilder lays the rows, Drape seats them on the creases of the terrain, Settle raises the relief once
    /// all the roads are known, and Pieces cuts the result into stretches.
    /// </summary>
    internal sealed class RoadStrip
    {
        /// <summary>Metres of road in one mesh: each stretch takes the light of its own lamps, and only what is seen is drawn.</summary>
        internal const float Stretch = 43.2f;

        internal readonly string Name;
        internal readonly List<Vector3> Vertices = new List<Vector3>();
        internal readonly List<Vector3> Normals = new List<Vector3>();
        internal readonly List<Color> Colors = new List<Color>();
        /// <summary>Across (its ragged edge at 1), along (m), distance to the camp, how much wheels wear it.</summary>
        internal readonly List<Vector4> Marks = new List<Vector4>();
        /// <summary>Of this road alone: height (m), wheel bed, turf, and how much of any relief fits here (0 at a bridge).</summary>
        internal readonly List<Vector4> Relief = new List<Vector4>();
        internal readonly List<int> Faces = new List<int>();
        /// <summary>The stretch each face belongs to.</summary>
        internal readonly List<int> Part = new List<int>();
        /// <summary>For the shader: which way the relief leans (x, z), wheel bed, turf.</summary>
        internal Vector4[] Lean = System.Array.Empty<Vector4>();
        /// <summary>How many vertices and corners of faces are earth. What comes after them are loose stones.</summary>
        internal int Soil, SoilFaces;

        internal RoadStrip(string name) => Name = name;

        internal void Add(int a, int b, int c, int part)
        {
            Faces.Add(a);
            Faces.Add(b);
            Faces.Add(c);
            Part.Add(part);
        }

        /// <summary>
        /// Cuts every face that bridges a crease of the terrain (cell borders and diagonals) along that crease and
        /// drops the new corners onto it, keeping each corner's own height over the ground. Without this the strip
        /// needs centimetres of clearance to stay out of the ground, and the feet on it sink by as much. Flat stretches
        /// are cut too: a face left whole beside a cut one would open a hairline between them.
        /// </summary>
        internal void Drape(HeightField field)
        {
            var cell = field.Cell;
            var faces = Faces.ToArray();
            var parts = Part.ToArray();
            var part = 0;
            var made = new Dictionary<(int, int), int>();
            var spare = new Stack<List<int>>();
            Faces.Clear();
            Part.Clear();
            for (var k = 0; k < faces.Length; k += 3)
            {
                part = parts[k / 3];
                var whole = Take();
                whole.Add(faces[k]);
                whole.Add(faces[k + 1]);
                whole.Add(faces[k + 2]);
                Cut(whole);
            }

            Soil = Vertices.Count;
            SoilFaces = Faces.Count;

            List<int> Take() => spare.Count > 0 ? spare.Pop() : new List<int>(8);

            float Over(int i) => Vertices[i].y - field.Bare(Vertices[i].x, Vertices[i].z);

            void Cut(List<int> shape)
            {
                Vector2 low = Vector2.one * float.MaxValue, high = Vector2.one * float.MinValue, middle = Vector2.zero;
                foreach (var i in shape)
                {
                    var p = new Vector2(Vertices[i].x, Vertices[i].z) / cell;
                    low = Vector2.Min(low, p);
                    high = Vector2.Max(high, p);
                    middle += p / shape.Count;
                }

                var column = Mathf.Floor(low.x + 1e-3f) + 1f;
                var row = Mathf.Floor(low.y + 1e-3f) + 1f;
                if (column < high.x - 1e-3f) Split(shape, 1f, 0f, column, true);
                else if (row < high.y - 1e-3f) Split(shape, 0f, 1f, row, true);
                else
                {
                    int i = Mathf.FloorToInt(middle.x), j = Mathf.FloorToInt(middle.y);
                    if (field.MainDiagonal(i, j)) Split(shape, 1f, -1f, i - j, false);
                    else Split(shape, 1f, 1f, i + j + 1, false);
                }
            }

            // The line is x * across + z * along = at, in cells.
            void Split(List<int> shape, float across, float along, float at, bool again)
            {
                float Side(int i) => (Vertices[i].x * across + Vertices[i].z * along) / cell - at;
                List<int> under = Take(), beyond = Take();
                for (var n = 0; n < shape.Count; n++)
                {
                    int a = shape[n], b = shape[(n + 1) % shape.Count];
                    float da = Side(a), db = Side(b);
                    if (da <= 1e-3f) under.Add(a);
                    if (da >= -1e-3f) beyond.Add(a);
                    if (da < -1e-3f && db > 1e-3f || da > 1e-3f && db < -1e-3f)
                    {
                        var corner = Corner(a, b, da / (da - db));
                        under.Add(corner);
                        beyond.Add(corner);
                    }
                }

                shape.Clear();
                spare.Push(shape);
                Rest(under, again);
                Rest(beyond, again);
            }

            void Rest(List<int> shape, bool again)
            {
                if (shape.Count < 3)
                {
                    shape.Clear();
                    spare.Push(shape);
                }
                else if (again) Cut(shape);
                else Emit(shape);
            }

            int Corner(int a, int b, float t)
            {
                // The two faces along an edge ask for the same corner from opposite ends.
                if (a > b) (a, b, t) = (b, a, 1f - t);
                var p = Vector3.Lerp(Vertices[a], Vertices[b], t);
                var mark = Vector4.Lerp(Marks[a], Marks[b], t);
                var key = (Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.z * 1000f));
                if (made.TryGetValue(key, out var known) && (Marks[known] - mark).sqrMagnitude < 1e-3f) return known;
                p.y = field.Bare(p.x, p.z) + Mathf.Lerp(Over(a), Over(b), t);
                Vertices.Add(p);
                Normals.Add(Vector3.Lerp(Normals[a], Normals[b], t).normalized);
                Colors.Add(Color.Lerp(Colors[a], Colors[b], t));
                Marks.Add(mark);
                Relief.Add(Vector4.Lerp(Relief[a], Relief[b], t));
                return made[key] = Vertices.Count - 1;
            }

            void Emit(List<int> shape)
            {
                for (var n = 2; n < shape.Count; n++) Add(shape[0], shape[n - 1], shape[n], part);
                shape.Clear();
                spare.Push(shape);
            }
        }

        /// <summary>
        /// Raises the relief. Where another road shares the place, carts turn in every direction: beds and crown give way to
        /// the tangle they leave, worked out from the place alone, so the strips that overlap there agree.
        /// </summary>
        internal void Settle(RoadMap map, RoadTangle tangle, int seed)
        {
            var count = Vertices.Count;
            Lean = new Vector4[count];
            var rise = new float[count];
            for (var i = 0; i < count; i++)
            {
                var p = Vertices[i];
                var own = Relief[i];
                var mark = Marks[i];
                var apart = map.At(p.x, p.z, out var meet);
                var height = own.x;
                if (meet > 0f)
                {
                    tangle.At(p.x, p.z, seed, out var floor, out var bed, out var turf, out var traffic);
                    floor *= own.w * (1f - RegionMath.SmoothStep(0.80f, 1.45f, apart)) * (1f - RegionMath.SmoothStep(0.95f, 1.50f, Mathf.Abs(mark.x)));
                    height = Mathf.Lerp(height, floor, meet);
                    own.y = Mathf.Lerp(own.y, bed * Mathf.Lerp(0.45f, 1f, own.w), meet);
                    own.z = Mathf.Lerp(own.z, turf * own.w, meet);
                    mark.w = Mathf.Lerp(mark.w, traffic, meet);
                    Marks[i] = mark;
                }

                rise[i] = height;
                p.y += height;
                Vertices[i] = p;
                Lean[i] = new Vector4(0f, 0f, own.y, own.z);
            }

            // The slope of the relief alone. The slope of the hill stays in the normals, as smooth as the meadow beside it.
            var facing = new Vector3[count];
            for (var k = 0; k < SoilFaces; k += 3)
            {
                int a = Faces[k], b = Faces[k + 1], c = Faces[k + 2];
                Vector3 At(int i) => new Vector3(Vertices[i].x, rise[i], Vertices[i].z);
                var n = Vector3.Cross(At(b) - At(a), At(c) - At(a));
                facing[a] += n;
                facing[b] += n;
                facing[c] += n;
            }

            for (var i = 0; i < count; i++)
            {
                var n = facing[i];
                if (n.y < 1e-9f) continue;
                var lean = Lean[i];
                lean.x = Mathf.Clamp(n.x / n.y, -1f, 1f);
                lean.y = Mathf.Clamp(n.z / n.y, -1f, 1f);
                Lean[i] = lean;
            }
        }

        /// <summary>Takes away the faces that a tangle covers with its own, finer ones.</summary>
        internal void Yield(RoadTangle tangle)
        {
            var hidden = new Dictionary<int, bool>();
            var kept = 0;
            for (var k = 0; k < SoilFaces; k += 3)
            {
                if (Hidden(Faces[k]) && Hidden(Faces[k + 1]) && Hidden(Faces[k + 2])) continue;
                for (var n = 0; n < 3; n++) Faces[kept + n] = Faces[k + n];
                Part[kept / 3] = Part[k / 3];
                kept += 3;
            }

            Faces.RemoveRange(kept, SoilFaces - kept);
            Part.RemoveRange(kept / 3, (SoilFaces - kept) / 3);
            SoilFaces = kept;

            bool Hidden(int i)
            {
                if (!hidden.TryGetValue(i, out var under)) hidden.Add(i, under = tangle.Covers(Vertices[i].x, Vertices[i].z));
                return under;
            }
        }

        internal sealed class Piece
        {
            internal int Part;
            internal readonly List<Vector3> Vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Color> _colors = new List<Color>();
            private readonly List<Vector4> _marks = new List<Vector4>();
            private readonly List<Vector4> _lean = new List<Vector4>();
            internal readonly List<int> Faces = new List<int>();

            internal void Copy(RoadStrip from, int i, bool bare)
            {
                Vertices.Add(from.Vertices[i]);
                if (bare) return;
                _normals.Add(from.Normals[i]);
                _colors.Add(from.Colors[i]);
                _marks.Add(from.Marks[i]);
                _lean.Add(i < from.Lean.Length ? from.Lean[i] : Vector4.zero);
            }

            internal Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(Vertices);
                if (_normals.Count > 0)
                {
                    mesh.SetNormals(_normals);
                    mesh.SetColors(_colors);
                    mesh.SetUVs(0, _marks);
                    mesh.SetUVs(1, _lean);
                }

                mesh.SetTriangles(Faces, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>One piece per stretch. bare: the earth alone and only its shape, for feet and arrows to land on.</summary>
        internal List<Piece> Pieces(bool bare = false)
        {
            var made = new SortedDictionary<int, Piece>();
            var moved = new Dictionary<(int, int), int>();
            var end = bare ? SoilFaces : Faces.Count;
            for (var k = 0; k < end; k++)
            {
                var part = Part[k / 3];
                if (!made.TryGetValue(part, out var piece)) made.Add(part, piece = new Piece { Part = part });
                var from = Faces[k];
                if (!moved.TryGetValue((part, from), out var to))
                {
                    moved.Add((part, from), to = piece.Vertices.Count);
                    piece.Copy(this, from, bare);
                }

                piece.Faces.Add(to);
            }

            return new List<Piece>(made.Values);
        }
    }
}
