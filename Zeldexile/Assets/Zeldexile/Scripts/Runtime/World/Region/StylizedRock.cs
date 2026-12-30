using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Rocks built in code: the same block layouts as the Blender rocks (boulders, medium rocks, pebbles), but each
    /// block is a finely subdivided sphere cut by a handful of fracture planes, with a sheared flat top and smooth
    /// normals: broad split faces with worn edges, between the soft pebbles of a cartoon and hard low-poly facets,
    /// matching the dressed stone of the ruins. Each face keeps its own shade; the top of the main block turns to
    /// moss where it faces up, the base darkens toward the ground. Same mesh conventions as <see cref="NatureMeshes"/>; the near mesh
    /// stays readable because rocks reuse it as their MeshCollider.
    /// </summary>
    public static class StylizedRock
    {
        /// <summary>One block: center, full size, color slot, flat top and flat side (shares of the half size).</summary>
        private struct Block
        {
            public Vector3 At, Size;
            public string Slot;
            public float FlatTop, FlatSide;
        }

        private static Block B(float x, float y, float z, float sx, float sy, float sz, string slot, float top, float side = 0f) =>
            new Block { At = new Vector3(x, y, z), Size = new Vector3(sx, sy, sz), Slot = slot, FlatTop = top, FlatSide = side };

        private static readonly Block[][] Boulders =
        {
            new[] { B(0, 0.35f, 0, 1.6f, 1.25f, 1.3f, "stone", 0.6f), B(0.75f, 0.2f, 0.45f, 0.9f, 0.8f, 0.8f, "stonedark", 0.5f) },
            new[]
            {
                B(0, 0.45f, 0, 1.5f, 1.5f, 1.2f, "stone", 0.7f, 0.55f), B(-0.8f, 0.25f, 0.2f, 1.0f, 0.9f, 1.0f, "stonelight", 0.55f),
                B(0.55f, 0.1f, -0.6f, 0.7f, 0.5f, 0.6f, "stonedark", 0.5f)
            },
            new[]
            {
                B(0, 0.6f, 0, 1.3f, 1.9f, 1.1f, "stone", 0.8f, 0.5f), B(0.9f, 0.35f, 0.2f, 1.1f, 1.1f, 1.0f, "stonelight", 0.6f),
                B(-0.8f, 0.2f, -0.3f, 1.0f, 0.7f, 0.9f, "stonedark", 0.5f), B(0.2f, 0.08f, 0.85f, 0.6f, 0.4f, 0.5f, "stone", 0.5f)
            },
            // The rocks of the broken ground. A tall split stone with its fallen half beside it.
            new[]
            {
                B(0, 0.95f, 0, 1.15f, 2.7f, 1.0f, "stone", 0.86f, 0.6f), B(0.72f, 0.5f, 0.3f, 0.95f, 1.6f, 0.9f, "stonelight", 0.75f, 0.6f),
                B(-0.75f, 0.12f, 0.35f, 1.2f, 0.7f, 0.8f, "stonedark", 0.5f)
            },
            // Slabs piled by the weather, each a little out of line.
            new[]
            {
                B(0, 0.15f, 0, 2.1f, 0.85f, 1.7f, "stone", 0.55f), B(0.16f, 0.72f, -0.08f, 1.75f, 0.7f, 1.4f, "stonelight", 0.55f),
                B(-0.14f, 1.2f, 0.06f, 1.4f, 0.65f, 1.2f, "stone", 0.55f), B(0.1f, 1.6f, 0f, 0.95f, 0.5f, 0.85f, "stonelight", 0.5f)
            },
            // A long whale's back.
            new[]
            {
                B(0, 0.3f, 0, 2.7f, 1.35f, 1.4f, "stone", 0.62f), B(1.15f, 0.12f, 0.3f, 1.1f, 0.8f, 1.0f, "stonedark", 0.55f),
                B(-1.1f, 0.25f, -0.25f, 1.2f, 1.0f, 1.1f, "stonelight", 0.6f)
            },
            // A cluster of blocks of three heights.
            new[]
            {
                B(0, 0.6f, 0, 1.25f, 1.9f, 1.15f, "stone", 0.7f, 0.6f), B(0.95f, 0.35f, -0.35f, 1.1f, 1.25f, 1.1f, "stone", 0.62f, 0.6f),
                B(-0.35f, 0.25f, 0.95f, 1.1f, 0.95f, 0.95f, "stonelight", 0.6f), B(-0.95f, 0.1f, -0.2f, 0.8f, 0.6f, 0.8f, "stonedark", 0.5f)
            },
        };

        private static readonly Block[][] Rocks =
        {
            new[] { B(0, 0.3f, 0, 1.5f, 1.0f, 1.2f, "stone", 0.55f) },
            new[] { B(0, 0.35f, 0, 1.3f, 1.1f, 1.1f, "stone", 0.7f, 0.6f), B(0.6f, 0.12f, 0.35f, 0.6f, 0.5f, 0.5f, "stonedark", 0.55f) },
            new[] { B(0, 0.15f, 0, 1.8f, 0.6f, 1.1f, "stone", 0.35f), B(0.3f, 0.42f, -0.05f, 1.0f, 0.55f, 0.8f, "stonelight", 0.4f) },
            // The one that holds the sword (StoneSword): narrow in front of the blade, for whoever pulls it to reach the hilt.
            new[]
            {
                B(0, 0.12f, -0.12f, 1.25f, 1.05f, 1.0f, "stone", 0.72f), B(0.68f, 0.08f, -0.42f, 0.95f, 0.8f, 0.85f, "stonedark", 0.6f, 0.7f),
                B(-0.62f, 0.05f, -0.36f, 0.9f, 0.62f, 0.9f, "stonelight", 0.55f), B(0.08f, 0.2f, -0.78f, 1.1f, 0.95f, 0.6f, "stone", 0.85f)
            },
        };

        /// <summary>The mesh for rocha_grande_N, rocha_N or seixo_N (with "_lod" for the far one), or null.</summary>
        public static Mesh ForModel(string name)
        {
            var far = name.EndsWith("_lod");
            var bare = far ? name.Substring(0, name.Length - 4) : name;
            var cut = bare.LastIndexOf('_');
            if (cut < 0 || !int.TryParse(bare.Substring(cut + 1), out var variant)) return null;
            switch (bare.Substring(0, cut + 1))
            {
                case "rocha_grande_": return Build(Boulders[Mathf.Clamp(variant, 0, Boulders.Length - 1)], 300 + variant * 10, far ? 2 : 3, true, name);
                case "rocha_": return Build(Rocks[Mathf.Clamp(variant, 0, Rocks.Length - 1)], 1 + variant * 2, far ? 1 : 3, true, name);
                case "seixo_": return Build(Pebbles(variant), 600 + variant, 2, false, name);
                default: return null;
            }
        }

        private static Block[] Pebbles(int variant)
        {
            var rng = new System.Random(600 + variant);
            var list = new List<Block>();
            for (var i = 0; i < 3 + variant; i++)
            {
                var a = StylizedTree.Range(rng, 0f, Mathf.PI * 2f);
                var r = StylizedTree.Range(rng, 0.05f, 0.4f);
                var s = StylizedTree.Range(rng, 0.18f, 0.42f);
                list.Add(B(Mathf.Cos(a) * r, s * 0.15f, Mathf.Sin(a) * r, s * 1.2f, s * 0.6f, s, new[] { "stone", "stonelight", "stonedark" }[i % 3], 0.5f));
            }

            return list.ToArray();
        }

        /// <summary>0 below lo, 1 above hi, smooth between (shader smoothstep; Mathf.SmoothStep is not that).</summary>
        private static float Ramp(float lo, float hi, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lo, hi, x));

        private static Mesh Build(Block[] blocks, int seed, int detail, bool moss, string name)
        {
            var b = new StylizedTree.Builder();
            var sphere = StylizedTree.UnitSphere(detail);
            var bottom = float.MaxValue;
            var top = float.MinValue;
            foreach (var block in blocks)
            {
                bottom = Mathf.Min(bottom, block.At.y - block.Size.y * 0.5f);
                top = Mathf.Max(top, block.At.y + block.Size.y * 0.5f);
            }

            for (var k = 0; k < blocks.Length; k++)
            {
                var block = blocks[k];
                var rng = new System.Random(seed + k);
                // Gentle low-frequency lumps keep the mass from looking machined; a little noise breaks symmetry.
                var dirs = new Vector3[4];
                var amps = new float[4];
                for (var d = 0; d < 4; d++)
                {
                    dirs[d] = new Vector3(StylizedTree.Range(rng, -1f, 1f), StylizedTree.Range(rng, -0.6f, 0.6f), StylizedTree.Range(rng, -1f, 1f)).normalized;
                    amps[d] = StylizedTree.Range(rng, -0.07f, 0.07f);
                }

                // Fracture planes shave broad faces off the mass, so the block reads as split stone with flat
                // facets and worn edges (like the dressed blocks of the ruins) instead of a soft pebble.
                // Each plane keeps a faint bulge and its own shade, the way neighbouring faces weather apart.
                var cuts = 6 + rng.Next(4);
                var planes = new Vector3[cuts];
                var depths = new float[cuts];
                var shades = new float[cuts];
                var spin = StylizedTree.Range(rng, 0f, Mathf.PI * 2f);
                for (var c = 0; c < cuts; c++)
                {
                    var angle = spin + c * Mathf.PI * 2f / cuts + StylizedTree.Range(rng, -0.35f, 0.35f);
                    var rise = c % 3 == 2 ? StylizedTree.Range(rng, 0.55f, 1.1f) : StylizedTree.Range(rng, -0.35f, 0.4f);
                    planes[c] = new Vector3(Mathf.Cos(angle), rise, Mathf.Sin(angle)).normalized;
                    depths[c] = StylizedTree.Range(rng, 0.29f, 0.41f);
                    shades[c] = StylizedTree.Range(rng, 0.9f, 1.07f);
                }

                var turn = Quaternion.Euler(0f, k * 37f, 0f);
                var color = NaturePalette.Slot(block.Slot);
                var center = new Vector4(block.At.x, block.At.y, block.At.z, 1f);
                var start = b.Vertices.Count;
                var local = new Vector3[sphere.Vertices.Count];
                var tone = new float[sphere.Vertices.Count];
                for (var v = 0; v < sphere.Vertices.Count; v++)
                {
                    var n = sphere.Vertices[v];
                    var lump = 1f;
                    for (var d = 0; d < 4; d++) lump += amps[d] * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, dirs[d])), 2f);
                    lump += (StylizedTree.Noise(n * 2.3f + Vector3.one * (seed + k)) - 0.5f) * 0.06f;
                    var p = n * 0.5f * lump;
                    var shade = 1f;
                    var deepest = 0f;
                    for (var c = 0; c < cuts; c++)
                    {
                        var excess = Vector3.Dot(p, planes[c]) - depths[c];
                        if (excess <= 0f) continue;
                        p -= planes[c] * (excess * 0.94f);
                        if (excess > deepest)
                        {
                            deepest = excess;
                            shade = shades[c];
                        }
                    }

                    // Sheared flat top (and side), the worn look of the rocks, with the rim kept round.
                    if (p.y > 0.5f * block.FlatTop) p.y = 0.5f * block.FlatTop + (p.y - 0.5f * block.FlatTop) * 0.1f;
                    if (block.FlatSide > 0f && p.x > 0.5f * block.FlatSide) p.x = 0.5f * block.FlatSide + (p.x - 0.5f * block.FlatSide) * 0.12f;
                    local[v] = p;
                    tone[v] = shade;
                }

                // Smooth normals from the displaced shell itself.
                var normals = new Vector3[local.Length];
                for (var t = 0; t < sphere.Triangles.Count; t += 3)
                {
                    int i0 = sphere.Triangles[t], i1 = sphere.Triangles[t + 1], i2 = sphere.Triangles[t + 2];
                    var face = Vector3.Cross(local[i1] - local[i0], local[i2] - local[i0]);
                    if (Vector3.Dot(face, local[i0] + local[i1] + local[i2]) < 0f) face = -face;
                    normals[i0] += face;
                    normals[i1] += face;
                    normals[i2] += face;
                }

                for (var v = 0; v < local.Length; v++)
                {
                    var p = block.At + turn * Vector3.Scale(local[v], block.Size);
                    var n = (turn * new Vector3(normals[v].x / block.Size.x, normals[v].y / block.Size.y, normals[v].z / block.Size.z)).normalized;
                    var height = Mathf.InverseLerp(bottom, top, p.y);
                    var c = color * (Mathf.Lerp(0.74f, 1.06f, Mathf.SmoothStep(0f, 1f, height)) * tone[v]);
                    // UV0.x describes how exposed this shelf is to moss. Its edge and
                    // the stone grain are painted in world space for both LODs.
                    float shelf = moss ? Ramp(0.15f, 0.89f, n.y) * Ramp(0.33f, 0.74f, height) : 0f;
                    c.a = 0f;
                    b.Add(p, n, c, center, new Vector2(shelf, -4f));
                }

                for (var t = 0; t < sphere.Triangles.Count; t += 3)
                    b.Tri(start + sphere.Triangles[t], start + sphere.Triangles[t + 1], start + sphere.Triangles[t + 2], block.At);
            }

            return StylizedTree.Finish(b, name);
        }
    }
}
