using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The trodden surface of every path, drawn as a thin strip laid on the terrain: smooth curves and a ragged
    /// edge that the 2.5 m terrain faces alone cannot draw. Packed earth in the middle; past the path's width the
    /// strip keeps going and fades, in patches, into the exact color of the ground beside it, so earth gives way to
    /// grass gradually. Drawn with the terrain's own shader. Purely visual: the walkable ground is the terrain.
    /// </summary>
    public static class PathRibbonBuilder
    {
        // Across the path, in half widths; |a| <= 1 is the trodden earth, beyond it the fade into the ground.
        private static readonly float[] Across = { -1.55f, -1.25f, -1f, -0.7f, -0.35f, 0f, 0.35f, 0.7f, 1f, 1.25f, 1.55f };
        private const float Approach = 6f;

        // Distances along the path increase in the opposite direction to the Foz bridge.
        // Resolve each end by arc length, including the extra boards over the two banks.
        private readonly struct Crossing
        {
            public readonly float Entry, Exit, HalfWidth, Deck;
            public readonly P2 Start, End, Axis;

            public Crossing(RegionTerrain.BridgeSpan span, float a, float b)
            {
                Axis = (a < b ? span.B - span.A : span.A - span.B).Normalized;
                Entry = Mathf.Min(a, b) - BridgeBuilder.Overlap;
                Exit = Mathf.Max(a, b) + BridgeBuilder.Overlap;
                Start = (a < b ? span.A : span.B) - Axis * BridgeBuilder.Overlap;
                End = (a < b ? span.B : span.A) + Axis * BridgeBuilder.Overlap;
                HalfWidth = span.Data.width * 0.5f;
                Deck = span.Deck;
            }
        }

        public static GameObject Build(Transform parent, RegionTerrain terrain, HeightField field, Material material)
        {
            var data = terrain.Data;
            var root = new GameObject("Trilhas");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(data.originX, data.lakeLevel, data.originZ);
            for (var i = 0; i < terrain.PathCount; i++)
            {
                var mesh = BuildPath(terrain, field, i);
                if (mesh == null) continue;
                var go = new GameObject(terrain.PathDataOf(i).name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return root;
        }

        private static Mesh BuildPath(RegionTerrain terrain, HeightField field, int index)
        {
            var line = terrain.PathLineOf(index);
            var data = terrain.PathDataOf(index);
            var lift = data.kind == "principal" ? 0.07f : data.kind == "secundaria" ? 0.06f : 0.05f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var open = false;
            const float step = 0.9f;
            var seed = terrain.Data.seed + index * 13;
            var crossings = new List<Crossing>();
            foreach (var span in terrain.Bridges)
                if (line.Nearest(span.A, out var a) < 0.25f && line.Nearest(span.B, out var b) < 0.25f)
                    crossings.Add(new Crossing(span, a, b));

            for (var s = 0f; s <= line.Length + 0.01f; s += step)
            {
                var crossing = default(Crossing);
                var distance = float.PositiveInfinity;
                var entering = false;
                foreach (var candidate in crossings)
                {
                    var d = Mathf.Max(candidate.Entry - s, s - candidate.Exit);
                    if (d >= distance) continue;
                    crossing = candidate;
                    distance = d;
                    entering = candidate.Entry - s > s - candidate.Exit;
                }

                if (distance < -step * 0.5f)
                {
                    open = false;
                    continue;
                }

                // Replace the nearest row by an exact transverse seam. Extra close rows let the
                // compacted shoulder roll down into contact shadow just below the last plank.
                if (distance < step * 0.5f)
                {
                    var at = entering ? crossing.Entry : crossing.Exit;
                    if (entering) Row(at - 0.22f, crossing, 0.22f, true);
                    Row(at, crossing, 0f, entering);
                    if (!entering) Row(at + 0.22f, crossing, 0.22f, false);
                }
                else
                {
                    // Follow the steeper banks at half pitch without shifting the sample phase
                    // anywhere else along the path.
                    var refine = distance >= step && distance <= Approach;
                    if (refine && !entering) Row(s - step * 0.5f, crossing, distance - step * 0.5f, false);
                    Row(s, crossing, distance, entering);
                    if (refine && entering) Row(s + step * 0.5f, crossing, distance - step * 0.5f, true);
                }
            }

            void Row(float s, Crossing crossing, float distance, bool entering)
            {
                var p = line.At(Mathf.Clamp(s, 0f, line.Length), out var dir);
                if (distance >= Approach && OverWater(terrain, field, p))
                {
                    open = false;
                    return;
                }

                var half = terrain.PathHalfWidth(index, s);
                var left = dir.Left;
                var blend = RegionMath.SmoothStep(0f, Approach, distance);
                var start = vertices.Count;
                for (var k = 0; k < Across.Length; k++)
                {
                    var a = Across[k];
                    // Ragged edges: the vertices past the middle wander in and out along the path.
                    // One wander per side, growing outward, so the rows never fold over each other.
                    var side = Mathf.Sign(a);
                    var edge = (RegionMath.Noise(s / 1.7f, side * 5f, seed) * 0.32f + RegionMath.Noise(s / 6f, side * 9f, seed + 1) * 0.25f) *
                               Mathf.InverseLerp(0.35f, 1f, Mathf.Abs(a));
                    var off = a * half * 1.05f + Mathf.Sign(a) * edge;
                    var point = p + left * off;
                    if (distance < Approach)
                    {
                        var lip = entering ? crossing.Start : crossing.End;
                        var run = crossing.Axis * ((entering ? -1f : 1f) * distance * 0.65f);
                        var aligned = lip + run + crossing.Axis.Left * (a * crossing.HalfWidth);
                        point = P2.Lerp(aligned, point, blend);
                    }
                    var u = point.u;
                    var v = point.v;
                    if (!field.Contains(u, v))
                    {
                        u = Mathf.Clamp(u, 0f, field.Data.sizeU);
                        v = Mathf.Clamp(v, 0f, field.Data.sizeV);
                    }

                    var top = field.Height(u, v) + lift * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(0.7f, 1.55f, Mathf.Abs(a)));
                    var color = SurfaceColor(field, u, v, a, s, seed);
                    if (distance < Approach)
                    {
                        var shade = 1f - RegionMath.SmoothStep(0f, 0.62f, distance);
                        var wear = 1f - RegionMath.SmoothStep(0.8f, 1.35f, Mathf.Abs(a));
                        top = Mathf.Lerp(top, Mathf.Min(top, crossing.Deck - 0.025f), shade * wear);
                        color *= 1f - (0.26f * shade + 0.07f * (1f - blend)) * wear;
                    }
                    vertices.Add(new Vector3(u, top, v));
                    normals.Add(Normal(field, u, v));
                    colors.Add(color);
                }

                if (open)
                {
                    var prev = start - Across.Length;
                    for (var k = 0; k < Across.Length - 1; k++)
                    {
                        // Clockwise seen from above (Unity's front face).
                        triangles.Add(prev + k);
                        triangles.Add(start + k + 1);
                        triangles.Add(start + k);
                        triangles.Add(prev + k);
                        triangles.Add(prev + k + 1);
                        triangles.Add(start + k + 1);
                    }
                }

                open = true;
            }

            if (triangles.Count == 0) return null;
            foreach (var crossing in crossings)
            {
                Gravel(crossing.Start, crossing.Axis * -1f, crossing.HalfWidth, seed + (int)crossing.Entry);
                Gravel(crossing.End, crossing.Axis, crossing.HalfWidth, seed + (int)crossing.Exit);
            }

            // Tiny chips pressed into the earth gather in two loose fans by each pair of posts.
            // They share the trail mesh, material and culling, with no extra colliders or draws.
            void Gravel(P2 lip, P2 outward, float half, int salt)
            {
                for (var i = 0; i < 48; i++)
                {
                    float RandomAt(int key) => RegionMath.Hash01(salt, i, key);
                    var size = Mathf.Lerp(0.018f, 0.076f, RandomAt(0) * RandomAt(0));
                    var lateral = half * (i % 2 == 0 ? 1f : -1f) * (0.18f + 0.93f * Mathf.Sqrt(RandomAt(1)));
                    var p = lip + outward * (0.12f + RandomAt(2) * RandomAt(2) * 1.25f) + outward.Left * lateral;
                    var y = field.Height(p.u, p.v);
                    var c = Color.Lerp(new Color(0.41f, 0.34f, 0.27f, 0f), new Color(0.85f, 0.75f, 0.57f, 0f), RandomAt(3));
                    var center = vertices.Count;
                    var top = new Vector3(p.u, y + lift + size * 0.42f, p.v);
                    vertices.Add(top);
                    colors.Add(c);
                    normals.Add(Vector3.up);
                    for (var n = 0; n < 5; n++)
                    {
                        var angle = RandomAt(4) * (Mathf.PI * 2f) + n * (Mathf.PI * 0.4f);
                        var r = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle) * 0.72f);
                        var extent = r * (size * (1f + RandomAt(5 + n) * 0.42f));
                        vertices.Add(top + extent * 0.72f - Vector3.up * (size * 0.21f));
                        normals.Add((Vector3.up + r).normalized);
                        colors.Add(c * 0.89f);
                        vertices.Add(new Vector3(p.u, y - 0.018f, p.v) + extent);
                        normals.Add(r.normalized);
                        colors.Add(c * 0.59f);
                        var cur = center + 1 + n * 2;
                        var next = center + 1 + (n + 1) % 5 * 2;
                        triangles.Add(center);
                        triangles.Add(next);
                        triangles.Add(cur);
                        triangles.Add(cur);
                        triangles.Add(next);
                        triangles.Add(next + 1);
                        triangles.Add(cur);
                        triangles.Add(next + 1);
                        triangles.Add(cur + 1);
                    }
                }
            }

            var mesh = new Mesh { name = "Trilha " + data.id };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>On a bridge span or in a stream ford there is no earth to draw.</summary>
        private static bool OverWater(RegionTerrain terrain, HeightField field, P2 p)
        {
            foreach (var b in terrain.Bridges)
            {
                var d = RegionMath.SegmentDistance(p, b.A, b.B, out var t);
                if (d < b.Data.width && t > 0.0f && t < 1f) return true;
            }

            return field.Contains(p.u, p.v) && field.Nearest(p.u, p.v).Water != WaterKind.None;
        }

        private static Vector3 Normal(HeightField field, float u, float v)
        {
            const float e = 0.5f;
            var dx = (field.Height(u + e, v) - field.Height(u - e, v)) / (2f * e);
            var dz = (field.Height(u, v + e) - field.Height(u, v - e)) / (2f * e);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        private static readonly Color Center = new Color(0.80f, 0.65f, 0.43f);
        private static readonly Color Middle = new Color(0.76f, 0.61f, 0.40f);
        private static readonly Color Wet = new Color(0.56f, 0.45f, 0.30f);

        private static Color SurfaceColor(HeightField field, float u, float v, float across, float s, int seed)
        {
            var c = Color.Lerp(Center, Middle, Mathf.Abs(across));
            // Patches of lighter dust and darker packed earth along the way.
            var patch = RegionMath.Noise(s / 4f, across * 2f, seed + 7) * 0.06f;
            c = new Color(c.r + patch, c.g + patch, c.b + patch * 0.6f);
            ref var sample = ref field.Nearest(u, v);
            var wet = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 5f, Mathf.Min(sample.StreamDistance, sample.LakeDistance)));
            c = Color.Lerp(c, Wet, wet * 0.7f);
            var shade = Mathf.Max(sample.Forest, sample.SparseForest * 0.5f);
            c = Color.Lerp(c, new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f), shade);

            // How much earth shows: all of it on the trodden width, then fading out in irregular tongues.
            var reach = Mathf.Abs(across);
            var tongues = RegionMath.Noise(s / 2.3f, across * 3f, seed + 11) * 0.35f + RegionMath.Noise(s / 0.9f, across * 7f, seed + 13) * 0.15f;
            var earth = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1.5f, reach + tongues));
            var ground = NaturePalette.Ground(sample, field.Height(u, v), field.NormalY(u, v), 0.5f);
            var result = Color.Lerp(ground, c, earth);
            result.a = 0f;
            return result;
        }
    }
}
