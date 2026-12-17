using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    // Refine the cached, readable Meshy import before any corrective shapes are
    // created. Linear interpolation keeps the undeformed portrait unchanged.
    internal static class HeroFaceMesh
    {
        internal static void Refine(Mesh mesh)
        {
            if (!mesh || !mesh.isReadable || mesh.blendShapeCount != 0 || mesh.bounds.size.y <= 0f) return;
            int count = mesh.subMeshCount;
            for (int i = 0; i < count; i++)
                if (mesh.GetTopology(i) != MeshTopology.Triangles) return;

            var bounds = mesh.bounds;
            float mm = 1640f / bounds.size.y;
            var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            int capacity = mesh.vertexCount + 4096;
            var points = new List<Vector3>(capacity);
            var normals = new List<Vector3>(capacity);
            var uv = new List<Vector2>(capacity);
            var tangents = new List<Vector4>();
            var colors = new List<Color>();
            mesh.GetVertices(points);
            mesh.GetNormals(normals);
            mesh.GetUVs(0, uv);
            mesh.GetTangents(tangents);
            mesh.GetColors(colors);
            var bones = new List<BoneWeight>(mesh.boneWeights);
            if (bones.Count != points.Count || normals.Count != points.Count || uv.Count != points.Count) return;

            var triangles = new List<int>[count];
            for (int i = 0; i < count; i++)
            {
                triangles[i] = new List<int>();
                mesh.GetTriangles(triangles[i], i);
            }

            // Decide solely from the two endpoints. Coincident edges on UV seams
            // make the same cut, but keep distinct UVs, normals and handedness.
            var splits = new Dictionary<(int, int), int>();
            int Midpoint(int a, int b, int pass)
            {
                var mid = (points[a] + points[b]) * 0.5f;
                var p = (mid - origin) * mm;
                if (p.y < 1396f || p.y > 1506f || p.z <= 17f) return -1;
                float x = Mathf.Abs(p.x);
                if (x > 53f || (p.y > 1475f && p.z > 52.6f - 0.0046f * x * x)) return -1;
                if (p.y > 1462f && x > 45f && p.z > 30f - 0.92f * (x - 49f)) return -1;
                if (pass == 2 && (x > 20f || p.y < 1420f || p.y > 1464f ||
                                  (points[b] - points[a]).sqrMagnitude * mm * mm < 1.5f)) return -1;

                var key = a < b ? (a, b) : (b, a);
                if (splits.TryGetValue(key, out int index)) return index;
                index = points.Count;
                splits.Add(key, index);
                points.Add(mid);
                var normal = (normals[a] + normals[b]).normalized;
                normals.Add(normal);
                uv.Add((uv[a] + uv[b]) * 0.5f);
                if (colors.Count != 0) colors.Add((colors[a] + colors[b]) * 0.5f);
                if (tangents.Count != 0)
                {
                    Vector3 t = Vector3.ProjectOnPlane(tangents[a] + tangents[b], normal).normalized;
                    tangents.Add(new Vector4(t.x, t.y, t.z, tangents[key.Item1].w));
                }
                bones.Add(Blend(bones[a], bones[b]));
                return index;
            }

            // Reuse a single scratch list. A neighbouring triangle with one
            // or two cuts must also be retriangulated to avoid T-junctions.
            var output = new List<int>();
            void Emit(int a, int b, int c)
            {
                output.Add(a);
                output.Add(b);
                output.Add(c);
            }
            void Pair(int a, int b, int c, int ab, int bc)
            {
                Emit(ab, b, bc);
                if ((points[a] - points[bc]).sqrMagnitude < (points[c] - points[ab]).sqrMagnitude)
                {
                    Emit(a, ab, bc);
                    Emit(a, bc, c);
                }
                else
                {
                    Emit(a, ab, c);
                    Emit(ab, bc, c);
                }
            }
            for (int pass = 0; pass < 3; pass++)
            {
                splits.Clear();
                for (int i = 0; i < count; i++)
                {
                    var input = triangles[i];
                    output.Clear();
                    if (output.Capacity < input.Count) output.Capacity = input.Count + 12288;
                    for (int j = 0; j < input.Count; j += 3)
                    {
                        int a = input[j], b = input[j + 1], c = input[j + 2];
                        int ab = Midpoint(a, b, pass), bc = Midpoint(b, c, pass), ca = Midpoint(c, a, pass);
                        if (ab >= 0 && bc >= 0 && ca >= 0)
                        {
                            Emit(a, ab, ca);
                            Emit(ab, b, bc);
                            Emit(ca, bc, c);
                            Emit(ab, bc, ca);
                        }
                        else if (ab >= 0 && bc >= 0) Pair(a, b, c, ab, bc);
                        else if (bc >= 0 && ca >= 0) Pair(b, c, a, bc, ca);
                        else if (ca >= 0 && ab >= 0) Pair(c, a, b, ca, ab);
                        else if (ab >= 0) { Emit(a, ab, c); Emit(ab, b, c); }
                        else if (bc >= 0) { Emit(b, bc, a); Emit(bc, c, a); }
                        else if (ca >= 0) { Emit(c, ca, b); Emit(ca, a, b); }
                        else Emit(a, b, c);
                    }
                    triangles[i] = output;
                    output = input;
                }
            }

            if (points.Count == mesh.vertexCount) return;
            HeroHairMesh.Comb(points, normals, uv, tangents, colors, bones, triangles[0], origin, mm);
            if (points.Count >= 65535 && mesh.indexFormat == IndexFormat.UInt16)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            if (tangents.Count != 0) mesh.SetTangents(tangents);
            if (colors.Count != 0) mesh.SetColors(colors);
            mesh.boneWeights = bones.ToArray();
            mesh.subMeshCount = count;
            for (int i = 0; i < count; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.bounds = bounds;
        }

        // Shape the surface under the portrait without moving its ink, hair
        // or jaw hinge. Work in the same pre-skinning millimetres as the eyes.
        internal static void ShapeProfile(Vector3[] vertices, Vector3[] normals, Vector3[] portrait, float mm)
        {
            // The last component is depth, the first two are its derivatives.
            // This compact cubic falls to zero with a flat tangent at the edge.
            static Vector3 Relief(float x, float y, float rx, float ry, float depth)
            {
                float u = x / rx, v = y / ry;
                float t = 1f - u * u - v * v;
                if (t <= 0f) return Vector3.zero;
                return new Vector3(-6f * u / rx, -6f * v / ry, t) * (depth * t * t);
            }

            for (int i = 0; i < portrait.Length; ++i)
            {
                var p = portrait[i];
                float x = Mathf.Abs(p.x), y = p.y;
                if (y < 1396f || y > 1506f || x > 54f || p.z < 16f || p.z > 57f) continue;
                if (y > 1475f && p.z > 51f - 0.0046f * x * x) continue; // fringe

                var bridge = Relief(x, y - 1464f, 16.2f, 27f, 3.93f);
                var tip = Relief(x, y - 1452.9f, 14.1f, 12.8f, 4.76f);
                var philtrum = Relief(x, y - 1441.5f, 9.8f, 8.5f, -0.66f);
                var lips = Relief(x, y - 1430.1f, 23f, 13.2f, 2.68f);
                // Keep the groove shallow and short: the painted corners
                // move up into a smile while the jaw lowers the bottom arc.
                lips += Relief(x, y - 1432.9f, 15.7f, 4.4f, 1.46f)
                      + Relief(x, y - 1427.2f, 14.5f, 5.6f, 2.45f)
                      + Relief(x, y - 1430.45f, 11.8f, 3.58f, -0.71f);
                var chin = Relief(x, y - 1411.6f, 24f, 15f, 3.83f)
                         + Relief(x, y - 1421.3f, 15f, 5.4f, -0.81f);
                var cheek = Relief(x - 24.7f, y - 1462.1f, 21.3f, 19f, 1.55f);
                // A convex eye sits inside a wider socket, under the brow.
                var orbit = Relief(x - 28.8f, y - 1484f, 24.6f, 18.8f, -4.67f)
                          + Relief(x - 30.5f, y - 1483.4f, 17.7f, 10.2f, 1.98f)
                          + Relief(x - 27.1f, y - 1496.7f, 24f, 9.1f, 1.42f);
                var relief = bridge + tip + philtrum + lips + chin + cheek + orbit;
                if (relief == Vector3.zero) continue;
                vertices[i].z += relief.z / mm;

                // Inverse transpose of (x,y,z) -> (x,y,z + depth(x,y)).
                // Preserve imported normal splits instead of rebuilding all seams.
                var n = normals[i];
                // Compress local slopes for cel shading. A steep tip otherwise
                // casts a hard black band across the painted highlights.
                n.x -= 0.54f * Mathf.Sign(p.x) * relief.x * n.z;
                n.y -= 0.54f * relief.y * n.z;
                normals[i] = n.normalized;
            }
        }

        // Merge influences by bone, not by slot. Keep the strongest four in
        // descending order and renormalise when the endpoints span more bones.
        private static BoneWeight Blend(BoneWeight a, BoneWeight b)
        {
            if (a.weight0 == 1f && b.weight0 == 1f && a.boneIndex0 == b.boneIndex0) return a;
            System.Span<(int bone, float weight)> entries = stackalloc (int, float)[8]
            {
                (a.boneIndex0, a.weight0), (a.boneIndex1, a.weight1),
                (a.boneIndex2, a.weight2), (a.boneIndex3, a.weight3),
                (b.boneIndex0, b.weight0), (b.boneIndex1, b.weight1),
                (b.boneIndex2, b.weight2), (b.boneIndex3, b.weight3)
            };
            for (int i = 0; i < 4; ++i)
                for (int j = 4; j < 8; ++j)
                    if (entries[i].bone == entries[j].bone)
                    {
                        entries[i].weight += entries[j].weight;
                        entries[j] = default;
                    }
            for (int i = 0; i < 4; ++i)
                for (int j = i + 1; j < 8; ++j)
                    if (entries[j].weight > entries[i].weight ||
                        (entries[j].weight == entries[i].weight && entries[j].bone < entries[i].bone))
                        (entries[i], entries[j]) = (entries[j], entries[i]);
            float total = entries[0].weight + entries[1].weight + entries[2].weight + entries[3].weight;
            if (total <= 0f) return a;
            return new BoneWeight
            {
                boneIndex0 = entries[0].bone, weight0 = entries[0].weight / total,
                boneIndex1 = entries[1].bone, weight1 = entries[1].weight / total,
                boneIndex2 = entries[2].bone, weight2 = entries[2].weight / total,
                boneIndex3 = entries[3].bone, weight3 = entries[3].weight / total
            };
        }
    }
}
