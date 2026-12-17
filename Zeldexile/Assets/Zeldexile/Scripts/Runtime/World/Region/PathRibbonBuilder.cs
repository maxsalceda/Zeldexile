using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The trodden surface of every path, drawn as a thin strip laid on the terrain: smooth curves and a ragged
    /// edge that the 2.5 m terrain faces alone cannot draw. Packed earth in the middle; past the path's width the
    /// strip keeps going and fades, in patches, into the exact color of the ground beside it, so earth gives way to
    /// grass gradually. Purely visual: the walkable ground is the terrain.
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
            var verge = root.AddComponent<TrailWear>();
            var shader = Shader.Find("Zeldexile/Trail");
            if (shader != null)
            {
                material = RegionAssets.Own(root, new Material(shader) { name = "Terra batida" });
                var fire = TrailWear.Hearth(field);
                material.SetVector("_Hearth", new Vector4(fire.u + data.originX, fire.v + data.originZ, 0f, 0f));
            }
            var ground = new GroundColors(field);
            for (var i = 0; i < terrain.PathCount; i++)
                Draw(terrain.PathDataOf(i).name, BuildPath(terrain, field, i, verge, ground));
            Draw("Clareira da fogueira", CampGround(field, ground));
            return root;

            void Draw(string name, Mesh mesh)
            {
                if (mesh == null) return;
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(root, mesh);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static Mesh BuildPath(RegionTerrain terrain, HeightField field, int index, TrailWear verge, GroundColors ground)
        {
            var line = terrain.PathLineOf(index);
            var data = terrain.PathDataOf(index);
            var lift = data.kind == "principal" ? 0.07f : data.kind == "secundaria" ? 0.06f : 0.05f;
            var traffic = data.kind == "principal" ? 1f : data.kind == "secundaria" ? 0.42f : 0f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var marks = new List<Vector4>();
            var triangles = new List<int>();
            var deposits = new List<(P2 edge, P2 across, int seed)>();
            var open = false;
            const float step = 0.9f;
            var seed = terrain.Data.seed + index * 13;
            var crossings = new List<Crossing>();
            foreach (var span in terrain.Bridges)
                if (line.Nearest(span.A, out var a) < 0.25f && line.Nearest(span.B, out var b) < 0.25f)
                    crossings.Add(new Crossing(span, a, b));

            for (var s = 0f; s < line.Length - 0.01f; s += step)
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
            // Meet the very first row again, including width, edge noise and tangent.
            if (line.Closed && open) Row(0f, default, float.PositiveInfinity, false);

            void Row(float s, Crossing crossing, float distance, bool entering, bool subdivide = true)
            {
                var p = line.At(Mathf.Clamp(s, 0f, line.Length), out var dir);
                var tight = false;
                var limit = distance >= Approach ? RoundBend(line, s, ref p, ref dir, out tight) : 0f;
                if (subdivide && tight && s >= step && distance > Approach + step)
                {
                    Row(s - step * (2f / 3f), crossing, distance, entering, false);
                    Row(s - step / 3f, crossing, distance, entering, false);
                }
                if (distance >= Approach && OverWater(terrain, field, p))
                {
                    open = false;
                    return;
                }

                var seam = line.Closed ? RegionMath.SmoothStep(line.Length - 5f, line.Length, s) : 0f;
                var half = terrain.PathHalfWidth(index, s);
                if (seam > 0f) half = Mathf.Lerp(half, terrain.PathHalfWidth(index, 0f), seam);
                float Wander(float at, float side) =>
                    RegionMath.Noise(at / 1.7f, side * 5f, seed) * 0.32f +
                    RegionMath.Noise(at / 6f, side * 9f, seed + 1) * 0.25f;
                var positive = Wander(s, 1f);
                var negative = Wander(s, -1f);
                if (seam > 0f)
                {
                    positive = Mathf.Lerp(positive, Wander(0f, 1f), seam);
                    negative = Mathf.Lerp(negative, Wander(0f, -1f), seam);
                }
                var left = dir.Left;
                var blend = RegionMath.SmoothStep(0f, Approach, distance);
                var start = vertices.Count;
                P2 leftEdge = default, rightEdge = default, centerline = default;
                for (var k = 0; k < Across.Length; k++)
                {
                    var a = Across[k];
                    // Ragged edges: the vertices past the middle wander in and out along the path.
                    // One wander per side, growing outward, so the rows never fold over each other.
                    var side = Mathf.Sign(a);
                    var wander = a > 0 ? positive : negative;
                    var edge = wander * Mathf.InverseLerp(0.35f, 1f, Mathf.Abs(a));
                    var off = a * half * 1.05f + side * edge;
                    var compress = limit * side > 0f
                        ? Mathf.Clamp01(Mathf.Abs(limit) / (1.55f * half * 1.05f + wander)) : 1f;
                    var point = p + left * (off * compress);
                    if (distance < Approach)
                    {
                        var lip = entering ? crossing.Start : crossing.End;
                        var run = crossing.Axis * ((entering ? -1f : 1f) * distance * 0.65f);
                        var aligned = lip + run + crossing.Axis.Left * (a * crossing.HalfWidth);
                        point = P2.Lerp(aligned, point, blend);
                    }
                    var u = point.u;
                    var v = point.v;
                    if (a == 1f) leftEdge = compress < 1f ? p + left * off : point;
                    if (a == -1f) rightEdge = compress < 1f ? p + left * off : point;
                    if (a == 0f) centerline = point;
                    if (!field.Contains(u, v))
                    {
                        u = Mathf.Clamp(u, 0f, field.Data.sizeU);
                        v = Mathf.Clamp(v, 0f, field.Data.sizeV);
                    }

                    a *= compress;
                    var top = field.Height(u, v) + lift * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(0.7f, 1.55f, Mathf.Abs(a)));
                    var color = ground.At(u, v);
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
                    marks.Add(new Vector4(a, s, TrailWear.CampEdge(field, point), traffic));
                }
                verge.Add(centerline, leftEdge, rightEdge);

                // Runoff leaves the occasional little bank of larger stones along one
                // shoulder. Keep the walking lane, bridge mouths and camp apron clear.
                var salt = RegionMath.Hash(seed, Mathf.RoundToInt(s * 10f));
                if (distance > Approach && limit == 0f && s > 0.1f &&
                    (salt & 1023) < 41f + 35f * traffic && TrailWear.CampEdge(field, centerline) > 2f)
                {
                    var edge = (salt & 1024) == 0 ? rightEdge : leftEdge;
                    var offset = edge - centerline;
                    if (field.Contains(edge.u, edge.v) && field.NormalY(edge.u, edge.v) > 0.97f)
                        deposits.Add((edge, offset.Normalized, unchecked((int)salt)));
                }

                if (open)
                {
                    var prev = start - Across.Length;
                    for (var k = 0; k < Across.Length - 1; k++)
                    {
                        // Follow crests by choosing the diagonal closest to the actual soil.
                        // Both splits wind clockwise seen from above.
                        var a = prev + k;
                        var b = start + k;
                        if (Deviation(a, b + 1) > Deviation(a + 1, b) + 0.004f)
                        {
                            Face(a, a + 1, b);
                            Face(a + 1, b + 1, b);
                        }
                        else
                        {
                            Face(a, b + 1, b);
                            Face(a, a + 1, b + 1);
                        }
                    }
                }

                open = true;
            }

            float Deviation(int a, int b)
            {
                var mid = (vertices[a] + vertices[b]) * 0.5f;
                var reach = Mathf.Abs((marks[a].x + marks[b].x) * 0.5f);
                var raised = lift * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(0.7f, 1.55f, reach));
                return Mathf.Abs(field.Height(mid.x, mid.z) + raised - mid.y);
            }

            void Face(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            if (triangles.Count == 0) return null;
            var soilVertices = vertices.Count;
            foreach (var (edge, across, salt) in deposits)
            {
                for (var i = 0; i < 3; i++)
                {
                    float RandomAt(int key) => RegionMath.Hash01(salt, i, key);
                    var size = i == 0 ? 0.11f + RandomAt(0) * 0.096f : 0.034f + RandomAt(0) * 0.062f;
                    var along = (i == 0 ? 0f : i == 1 ? -1f : 1f) * (0.18f + 0.27f * RandomAt(1));
                    var point = edge + across * ((RandomAt(2) - 0.48f) * 0.32f) + across.Left * along;
                    if (field.Contains(point.u, point.v)) Stone(point, size, lift * 0.70f + size * 0.23f, salt, i, true);
                }
            }
            foreach (var crossing in crossings)
            {
                Gravel(crossing.Start, crossing.Axis * -1f, crossing.HalfWidth, seed + (int)crossing.Entry);
                Gravel(crossing.End, crossing.Axis, crossing.HalfWidth, seed + (int)crossing.Exit);
            }
            for (var i = soilVertices; i < vertices.Count; i++)
                marks.Add(new Vector4(0f, 0f, 0f, -2f)); // modelled gravel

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
                    Stone(p, size, lift + size * 0.42f, salt, i, false);
                }
            }

            void Stone(P2 p, float size, float elevation, int salt, int i, bool flat)
            {
                float RandomAt(int key) => RegionMath.Hash01(salt, i, key);
                var y = field.Height(p.u, p.v);
                var c = Color.Lerp(new Color(0.41f, 0.34f, 0.27f, 0f), new Color(0.85f, 0.75f, 0.57f, 0f), RandomAt(3));
                if (flat) c = Color.Lerp(c, new Color(0.57f, 0.55f, 0.48f, 0f), 0.49f);
                var center = vertices.Count;
                var top = new Vector3(p.u, y + elevation, p.v);
                vertices.Add(top);
                colors.Add(c);
                normals.Add(Vector3.up);
                for (var n = 0; n < 5; n++)
                {
                    var angle = RandomAt(4) * (Mathf.PI * 2f) + n * (Mathf.PI * 0.4f);
                    var r = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle) * 0.72f);
                    var extent = r * (size * (1f + RandomAt(5 + n) * 0.42f));
                    vertices.Add(top + extent * 0.72f - Vector3.up * (size * (flat ? 0.076f : 0.21f)));
                    normals.Add((Vector3.up + r).normalized);
                    colors.Add(c * 0.89f);
                    vertices.Add(new Vector3(p.u, y - 0.018f, p.v) + extent);
                    normals.Add(r.normalized);
                    colors.Add(c * 0.59f);
                    var cur = center + 1 + n * 2;
                    var next = center + 1 + (n + 1) % 5 * 2;
                    Face(center, next, cur);
                    Face(cur, next, next + 1);
                    Face(cur, next + 1, cur + 1);
                }
            }

            var mesh = new Mesh { name = "Trilha " + data.id };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, marks);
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

        // Quadratic joins on short stretches around corners. The signed return value is
        // the distance to the angle bisector along this row: stop the inside edge there
        // to avoid folded triangles on the switchbacks. Zero means no restriction.
        private static float RoundBend(Polyline line, float s, ref P2 p, ref P2 direction, out bool tight)
        {
            tight = false;
            var i = line.SegmentAt(s);
            if (line.Distance[i + 1] - s < s - line.Distance[i]) i++;
            if (!line.Closed && (i == 0 || i == line.SegmentCount)) return 0f;
            var delta = s - line.Distance[i];
            if (Mathf.Abs(delta) >= 20f) return 0f;
            var pivot = line.Points[i];
            var arrive = pivot - line.Points[i == 0 ? line.SegmentCount - 1 : i - 1];
            var depart = line.Points[i == line.SegmentCount ? 1 : i + 1] - pivot;
            var reach = Mathf.Min(5.6f, Mathf.Min(arrive.Length, depart.Length) * 0.45f);
            arrive = arrive.Normalized;
            depart = depart.Normalized;
            var dot = P2.Dot(arrive, depart);
            if (dot < -0.15f) reach = Mathf.Min(3.1f, reach);
            var tangent = direction;
            if (Mathf.Abs(delta) < reach)
            {
                tight = dot < -0.45f && Mathf.Abs(delta) < 1.1f;
                var t = 0.5f + delta / (reach * 2f);
                p = pivot + depart * (reach * t * t) - arrive * (reach * (1f - t) * (1f - t));
                tangent = P2.Lerp(arrive, depart, t);
                direction = tangent.Normalized;
            }
            if (dot > 0.2f) return 0f;
            var cotangent = Mathf.Sqrt(Mathf.Max(0.001f, (1f + dot) / (1f - dot)));
            return Mathf.Sign(P2.Cross(arrive, depart)) * Mathf.Max(Mathf.Abs(delta), reach)
                   * tangent.Length * cotangent * 0.965f;
        }

        private static Mesh CampGround(HeightField field, GroundColors ground)
        {
            const int side = 49;
            var hearth = TrailWear.Hearth(field);
            var vertices = new List<Vector3>(side * side);
            var normals = new List<Vector3>(side * side);
            var colors = new List<Color>(side * side);
            var marks = new List<Vector4>(side * side);
            var faces = new List<int>();
            for (var j = 0; j < side; j++)
            for (var i = 0; i < side; i++)
            {
                var p = hearth + new P2(i / 3f - 8.5f, j / 3f - 7.5f);
                var edge = TrailWear.CampEdge(field, p);
                var top = field.Height(p.u, p.v) + 0.016f;
                vertices.Add(new Vector3(p.u, top, p.v));
                normals.Add(Normal(field, p.u, p.v));
                var soil = ground.At(p.u, p.v);
                soil.a *= TrailWear.CampShade(p - hearth);
                colors.Add(soil);
                marks.Add(new Vector4(0f, P2.Distance(p, hearth), edge, -1f));
                if (i == 0 || j == 0) continue;
                var at = j * side + i;
                if (edge > 1.12f && marks[at - 1].z > 1.12f &&
                    marks[at - side].z > 1.12f && marks[at - side - 1].z > 1.12f) continue;
                faces.Add(at);
                faces.Add(at - side);
                faces.Add(at - side - 1);
                faces.Add(at);
                faces.Add(at - side - 1);
                faces.Add(at - 1);
            }
            var mesh = new Mesh { name = "Terra junto ao fogo" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, marks);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Sample the same triangle and vertex colours as the surrounding terrain. A nearest
        // sample would leave a 2.5 m checkerboard at the edge of a narrow trail.
        private sealed class GroundColors
        {
            private readonly HeightField _field;
            private readonly Dictionary<int, Color> _cache = new();

            public GroundColors(HeightField field) => _field = field;

            public Color At(float u, float v)
            {
                var x = u / _field.Cell;
                var z = v / _field.Cell;
                var i = Mathf.FloorToInt(x);
                var j = Mathf.FloorToInt(z);
                x -= i;
                z -= j;
                var diagonal = _field.MainDiagonal(i, j);
                var a = diagonal ? 1f - Mathf.Max(x, z) : Mathf.Max(0f, 1f - x - z);
                var c = diagonal ? Mathf.Min(x, z) : Mathf.Max(0f, x + z - 1f);
                return Corner(i, j) * a + Corner(i + 1, j + 1) * c +
                       Corner(i + 1, j) * (x - c) + Corner(i, j + 1) * (z - c);
            }

            private Color Corner(int i, int j)
            {
                i = Mathf.Clamp(i, 0, _field.CountU - 1);
                j = Mathf.Clamp(j, 0, _field.CountV - 1);
                var key = i + j * _field.CountU;
                if (_cache.TryGetValue(key, out var color)) return color;
                var u = i * _field.Cell;
                var v = j * _field.Cell;
                var hash = Mathf.Abs(Mathf.Sin(u * 12.9898f + v * 78.233f) * 43758.5453f) % 1f;
                ref var s = ref _field.At(i, j);
                color = NaturePalette.Ground(s, s.H, _field.NormalY(u, v), hash);
                var water = 1f - RegionMath.SmoothStep(0.5f, 5f, Mathf.Min(s.StreamDistance, s.LakeDistance));
                color.a = 1f - water * 0.20f - Mathf.Max(s.Forest, 0.5f * s.SparseForest) * 0.19f;
                _cache.Add(key, color);
                return color;
            }
        }
    }
}
