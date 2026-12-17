using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Horizon around a region: a coarse, non-walkable ring of land that continues the region's edges and rises
    /// into distant hills and mountains, plus scattered low-detail trees near the edges. Purely visual and kept apart
    /// from the playable ground ("Cenário distante"): delete or replace it when a neighbor region is built.
    /// It is not part of the region's area.
    /// </summary>
    public static class FarScenery
    {
        public const float Reach = 1700f;
        private const float Cell = 25f;

        public static GameObject Build(Transform parent, HeightField field, InstancedNature nature, InstancedNature.Kind[] trees)
        {
            var data = field.Data;
            var root = new GameObject("Cenário distante");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(data.originX, data.lakeLevel, data.originZ);

            var n = Mathf.CeilToInt((data.sizeU + 2f * Reach) / Cell);
            var m = Mathf.CeilToInt((data.sizeV + 2f * Reach) / Cell);
            var count = (n + 1) * (m + 1);
            var vertices = new List<Vector3>(count);
            var colors = new List<Color32>(count);
            var triangles = new List<int>(n * m * 6);
            var heights = new float[n + 1, m + 1];
            System.Threading.Tasks.Parallel.For(0, n + 1, i =>
            {
                for (var j = 0; j <= m; j++)
                    heights[i, j] = Height(field, -Reach + i * Cell, -Reach + j * Cell);
            });

            // Shared corners with smooth normals: ranges read as big soft masses with crisp ridges.
            for (var j = 0; j <= m; j++)
            for (var i = 0; i <= n; i++)
            {
                var p = new Vector3(-Reach + i * Cell, heights[i, j], -Reach + j * Cell);
                var east = heights[Mathf.Min(n, i + 1), j];
                var west = heights[Mathf.Max(0, i - 1), j];
                var north = heights[i, Mathf.Min(m, j + 1)];
                var south = heights[i, Mathf.Max(0, j - 1)];
                var dx = (east - west) / (2f * Cell);
                var dz = (north - south) / (2f * Cell);
                var relief = (p.y - 0.25f * (east + west + north + south)) / Cell;
                vertices.Add(p);
                colors.Add(Tint(p, new Vector3(-dx, 1f, -dz).normalized.y, relief));
            }

            for (var i = 0; i < n; i++)
            for (var j = 0; j < m; j++)
            {
                var u = -Reach + i * Cell;
                var v = -Reach + j * Cell;
                // Leave the region itself (its own terrain is there), with a one-cell tuck under its edge.
                if (u >= Cell && v >= Cell && u + Cell <= data.sizeU - Cell && v + Cell <= data.sizeV - Cell) continue;
                var a = j * (n + 1) + i;
                var b = (j + 1) * (n + 1) + i;
                var c = (j + 1) * (n + 1) + i + 1;
                var d = j * (n + 1) + i + 1;
                if (MainDiagonal(heights, i, j))
                {
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(a); triangles.Add(c); triangles.Add(d);
                }
                else
                {
                    triangles.Add(a); triangles.Add(b); triangles.Add(d);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }

            var mesh = RegionAssets.Own(root, new Mesh { name = "Horizonte" });
            if (count >= 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Zeldexile/Horizon");
            if (shader != null && shader.isSupported)
            {
                var material = RegionAssets.Own(root, new Material(shader) { name = "Cordilheiras" });
                material.SetFloat("_LakeLevel", data.lakeLevel);
                r.sharedMaterial = material;
            }
            else r.sharedMaterial = Palette.Solid(Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (trees != null && trees.Length > 0 && nature != null)
                Groves(field, heights, nature, trees, root, r.sharedMaterial);

            return root;
        }

        // Beyond the shadow cascade a single trunk is smaller than a pixel. Use
        // stands of related trees and bake their shared ground shade onto the hills.
        private static void Groves(HeightField field, float[,] heights, InstancedNature nature,
            InstancedNature.Kind[] trees, GameObject root, Material material)
        {
            var origin = root.transform.position;
            const int resolution = 1024;
            const float border = 320f;
            var data = field.Data;
            var extent = Mathf.Max(data.sizeU, data.sizeV) + 2f * border;
            var pixelScale = resolution / extent;
            var shade = new byte[resolution * resolution];
            for (var k = 0; k < 455; k++)
            {
                var u = -272f + RegionMath.Hash01(data.seed, 77, k, 1) * (data.sizeU + 544f);
                var v = -272f + RegionMath.Hash01(data.seed, 77, k, 2) * (data.sizeV + 544f);
                var outside = Mathf.Max(Mathf.Max(-u, u - data.sizeU), Mathf.Max(-v, v - data.sizeV));
                if (outside < 21f) continue;
                var forest = RegionMath.Fbm(u / 157f, v / 157f, data.seed + 5, 2);
                if (forest < -0.14f + outside / 1250f) continue;
                var center = SurfaceHeight(heights, u, v, out var grade);
                if (grade > 0.46f || center > 111f) continue;

                var conifers = trees.Length == 3 &&
                    RegionMath.Hash01(data.seed, 77, k, 3) < Mathf.Lerp(0.14f, 0.78f, Mathf.InverseLerp(38f, 107f, center));
                var count = 4 + Mathf.FloorToInt(4f * RegionMath.Hash01(data.seed, 77, k, 4));
                var rotation = 6.283f * RegionMath.Hash01(data.seed, 77, k, 5);
                var size = Mathf.Lerp(1.06f, 0.83f, outside / 272f);
                for (var j = 0; j < count; j++)
                {
                    var angle = rotation + 2.4f * j + 0.37f * RegionMath.Hash01(data.seed, k, j, 6);
                    var radius = Mathf.Sqrt(j) * (conifers ? 4.2f : 7.1f);
                    var x = u + radius * Mathf.Cos(angle);
                    var z = v + radius * Mathf.Sin(angle);
                    var y = SurfaceHeight(heights, x, z, out var slope);
                    if (slope > 0.56f) continue;
                    var kind = conifers ? trees[2] : trees[(k + j) % Mathf.Min(2, trees.Length)];
                    var s = size * (1.18f - 0.042f * j + 0.26f * RegionMath.Hash01(data.seed, k, j, 7));
                    var position = origin + new Vector3(x, y - s * (0.48f + 0.5f * slope), z);
                    nature.Add(kind, Matrix4x4.TRS(position, Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f),
                        Vector3.one * s), 10f * s);
                    var px = (x + border) * pixelScale - 0.5f;
                    var pz = (z + border) * pixelScale - 0.5f;
                    var r = (conifers ? 5.6f : 8.8f) * s * pixelScale;
                    for (var b = Mathf.CeilToInt(pz - r); b <= pz + r; b++)
                    for (var a = Mathf.CeilToInt(px - r); a <= px + r; a++)
                    {
                        if ((uint)a >= resolution || (uint)b >= resolution) continue;
                        var t = 1f - ((a - px) * (a - px) + (b - pz) * (b - pz)) / (r * r);
                        if (t <= 0f) continue;
                        var index = b * resolution + a;
                        shade[index] = (byte)Mathf.Max(shade[index], t * t * 255f);
                    }
                }
            }

            if (!material.HasProperty("_Groves")) return;
            var map = new Texture2D(resolution, resolution, TextureFormat.R8, true, true)
            {
                name = "Sombra dos bosques",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            map.SetPixelData(shade, 0);
            map.Apply(true, true);
            material.SetTexture("_Groves", RegionAssets.Own(root, map));
            material.SetVector("_GroveUV", new Vector4(border - origin.x, border - origin.z, 1f / extent, 0f));
        }

        // Split along the shorter diagonal so both triangles tend to follow a ridge.
        private static bool MainDiagonal(float[,] h, int i, int j) =>
            Mathf.Abs(h[i, j] - h[i + 1, j + 1]) <= Mathf.Abs(h[i + 1, j] - h[i, j + 1]);

        // Plant the trunk on the actual triangle, not on a finer sample of the noise.
        private static float SurfaceHeight(float[,] h, float u, float v, out float slope)
        {
            var x = (u + Reach) / Cell;
            var z = (v + Reach) / Cell;
            var i = Mathf.FloorToInt(x);
            var j = Mathf.FloorToInt(z);
            x -= i;
            z -= j;
            var a = h[i, j];
            var b = h[i, j + 1];
            var c = h[i + 1, j + 1];
            var d = h[i + 1, j];
            var dx = d - a;
            var dz = b - a;
            if (MainDiagonal(h, i, j))
            {
                if (z > x) dx = c - b;
                else dz = c - d;
            }
            else if (x + z > 1f)
            {
                dx = c - b;
                dz = c - d;
                a = c - dx - dz;
            }
            slope = Mathf.Sqrt(dx * dx + dz * dz) / Cell;
            return a + dx * x + dz * z;
        }

        /// <summary>Continuous foothills, eroded spurs and an irregular alpine divide.</summary>
        public static float Height(HeightField field, float u, float v)
        {
            var data = field.Data;
            var cu = Mathf.Clamp(u, 0f, data.sizeU);
            var cv = Mathf.Clamp(v, 0f, data.sizeV);
            var outside = Mathf.Sqrt((u - cu) * (u - cu) + (v - cv) * (v - cv));
            var edge = field.Height(cu, cv);
            if (outside <= 0f) return edge - 3f;

            var seed = data.seed;
            var roll = RegionMath.Fbm(u / 208f, v / 208f, seed + 91, 2);
            var mantle = Mathf.Lerp(edge - 0.5f, 20f, RegionMath.SmoothStep(55f, 470f, outside));
            var hills = RegionMath.SmoothStep(8f, 285f, outside) * (40f + 47f * roll);
            if (outside < 100f) return mantle + hills;

            // Compress the radial component of the noise domain. Drainage lines
            // descend from each crest toward the valley, bending around the spurs.
            var x = u - 0.5f * data.sizeU;
            var z = v - 0.5f * data.sizeV;
            var radial = 1120f / Mathf.Max(1f, Mathf.Sqrt(x * x + z * z));
            var sx = x * (0.32f + 0.68f * radial);
            var sz = z * (0.32f + 0.68f * radial);
            var fold = RegionMath.Noise(sx / 240f, sz / 240f, seed + 151);
            var ribs = 1f - Mathf.Abs(RegionMath.Noise(sx / 119f, sz / 119f, seed + 50));
            var bend = RegionMath.Noise(u / 585f, v / 585f, seed + 88);
            var spur = (outside - 510f - 195f * bend - 62f * fold) / 390f;
            var shoulders = Mathf.Max(0f, 1f - spur * spur);
            var foothills = mantle + hills + shoulders * shoulders * (68f + 85f * fold + 55f * ribs * ribs)
                * RegionMath.SmoothStep(100f, 305f, outside);
            if (outside < 415f) return foothills;

            // Offset the watershed from the nearer range and separate larger
            // massifs with broad saddles. Rounded shoulders break into narrow ribs.
            var crest = RegionMath.Noise(sx / 476f, sz / 476f, seed + 114);
            var height = 142f + 237f * RegionMath.SmoothStep(-0.54f, 0.57f, crest)
                + 85f * fold + 58f * ribs * ribs;
            var divide = 1190f - 228f * bend + 103f * fold + 45f * roll;
            var d = (outside - divide) / 590f;
            var profile = Mathf.Max(0f, 1.055f - Mathf.Sqrt(d * d + 0.003f));
            var alpine = 54f + profile * height + 35f * roll;
            return Mathf.Lerp(foothills, RegionMath.SmoothMax(foothills, alpine, 36f),
                RegionMath.SmoothStep(415f, 850f, outside));
        }

        // Signed curvature in alpha distinguishes sheltered gullies from exposed ribs.
        private static Color32 Tint(Vector3 p, float normalY, float relief)
        {
            var ridge = Mathf.Clamp01(0.5f + 1.3f * relief);
            var green = Color.Lerp(new Color(0.16f, 0.35f, 0.29f), new Color(0.41f, 0.57f, 0.25f),
                Mathf.Clamp01(0.22f + 0.65f * ridge + (normalY - 0.9f) * 1.4f));
            var stone = Color.Lerp(new Color(0.18f, 0.24f, 0.38f), new Color(0.55f, 0.56f, 0.64f), ridge);
            var rocky = Mathf.Max(RegionMath.SmoothStep(0.89f, 0.6f, normalY), RegionMath.SmoothStep(85f, 208f, p.y));
            var tint = Color.Lerp(green, stone, rocky);
            tint.a = ridge;
            return tint;
        }
    }
}
