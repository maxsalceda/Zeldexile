using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Builds the playable ground of a region, one mesh + collider per sector (200 m), straight from the baked
    /// height field. Soil shares its vertices, with normals and colors taken from the field itself, so meadows and
    /// hills shade smoothly; triangles that are mostly rock get a hint of their own facet in the shading normal.
    /// Sectors share their edge samples and the triangle split follows world cell parity, so there
    /// are no seams between sectors or with a neighbor region built the same way.
    /// </summary>
    public static class RegionTerrainBuilder
    {
        /// <summary>Above this average rock coverage a triangle can show a stone facet.</summary>
        private const float RockFacet = 0.5f;

        /// <summary>
        /// Seat the planks just above the banks. Work on the shared height field before building
        /// sectors, so the ground shader, walking surface, grass and footprints all agree.
        /// </summary>
        public static void SeatBridges(RegionTerrain terrain, HeightField field)
        {
            foreach (var bridge in terrain.Bridges)
            {
                var axis = (bridge.B - bridge.A).Normalized;
                var length = P2.Distance(bridge.A, bridge.B) + 2f * BridgeBuilder.Overlap;
                var width = bridge.Data.width;
                var along = Mathf.CeilToInt(length / 0.15f);
                var across = Mathf.CeilToInt(width / 0.15f);
                var corner = bridge.A - axis * BridgeBuilder.Overlap - axis.Left * (width * 0.5f);
                for (var i = 0; i <= along; i++)
                for (var j = 0; j <= across; j++)
                {
                    var p = corner + axis * (i * length / along) + axis.Left * (j * width / across);
                    var high = field.Height(p.u, p.v) - (bridge.Deck - 0.035f);
                    if (high <= 0f) continue;

                    // Same alternating split as HeightField.Height. Distribute only the excess
                    // to the supporting triangle, proportionally to each corner's contribution.
                    var x = Mathf.FloorToInt(p.u / field.Cell);
                    var z = Mathf.FloorToInt(p.v / field.Cell);
                    var fx = p.u / field.Cell - x;
                    var fz = p.v / field.Cell - z;
                    var main = field.MainDiagonal(x, z);
                    var a = main ? 1f - Mathf.Max(fx, fz) : Mathf.Max(0f, 1f - fx - fz);
                    var c = main ? Mathf.Min(fx, fz) : Mathf.Max(0f, fx + fz - 1f);
                    var b = fz - c;
                    var d = fx - c;
                    var shift = high / (a * a + b * b + c * c + d * d);
                    field.At(x, z).H -= a * shift;
                    field.At(x, z + 1).H -= b * shift;
                    field.At(x + 1, z + 1).H -= c * shift;
                    field.At(x + 1, z).H -= d * shift;
                }
            }
        }

        /// <param name="rim">The look of the corners shared with a region that is already drawn; null for all the others.</param>
        /// <param name="shed">The closed rock of the ranges: its triangles go into a collider of their own, where nobody holds or
        /// stands. Null leaves one collider per sector.</param>
        public static Transform Build(Transform parent, HeightField field, WorldGrid grid, Material material, System.Func<int, int, (Vector3 normal, Color colour)?> rim = null, ShedField shed = null)
        {
            var root = new GameObject("Terreno").transform;
            root.SetParent(parent, false);
            var data = field.Data;
            var cellsPerSector = Mathf.RoundToInt(grid.SectorSize / field.Cell);
            // A region may start in the middle of a sector: its first pieces are then only the part inside it.
            var leadU = Mathf.RoundToInt((data.originX - Mathf.Floor(data.originX / grid.SectorSize) * grid.SectorSize) / field.Cell);
            var leadV = Mathf.RoundToInt((data.originZ - Mathf.Floor(data.originZ / grid.SectorSize) * grid.SectorSize) / field.Cell);
            var sectorsU = Mathf.CeilToInt((data.sizeU + leadU * field.Cell) / grid.SectorSize);
            var sectorsV = Mathf.CeilToInt((data.sizeV + leadV * field.Cell) / grid.SectorSize);
            for (var sv = 0; sv < sectorsV; sv++)
            for (var su = 0; su < sectorsU; su++)
            {
                var i0 = Mathf.Max(0, su * cellsPerSector - leadU);
                var j0 = Mathf.Max(0, sv * cellsPerSector - leadV);
                var countI = Mathf.Min((su + 1) * cellsPerSector - leadU, field.CountU - 1) - i0;
                var countJ = Mathf.Min((sv + 1) * cellsPerSector - leadV, field.CountV - 1) - j0;
                var coord = grid.SectorAt(data.originX + (i0 + 0.5f) * field.Cell, data.originZ + (j0 + 0.5f) * field.Cell);
                if (countI <= 0 || countJ <= 0) continue;
                var mesh = BuildSector(field, i0, j0, countI, countJ, coord, rim);
                var go = new GameObject($"Setor {coord.Id}");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(data.originX, data.lakeLevel, data.originZ);
                go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(root.gameObject, mesh);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (shed == null || !Shed(root, go, mesh, field, shed)) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }

            return root;
        }

        /// <summary>Parts the ground of a sector into what is walked on and the closed rock. False when it has none of the latter.</summary>
        private static bool Shed(Transform root, GameObject sector, Mesh mesh, HeightField field, ShedField shed)
        {
            var vertices = mesh.vertices;
            var corners = mesh.triangles;
            var firm = new List<int>(corners.Length);
            var smooth = new List<int>();
            bool Closed(int k) => shed.Sheds(Mathf.RoundToInt(vertices[k].x / field.Cell), Mathf.RoundToInt(vertices[k].z / field.Cell));
            for (var t = 0; t < corners.Length; t += 3)
            {
                var part = Closed(corners[t]) && Closed(corners[t + 1]) && Closed(corners[t + 2]) ? smooth : firm;
                part.Add(corners[t]);
                part.Add(corners[t + 1]);
                part.Add(corners[t + 2]);
            }

            if (smooth.Count == 0) return false;
            if (firm.Count > 0) sector.AddComponent<MeshCollider>().sharedMesh = Solid(firm, mesh.name + " (chão)");
            var rock = new GameObject(sector.name + " (escarpa)");
            rock.transform.SetParent(sector.transform, false);
            rock.AddComponent<MeshCollider>().sharedMesh = Solid(smooth, mesh.name + " (escarpa)");
            rock.isStatic = true;
            Slippery.Mark(rock, shed, sector.transform.position, true);
            return true;

            Mesh Solid(List<int> triangles, string name)
            {
                var used = new Dictionary<int, int>();
                var points = new List<Vector3>();
                var own = new int[triangles.Count];
                for (var t = 0; t < own.Length; t++)
                {
                    if (!used.TryGetValue(triangles[t], out var k))
                    {
                        used[triangles[t]] = k = points.Count;
                        points.Add(vertices[triangles[t]]);
                    }

                    own[t] = k;
                }

                var solid = RegionAssets.Own(root.gameObject, new Mesh { name = name });
                if (points.Count > 65000) solid.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                solid.SetVertices(points);
                solid.SetTriangles(own, 0);
                return solid;
            }
        }

        private static Mesh BuildSector(HeightField field, int i0, int j0, int countI, int countJ, SectorCoord coord, System.Func<int, int, (Vector3 normal, Color colour)?> rim)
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
                var (n, colour) = rim?.Invoke(i, j) ?? Dressed(field, i, j);
                vertices.Add(Corner(field, i, j));
                normals.Add(n);
                colors.Add(colour);
            }

            int Index(int i, int j) => (j - j0) * rowLength + (i - i0);

            for (var j = j0; j < j0 + countJ; j++)
            for (var i = i0; i < i0 + countI; i++)
            {
                var a = Index(i, j);
                var b = Index(i, j + 1);
                var c = Index(i + 1, j + 1);
                var d = Index(i + 1, j);
                if (field.IsCut(i, j))
                {
                    var main = field.MainDiagonal(i, j);
                    foreach (var piece in field.RemnantsOf(i, j))
                        if (piece.Half == 0) Trimmed(vertices, normals, colors, triangles, piece, a, b, main ? c : d);
                        else Trimmed(vertices, normals, colors, triangles, piece, main ? a : b, c, d);
                    continue;
                }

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

        /// <summary>Normal and colour of a corner as this region draws it.</summary>
        internal static (Vector3 normal, Color colour) Dressed(HeightField field, int i, int j)
        {
            var p = Corner(field, i, j);
            var n = SmoothNormal(field, i, j);
            var hash = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f;
            return (n, NaturePalette.Ground(field.At(i, j), p.y, n.y, hash));
        }

        /// <summary>A spot where something stands on the ground: region position, reach (m) and darkening (0..1).</summary>
        public struct ContactSpot
        {
            public float U, V, Radius, Strength;
        }

        /// <summary>
        /// Baked contact shade: darkens the ground's shared corners around trunks, boulders and bushes, so they sit
        /// on the ground instead of floating on it. Run after the scatter, before the first frame.
        /// </summary>
        public static void ShadeContacts(Transform terrain, HeightField field, List<ContactSpot> spots)
        {
            var cell = field.Cell;
            foreach (Transform sector in terrain)
            {
                var mesh = sector.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var bounds = mesh.bounds;
                var i0 = Mathf.RoundToInt(bounds.min.x / cell);
                var j0 = Mathf.RoundToInt(bounds.min.z / cell);
                var row = Mathf.RoundToInt(bounds.size.x / cell) + 1;
                var rows = Mathf.RoundToInt(bounds.size.z / cell) + 1;
                var colors = new List<Color>();
                mesh.GetColors(colors);
                var changed = false;
                foreach (var spot in spots)
                {
                    if (spot.U + spot.Radius < bounds.min.x || spot.U - spot.Radius > bounds.max.x ||
                        spot.V + spot.Radius < bounds.min.z || spot.V - spot.Radius > bounds.max.z) continue;
                    for (var j = Mathf.FloorToInt((spot.V - spot.Radius) / cell); j <= Mathf.CeilToInt((spot.V + spot.Radius) / cell); j++)
                    for (var i = Mathf.FloorToInt((spot.U - spot.Radius) / cell); i <= Mathf.CeilToInt((spot.U + spot.Radius) / cell); i++)
                    {
                        var li = i - i0;
                        var lj = j - j0;
                        if (li < 0 || lj < 0 || li >= row || lj >= rows) continue;
                        var d = Mathf.Sqrt((i * cell - spot.U) * (i * cell - spot.U) + (j * cell - spot.V) * (j * cell - spot.V));
                        if (d >= spot.Radius) continue;
                        var k = lj * row + li;
                        var shade = 1f - spot.Strength * (1f - Mathf.SmoothStep(0f, 1f, d / spot.Radius));
                        var c = colors[k];
                        colors[k] = new Color(Mathf.Max(c.r * shade, c.r * 0.5f), Mathf.Max(c.g * shade, c.g * 0.5f), Mathf.Max(c.b * shade, c.b * 0.5f), c.a);
                        changed = true;
                    }
                }

                if (!changed) continue;
                mesh.SetColors(colors);
                mesh.UploadMeshData(false);
            }
        }

        /// <summary>Soil triangles reuse the shared corners; rocky ones get a facet of their own.</summary>
        internal static void Triangle(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, int a, int b, int c)
        {
            var rock = (colors[a].a + colors[b].a + colors[c].a) / 3f;
            var face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;
            // The foot of a wall stands on a grassy corner: without this the green of the field climbs the stone in wedges.
            var wall = rock > 0.01f ? Mathf.InverseLerp(0.66f, 0.46f, face.y) : 0f;
            if (rock < RockFacet && wall < 0.02f)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
                return;
            }

            // Flat normals at the crest cast alternating triangles of full sun
            // and shade. Retain a little facet contrast on the wall, easing
            // back to the common normal and stone coverage at each grassy lip.
            float facet = 0.18f * Mathf.Clamp01((0.72f - face.y) * 2f);
            foreach (var k in new[] { a, b, c })
            {
                triangles.Add(vertices.Count);
                vertices.Add(vertices[k]);
                var n = normals[k];
                // That corner also leans like the floor and would light the foot of the wall as if it lay flat. It keeps
                // its own heading, shared with its neighbours, and stands up with the wall.
                if (wall > 0f && n.y > face.y + 0.08f)
                {
                    var y = Mathf.Lerp(n.y, face.y + 0.08f, wall);
                    var heading = new Vector2(n.x, n.z);
                    heading = heading.magnitude > 0.05f ? heading.normalized : new Vector2(face.x, face.z).normalized;
                    heading *= Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                    n = new Vector3(heading.x, y, heading.y);
                }

                normals.Add(Vector3.Lerp(n, face, facet * Mathf.Clamp01((0.68f - n.y) * 2f)).normalized);
                var colour = colors[k];
                colour.a = Mathf.Max(colour.a, wall * 0.9f);
                colors.Add(colour);
            }
        }

        /// <summary>The part of a triangle that survives beside an opening, dressed exactly like the whole one.</summary>
        private static void Trimmed(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, HeightField.Remnant piece, int a, int b, int c)
        {
            var whole = new List<int>(3);
            Triangle(vertices, normals, colors, whole, a, b, c);
            (a, b, c) = (whole[0], whole[1], whole[2]);
            var first = vertices.Count;
            for (var k = 0; k < piece.Weights.Length; k += 3)
            {
                float x = piece.Weights[k], y = piece.Weights[k + 1], z = piece.Weights[k + 2];
                vertices.Add(vertices[a] * x + vertices[b] * y + vertices[c] * z);
                normals.Add((normals[a] * x + normals[b] * y + normals[c] * z).normalized);
                colors.Add(colors[a] * x + colors[b] * y + colors[c] * z);
            }

            foreach (var t in piece.Triangles) triangles.Add(first + t);
        }

        /// <summary>The colour of the soil at a point, leaving out the bare stone around it (alpha 0 when there is no soil
        /// near), and which way the grassy ground faces.</summary>
        internal static (Color colour, Vector3 normal) Turf(HeightField field, float u, float v)
        {
            int i0 = Mathf.FloorToInt(u / field.Cell), j0 = Mathf.FloorToInt(v / field.Cell);
            var sum = Color.clear;
            var facing = Vector3.zero;
            var total = 0f;
            for (var j = j0 - 1; j <= j0 + 2; j++)
            for (var i = i0 - 1; i <= i0 + 2; i++)
            {
                if (i < 1 || j < 1 || i >= field.CountU - 1 || j >= field.CountV - 1) continue;
                var p = Corner(field, i, j);
                var n = SmoothNormal(field, i, j);
                var c = NaturePalette.Ground(field.At(i, j), p.y, n.y, Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f);
                var near = Mathf.Max(0f, 1f - new Vector2(p.x - u, p.z - v).magnitude / (2.2f * field.Cell));
                var w = near * near * Mathf.Max(0f, 1f - 1.6f * c.a);
                sum += c * w;
                facing += n * w;
                total += w;
            }

            if (total < 0.004f) return (Color.clear, Vector3.up);
            sum /= total;
            sum.a = 1f;
            return (sum, facing.normalized);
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
