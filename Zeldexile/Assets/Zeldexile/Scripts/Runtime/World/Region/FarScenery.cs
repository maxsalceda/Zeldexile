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

            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var n = Mathf.CeilToInt((data.sizeU + 2f * Reach) / Cell);
            var m = Mathf.CeilToInt((data.sizeV + 2f * Reach) / Cell);
            var heights = new float[n + 1, m + 1];
            for (var i = 0; i <= n; i++)
            for (var j = 0; j <= m; j++)
                heights[i, j] = Height(field, -Reach + i * Cell, -Reach + j * Cell);

            // Shared corners with smooth normals: ranges read as big soft masses with crisp ridges.
            for (var j = 0; j <= m; j++)
            for (var i = 0; i <= n; i++)
            {
                var p = new Vector3(-Reach + i * Cell, heights[i, j], -Reach + j * Cell);
                var dx = (heights[Mathf.Min(n, i + 1), j] - heights[Mathf.Max(0, i - 1), j]) / (2f * Cell);
                var dz = (heights[i, Mathf.Min(m, j + 1)] - heights[i, Mathf.Max(0, j - 1)]) / (2f * Cell);
                vertices.Add(p);
                colors.Add(Tint(p, new Vector3(-dx, 1f, -dz).normalized.y));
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
                triangles.AddRange(new[] { a, b, c, a, c, d });
            }

            var mesh = new Mesh { name = "Horizonte", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            r.sharedMaterial = Palette.Solid(Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Low trees continuing the woods past the edges (seeded, so the horizon never changes between runs).
            if (trees != null && trees.Length > 0)
            {
                var origin = root.transform.position;
                for (var k = 0; k < 2600; k++)
                {
                    var u = -420f + RegionMath.Hash01(data.seed, 77, k, 1) * (data.sizeU + 840f);
                    var v = -420f + RegionMath.Hash01(data.seed, 77, k, 2) * (data.sizeV + 840f);
                    var outside = Mathf.Max(Mathf.Max(-u, u - data.sizeU), Mathf.Max(-v, v - data.sizeV));
                    if (outside < 6f) continue;
                    var forest = RegionMath.Fbm(u / 160f, v / 160f, data.seed + 5, 2);
                    if (forest < -0.05f + outside / 2000f) continue;
                    var h = Height(field, u, v);
                    var kind = trees[k % trees.Length];
                    var s = 0.9f + RegionMath.Hash01(data.seed, 77, k, 3) * 0.6f;
                    nature.Add(kind, Matrix4x4.TRS(origin + new Vector3(u, h - 0.3f, v), Quaternion.Euler(0f, k * 47f, 0f), Vector3.one * s), 8f * s);
                }
            }

            return root;
        }

        /// <summary>Continues the nearest edge height, then rises into hills and ranges far away.</summary>
        public static float Height(HeightField field, float u, float v)
        {
            var data = field.Data;
            var cu = Mathf.Clamp(u, 0f, data.sizeU);
            var cv = Mathf.Clamp(v, 0f, data.sizeV);
            var outside = Mathf.Sqrt((u - cu) * (u - cu) + (v - cv) * (v - cv));
            var edge = field.Height(cu, cv);
            if (outside <= 0f) return edge - 3f;
            var rolling = 6f * RegionMath.Fbm(u / 180f, v / 180f, data.seed + 91, 3);
            var ridges = 1f - Mathf.Abs(RegionMath.Fbm(u / 520f, v / 520f, data.seed + 93, 3));
            // Separate major summits with low saddles so the skyline opens to the clouds.
            var crest = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.39f, 0.49f,
                RegionMath.Fbm(u / 730f, v / 730f, data.seed + 114, 2)));
            var mountains = Mathf.Pow(Mathf.Max(0f, ridges), 2.6f) * (135f + 300f * crest) + 40f * RegionMath.Fbm(u / 260f, v / 260f, data.seed + 95, 2);
            var t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 900f, outside));
            // Near the edge it follows the region (minus a little, tucked under its border), then lifts away.
            return Mathf.Lerp(edge - 0.5f + rolling * Mathf.InverseLerp(0f, 120f, outside), Mathf.Max(edge, 10f) + mountains, t);
        }

        /// <summary>
        /// Color of a horizon point: green foothills, cool blue-gray rock on steep and high ground, and snow on the
        /// gentler faces of the peaks (so caps follow the ridges instead of a flat line).
        /// </summary>
        private static Color Tint(Vector3 p, float normalY)
        {
            var hash = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f;
            var green = Color.Lerp(new Color(0.27f, 0.50f, 0.24f), new Color(0.36f, 0.60f, 0.26f), hash);
            var rock = Color.Lerp(new Color(0.29f, 0.37f, 0.55f), new Color(0.49f, 0.56f, 0.69f), hash);
            var rocky = Mathf.Max(Mathf.InverseLerp(0.85f, 0.62f, normalY), Mathf.InverseLerp(70f, 150f, p.y));
            var c = Color.Lerp(green, rock, rocky);
            var snow = Mathf.InverseLerp(235f, 290f, p.y) * Mathf.InverseLerp(0.45f, 0.7f, normalY);
            c = Color.Lerp(c, new Color(0.95f, 0.97f, 1f), Mathf.Clamp01(snow * 1.4f));
            return new Color(c.r, c.g, c.b, 1f);
        }
    }
}
