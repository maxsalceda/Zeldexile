using System;
using UnityEngine;
using Zeldexile.Gameplay;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>Builds the travelling kitchen and shelter in metres relative to the fire.
    /// The pots, beams and equipment share a single draw, separate from the live flame.</summary>
    internal sealed partial class CampCraft
    {
        internal readonly Builder Solid = new Builder();
        internal readonly Builder Flames = new Builder();
        internal readonly Builder Haze = new Builder();
        internal Vector3 LampPosition { get; private set; }
        private readonly RegionWorld _world;
        /// <summary>The region under a bare hearth, one without the travellers' shelter and seats.</summary>
        internal RegionWorld Wild;
        /// <summary>The floor under a point of the piece, for hearths and furniture under a roof.</summary>
        internal Func<Vector3, float> Floor;
        private readonly Vector3 _origin;
        private readonly System.Random _rng;

        // Vertex alpha selects a finish in Camp.shader.
        private static readonly Color Timber = new Color(0.48f, 0.275f, 0.14f, 0f);
        private static readonly Color Walnut = new Color(0.30f, 0.156f, 0.08f, 0f);
        private static readonly Color Split = new Color(0.82f, 0.59f, 0.34f, 0f);
        private static readonly Color Rope = new Color(0.76f, 0.59f, 0.35f, 0.1f);
        private static readonly Color Linen = new Color(0.94f, 0.82f, 0.56f, 0.1f);
        private static readonly Color Russet = new Color(0.74f, 0.225f, 0.085f, 0.1f);
        private static readonly Color Peacock = new Color(0.048f, 0.40f, 0.43f, 0.1f);
        private static readonly Color Indigo = new Color(0.055f, 0.14f, 0.21f, 0.1f);
        private static readonly Color Iron = new Color(0.21f, 0.245f, 0.28f, 0.2f);
        private static readonly Color Brass = new Color(0.89f, 0.54f, 0.18f, 0.2f);
        private static readonly Color Copper = new Color(0.69f, 0.29f, 0.125f, 0.2f);
        private static readonly Color Leather = new Color(0.42f, 0.19f, 0.09f, 0.3f);
        private static readonly Color Clay = new Color(0.70f, 0.31f, 0.16f, 0.3f);
        private static readonly Color Hearthstone = new Color(0.44f, 0.42f, 0.38f, 0.335f);
        private static readonly Color Char = new Color(0.145f, 0.12f, 0.13f, 0.3f);
        private static Vector3 X => Vector3.right;
        private static Vector3 Y => Vector3.up;
        private const float Tau = 2f * Mathf.PI;
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Color Tint(Color c, float tone) => new Color(c.r * tone, c.g * tone, c.b * tone, c.a);
        private static Color Finish(Color c, float finish) => new Color(c.r, c.g, c.b, finish);
        private static Vector3 Radial(float angle) => V(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        private float Roll(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());

        internal CampCraft(RegionWorld world, Vector3 fire, int salt = 0)
        {
            _world = world;
            _origin = world != null ? fire - world.Origin : fire;
            _rng = new System.Random((world != null ? world.Data.seed + 113 : 113) + salt);
        }

        // The trampled earth at the entrance is 16 mm above the heightfield.
        private Vector3 Ground(Vector3 p, float rise = 0f)
        {
            if (Floor != null)
            {
                p.y = Floor(p) + rise;
                return p;
            }
            float x = _origin.x + p.x, z = _origin.z + p.z;
            float surface = _world != null ? _world.Field.Height(x,z) + 0.016f
                : Wild != null ? Wild.Origin.y + Wild.Field.Height(x - Wild.Origin.x, z - Wild.Origin.z) + 0.016f : IslandGround.At(x,z);
            p.y = surface - _origin.y + rise;
            return p;
        }

        private static void Quad(Builder mesh, int a, int b, int c, int d)
        {
            var inside = (mesh.Vertices[a] + mesh.Vertices[c]) * 0.5f -
                         (mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c] + mesh.Normals[d]) * 0.25f;
            mesh.Tri(a, b, c, inside);
            mesh.Tri(a, c, d, inside);
        }

        // A profile runs from bottom to top, then back down the inside on hollow
        // vessels. The radius derivative gives the lip, belly and foot their normals.
        private void Vessel(Vector3 origin, int count, params (float height, float radius, Color finish)[] rows)
        {
            var wide = 0f;
            foreach (var (_, reach, _) in rows) wide = Mathf.Max(wide, reach);
            count = Mathf.Max(count, wide > 0.15f ? 26 : wide > 0.07f ? 18 : 12);
            for (int j = 0; j < rows.Length - 1; j++)
            {
                var (h, r, c) = rows[j];
                var (next, radius, _) = rows[j + 1];
                for (int i = 0; i <= count; i++)
                {
                    var dir = Radial(i * Tau / count);
                    var normal = (dir * (next - h) + Y * (r - radius)).normalized;
                    // Blend the beaten belly without rounding over the rolled lip.
                    Vector3 Smooth(int k)
                    {
                        if (k < 0 || k + 1 >= rows.Length) return normal;
                        var n = (dir * (rows[k + 1].height - rows[k].height) +
                                 Y * (rows[k].radius - rows[k + 1].radius)).normalized;
                        return Vector3.Dot(n, normal) > 0.60f ? (n + normal).normalized : normal;
                    }
                    int a = Solid.Add(origin + dir * r + Y * h, Smooth(j - 1), c, default, new Vector2(i * Tau * r / count, h));
                    Solid.Add(origin + dir * radius + Y * next, Smooth(j + 1), c, default, new Vector2(i * Tau * radius / count, next));
                    if (i == 0) continue;
                    var inside = Solid.Vertices[a] - normal;
                    if (r > 0f) Solid.Tri(a - 2, a, a + 1, inside);
                    if (radius > 0f) Solid.Tri(a + 1, a - 1, a - 2, inside);
                }
            }
        }

        // A single translucent draw for the two halos and the small, grounded
        // shadows beneath loose items. Each shadow follows the slope of its bed.
        internal void Air()
        {
            Glow(Y * 0.386f, new Color(1f, 0.28f, 0.03f), new Vector4(1.12f, 0.90f, 0.38f, 0.36f));
            Contact(Vector3.zero, 1.20f, 1.20f, 0.66f, 8);
            if (_world == null) return;
            Glow(LampPosition, new Color(1f, 0.51f, 0.12f), new Vector4(0.83f, 0.83f, 0.18f, 0.49f));
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                Contact(At(i * Half, 0f, j * Depth), 0.25f, 0.25f, 0.52f, 2);
            Contact(At(0.99f, 0f, 0.56f), 0.66f, 0.46f, 0.67f);
            Contact(At(1.14f, 0f, -0.126f), 0.32f, 0.32f, 0.62f);
            Contact(At(0.51f, 0f, -0.31f), 0.33f, 0.33f, 0.46f);
            Contact(At(-0.986f, 0f, 0.681f), 0.78f, 0.41f, 0.53f);
        }

        private void Contact(Vector3 p, float width, float depth, float opacity, int steps = 4)
        {
            for (int j = 0; j <= steps; j++)
            for (int i = 0; i <= steps; i++)
            {
                var uv = new Vector2(2f * i / steps - 1f, 2f * j / steps - 1f);
                var point = Ground(p + A * (uv.x * width) + D * (uv.y * depth), 0.009f);
                int a = Haze.Add(point, Y, new Color(0.05f, 0.026f, 0.02f, opacity), default, uv);
                if (i > 0 && j > 0) Quad(Haze, a - steps - 2, a - 1, a, a - steps - 1);
            }
        }

        private void Glow(Vector3 p, Color tint, Vector4 size)
        {
            int a = Haze.Add(p, Y, tint, size, new Vector2(-1f, -1f));
            Haze.Add(p, Y, tint, size, new Vector2(-1f, 1f));
            Haze.Add(p, Y, tint, size, new Vector2(1f, 1f));
            Haze.Add(p, Y, tint, size, new Vector2(1f, -1f));
            Haze.Triangles.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
        }

        private void Rod(Vector3 a, Vector3 b, float r, Color colour, float tip = -1f, int sides = 8)
        {
            if (tip < 0f) tip = r;
            var axis = (b - a).normalized;
            var x = Vector3.Cross(Mathf.Abs(axis.y) > 0.95f ? X : Y, axis).normalized;
            var z = Vector3.Cross(x, axis);
            float length = (b - a).magnitude;
            float drift = Roll(0f, 30f);
            // Thick wood was a branch once: it swells, thins and wanders a little between its ends.
            var grown = r > 0.027f && colour.a < 0.05f && length > 0.42f;
            if (r > 0.027f) sides = Mathf.Max(sides, 12);
            int steps = grown ? Mathf.Clamp(Mathf.RoundToInt(length / 0.30f), 2, 8) : 1;
            Vector3 wander = Vector3.zero;
            float swell = 1f, phase = Roll(0f, Tau);
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps;
                if (grown)
                {
                    var free = k > 0 && k < steps;
                    wander = free ? (x * Roll(-1f, 1f) + z * Roll(-1f, 1f)) * (r * 0.13f) : Vector3.zero;
                    swell = free ? Roll(0.94f, 1.07f) : 1f;
                }

                float wide = Mathf.Lerp(r, tip, t) * swell;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Tau / sides;
                    var n = x * Mathf.Cos(angle) + z * Mathf.Sin(angle);
                    float own = grown ? wide * (1f + 0.035f * Mathf.Sin(angle * 2f + phase) + 0.03f * Mathf.Sin(angle * 3f - phase + t * 2f)) : wide;
                    int p = Solid.Add(Vector3.Lerp(a, b, t) + wander + n * own, n, colour, default, new Vector2(angle * r + drift, length * t));
                    if (i > 0 && k > 0) Quad(Solid, p - sides - 2, p - 1, p, p - sides - 1);
                }
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int first = Solid.Vertices.Count;
                var end = sign > 0 ? b : a;
                var normal = axis * sign;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Tau / sides;
                    var uv = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (sign > 0 ? tip : r);
                    if (grown) uv *= 1f + 0.035f * Mathf.Sin(angle * 2f + phase) + 0.03f * Mathf.Sin(angle * 3f - phase + (sign > 0 ? 2f : 0f));
                    int p = Solid.Add(end + x * uv.x + z * uv.y, normal, colour, default, uv);
                    if (i > 1) Solid.Tri(first, p - 1, p, end - normal);
                }
            }
        }

        // A bent handle, buckle, chain link or soft binding. Derive the tangent
        // from both neighbouring points so closed loops also meet at the seam.
        private void Bend(Func<float, Vector3> path, Vector3 reference, float radius, Color colour, int steps = 12, int sides = 5)
        {
            if (radius > 0.015f) sides = Mathf.Max(sides, 8);
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                var center = path(t);
                var tangent = (path(t + 0.001f) - path(t - 0.001f)).normalized;
                var u = Vector3.Cross(tangent, reference).normalized;
                var v = Vector3.Cross(u, tangent);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Tau / sides;
                    var n = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                    int p = Solid.Add(center + n * radius, n, colour, default, new Vector2(a * radius, t));
                    if (i > 0 && j > 0) Quad(Solid, p - sides - 2, p - 1, p, p - sides - 1);
                }
            }
        }

        private void Ring(Vector3 p, Vector3 axis, float radius, float cord, Color colour, int steps = 12)
        {
            steps = Mathf.Max(steps, radius > 0.15f ? 28 : radius > 0.07f ? 20 : 10);
            var q = Quaternion.FromToRotation(Y, axis);
            Bend(t => p + q * Radial(t * Tau) * radius, axis, cord, colour, steps);
        }

        private void Lash(Vector3 center, Vector3 axis, float r, int turns, float cord)
        {
            var q = Quaternion.FromToRotation(Y, axis);
            Bend(t => center + q * (Radial(turns * Tau * t) * r + Y * ((t - 0.5f) * turns * cord * 1.96f)),
                axis, cord, Rope, turns * 9);
        }

        // Rounded stones, sacks, fruit and knobs: a full ellipsoid with square shoulders, more finely cut the larger it is.
        // Irregular ones take their light from their own dents.
        private void Lump(Vector3 center, Vector3 extents, Color colour, float yaw = 0f, float irregular = 0f, int sides = 8)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            float phase = Roll(0f, Tau), big = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
            int rings = big > 0.12f ? 9 : big > 0.045f ? 7 : 4;
            sides = big > 0.12f ? Mathf.Max(sides, 18) : big > 0.045f ? Mathf.Max(sides, 12) : sides;
            int start = Solid.Vertices.Count, row = sides + 1;
            for (int j = 0; j <= rings; j++)
            {
                float a = ((float)j / rings - 0.5f) * Mathf.PI, h = Mathf.Sin(a), wide = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.66f);
                if (j == 0 || j == rings) wide = 0f;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Tau / sides;
                    float warp = (Mathf.Cos(angle * 3f + phase + h * 1.4f) + 0.55f * Mathf.Cos(angle * 5f - phase * 2f + h * 3.1f)) * irregular * wide;
                    var radial = Radial(angle);
                    var offset = radial * (wide + warp) + Y * (h + warp * 0.6f);
                    var n = (V(radial.x * wide / extents.x, h / extents.y, radial.z * wide / extents.z)).normalized;
                    int p = Solid.Add(center + rotation * Vector3.Scale(offset, extents), rotation * n, Tint(colour, 0.90f + 0.10f * h + 0.40f * warp), default, new Vector2(angle * extents.x, h * extents.y));
                    if (i > 0 && j > 0) Quad(Solid, p - row - 1, p - 1, p, p - row);
                }
            }

            if (irregular < 0.03f || big < 0.045f) return;
            // The dents of the shape itself, blended over the seam.
            Vector3 At(int j, int i) => Solid.Vertices[start + j * row + (i + sides) % sides];
            for (int j = 1; j < rings; j++)
            for (int i = 0; i <= sides; i++)
            {
                int p = start + j * row + i;
                var n = Vector3.Cross(At(j + 1, i) - At(j - 1, i), At(j, i + 1) - At(j, i - 1)).normalized;
                if (n == Vector3.zero) continue;
                Solid.Normals[p] = Vector3.Dot(n, Solid.Normals[p]) < 0f ? -n : n;
            }
        }

        // UVs stay attached to the cloth. Pinned vertices carry zero wind
        // weight, so the animated hems remain sewn to their supporting ropes.
        private void Fabric(int cols, int rows, Func<float, float, Vector3> sheet, Color cloth,
            Func<float, float, float> wind = null, bool twoSided = false)
        {
            for (int side = 1; side >= (twoSided ? -1 : 1); side -= 2)
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float u = (float)i / cols, v = (float)j / rows;
                var du = sheet(Mathf.Min(1f, u + 0.009f), v) - sheet(Mathf.Max(0f, u - 0.009f), v);
                var dv = sheet(u, Mathf.Min(1f, v + 0.009f)) - sheet(u, Mathf.Max(0f, v - 0.009f));
                var normal = Vector3.Cross(dv.normalized, du.normalized).normalized * side;
                var mark = new Vector4(wind?.Invoke(u, v) ?? 0f, 0f, 0f, 0f);
                int a = Solid.Add(sheet(u, v), normal, side > 0 ? cloth : Tint(cloth, 0.82f), mark, new Vector2(u, v));
                if (i > 0 && j > 0) Quad(Solid, a - cols - 2, a - 1, a, a - cols - 1);
            }
        }
    }
}
