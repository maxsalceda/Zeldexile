using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Terrain
{
    /// <summary>
    /// The original two-metre triangles drive traversal and the grass trial.
    /// Only their visible faces receive continuous lighting and finer paint.
    /// </summary>
    public static class FacetedTerrain
    {
        public static Transform Build(Transform parent, Func<float, float, float> height,
            Func<Vector3, float, float, Color> faceColor, Rect bounds, float cellSize, int cellsPerChunk, Material material)
        {
            var root = new GameObject("Terreno").transform;
            root.SetParent(parent, false);
            var assets = root.gameObject.AddComponent<SurfaceAssets>();
            bool island = faceColor == IslandShape.FaceColor;
            if (island && material != null && material.HasProperty("_RockLight"))
            {
                // PrototypeWorld creates this material exclusively for the island.
                assets.Paint = material;
                material.SetColor("_RockDark", new Color(0.43f, 0.46f, 0.54f));
                material.SetColor("_RockLight", new Color(0.86f, 0.76f, 0.61f));
                material.SetFloat("_BandSoftness", 0.44f);
                if (material.HasProperty("_IslandBounds"))
                {
                    material.SetVector("_IslandBounds", new Vector4(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax));
                    material.EnableKeyword("ZX_ISLAND_RIM");
                }
            }

            var cellsX = Mathf.CeilToInt(bounds.width / cellSize);
            var cellsZ = Mathf.CeilToInt(bounds.height / cellSize);
            for (var cz = 0; cz < cellsZ; cz += cellsPerChunk)
            for (var cx = 0; cx < cellsX; cx += cellsPerChunk)
            {
                var mesh = BuildChunk(height, faceColor, bounds.min, cellSize, cx, cz,
                    Mathf.Min(cellsPerChunk, cellsX - cx), Mathf.Min(cellsPerChunk, cellsZ - cz), island, out var solid);
                assets.Meshes.Add(mesh);
                assets.Meshes.Add(solid);
                var chunk = new GameObject($"Pedaço {cx / cellsPerChunk},{cz / cellsPerChunk}");
                chunk.transform.SetParent(root, false);
                // An existing filter would make Unity first try to cook the
                // unreadable, GPU-only paint mesh when it adds the collider.
                chunk.AddComponent<MeshCollider>().sharedMesh = solid;
                chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                chunk.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            return root;
        }

        private static Mesh BuildChunk(Func<float, float, float> height, Func<Vector3, float, float, Color> faceColor,
            Vector2 origin, float cell, int startX, int startZ, int countX, int countZ, bool island, out Mesh solid)
        {
            int corners = (countX + 1) * (countZ + 1);
            var vertices = new List<Vector3>(corners);
            var colors = new List<Color32>(corners);
            var normals = new List<Vector3>(corners);
            var triangles = new List<int>(countX * countZ * 6);
            var midpoints = new Dictionary<(int, int), int>();
            var floor = new Vector3[countX * countZ * 6];
            int at = 0;

            int Point(Vector3 p, Vector3 n)
            {
                var patch = Mathf.PerlinNoise(24.4f + p.x * 0.078f, 8.1f + p.z * 0.078f);
                vertices.Add(p);
                normals.Add(n);
                colors.Add(faceColor(p, n.y, patch));
                return vertices.Count - 1;
            }

            // Half-cell differences preserve the flat tops of the cliffs. Both
            // chunks evaluate the same neighbours at a shared boundary.
            float e = cell * 0.5f;
            for (var x = 0; x <= countX; x++)
            for (var z = 0; z <= countZ; z++)
            {
                float wx = origin.x + (startX + x) * cell;
                float wz = origin.y + (startZ + z) * cell;
                float dx = height(wx + e, wz) - height(wx - e, wz);
                float dz = height(wx, wz + e) - height(wx, wz - e);
                Point(new Vector3(wx, height(wx, wz), wz), new Vector3(-dx, cell, -dz).normalized);
            }

            void Floor(int a, int b, int c)
            {
                floor[at++] = vertices[a];
                floor[at++] = vertices[b];
                floor[at++] = vertices[c];
            }

            // b is the right angle in plan view. Bisect the hypotenuse, using
            // linear midpoints to stay on the very same plane as the collider.
            // Stop at 12.5 cm in the camp, 25 cm on paths and 1 m at the lake.
            void Paint(int a, int b, int c, float length)
            {
                var p = (vertices[a] + vertices[c]) * 0.5f;
                if (length < 0.24f || !IslandShape.RefinePaint(p, length))
                {
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    return;
                }
                var edge = a < c ? (a, c) : (c, a);
                if (!midpoints.TryGetValue(edge, out int m))
                {
                    m = Point(p, (normals[a] + normals[c]).normalized);
                    midpoints.Add(edge, m);
                }
                float next = length * 0.70710678f;
                Paint(b, m, a, next);
                Paint(c, m, b, next);
            }

            float diagonal = island ? cell * 1.41421356f : 0f;
            for (var x = 0; x < countX; x++)
            for (var z = 0; z < countZ; z++)
            {
                int a = x * (countZ + 1) + z;
                int b = a + 1;
                int d = a + countZ + 1;
                int c = d + 1;
                if (((startX + x) + (startZ + z)) % 2 == 0)
                {
                    Floor(a, b, c);
                    Floor(a, c, d);
                    Paint(a, b, c, diagonal);
                    Paint(c, d, a, diagonal);
                }
                else
                {
                    Floor(a, b, d);
                    Floor(b, c, d);
                    Paint(d, a, b, diagonal);
                    Paint(b, c, d, diagonal);
                }
            }

            // Preserve the face order, flat normals and split vertices for
            // physics queries, including the climb, foot and weapon probes.
            solid = new Mesh { name = "Terreno" };
            if (floor.Length > 65000) solid.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var indices = new int[floor.Length];
            for (var i = 0; i < indices.Length; i++) indices[i] = i;
            solid.vertices = floor;
            solid.SetTriangles(indices, 0);
            solid.RecalculateNormals();

            var mesh = new Mesh { name = "Terreno" };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private sealed class SurfaceAssets : MonoBehaviour
        {
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public Material Paint;

            private void OnDestroy()
            {
                foreach (var mesh in Meshes) if (mesh != null) Destroy(mesh);
                if (Paint != null) Destroy(Paint);
            }
        }
    }
}
