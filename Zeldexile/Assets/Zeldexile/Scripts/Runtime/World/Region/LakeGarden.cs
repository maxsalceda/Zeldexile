using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>Rooted cattails on the shelf and small rafts of flowering water lilies.</summary>
    public static class LakeGarden
    {
        private const float Circle = 2f * Mathf.PI;

        public static void Build(RegionWorld world)
        {
            var lake = world.Water?.LakeSurface;
            // Cattails and water lilies want fresh water.
            if (lake == null || world.Data.lake.sea) return;
            var cattails = world.Nature.AddKind(new InstancedNature.Kind
            {
                Name = "taboa", Near = Cattail(false), Far = Cattail(true),
                Outline = false, CastShadows = false, LodDistance = 41f, DrawDistance = 132f
            });
            var sectors = new Dictionary<(int, int), Builder>();
            var field = world.Field;
            // One potential colony per two terrain cells in the valley. Keep its
            // neighbours apart across sector boundaries as well as within a raft.
            var occupied = new Dictionary<(int, int), P2>();
            int seed = world.Data.seed + 306;
            for (int z = 0; z * 5 < field.Data.sizeV; z++)
            for (int x = 0; x * 5 < field.Data.sizeU; x++)
            {
                float Roll(int n) => RegionMath.Hash01(seed, x, z, n);
                float u = x * 5 + 1f + Roll(0) * 3f, v = z * 5 + 1f + Roll(1) * 3f;
                ref var sample = ref field.Nearest(u, v);
                if (sample.Water != WaterKind.Lake || sample.RockyShore > 0.55f) continue;
                float chance = 0.14f + 0.56f * sample.Reeds + 0.10f * sample.WoodedShore;
                if (Roll(2) > chance) continue;
                float depth = -field.Height(u, v);
                if (depth < 0.17f || depth > 1.03f) continue;

                float turn = Roll(3) * Circle;
                int count = 9 + (int)(8f * Roll(4) + 5f * sample.Reeds);
                for (int i = 0; i < count; i++)
                {
                    int k = 5 + 6 * i;
                    float angle = turn + 2.4f * i + 0.25f * Roll(k);
                    float r = Mathf.Sqrt(i) * (0.67f + 0.21f * Roll(k + 1));
                    var p = new P2(u + Mathf.Cos(angle) * r, v + Mathf.Sin(angle) * r);
                    if (!field.Contains(p.u, p.v)) continue;
                    ref var s = ref field.Nearest(p.u, p.v);
                    if (s.Water != WaterKind.Lake || s.StreamDistance < 5f || s.PathDistance < 4f ||
                        s.LakeDistance > -1.4f || s.RockyShore > 0.6f) continue;
                    float water = -field.Height(p.u, p.v);
                    if (water < 0.16f || water > 1.12f || field.NormalY(p.u, p.v) < 0.97f) continue;
                    bool rooted = water < 0.54f && depth < 0.42f && (i < 5 || Roll(k + 2) < 0.28f);
                    if ((!rooted && water < 0.24f) || !Reserve(occupied, p)) continue;
                    float yaw = Roll(k + 3) * 360f;
                    if (rooted)
                    {
                        var pos = world.Origin + new Vector3(p.u, -water, p.v);
                        float size = 0.74f + Roll(k + 4) * 0.43f;
                        var matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * size);
                        world.Nature.Add(cattails, matrix, 1.1f * size);
                    }
                    else
                    {
                        var key = ((int)(p.u / 32f), (int)(p.v / 32f));
                        if (!sectors.TryGetValue(key, out var b)) sectors[key] = b = new Builder();
                        var centre = new Vector3(p.u, 0f, p.v);
                        float size = 0.22f + 0.17f * Roll(k + 4);
                        bool flower = size > 0.28f && Roll(k + 5) < 0.27f;
                        Lily(b, centre, size, yaw * Mathf.Deg2Rad, flower);
                    }
                }
            }
            if (sectors.Count == 0) return;
            var material = FloatingMaterial(lake);
            foreach (var b in sectors.Values) BuildSector(lake.transform, material, b);
        }

        private static bool Reserve(Dictionary<(int, int), P2> occupied, P2 p)
        {
            int x = (int)p.u, z = (int)p.v;
            if (occupied.ContainsKey((x, z))) return false;
            for (int i = x - 1; i <= x + 1; i++)
            for (int j = z - 1; j <= z + 1; j++)
                if (occupied.TryGetValue((i, j), out var q) && P2.Distance(p, q) < 0.85f) return false;
            occupied[(x, z)] = p;
            return true;
        }

        private static Vector3 Ray(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));

        private static void Triangle(Builder b, int a, int c, int d)
        {
            b.Triangles.Add(a);
            b.Triangles.Add(c);
            b.Triangles.Add(d);
        }

        // Leaves fold down either side of a light rib. Their roots stay below
        // the bed while the shared foliage shader bends the tips in the gusts.
        private static Mesh Cattail(bool far)
        {
            var b = new Builder();
            int rows = far ? 2 : 5;
            int cols = far ? 2 : 3;
            var baseTint = new Color(0.06f, 0.29f, 0.19f, 0f);
            for (int i = 0; i < (far ? 7 : 12); i++)
            {
                var dir = Ray(i * 2.4f);
                var side = Vector3.Cross(dir, Vector3.up);
                float height = 0.89f + RegionMath.Hash01(537, i) * 0.8f;
                float bend = 0.45f + (1.3f - height) * 0.53f;
                var light = Color.Lerp(new Color(0.35f, 0.73f, 0.28f), new Color(0.78f, 0.86f, 0.27f), i % 4 * 0.29f);
                for (int j = 0; j <= rows; j++)
                {
                    float t = (float)j / rows;
                    var stem = dir * (0.03f + bend * t * t) + Vector3.up * (height * t - 0.08f - 0.29f * bend * t * t * t);
                    float width = (far ? 0.058f : 0.041f) * (1.0f - 0.97f * t * t);
                    for (int col = 0; col < cols; col++)
                    {
                        float s = 2f * col / (cols - 1) - 1f;
                        var point = stem + (side * s - dir * (1f - Mathf.Abs(s)) * 0.5f) * width;
                        var normal = (dir + Vector3.up * (0.28f + t) + side * s * 0.55f).normalized;
                        var tint = Color.Lerp(baseTint, light, t) * (1.1f - Mathf.Abs(s) * 0.17f);
                        tint.a = t * t;
                        int a = b.Add(point, normal, tint, Vector4.zero);
                        if (j == 0 || col == 0) continue;
                        Triangle(b, a - cols - 1, a - cols, a);
                        Triangle(b, a - cols - 1, a, a - 1);
                        Triangle(b, a - cols - 1, a, a - cols);
                        Triangle(b, a - cols - 1, a - 1, a);
                    }
                }
            }
            for (int i = 0; i < 2; i++)
            {
                float h = 1.67f - 0.27f * i;
                var lean = Ray(2.71f * i) * (0.12f + 0.12f * i);
                int sides = far ? 4 : 7;
                var stalk = new Color(0.59f, 0.68f, 0.26f);
                var brown = new Color(0.45f, 0.18f, 0.086f);
                var amber = new Color(0.74f, 0.38f, 0.15f);
                Ring(-0.09f, 0.023f, baseTint, false);
                Ring(h - 0.04f, 0.014f, stalk);
                Ring(h, 0.049f, brown * 0.74f);
                Ring(h + 0.26f, 0.043f, Color.Lerp(brown, amber, 0.34f));
                Ring(h + 0.302f, 0.010f, amber);
                if (!far) Ring(h + 0.39f, 0.002f, new Color(0.97f, 0.76f, 0.32f));

                void Ring(float y, float width, Color colour, bool connect = true)
                {
                    int start = b.Vertices.Count;
                    var centre = Vector3.up * y + lean * (0.2f + 0.8f * y / h);
                    colour.a = Mathf.Clamp01(y / (h + 0.3f));
                    for (int j = 0; j < sides; j++)
                    {
                        var n = Ray(j * Circle / sides);
                        b.Add(centre + n * width, (n + Vector3.up * 0.26f).normalized, colour, Vector4.zero);
                        if (!connect) continue;
                        int a = start + j, c = start + (j + 1) % sides;
                        Triangle(b, a - sides, a, c);
                        Triangle(b, a - sides, c, c - sides);
                    }
                }
            }
            return StylizedTree.Finish(b, far ? "taboa_lod" : "taboa");
        }

        // The central notch is a real opening. Alternating facets form radial
        // veins, with a fine yellow rim around the slightly cupped waxy leaf.
        private static void Lily(Builder b, Vector3 centre, float r, float angle, bool flower)
        {
            var anchor = new Vector2(centre.x, centre.z);
            int Add(Vector3 p, Vector3 n, Color c) => b.Add(centre + p, n, c, Vector4.zero, anchor);
            var green = Color.Lerp(new Color(0.10f, 0.56f, 0.32f), new Color(0.50f, 0.75f, 0.19f), angle / Circle);
            var rim = Color.Lerp(green, new Color(0.84f, 0.92f, 0.34f), 0.53f);
            int hub = Add(Vector3.up * 0.013f, Vector3.up, green * (flower ? 0.43f : 0.68f));
            const int edges = 24;
            for (int j = 0; j <= edges; j++)
            {
                float a = angle + (Circle - 0.43f) * j / edges;
                var ray = Ray(a);
                var radial = ray * (r * (0.94f + 0.05f * Mathf.Sin(a * 3f + angle)));
                float lip = 0.025f + 0.008f * Mathf.Sin(5f * a);
                var n = (Vector3.up - ray * 0.14f).normalized;
                int k = Add(radial * 0.91f + Vector3.up * (lip - 0.004f), n, green * (j % 3 == 0 ? 1.15f : 0.95f));
                Add(radial + Vector3.up * lip, n, rim);
                if (j == 0) continue;
                Triangle(b, hub, k, k - 2);
                Triangle(b, k, k + 1, k - 2);
                Triangle(b, k - 2, k + 1, k - 1);
            }
            if (!flower) return;

            // Two staggered whorls of folded petals around a golden seed head.
            var basePink = new Color(0.88f, 0.17f, 0.42f);
            var tip = Color.Lerp(new Color(1f, 0.58f, 0.76f), new Color(1f, 0.99f, 0.90f), Mathf.Abs(Mathf.Sin(angle)));
            var core = Vector3.up * 0.027f;
            for (int j = 0; j < 16; j++)
            {
                bool inner = j >= 9;
                var dir = Ray(angle + (inner ? (j - 8.5f) / 7f : j / 9f) * Circle);
                var wing = Vector3.Cross(dir, Vector3.up) * (r * (inner ? 0.12f : 0.15f));
                var normal = (Vector3.up - dir * (inner ? 0.93f : 0.44f)).normalized;
                var reach = dir * (r * (inner ? 0.34f : 0.59f));
                var rise = Vector3.up * (r * (inner ? 0.48f : 0.31f));
                var mid = core + reach * 0.62f + rise * 0.37f;
                var pink = Color.Lerp(basePink, tip, inner ? 0.76f : 0.57f);
                int a = Add(core, normal, basePink);
                int l = Add(mid - wing, (normal - dir * 0.34f).normalized, pink);
                int c = Add(mid - Vector3.up * 0.018f, normal, tip);
                int h = Add(mid + wing, (normal + dir * 0.34f).normalized, pink);
                int end = Add(core + reach + rise, normal, tip);
                Triangle(b, a, l, c);
                Triangle(b, a, c, h);
                Triangle(b, l, end, c);
                Triangle(b, c, end, h);
            }
            int heart = Add(core + Vector3.up * (r * 0.29f), Vector3.up, new Color(1f, 0.94f, 0.28f));
            for (int j = 0; j <= 9; j++)
            {
                var dir = Ray(j * Circle / 9);
                int k = Add(core + (dir * 0.16f + Vector3.up * 0.18f) * r, Vector3.up, new Color(1f, 0.58f, 0.06f));
                if (j == 0) continue;
                Triangle(b, heart, k, k - 1);
                Triangle(b, hub, k - 1, k);
            }
        }

        private static Material FloatingMaterial(GameObject lake)
        {
            var source = lake.GetComponent<MeshRenderer>().sharedMaterial;
            var material = RegionAssets.Own(lake, new Material(Shader.Find("Zeldexile/WaterLily")));
            var corner = lake.transform.position + lake.GetComponent<MeshFilter>().sharedMesh.bounds.min;
            material.SetVector("_LakeGrid", new Vector4(corner.x, corner.z, 3f, 0f));
            material.SetVector("_Waves", new Vector4(source.GetFloat("_WaveHeight"),
                source.GetFloat("_WaveScale"), source.GetFloat("_WaveSpeed"), 0f));
            return material;
        }

        // A single opaque draw per visible sector. The lake holds the only
        // water volume; all geometry in this pass is purely visual.
        private static void BuildSector(Transform lake, Material material, Builder b)
        {
            var mesh = new Mesh { name = "Nenúfares" };
            if (b.Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(b.Vertices);
            mesh.SetNormals(b.Normals);
            mesh.SetColors(b.Colors);
            mesh.SetUVs(0, b.Marks);
            mesh.SetTriangles(b.Triangles, 0);
            var bounds = mesh.bounds;
            bounds.Expand(0.6f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(lake, false);
            go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(lake.gameObject, mesh);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.018f, new Renderer[] { renderer }) });
            lod.localReferencePoint = bounds.center;
            lod.size = 2f;
        }
    }
}
