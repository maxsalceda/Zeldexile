using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The sea of a region: its sheet of water (Sea.shader) and what anyone may ask of it, with the same waves
    /// (<see cref="SeaWaves"/>). Cells of 1.25 m where the waves break and run up the sand, 5 m further out, in tiles that
    /// the camera can leave out. At the border of the region every wave has died and the sheet is flat at the level of the
    /// sea: SeaHorizon goes on from there with the same material.
    /// </summary>
    internal sealed class SeaSurface
    {
        private const float Coarse = 5f, Tile = 200f, FineOut = 54f, Ashore = -13f;
        private const int Split = 4;
        // Highest ground that the water can still reach, over its own level.
        private const float Reach = 0.75f;

        private readonly HeightField _field;
        private readonly Vector3 _origin;

        internal SeaSurface(HeightField field, Vector3 origin)
        {
            _field = field;
            _origin = origin;
        }

        /// <summary>Height of the surface over the still water at a world place.</summary>
        internal float WaveAt(float x, float z)
        {
            float u = x - _origin.x, v = z - _origin.z;
            Shore(u, v, out var off, out var rock, out var stream);
            return SeaWaves.Height(x, z, off, Swell(u, v, off, stream), rock, Time.timeSinceLevelLoad);
        }

        /// <summary>There is sea at this place: low ground behind the beach is not under water just for being low.</summary>
        internal bool Holds(float x, float z)
        {
            Shore(x - _origin.x, z - _origin.z, out var off, out _, out _);
            return off > Ashore;
        }

        /// <summary>The waves die before the border, and are weaker in the mouth of a river.</summary>
        private float Swell(float u, float v, float off, float stream)
        {
            var border = Mathf.Min(Mathf.Min(u, _field.Data.sizeU - u), v);
            var mouth = (1f - RegionMath.SmoothStep(-1f, 9f, stream)) * RegionMath.SmoothStep(26f, 4f, off);
            return SeaWaves.Calm(border) * (1f - 0.65f * mouth);
        }

        private void Shore(float u, float v, out float off, out float rock, out float stream)
        {
            var gu = Mathf.Clamp(u / _field.Cell, 0f, _field.CountU - 1.001f);
            var gv = Mathf.Clamp(v / _field.Cell, 0f, _field.CountV - 1.001f);
            int i = (int)gu, j = (int)gv;
            float fu = gu - i, fv = gv - j;
            ref var a = ref _field.At(i, j);
            ref var b = ref _field.At(i + 1, j);
            ref var c = ref _field.At(i, j + 1);
            ref var d = ref _field.At(i + 1, j + 1);
            float Mix(float p, float q, float r, float s) => Mathf.Lerp(Mathf.Lerp(p, q, fu), Mathf.Lerp(r, s, fu), fv);
            off = -Mix(a.LakeDistance, b.LakeDistance, c.LakeDistance, d.LakeDistance);
            rock = Mix(a.RockyShore, b.RockyShore, c.RockyShore, d.RockyShore);
            stream = Mix(Mathf.Clamp(a.StreamDistance, -10f, 20f), Mathf.Clamp(b.StreamDistance, -10f, 20f), Mathf.Clamp(c.StreamDistance, -10f, 20f), Mathf.Clamp(d.StreamDistance, -10f, 20f));
        }

        /// <summary>In the mouth of a river its water gives way to the sea little by little: 0 all river, 1 all sea.</summary>
        internal static float GivenByRiver(float off) => RegionMath.SmoothStep(-10f, 4f, off);

        /// <summary>Where the bed is a meadow of seagrass, 0 to 1. LakeBed plants it, and from above the water is darker there.</summary>
        internal static float Meadow(float u, float v, float depth, float rock, int seed)
        {
            var patch = 0.5f + 0.5f * RegionMath.Fbm(u * 0.021f, v * 0.021f, seed + 821, 3);
            return RegionMath.SmoothStep(0.54f, 0.62f, patch) * RegionMath.SmoothStep(2.3f, 3.2f, depth) * (1f - RegionMath.SmoothStep(9f, 13f, depth)) * (1f - 0.8f * rock);
        }

        // ---------------------------------------------------------------- the sheet

        private sealed class Sheet
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Beds = new List<Vector3>();
            public readonly List<Vector4> Coasts = new List<Vector4>();
            public readonly List<Vector2> Seaward = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            public readonly Dictionary<(int, int), int> Index = new Dictionary<(int, int), int>();
        }

        internal GameObject Build(Transform root, string name, Material material)
        {
            var sea = new GameObject(name);
            sea.transform.SetParent(root, false);
            sea.transform.position = _origin;
            var data = _field.Data;
            int nu = Mathf.RoundToInt(data.sizeU / Coarse), nv = Mathf.RoundToInt(data.sizeV / Coarse), side = Mathf.RoundToInt(Tile / Coarse);
            // 0 no water, 1 one large cell, 2 split.
            var kind = new byte[nu, nv];
            System.Threading.Tasks.Parallel.For(0, nv, z =>
            {
                for (var x = 0; x < nu; x++)
                {
                    float most = float.MinValue, least = float.MaxValue;
                    for (var k = 0; k < 9; k++)
                    {
                        Shore((x + k % 3 * 0.5f) * Coarse, (z + k / 3 * 0.5f) * Coarse, out var off, out _, out _);
                        most = Mathf.Max(most, off);
                        least = Mathf.Min(least, off);
                    }
                    kind[x, z] = most < Ashore ? (byte)0 : least < FineOut ? (byte)2 : (byte)1;
                }
            });
            byte Kind(int x, int z) => x < 0 || z < 0 || x >= nu || z >= nv ? (byte)0 : kind[x, z];

            int across = (nu + side - 1) / side, along = (nv + side - 1) / side;
            var sheets = new Sheet[across * along];
            System.Threading.Tasks.Parallel.For(0, sheets.Length, n =>
            {
                int tx = n % across, tz = n / across;
                var sheet = sheets[n] = new Sheet();
                for (var z = tz * side; z < Mathf.Min(nv, (tz + 1) * side); z++)
                for (var x = tx * side; x < Mathf.Min(nu, (tx + 1) * side); x++)
                {
                    if (kind[x, z] == 0) continue;
                    int i = x * Split, j = z * Split;
                    if (kind[x, z] == 2)
                    {
                        for (var b = 0; b < Split; b++)
                        for (var a = 0; a < Split; a++)
                            if (Wet(i + a, j + b)) Quad(sheet, i + a, j + b, 1);
                        continue;
                    }

                    bool south = Kind(x, z - 1) == 2, north = Kind(x, z + 1) == 2, west = Kind(x - 1, z) == 2, east = Kind(x + 1, z) == 2;
                    if (!south && !north && !west && !east) Quad(sheet, i, j, Split);
                    else Fan(sheet, i, j, south, east, north, west);
                }
            });

            for (var n = 0; n < sheets.Length; n++)
            {
                var sheet = sheets[n];
                if (sheet.Triangles.Count == 0) continue;
                var mesh = RegionAssets.Own(root.gameObject, new Mesh { name = name });
                if (sheet.Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(sheet.Vertices);
                mesh.SetUVs(0, sheet.Beds);
                mesh.SetUVs(1, sheet.Coasts);
                mesh.SetUVs(2, sheet.Seaward);
                mesh.SetTriangles(sheet.Triangles, 0);
                mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.up * 2f);
                mesh.UploadMeshData(true);
                var go = new GameObject($"{name} {n % across}_{n / across}");
                go.transform.SetParent(sea.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            return sea;
        }

        private bool Wet(int i, int j)
        {
            const float cell = Coarse / Split;
            var low = float.MaxValue;
            for (var k = 0; k < 4; k++) low = Mathf.Min(low, _field.Height((i + (k & 1)) * cell, (j + (k >> 1)) * cell));
            if (low > Reach) return false;
            Shore((i + 0.5f) * cell, (j + 0.5f) * cell, out var off, out _, out var stream);
            // The bed of a river stays below the sea for a while: that is the river's own water.
            return off > Ashore && (off > -11f || stream > 3f);
        }

        private int Corner(Sheet sheet, int i, int j)
        {
            if (sheet.Index.TryGetValue((i, j), out var k)) return k;
            const float cell = Coarse / Split;
            float u = i * cell, v = j * cell;
            var data = _field.Data;
            Shore(u, v, out var off, out var rock, out var stream);
            var depth = -_field.Height(u, v);
            float East(float d) { Shore(u + d, v, out var o, out _, out _); return o; }
            float North(float d) { Shore(u, v + d, out var o, out _, out _); return o; }
            var bedU = (_field.Height(u + 1.5f, v) - _field.Height(u - 1.5f, v)) / 3f;
            var bedV = (_field.Height(u, v + 1.5f) - _field.Height(u, v - 1.5f)) / 3f;
            var river = 1f - RegionMath.SmoothStep(4f, 7f, stream);
            k = sheet.Vertices.Count;
            sheet.Vertices.Add(new Vector3(u, 0f, v));
            sheet.Beds.Add(new Vector3(depth, Mathf.Sqrt(bedU * bedU + bedV * bedV), 1f - river * (1f - GivenByRiver(off))));
            sheet.Coasts.Add(new Vector4(Mathf.Max(0f, SeaWaves.Coast - off), Swell(u, v, off, stream), rock, Meadow(u, v, depth, rock, data.seed) * SeaWaves.Calm(Mathf.Min(Mathf.Min(u, data.sizeU - u), v))));
            sheet.Seaward.Add(new Vector2(East(2f) - East(-2f), North(2f) - North(-2f)) / 4f);
            sheet.Index[(i, j)] = k;
            return k;
        }

        private void Quad(Sheet sheet, int i, int j, int step)
        {
            int a = Corner(sheet, i, j), b = Corner(sheet, i, j + step), c = Corner(sheet, i + step, j + step), d = Corner(sheet, i + step, j);
            // Alternating diagonals: no grain in one direction.
            if (((i / step + j / step) & 1) == 0) Add(sheet, a, b, c, a, c, d);
            else Add(sheet, a, b, d, b, c, d);
        }

        /// <summary>A large cell beside split ones: its edge takes their corners, so no crack opens between the two.</summary>
        private void Fan(Sheet sheet, int i, int j, bool south, bool east, bool north, bool west)
        {
            var rim = new List<int>();
            void Edge(int x, int z, int dx, int dz, bool split)
            {
                for (var s = 0; s < (split ? Split : 1); s++) rim.Add(Corner(sheet, x + dx * s, z + dz * s));
            }
            Edge(i, j, 0, 1, west);
            Edge(i, j + Split, 1, 0, north);
            Edge(i + Split, j + Split, 0, -1, east);
            Edge(i + Split, j, -1, 0, south);
            var middle = Corner(sheet, i + Split / 2, j + Split / 2);
            for (var s = 0; s < rim.Count; s++)
            {
                sheet.Triangles.Add(middle);
                sheet.Triangles.Add(rim[s]);
                sheet.Triangles.Add(rim[(s + 1) % rim.Count]);
            }
        }

        private static void Add(Sheet sheet, int a, int b, int c, int d, int e, int f)
        {
            var list = sheet.Triangles;
            list.Add(a); list.Add(b); list.Add(c); list.Add(d); list.Add(e); list.Add(f);
        }
    }
}
