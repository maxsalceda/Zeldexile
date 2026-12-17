using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>Local X crosses the stream-facing planks, Z follows the road.
    /// Keep structural timber and close-up trim in separate, static meshes.</summary>
    internal sealed class BridgeCarpentry : MonoBehaviour
    {
        internal const float BeamDepth = 0.35f;
        private static readonly Color Oak = new Color(0.49f, 0.304f, 0.18f, 0f);
        private static readonly Color Heartwood = new Color(0.35f, 0.21f, 0.14f, 0f);
        private static readonly Color Hemp = new Color(0.86f, 0.69f, 0.42f, 0.5f);
        private static readonly Color Iron = new Color(0.20f, 0.23f, 0.24f, 0.75f);
        private static readonly Color Copper = new Color(0.86f, 0.51f, 0.18f, 0.75f);
        private static readonly Color Patina = new Color(0.06f, 0.40f, 0.39f, 0.75f);
        private static readonly Vector3 Up = Vector3.up;
        private static readonly Vector3 Right = Vector3.right;
        private static readonly Vector3 Along = Vector3.forward;

        private Builder _frame, _trim;
        private Mesh _timbers, _fittings;
        private Material _material;
        private System.Random _random;
        private float _width, _water;
        private float _previousZ, _previousDrop;
        private float BeamX => _width * 0.5f - 0.30f;
        private float Range(float a, float b) => Mathf.Lerp(a, b, (float)_random.NextDouble());
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Color Shade(Color c, float scale) => new Color(c.r * scale, c.g * scale, c.b * scale, c.a);

        internal void Build(float width, float length, float water, System.Random random)
        {
            _width = width;
            _water = water;
            _random = random;
            _frame = new Builder();
            _trim = new Builder();
            float total = length + 2f * BridgeBuilder.Overlap;
            int count = Mathf.Max(1, Mathf.RoundToInt(total / 0.31f));
            float pitch = total / count;
            for (int i = 0; i < count; i++)
                Plank((i + 0.5f) * pitch - total * 0.5f, pitch);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * BeamX;
                Beam(V(x, -0.224f, -total / 2f), V(x, -0.224f, total / 2f), 0.245f, 0.252f, Heartwood);
                Rail(side, length);
            }
        }

        internal void Finish()
        {
            _material = new Material(Shader.Find("Zeldexile/Bridge")) { name = "Cedro, cânhamo e cobre" };
            _timbers = Bake(_frame, gameObject, "Tabuleiro e cavaletes");
            var details = new GameObject("Ferragens e nós");
            details.transform.SetParent(transform, false);
            _fittings = Bake(_trim, details, details.name);
            var renderer = details.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lod = details.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.235f, new Renderer[] { renderer }) });
            lod.RecalculateBounds();
            _frame = _trim = null;
            _random = null;
        }

        private Mesh Bake(Builder builder, GameObject host, string label)
        {
            var mesh = StylizedTree.Finish(builder, label);
            var bounds = mesh.bounds;
            bounds.Expand(0.55f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            host.AddComponent<MeshRenderer>().sharedMaterial = _material;
            return mesh;
        }

        private void OnDestroy()
        {
            Release(_timbers);
            Release(_fittings);
            Release(_material);
        }

        private static void Release(Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

        private void Plank(float z, float pitch)
        {
            // Keep the gaps narrow even at the ends. The slight skew and raised
            // edges belong to the boards only, never to the walking surface.
            var pivot = V(Range(-0.023f, 0.023f), -0.05f + Range(-0.004f, 0.007f), z);
            var rotation = Quaternion.Euler(0f, Range(-0.18f, 0.18f), Range(-0.22f, 0.22f));
            float extent = _width / 2f + Range(0.075f, 0.18f);
            var end = rotation * Right * extent;
            float t = Range(0f, 1f);
            var wood = Color.Lerp(new Color(0.56f, 0.345f, 0.19f, 0.25f),
                                  new Color(0.76f, 0.545f, 0.32f, 0.25f), t);
            var shape = Rectangle(pitch - Range(0.012f, 0.022f), 0.10f, Range(0.008f, 0.016f));
            Extrude(_frame, pivot - end, pivot + end, rotation * Along, shape, wood);

            // Hand-forged studs driven into the underlying stringers.
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var point = pivot + rotation * V(sign * BeamX + Range(-0.022f, 0.022f), 0.05f, Range(-0.028f, 0.028f));
                var normal = rotation * Up;
                var tint = Shade(Iron, Range(0.68f, 1.3f));
                Turn(_trim, point - normal * 0.004f, point + normal * 0.010f, 0.034f, 0.025f, tint, 5);
            }
        }

        private void Rail(int side, float length)
        {
            int bays = Mathf.Max(1, Mathf.CeilToInt(length / 4.2f));
            float x = side * (_width / 2f + 0.10f);
            Vector3 previous = default;
            Vector3 previousLower = default;
            for (int i = 0; i <= bays; i++)
            {
                bool end = i == 0 || i == bays;
                float radius = end ? 0.134f : 0.099f;
                float z = -length * 0.5f + i * length / bays;
                var post = V(x, 0f, z);
                var lean = V(Range(-0.020f, 0.020f), 1f, Range(-0.014f, 0.014f)).normalized;
                var tie = post + lean * ((end ? 1.02f : 0.92f) + Range(-0.02f, 0.02f));
                var top = tie + lean * (end ? 0.21f : 0.135f);

                // Through-tenoned cleat carries the outboard rail back to the stringer.
                Beam(V(side * (BeamX - 0.09f), -0.17f, z), V(x + side * 0.11f, -0.17f, z), 0.20f, 0.14f, Oak);
                Turn(_frame, post - lean * 0.33f, top, radius * 1.04f, radius * 0.95f, Shade(Oak, Range(0.89f, 1.17f)), 8);
                Turn(_frame, post + lean * 0.013f, post + lean * 0.12f, radius * 1.12f, radius * 1.10f, Iron, 8);
                Turn(_frame, top - lean * 0.045f, top + lean * 0.021f, radius * 1.16f, radius * 1.16f, Copper, 8);
                Turn(_frame, top + lean * 0.020f, top + lean * 0.106f, radius * 1.22f, radius * 0.55f, end ? Patina : Heartwood, 8);
                if (end) Finial(top, side, i == 0 ? -1 : 1);

                // Both cables and their bindings use the same tilted post axis.
                var lower = tie - lean * 0.40f;
                Wind(tie, lean, radius, 3, 0.042f);
                Wind(lower, lean, radius, 2, 0.027f);
                if (i > 0)
                {
                    Cable(previous, tie, 0.035f, Range(0.125f, 0.18f));
                    Cable(previousLower, lower, 0.021f, Range(0.12f, 0.20f));
                }
                previous = tie;
                previousLower = lower;
            }
        }

        private void Cable(Vector3 a, Vector3 b, float radius, float sag)
        {
            Tube(_frame, t => Vector3.Lerp(a, b, t) - Up * (sag * 4f * t * (1f - t)),
                Right, radius, Shade(Hemp, radius < 0.03f ? 0.8f : 1f), 10, 6);
        }

        private void Wind(Vector3 tie, Vector3 axis, float radius, int turns, float pitch)
        {
            var basis = Quaternion.FromToRotation(Up, axis);
            Tube(_trim, t =>
            {
                float angle = t * (turns + 0.16f) * 2f * Mathf.PI;
                var offset = V(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius + pitch * 0.21f);
                return tie + basis * offset + axis * ((t - 0.5f) * turns * pitch);
            }, axis, pitch * 0.56f, Hemp, turns * 9, 5);
        }

        private void Finial(Vector3 top, int side, int end)
        {
            // The verdigris crown, bronze hanging ring and split pennant share
            // the colours and surveyor's device of the two valley observatories.
            Turn(_frame, top + Up * 0.10f, top + Up * 0.15f, 0.084f, 0.046f, Copper, 8);
            var ring = top + V(0f, -0.46f, end * 0.17f);
            Turn(_trim, ring + Up * 0.086f - Along * end * 0.115f, ring + Up * 0.086f + Along * end * 0.026f,
                0.043f, 0.033f, Copper, 8);
            Tube(_trim, t => ring + V(Mathf.Sin(t * 6.283185f), Mathf.Cos(t * 6.283185f), 0f) * 0.085f,
                Along, 0.016f, Copper, 14, 6);

            var arm = top + V(side * 0.30f, -0.078f, 0f);
            Turn(_frame, arm - Right * side * 0.25f, arm + Right * side * 0.18f, 0.032f, 0.028f, Heartwood, 8);
            Turn(_frame, arm + Right * side * 0.164f, arm + Right * side * 0.222f, 0.048f, 0.033f, Copper, 8);
            var dye = side * end > 0 ? new Color(0.03f, 0.49f, 0.54f, 1f) : new Color(0.83f, 0.245f, 0.075f, 1f);
            const int cols = 4, rows = 6;
            for (int face = -1; face <= 1; face += 2)
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float u = (float)i / cols;
                float v = (float)j / rows;
                float cut = 0.13f * v * v * v * (1f - Mathf.Abs(2f * u - 1f));
                var p = arm + V((u - 0.5f) * 0.275f, -0.61f * v + cut, 0.023f * Mathf.Sin(u * 7f + v * 2f));
                var normal = (Along - Right * (0.42f * Mathf.Cos(u * 7f + v * 2f))).normalized * face;
                int a = _frame.Add(p, normal, dye, default, new Vector2(u, v));
                if (j == 0 || i == 0) continue;
                var inside = p - Along * face;
                _frame.Tri(a - cols - 2, a - 1, a, inside);
                _frame.Tri(a, a - cols - 1, a - cols - 2, inside);
            }
        }

        internal void Pile(Vector3 foot)
        {
            var head = V(foot.x, -BeamDepth, foot.z);
            Turn(_frame, foot, head, 0.17f, 0.154f, Shade(Oak, Range(0.84f, 1.02f)), 9);

            // Keep the lowest diagonal above the swimmer and out of the bank.
            // At the high gorge the knees can extend almost to mid-span.
            float dry = transform.position.y - _water - BeamDepth;
            float height = Mathf.Min(dry - 0.92f, head.y - foot.y - 0.50f);
            if (height < 0.30f) return;
            float rise = Mathf.Min(1.87f, height);
            float reach = Mathf.Min(2.21f, rise * 1.32f);
            var seat = head - Up * rise;
            for (int sign = -1; sign <= 1; sign += 2)
                Beam(seat, head + Along * sign * reach + Up * 0.046f, 0.18f, 0.175f, Oak);
            Turn(_frame, seat - Up * 0.12f, seat - Up * 0.025f, 0.184f, 0.18f, Iron, 9);
            Wind(seat - Up * 0.16f, Up, 0.168f, 2, 0.035f);
        }

        internal void Trestle(float z, float depth)
        {
            float y = -BeamDepth - 0.088f;
            float half = _width / 2f + 0.13f;
            Beam(V(-half, y, z), V(half, y, z), 0.245f, 0.196f, Oak);
            float dry = transform.position.y - _water - BeamDepth;
            float drop = Mathf.Min(depth - 0.52f, dry - 1.22f);
            if (drop < 1.54f) return;

            // Cross-brace tall bents transversely. The lane between the bents
            // stays clear even in the gorge where the deck stands nine metres up.
            int levels = Mathf.Max(1, Mathf.RoundToInt(drop / 3f));
            // Raking struts stiffen the two bank spans of the tall bridge.
            // Leave the central waterway open to the sky between its piers.
            if (_previousZ * z > 0f && dry > 4.5f)
            {
                float outer = z > 0f ? z : _previousZ;
                float inner = z > 0f ? _previousZ : z;
                float bottom = y - (z > 0f ? _previousDrop : drop) * 0.65f;
                for (int side = -1; side <= 1; side += 2)
                    Beam(V(BeamX * side, y, outer), V(BeamX * side, bottom, inner), 0.24f, 0.24f, Oak);
            }
            _previousZ = z;
            _previousDrop = drop;
            for (int i = 0; i < levels; i++)
            {
                float upper = y - drop * i / levels;
                float lower = y - drop * (i + 1) / levels;
                Beam(V(-BeamX - 0.15f, lower, z), V(BeamX + 0.15f, lower, z), 0.22f, 0.17f, Heartwood);
                for (int side = -1; side <= 1; side += 2)
                {
                    var a = V(BeamX * side, upper, z + side * 0.091f);
                    var b = V(-BeamX * side, lower, a.z);
                    Beam(a, b, 0.17f, 0.18f, Oak);
                    var bolt = b + Along * side * 0.08f;
                    Turn(_trim, bolt, bolt + Along * side * 0.036f, 0.060f, 0.044f, Copper, 6);
                }
            }
        }

        // All sawn timbers use the same bevelled cross-section. The width axis
        // follows the ground for horizontal and diagonal members alike.
        private static Vector2[] Rectangle(float width, float height, float bevel)
        {
            float w = width * 0.5f, h = height * 0.5f;
            return new[]
            {
                new Vector2(-w + bevel, -h), new Vector2(w - bevel, -h),
                new Vector2(w, -h + bevel), new Vector2(w, h - bevel),
                new Vector2(w - bevel, h), new Vector2(-w + bevel, h),
                new Vector2(-w, h - bevel), new Vector2(-w, -h + bevel)
            };
        }

        private void Beam(Vector3 a, Vector3 b, float width, float height, Color wood)
        {
            var across = Vector3.Cross(Up, b - a).normalized;
            Extrude(_frame, a, b, across, Rectangle(width, height, 0.018f), wood);
        }

        private void Turn(Builder mesh, Vector3 a, Vector3 b, float r0, float r1, Color colour, int sides)
        {
            var circle = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + 0.5f) * (2f * Mathf.PI / sides);
                circle[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r0;
            }
            var basis = Mathf.Abs((b - a).normalized.y) > 0.9f ? Along : Up;
            Extrude(mesh, a, b, Vector3.Cross(basis, b - a).normalized, circle, colour, r1 / r0);
        }

        private void Extrude(Builder mesh, Vector3 a, Vector3 b, Vector3 u, Vector2[] ring, Color colour, float taper = 1f)
        {
            var mid = (a + b) * 0.5f;
            var axis = (b - a).normalized;
            var v = Vector3.Cross(u, axis);
            float half = (b - a).magnitude * 0.5f;
            bool plank = colour.a == 0.25f;
            var marks = new Vector4(plank ? half : _water, Range(1f, 72f), 0f, 0f);
            int count = ring.Length;
            Vector3 Offset(int i) => u * ring[i].x + v * ring[i].y;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                var p = Offset(i);
                var q = Offset(j);
                var normal = Vector3.Cross(q - p, b - a + p * (taper - 1f)).normalized;
                if (Vector3.Dot(p + q, normal) < 0f) normal = -normal;
                float s = ring[i].x + (plank ? 0f : ring[i].y);
                float t = ring[j].x + (plank ? 0f : ring[j].y);
                var tint = Shade(colour, 0.93f + normal.y * 0.07f);
                int first = mesh.Add(a + p, normal, tint, marks, new Vector2(-half, s));
                mesh.Add(a + q, normal, tint, marks, new Vector2(-half, t));
                mesh.Add(b + q * taper, normal, tint, marks, new Vector2(half, t));
                mesh.Add(b + p * taper, normal, tint, marks, new Vector2(half, s));
                mesh.Tri(first, first + 1, first + 2, mid);
                mesh.Tri(first, first + 2, first + 3, mid);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var center = side < 0 ? a : b;
                int start = mesh.Vertices.Count;
                var cap = Shade(colour, plank ? 0.78f : 1f);
                if (plank) cap.a = 0.33f;
                for (int i = 0; i < count; i++)
                {
                    var p = center + Offset(i) * (side < 0 ? 1f : taper);
                    mesh.Add(p, axis * side, cap, marks, ring[i]);
                    if (i >= 2) mesh.Tri(start, start + i - 1, start + i, mid);
                }
            }
        }

        // A swept tube keeps the rope continuous around the sag and through
        // every turn of the lashing. UVs measure actual length along the line.
        private static void Tube(Builder mesh, System.Func<float, Vector3> path, Vector3 reference,
            float radius, Color colour, int steps, int sides)
        {
            var previous = path(0f);
            float length = 0f;
            for (int i = 0; i <= steps; i++)
            {
                var point = path((float)i / steps);
                length += Vector3.Distance(point, previous);
                var next = i < steps ? path((i + 1f) / steps) : point;
                var tangent = (next - previous).normalized;
                var u = Vector3.Cross(reference, tangent).normalized;
                var v = Vector3.Cross(tangent, u);
                var inside = (point + previous) * 0.5f;
                for (int j = 0; j <= sides; j++)
                {
                    float t = (float)j / sides;
                    float angle = t * 2f * Mathf.PI;
                    var normal = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    int a = mesh.Add(point + normal * radius, normal, colour, default, new Vector2(length, t));
                    if (i == 0 || j == 0) continue;
                    mesh.Tri(a - sides - 2, a - 1, a, inside);
                    mesh.Tri(a, a - sides - 1, a - sides - 2, inside);
                }
                previous = point;
            }
        }
    }
}
