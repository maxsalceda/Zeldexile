using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>What lies on the beaches of Mata da Juçara: shells, driftwood, nets on frames, small boats and a wreck.</summary>
    internal sealed partial class CampCraft
    {
        private static readonly Color Bleached = new Color(0.66f, 0.60f, 0.52f, 0f), Tarred = new Color(0.20f, 0.17f, 0.15f, 0f);
        private static readonly Color Shellwhite = new Color(0.95f, 0.91f, 0.83f, 0.3f), Shellrose = new Color(0.90f, 0.70f, 0.60f, 0.3f);
        private static readonly Color Shellgrey = new Color(0.66f, 0.64f, 0.64f, 0.3f), Shelltan = new Color(0.82f, 0.66f, 0.46f, 0.3f);
        private static readonly Color Seaweed = new Color(0.20f, 0.29f, 0.13f, 0.3f);

        private Color ShellColour()
        {
            var roll = Roll(0f, 1f);
            return Tint(roll < 0.52f ? Shellwhite : roll < 0.70f ? Shelltan : roll < 0.87f ? Shellgrey : Shellrose, Roll(0.86f, 1.06f));
        }

        // ---------------------------------------------------------------- shells

        /// <summary>One shell, hinge at the back, dome up: seven ribs, each with its own light.</summary>
        private void Shell(Vector3 at, Quaternion turn, float size, Color colour)
        {
            const int ribs = 7;
            var hinge = at + turn * V(0f, 0f, -0.45f * size);
            Vector3 Rim(int i, float far)
            {
                float a = Mathf.Lerp(-1.25f, 1.25f, (float)i / ribs), reach = size * (0.98f - 0.16f * Mathf.Abs(a)) * far * (i % 2 == 0 ? 1f : 0.95f);
                return hinge + turn * V(Mathf.Sin(a) * reach, size * (far < 0.9f ? 0.26f : 0.02f), Mathf.Cos(a) * reach);
            }
            var up = turn * Y;
            for (int i = 0; i < ribs; i++)
            {
                Vector3 a = Rim(i, 0.55f), b = Rim(i + 1, 0.55f), c = Rim(i, 1f), d = Rim(i + 1, 1f);
                var tone = Tint(colour, i % 2 == 0 ? 1.04f : 0.88f);
                var lean = (Vector3.Cross(d - a, c - b).normalized + up * 0.2f).normalized;
                if (Vector3.Dot(lean, up) < 0f) lean = -lean;
                int k = Solid.Add(hinge, up, Tint(tone, 0.72f), default);
                Solid.Add(a, lean, tone, default);
                Solid.Add(b, lean, tone, default);
                Solid.Add(c, lean, Tint(tone, 1.06f), default);
                Solid.Add(d, lean, Tint(tone, 1.06f), default);
                Solid.Tri(k, k + 1, k + 2, at - up);
                Solid.Tri(k + 1, k + 3, k + 4, at - up);
                Solid.Tri(k + 1, k + 4, k + 2, at - up);
            }
        }

        /// <summary>Shells strewn over the real ground of the site, thickest in the middle. Only seen from nearby.</summary>
        internal void Strew(float x, float z, float reachX, float reachZ, int count, float small = 0.07f, float large = 0.17f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Roll(0f, Tau), r = Mathf.Sqrt(Roll(0f, 1f)) * Roll(0.7f, 1f);
                var p = Spot(x + Mathf.Cos(a) * r * reachX, z + Mathf.Sin(a) * r * reachZ);
                var normal = _world != null ? _world.GroundNormal(_origin.x + p.x, _origin.z + p.z) : Y;
                float size = Mathf.Lerp(small, large, Mathf.Pow(Roll(0f, 1f), 2.2f));
                var tilt = Quaternion.FromToRotation(Y, (normal + V(Roll(-0.35f, 0.35f), 0f, Roll(-0.35f, 0.35f))).normalized);
                Shell(p + normal * (size * 0.02f), tilt * Quaternion.Euler(0f, Roll(0f, 360f), 0f), size, ShellColour());
            }
        }

        /// <summary>A heap of shells somebody tipped out, with the big ones on top.</summary>
        internal void ShellHeap(float reach, float height)
        {
            Lump(Y * (height * 0.18f), V(reach, height * 0.72f, reach * 0.86f), Tint(Shellwhite, 0.84f), Roll(0f, 360f), 0.10f, 20);
            int count = Mathf.RoundToInt(430f * reach);
            for (int i = 0; i < count; i++)
            {
                float a = Roll(0f, Tau), t = Mathf.Sqrt(Roll(0f, 1f));
                var dir = Radial(a);
                var p = V(dir.x * reach * t, height * 0.18f + height * 0.72f * Mathf.Pow(Mathf.Max(0f, 1f - t * t), 0.6f), dir.z * reach * 0.86f * t);
                var normal = (dir * (t * 1.1f) + Y).normalized;
                Shell(p, Quaternion.FromToRotation(Y, (normal + V(Roll(-0.5f, 0.5f), 0f, Roll(-0.5f, 0.5f))).normalized) * Quaternion.Euler(0f, Roll(0f, 360f), 0f), Roll(0.10f, 0.22f), ShellColour());
            }
            Hard(Y * height * 0.35f, V(reach * 1.3f, height * 0.9f, reach * 1.1f));
        }

        /// <summary>The side of the hill where it fell away and shows how it was made: beds of shell, ash and sand, one feast over
        /// another. It bows out of the slope around (0, 0) and its top runs back until the hill covers it.</summary>
        /// <param name="ground">Height of the hill at a point of the piece.</param>
        internal void ShellBank(float width, float height, Func<float, float, float> ground)
        {
            const int cols = 58, lip = 5;
            var ash = new Color(0.27f, 0.23f, 0.21f, 0.3f);
            // Where each bed starts, what it is made of, and how far it stands out (shell) or wears back (ash).
            var beds = new[] { (0f, Tint(Shelltan, 0.80f), 0.02f), (0.12f, Tint(Shellwhite, 0.94f), 0.09f), (0.26f, ash, -0.07f), (0.32f, Tint(Shelltan, 0.95f), 0.03f), (0.42f, Tint(Shellwhite, 1.02f), 0.11f),
                (0.60f, Tint(Shellgrey, 0.88f), -0.04f), (0.67f, Tint(Shellwhite, 0.98f), 0.09f), (0.80f, Tint(ash, 1.35f), -0.05f), (0.86f, Tint(Shelltan, 0.92f), 0.05f) };
            // The line between two beds wanders, and with it a bed swells or thins; it never breaks off square.
            float Line(int k, float x) => k <= 0 ? 0f : k >= beds.Length ? 1f : beds[k].Item1 + 0.026f * Mathf.Sin(x * 0.8f + k * 0.35f) + 0.013f * Mathf.Sin(x * 2.3f + k * 1.7f);
            Vector3 Face(int k, float t, float x)
            {
                float s = Mathf.Clamp(2f * x / width, -1f, 1f), end = Mathf.Pow(Mathf.Max(0f, 1f - s * s), 0.45f);
                float front = 1.1f * end + 0.22f * Mathf.Sin(x * 1.3f) + 0.16f * Mathf.Sin(x * 3.1f + 1f);
                float tall = height * end * (0.92f + 0.05f * Mathf.Sin(x * 0.9f + 2f) + 0.03f * Mathf.Sin(x * 2.7f));
                if (k < beds.Length)
                {
                    float v = Mathf.Lerp(Line(k, x), Line(k + 1, x), t);
                    float bulge = beds[k].Item3 * Mathf.Sin(t * Mathf.PI) + 0.05f * Mathf.Sin(x * 5f + v * 9f) * Mathf.Sin(v * Mathf.PI);
                    return V(x, Mathf.Lerp(ground(x, front) - 0.25f, ground(x, front) + tall, v), front - 0.5f * v * v + bulge * end);
                }
                // Over the lip and back into the hill.
                float zed = front - 0.5f - t * 4.6f;
                return V(x, Mathf.Lerp(ground(x, front) + tall, ground(x, zed) - 0.12f, t * t * (3f - 2f * t)) + 0.05f * Mathf.Sin(x * 4f) * (1f - t) * t, zed);
            }
            Vector3 Normal(int k, float t, float x)
            {
                float t0 = Mathf.Max(0f, t - 0.12f), t1 = Mathf.Min(1f, t + 0.12f);
                var n = Vector3.Cross(Face(k, t, x + 0.08f) - Face(k, t, x - 0.08f), Face(k, t1, x) - Face(k, t0, x));
                // Under a ledge it does look down: turning it over would open a hole there.
                return n.sqrMagnitude < 1e-10f ? Y : n.normalized;
            }
            // Every bed is a strip of its own colour, so two of them never blend into each other.
            for (int k = 0; k <= beds.Length; k++)
            {
                int rows = k < beds.Length ? 3 : lip;
                int first = 0;
                for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++)
                {
                    float x = ((float)i / cols - 0.5f) * width, t = (float)j / rows;
                    var p = Face(k, t, x);
                    var c = k < beds.Length ? beds[k].Item2 : Tint(Shelltan, 0.98f);
                    int at = Solid.Add(p, Normal(k, t, x), Tint(c, 0.97f + 0.05f * Mathf.Sin(x * 6.1f + p.y * 4f)), default, new Vector2(p.x, p.y));
                    if (i == 0 && j == 0) first = at;
                }
                for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int q = first + j * (cols + 1) + i;
                    Quad(Solid, q, q + 1, q + cols + 2, q + cols + 1);
                }
            }
            // Whole shells sticking out of their beds; ash holds only the odd one.
            for (int i = 0; i < 1150; i++)
            {
                int k = _rng.Next(0, beds.Length);
                if (beds[k].Item3 < 0f && Roll(0f, 1f) < 0.93f) continue;
                float x = Roll(-0.46f, 0.46f) * width, t = Roll(0.06f, 0.94f);
                var turn = Quaternion.LookRotation(V(Roll(-0.7f, 0.7f), Roll(-0.35f, 0.35f), 1f), V(Roll(-0.4f, 0.4f), 1f, 0f));
                Shell(Face(k, t, x), turn, Mathf.Lerp(0.07f, 0.23f, Mathf.Pow(Roll(0f, 1f), 1.8f)), ShellColour());
            }
            for (int i = -2; i <= 2; i++) Hard(V(i * width * 0.17f, ground(i * width * 0.17f, 0.2f) + height * 0.36f, 0.0f), V(width * 0.19f, height * 0.95f, 1.6f));
        }

        // ---------------------------------------------------------------- wood of the sea

        /// <summary>Bleached branches the tide left.</summary>
        internal void Driftwood(float length)
        {
            var bend = Roll(-0.25f, 0.25f) * length;
            Bend(t => V((t - 0.5f) * length, 0.07f + 0.05f * Mathf.Sin(t * 5f), bend * Mathf.Sin(t * Mathf.PI)), Y, 0.085f, Bleached, 14, 9);
            for (int i = 0; i < 5; i++)
            {
                float t = Roll(0.2f, 0.9f), side = i % 2 == 0 ? 1f : -1f;
                var p = V((t - 0.5f) * length, 0.09f, bend * Mathf.Sin(t * Mathf.PI));
                var q = p + V(Roll(0.1f, 0.4f), Roll(0.05f, 0.42f), side * Roll(0.25f, 0.6f)) * (length * 0.35f);
                Rod(p, q, 0.045f, Tint(Bleached, Roll(0.9f, 1.05f)), 0.014f);
            }
            Hard(V(0f, 0.08f, bend * 0.5f), V(length * 0.8f, 0.2f, 0.25f));
        }

        /// <summary>The foot of a great tree the sea threw back, its roots in the air: boats are tied to it.</summary>
        internal void AnchorStump()
        {
            // The trunk lies towards -Z, half in the sand.
            Rod(V(0.25f, 0.18f, -3.3f), V(0f, 0.62f, -0.1f), 0.40f, Bleached, 0.56f, 16);
            Lump(V(0f, 0.66f, 0.02f), V(0.72f, 0.70f, 0.42f), Tint(Bleached, 0.94f), 0f, 0.09f, 18);
            for (int i = 0; i < 11; i++)
            {
                float a = i * Tau / 11f + Roll(-0.2f, 0.2f), reach = Roll(1.0f, 1.75f), curl = Roll(-0.5f, 0.5f), out_ = Roll(0.25f, 0.9f);
                var dir = V(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 Way(float t)
                {
                    float r = 0.35f + reach * t;
                    var p = V(0f, 0.66f, 0.1f) + dir * r + V(-dir.y, dir.x, 0f) * (curl * t * t) + Vector3.forward * (out_ * t * (1.4f - t));
                    // The low ones went into the sand again.
                    return V(p.x, Mathf.Max(p.y, -0.12f + 0.10f * Mathf.Sin(t * 6f)), p.z);
                }
                var last = Way(0f);
                for (int k = 1; k <= 6; k++)
                {
                    var next = Way(k / 6f);
                    float thick = 0.17f * (1f - (k - 1) / 6.6f), thin = 0.17f * (1f - k / 6.6f);
                    Rod(last - (next - last).normalized * thick * 0.5f, next, thick, Tint(Bleached, Roll(0.88f, 1.05f)), thin, 9);
                    last = next;
                }
            }
            Hard(V(0f, 0.6f, 0.05f), V(1.7f, 1.6f, 0.9f));
            Hard(V(0.12f, 0.35f, -1.8f), V(0.95f, 0.8f, 3f));
        }

        /// <summary>A rope lying from one point to another, with the slack of its own weight.</summary>
        internal void Mooring(Vector3 from, Vector3 to, float slack)
        {
            Line(from, to, slack, 0.022f, 16);
            Lash(from, V(0.2f, 0.1f, 1f).normalized, 0.17f, 4, 0.022f);
        }

        // ---------------------------------------------------------------- boats

        /// <summary>The planked hull of a boat, keel on y = 0, bow towards +Z. Each strake overlaps the one below.</summary>
        private Func<float, float, Vector3> HullOf(float length, float beam, float depth, float transom, float sheer)
        {
            return (u, v) =>
            {
                // u: stern 0 to bow 1; v: keel 0 to gunwale 1.
                float s = 2f * u - 1f;
                float full = s > 0f ? Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(s, 2.3f)), 0.75f) : Mathf.Lerp(1f, transom, Mathf.Pow(-s, 2.2f));
                float bilge = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI * 0.5f), 0.72f);
                float y = depth * (Mathf.Pow(v, 1.35f) + sheer * s * s * v) + depth * 0.22f * Mathf.Pow(Mathf.Max(0f, s), 5f) * (1f - v);
                return V(beam * 0.5f * full * bilge, y, s * length * 0.5f + 0.10f * length * Mathf.Max(0f, s) * v * s);
            };
        }

        /// <summary>One strake between two heights of the hull and two stations: a real board with four faces.</summary>
        private void Strake(Func<float, float, Vector3> hull, int side, float v0, float v1, float u0, float u1, float thick, Color colour, Color inside)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt((u1 - u0) * 22f));
            float run = Roll(0f, 20f);
            Vector3 At(float u, float v, float skin)
            {
                var p = hull(u, v);
                var du = hull(Mathf.Min(1f, u + 0.01f), v) - hull(Mathf.Max(0f, u - 0.01f), v);
                var dv = hull(u, Mathf.Min(1f, v + 0.02f)) - hull(u, Mathf.Max(0f, v - 0.02f));
                var n = Vector3.Cross(dv, du);
                n = n.sqrMagnitude < 1e-12f ? X : n.normalized;
                if (n.x < 0f) n = -n;
                p += n * skin;
                return V(p.x * side, p.y, p.z);
            }
            var c = Tint(colour, Roll(0.88f, 1.10f));
            var ring = new Vector3[4];
            for (int i = 0; i <= steps; i++)
            {
                float u = Mathf.Lerp(u0, u1, (float)i / steps);
                // The lower edge rides over the board below it.
                ring[0] = At(u, v0, thick * 0.7f); ring[1] = At(u, v1, 0f); ring[2] = At(u, v1, -thick); ring[3] = At(u, v0, -thick * 0.3f);
                for (int f = 0; f < 4; f++)
                {
                    Vector3 a = ring[f], b = ring[(f + 1) % 4];
                    var along = At(Mathf.Min(1f, u + 0.02f), v0, 0f) - At(Mathf.Max(0f, u - 0.02f), v0, 0f);
                    var n = Vector3.Cross(b - a, along).normalized;
                    var middle = (ring[0] + ring[2]) * 0.5f;
                    if (Vector3.Dot(n, (a + b) * 0.5f - middle) < 0f) n = -n;
                    var paint = f == 2 ? inside : c;
                    int k = Solid.Add(a, n, paint, default, new Vector2(run + f * 0.3f, a.z));
                    Solid.Add(b, n, paint, default, new Vector2(run + f * 0.3f + 0.2f, b.z));
                    if (i > 0) Quad(Solid, k - 8, k - 7, k + 1, k);
                }
                if (i != 0 && i != steps) continue;
                var end = Tint(inside, 1.15f);
                var outwards = (At(u1, v0, 0f) - At(u0, v0, 0f)).normalized * (i == 0 ? -1f : 1f);
                int q = Solid.Add(ring[0], outwards, end, default);
                Solid.Add(ring[1], outwards, end, default);
                Solid.Add(ring[2], outwards, end, default);
                Solid.Add(ring[3], outwards, end, default);
                Quad(Solid, q, q + 1, q + 2, q + 3);
            }
        }

        /// <summary>A small rowing boat of the coast: five strakes a side, a square stern, two benches and its oars.</summary>
        internal void Skiff(Color paint, Color band)
        {
            const float length = 3.7f;
            var hull = HullOf(length, 1.42f, 0.56f, 0.72f, 0.22f);
            for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 5; k++)
                Strake(hull, side, k / 5f, (k + 1) / 5f + 0.02f, 0f, 0.985f, 0.024f, k == 4 ? band : paint, Tint(Timber, 1.15f));
            // Keel, stem and the boards of the stern.
            Rod(V(0f, -0.02f, -length * 0.5f), V(0f, 0.02f, length * 0.42f), 0.035f, Walnut, 0.035f, 6);
            Bend(t => hull(0.86f + 0.14f * Mathf.Min(1f, t * 1.4f), t) + V(0f, 0.02f + 0.10f * t * t, 0.02f), X, 0.040f, Walnut, 12, 7);
            for (int k = 0; k < 4; k++)
            {
                float y = 0.10f + k * 0.145f;
                float half = hull(0.004f, Mathf.Pow(y / 0.68f, 0.74f)).x;
                Plank(V(-half, y, -length * 0.5f + 0.01f), V(half, y, -length * 0.5f + 0.01f), 0.15f, 0.035f, k == 3 ? band : paint, Vector3.forward);
            }
            for (int side = -1; side <= 1; side += 2)
                Bend(t => { var p = hull(t * 0.985f, 1f); return V(p.x * side, p.y + 0.01f, p.z); }, Y, 0.026f, Walnut, 18, 6);
            for (int i = 0; i < 7; i++)
            {
                float u = 0.12f + i * 0.125f;
                for (int side = -1; side <= 1; side += 2)
                    Bend(t => { var p = hull(u, 0.04f + 0.92f * t); return V((p.x - 0.045f) * side, p.y + 0.012f, p.z); }, Vector3.forward, 0.017f, Tint(Timber, 0.9f), 8, 5);
            }
            for (int i = -2; i <= 2; i++) Plank(V(i * 0.13f, 0.085f, -1.45f), V(i * 0.13f, 0.085f, 1.0f), 0.12f, 0.02f, Tint(Timber, 1.1f), Y);
            foreach (var z in new[] { -1.15f, 0.05f, 0.95f })
            {
                float half = hull((z / length) + 0.5f, 0.68f).x - 0.02f;
                Plank(V(-half, 0.36f, z), V(half, 0.36f, z), 0.24f, 0.034f, Split, Y);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var grip = V(side * 0.18f, 0.44f, -1.35f);
                var blade = V(side * 0.34f, 0.46f, 1.05f);
                Rod(grip, blade, 0.021f, Split, 0.019f, 7);
                Plank(blade, blade + V(side * 0.02f, 0.01f, 0.52f), 0.135f, 0.020f, Split, Y);
            }
            Hard(V(0f, 0.30f, 0f), V(1.15f, 0.58f, length * 0.92f));
        }

        /// <summary>A trading boat the sea broke long ago: half its strakes gone, its ribs in the air, the sand up to its belly.
        /// Bow towards +Z, keel on y = 0; the caller buries and tilts it.</summary>
        internal void Wreck()
        {
            const float length = 17f, beam = 5.6f, depth = 3.1f;
            var hull = HullOf(length, beam, depth, 0.62f, 0.30f);
            Rod(V(0f, -0.06f, -length * 0.5f), V(0f, 0.02f, length * 0.40f), 0.17f, Tarred, 0.17f, 8);
            Bend(t => hull(0.84f + 0.16f * Mathf.Min(1f, t * 1.35f), Mathf.Min(1f, t)) + V(0f, 0.05f + 1.15f * t * t * t, 0.05f + 0.35f * t * t * t), X, 0.17f, Tarred, 18, 9);
            // The boards that held.
            const int strakes = 11;
            for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < strakes; k++)
            {
                float from = 0f;
                while (from < 0.97f)
                {
                    float piece = Roll(0.10f, 0.30f), to = Mathf.Min(0.985f, from + piece), v = (k + 0.5f) / strakes, u = (from + to) * 0.5f;
                    // Worn from the top down, most of all amidships on the side that took the sea.
                    float hole = Mathf.InverseLerp(0.30f, 1f, v) * (side < 0 ? 0.95f : 0.62f) * (0.45f + 0.75f * Mathf.Sin(Mathf.Clamp01((u - 0.12f) / 0.72f) * Mathf.PI));
                    if (Roll(0f, 1f) > hole)
                    {
                        var c = v < 0.42f ? Color.Lerp(Tarred, Seaweed, Roll(0.0f, 0.45f)) : k == strakes - 1 ? Tint(Brick, 0.74f) : Color.Lerp(Grey, Bleached, Roll(0.1f, 0.9f));
                        c.a = 0f;
                        Strake(hull, side, (float)k / strakes, (k + 1f) / strakes + 0.008f, from, to - 0.004f, 0.055f, c, Tint(Tarred, 1.5f));
                    }
                    from = to;
                }
            }
            // Ribs, some of them broken short.
            for (int i = 0; i < 17; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                float u = 0.05f + i * 0.052f, top = Roll(0f, 1f) < 0.32f ? Roll(0.45f, 0.8f) : Roll(0.96f, 1.10f);
                Vector3 Rib(float t)
                {
                    float v = t * top;
                    var p = hull(u, Mathf.Min(1f, v));
                    return V((p.x - 0.13f) * side, p.y + 0.05f + Mathf.Max(0f, v - 1f) * depth, p.z);
                }
                Bend(Rib, Vector3.forward, 0.085f, Tint(Grey, Roll(0.7f, 0.95f)), 12, 7);
                var end = Rib(1f);
                Lump(end, V(0.085f, 0.05f, 0.085f), Tint(Bleached, 0.9f), Roll(0f, 90f), 0.2f, 7);
            }
            // What is left of the deck, aft, over its beams.
            foreach (var u in new[] { 0.10f, 0.19f, 0.28f, 0.62f, 0.80f })
            {
                var p = hull(u, 0.84f);
                if (u < 0.5f || u > 0.7f) Rod(V(-p.x + 0.08f, p.y, p.z), V(p.x - 0.08f, p.y + 0.05f, p.z), 0.10f, Tint(Grey, 0.85f), 0.10f, 8);
                else Rod(V(-p.x + 0.08f, p.y, p.z), V(p.x * 0.2f, p.y - 1.1f, p.z + 0.3f), 0.10f, Tint(Grey, 0.85f), 0.08f, 8);
            }
            for (int i = 0; i < 13; i++)
            {
                if (i == 3 || i == 8 || i == 9) continue;
                float x = -1.75f + i * 0.29f, back = -length * 0.5f + 0.15f, reach = Roll(2.2f, 4.2f);
                float y = hull(0.06f, 0.84f).y + 0.12f;
                Plank(V(x, y + 0.25f, back), V(x + Roll(-0.04f, 0.04f), hull(0.24f, 0.84f).y + 0.13f, back + reach), 0.27f, 0.055f, Color.Lerp(Grey, Bleached, Roll(0f, 0.8f)), Y);
            }
            // The stern, its window empty.
            for (int k = 0; k < 9; k++)
            {
                float v = 0.16f + k * 0.095f;
                var p = hull(0.004f, v);
                var c = Color.Lerp(Grey, Bleached, Roll(0f, 0.7f));
                if (k == 5 || k == 6)
                    for (int side = -1; side <= 1; side += 2) Plank(V(side * 0.62f, p.y, p.z), V(side * p.x, p.y, p.z), 0.31f, 0.06f, c, Vector3.forward);
                else Plank(V(-p.x, p.y, p.z), V(p.x, p.y, p.z), 0.31f, 0.06f, k == 8 ? Tint(Finish(Mustard, 0f), 0.8f) : c, Vector3.forward);
            }
            // The mast snapped above the deck and fell over the side, with a rag of its sail.
            Rod(V(0f, 0.2f, 1.1f), V(0.05f, 3.9f, 1.0f), 0.19f, Tint(Grey, 0.9f), 0.17f, 10);
            for (int i = 0; i < 6; i++) { var s = Radial(i * Tau / 6f) * 0.10f; Rod(V(0.05f, 3.8f, 1f) + s, V(0.05f, Roll(4.1f, 4.6f), 1f) + s * 1.3f, 0.045f, Bleached, 0.012f, 5); }
            Vector3 foot = V(-0.9f, 3.5f, 0.6f), tip = V(-8.2f, 1.5f, -2.0f);
            Rod(foot, tip, 0.16f, Tint(Grey, 0.95f), 0.11f, 10);
            Rod(V(-5.2f, 2.9f, -3.4f), V(-6.0f, 1.65f, 1.3f), 0.075f, Tint(Grey, 0.9f), 0.06f, 8);
            Cloth(12, 9, (u, v) => Vector3.Lerp(V(-5.25f, 2.75f, -3.1f), V(-5.95f, 1.72f, 0.9f), u) + V(-0.22f * v, -v * (1.55f - 0.9f * u + 0.35f * Mathf.Sin(u * 17f)), 0.12f * Mathf.Sin(v * 6f + u * 8f)),
                (u, v) => Tint(Cream, 0.86f - 0.10f * v), (u, v) => v * 0.8f);
            for (int i = 0; i < 4; i++) Line(Vector3.Lerp(foot, tip, 0.25f + i * 0.2f), V(-2.2f - i * 1.4f, 0.9f, 3.4f - i), 0.5f, 0.018f, 10);
            // Walls to walk against: the two sides, the stern and what is left of the deck.
            for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 6; k++)
            {
                float u0 = 0.02f + k * 0.155f, u1 = u0 + 0.155f;
                Vector3 a = hull(u0, 0.62f), b = hull(u1, 0.62f);
                a.x *= side; b.x *= side;
                var mid = (a + b) * 0.5f;
                Blocks.Add(new Block { Centre = V(mid.x, 1.35f, mid.z), Size = V(0.35f, 2.7f, (b - a).magnitude + 0.1f), Turn = Quaternion.LookRotation(V(b.x - a.x, 0f, b.z - a.z)) });
            }
            Hard(V(0f, 1.4f, -length * 0.5f), V(3.4f, 2.6f, 0.3f));
            Hard(V(0f, hull(0.12f, 0.84f).y + 0.12f, -length * 0.5f + 1.7f), V(3.6f, 0.2f, 3.2f));
            Hard(V(0.02f, 2f, 1.05f), V(0.4f, 4f, 0.4f), true);
        }

        /// <summary>The wreck as the last tide left it: down by the stern, leaning on its good side.</summary>
        internal void WreckAshore() => Put0(V(0f, -1.6f, 0f), 0f, Wreck, Quaternion.Euler(-3.5f, 0f, -15f));

        // ---------------------------------------------------------------- the people of the boats

        /// <summary>A net drying on a frame of poles, its floats along the top.</summary>
        internal void NetFrame(float width)
        {
            float half = width * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * half, -0.35f, 0f), V(s * (half + 0.05f), 2.15f, 0.02f), 0.050f, Timber, 0.038f);
                Rod(V(s * (half - 0.1f), -0.2f, -0.85f), V(s * (half + 0.03f), 1.75f, 0f), 0.034f, Timber, 0.028f);
                Lash(V(s * (half + 0.045f), 1.98f, 0f), X, 0.062f, 4, 0.012f);
            }
            Rod(V(-half - 0.3f, 1.98f, 0.04f), V(half + 0.3f, 2.0f, 0.04f), 0.034f, Timber, 0.030f);
            Put0(V(0f, 1.93f, 0.03f), 0f, () => FishNet(width - 0.2f, 1.45f));
            Put0(V(half * 0.55f, 0f, 0.5f), 30f, () => { for (int i = 0; i < 4; i++) Ring(Y * (0.03f + i * 0.045f), Y, 0.26f - i * 0.03f, 0.024f, Rope, 24); });
            Hard(V(0f, 1f, 0f), V(width, 2f, 0.16f), true);
        }

        /// <summary>A striped cloth stretched over four poles, for shade and rain; open on every side. Front towards +Z.</summary>
        internal void Awning(float width, float depth, Color a, Color b)
        {
            float w = width * 0.5f, d = depth * 0.5f;
            const float front = 2.55f, back = 2.0f;
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                float top = z > 0 ? front : back;
                Rod(V(x * w, -0.35f, z * d), V(x * (w + 0.04f), top + 0.10f, z * d), 0.050f, Timber, 0.038f);
                Lash(V(x * (w + 0.035f), top - 0.03f, z * d), Y, 0.056f, 4, 0.012f);
                var peg = V(x * (w + 0.95f), 0.02f, z * (d + 0.75f));
                Line(V(x * w, top, z * d), peg + Y * 0.05f, 0.03f, 0.011f, 5);
                Rod(peg - Y * 0.14f, peg + V(x * 0.05f, 0.11f, 0f), 0.022f, Timber, 0.018f, 5);
                Hard(V(x * w, 1.1f, z * d), V(0.12f, 2.2f, 0.12f), true);
            }
            Vector3 Sheet(float u, float v)
            {
                float sag = 0.20f * Mathf.Sin(Mathf.PI * u) + 0.13f * Mathf.Sin(Mathf.PI * v) * Mathf.Sin(Mathf.PI * u);
                return V((2f * u - 1f) * (w + 0.02f), Mathf.Lerp(front, back, v) - sag, Mathf.Lerp(d + 0.04f, -d - 0.04f, v));
            }
            Panels(8, 2, 10, Sheet, (u, v) => 0.35f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v), a, b);
            for (int s = 0; s <= 1; s++)
                Panels(8, 3, 3, (u, v) =>
                {
                    var p = Sheet(u, s);
                    float lobe = 0.13f + 0.12f * Mathf.Abs(Mathf.Sin(u * 8f * Mathf.PI));
                    return p + V(0f, -lobe * v, (s == 0 ? 0.03f : -0.03f) * v);
                }, (u, v) => v * 0.55f, b, a);
            Rod(V(0f, front - 0.21f, d * 0.4f), V(0f, front - 0.50f, d * 0.4f), 0.006f, Iron, 0.006f, 4);
            Put0(V(0f, front - 0.99f, d * 0.4f), 0f, LampBody);
        }

        /// <summary>The wall of a hut of leaves: poles with palm thatch over them, one side open. Front towards +Z.</summary>
        internal void PalmShelter()
        {
            const float w = 1.7f, d = 1.35f, high = 2.35f, low = 0.55f;
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * w, -0.35f, d), V(s * w, high, d), 0.055f, Timber, 0.042f);
                Rod(V(s * w, -0.35f, -d), V(s * w, low + 0.12f, -d), 0.050f, Timber, 0.045f);
                Rod(V(s * w, high - 0.04f, d + 0.25f), V(s * w, low - 0.06f, -d - 0.3f), 0.040f, Timber, 0.036f);
                Lash(V(s * w, high - 0.10f, d), X, 0.066f, 4, 0.013f);
                Hard(V(s * w, 1.1f, d), V(0.14f, 2.3f, 0.14f), true);
            }
            for (int k = 0; k < 5; k++)
            {
                float t = k / 4f;
                Rod(V(-w - 0.25f, Mathf.Lerp(high, low, t) + 0.03f, Mathf.Lerp(d + 0.1f, -d - 0.15f, t)), V(w + 0.25f, Mathf.Lerp(high, low, t) + 0.03f, Mathf.Lerp(d + 0.1f, -d - 0.15f, t)), 0.030f, Timber, 0.026f);
            }
            // Fronds laid from the ground up, each row over the one below.
            var fall = V(0f, low - high, -2f * d).normalized;
            Cloth(6, 8, (u, v) => V(Mathf.Lerp(-w - 0.26f, w + 0.26f, u), Mathf.Lerp(high, low, v) + 0.075f, Mathf.Lerp(d + 0.22f, -d - 0.42f, v)), (u, v) => Tint(Finish(Haystack, 0.28f), 0.42f));
            for (int row = 9; row >= 0; row--)
            for (int i = 0; i < 21; i++)
            {
                float t = row / 9.6f;
                var p = V(Mathf.Lerp(-w - 0.32f, w + 0.32f, (i + Roll(-0.4f, 0.4f)) / 20f), Mathf.Lerp(high, low, t) + 0.12f + 0.012f * (9 - row), Mathf.Lerp(d + 0.32f, -d, t));
                var dir = (fall + V(Roll(-0.16f, 0.16f), Roll(-0.05f, 0.03f), 0f)).normalized;
                Leaf(p, dir, Roll(0.72f, 0.95f), Roll(0.26f, 0.36f), Tint(Finish(Color.Lerp(Haystack, Leafy, Roll(0f, 0.5f)), 0.28f), Roll(0.78f, 1.05f)));
            }
            Blocks.Add(new Block { Centre = V(0f, (high + low) * 0.5f, 0f), Size = V(2f * w, 0.12f, 3.2f), Turn = Quaternion.LookRotation(fall), Thin = true });
            // A mat and a bundle for the night.
            Fabric(6, 8, (u, v) => V((u - 0.5f) * 1.7f - 0.5f, 0.04f + 0.006f * Mathf.Sin(u * 40f), (v - 0.5f) * 0.95f - 0.25f), Finish(Sack, 0.1f));
            Put0(V(-1.15f, 0.14f, -0.3f), 90f, () => Bedroll(Vector3.zero, 0.42f, 0.13f, Peacock));
        }

        /// <summary>Long baskets full of small dark fruit and a stack of palm hearts' leaves: the work of the forest.</summary>
        internal void HarvestTray(Color fruit)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 0.85f, -0.1f, 0.3f), V(s * 0.78f, 0.78f, -0.26f), 0.030f, Timber);
                Rod(V(s * 0.85f, -0.1f, -0.3f), V(s * 0.78f, 0.78f, 0.26f), 0.030f, Timber);
                Rod(V(-0.95f, 0.70f, s * 0.24f), V(0.95f, 0.70f, s * 0.24f), 0.024f, Timber);
            }
            Fabric(14, 6, (u, v) => V((u - 0.5f) * 1.8f, 0.72f - 0.13f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v), (v - 0.5f) * 0.6f), Finish(Sack, 0.1f), null, true);
            for (int i = 0; i < 150; i++)
            {
                float x = Roll(-0.7f, 0.7f), z = Roll(-0.2f, 0.2f);
                Lump(V(x, 0.625f + 0.13f * (1f - Mathf.Cos(x / 0.9f * 1.4f)) + Roll(0f, 0.05f), z), V(0.026f, 0.026f, 0.026f), Tint(fruit, Roll(0.75f, 1.25f)), 0f, 0f, 6);
            }
            Hard(V(0f, 0.4f, 0f), V(1.8f, 0.8f, 0.6f));
        }
    }
}
