using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Gameplay;
using Zeldexile.World.Village;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Two heavy curtains on the rail of a doorway. Each is a real cloth (HungCloth) that whoever goes through pushes with the
    /// chest, the arms and the knees: it bulges, its rings slide, it slips off the shoulders to its jamb, swings and settles.
    /// While the view follows from the other side they stay drawn, and close behind it. Drawn as deep folds that lie closer the
    /// more the cloth is gathered, with embroidery, bands and tassels that go with it.
    /// </summary>
    [DefaultExecutionOrder(1320)]
    internal sealed class DoorCurtain : MonoBehaviour
    {
        internal static readonly List<DoorCurtain> All = new List<DoorCurtain>();

        private const float Jamb = 0.955f, High = 1.940f, Hem = 0.085f, Parted = 0.115f;
        private const int Pleats = 6, Tassels = 13;
        /// <summary>Farther than this from the view nobody sees it move (m).</summary>
        private const float Reach = 20f;

        private readonly Sheet[] _sheets = new Sheet[2];
        private Mesh _mesh;
        private Vector3[] _verts, _norms;
        private Bounds _room;
        private AudioSource _voice;
        private AudioClip[] _swishes, _rings;
        private float _heard, _brushed, _hold;
        private int _turn;
        private readonly HungCloth.Limb[] _limbs = new HungCloth.Limb[40];
        private readonly Dictionary<int, (Vector3 a, Vector3 b)> _before = new Dictionary<int, (Vector3, Vector3)>();
        private readonly Dictionary<int, (Vector3 a, Vector3 b)> _now = new Dictionary<int, (Vector3, Vector3)>();
        /// <summary>Where somebody was the last time (m before the doorway) and how fast he goes through it (m/s).</summary>
        private readonly Dictionary<int, (float z, float speed)> _feet = new Dictionary<int, (float z, float speed)>();
        private readonly Dictionary<int, float> _came = new Dictionary<int, float>();
        private int _count;
        private CharacterRig _body;
        private HeroPresenter _hands;
        private Transform _eye;
        private float _clock, _late;
        private MeshRenderer _shown;

        internal HungCloth Left => _sheets[0].Cloth;
        internal HungCloth Right => _sheets[1].Cloth;
        /// <summary>For the captures: how many times it was heard, what the last frame cost (ms), and whether it opens for the view.</summary>
        internal int Heard { get; private set; }
        internal float Cost { get; private set; }
        internal bool Courteous = true;

        /// <summary>Hangs it in the middle of a doorway, on the floor; it looks out along z.</summary>
        internal static DoorCurtain Hang(Transform parent, Vector3 at, float yaw, Material paint)
        {
            var go = new GameObject("Cortina da entrada") { layer = 2 };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var curtain = go.AddComponent<DoorCurtain>();
            curtain.Weave(paint);
            return curtain;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // ------------------------------------------------------------------------------------------------ the cloth as it is drawn

        /// <summary>One of the two sheets: where every vertex of it lies on its cloth.</summary>
        private sealed class Sheet
        {
            internal HungCloth Cloth;
            /// <summary>Lines of the drawn net: share of the way (0 jamb, 1 edge; 0 rail, 1 hem) and the dye between it and the next.</summary>
            internal float[] U, V;
            internal int[] ColBefore, ColAfter, RowBefore, RowAfter;
            internal int First, Nodes, Rigid;
            internal Vector3[] At, Out;
            /// <summary>Of each corner of the net: how far it stands out of the middle of the cloth, as a share of the deepest fold.</summary>
            internal float[] Fold;
            internal readonly List<(int ring, Vector3 off, Vector3 normal)> Rings = new List<(int, Vector3, Vector3)>();
            internal readonly List<(int node, Vector3 off, Vector3 normal)> Drops = new List<(int, Vector3, Vector3)>();
            /// <summary>Weights of the four threads around every line of the net, for a smooth surface between them.</summary>
            internal (int k, float a, float b, float c, float d)[] Along, Down;
            internal Vector3[] Mid, MidOut;
            internal float[] MidDeep, Sag;
        }

        private static (int, float, float, float, float) Spline(float share, int cells)
        {
            var x = Mathf.Clamp(share * cells, 0f, cells);
            var k = Mathf.Min(Mathf.FloorToInt(x), cells - 1);
            float t = x - k, t2 = t * t, t3 = t2 * t;
            return (k, 0.5f * (-t3 + 2f * t2 - t), 0.5f * (3f * t3 - 5f * t2 + 2f), 0.5f * (-3f * t3 + 4f * t2 + t), 0.5f * (t3 - t2));
        }

        private static (float[] at, int[] dye) Lines(int cells, params (float from, float to)[] bands)
        {
            // Two lines at every change of dye keep its edge.
            var at = new List<float>();
            var dye = new List<int>();
            void Run(float from, float to, int what)
            {
                var n = Mathf.Max(1, Mathf.RoundToInt((to - from) * cells));
                for (var i = 0; i <= n; i++)
                {
                    at.Add(Mathf.Lerp(from, to, i / (float)n));
                    dye.Add(i == n ? -1 : what);
                }
            }
            var last = 0f;
            foreach (var (from, to) in bands)
            {
                if (from > last) Run(last, from, 0);
                Run(from, to, 2);
                last = to;
            }
            if (last < 1f) Run(last, 1f, 0);
            return (at.ToArray(), dye.ToArray());
        }

        private static (int[] before, int[] after) Neighbours(float[] at)
        {
            var before = new int[at.Length];
            var after = new int[at.Length];
            for (var i = 0; i < at.Length; i++)
            {
                int a = i, b = i;
                while (a > 0 && at[i] - at[a] < 1e-5f) a--;
                while (b < at.Length - 1 && at[b] - at[i] < 1e-5f) b++;
                (before[i], after[i]) = (a, b);
            }
            return (before, after);
        }

        /// <summary>Pinched under the rings, the folds open on the way down.</summary>
        private static float Open(float fall) => Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, fall * 2.4f));

        /// <summary>The folds, no two alike: some wide and some narrow, wandering a little as they fall, sharper where they go in.</summary>
        private static float Folded(float u, float fall, int sheet)
        {
            var own = sheet * 1.9f;
            var turn = (u * Pleats + 0.13f * Mathf.Sin(u * 7.4f + own) + 0.09f * fall * Mathf.Sin(u * 11.3f + fall * 2.6f + own * 2f)) * Mathf.PI * 2f;
            var wave = Mathf.Sin(turn);
            wave = 0.80f * wave + 0.16f * (1f - 2f * Mathf.Pow(0.5f - 0.5f * wave, 1.6f)) + 0.17f * Mathf.Sin(turn * 0.5f + 1.3f + own + fall * 1.7f) * fall;
            return wave * (0.84f + 0.20f * Mathf.Sin(u * 9.1f + 2f + own)) * Open(fall);
        }

        private void Weave(Material paint)
        {
            var colours = new List<Color>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            float drop = High - Hem;
            float Down(float y) => (High - y) / drop;
            for (var s = 0; s < 2; s++)
            {
                var sheet = _sheets[s] = new Sheet { Cloth = new HungCloth(s == 0 ? -1f : 1f, Jamb, High, drop, Parted), First = colours.Count };
                // Each sheet a little unlike the other, as cut by hand; the bands go on with those of the walls.
                var (us, udye) = Lines(Pleats * 8, (0.905f, 0.925f), (0.950f, 1f));
                var (vs, vdye) = Lines(20, (0f, 0.018f), (Down(0.260f), Down(0.175f)), (Down(0.135f), Down(0.105f)));
                sheet.U = us;
                sheet.V = vs;
                (sheet.ColBefore, sheet.ColAfter) = Neighbours(us);
                (sheet.RowBefore, sheet.RowAfter) = Neighbours(vs);
                int cols = us.Length, rows = vs.Length, nodes = cols * rows;
                sheet.Nodes = nodes;
                sheet.At = new Vector3[nodes];
                sheet.Out = new Vector3[nodes];
                sheet.Fold = new float[nodes];
                for (var j = 0; j < rows; j++)
                for (var i = 0; i < cols; i++) sheet.Fold[j * cols + i] = Folded(us[i], vs[j], s);
                sheet.Along = System.Array.ConvertAll(us, u => Spline(u, HungCloth.Cols));
                sheet.Down = System.Array.ConvertAll(vs, v => Spline(v, HungCloth.Rows));
                sheet.Mid = new Vector3[HungCloth.Wide];
                sheet.MidOut = new Vector3[HungCloth.Wide];
                sheet.MidDeep = new float[HungCloth.Wide];
                sheet.Sag = System.Array.ConvertAll(us, u => 0.5f - 0.5f * Mathf.Cos(u * HungCloth.Cols * Mathf.PI));
                // The band of the hem goes over the braid of the edge, and that one over the field.
                int Of(int[] dyes, int k) => dyes[k] < 0 ? dyes[k - 1] : dyes[k];
                int Dye(int i, int j) => Mathf.Max(Of(vdye, j), Of(udye, i));
                float cloth = (Jamb - Parted) * HungCloth.Fullness;
                for (var face = 0; face < 2; face++)
                {
                    var start = colours.Count;
                    for (var j = 0; j < rows; j++)
                    for (var i = 0; i < cols; i++)
                    {
                        var dye = Dye(i, j);
                        var c = CampCraft.CurtainDye(dye == 0 ? face : dye);
                        // The bottom of a fold sees little of the sky. On the other side it is the crest.
                        var crest = Mathf.InverseLerp(-0.85f, 0.75f, sheet.Fold[j * cols + i] / Open(vs[j]) * (face == 0 ? 1f : -1f));
                        var light = Mathf.Lerp(0.50f, 1.10f, Mathf.SmoothStep(0f, 1f, crest)) * (face == 1 && dye == 2 ? 0.86f : 1f);
                        colours.Add(new Color(c.r * light, c.g * light, c.b * light, c.a));
                        // Metres of cloth; the lining is told by its height, and carries no embroidery (Camp.shader).
                        uv.Add(new Vector2(us[i] * cloth, vs[j] * drop + face * 10f));
                        if (i == 0 || j == 0 || us[i] - us[i - 1] < 1e-5f || vs[j] - vs[j - 1] < 1e-5f) continue;
                        int a = start + (j - 1) * cols + i - 1, b = a + 1, d = a + cols, e = d + 1;
                        // Outwards, the left sheet runs from left to right and the right one the other way.
                        if ((s == 0) == (face == 0)) tris.AddRange(new[] { a, e, b, a, d, e });
                        else tris.AddRange(new[] { a, b, e, a, e, d });
                    }
                }

                Trim(sheet, colours, uv, tris);
            }

            _verts = new Vector3[colours.Count];
            _norms = new Vector3[colours.Count];
            for (var k = 0; k < 420; k++) foreach (var sheet in _sheets) sheet.Cloth.Advance(1f / 60f, _limbs, 0, Vector3.zero);
            foreach (var sheet in _sheets) Draw(sheet);
            _mesh = new Mesh { name = "Cortina da entrada", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_verts);
            _mesh.SetNormals(_norms);
            _mesh.SetColors(colours);
            _mesh.SetUVs(0, uv);
            _mesh.SetUVs(1, new Vector2[colours.Count]);
            _mesh.SetTriangles(tris, 0);
            _room = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(2.6f, 2.4f, 3.2f));
            _mesh.bounds = _room;
            var look = new GameObject("Pano") { layer = 2 };
            look.transform.SetParent(transform, false);
            look.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _shown = look.AddComponent<MeshRenderer>();
            _paint = new Material(paint) { name = "Pano da entrada" };
            _paint.SetFloat("_Hearth", 0f);
            _paint.SetFloat("_Sewn", 1f);
            renderer.sharedMaterial = _paint;
            look.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.007f, new Renderer[] { renderer }) });

            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0.7f;
            _voice.minDistance = 3.5f;
            _voice.maxDistance = 22f;
            _swishes = new AudioClip[4];
            _rings = new AudioClip[3];
            for (var i = 0; i < _swishes.Length; i++) _swishes[i] = Swish(i);
            for (var i = 0; i < _rings.Length; i++) _rings[i] = Clink(i);
        }

        private Material _paint;

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_paint != null) Destroy(_paint);
            if (_swishes == null) return;
            foreach (var clip in _swishes) Destroy(clip);
            foreach (var clip in _rings) Destroy(clip);
        }

        /// <summary>The rings on the rail and the tassels of the hem.</summary>
        private static void Trim(Sheet sheet, List<Color> colours, List<Vector2> uv, List<int> tris)
        {
            sheet.Rigid = colours.Count;
            Color brass = CampCraft.CurtainDye(4), thread = CampCraft.CurtainDye(5);
            for (var ring = 0; ring <= HungCloth.Cols; ring += 2)
            {
                const int around = 16, thick = 7;
                const float wide = 0.031f, cord = 0.0055f;
                var start = colours.Count;
                for (var i = 0; i <= around; i++)
                for (var j = 0; j <= thick; j++)
                {
                    float a = i * Mathf.PI * 2f / around, b = j * Mathf.PI * 2f / thick;
                    var dir = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a));
                    var normal = dir * Mathf.Cos(b) + Vector3.right * Mathf.Sin(b);
                    // It hangs from the top of the rail, and holds the cloth by its foot.
                    sheet.Rings.Add((ring, dir * wide + normal * cord + Vector3.up * 0.030f, normal));
                    colours.Add(brass);
                    uv.Add(new Vector2(a * wide, b * cord));
                    if (i == 0 || j == 0) continue;
                    int d = start + i * (thick + 1) + j, c = d - 1, q = d - thick - 1, o = q - 1;
                    tris.AddRange(new[] { o, q, d, o, d, c });
                }
            }

            var hem = (sheet.V.Length - 1) * sheet.U.Length;
            for (var t = 0; t < Tassels; t++)
            {
                const int around = 7;
                var node = hem + Mathf.RoundToInt((t + 0.5f) / Tassels * (sheet.U.Length - 1));
                var start = colours.Count;
                var shape = new[] { (0.004f, 0.0045f), (-0.006f, 0.0095f), (-0.015f, 0.0085f), (-0.018f, 0.0060f), (-0.030f, 0.0095f), (-0.054f, 0.0120f), (-0.056f, 0f) };
                for (var j = 0; j < shape.Length; j++)
                for (var i = 0; i <= around; i++)
                {
                    var a = i * Mathf.PI * 2f / around;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    sheet.Drops.Add((node, dir * shape[j].Item2 + Vector3.up * shape[j].Item1, dir));
                    colours.Add(j == 3 ? brass : thread);
                    uv.Add(new Vector2(a * 0.01f, shape[j].Item1));
                    if (i == 0 || j == 0) continue;
                    int d = start + j * (around + 1) + i, c = d - 1, q = d - around - 1, o = q - 1;
                    tris.AddRange(new[] { o, q, d, o, d, c });
                }
            }
        }

        private void Draw(Sheet sheet)
        {
            var cloth = sheet.Cloth;
            int cols = sheet.U.Length, rows = sheet.V.Length, wide = HungCloth.Wide;
            // The cloth of one fold, and how deep it goes for the width that is left to it.
            const float share = 1f / HungCloth.Fullness;
            var deepest = 0.25f * cloth.Step * HungCloth.Cols / Pleats * HungCloth.Fullness;
            for (var r = 0; r < rows; r++)
            {
                var (j, a, b, c, d) = sheet.Down[r];
                int before = Mathf.Max(0, j - 1) * wide, here = j * wide, next = (j + 1) * wide, last = Mathf.Min(HungCloth.Rows, j + 2) * wide;
                var part = sheet.V[r] * HungCloth.Rows - j;
                var fall = sheet.V[r];
                for (var i = 0; i < wide; i++)
                {
                    sheet.Mid[i] = cloth.At[before + i] * a + cloth.At[here + i] * b + cloth.At[next + i] * c + cloth.At[last + i] * d;
                    sheet.MidOut[i] = Vector3.LerpUnclamped(cloth.Faces[here + i], cloth.Faces[next + i], part);
                }
                for (var i = 0; i < wide; i++)
                {
                    int p = Mathf.Max(0, i - 1), q = Mathf.Min(wide - 1, i + 1);
                    var width = (sheet.Mid[q] - sheet.Mid[p]).magnitude / ((q - p) * cloth.Step) * share;
                    var held = Mathf.Lerp(cloth.Pressed[here + i], cloth.Pressed[next + i], part);
                    sheet.MidDeep[i] = deepest * Mathf.Sqrt(Mathf.Max(0.02f, 1f - width * width)) * (1f - 0.62f * held);
                }

                // Between two rings the top of it hangs a little.
                var slack = 0.016f * Mathf.Exp(-fall * 13f);
                for (var k = 0; k < cols; k++)
                {
                    var (i, wa, wb, wc, wd) = sheet.Along[k];
                    ref var p0 = ref sheet.Mid[i > 0 ? i - 1 : 0];
                    ref var p1 = ref sheet.Mid[i];
                    ref var p2 = ref sheet.Mid[i + 1];
                    ref var p3 = ref sheet.Mid[i + 2 < wide ? i + 2 : wide - 1];
                    ref var o1 = ref sheet.MidOut[i];
                    ref var o2 = ref sheet.MidOut[i + 1];
                    var u = sheet.U[k];
                    float t = u * HungCloth.Cols - i, s = 1f - t, ox = o1.x * s + o2.x * t, oy = o1.y * s + o2.y * t, oz = o1.z * s + o2.z * t;
                    var out1 = (sheet.MidDeep[i] * s + sheet.MidDeep[i + 1] * t) * sheet.Fold[r * cols + k] / Mathf.Sqrt(ox * ox + oy * oy + oz * oz + 1e-9f);
                    ref var at = ref sheet.At[r * cols + k];
                    at.x = p0.x * wa + p1.x * wb + p2.x * wc + p3.x * wd + ox * out1;
                    at.y = p0.y * wa + p1.y * wb + p2.y * wc + p3.y * wd + oy * out1 - slack * sheet.Sag[k];
                    at.z = p0.z * wa + p1.z * wb + p2.z * wc + p3.z * wd + oz * out1;
                }
            }

            int n = sheet.First;
            for (var r = 0; r < rows; r++)
            {
                int up = sheet.RowBefore[r] * cols, down = sheet.RowAfter[r] * cols, row = r * cols;
                for (var k = 0; k < cols; k++)
                {
                    ref var e = ref sheet.At[row + sheet.ColAfter[k]];
                    ref var w = ref sheet.At[row + sheet.ColBefore[k]];
                    ref var d = ref sheet.At[down + k];
                    ref var a = ref sheet.At[up + k];
                    float ax = e.x - w.x, ay = e.y - w.y, az = e.z - w.z, bx = d.x - a.x, by = d.y - a.y, bz = d.z - a.z;
                    var normal = new Vector3(ay * bz - az * by, az * bx - ax * bz, ax * by - ay * bx);
                    var size = Mathf.Sqrt(normal.x * normal.x + normal.y * normal.y + normal.z * normal.z);
                    size = size > 1e-9f ? cloth.Side / size : 0f;
                    normal.x *= size;
                    normal.y *= size;
                    normal.z *= size;
                    var node = row + k;
                    sheet.Out[node] = normal;
                    _verts[n + node] = _verts[n + sheet.Nodes + node] = sheet.At[node];
                    _norms[n + node] = normal;
                    _norms[n + sheet.Nodes + node] = -normal;
                }
            }

            n = sheet.Rigid;
            foreach (var (ring, off, normal) in sheet.Rings)
            {
                _verts[n] = cloth.At[ring] + off;
                _norms[n++] = normal;
            }
            foreach (var (node, off, normal) in sheet.Drops)
            {
                // A tassel goes on from the cloth it hangs from, half way to the plumb.
                var up = ((sheet.At[node - cols * 2] - sheet.At[node]).normalized + Vector3.up).normalized;
                var side = Vector3.Cross(up, sheet.Out[node]).normalized;
                var front = Vector3.Cross(side, up);
                _verts[n] = sheet.At[node] + side * off.x + up * off.y + front * off.z;
                _norms[n++] = side * normal.x + front * normal.z;
            }
        }

        /// <summary>
        /// How far the view may stay behind somebody who came in through a curtain: at first it watches from outside how he parts
        /// it; as he goes on it follows him in, and the curtain closes behind it.
        /// </summary>
        internal static float Leash(Vector3 pivot, Vector3 back, float wanted)
        {
            foreach (var curtain in All)
            {
                if ((curtain.transform.position - pivot).sqrMagnitude > 16f) continue;
                Vector3 at = curtain.transform.InverseTransformPoint(pivot), way = curtain.transform.InverseTransformDirection(back);
                if (at.z > -0.6f || way.z < 0.05f) continue;
                var gone = -at.z / way.z;
                var x = at.x + way.x * gone;
                if (gone > wanted || Mathf.Abs(x) > Jamb + 0.25f) continue;
                wanted = Mathf.Lerp(wanted, Mathf.Max(1.90f, gone - 0.38f), Mathf.InverseLerp(1.2f, 1.7f, -at.z));
            }
            return wanted;
        }

        /// <summary>How far apart the two edges are at a height (m).</summary>
        internal float Gap(float y)
        {
            float Edge(HungCloth cloth)
            {
                var best = HungCloth.Cols;
                for (var k = HungCloth.Cols; k < HungCloth.Count; k += HungCloth.Wide)
                    if (Mathf.Abs(cloth.At[k].y - y) < Mathf.Abs(cloth.At[best].y - y)) best = k;
                return cloth.At[best].x;
            }
            return Edge(Right) - Edge(Left);
        }

        /// <summary>Distance from a line between two points of the world to the nearest thread (m).</summary>
        internal float Near(Vector3 a, Vector3 b)
        {
            a = transform.InverseTransformPoint(a);
            b = transform.InverseTransformPoint(b);
            var ab = b - a;
            var best = float.MaxValue;
            foreach (var sheet in _sheets)
                foreach (var p in sheet.Cloth.At)
                    best = Mathf.Min(best, (p - a - ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude)).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        // ------------------------------------------------------------------------------------------------ who goes through

        private void Limb(int id, Vector3 a, Vector3 b, float radius, float part)
        {
            a = transform.InverseTransformPoint(a);
            b = transform.InverseTransformPoint(b);
            _now[id] = (a, b);
            if (_count >= _limbs.Length || Mathf.Min(Mathf.Abs(a.z), Mathf.Abs(b.z)) > 1.9f && a.z * b.z > 0f) return;
            if (!_before.TryGetValue(id, out var was) || (was.a - a).sqrMagnitude > 1f) was = (a, b);
            _limbs[_count++] = new HungCloth.Limb { A = a, B = b, WasA = was.a, WasB = was.b, Radius = radius, Part = part };
        }

        /// <summary>How far through the doorway somebody is, as how much he parts the sheets. From: the side he came from.</summary>
        private float Through(int id, Vector3 at)
        {
            var speed = _feet.TryGetValue(id, out var was) ? Mathf.Min(9f, Mathf.Abs(at.z - was.z) / Mathf.Max(0.001f, Time.deltaTime)) : 0f;
            _feet[id] = (at.z, speed);
            if (Mathf.Abs(at.z) > 1.8f || Mathf.Abs(at.x) > 1.6f)
            {
                _came.Remove(id);
                return 0.25f;
            }
            if (!_came.TryGetValue(id, out var from)) _came[id] = from = at.z < 0f ? -1f : 1f;
            return HungCloth.Aside(at.z * from, speed);
        }

        private void Gather(RegionWorld world)
        {
            _count = 0;
            _now.Clear();
            // The posts of the doorway stand still.
            for (var s = -1; s <= 1; s += 2)
                _limbs[_count++] = Still(new Vector3(s * 0.972f, 0f, 0.080f), new Vector3(s * 0.972f, 2.05f, 0.080f), 0.040f);

            var hero = world.Motor;
            var here = transform.position;
            if (hero != null && (hero.transform.position - here).sqrMagnitude < 9f)
            {
                if (_body == null) _body = hero.GetComponentInChildren<CharacterRig>();
                if (_hands == null) _hands = hero.GetComponentInChildren<HeroPresenter>();
                var local = transform.InverseTransformPoint(hero.transform.position);
                var part = Through(1, local);
                if (_body != null && _body.Hips != null)
                {
                    var b = _body;
                    Limb(1, b.Hips.position, b.Chest.position, 0.185f, part);
                    Limb(2, b.Chest.position, b.Neck.position, 0.175f, part);
                    Limb(3, b.Head.position + b.Head.up * 0.04f, b.Head.position + b.Head.up * 0.13f, 0.135f, part);
                    Limb(4, b.ArmL.position, b.ElbowL.position, 0.070f, part);
                    Limb(5, b.ArmR.position, b.ElbowR.position, 0.070f, part);
                    Limb(6, b.ElbowL.position, b.WristL.position, 0.058f, part);
                    Limb(7, b.ElbowR.position, b.WristR.position, 0.058f, part);
                    Limb(8, b.WristL.position, b.FingersL.position + (b.FingersL.position - b.WristL.position) * 0.8f, 0.050f, part);
                    Limb(9, b.WristR.position, b.FingersR.position + (b.FingersR.position - b.WristR.position) * 0.8f, 0.050f, part);
                    Limb(10, b.LegL.position, b.KneeL.position, 0.105f, part);
                    Limb(11, b.LegR.position, b.KneeR.position, 0.105f, part);
                    Limb(12, b.KneeL.position, b.AnkleL.position, 0.080f, part);
                    Limb(13, b.KneeR.position, b.AnkleR.position, 0.080f, part);
                    Limb(14, b.AnkleL.position, b.ToesL.position, 0.065f, part);
                    Limb(15, b.AnkleR.position, b.ToesR.position, 0.065f, part);
                    // What he carries on his back.
                    Limb(16, b.Chest.position - b.Chest.forward * 0.10f, b.Hips.position - b.Hips.forward * 0.10f, 0.16f, part);
                    if (_hands != null && _hands.EquippedMesh != null && _hands.EquippedMesh.sharedMesh != null && _hands.EquippedMesh.gameObject.activeInHierarchy)
                    {
                        var box = _hands.EquippedMesh.sharedMesh.bounds;
                        var t = _hands.EquippedMesh.transform;
                        var e = box.extents;
                        var axis = e.x > e.y && e.x > e.z ? Vector3.right * e.x : e.y > e.z ? Vector3.up * e.y : Vector3.forward * e.z;
                        Limb(17, t.TransformPoint(box.center - axis), t.TransformPoint(box.center + axis), 0.030f, part);
                    }
                }
                else Limb(1, hero.transform.position + Vector3.up * 0.3f, hero.transform.position + Vector3.up * 1.4f, 0.26f, part);
            }

            var id = 100;
            var life = VillageLife.Current;
            if (life != null)
                foreach (var who in life.People)
                {
                    id++;
                    if (who != null && who.gameObject.activeInHierarchy && (who.transform.position - here).sqrMagnitude < 2.6f) Stranger(id, who.transform.position, 0.23f, 1.45f);
                }
            foreach (var enemy in EnemyBrain.Active)
                if (enemy != null && !enemy.IsFar && (enemy.transform.position - here).sqrMagnitude < 4f) Stranger(1000 + (enemy.GetHashCode() & 0xFFFFFF), enemy.transform.position, 0.26f, 1.2f);
            if (Courteous && _eye != null && (_eye.position - here).sqrMagnitude < 4f) Limb(99, _eye.position, _eye.position + _eye.forward * 0.75f, 0.21f, 1.2f);
        }

        private static HungCloth.Limb Still(Vector3 a, Vector3 b, float radius) => new HungCloth.Limb { A = a, B = b, WasA = a, WasB = b, Radius = radius };

        private void Stranger(int id, Vector3 foot, float radius, float high)
        {
            var part = Through(id, transform.InverseTransformPoint(foot));
            Limb(id, foot + Vector3.up * 0.25f, foot + Vector3.up * high, radius, part);
        }

        /// <summary>Whoever is in the doorway takes the rings along; and while he is seen from the other side they stay where he left them.</summary>
        private void Slide(RegionWorld world, float dt)
        {
            float left = Parted, right = Parted;
            var fast = false;
            foreach (var (id, spot) in _now)
                if (id == 1 || id >= 100)
                {
                    var speed = _feet.TryGetValue(id, out var step) ? step.speed : 0f;
                    fast |= speed > 3.5f;
                    HungCloth.Room(spot.a, speed, ref left, ref right);
                }
            var hero = world.Motor;
            var seen = false;
            if (Courteous && hero != null && _eye != null)
            {
                Vector3 from = transform.InverseTransformPoint(_eye.position), to = transform.InverseTransformPoint(hero.transform.position + Vector3.up * 1.15f);
                if (from.z * to.z < 0f && Mathf.Abs(to.z) < 5f && Mathf.Abs(from.z) < 6f)
                {
                    var t = from.z / (from.z - to.z);
                    var at = Vector3.Lerp(from, to, t);
                    if (Mathf.Abs(at.x) < 0.95f && at.y > 0f && at.y < High + 0.2f)
                    {
                        seen = true;
                        var x = Mathf.Clamp(at.x, -0.5f, 0.5f);
                        left = Mathf.Max(left, 0.43f - x);
                        right = Mathf.Max(right, 0.43f + x);
                    }
                }
            }
            // A blink of the view is no reason to start closing.
            _hold = seen ? 0.15f : _hold - dt;
            if (!seen && _hold > 0f)
            {
                left = Mathf.Max(left, Left.Open);
                right = Mathf.Max(right, Right.Open);
            }
            Left.Haste = Right.Haste = fast ? 22f : seen ? 15f : 8f;
            Left.Open = Mathf.Min(Left.Widest, left);
            Right.Open = Mathf.Min(Right.Widest, right);
        }

        private void LateUpdate()
        {
            var world = RegionWorld.Current;
            var dt = Time.deltaTime;
            if (world == null || dt <= 0f) return;
            if (_eye == null && Camera.main != null) _eye = Camera.main.transform;
            var here = transform.position;
            var hero = world.Motor;
            var near = _eye != null && (_eye.position - here).sqrMagnitude < Reach * Reach || hero != null && (hero.transform.position - here).sqrMagnitude < 36f;
            if (!near) return;
            var started = Time.realtimeSinceStartupAsDouble;
            _clock += dt;
            Gather(world);
            // With nobody at the door it only breathes: seen from afar, every other frame is enough.
            var calm = _count <= 2 && Left.Pace < 0.5f && Right.Pace < 0.5f;
            if (calm && _eye != null && (_eye.position - here).sqrMagnitude > 49f && _late <= 0f)
            {
                _late = dt;
                return;
            }
            dt += _late;
            _late = 0f;
            Slide(world, dt);
            // The wind that gets under the eave: little, in long breaths.
            var wind = Atmosphere.WindField.At(transform.position);
            var breath = Mathf.PerlinNoise(_clock * 0.31f, 4.7f) - 0.36f;
            var blows = transform.InverseTransformDirection(new Vector3(wind.x, 0f, wind.y));
            var air = new Vector3(blows.x * 0.05f, 0f, blows.z * 0.10f + 0.05f) * (breath * (0.8f + 2.2f * wind.z));
            HungCloth.Part(Left, Right);
            foreach (var sheet in _sheets)
            {
                var own = air * (1f + 0.35f * Mathf.Sin(_clock * 0.9f + sheet.Cloth.Side * 1.3f));
                sheet.Cloth.Advance(dt, _limbs, _count, own, calm);
            }
            _before.Clear();
            foreach (var (id, spot) in _now) _before[id] = spot;
            if (_shown.isVisible)
            {
                foreach (var sheet in _sheets) Draw(sheet);
                _mesh.SetVertices(_verts, 0, _verts.Length, Quietly);
                _mesh.SetNormals(_norms, 0, _norms.Length, Quietly);
            }
            Listen(dt);
            Cost = (float)((Time.realtimeSinceStartupAsDouble - started) * 1000.0);
        }

        private const UnityEngine.Rendering.MeshUpdateFlags Quietly = UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices;

        // ------------------------------------------------------------------------------------------------ what is heard

        /// <summary>The rub of heavy cloth on whoever goes through it, and the brass rings on the rail.</summary>
        private void Listen(float dt)
        {
            _heard -= dt;
            float rub = 0f, slide = 0f;
            foreach (var sheet in _sheets)
            {
                var cloth = sheet.Cloth;
                for (var k = HungCloth.Wide; k < HungCloth.Count; k += 3)
                    if (cloth.Pressed[k] > 0.97f) rub += Mathf.Min(4f, cloth.Speed[k].magnitude);
                for (var i = 2; i <= HungCloth.Cols; i += 2) slide = Mathf.Max(slide, Mathf.Abs(cloth.Speed[i].x));
            }
            _brushed = Mathf.Lerp(_brushed, Mathf.Clamp01(rub / 60f), 1f - Mathf.Exp(-12f * dt));
            if (_heard > 0f || _brushed < 0.10f) return;
            _turn++;
            Heard++;
            _heard = 0.30f;
            _voice.pitch = 1f + 0.07f * Mathf.Sin(_turn * 2.3f);
            _voice.PlayOneShot(_swishes[_turn % _swishes.Length], 0.20f + 0.42f * _brushed);
            if (slide > 0.45f) _voice.PlayOneShot(_rings[_turn % _rings.Length], 0.05f + 0.08f * Mathf.Clamp01(slide / 2f));
        }

        /// <summary>Velvet on cloth: a low, soft breath without any crackle.</summary>
        private static AudioClip Swish(int index)
        {
            const int rate = 32000;
            var length = 0.46f + 0.05f * index;
            var data = new float[(int)(rate * length)];
            var random = new System.Random(4211 + index * 53);
            float low = 0f, lower = 0f, body = 0f, swell = 0f, peak = 0.001f, crest = 0.12f + 0.02f * index;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)rate;
                var n = (float)random.NextDouble() * 2f - 1f;
                low += (n - low) * 0.20f;
                lower += (low - lower) * 0.30f;
                body += (lower - body) * 0.02f;
                swell += ((float)random.NextDouble() - 0.5f - swell) * 0.0009f;
                var shape = t < crest ? Mathf.SmoothStep(0f, 1f, t / crest) : Mathf.Exp(-(t - crest) * 7.5f);
                data[i] = (lower - body) * shape * (0.8f + 6f * swell) * Mathf.Clamp01((length - t) * 18f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            for (var i = 0; i < data.Length; i++) data[i] *= 0.8f / peak;
            var clip = AudioClip.Create("Cortina " + index, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A few light brass rings touching each other.</summary>
        private static AudioClip Clink(int index)
        {
            const int rate = 32000;
            var data = new float[(int)(rate * 0.42f)];
            var random = new System.Random(917 + index * 31);
            for (var ring = 0; ring < 5; ring++)
            {
                var start = (int)(rate * (0.01f + 0.17f * (float)random.NextDouble()));
                float pitch = 2500f + 1900f * (float)random.NextDouble(), loud = 0.25f + 0.5f * (float)random.NextDouble();
                for (var i = start; i < data.Length; i++)
                {
                    var t = (i - start) / (float)rate;
                    data[i] += loud * Mathf.Exp(-t * 34f) * (Mathf.Sin(t * pitch * 6.2832f) + 0.45f * Mathf.Sin(t * pitch * 2.71f * 6.2832f) * Mathf.Exp(-t * 40f)) * Mathf.Clamp01(t * 1800f);
                }
            }
            var peak = 0.001f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (var i = 0; i < data.Length; i++) data[i] *= 0.7f / peak * Mathf.Clamp01((data.Length - i) / 1600f);
            var clip = AudioClip.Create("Argolas " + index, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
