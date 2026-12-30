using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>Visible hand and hip gear for the skinned adventurer. Lengths are in millimetres
    /// from the centre of the fist, +Z along the blade and +Y towards the outside of the hip.</summary>
    internal static class TravelGear
    {
        private static readonly Color Brass = new Color32(236, 167, 74, 255);
        private static readonly Color Gold = new Color32(255, 219, 132, 255);
        private static readonly Color Bronze = new Color32(128, 71, 39, 230);
        private static readonly Color Teal = new Color32(19, 159, 158, 188);
        private static readonly Color Ink = new Color32(29, 28, 43, 20);
        private static readonly Color Leather = new Color32(113, 53, 33, 18);
        private static readonly Color Hide = new Color32(158, 80, 44, 27);
        private static readonly Color Cord = new Color32(228, 179, 102, 12);
        private static readonly Color Blade = new Color32(190, 212, 239, 245);
        private static readonly Color Edge = new Color32(245, 248, 255, 255);
        private static readonly Color Blue = new Color32(34, 66, 84, 50);

        private static readonly Dictionary<WeaponDefinition, (Mesh hand, Mesh sheath)> Arsenal = new();
        private static Mesh _boss, _arrow;
        private static readonly Mesh[] _slings = new Mesh[2];
        private static readonly float[] _slingFor = new float[2];
        private static Material _surface;
        public static Material Surface
        {
            get
            {
                if (_surface == null)
                    _surface = new Material(Shader.Find("Zeldexile/TravelGear")) { name = "Couro, aço e latão" };
                return _surface;
            }
        }

        private static Material _inked;
        /// <summary>The same surface with the body's contour, for what the hero himself carries.</summary>
        public static Material Inked
        {
            get
            {
                if (_inked == null)
                    _inked = new Material(Shader.Find("Zeldexile/TravelGearInk")) { name = "Couro, aço e latão com traço" };
                return _inked;
            }
        }

        private static Material _woven;
        /// <summary>For cloth that moves point by point: without the tool marks, which would swim over it.</summary>
        internal static Material Woven
        {
            get
            {
                if (_woven == null)
                {
                    _woven = new Material(Inked) { name = "Pano com traço" };
                    _woven.SetFloat("_Grain", 0f);
                }
                return _woven;
            }
        }

        public static MeshFilter Piece(string name, Transform parent, Vector3 offset, Quaternion rotation, bool inked = false)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = offset;
            t.localRotation = rotation;
            var filter = t.gameObject.AddComponent<MeshFilter>();
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = inked ? Inked : Surface;
            return filter;
        }

        internal readonly struct Ring
        {
            public readonly Vector3 Center;
            public readonly float X, Y;
            public readonly Color Tint;
            /// <summary>How far the section leans along Z from one side to the other: a binding wound on a slant.</summary>
            public readonly float Lean;
            public Ring(float z, float x, float y, Color tint, float dx = 0f, float dy = 0f, float lean = 0f)
            {
                Center = new Vector3(dx, dy, z);
                X = x; Y = y; Tint = tint; Lean = lean;
            }
        }

        /// <summary>The sections joined by a smooth curve instead of straight cones, each span in this many steps.</summary>
        internal static Ring[] Curve(int steps, params Ring[] knots)
        {
            var rings = new Ring[(knots.Length - 1) * steps + 1];
            for (var i = 0; i + 1 < knots.Length; i++)
            {
                Ring a = knots[i], b = knots[i + 1];
                Vector4 from = Section(a), to = Section(b);
                var span = b.Center.z - a.Center.z;
                var leave = i > 0 ? Slope(knots[i - 1], b) * span : to - from;
                var arrive = i + 2 < knots.Length ? Slope(a, knots[i + 2]) * span : to - from;
                for (var k = 0; k < steps; k++)
                {
                    var t = k / (float)steps;
                    float t2 = t * t, t3 = t2 * t;
                    var at = from * (2f * t3 - 3f * t2 + 1f) + leave * (t3 - 2f * t2 + t) + to * (3f * t2 - 2f * t3) + arrive * (t3 - t2);
                    rings[i * steps + k] = new Ring(Mathf.Lerp(a.Center.z, b.Center.z, t), at.z, at.w, Color.Lerp(a.Tint, b.Tint, t), at.x, at.y);
                }
            }
            rings[rings.Length - 1] = knots[knots.Length - 1];
            return rings;

            static Vector4 Section(Ring r) => new Vector4(r.Center.x, r.Center.y, r.X, r.Y);
            static Vector4 Slope(Ring a, Ring b) => (Section(b) - Section(a)) / Mathf.Max(0.01f, b.Center.z - a.Center.z);
        }

        /// <summary>
        /// The push of the contour, for the tangents: one angle-weighted normal for all the vertices that share a place,
        /// so split normals never open the hull at an edge. W is the weight of the line there.
        /// </summary>
        internal static Vector4[] Hull(List<Vector3> points, List<int> faces, List<float> lines = null)
        {
            var ids = new Dictionary<Vector3Int, int>(points.Count);
            var weld = new int[points.Count];
            for (var i = 0; i < weld.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] * 20000f);
                if (!ids.TryGetValue(key, out var id)) ids.Add(key, id = ids.Count);
                weld[i] = id;
            }

            var sum = new Vector3[ids.Count];
            for (var f = 0; f + 2 < faces.Count; f += 3)
            {
                // In millimetres: Unity takes a cross product of small edges for zero.
                Vector3 a = points[faces[f]] * 1000f, b = points[faces[f + 1]] * 1000f, c = points[faces[f + 2]] * 1000f;
                var face = Vector3.Cross(b - a, c - a);
                if (face.sqrMagnitude < 1e-8f) continue;
                face /= face.magnitude;
                sum[weld[faces[f]]] += face * Vector3.Angle(b - a, c - a);
                sum[weld[faces[f + 1]]] += face * Vector3.Angle(a - b, c - b);
                sum[weld[faces[f + 2]]] += face * Vector3.Angle(a - c, b - c);
            }

            var hull = new Vector4[weld.Length];
            for (var i = 0; i < hull.Length; i++)
            {
                var n = sum[weld[i]].normalized;
                hull[i] = new Vector4(n.x, n.y, n.z, lines != null ? lines[i] : 1f);
            }
            return hull;
        }

        // One vertex-colour mesh for each moving piece, including its thread and fittings.
        internal sealed class Form
        {
            private readonly List<Vector3> _positions = new();
            private readonly List<Color32> _colors = new();
            private readonly List<int> _faces = new();
            private readonly List<float> _lines = new();

            /// <summary>Weight of the contour on what is added next: 0 leaves stitches and other tiny parts without one.</summary>
            public float Line = 1f;

            private int Add(Vector3 point, Color c)
            {
                _positions.Add(point * 0.001f);
                _colors.Add(c);
                _lines.Add(Line);
                return _positions.Count - 1;
            }

            private void Tri(int u, int v, int w)
            {
                _faces.Add(u); _faces.Add(v); _faces.Add(w);
            }

            public void Loft(int count, params Ring[] sections) =>
                Sweep(Vector3.zero, Quaternion.identity, count, sections);

            public void Sweep(Vector3 at, Quaternion rotation, int count, params Ring[] sections)
            {
                var start = _positions.Count;
                for (var j = 0; j < sections.Length; j++)
                {
                    var r = sections[j];
                    for (var i = 0; i < count; i++)
                    {
                        var t = i * (2f * Mathf.PI / count);
                        var local = r.Center + new Vector3(r.X * Mathf.Cos(t), r.Y * Mathf.Sin(t), r.Lean * Mathf.Cos(t));
                        var k = Add(at + rotation * local, r.Tint);
                        if (j == 0) continue;
                        var next = i + 1 == count ? k + 1 - count : k + 1;
                        Tri(k - count, next - count, k);
                        Tri(k, next - count, next);
                    }
                }
                var end = _positions.Count - count;
                for (int j = 1; j + 1 < count; j++)
                {
                    Tri(start, start + j + 1, start + j);
                    Tri(end, end + j, end + j + 1);
                }
            }

            public void Band(float z, float rx, float ry, float h, Color color, int sides = 12, float lean = 0f)
            {
                var e = Mathf.Min(2f, h * 0.2f);
                var depth = new Color(color.r * 0.62f, color.g * 0.62f, color.b * 0.73f, color.a);
                Loft(sides, new Ring(z - h * 0.5f, rx - e, ry - e, depth, lean: lean),
                    new Ring(z - h * 0.5f + e, rx, ry, color, lean: lean), new Ring(z + h * 0.5f - e, rx, ry, color, lean: lean),
                    new Ring(z + h * 0.5f, rx - e, ry - e, depth, lean: lean));
            }

            /// <summary>Flat sides that meet in sharp edges along the length and, for a cut stone, at every section.</summary>
            public void Prism(Vector3 at, Quaternion rotation, int count, bool cut, params Ring[] sections)
            {
                Vector3 Corner(int j, int i)
                {
                    var t = i % count * (2f * Mathf.PI / count);
                    var r = sections[j];
                    return at + rotation * (r.Center + new Vector3(r.X * Mathf.Cos(t), r.Y * Mathf.Sin(t), 0f));
                }

                for (var i = 0; i < count; i++)
                {
                    int left = 0, right = 0;
                    for (var j = 0; j < sections.Length; j++)
                    {
                        int l = Add(Corner(j, i), sections[j].Tint), r = Add(Corner(j, i + 1), sections[j].Tint);
                        if (j > 0)
                        {
                            Tri(left, right, l);
                            Tri(l, right, r);
                        }
                        if (cut && j > 0 && j + 1 < sections.Length)
                        {
                            l = Add(Corner(j, i), sections[j].Tint);
                            r = Add(Corner(j, i + 1), sections[j].Tint);
                        }
                        left = l;
                        right = r;
                    }
                }

                foreach (var j in new[] { 0, sections.Length - 1 })
                {
                    var first = _positions.Count;
                    for (var i = 0; i < count; i++) Add(Corner(j, i), sections[j].Tint);
                    for (var i = 1; i + 1 < count; i++)
                        if (j == 0) Tri(first, first + i + 1, first + i);
                        else Tri(first, first + i, first + i + 1);
                }
            }

            /// <summary>
            /// A closed profile turned about an axis: a rim, a hoop, a leather cuff open at both ends. Each point is
            /// (along the axis, beyond the base radii, colour), up the outside and back down the inside.
            /// </summary>
            public void Hoop(Vector3 at, Quaternion rotation, int count, float rx, float ry, params (float z, float grow, Color tint)[] profile)
            {
                var start = _positions.Count;
                for (var j = 0; j <= profile.Length; j++)
                {
                    var (z, grow, tint) = profile[j % profile.Length];
                    for (var i = 0; i < count; i++)
                    {
                        if (j < profile.Length)
                        {
                            var t = i * (2f * Mathf.PI / count);
                            Add(at + rotation * new Vector3((rx + grow) * Mathf.Cos(t), (ry + grow) * Mathf.Sin(t), z), tint);
                        }
                        if (j == 0) continue;
                        int a = start + (j - 1) * count, b = start + j % profile.Length * count, n = (i + 1) % count;
                        Tri(a + i, a + n, b + i);
                        Tri(b + i, a + n, b + n);
                    }
                }
            }

            /// <summary>A flat strap with rounded edges along a smooth path, its good side facing one way, stitched at both edges.</summary>
            public void Ribbon(Vector3[] path, Vector3 face, float width, float thick, Color tint, Color edge, bool stitched)
            {
                const int per = 6;
                var count = (path.Length - 1) * per + 1;
                var seams = new Vector3[count, 2];
                Vector3 At(int i) => path[Mathf.Clamp(i, 0, path.Length - 1)];
                Vector3 Point(float s)
                {
                    var i = Mathf.Min((int)s, path.Length - 2);
                    var t = s - i;
                    Vector3 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
                    return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
                }

                var start = _positions.Count;
                for (var j = 0; j < count; j++)
                {
                    var s = j / (float)per;
                    var p = Point(s);
                    var along = (Point(Mathf.Min(s + 0.05f, path.Length - 1f)) - Point(Mathf.Max(s - 0.05f, 0f))).normalized;
                    var side = Vector3.Cross(face, along).normalized;
                    var up = Vector3.Cross(along, side);
                    for (var i = 0; i < 8; i++)
                    {
                        // Round the edge, flat across: the corner columns sit well out along the width.
                        var x = i == 0 ? 1f : i == 4 ? -1f : i == 2 || i == 6 ? 0f : i == 1 || i == 7 ? 0.86f : -0.86f;
                        var y = i == 0 || i == 4 ? 0f : i < 4 ? 1f : -1f;
                        Add(p + side * (x * width) + up * (y * thick * (x == 0f ? 1.12f : 1f)), x == 0f ? tint : Color.Lerp(tint, edge, 0.65f));
                        if (j == 0) continue;
                        int k = start + j * 8 + i, n = start + j * 8 + (i + 1) % 8;
                        Tri(k - 8, n - 8, k);
                        Tri(k, n - 8, n);
                    }
                    seams[j, 0] = p + side * (width * 0.70f) + up * thick;
                    seams[j, 1] = p - side * (width * 0.70f) + up * thick;
                }
                var end = _positions.Count - 8;
                for (var i = 1; i < 7; i++)
                {
                    Tri(start, start + i + 1, start + i);
                    Tri(end, end + i, end + i + 1);
                }

                if (!stitched) return;
                var line = Line;
                Line = 0f;
                for (var side = 0; side < 2; side++)
                {
                    float walked = 0f, next = 4f;
                    for (var j = 1; j < count; j++)
                    {
                        Vector3 a = seams[j - 1, side], d = seams[j, side] - a;
                        var length = d.magnitude;
                        for (; next < walked + length; next += 9f)
                            Rod(a + d * ((next - walked) / length), a + d * ((next - walked) / length) + d / length * 5.5f, 1.1f, 1.1f, Cord, 4);
                        walked += length;
                    }
                }
                Line = line;
            }

            /// <summary>One board of a round shield's back: from edge to edge of the disc, eased down to its joints.</summary>
            public void Plank(Quaternion turn, float x0, float x1, float radius, float z, Color wood, Color joint)
            {
                const int across = 11, along = 9;
                var start = _positions.Count;
                for (var i = 0; i < across; i++)
                {
                    var u = i <= 2 ? i * 0.018f : i >= across - 3 ? 1f - (across - 1 - i) * 0.018f : Mathf.Lerp(0.036f, 0.964f, (i - 2f) / (across - 5f));
                    var x = Mathf.Lerp(x0, x1, u);
                    var reach = Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
                    var edge = i == 0 || i == across - 1 ? 1f : i == 1 || i == across - 2 ? 0.35f : 0f;
                    for (var j = 0; j < along; j++)
                    {
                        // A slow drift of tone down the board, so it never reads as one flat colour.
                        var t = Mathf.Lerp(-1f, 1f, j / (along - 1f));
                        var tone = 1f + 0.10f * Mathf.Sin(x * 0.09f + t * 2.3f) + 0.06f * Mathf.Sin(x * 0.31f - t * 4.1f);
                        var tint = Color.Lerp(new Color(wood.r * tone, wood.g * tone, wood.b * tone, wood.a), joint, edge * 0.9f);
                        var k = Add(turn * new Vector3(x, reach * t, z + 3f * edge), tint);
                        if (i == 0 || j == 0) continue;
                        Tri(k - along - 1, k - along, k - 1);
                        Tri(k - 1, k - along, k);
                    }
                }
            }

            /// <summary>Rough wood along a smooth run of sections: the bark is furrowed, darker in the furrows, and they fade at the ends.</summary>
            public void Bark(int count, int steps, float furrow, params Ring[] knots)
            {
                var rings = Curve(steps, knots);
                var first = _positions.Count;
                Loft(count, rings);
                for (var j = 0; j < rings.Length; j++)
                {
                    var r = rings[j];
                    var fade = Mathf.Min(1f, Mathf.Min(j, rings.Length - 1 - j) / 3f);
                    for (var i = 0; i < count; i++)
                    {
                        var t = i * (2f * Mathf.PI / count);
                        var ridge = 0.6f * Mathf.Sin(3f * t + r.Center.z * 0.015f) + 0.4f * Mathf.Sin(5f * t - r.Center.z * 0.024f + 1.3f);
                        var k = first + j * count + i;
                        var axis = r.Center * 0.001f;
                        _positions[k] = axis + (_positions[k] - axis) * (1f + furrow * fade * ridge);
                        _colors[k] = Color.Lerp(r.Tint, ridge < 0f ? Leather : Hide, 0.75f * fade * Mathf.Abs(ridge));
                    }
                }
            }

            public void Rod(Vector3 a, Vector3 b, float r, float tip, Color color, int n = 6)
            {
                var d = b - a;
                var up = Mathf.Abs(d.normalized.y) > 0.96f ? Vector3.right : Vector3.up;
                Sweep(a, Quaternion.LookRotation(d, up), n, new Ring(0f, r, r, color),
                    new Ring(d.magnitude, tip, tip, color));
            }

            public int Count => _positions.Count;
            public Vector3 this[int point] => _positions[point];

            public Mesh Build(string name, bool ink = false)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_positions);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                if (ink) mesh.tangents = Hull(_positions, _faces, _lines);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>From the middle of the fist to the mouth of its scabbard, in metres. A guard with horns keeps it further down.</summary>
        internal static float Mouth(WeaponDefinition item) => WideGuard(item) ? 0.188f : 0.118f;

        /// <summary>The guard reaches past where other scabbards begin: it has a scabbard, and straps, made for it.</summary>
        internal static bool WideGuard(WeaponDefinition item) => item != null && item.Modelled && item.Class == WeaponClass.TwoHanded;

        /// <summary>How much further down the loops of that scabbard are, in millimetres.</summary>
        private const float LowLoops = 56f;

        public static (Mesh hand, Mesh sheath) For(WeaponDefinition item)
        {
            if (Arsenal.TryGetValue(item, out var pair) && pair.hand != null && pair.sheath != null)
                return pair;
            if (item.Channels) return Arsenal[item] = (Modelled(item), new Mesh { name = "Sem bainha" });
            if (item.Modelled)
            {
                var holder = new Form();
                Holder(holder, true, false, Gold, true);
                return Arsenal[item] = (Modelled(item), holder.Build("Bainha de " + item.Name, true));
            }
            var shaft = item.Class == WeaponClass.Spear;
            var heavy = item.Class == WeaponClass.TwoHanded;
            bool stick = item.IsWood && !shaft;
            bool axe = heavy && item.Tier == 1;
            var color = item.Material == WeaponMaterial.Ancient ? (Color)new Color32(100, 246, 244, 255)
                : item.Tier >= 3 ? Gold : Brass;
            var body = new Form();
            if (stick) Branch(body, heavy);
            else if (shaft || axe) Haft(body, item, axe, color);
            else Sword(body, heavy, color);
            var scabbard = new Form();
            Holder(scabbard, heavy, stick || shaft || axe, color);
            pair = (body.Build(item.Name, true), scabbard.Build("Bainha de " + item.Name, true));
            Arsenal[item] = pair;
            return pair;
        }

        /// <summary>
        /// A weapon modelled outside the game (Tools/Anahi/arara/ara_cajado.py, Tools/Espadas/jura_exporta.py): points in metres with the grip at zero and the head
        /// at +Z, a colour and the shine of metal at each, and the faces.
        /// </summary>
        private static Mesh Modelled(WeaponDefinition item)
        {
            var mesh = new Mesh { name = item.Name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var file = Resources.Load<TextAsset>("Models/Props/" + item.Id);
            if (file == null)
            {
                Debug.LogError("Falta Models/Props/" + item.Id + ".bytes: " + item.Name + " não aparece.");
                return mesh;
            }

            var data = file.bytes;
            int points = System.BitConverter.ToInt32(data, 0), faces = System.BitConverter.ToInt32(data, 4), at = 8;
            var place = new List<Vector3>(points);
            for (var i = 0; i < points; i++, at += 12)
                place.Add(new Vector3(System.BitConverter.ToSingle(data, at), System.BitConverter.ToSingle(data, at + 4), System.BitConverter.ToSingle(data, at + 8)));
            var colors = new Color32[points];
            for (var i = 0; i < points; i++, at += 4) colors[i] = new Color32(data[at], data[at + 1], data[at + 2], data[at + 3]);
            var triangles = new List<int>(faces * 3);
            for (var i = 0; i < faces * 3; i++, at += 4) triangles.Add(System.BitConverter.ToInt32(data, at));
            mesh.SetVertices(place);
            mesh.colors32 = colors;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.tangents = Hull(place, triangles);
            mesh.RecalculateBounds();
            Resources.UnloadAsset(file);
            return mesh;
        }

        private static void Wrap(Form b, float start, float end, float r, Color binding)
        {
            b.Loft(20, new Ring(start, r, r, Ink), new Ring(end, r, r, Leather));
            var count = Mathf.RoundToInt((end - start) / 16f);
            for (int i = 0; i < count; i++)
            {
                bool last = i == 0 || i == count - 1;
                b.Band(Mathf.Lerp(start, end, (i + 0.5f) / count), r + 1.6f, r + 1.6f,
                    (end - start) / count - 0.9f, last ? binding : Hide, 22, last ? 0f : 1.8f);
            }
        }

        // A broken fork: it swells out of the branch and ends in pale splintered wood.
        private static void Fork(Form b, Vector3 root, Vector3 end, float r, float tip, Color wood)
        {
            var d = end - root;
            var turn = Quaternion.LookRotation(d, Vector3.up);
            var length = d.magnitude;
            b.Sweep(root, turn, 16, Curve(3, new Ring(0f, r * 1.35f, r * 1.3f, Leather), new Ring(length * 0.3f, r * 1.02f, r, wood),
                new Ring(length * 0.78f, tip * 1.08f, tip, Leather), new Ring(length, tip, tip * 0.94f, wood)));
            b.Sweep(root, turn, 16, new Ring(length - 0.5f, tip * 0.9f, tip * 0.86f, Cord), new Ring(length + 2.5f, tip * 0.78f, tip * 0.72f, Cord));
        }

        private static void Branch(Form b, bool heavy)
        {
            var size = heavy ? 1.65f : 1f;
            Wrap(b, -84f, 96f, 15f, Cord);
            b.Loft(22, new Ring(-119, 13, 12, Cord), new Ring(-117, 16, 15, Cord));
            b.Bark(22, 3, 0.05f, new Ring(-117, 16.5f, 15.5f, Hide), new Ring(-112, 18, 17, Hide), new Ring(-80, 16, 16, Leather));
            // A worn dry branch, the sawn ends and broken forks still a lighter colour.
            b.Bark(20, 5, 0.085f, new Ring(82, 16, 15, Hide), new Ring(154, 22, 19, Leather),
                new Ring(284, 19, 17, Hide, -3), new Ring(370, 20 * size, 17 * size, Leather, 7),
                new Ring(494, 24 * size, 19 * size, Hide, -18, 5), new Ring(536, 22 * size, 21 * size, Leather, -17, 6),
                new Ring(698, 18 * size, 15 * size, Hide, 18, 1), new Ring(734, 17 * size, 16 * size, Leather, 17, 1));
            b.Loft(22, new Ring(733, 15.5f * size, 14.5f * size, Cord, 17, 1), new Ring(738, 13 * size, 12 * size, Cord, 17, 1));
            Fork(b, new Vector3(-14, 1, 499), new Vector3(-61, 13, 569), 15 * size, 9 * size, Hide);
            Fork(b, new Vector3(6, 2, 358), new Vector3(39, 13, 397), 11, 7, Hide);
            Fork(b, new Vector3(4, 2, 630), new Vector3(38, 6, 669), 11 * size, 5, Hide);
            b.Band(105, 21, 21, 21, Blue, 24);
            b.Band(120, 23, 22, 8, Teal, 24);
            b.Band(129, 23, 22, 7, Cord, 24);
        }

        private static void Sword(Form b, bool heavy, Color metal)
        {
            var pommel = heavy ? -226f : -86f;
            var w = heavy ? 45f : 30f;
            float tip = heavy ? 958f : 797f;
            Wrap(b, pommel + 5f, 90f, 15f, Blue);
            b.Loft(24, Curve(3, new Ring(pommel - 33, 5, 5, Gold), new Ring(pommel - 28, 13, 12, Gold), new Ring(pommel - 14, 24, 22, metal),
                new Ring(pommel - 2, 20, 20, Bronze), new Ring(pommel + 2, 18, 18, Bronze), new Ring(pommel + 7, 19, 19, Brass)));
            b.Band(96f, w + 8, 21, 25, metal, 28);
            for (int i = -1; i <= 1; i += 2)
                // The guard's arms thin out, bend towards the blade and end in a small bud.
                b.Sweep(new Vector3(0, 0, 98), Quaternion.LookRotation(Vector3.right * i, Vector3.forward), 18,
                    Curve(3, new Ring(8, 14, 15, metal), new Ring(44, 11, 11, metal, 0, 4), new Ring(68, 8, 8, metal, 0, 12),
                        new Ring(80, 11, 11, Gold, 0, 20), new Ring(90, 8, 8, Gold, 0, 28), new Ring(95, 2, 2, Gold, 0, 32)));
            b.Prism(Vector3.zero, Quaternion.identity, 4, false, new Ring(105, w, 10, Blade), new Ring(155, w, 10, Edge),
                new Ring(tip * 0.66f, w * 0.83f, 8, Blade), new Ring(tip * 0.91f, w * 0.60f, 5, Edge),
                new Ring(tip, 0.5f, 0.5f, Edge));
            for (int side = -1; side <= 1; side += 2)
            {
                b.Line = 0f;
                b.Rod(new Vector3(0, 10 * side, 116), new Vector3(0, 8 * side, tip * 0.69f), 3, 0.5f, Blue, 8);
                b.Line = 1f;
                Jewel(b, new Vector3(0, 15 * side, 98), Vector3.up * side, 15f);
            }
        }

        // A cut stone in a round brass bezel. Only the stone keeps its edges.
        private static void Jewel(Form b, Vector3 at, Vector3 up, float r)
        {
            var turn = Quaternion.LookRotation(up, Vector3.forward);
            b.Hoop(at, turn, 24, r, r, (0f, 0f, Bronze), (5.5f, 0f, Bronze), (7.5f, -1.5f, Gold), (7.5f, -3.5f, Gold), (4f, -4.5f, Bronze), (0f, -4.5f, Bronze));
            b.Line = 0f;
            b.Prism(at, turn, 8, true, new Ring(3f, r - 4f, r - 4f, Teal), new Ring(7f, r - 5f, r - 5f, Teal), new Ring(10f, r * 0.42f, r * 0.42f, Teal));
            b.Line = 1f;
        }

        private static void Haft(Form b, WeaponDefinition item, bool axe, Color metal)
        {
            var butt = axe ? -223f : -488f;
            var end = axe ? 711 : 816;
            b.Loft(20, new Ring(butt, 16, 16, Leather), new Ring(end, 16, 16, Hide));
            b.Band(butt + 3f, 21f, 21f, 32f, metal, 24);
            Wrap(b, -154, 110, 17, Blue);
            b.Band(end - 10, 24f, 24f, 40f, metal, 24);
            if (axe)
            {
                b.Sweep(new Vector3(-22f, 0f, end - 53), Quaternion.Euler(0, 90, 0), 28,
                    new Ring(0, 38, 23, Bronze), new Ring(42, 42, 19, Blade),
                    new Ring(110, 78, 12, Blade), new Ring(126, 81, 2, Edge));
            }
            else
            {
                b.Prism(Vector3.zero, Quaternion.identity, 4, false, new Ring(end, 11, 13, metal),
                    new Ring(end + 51, 43, 14, item.IsWood ? Hide : Blade),
                    new Ring(end + 182, 0.5f, 0.5f, item.IsWood ? Cord : Edge));
            }
        }

        /// <param name="low">For a wide blade under a guard with horns: the mouth and the loops are further down.</param>
        private static void Holder(Form b, bool heavy, bool open, Color trim, bool low = false)
        {
            // A pair of open belt loops can take a branch or haft. A blade also gets
            // a stitched leather scabbard below the second loop.
            const int round = 28;
            float w = open ? 26 : low ? 67 : heavy ? 54 : 39;
            float d = open ? 23 : low ? 21 : 18;
            float down = low ? LowLoops : 0f, slim = low ? 0.80f : 0.72f;
            b.Band(174 + down, w + 6, d + 7, 54, Leather, round);
            b.Band(157 + down, w + 8, d + 9, 9, trim, round);
            b.Band(192 + down, w + 8, d + 9, 9, trim, round);
            b.Band(242 + down, w + 3, d + 4, 21, Hide, round);
            b.Band(244 + down, w + 4, d + 6, 8, trim, round);
            Jewel(b, new Vector3(0, d + 3, 174 + down), Vector3.up, 13f);
            if (open)
            {
                b.Rod(new Vector3(0, -20, 182), new Vector3(0, -24, 349), 12, 9, Leather, 14);
                b.Band(341, 37, 28, 23, Blue, round);
                b.Band(351, 38, 29, 6, Brass, round);
                return;
            }
            float end = low ? 1032 : heavy ? 981 : 825, mouth = low ? 186 : 111;
            b.Loft(round, Curve(3, new Ring(mouth, w, d, Ink), new Ring(mouth + 42, w, d, Leather),
                new Ring(320 + down, w - 2, d, Blue), new Ring(end - 95, w * slim, d * 0.85f, Blue),
                new Ring(end - 12, w * 0.37f, d * 0.6f, Ink)));
            b.Band(mouth + 7, w + 2, d + 3, 13, trim, round);
            b.Band(282 + down, w, d + 2, 14, Teal, round);
            b.Band(end - 92, w * (slim + 0.08f), d, 17, trim, round);
            b.Loft(22, Curve(3, new Ring(end - 60, w * 0.66f, d, Bronze),
                new Ring(end - 31, w * 0.6f, d, trim), new Ring(end - 8, 12, 10, Gold), new Ring(end, 7, 6, Gold)));
            b.Line = 0f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (float z = 310 + down; z < end - 127; z += 21)
                {
                    float t = (z - 310 - down) / (end - 405 - down);
                    var p = new Vector3(w * side * (0.53f - 0.14f * t), d * (0.84f - 0.13f * t), z);
                    b.Rod(p, p + Vector3.forward * 12f, 1.4f, 1.4f, Cord, 4);
                }
            }
            b.Line = 1f;
        }

        // Fit a pair of leather keepers to the two actual sockets at rest. Both
        // endpoints follow the same pelvis bone, including in direct animation clips.
        /// <param name="fuller">How much wider than the arm is long the hips are: the front strap has a fuller pocket to pass over.</param>
        /// <param name="low">For the scabbard whose loops are further down.</param>
        public static Mesh Sling(Transform hips, Transform sheath, float fuller = 0f, bool low = false)
        {
            // Made for one body; whoever wears it has a copy.
            var kind = low ? 1 : 0;
            if (_slings[kind] != null && _slingFor[kind] == fuller) return _slings[kind];
            if (_slings[kind] != null) Object.Destroy(_slings[kind]);
            _slingFor[kind] = fuller;
            var b = new Form();
            var holds = new System.Collections.Generic.List<Vector2>();
            Vector3 OnBelt(Vector3 location) => sheath.InverseTransformPoint(hips.TransformPoint(location * 0.001f)) * 1000f;
            var up = sheath.InverseTransformDirection(hips.up);
            var face = sheath.InverseTransformDirection(-hips.right);
            for (int i = 0; i < 2; i++)
            {
                // From the waistband, over the hip and down to the top of its loop.
                float side = i == 0 ? 1f : -1f;
                // The shirt rests on the waistband, with no room between them: the strap passes over the cord like a belt
                // loop and goes into the waistband right above it, under the hem.
                var top = OnBelt(new Vector3(i == 0 ? -104 : -97, 60, 46 * side));
                var further = i == 0 ? 340f * fuller : 0f;
                var over = OnBelt(new Vector3((i == 0 ? -139 : -136) - further, 45, 46 * side));
                var hip = OnBelt(new Vector3(-145 - further, 30, 47 * side));
                var loop = new Vector3(0, 0, (i == 0 ? 174 : 242) + (low ? LowLoops : 0f));
                var lower = loop + Vector3.ProjectOnPlane(up, Vector3.forward).normalized * 24f + Vector3.down * 9f;
                var mid = Vector3.Lerp(hip, lower, 0.5f) + face * 9f;
                var path = new[] { top, over, hip, mid, lower };
                b.Ribbon(path, face, 15f, 2.6f, Hide, Leather, true);
                var hook = Vector3.Lerp(hip, mid, 0.35f) + face * 3f;
                b.Sweep(hook, Quaternion.LookRotation(face, up), 20, Curve(3, new Ring(-3, 9, 9, Bronze), new Ring(1.5f, 9, 9, Bronze),
                    new Ring(3.5f, 7, 7, Gold), new Ring(5.5f, 2, 2, Gold)));
                // How much each point belongs to the waistband, and not to the scabbard, and how far out of the strap's middle it is (SheathSling).
                for (var n = holds.Count; n < b.Count; n++)
                {
                    var at = Along(path, b[n] * 1000f, out var centre);
                    holds.Add(new Vector2(1f - Mathf.SmoothStep(0f, 1f, (at - 0.6f) / 3f), Vector3.Dot(b[n] - centre * 0.001f, face)));
                }
            }

            var sling = _slings[kind] = b.Build("Suspensão da bainha", true);
            sling.SetUVs(1, holds);
            return sling;

            // Which leg of the path is nearest to a point, and how far along it.
            static float Along(Vector3[] path, Vector3 point, out Vector3 centre)
            {
                float best = float.MaxValue, at = 0f;
                centre = point;
                for (var n = 0; n + 1 < path.Length; n++)
                {
                    var run = path[n + 1] - path[n];
                    var t = Mathf.Clamp01(Vector3.Dot(point - path[n], run) / run.sqrMagnitude);
                    var off = (path[n] + run * t - point).sqrMagnitude;
                    if (off < best) (best, at, centre) = (off, n + t, path[n] + run * t);
                }

                return at;
            }
        }

        /// <summary>
        /// The two holds behind a shield strapped to a measured arm: a bar through the closed fist, on two brass
        /// posts, and a leather loop round the forearm. In millimetres in the rim's frame (Z out through the boss, Y
        /// to the elbow): the middle of the fist and the way the bar runs through it, a point of the forearm's axis,
        /// that axis, and the loop's half width and half depth.
        /// </summary>
        public static Mesh Straps(Vector3 fist, Vector3 bar, Vector3 arm, Vector3 along, float wide, float deep)
        {
            const float half = 61f, board = -HeroShield.Batten;
            var b = new Form();
            b.Rod(fist - bar * half, fist + bar * half, 12.5f, 12.5f, Leather, 18);
            for (var i = -4; i <= 4; i++)
                b.Sweep(fist + bar * (i * 10.6f - 4.8f), Quaternion.LookRotation(bar, Vector3.forward), 20, new Ring(0f, 12.4f, 12.4f, Ink),
                    new Ring(1.8f, 14.4f, 14.4f, Hide), new Ring(7.8f, 14.4f, 14.4f, Hide), new Ring(9.6f, 12.4f, 12.4f, Ink));
            for (var side = -1; side <= 1; side += 2)
            {
                var end = fist + bar * (half * side);
                b.Sweep(end - bar * 9f, Quaternion.LookRotation(bar, Vector3.forward), 22, Curve(2, new Ring(0f, 13f, 13f, Bronze),
                    new Ring(3f, 15.5f, 15.5f, Brass), new Ring(15f, 15.5f, 15.5f, Brass), new Ring(18f, 13f, 13f, Bronze)));
                var foot = new Vector3(end.x, end.y, board);
                b.Rod(end, foot, 8.5f, 10f, Bronze, 18);
                b.Sweep(foot - Vector3.forward * 6f, Quaternion.identity, 24, new Ring(0f, 15f, 15f, Bronze), new Ring(2.5f, 21f, 21f, Brass), new Ring(6f, 23f, 23f, Brass));
            }

            // The loop is open at both ends: the arm goes through it and a finger's edge of light stays all round.
            const float thick = 4.5f;
            var turn = Quaternion.LookRotation(along, Vector3.forward);
            b.Hoop(arm - along * 23f, turn, 40, wide, deep, (0f, 0.8f, Ink), (0.8f, thick, Leather), (6f, thick + 0.5f, Hide), (40f, thick + 0.5f, Hide),
                (45.2f, thick, Leather), (46f, 0.8f, Ink), (44f, 0f, Leather), (2f, 0f, Leather));
            b.Line = 0f;
            for (var i = 0; i < 40; i++)
                foreach (var z in new[] { 5.5f, 38.5f })
                {
                    float t = i * Mathf.PI / 20f, u = t + 0.075f;
                    Vector3 On(float a) => arm + turn * new Vector3((wide + thick + 0.6f) * Mathf.Cos(a), (deep + thick + 0.6f) * Mathf.Sin(a), z + 1f - 23f);
                    b.Rod(On(t), On(u), 1.1f, 1.1f, Cord, 4);
                }
            b.Line = 1f;
            for (var side = -1; side <= 1; side += 2)
            {
                // Riveted to the batten by its two ends.
                var from = arm + Vector3.right * (side * wide * 0.62f) + Vector3.forward * (deep * 0.86f);
                b.Sweep(new Vector3(from.x, from.y, from.z), Quaternion.identity, 20, new Ring(0f, 9f, 19f, Leather), new Ring(board - from.z, 11f, 21f, Leather));
            }

            return b.Build("Alças do escudo", true);
        }

        public static Mesh Arrow()
        {
            if (_arrow != null) return _arrow;
            var b = new Form();
            b.Line = 0.6f;
            b.Rod(Vector3.zero, Vector3.forward * 768, 5, 4, Cord, 14);
            b.Band(8, 6, 6, 16, Teal, 14);
            b.Prism(Vector3.zero, Quaternion.identity, 4, false, new Ring(750, 5, 5, Bronze), new Ring(765, 16, 6, Blade), new Ring(808, 0.4f, 0.4f, Edge));
            for (int i = 0; i < 3; i++)
                b.Prism(Vector3.zero, Quaternion.Euler(0, 0, i * 120), 4, false, Curve(3,
                    new Ring(21, 2, 2, Teal, 3), new Ring(40, 10, 1.6f, Teal, 11), new Ring(74, 7, 1.4f, Teal, 8.5f), new Ring(108, 2, 1.6f, Cord, 4)));
            return _arrow = b.Build("Flecha de viajante", true);
        }

        public static Mesh Boss()
        {
            if (_boss != null) return _boss;
            var b = new Form();
            b.Loft(48, Curve(3, new Ring(34, 74, 74, Ink), new Ring(41, 73, 73, Bronze), new Ring(50, 69, 69, Bronze)));
            b.Band(55, 69, 69, 13, Bronze, 48);
            b.Band(64, 60, 60, 13, Brass, 48);
            b.Band(73, 52, 52, 11, Blue, 48);
            b.Band(81, 42, 42, 11, Brass, 40);
            b.Loft(40, new Ring(80, 37, 37, Ink), new Ring(87, 36, 36, Ink));
            b.Line = 0f;
            b.Prism(Vector3.zero, Quaternion.identity, 10, true, new Ring(84, 35, 35, Teal), new Ring(91, 30, 30, Teal), new Ring(98, 16, 16, Teal));
            // Raised stitching around the painted solar compass.
            for (int i = 0; i < 48; i++)
            {
                var t = i * Mathf.PI / 24f;
                var a = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f);
                var side = new Vector3(-a.y, a.x, 0);
                var center = a * 218 + Vector3.forward * 30f;
                b.Rod(center - side * 4, center + side * 4, 2.1f, 2.1f, Cord, 4);
            }
            return _boss = b.Build("Medalhão de viagem", true);
        }
    }
}
