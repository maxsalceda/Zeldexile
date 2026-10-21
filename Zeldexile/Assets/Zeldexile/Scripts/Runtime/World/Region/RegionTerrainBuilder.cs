using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Builds the playable ground of a region, one mesh + collider per sector (200 m), straight from the baked
    /// height field. Soil shares its vertices, with normals and colors taken from the field itself, so meadows and
    /// hills shade smoothly; triangles that are mostly rock get their own vertices and a flat normal, so cliffs read
    /// as faceted stone. Sectors share their edge samples and the triangle split follows world cell parity, so there
    /// are no seams between sectors or with a neighbor region built the same way.
    /// </summary>
    public static class RegionTerrainBuilder
    {
        /// <summary>Above this vertex rockiness (color alpha) a triangle is drawn as a flat stone facet.</summary>
        private const float RockFacet = 0.5f;

        public static Transform Build(Transform parent, HeightField field, WorldGrid grid, Material material)
        {
            var root = new GameObject("Terreno").transform;
            root.SetParent(parent, false);
            var data = field.Data;
            var cellsPerSector = Mathf.RoundToInt(grid.SectorSize / field.Cell);
            var sectorsU = Mathf.CeilToInt(data.sizeU / grid.SectorSize);
            var sectorsV = Mathf.CeilToInt(data.sizeV / grid.SectorSize);
            for (var sv = 0; sv < sectorsV; sv++)
            for (var su = 0; su < sectorsU; su++)
            {
                var coord = grid.SectorAt(data.originX + (su + 0.5f) * grid.SectorSize, data.originZ + (sv + 0.5f) * grid.SectorSize);
                var i0 = su * cellsPerSector;
                var j0 = sv * cellsPerSector;
                var countI = Mathf.Min(cellsPerSector, field.CountU - 1 - i0);
                var countJ = Mathf.Min(cellsPerSector, field.CountV - 1 - j0);
                if (countI <= 0 || countJ <= 0) continue;
                var mesh = BuildSector(field, i0, j0, countI, countJ, coord);
                var go = new GameObject($"Setor {coord.Id}");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(data.originX, data.lakeLevel, data.originZ);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }

            return root;
        }

        private static Mesh BuildSector(HeightField field, int i0, int j0, int countI, int countJ, SectorCoord coord)
        {
            var rowLength = countI + 1;
            var shared = (countI + 1) * (countJ + 1);
            var vertices = new List<Vector3>(shared * 2);
            var normals = new List<Vector3>(shared * 2);
            var colors = new List<Color>(shared * 2);
            var triangles = new List<int>(countI * countJ * 6);

            for (var j = j0; j <= j0 + countJ; j++)
            for (var i = i0; i <= i0 + countI; i++)
            {
                var p = Corner(field, i, j);
                var n = SmoothNormal(field, i, j);
                var hash = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f;
                vertices.Add(p);
                normals.Add(n);
                colors.Add(NaturePalette.Ground(field.At(i, j), p.y, n.y, hash));
            }

            int Index(int i, int j) => (j - j0) * rowLength + (i - i0);

            for (var j = j0; j < j0 + countJ; j++)
            for (var i = i0; i < i0 + countI; i++)
            {
                var a = Index(i, j);
                var b = Index(i, j + 1);
                var c = Index(i + 1, j + 1);
                var d = Index(i + 1, j);
                if (field.MainDiagonal(i, j))
                {
                    Triangle(vertices, normals, colors, triangles, a, b, c);
                    Triangle(vertices, normals, colors, triangles, a, c, d);
                }
                else
                {
                    Triangle(vertices, normals, colors, triangles, a, b, d);
                    Triangle(vertices, normals, colors, triangles, b, c, d);
                }
            }

            var mesh = new Mesh { name = "Terreno " + coord.Id };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false); // stays readable: the collider and the seam checks read it back
            return mesh;
        }

        /// <summary>Soil triangles reuse the shared corners; rocky ones get a facet of their own.</summary>
        private static void Triangle(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, int a, int b, int c)
        {
            var rock = (colors[a].a + colors[b].a + colors[c].a) / 3f;
            if (rock < RockFacet)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
                return;
            }

            var face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;
            foreach (var k in new[] { a, b, c })
            {
                triangles.Add(vertices.Count);
                vertices.Add(vertices[k]);
                normals.Add(face);
                var color = colors[k];
                color.a = Mathf.Max(color.a, rock);
                colors.Add(color);
            }
        }

        /// <summary>Ground normal at a grid corner from its neighbors, the same on both sides of a sector edge.</summary>
        private static Vector3 SmoothNormal(HeightField field, int i, int j)
        {
            var dx = (field.At(i + 1, j).H - field.At(i - 1, j).H) / (2f * field.Cell);
            var dz = (field.At(i, j + 1).H - field.At(i, j - 1).H) / (2f * field.Cell);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>Corner position relative to the region origin at lake level.</summary>
        private static Vector3 Corner(HeightField field, int i, int j) =>
            new Vector3(i * field.Cell, field.At(i, j).H, j * field.Cell);
    }
}
