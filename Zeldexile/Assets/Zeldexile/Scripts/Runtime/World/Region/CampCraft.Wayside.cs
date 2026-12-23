using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>What the orchard people leave along the roads: carts, tents, stalls, fences, boats. Each piece is
    /// modelled in metres around its own foot, front towards +Z, and <see cref="Put"/> stands it on the ground of the
    /// site, so a whole site is still a single mesh.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>A solid part of a piece, in the axes of the site.</summary>
        internal struct Block
        {
            public Vector3 Centre, Size;
            public Quaternion Turn;
            /// <summary>Too thin to hide the hero: the camera looks past it.</summary>
            public bool Thin;
            /// <summary>Set when it is a thing of its own, to be stood there with its own shape and weight.</summary>
            public LooseThing Thing;
        }

        internal readonly List<Block> Blocks = new List<Block>();
        /// <summary>Flowers standing on something: nothing to bump into, but enough to hide a face.</summary>
        internal readonly List<Vector3> Bouquets = new List<Vector3>();
        /// <summary>Lamps that glow at night, in the axes of the site.</summary>
        internal readonly List<Vector3> Lamps = new List<Vector3>();
        /// <summary>Told the place and reach of every piece, to wear the grass under it.</summary>
        internal Action<Vector3, float> Wear;
        private Quaternion _facing = Quaternion.identity;

        // Dyed cloth without the woven motifs of the shelter; it moves in the wind by its own weight.
        private const float Loose = 0.63f;
        private static readonly Color Cream = new Color(0.95f, 0.87f, 0.69f, Loose), Brick = new Color(0.74f, 0.23f, 0.12f, Loose);
        private static readonly Color Mustard = new Color(0.93f, 0.62f, 0.16f, Loose), Teal = new Color(0.07f, 0.43f, 0.44f, Loose);
        private static readonly Color Leafy = new Color(0.37f, 0.52f, 0.20f, Loose), Navy = new Color(0.09f, 0.18f, 0.30f, Loose);
        private static readonly Color Rose = new Color(0.85f, 0.42f, 0.36f, Loose);
        private static readonly Color Straw = new Color(0.86f, 0.68f, 0.33f, 0f), Grey = new Color(0.47f, 0.40f, 0.33f, 0f);
        private static readonly Color Orange = new Color(1.00f, 0.52f, 0.10f, 0.3f), Pear = new Color(0.94f, 0.79f, 0.23f, 0.3f);
        private static readonly Color Nut = new Color(0.52f, 0.24f, 0.11f, 0.3f), Sack = new Color(0.72f, 0.60f, 0.41f, 0.1f);
        private static readonly Color Glass = new Color(1f, 0.67f, 0.17f, 0.8f);

        internal void Face(float yaw) => _facing = Quaternion.Euler(0f, yaw, 0f);

        /// <summary>A place on the ground of the site: metres to its right and to its front.</summary>
        internal Vector3 Spot(float x, float z, float rise = 0f) => Ground(_facing * V(x, 0f, z), rise);

        /// <summary>Builds a piece around the origin and stands it at (x, z). lean: how much it follows the slope.</summary>
        internal void Put(float x, float z, float yaw, Action piece, float wear = 1.2f, float lean = 0f, float scale = 1f, float rise = 0f)
        {
            int vertex = Solid.Vertices.Count, block = Blocks.Count, lamp = Lamps.Count, flame = Flames.Vertices.Count, halo = Halos.Vertices.Count, bouquet = Bouquets.Count;
            piece();
            var at = Spot(x, z, rise);
            var turn = _facing * Quaternion.Euler(0f, yaw, 0f);
            if (lean > 0f && _world != null)
            {
                var normal = _world.GroundNormal(_origin.x + at.x, _origin.z + at.z);
                turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Y, normal), lean) * turn;
            }
            for (int i = vertex; i < Solid.Vertices.Count; i++)
            {
                Solid.Vertices[i] = at + turn * (Solid.Vertices[i] * scale);
                Solid.Normals[i] = turn * Solid.Normals[i];
            }
            for (int i = flame; i < Flames.Vertices.Count; i++)
            {
                Flames.Vertices[i] = at + turn * (Flames.Vertices[i] * scale);
                Flames.Normals[i] = turn * Flames.Normals[i];
            }
            for (int i = halo; i < Halos.Vertices.Count; i++) Halos.Vertices[i] = at + turn * (Halos.Vertices[i] * scale);
            for (int i = bouquet; i < Bouquets.Count; i++) Bouquets[i] = at + turn * (Bouquets[i] * scale);
            for (int i = block; i < Blocks.Count; i++)
            {
                var b = Blocks[i];
                b.Centre = at + turn * (b.Centre * scale);
                b.Size *= scale;
                b.Turn = turn * b.Turn;
                Blocks[i] = b;
            }
            for (int i = lamp; i < Lamps.Count; i++)
            {
                Lamps[i] = at + turn * (Lamps[i] * scale);
                Halo(Lamps[i]);
            }
            if (wear <= 0f) return;
            if (Solid.Vertices.Count == vertex)
            {
                // What can be pushed away leaves no painted shade behind.
                Wear?.Invoke(at, wear);
                return;
            }
            Contact(at, wear * 0.9f, wear * 0.9f, 0.42f, 4);
            Wear?.Invoke(at, wear);
        }

        /// <summary>The glow of the lanterns, drawn from far away.</summary>
        internal readonly StylizedTree.Builder Halos = new StylizedTree.Builder();

        private void Halo(Vector3 p)
        {
            var tint = new Color(1f, 0.51f, 0.12f);
            var size = new Vector4(0.80f, 0.80f, 0.17f, 0.46f);
            int a = Halos.Add(p, Y, tint, size, new Vector2(-1f, -1f));
            Halos.Add(p, Y, tint, size, new Vector2(-1f, 1f));
            Halos.Add(p, Y, tint, size, new Vector2(1f, 1f));
            Halos.Add(p, Y, tint, size, new Vector2(1f, -1f));
            Halos.Triangles.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
        }

        private void Hard(Vector3 centre, Vector3 size, bool thin = false, float yaw = 0f) =>
            Blocks.Add(new Block { Centre = centre, Size = size, Turn = Quaternion.Euler(0f, yaw, 0f), Thin = thin });

        // ---------------------------------------------------------------- joinery

        /// <summary>A sawn board with worn edges. up: which way its wide face looks.</summary>
        private void Plank(Vector3 a, Vector3 b, float width, float thick, Color colour, Vector3 up)
        {
            var axis = (b - a).normalized;
            var side = Vector3.Cross(up, axis).normalized;
            var top = Vector3.Cross(axis, side);
            float w = width * 0.5f, t = thick * 0.5f, c = Mathf.Min(w, t) * 0.4f, length = (b - a).magnitude, drift = Roll(0f, 30f);
            var rim = new[]
            {
                new Vector2(w - c, t), new Vector2(w, t - c), new Vector2(w, c - t), new Vector2(w - c, -t),
                new Vector2(c - w, -t), new Vector2(-w, c - t), new Vector2(-w, t - c), new Vector2(c - w, t)
            };
            colour = Tint(colour, Roll(0.86f, 1.14f));
            float run = drift;
            for (int i = 0; i < 8; i++)
            {
                Vector2 p = rim[i], q = rim[(i + 1) % 8];
                var n = (side * (p.x + q.x) + top * (p.y + q.y)).normalized;
                if (i % 2 == 1) n = Mathf.Abs(p.x - q.x) < 0.0001f ? side * Mathf.Sign(p.x) : n;
                float next = run + (q - p).magnitude;
                Vector3 u = side * p.x + top * p.y, v = side * q.x + top * q.y;
                int k = Solid.Add(a + u, n, colour, default, new Vector2(run, 0f));
                Solid.Add(a + v, n, colour, default, new Vector2(next, 0f));
                Solid.Add(b + v, n, colour, default, new Vector2(next, length));
                Solid.Add(b + u, n, colour, default, new Vector2(run, length));
                Quad(Solid, k, k + 1, k + 2, k + 3);
                run = next;
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int first = Solid.Vertices.Count;
                var end = sign > 0 ? b : a;
                for (int i = 0; i < 8; i++)
                {
                    int k = Solid.Add(end + side * rim[i].x + top * rim[i].y, axis * sign, Tint(colour, 1.18f), default, rim[i] * 3f);
                    if (i > 1) Solid.Tri(first, k - 1, k, end - axis * sign);
                }
            }
        }

        private void Cloth(int cols, int rows, Func<float, float, Vector3> sheet, Func<float, float, Color> dye, Func<float, float, float> wind = null)
        {
            for (int side = 1; side >= -1; side -= 2)
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float u = (float)i / cols, v = (float)j / rows;
                var du = sheet(Mathf.Min(1f, u + 0.009f), v) - sheet(Mathf.Max(0f, u - 0.009f), v);
                var dv = sheet(u, Mathf.Min(1f, v + 0.009f)) - sheet(u, Mathf.Max(0f, v - 0.009f));
                var normal = Vector3.Cross(dv, du).normalized * side;
                if (normal == Vector3.zero) normal = Y * side;
                var c = dye(u, v);
                int a = Solid.Add(sheet(u, v), normal, side > 0 ? c : Tint(c, 0.84f), new Vector4(wind?.Invoke(u, v) ?? 0f, 0f, 0f, 0f), new Vector2(u, v));
                if (i > 0 && j > 0) Quad(Solid, a - cols - 2, a - 1, a, a - cols - 1);
            }
        }

        private void Panels(int panels, int each, int rows, Func<float, float, Vector3> sheet, Func<float, float, float> wind, params Color[] dyes)
        {
            // Every stripe is its own strip of cloth, so two dyes never blend across a triangle.
            for (int k = 0; k < panels; k++)
            {
                float from = (float)k / panels, step = 1f / panels;
                var dye = dyes[k % dyes.Length];
                Cloth(each, rows, (u, v) => sheet(from + u * step, v), (u, v) => dye, wind == null ? null : (u, v) => wind(from + u * step, v));
            }
        }

        private void Line(Vector3 a, Vector3 b, float sag, float cord = 0.010f, int steps = 10)
        {
            var side = Vector3.Cross(b - a, Y).normalized;
            Bend(t => Vector3.LerpUnclamped(a, b, t) - Y * (4f * sag * t * (1f - t)), side, cord, Rope, steps, 4);
        }

        /// <summary>The same orange and pear the orchard bears, cut for a heap: round body, dimple and stem, or belly and neck.</summary>
        private void Fruit(Vector3 p, float r, Color colour)
        {
            var c = Tint(colour, Roll(0.90f, 1.08f));
            if (colour.g < 0.65f)
            {
                Lump(p, V(r, r * 0.95f, r), c, Roll(0f, 360f), 0f, 12);
                if (_rng.Next(2) == 0) Rod(p + Y * r * 0.88f, p + V(0.006f, r * 1.16f, 0.004f), 0.007f, Leafy, 0.004f, 5);
                return;
            }
            var lie = (V(Roll(-1f, 1f), Roll(0.05f, 0.9f), Roll(-1f, 1f))).normalized;
            Lump(p, V(r, r * 0.95f, r), c, 0f, 0f, 12);
            Lump(p + lie * r * 0.78f, V(r * 0.64f, r * 0.62f, r * 0.64f), Tint(c, 1.03f), 0f, 0f, 10);
            Rod(p + lie * r * 1.3f, p + lie * r * 1.62f, 0.006f, Walnut, 0.004f, 4);
        }

        // ---------------------------------------------------------------- goods

        internal void Crate(Color fruit, float w = 0.62f, float d = 0.44f, float h = 0.30f, bool full = true)
        {
            if (Loosen(new LooseThing { Kind = LooseKind.Crate, Size = V(w, h, d), Load = LoadOf(fruit), Full = full }, Vector3.zero)) return;
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    float y = 0.055f + k * (h - 0.05f) / 2.4f;
                    Plank(V(-w / 2, y, s * d / 2), V(w / 2, y, s * d / 2), 0.085f, 0.016f, Split, Vector3.forward * s);
                    Plank(V(s * w / 2, y, -d / 2), V(s * w / 2, y, d / 2), 0.085f, 0.016f, Split, X * s);
                }
                for (int q = -1; q <= 1; q += 2) Plank(V(s * (w / 2 - 0.022f), 0f, q * (d / 2 - 0.022f)), V(s * (w / 2 - 0.022f), h + 0.02f, q * (d / 2 - 0.022f)), 0.035f, 0.035f, Timber, X);
            }
            Plank(V(-w / 2, 0.025f, 0f), V(w / 2, 0.025f, 0f), d, 0.018f, Walnut, Y);
            Hard(V(0f, h / 2, 0f), V(w, h + 0.06f, d));
            if (!full) return;
            for (int i = 0; i < 5; i++)
            for (int j = 0; j < 3; j++)
                Fruit(V((i - 2) * w * 0.185f + Roll(-0.015f, 0.015f), h - 0.01f + Roll(-0.02f, 0.02f), (j - 1) * d * 0.28f + Roll(-0.015f, 0.015f)), 0.058f, fruit);
            for (int i = 0; i < 3; i++) Fruit(V(Roll(-0.14f, 0.14f), h + 0.07f, Roll(-0.07f, 0.07f)), 0.058f, fruit);
        }

        internal void Barrel(bool water = false)
        {
            if (Loosen(new LooseThing { Kind = LooseKind.Barrel, Size = V(0.59f, 0.80f, 0.59f), Full = water }, Vector3.zero)) return;
            Vessel(Vector3.zero, 14, (0f, 0f, Walnut), (0f, 0.23f, Walnut), (0.14f, 0.265f, Timber), (0.40f, 0.295f, Timber), (0.66f, 0.265f, Timber),
                (0.80f, 0.23f, Walnut), (0.80f, 0.205f, Split), (0.73f, 0.20f, Walnut), (0.73f, 0f, water ? Finish(Peacock, 0.2f) : Split));
            foreach (var (y, r) in new[] { (0.07f, 0.252f), (0.25f, 0.287f), (0.55f, 0.287f), (0.73f, 0.252f) }) Ring(Y * y, Y, r, 0.014f, Iron, 14);
            for (int i = 0; i < 14; i++)
            {
                var a = Radial(i * Tau / 14f + 0.1f);
                Bend(t => a * Mathf.Lerp(0.236f, 0.298f, Mathf.Sin(t * Mathf.PI)) + Y * (0.02f + t * 0.76f), Vector3.Cross(a, Y), 0.0035f, Tint(Walnut, 0.6f), 5, 3);
            }
            Hard(Y * 0.4f, V(0.5f, 0.82f, 0.5f));
        }

        internal void SackPile(int count, Color open)
        {
            for (int i = 0; i < count; i++)
            {
                var p = i == 0 ? Vector3.zero : Radial(i * 2.2f + 0.4f) * 0.44f;
                float lean = i == 0 ? 0f : 0.06f;
                Lump(p + Y * 0.24f, V(0.24f, 0.27f, 0.21f), Sack, i * 67f, 0.05f, 10);
                var neck = p * (1f - lean) + Y * 0.49f;
                if (i == 0)
                {
                    // The open one shows what it carries.
                    Ring(neck, Y, 0.165f, 0.034f, Tint(Sack, 1.12f), 12);
                    for (int k = 0; k < 9; k++) Fruit(neck + Radial(k * 2.4f) * (0.036f * Mathf.Sqrt(k) * 1.2f) + Y * 0.005f, 0.044f, open);
                }
                else
                {
                    Lash(neck, Y, 0.066f, 3, 0.011f);
                    Lump(neck + Y * 0.07f, V(0.115f, 0.06f, 0.085f), Tint(Sack, 1.1f), i * 40f, 0.14f, 8);
                }
            }
            Hard(Y * 0.22f, V(0.8f, 0.46f, 0.8f));
        }

        internal void Basket(Color fruit, bool full = true)
        {
            if (Loosen(new LooseThing { Kind = LooseKind.Basket, Size = V(0.53f, 0.31f, 0.53f), Load = LoadOf(fruit), Full = full }, Vector3.zero)) return;
            Vessel(Vector3.zero, 26, (0f, 0f, Wicker), (0f, 0.19f, Wicker), (0.10f, 0.235f, Tint(Wicker, 0.92f)), (0.22f, 0.262f, Wicker), (0.28f, 0.258f, Tint(Wicker, 0.8f)),
                (0.28f, 0.235f, Tint(Wicker, 0.8f)), (0.16f, 0.21f, Tint(Wicker, 0.5f)), (0.16f, 0f, Tint(Wicker, 0.4f)));
            for (int k = 0; k < 5; k++) Ring(Y * (0.035f + k * 0.045f), Y, 0.213f + 0.010f * k, 0.008f, Tint(Wicker, k % 2 == 0 ? 0.8f : 1.08f), 26);
            Bend(t => V(Mathf.Cos(t * Mathf.PI) * 0.25f, 0.27f + Mathf.Sin(t * Mathf.PI) * 0.24f, 0f), Vector3.forward, 0.016f, Walnut, 12);
            for (int k = 0; full && k < 12; k++) Fruit(Radial(k * 2.4f) * (0.052f * Mathf.Sqrt(k)) + Y * (0.275f - 0.006f * k), 0.055f, fruit);
            Hard(Y * 0.15f, V(0.46f, 0.32f, 0.46f));
        }

        internal void Pots()
        {
            foreach (var (x, z, s, glaze) in new[] { (0f, 0f, 1.25f, Peacock), (0.44f, 0.16f, 0.88f, Russet), (0.10f, 0.46f, 0.72f, Linen) })
            {
                var dye = Finish(glaze, 0.3f);
                if (!Loosen(new LooseThing { Kind = LooseKind.Pot, Size = V(0.43f * s, PotHeight * s, 0.43f * s), Tint = dye, Load = s > 1f ? "azul" : s > 0.8f ? "rubro" : "cru" }, V(x, 0f, z)))
                {
                    Pot(V(x, 0f, z), s, dye);
                    Hard(V(x, PotHeight * s * 0.5f, z), V(0.4f * s, PotHeight * s, 0.4f * s));
                }
            }
        }

        internal void Hay(int bales)
        {
            for (int i = 0; i < bales; i++)
            {
                var p = i < 2 ? V(i * 0.98f - 0.49f, 0.24f, 0f) : V(0.05f, 0.71f, 0.03f);
                var q = Quaternion.Euler(0f, i * 11f - 7f, 0f);
                // Pressed flakes side by side, none quite flush with the next.
                var hay = Haystack;
                for (int k = 0; k < 11; k++)
                {
                    float x = (k - 5) * 0.084f, high = Roll(0.222f, 0.243f), deep = Roll(0.462f, 0.492f);
                    Plank(p + q * V(x, -0.235f, 0f), p + q * V(x + Roll(-0.012f, 0.012f), high, Roll(-0.008f, 0.008f)), deep, 0.098f, Tint(hay, Roll(0.80f, 1.12f)), q * X);
                }
                foreach (var x in new[] { -0.24f, 0.24f })
                    Bend(t => p + q * (V(x, 0f, 0f) + V(0f, Mathf.Clamp(Mathf.Cos(t * Tau) * 0.36f, -0.245f, 0.245f), Mathf.Clamp(Mathf.Sin(t * Tau) * 0.38f, -0.25f, 0.25f))), X, 0.009f, Rope, 24, 4);
                for (int k = 0; k < 120; k++)
                {
                    // Loose straw lying along every face and sticking out at the edges.
                    int side = k % 5;
                    var out_ = side == 0 ? V(0f, 0f, 1f) : side == 1 ? V(0f, 0f, -1f) : side == 2 ? Y : side == 3 ? X : -X;
                    var face = V(Roll(-0.45f, 0.45f), Roll(-0.21f, 0.22f), Roll(-0.22f, 0.22f));
                    if (side < 2) face.z = out_.z * 0.236f;
                    else if (side == 2) face.y = 0.228f;
                    else face.x = out_.x * 0.462f;
                    var lie = V(Roll(-1f, 1f), Roll(-0.6f, 0.6f), Roll(-1f, 1f));
                    lie = (lie - out_ * Vector3.Dot(lie, out_)).normalized * Roll(0.06f, 0.17f) + out_ * Roll(0.005f, 0.05f);
                    Rod(p + q * face, p + q * (face + lie), 0.0055f, Tint(Straw, Roll(0.85f, 1.35f)), 0.002f, 3);
                }
                Hard(p, V(0.94f, 0.49f, 0.5f), false, i * 11f - 7f);
            }
        }

        internal void LogPile()
        {
            for (int row = 0; row < 4; row++)
            for (int i = 0; i < 6 - row; i++)
            {
                float r = Roll(0.105f, 0.125f), x = (i - (5 - row) * 0.5f) * 0.25f, y = 0.12f + row * 0.215f, z = Roll(-0.06f, 0.06f);
                Rod(V(x, y, z - 0.55f), V(x, y, z + 0.55f), r, Tint(Walnut, Roll(0.9f, 1.4f)), r * Roll(0.9f, 1f), 9);
                for (int s = -1; s <= 1; s += 2)
                {
                    Rod(V(x, y, z + s * 0.55f), V(x, y, z + s * 0.556f), r * 0.86f, Split, r * 0.86f, 9);
                    Rod(V(x, y, z + s * 0.556f), V(x, y, z + s * 0.559f), r * 0.4f, Tint(Split, 0.75f), r * 0.4f, 7);
                }
            }
            foreach (var x in new[] { -0.80f, 0.80f }) for (int s = -1; s <= 1; s += 2) Rod(V(x, -0.15f, s * 0.36f), V(x * 1.03f, 0.95f, s * 0.36f), 0.036f, Timber, 0.03f);
            Hard(Y * 0.38f, V(1.6f, 0.8f, 1.1f));
        }

        internal void ChoppingStump()
        {
            Vessel(Vector3.zero, 12, (-0.1f, 0.36f, Walnut), (0.06f, 0.30f, Walnut), (0.42f, 0.275f, Timber), (0.44f, 0.25f, Split), (0.44f, 0.12f, Tint(Split, 0.8f)), (0.442f, 0f, Split));
            // The axe bites the rim.
            var edge = V(0.06f, 0.43f, 0.02f);
            var grip = edge + V(0.46f, 0.52f, 0.16f);
            Rod(edge + V(-0.02f, 0.08f, -0.01f), grip, 0.019f, Timber, 0.023f);
            AxeHead(edge + V(-0.028f, 0.052f, -0.006f), (grip - edge).normalized);
            for (int i = 0; i < 12; i++)
            {
                var a = Radial(Roll(0f, Tau)) * Roll(0.42f, 0.95f);
                Plank(a + Y * 0.02f, a + Radial(Roll(0f, Tau)) * Roll(0.06f, 0.15f) + Y * 0.025f, 0.05f, 0.015f, Split, Y);
            }
            Hard(Y * 0.2f, V(0.5f, 0.5f, 0.5f));
        }

        /// <summary>A forged head around the end of its handle: a thick poll, a waist and a flared, thin bit, biting down.</summary>
        private void AxeHead(Vector3 eye, Vector3 handle)
        {
            var side = Vector3.Cross(handle, Y).normalized;
            var bite = Vector3.Cross(side, handle).normalized;
            if (bite.y > 0f) bite = -bite;
            // Across the head from the poll to the bit: place, half height, half thickness, how bright.
            var cuts = new[] { (-0.060f, 0.036f, 0.021f, 0.85f), (-0.028f, 0.033f, 0.024f, 0.95f), (0.012f, 0.031f, 0.023f, 0.95f), (0.050f, 0.036f, 0.015f, 1.0f), (0.088f, 0.052f, 0.008f, 1.05f), (0.116f, 0.071f, 0.0045f, 1.5f), (0.128f, 0.076f, 0.0006f, 1.9f) };
            var ring = new[] { (1f, 0.72f), (0.72f, 1f), (-0.72f, 1f), (-1f, 0.72f), (-1f, -0.72f), (-0.72f, -1f), (0.72f, -1f), (1f, -0.72f) };
            for (int k = 0; k + 1 < cuts.Length; k++)
            for (int i = 0; i < ring.Length; i++)
            {
                Vector3 At(int cut, int corner)
                {
                    var (along, high, thick, _) = cuts[cut];
                    var (h, t) = ring[corner % ring.Length];
                    // The bit is a bow, not a straight line.
                    return eye + bite * (along - (cut >= 5 ? 0.016f * h * h : 0f)) + handle * (high * h) + side * (thick * t);
                }
                Vector3 a = At(k, i), b = At(k, i + 1), c = At(k + 1, i + 1), d = At(k + 1, i);
                var n = Vector3.Cross(b - a, d - a).normalized;
                if (Vector3.Dot(n, a + c - eye * 2f - bite * (cuts[k].Item1 + cuts[k + 1].Item1)) < 0f) n = -n;
                int v = Solid.Add(a, n, Tint(Iron, cuts[k].Item4), default, default);
                Solid.Add(b, n, Tint(Iron, cuts[k].Item4), default, default);
                Solid.Add(c, n, Tint(Iron, cuts[k + 1].Item4), default, default);
                Solid.Add(d, n, Tint(Iron, cuts[k + 1].Item4), default, default);
                Quad(Solid, v, v + 1, v + 2, v + 3);
                if (k > 0) continue;
                // The flat of the poll.
                int p = Solid.Add(eye - bite * 0.060f, -bite, Tint(Iron, 0.9f), default, default);
                Solid.Add(a, -bite, Tint(Iron, 0.9f), default, default);
                Solid.Add(b, -bite, Tint(Iron, 0.9f), default, default);
                Solid.Tri(p, p + 1, p + 2, eye);
            }
        }

        // ---------------------------------------------------------------- carts

        private void Wheel(Vector3 c, Vector3 axis, float r)
        {
            var q = Quaternion.FromToRotation(Y, axis);
            for (int i = 0; i < 6; i++)
            {
                // Six felloes make the rim.
                float from = i / 6f, step = 1f / 6f;
                Bend(t => c + q * Radial((from + Mathf.Lerp(0.012f, 0.988f, t) * step) * Tau) * (r - 0.045f), axis, 0.046f, Tint(Timber, Roll(0.85f, 1.15f)), 5, 6);
            }
            for (int s = -1; s <= 1; s += 2) Ring(c + axis * (s * 0.020f), axis, r + 0.003f, 0.019f, Iron, 24);
            for (int i = 0; i < 12; i++) Rod(c + q * Radial(i * Tau / 12f) * 0.08f, c + q * Radial(i * Tau / 12f) * (r - 0.06f), 0.027f, Timber, 0.019f, 6);
            Rod(c - axis * 0.15f, c + axis * 0.15f, 0.088f, Walnut, 0.078f, 10);
            Ring(c - axis * 0.10f, axis, 0.090f, 0.012f, Iron, 10);
            Ring(c + axis * 0.10f, axis, 0.084f, 0.012f, Iron, 10);
            Rod(c + axis * 0.15f, c + axis * 0.19f, 0.040f, Brass, 0.030f);
        }

        private void CartBody(Color trim)
        {
            const float w = 0.66f, back = -1.15f, front = 1.05f, y = 0.80f;
            for (int i = 0; i < 6; i++) Plank(V(-w + 0.11f + i * 0.22f, y, back), V(-w + 0.11f + i * 0.22f, y, front), 0.212f, 0.045f, Grey, Y);
            foreach (var z in new[] { back + 0.12f, -0.05f, front - 0.10f }) Plank(V(-w - 0.04f, y - 0.065f, z), V(w + 0.04f, y - 0.065f, z), 0.10f, 0.08f, Walnut, Y);
            for (int s = -1; s <= 1; s += 2)
            {
                // Shafts run the length of the cart and reach ahead of it.
                Rod(V(s * 0.52f, y - 0.10f, back + 0.1f), V(s * 0.46f, y - 0.06f, front + 0.1f), 0.048f, Timber, 0.045f);
                Bend(t => V(s * Mathf.Lerp(0.46f, 0.36f, t), y - 0.06f + 0.10f * Mathf.Sin(t * 2.6f), front + 0.1f + t * 1.55f), X, 0.040f, Timber, 8, 7);
                for (int k = 0; k < 3; k++)
                    Plank(V(s * (w + 0.02f + k * 0.035f), y + 0.12f + k * 0.15f, back), V(s * (w + 0.02f + k * 0.035f), y + 0.12f + k * 0.15f, front), 0.125f, 0.026f, k == 2 ? trim : Grey, X * s);
                foreach (var z in new[] { back + 0.08f, -0.05f, front - 0.08f })
                    Plank(V(s * (w + 0.045f), y - 0.09f, z), V(s * (w + 0.135f), y + 0.56f, z), 0.055f, 0.045f, Timber, X * s);
                Ring(V(s * 0.37f, y + 0.02f, front + 1.50f), Vector3.forward, 0.052f, 0.010f, Iron, 10);
            }
            for (int k = 0; k < 3; k++) Plank(V(-w, y + 0.12f + k * 0.15f, front), V(w, y + 0.12f + k * 0.15f, front), 0.125f, 0.026f, k == 2 ? trim : Grey, Vector3.forward);
            Rod(V(-0.80f, 0.64f, 0f), V(0.80f, 0.64f, 0f), 0.045f, Walnut);
            for (int s = -1; s <= 1; s += 2) Plank(V(s * 0.50f, 0.655f, -0.30f), V(s * 0.50f, 0.655f, 0.30f), 0.09f, 0.12f, Walnut, Y);
        }

        /// <summary>A two-wheeled orchard cart resting on its prop, loaded for the market.</summary>
        internal void Cart(bool covered)
        {
            CartBody(covered ? Finish(Peacock, 0f) : Finish(Russet, 0f));
            for (int s = -1; s <= 1; s += 2) Wheel(V(s * 0.90f, 0.64f, 0f), X * s, 0.64f);
            Rod(V(0f, -0.06f, 1.02f), V(0f, 0.74f, 0.98f), 0.040f, Timber, 0.045f);
            Rod(V(-0.14f, -0.05f, 0.94f), V(0f, 0.36f, 1.0f), 0.024f, Timber);
            Hard(V(0f, 0.95f, -0.05f), V(1.55f, 0.75f, 2.3f));
            Hard(V(0f, 0.85f, 1.9f), V(0.95f, 0.16f, 1.5f), true);
            foreach (var s in new[] { -0.9f, 0.9f }) Hard(V(s, 0.62f, 0f), V(0.2f, 1.25f, 1.25f));
            if (covered)
            {
                // Hoops and a canvas over the bed.
                Vector3 Hoop(float u, float v)
                {
                    float a = Mathf.PI * u, dip = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 2f)) * 0.035f;
                    return V(Mathf.Cos(a) * (0.80f - dip * 0.4f), 1.20f + Mathf.Pow(Mathf.Sin(a), 0.8f) * (0.82f - dip), Mathf.Lerp(-1.20f, 1.08f, v));
                }
                foreach (var v in new[] { 0f, 0.5f, 1f }) Bend(t => Hoop(t, v) - Y * 0.02f, Vector3.forward, 0.020f, Timber, 14);
                Panels(6, 4, 12, (u, v) => Hoop(v, u), (u, v) => 0.10f * Mathf.Sin(v * Mathf.PI), Cream, Teal);
                Put0(V(0f, 0.83f, -0.75f), 0f, () => Crate(Orange, 0.58f, 0.40f));
                Put0(V(0.02f, 0.83f, -0.25f), 6f, () => Crate(Pear, 0.58f, 0.40f));
                return;
            }
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 2; j++)
                Put0(V(j * 0.64f - 0.32f, 0.83f, -0.82f + i * 0.60f), Roll(-5f, 5f), () => Crate((i + j) % 2 == 0 ? Orange : Pear, 0.56f, 0.46f));
            Put0(V(-0.20f, 1.21f, -0.50f), 12f, () => Crate(Orange, 0.56f, 0.46f));
            Put0(V(0.28f, 0.83f, 0.80f), 0f, () => Basket(Pear));
        }

        /// <summary>A part of a piece at its own place, before the piece is stood on the ground.</summary>
        private void Put0(Vector3 at, float yaw, Action part, Quaternion? tilt = null)
        {
            int vertex = Solid.Vertices.Count, block = Blocks.Count, lamp = Lamps.Count, flame = Flames.Vertices.Count, halo = Halos.Vertices.Count;
            var held = _held;
            _held |= at.y > 0.02f || tilt.HasValue;
            part();
            _held = held;
            var q = (tilt ?? Quaternion.identity) * Quaternion.Euler(0f, yaw, 0f);
            for (int i = vertex; i < Solid.Vertices.Count; i++)
            {
                Solid.Vertices[i] = at + q * Solid.Vertices[i];
                Solid.Normals[i] = q * Solid.Normals[i];
            }
            for (int i = flame; i < Flames.Vertices.Count; i++)
            {
                Flames.Vertices[i] = at + q * Flames.Vertices[i];
                Flames.Normals[i] = q * Flames.Normals[i];
            }
            for (int i = halo; i < Halos.Vertices.Count; i++) Halos.Vertices[i] = at + q * Halos.Vertices[i];
            for (int i = block; i < Blocks.Count; i++)
            {
                var b = Blocks[i];
                b.Centre = at + q * b.Centre;
                b.Turn = q * b.Turn;
                Blocks[i] = b;
            }
            for (int i = lamp; i < Lamps.Count; i++) Lamps[i] = at + q * Lamps[i];
        }

        /// <summary>A cart that lost a wheel on the road and its fruit on the grass.</summary>
        internal void BrokenCart()
        {
            Put0(V(0f, -0.14f, 0f), 0f, () =>
            {
                CartBody(Finish(Mustard, 0f));
                Wheel(V(0.90f, 0.64f, 0f), X, 0.64f);
            }, Quaternion.Euler(9f, 0f, 24f));
            Put0(V(-1.75f, 0.10f, 0.75f), 0f, () => Wheel(Vector3.zero, Y, 0.64f), Quaternion.Euler(5f, 0f, -4f));
            Put0(V(-1.25f, 0.05f, -0.70f), 34f, () => Crate(Orange, 0.6f, 0.46f, 0.3f, false), Quaternion.Euler(0f, 0f, 78f));
            Put0(V(-1.85f, 0f, -0.35f), 70f, () => Crate(Pear, 0.6f, 0.46f));
            for (int i = 0; i < 26; i++)
            {
                var p = V(-1.5f + Roll(-0.9f, 0.7f), 0.045f, Roll(-1.3f, 1.2f));
                Fruit(p, 0.055f, i % 3 == 0 ? Pear : Orange);
            }
            Plank(V(-0.9f, 0.03f, 1.6f), V(-1.6f, 0.04f, 1.9f), 0.13f, 0.03f, Grey, Y);
            Plank(V(-0.4f, 0.03f, -1.6f), V(-1.0f, 0.03f, -1.5f), 0.11f, 0.03f, Grey, Y);
            Hard(V(0.05f, 0.65f, -0.05f), V(1.6f, 0.9f, 2.3f));
        }

        // ---------------------------------------------------------------- tents

        /// <summary>The ridge tent of one traveller, open at the front.</summary>
        internal void RidgeTent(Color dye, Color band)
        {
            const float w = 1.28f, h = 1.92f, d = 1.45f;
            Vector3 Slope(float u, float v)
            {
                float e = Mathf.Abs(2f * u - 1f), side = Mathf.Sign(2f * u - 1f);
                float sag = Mathf.Sin(Mathf.PI * Mathf.Clamp01(e)) * (0.085f + 0.05f * Mathf.Sin(Mathf.PI * v));
                float ridge = h - 0.055f * Mathf.Sin(Mathf.PI * v);
                float hem = 0.035f * Mathf.Sin(v * 18f) * e * e;
                return V(side * (e * w * (1f + 0.04f * e) + hem), Mathf.Lerp(ridge, 0.03f, e) - sag, (2f * v - 1f) * d * (1f + 0.05f * e));
            }
            // Bands of another dye at the ridge and at both hems.
            foreach (var (from, to, c) in new[] { (0f, 0.075f, band), (0.075f, 0.44f, dye), (0.44f, 0.56f, band), (0.56f, 0.925f, dye), (0.925f, 1f, band) })
                Cloth(Mathf.Max(2, Mathf.RoundToInt((to - from) * 22f)), 10, (u, v) => Slope(Mathf.Lerp(from, to, u), v), (u, v) => c,
                    (u, v) => Mathf.Sin(Mathf.PI * v) * 0.25f * Mathf.Sin(Mathf.PI * Mathf.Abs(2f * Mathf.Lerp(from, to, u) - 1f)));
            Cloth(8, 8, (u, v) => V((2f * u - 1f) * w * (1f - v), 0.03f + (h - 0.07f) * v, -d + 0.06f * Mathf.Sin(u * 9f) * (1f - v)), (u, v) => Tint(dye, 0.9f));
            for (int s = -1; s <= 1; s += 2)
            {
                // Door flaps tied back.
                Cloth(5, 9, (u, v) =>
                {
                    float y = Mathf.Lerp(h - 0.08f, 0.04f, v), outer = w * v * 1.02f, pinch = 1f - 0.72f * Mathf.Exp(-Mathf.Pow((v - 0.62f) / 0.20f, 2f));
                    return V(s * (outer - u * 0.46f * v * pinch), y, d + 0.04f + 0.055f * Mathf.Sin(u * 11f) * v);
                }, (u, v) => u > 0.8f ? band : dye, (u, v) => u * v * 0.35f);
                Rod(V(s * (w * 0.62f - 0.12f), h * 0.38f, d + 0.07f), V(s * (w * 0.66f), h * 0.37f, d + 0.05f), 0.016f, Rope);
                for (int e = -1; e <= 1; e += 2)
                {
                    Rod(V(s * 0.34f, -0.08f, e * (d + 0.10f)), V(-s * 0.13f, h + 0.24f, e * (d + 0.02f)), 0.035f, Timber, 0.026f);
                    var peg = V(s * (w + 0.62f), 0.02f, e * (d + 0.25f));
                    Line(V(s * w * 0.42f, h * 0.56f, e * d), peg + Y * 0.05f, 0.02f, 0.008f, 4);
                    Rod(peg - Y * 0.14f, peg + V(s * 0.05f, 0.10f, 0f), 0.022f, Timber, 0.018f, 5);
                }
            }
            Rod(V(0f, h - 0.02f, -d - 0.22f), V(0f, h - 0.02f, d + 0.30f), 0.032f, Walnut);
            for (int e = -1; e <= 1; e += 2) Lash(V(0f, h, e * (d + 0.05f)), Vector3.forward, 0.055f, 4, 0.012f);
            // A bed inside.
            Fabric(8, 10, (u, v) => V(-0.36f + (u - 0.5f) * 0.92f, 0.055f + 0.015f * Mathf.Sin(u * 14f + v * 5f), Mathf.Lerp(d - 0.35f, -d + 0.2f, v)), Finish(Russet, 0.6f));
            Put0(V(-0.36f, 0.17f, -d + 0.42f), 45f, () => Bedroll(Vector3.zero, 0.40f, 0.14f, Linen));
            Put0(V(0.62f, 0f, -0.75f), 20f, () => Basket(Nut));
            for (int s = -1; s <= 1; s += 2)
                Blocks.Add(new Block { Centre = V(s * w * 0.56f, h * 0.45f, 0f), Size = V(0.10f, 2.1f, d * 2f), Turn = Quaternion.Euler(0f, 0f, s * 33f) });
            Hard(V(0f, 0.7f, -d), V(1.6f, 1.4f, 0.1f));
        }

        /// <summary>The round tent of a family: twelve gores, a scalloped eave and a pennant.</summary>
        internal void RoundTent(Color a, Color b)
        {
            const float r = 2.05f, wall = 1.42f, peak = 3.05f, door = 0.36f;
            Vector3 Roof(float u, float v)
            {
                float angle = u * Tau, gore = Mathf.Abs(Mathf.Sin(angle * 6f));
                float y = Mathf.Lerp(peak, wall + 0.08f, v) - 0.26f * Mathf.Sin(Mathf.PI * v) - 0.07f * gore * Mathf.Sin(Mathf.PI * v * 0.8f);
                return V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (0.07f + (r + 0.10f) * v * (1f - 0.02f * gore)) + Y * y;
            }
            Panels(12, 4, 9, Roof, (u, v) => 0.16f * Mathf.Sin(Mathf.PI * v), a, b);
            Panels(12, 9, 3, (u, v) =>
            {
                float lobe = 0.12f + 0.14f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(u * Tau * 6f)));
                var p = Roof(u, 1f);
                return p + V(p.x, 0f, p.z) * (0.012f * v) - Y * (lobe * v);
            }, (u, v) => v * 0.4f, b, a);
            Panels(10, 3, 5, (u, v) =>
            {
                float angle = door + u * (Tau - 2f * door), fold = 0.030f * Mathf.Sin(u * 120f) * v;
                return V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (r - 0.02f + 0.08f * v + fold) + Y * Mathf.Lerp(wall, 0.02f, v);
            }, (u, v) => 0.10f * Mathf.Sin(Mathf.PI * v), Tint(a, 0.94f), Tint(a, 1.02f));
            for (int s = -1; s <= 1; s += 2)
            {
                Cloth(5, 9, (u, v) =>
                {
                    float angle = s * (door - u * 0.30f * (1f - 0.75f * Mathf.Exp(-Mathf.Pow((v - 0.6f) / 0.2f, 2f))));
                    return V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (r + 0.03f + 0.05f * Mathf.Sin(u * 11f)) + Y * Mathf.Lerp(wall + 0.02f, 0.04f, v);
                }, (u, v) => u > 0.8f ? Mustard : b, (u, v) => u * v * 0.3f);
                var jamb = V(Mathf.Sin(s * door), 0f, Mathf.Cos(s * door)) * r;
                Rod(jamb - Y * 0.08f, jamb + Y * (wall + 0.06f), 0.042f, Timber);
            }
            Rod(-Y * 0.05f, Y * (peak + 0.55f), 0.055f, Timber, 0.032f);
            Rod(Y * (peak + 0.02f), Y * (peak + 0.12f), 0.11f, Brass, 0.06f);
            Lump(Y * (peak + 0.58f), V(0.055f, 0.06f, 0.055f), Brass);
            Pennant(Y * (peak + 0.50f), X, 0.62f, 0.26f, Mustard);
            for (int i = 0; i < 10; i++)
            {
                float angle = door + 0.2f + i * (Tau - 2f * door - 0.4f) / 9f;
                var dir = V(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Line(dir * (r + 0.08f) + Y * wall, dir * (r + 0.95f) + Y * 0.05f, 0.015f, 0.008f, 4);
                Rod(dir * (r + 0.93f) - Y * 0.13f, dir * (r + 0.99f) + Y * 0.11f, 0.022f, Timber, 0.018f, 5);
                Hard(dir * r + Y * 0.75f, V(1.35f, 1.5f, 0.12f), false, angle * Mathf.Rad2Deg);
            }
            // Rug, bed and a chest inside, with a lantern on the mast.
            Fabric(14, 14, (u, v) => V((u - 0.5f) * 2.3f, 0.05f + 0.01f * Mathf.Sin(u * 20f) * Mathf.Sin(v * 17f), (v - 0.5f) * 2.0f), Finish(Russet, 0.6f));
            Put0(V(-1.05f, 0.16f, -0.95f), 80f, () => Bedroll(Vector3.zero, 0.5f, 0.16f, Peacock));
            Put0(V(1.0f, 0f, -1.0f), -44f, Chest);
            Put0(V(0f, 1.30f, 0.12f), 0f, LampBody);
        }

        private void Pennant(Vector3 pin, Vector3 along, float length, float width, Color dye) =>
            Cloth(8, 2, (u, v) => pin + along * (u * length) + Y * ((0.5f - v) * width * (1f - 0.75f * u)) + Vector3.Cross(along, Y) * (0.05f * Mathf.Sin(u * 7f) * u), (u, v) => dye, (u, v) => u * 1.1f);

        private void Chest()
        {
            const float long_ = 0.36f, deep = 0.20f, brim = 0.365f;
            // A dark hull fills it, so that no seam between the boards ever shows the floor behind.
            Plank(V(0.012f - long_, 0.20f, 0f), V(long_ - 0.012f, 0.20f, 0f), deep * 2f - 0.02f, 0.33f, Tint(Walnut, 0.55f), Y);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 2; k++) Plank(V(-long_, 0.105f + k * 0.17f, s * deep), V(long_, 0.105f + k * 0.17f, s * deep), 0.172f, 0.03f, Timber, Vector3.forward * s);
                Plank(V(s * long_, 0.19f, -deep), V(s * long_, 0.19f, deep), 0.345f, 0.03f, Timber, X * s);
                // Skids below, a rail along the brim, iron at the corners.
                Plank(V(-long_ - 0.02f, 0.03f, s * (deep - 0.01f)), V(long_ + 0.02f, 0.03f, s * (deep - 0.01f)), 0.06f, 0.06f, Walnut, Y);
                Plank(V(-long_ - 0.012f, brim - 0.018f, s * (deep + 0.010f)), V(long_ + 0.012f, brim - 0.018f, s * (deep + 0.010f)), 0.034f, 0.024f, Walnut, Vector3.forward * s);
                Plank(V(s * (long_ + 0.010f), brim - 0.018f, -deep), V(s * (long_ + 0.010f), brim - 0.018f, deep), 0.034f, 0.024f, Walnut, X * s);
                for (int q = -1; q <= 1; q += 2) Plank(V(q * (long_ - 0.03f), 0.065f, s * (deep + 0.016f)), V(q * (long_ - 0.03f), 0.325f, s * (deep + 0.016f)), 0.055f, 0.006f, Iron, Vector3.forward * s);
            }

            // The cover: staves edge to edge over the arch, each wide enough to meet its neighbours, and a board closing each end.
            const int staves = 7;
            const float half = long_ + 0.018f, high = 0.132f, wide = deep + 0.012f;
            Vector3 Arch(float a, float x, float grow = 0f) => V(x, brim + Mathf.Sin(a) * (high + grow), Mathf.Cos(a) * (wide + grow));
            for (int k = 0; k < staves; k++)
            {
                Vector3 p = Arch(Mathf.PI * k / staves, 0f), q = Arch(Mathf.PI * (k + 1) / staves, 0f), m = (p + q) * 0.5f;
                Plank(m - X * half, m + X * half, (q - p).magnitude + 0.012f, 0.028f, Timber, Vector3.Cross(X, p - q).normalized);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                int hub = Solid.Add(V(s * (half - 0.004f), brim, 0f), X * s, Tint(Timber, 0.9f), default, Vector2.zero);
                for (int k = 0; k <= 14; k++)
                {
                    var p = Arch(Mathf.PI * k / 14f, s * (half - 0.004f));
                    int v = Solid.Add(p, X * s, Tint(Timber, 0.9f), default, new Vector2(p.y, p.z));
                    if (k > 0) Solid.Tri(hub, v - 1, v, p - X * s);
                }
                Bend(t => Arch(t * Mathf.PI, s * 0.24f, 0.019f), X, 0.013f, Brass, 14);
                for (int q = -1; q <= 1; q += 2) Lump(V(s * 0.24f, brim + 0.012f, q * (wide + 0.022f)), V(0.020f, 0.020f, 0.012f), Brass, 0f, 0f, 8);
                Bend(t => V(s * (long_ + 0.020f + 0.045f * Mathf.Sin(t * Mathf.PI)), 0.265f - 0.030f * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(-0.07f, 0.07f, t)), Y, 0.010f, Iron, 10);
            }
            Plank(V(0f, 0.262f, deep + 0.020f), V(0f, 0.395f, deep + 0.024f), 0.09f, 0.012f, Brass, Vector3.forward);
            Rod(V(0f, 0.315f, deep + 0.024f), V(0f, 0.315f, deep + 0.034f), 0.020f, Iron, -1f, 10);
            Hard(Y * 0.24f, V(0.78f, 0.5f, 0.46f));
        }

        // ---------------------------------------------------------------- market

        /// <summary>A market stall with a striped awning, fruit on a sloping counter and baskets at its foot.</summary>
        internal void Stall(Color a, Color b, Color fruit, Color other)
        {
            const float w = 1.45f, d = 0.95f;
            Vector3 Awning(float u, float v) => V((2f * u - 1f) * (w + 0.18f), Mathf.Lerp(2.72f, 2.10f, v) - 0.10f * Mathf.Sin(Mathf.PI * v) - 0.035f * Mathf.Sin(Mathf.PI * u), Mathf.Lerp(-d - 0.1f, d + 0.55f, v));
            Panels(10, 3, 8, Awning, (u, v) => 0.18f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v), a, b);
            Panels(10, 10, 3, (u, v) =>
            {
                var p = Awning(u, 1f);
                return p + V(0f, -v * (0.10f + 0.13f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(u * 10f * Mathf.PI)))), 0.02f * v);
            }, (u, v) => v * 0.45f, b, a);
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * w, -0.1f, -d), V(s * w, 2.74f, -d), 0.048f, Timber, 0.040f);
                Rod(V(s * w, -0.1f, d + 0.1f), V(s * w, 2.26f, d + 0.1f), 0.048f, Timber, 0.040f);
                Rod(V(s * w, 2.68f, -d - 0.1f), V(s * w, 2.10f, d + 0.5f), 0.034f, Walnut);
                Rod(V(s * w, 1.75f, d + 0.1f), V(s * (w - 0.42f), 2.22f, d + 0.1f), 0.026f, Walnut);
                Hard(V(s * w, 1.2f, -d), V(0.12f, 2.6f, 0.12f), true);
                Hard(V(s * w, 1.1f, d + 0.1f), V(0.12f, 2.3f, 0.12f), true);
            }
            Rod(V(-w - 0.15f, 2.22f, d + 0.1f), V(w + 0.15f, 2.22f, d + 0.1f), 0.034f, Walnut);
            Rod(V(-w - 0.15f, 2.68f, -d), V(w + 0.15f, 2.68f, -d), 0.034f, Walnut);
            // Counter: a step at the back, crates tipped towards the customer.
            for (int i = 0; i < 4; i++) Plank(V(-w + 0.06f, 0.80f, -0.10f + i * 0.21f), V(w - 0.06f, 0.80f, -0.10f + i * 0.21f), 0.205f, 0.04f, Grey, Y);
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(s * (w - 0.25f), -0.05f, -0.10f), V(s * (w - 0.25f), 0.78f, 0.06f), 0.08f, 0.06f, Timber, X);
                Plank(V(s * (w - 0.25f), -0.05f, 0.58f), V(s * (w - 0.25f), 0.78f, 0.42f), 0.08f, 0.06f, Timber, X);
                Plank(V(s * (w - 0.25f), 0.32f, 0f), V(s * (w - 0.25f), 0.32f, 0.5f), 0.07f, 0.04f, Timber, X);
            }
            // The cloth falls from the board in folds: blue, with a sewn hem of gold cut in scallops.
            Vector3 Skirt(float u, float v)
            {
                float hang = v * (0.47f + 0.055f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f))) * Mathf.Clamp01(v * 1.4f - 0.4f));
                return V((2f * u - 1f) * (w - 0.03f), 0.822f - hang, 0.655f + 0.018f * Mathf.Min(1f, v * 9f) + (0.030f * Mathf.Sin(u * 57f) + 0.012f * Mathf.Sin(u * 131f + 1f)) * v);
            }
            foreach (var (from, to, dye, out_) in new[] { (0f, 0.76f, Navy, 0f), (0.755f, 0.80f, Cream, 0.004f), (0.79f, 1f, Mustard, 0.002f) })
                Cloth(90, from > 0f ? 2 : 6, (u, v) => Skirt(u, Mathf.Lerp(from, to, v)) + Vector3.forward * out_, (u, v) => dye, (u, v) => Mathf.Lerp(from, to, v) * 0.2f);
            for (int i = 0; i < 4; i++)
                Put0(V(-1.02f + i * 0.68f, 0.86f, 0.20f), Roll(-3f, 3f), () => Crate(i % 2 == 0 ? fruit : other, 0.60f, 0.46f, 0.22f), Quaternion.Euler(14f, 0f, 0f));
            Hard(V(0f, 0.45f, 0.22f), V(w * 2f - 0.1f, 0.9f, 0.9f));
            // Strings of pinhões and dried peels under the awning, a lantern at the corner.
            for (int i = 0; i < 7; i++)
            {
                float x = -1.05f + i * 0.35f;
                int beads = 4 + _rng.Next(4);
                Rod(V(x, 2.22f, d + 0.1f), V(x, 2.18f - beads * 0.062f, d + 0.1f), 0.005f, Rope, 0.005f, 3);
                for (int k = 0; k < beads; k++) Lump(V(x + Roll(-0.012f, 0.012f), 2.15f - k * 0.062f, d + 0.1f), V(0.034f, 0.036f, 0.034f), i % 3 == 1 ? Orange : i % 3 == 2 ? Nut : Tint(Russet, 1f), 0f, 0.06f, 6);
            }
            Put0(V(w - 0.02f, 1.56f, d + 0.24f), 0f, LampBody);
            Put0(V(-w - 0.35f, 0f, 0.75f), 0f, () => Basket(other));
            Put0(V(w + 0.40f, 0f, 0.55f), 40f, () => SackPile(2, Nut));
        }

        /// <summary>Little flags of a June feast, from one point to another.</summary>
        internal void Flags(Vector3 a, Vector3 b, float sag)
        {
            Line(a, b, sag, 0.008f, 16);
            var dyes = new[] { Brick, Mustard, Teal, Cream, Leafy, Rose };
            int count = Mathf.RoundToInt((b - a).magnitude / 0.34f);
            var along = V(b.x - a.x, 0f, b.z - a.z).normalized;
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                var p = Vector3.Lerp(a, b, t) - Y * (4f * sag * t * (1f - t));
                var dye = dyes[i % dyes.Length];
                // The swallow tail of the bandeirinha.
                Cloth(2, 3, (u, v) => p + along * ((u - 0.5f) * 0.20f) - Y * (v * (0.27f - 0.085f * (1f - Mathf.Abs(2f * u - 1f)))), (x, v) => dye, (u, v) => v * 0.5f);
            }
        }

        internal void Mast(float height, bool lamp = false)
        {
            Rod(-Y * 0.3f, Y * height, 0.060f, Timber, 0.042f);
            Lump(Y * (height + 0.03f), V(0.065f, 0.06f, 0.065f), Brass);
            Lash(Y * (height - 0.16f), Y, 0.055f, 4, 0.012f);
            Hard(Y * height * 0.5f, V(0.14f, height, 0.14f), true);
            if (lamp) { Rod(Y * (height - 0.55f), V(0f, height - 0.45f, 0.40f), 0.022f, Iron); Put0(V(0f, height - 0.95f, 0.38f), 0f, LampBody); }
        }

        // ---------------------------------------------------------------- roadside

        private void LampBody()
        {
            Vessel(Vector3.zero, 8, (0f, 0f, Iron), (0f, 0.125f, Brass), (0.038f, 0.125f, Iron), (0.052f, 0.104f, Glass), (0.16f, 0.118f, Glass), (0.265f, 0.104f, Brass),
                (0.277f, 0.15f, Copper), (0.303f, 0.147f, Iron), (0.367f, 0.062f, Brass), (0.39f, 0.047f, Brass), (0.39f, 0f, Brass));
            for (int i = 0; i < 4; i++)
            {
                var spoke = Radial(i * Tau / 4f);
                Bend(t => spoke * (0.11f + 0.014f * Mathf.Sin(t * Mathf.PI)) + Y * (0.03f + t * 0.25f), Vector3.Cross(Y, spoke), 0.009f, Iron, 5, 4);
            }
            Ring(Y * 0.45f, Vector3.forward, 0.06f, 0.010f, Iron, 10);
            Lamps.Add(Y * 0.15f);
        }

        /// <summary>A road lantern on a bent post.</summary>
        internal void LampPost()
        {
            Rod(-Y * 0.3f, Y * 2.15f, 0.070f, Walnut, 0.050f);
            Bend(t => V(0f, 2.10f + 0.34f * Mathf.Sin(t * 2.3f), 0.55f * t), X, 0.034f, Walnut, 8, 7);
            Rod(V(0f, 1.72f, 0.03f), V(0f, 2.36f, 0.34f), 0.024f, Timber);
            Lash(Y * 2.02f, Y, 0.066f, 4, 0.012f);
            Rod(V(0f, 2.36f, 0.53f), V(0f, 2.16f, 0.53f), 0.006f, Iron, 0.006f, 4);
            Put0(V(0f, 1.68f, 0.53f), 0f, LampBody);
            for (int i = 0; i < 5; i++) Lump(Radial(i * 1.26f + 0.3f) * 0.15f + Y * 0.03f, V(0.10f, 0.085f, 0.09f), Tint(Hearthstone, Roll(0.9f, 1.3f)), i * 50f, 0.1f);
            // A recado tied below the lamp: what its owner wants to remember.
            if (_rng.Next(2) == 0)
            {
                var dye = _rng.Next(2) == 0 ? Brick : Cream;
                Ring(Y * 1.42f, Y, 0.062f, 0.016f, dye, 8);
                Cloth(2, 6, (u, v) => V(0.06f + v * 0.05f, 1.42f - v * 0.48f, (u - 0.5f) * 0.075f + 0.03f * Mathf.Sin(v * 6f)), (u, v) => dye, (u, v) => v * 0.9f);
            }
            Hard(Y * 1.1f, V(0.16f, 2.3f, 0.16f), true);
        }

        /// <summary>A post with boards that point where the roads go (degrees, in the axes of the piece).</summary>
        internal void Signpost(params float[] headings)
        {
            Rod(-Y * 0.3f, Y * 2.25f, 0.066f, Timber, 0.052f);
            Lump(Y * 2.27f, V(0.07f, 0.05f, 0.07f), Walnut);
            for (int i = 0; i < headings.Length; i++)
            {
                var q = Quaternion.Euler(Roll(-3f, 3f), headings[i], 0f);
                float y = 2.0f - i * 0.30f;
                var face = q * X;
                var paint = i == 0 ? Finish(Peacock, 0f) : i == 1 ? Finish(Russet, 0f) : Split;
                Plank(Y * y + q * V(0.08f, 0f, -0.18f), Y * y + q * V(0.08f, 0f, 0.62f), 0.205f, 0.035f, paint, face);
                var tip = Y * y + q * V(0.08f, 0f, 0.62f);
                for (int s = -1; s <= 1; s += 2) Plank(tip + Y * (s * 0.055f) - q * Vector3.forward * 0.03f, tip + q * V(0f, 0f, 0.17f) + Y * (s * 0.012f), 0.10f, 0.034f, paint, face);
                for (int s = -1; s <= 1; s += 2) Lump(Y * (y + s * 0.05f) + q * V(0.10f, 0f, 0f), V(0.013f, 0.013f, 0.013f), Iron, 0f, 0f, 5);
            }
            for (int i = 0; i < 6; i++) Lump(Radial(i * 1.05f) * 0.17f + Y * 0.03f, V(0.11f, 0.09f, 0.10f), Tint(Hearthstone, Roll(0.9f, 1.3f)), i * 50f, 0.1f);
            Hard(Y * 1.1f, V(0.16f, 2.3f, 0.16f), true);
        }

        /// <summary>A rail fence through points already on the ground, now and then with a fallen rail.</summary>
        internal void Fence(IReadOnlyList<Vector3> feet)
        {
            for (int i = 0; i < feet.Count; i++)
            {
                var p = feet[i];
                float lean = Roll(-0.05f, 0.05f);
                Rod(p - Y * 0.3f, p + V(lean, Roll(1.02f, 1.14f), -lean), 0.062f, Tint(Grey, Roll(0.9f, 1.2f)), 0.05f, 7);
                if (i == 0) continue;
                var q = feet[i - 1];
                for (int k = 0; k < 2; k++)
                {
                    float y = 0.42f + k * 0.42f;
                    bool fallen = _rng.Next(13) == 0;
                    Rod(q + Y * (y + Roll(-0.03f, 0.03f)), fallen ? Vector3.Lerp(p, q, 0.12f) + Y * 0.05f : p + Y * (y + Roll(-0.03f, 0.03f)), 0.040f, Tint(Grey, Roll(0.85f, 1.25f)), 0.034f, 6);
                    if (!fallen) Lash(p + Y * y, Y, 0.066f, 2, 0.011f);
                }
                var mid = (p + q) * 0.5f;
                Blocks.Add(new Block { Centre = mid + Y * 0.5f, Size = V(0.12f, 1.05f, (p - q).magnitude), Turn = Quaternion.LookRotation(p - q), Thin = true });
            }
        }

        internal void Scarecrow()
        {
            Rod(-Y * 0.3f, Y * 1.75f, 0.045f, Timber);
            Rod(V(-0.82f, 1.38f, 0f), V(0.82f, 1.42f, 0f), 0.034f, Timber);
            // A patched shirt stuffed with straw.
            Cloth(14, 8, (u, v) =>
            {
                float a = u * Tau, r = Mathf.Lerp(0.20f, 0.33f, v) * (1f + 0.07f * Mathf.Sin(a * 5f) * v);
                return V(Mathf.Cos(a) * r * 1.15f, Mathf.Lerp(1.46f, 0.72f, v) + 0.03f * Mathf.Sin(a * 7f) * v, Mathf.Sin(a) * r * 0.72f);
            }, (u, v) => Mathf.FloorToInt(u * 14f) % 2 == 0 ? Brick : Cream, (u, v) => v * 0.25f);
            for (int s = -1; s <= 1; s += 2)
            {
                Cloth(8, 5, (u, v) =>
                {
                    float a = u * Tau, r = Mathf.Lerp(0.13f, 0.11f, v);
                    return V(s * Mathf.Lerp(0.14f, 0.66f, v), 1.39f + Mathf.Cos(a) * r - 0.04f * v, Mathf.Sin(a) * r);
                }, (u, v) => v > 0.8f ? Mustard : Brick, (u, v) => v * 0.2f);
                for (int i = 0; i < 10; i++)
                {
                    var p = V(s * 0.66f, 1.36f + Roll(-0.06f, 0.06f), Roll(-0.06f, 0.06f));
                    Rod(p, p + V(s * Roll(0.10f, 0.22f), Roll(-0.10f, 0.05f), Roll(-0.07f, 0.07f)), 0.007f, Straw, 0.002f, 3);
                }
            }
            for (int i = 0; i < 18; i++)
            {
                var d = Radial(i * Tau / 18f);
                Rod(V(d.x * 0.24f, 0.76f, d.z * 0.16f), V(d.x * 0.32f, Roll(0.46f, 0.60f), d.z * 0.24f), 0.008f, Tint(Straw, Roll(0.8f, 1.15f)), 0.002f, 3);
            }
            Lump(Y * 1.70f, V(0.165f, 0.195f, 0.16f), Sack, 0f, 0.02f, 10);
            Lash(Y * 1.52f, Y, 0.085f, 3, 0.012f);
            for (int s = -1; s <= 1; s += 2) Lump(V(s * 0.06f, 1.74f, 0.142f), V(0.022f, 0.026f, 0.014f), Char, 0f, 0f, 6);
            Bend(t => V(Mathf.Lerp(-0.065f, 0.065f, t), 1.645f - 0.022f * Mathf.Sin(t * Mathf.PI), 0.148f), Y, 0.006f, Char, 6, 3);
            Hat(Y * 1.83f);
            Hard(Y * 0.95f, V(0.4f, 1.9f, 0.3f), true);
        }

        private void Hat(Vector3 p)
        {
            Vessel(p, 16, (0.02f, 0.36f, Straw), (0.0f, 0.22f, Straw), (0.03f, 0.155f, Straw), (0.035f, 0.153f, Brick), (0.075f, 0.147f, Brick), (0.08f, 0.145f, Straw), (0.17f, 0.115f, Straw), (0.20f, 0f, Straw));
            Vessel(p - Y * 0.012f, 16, (0.02f, 0f, Tint(Straw, 0.6f)), (0.0f, 0.22f, Tint(Straw, 0.7f)), (0.02f, 0.36f, Tint(Straw, 0.8f)));
        }

        /// <summary>Boxes of stingless bees, each with its painted door.</summary>
        internal void Hives()
        {
            var paints = new[] { Finish(Mustard, 0f), Finish(Cream, 0f), Finish(Teal, 0f), Finish(Rose, 0f) };
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 0.78f;
                for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2) Rod(V(x + s * 0.18f, -0.1f, e * 0.16f), V(x + s * 0.16f, 0.46f, e * 0.14f), 0.026f, Timber);
                int floors = i % 2 == 0 ? 3 : 2;
                for (int k = 0; k < floors; k++)
                {
                    float y = 0.56f + k * 0.20f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Plank(V(x - 0.21f, y, s * 0.19f), V(x + 0.21f, y, s * 0.19f), 0.185f, 0.03f, paints[(i + k) % 4], Vector3.forward * s);
                        Plank(V(x + s * 0.21f, y, -0.18f), V(x + s * 0.21f, y, 0.18f), 0.185f, 0.03f, paints[(i + k) % 4], X * s);
                    }
                }
                float top = 0.56f + floors * 0.20f - 0.08f;
                for (int s = -1; s <= 1; s += 2) Plank(V(x - 0.29f, top + 0.05f, s * 0.13f), V(x + 0.29f, top + 0.05f, s * 0.13f), 0.30f, 0.03f, Grey, V(0f, 1f, s * 0.35f));
                Rod(V(x, 0.53f, 0.20f), V(x, 0.53f, 0.225f), 0.030f, Char);
                Ring(V(x, 0.53f, 0.212f), Vector3.forward, 0.038f, 0.012f, Straw, 10);
                Hard(V(x, 0.6f, 0f), V(0.5f, 1.25f, 0.45f));
            }
        }

        internal void Ladder(float height)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 0.24f, -0.05f, 0.55f), V(s * 0.16f, height, 0f), 0.030f, Timber, 0.024f);
                Rod(V(s * 0.20f, -0.05f, -0.65f), V(s * 0.05f, height - 0.05f, -0.02f), 0.026f, Timber);
            }
            int rungs = Mathf.RoundToInt(height / 0.30f);
            for (int i = 1; i < rungs; i++)
            {
                float t = (float)i / rungs, w = Mathf.Lerp(0.24f, 0.16f, t);
                Rod(V(-w, t * height, 0.55f * (1f - t)), V(w, t * height, 0.55f * (1f - t)), 0.018f, Split);
            }
            Hard(V(0f, height * 0.45f, 0.05f), V(0.5f, height * 0.9f, 0.7f), true);
        }

        /// <summary>Clothes drying between two posts.</summary>
        internal void Washing(float length)
        {
            float h = length * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * h, -0.3f, 0f), V(s * (h + 0.06f), 1.95f, 0f), 0.045f, Timber, 0.036f);
                Hard(V(s * h, 0.9f, 0f), V(0.12f, 1.9f, 0.12f), true);
            }
            Line(V(-h - 0.05f, 1.86f, 0f), V(h + 0.05f, 1.86f, 0f), 0.14f, 0.008f, 12);
            var dyes = new[] { Cream, Teal, Brick, Cream, Mustard, Navy, Rose };
            float x = -h + 0.30f;
            for (int i = 0; x < h - 0.45f; i++)
            {
                float w = Roll(0.42f, 0.78f), drop = Roll(0.55f, 0.98f), from = x;
                var dye = dyes[i % dyes.Length];
                var trim = dyes[(i + 3) % dyes.Length];
                float Cord(float at) { float t = (at + h) / length; return 1.86f - 0.56f * t * (1f - t); }
                Cloth(6, 7, (u, v) => V(from + u * w + 0.02f * Mathf.Sin(v * 5f + u * 3f), Cord(from + u * w) - v * drop, 0.028f * Mathf.Sin(u * 13f + i) * v), (u, v) => v > 0.84f ? trim : dye, (u, v) => v * 0.8f);
                for (int s = 0; s <= 1; s++) Rod(V(from + s * w * 0.94f + 0.015f, Cord(from + s * w) + 0.035f, 0f), V(from + s * w * 0.94f + 0.015f, Cord(from + s * w) - 0.05f, 0f), 0.012f, Split, 0.010f, 4);
                x += w + Roll(0.10f, 0.22f);
            }
        }

        /// <summary>The roof, winch and bucket over the stone mouth of a well (1.6 m across).</summary>
        internal void WellHead()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(s * 0.86f, -0.1f, 0f), V(s * 0.86f, 2.05f, 0f), 0.13f, 0.11f, Walnut, X);
                Rod(V(s * 0.86f, 1.45f, 0f), V(s * 0.86f, 1.98f, 0.52f), 0.03f, Timber);
                Rod(V(s * 0.86f, 1.45f, 0f), V(s * 0.86f, 1.98f, -0.52f), 0.03f, Timber);
                var normal = V(0f, 1f, s * 0.62f).normalized;
                for (int row = 0; row < 5; row++)
                for (int i = 0; i < 9; i++)
                {
                    // Split shingles, each course over the one below.
                    float t = row / 5f, x = -1.12f + i * 0.28f + (row % 2) * 0.07f - 0.03f;
                    var top = V(x, 2.56f - t * 0.52f, s * (0.02f + t * 0.84f)) + normal * (0.022f * (5 - row) * 0.35f);
                    var down = V(0f, -0.52f, s * 0.84f).normalized;
                    Plank(top, top + down * 0.265f, 0.265f, 0.022f, Tint(Finish(Russet, 0f), Roll(0.75f, 1.15f)), normal);
                }
            }
            Plank(V(-1.22f, 2.60f, 0f), V(1.22f, 2.60f, 0f), 0.15f, 0.06f, Walnut, Y);
            Rod(V(-0.98f, 1.28f, 0f), V(1.10f, 1.28f, 0f), 0.062f, Timber);
            Lash(Y * 1.28f, X, 0.072f, 9, 0.013f);
            Rod(V(1.10f, 1.28f, 0f), V(1.10f, 1.02f, 0.10f), 0.018f, Iron);
            Rod(V(1.08f, 1.02f, 0.10f), V(1.28f, 1.02f, 0.10f), 0.022f, Split);
            Rod(V(0.02f, 1.22f, 0.06f), V(0.02f, 0.98f, 0.06f), 0.011f, Rope, 0.011f, 5);
            Vessel(V(0.02f, 0.62f, 0.06f), 12, (0f, 0f, Walnut), (0f, 0.115f, Timber), (0.24f, 0.15f, Timber), (0.24f, 0.135f, Split), (0.05f, 0.11f, Walnut), (0.05f, 0f, Walnut));
            Ring(V(0.02f, 0.67f, 0.06f), Y, 0.125f, 0.010f, Iron, 12);
            Ring(V(0.02f, 0.81f, 0.06f), Y, 0.147f, 0.010f, Iron, 12);
            Bend(t => V(0.02f + Mathf.Cos(t * Mathf.PI) * 0.145f, 0.86f + Mathf.Sin(t * Mathf.PI) * 0.13f, 0.06f), Vector3.forward, 0.008f, Iron, 8, 4);
            foreach (var s in new[] { -0.86f, 0.86f }) Hard(V(s, 1f, 0f), V(0.15f, 2.1f, 0.15f), true);
        }

        /// <summary>Rows of a kitchen garden: turned earth, cabbages and staked beans.</summary>
        internal void Garden(int rows, float length)
        {
            var earth = new Color(0.30f, 0.19f, 0.11f, 0.3f);
            for (int r = 0; r < rows; r++)
            {
                float x = (r - (rows - 1) * 0.5f) * 0.95f;
                for (int i = 0; i < Mathf.RoundToInt(length / 0.42f); i++)
                    Lump(V(x + Roll(-0.03f, 0.03f), 0.02f, -length / 2 + 0.2f + i * 0.42f), V(0.30f, 0.13f, 0.30f), Tint(earth, Roll(0.85f, 1.2f)), i * 33f, 0.07f);
                for (int i = 0; i < Mathf.RoundToInt(length / 0.6f); i++)
                {
                    var p = V(x, 0.12f, -length / 2 + 0.35f + i * 0.6f);
                    if (r % 3 == 1)
                    {
                        Rod(p - Y * 0.1f, p + V(0.03f, 1.25f, 0f), 0.014f, Split, 0.010f, 5);
                        for (int k = 0; k < 11; k++)
                        {
                            var o = p + Radial(k * 2.1f) * 0.05f + Y * (0.12f + k * 0.10f);
                            Leaf(o, (Radial(k * 2.1f) + Y * 0.25f).normalized, 0.17f, 0.10f, new Color(0.30f, 0.50f, 0.16f, 0.3f));
                        }
                        continue;
                    }
                    var green = r % 3 == 0 ? new Color(0.42f, 0.60f, 0.32f, 0.3f) : new Color(0.27f, 0.47f, 0.17f, 0.3f);
                    for (int k = 0; k < 10; k++)
                        Leaf(p, (Radial(k * 2.4f) + Y * (0.35f + k * 0.13f)).normalized, 0.28f - k * 0.013f, 0.20f - k * 0.008f, Tint(green, 0.85f + k * 0.04f));
                    if (r % 3 == 0) Lump(p + Y * 0.10f, V(0.10f, 0.10f, 0.10f), Tint(green, 1.3f), 0f, 0.03f);
                }
            }
        }

        private void Leaf(Vector3 root, Vector3 dir, float length, float width, Color colour)
        {
            var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? X : Y).normalized;
            var up = Vector3.Cross(side, dir).normalized;
            if (up.y < 0f) up = -up;
            Vector3 mid = root + dir * length * 0.55f + up * length * 0.10f, tip = root + dir * length - Y * length * 0.12f;
            for (int s = -1; s <= 1; s += 2)
            for (int face = -1; face <= 1; face += 2)
            {
                var n = (up + side * (-s * 0.4f)).normalized * face;
                var c = Tint(colour, face > 0 ? (s > 0 ? 1.08f : 0.94f) : 0.7f);
                int a = Solid.Add(root, n, Tint(c, 0.7f), default), b = Solid.Add(mid + side * (s * width * 0.5f), n, c, default);
                Solid.Add(tip, n, Tint(c, 1.1f), default);
                int m = Solid.Add(mid - up * length * 0.05f, n, c, default);
                Solid.Tri(a, b, m, mid - n);
                Solid.Tri(b, b + 1, m, mid - n);
            }
        }

        // ---------------------------------------------------------------- water

        /// <summary>A dugout canoe, 4.4 m, its keel at the origin.</summary>
        internal void Canoe(Color trim)
        {
            Vector3 Hull(float u, float v, float skin)
            {
                float z = (2f * u - 1f) * 2.2f, taper = Mathf.Pow(1f - Mathf.Pow(Mathf.Abs(2f * u - 1f), 2.6f), 0.62f);
                float a = Mathf.PI * (v - 0.5f), sheer = 0.17f * Mathf.Pow(Mathf.Abs(2f * u - 1f), 3f);
                float half = (0.40f - skin) * taper;
                float y = Mathf.Lerp(0.44f + sheer, skin, Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.72f) * Mathf.Clamp01(taper * 1.6f));
                // A floor inside, above the water outside.
                return V(Mathf.Sin(a) * half, skin > 0f ? Mathf.Max(y, 0.17f) : y, z * (1f - skin * 0.1f));
            }
            for (int layer = 0; layer < 2; layer++)
            for (int j = 0; j <= 14; j++)
            for (int i = 0; i <= 22; i++)
            {
                float u = i / 22f, v = j / 14f, skin = layer * 0.05f;
                var p = Hull(u, v, skin);
                var du = Hull(Mathf.Min(1f, u + 0.01f), v, skin) - Hull(Mathf.Max(0f, u - 0.01f), v, skin);
                var dv = Hull(u, Mathf.Min(1f, v + 0.01f), skin) - Hull(u, Mathf.Max(0f, v - 0.01f), skin);
                var n = Vector3.Cross(dv, du).normalized;
                var away = p - V(0f, 0.36f, p.z * 0.92f);
                if (Vector3.Dot(n, away) < 0f) n = -n;
                if (layer == 1) n = -n;
                var c = layer == 1 ? Tint(Timber, 0.85f) : v < 0.12f || v > 0.88f ? trim : Grey;
                int k = Solid.Add(p, n, c, default, new Vector2(v * 1.2f, u * 4.4f));
                if (i > 0 && j > 0) Quad(Solid, k - 24, k - 1, k, k - 23);
            }
            for (int s = 0; s <= 1; s++) Bend(t => Hull(0.004f + t * 0.992f, s, 0.02f), Y, 0.030f, Walnut, 22, 5);
            foreach (var z in new[] { -0.95f, 0.15f, 1.1f }) Plank(V(-0.37f, 0.33f, z), V(0.37f, 0.33f, z), 0.22f, 0.035f, Split, Y);
            var blade = V(0.12f, 0.42f, -1.5f);
            Rod(blade, V(-0.10f, 0.50f, 0.55f), 0.018f, Split);
            Plank(blade, blade + V(0.05f, -0.02f, -0.48f), 0.16f, 0.022f, Split, Y);
            Hard(V(0f, 0.24f, 0f), V(0.78f, 0.44f, 4.2f));
        }

        /// <summary>A landing on posts: planks from the shore (z = 0) out over the water. deck: height of its floor.</summary>
        internal void Pier(float length, float deck, Func<float, float, float> bed)
        {
            int boards = Mathf.RoundToInt(length / 0.22f);
            for (int i = 0; i < boards; i++)
            {
                if (i > 6 && i < boards - 8 && _rng.Next(17) == 0) continue;
                float z = -1.2f + i * 0.22f;
                Plank(V(-0.78f + Roll(-0.05f, 0.05f), deck + Roll(-0.006f, 0.006f), z), V(0.78f + Roll(-0.05f, 0.05f), deck + Roll(-0.006f, 0.006f), z), 0.205f, 0.045f, Grey, Y);
            }
            for (int s = -1; s <= 1; s += 2) Plank(V(s * 0.60f, deck - 0.09f, -1.1f), V(s * 0.60f, deck - 0.09f, length - 1.3f), 0.12f, 0.13f, Walnut, Y);
            for (float z = 0.3f; z < length - 1.0f; z += 2.1f)
            for (int s = -1; s <= 1; s += 2)
            {
                bool tall = z > length - 3.4f || Mathf.RoundToInt(z / 2.1f) % 2 == 0;
                float top = deck + (tall ? 0.72f : 0.05f);
                Rod(V(s * 0.80f, bed(s * 0.8f, z) - 0.5f, z), V(s * 0.80f, top, z), 0.078f, Tint(Walnut, 1.2f), 0.066f);
                if (tall) { Lash(V(s * 0.80f, top - 0.14f, z), Y, 0.078f, 3, 0.014f); Lump(V(s * 0.80f, top, z), V(0.075f, 0.03f, 0.075f), Split); }
            }
            for (int s = -1; s <= 1; s += 2)
                for (float z = 0.3f; z + 4.2f < length - 1.0f; z += 4.2f) Line(V(s * 0.80f, deck + 0.58f, z), V(s * 0.80f, deck + 0.58f, z + 4.2f), 0.18f, 0.018f, 8);
            Put0(V(0.80f, deck + 0.72f, length - 1.7f), 0f, LampBody);
            Hard(V(0f, deck - 0.12f, length * 0.5f - 1.25f), V(1.66f, 0.28f, length));
            // A step from the sand.
            Plank(V(-0.7f, deck - 0.20f, -1.42f), V(0.7f, deck - 0.20f, -1.42f), 0.30f, 0.07f, Walnut, Y);
            Hard(V(0f, deck - 0.30f, -1.45f), V(1.5f, 0.22f, 0.4f));
        }

        /// <summary>Fish drying on a rack, with a net hung beside them.</summary>
        internal void FishRack()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 1.15f, -0.2f, 0.40f), V(s * 1.08f, 1.85f, -0.06f), 0.038f, Timber);
                Rod(V(s * 1.15f, -0.2f, -0.40f), V(s * 1.08f, 1.85f, 0.06f), 0.038f, Timber);
                Lash(V(s * 1.09f, 1.70f, 0f), X, 0.07f, 4, 0.012f);
            }
            foreach (var y in new[] { 1.72f, 1.18f }) Rod(V(-1.32f, y, 0f), V(1.32f, y, 0f), 0.030f, Timber);
            var scale = new Color(0.60f, 0.66f, 0.66f, 0.2f);
            for (int i = 0; i < 12; i++)
            {
                var p = V(-0.95f + (i % 6) * 0.21f, i < 6 ? 1.66f : 1.12f, 0f);
                float l = Roll(0.26f, 0.36f);
                Rod(p + Y * 0.05f, p - Y * 0.03f, 0.005f, Rope, 0.005f, 3);
                Lump(p - Y * (0.03f + l * 0.5f), V(0.022f, l * 0.5f, 0.058f), Tint(i % 3 == 0 ? Finish(Copper, 0.2f) : scale, Roll(0.85f, 1.15f)), Roll(-25f, 25f), 0.03f, 8);
                for (int s = -1; s <= 1; s += 2) Leaf(p - Y * (l + 0.01f), V(0f, -1f, s * 0.55f).normalized, 0.10f, 0.06f, Tint(scale, 0.8f));
            }
            for (int i = 0; i <= 6; i++) Line(V(0.35f + i * 0.12f, 1.70f, 0.02f), V(0.30f + i * 0.14f, 0.25f, 0.16f), 0.02f, 0.005f, 4);
            for (int j = 1; j <= 8; j++) Line(V(0.34f, 1.70f - j * 0.17f, 0.02f + j * 0.016f), V(1.12f, 1.70f - j * 0.17f, 0.02f + j * 0.016f), 0.05f, 0.005f, 6);
            for (int i = 0; i < 5; i++) Lump(V(0.34f + i * 0.19f, 0.27f, 0.17f), V(0.045f, 0.04f, 0.04f), Split, 0f, 0.02f, 6);
            Hard(V(0f, 0.9f, 0f), V(2.5f, 1.9f, 0.4f), true);
        }

        // ---------------------------------------------------------------- devotion and seats

        /// <summary>Bowls of fruit, flowers and candles left at the foot of a statue.</summary>
        internal void Offerings()
        {
            foreach (var (x, z, fruit) in new[] { (-0.42f, 0.10f, Orange), (0.34f, 0.18f, Pear) })
            {
                var p = V(x, 0f, z);
                Vessel(p, 12, (0f, 0f, Clay), (0f, 0.07f, Clay), (0.05f, 0.14f, Clay), (0.10f, 0.17f, Clay), (0.095f, 0.15f, Char), (0.05f, 0f, Char));
                for (int k = 0; k < 5; k++) Fruit(p + Radial(k * 2.4f) * (0.045f * Mathf.Sqrt(k)) + Y * 0.115f, 0.045f, fruit);
            }
            for (int i = 0; i < 9; i++)
            {
                var p = V(-0.75f + i * 0.185f, 0f, 0.36f + 0.10f * Mathf.Sin(i * 2.3f));
                float h = Roll(0.07f, 0.16f);
                Rod(p - Y * 0.02f, p + Y * h, 0.026f, Linen, 0.024f, 8);
                Rod(p + Y * h, p + Y * (h + 0.022f), 0.004f, Char, 0.003f, 3);
                Lump(p + Y * (h + 0.045f), V(0.011f, 0.030f, 0.011f), Glass, 0f, 0f, 5);
            }
            for (int i = 0; i < 16; i++)
            {
                var p = V(Roll(-0.8f, 0.8f), 0.02f, Roll(0f, 0.6f));
                var c = i % 3 == 0 ? Brick : i % 3 == 1 ? Mustard : Cream;
                for (int k = 0; k < 5; k++) Leaf(p, (Radial(k * Tau / 5f) + Y * 0.5f).normalized, 0.05f, 0.04f, Finish(c, 0.3f));
            }
            Lamps.Add(V(0f, 0.22f, 0.40f));
        }

        /// <summary>A pole dressed in strips of cloth: what the counted write down before they forget.</summary>
        internal void Ribbons(float height, int count)
        {
            Rod(-Y * 0.3f, Y * height, 0.055f, Timber, 0.036f);
            for (int s = -1; s <= 1; s += 2) Rod(V(0f, height - 0.35f, 0f), V(s * 0.55f, height - 0.12f, 0f), 0.026f, Timber, 0.016f);
            var dyes = new[] { Cream, Brick, Mustard, Cream, Teal, Rose };
            for (int i = 0; i < count; i++)
            {
                float t = Roll(-1f, 1f), drop = Roll(0.45f, 1.05f), w = Roll(0.045f, 0.075f), phase = Roll(0f, 6f);
                var p = V(t * 0.52f, height - 0.35f + Mathf.Abs(t) * 0.22f, Roll(-0.02f, 0.02f));
                var dye = dyes[i % dyes.Length];
                Lump(p, V(0.03f, 0.03f, 0.03f), dye, 0f, 0.05f, 6);
                Cloth(1, 7, (u, v) => p + V((u - 0.5f) * w, -v * drop, 0.05f * Mathf.Sin(v * 7f + phase) * v), (u, v) => dye, (u, v) => v * 1.2f);
            }
            Hard(Y * height * 0.5f, V(0.13f, height, 0.13f), true);
        }

        /// <summary>Grey from the weather outdoors; indoors, browned by years of wax and elbows.</summary>
        internal void Bench() => Bench(false);

        internal void Bench(bool indoors)
        {
            foreach (var z in new[] { -0.11f, 0.11f }) Plank(V(-0.85f, 0.45f, z), V(0.85f, 0.45f, z), 0.20f, 0.055f, indoors ? Tint(Timber, 1.12f) : Grey, Y);
            for (int s = -1; s <= 1; s += 2)
                for (int e = -1; e <= 1; e += 2) Rod(V(s * 0.68f, -0.08f, e * 0.19f), V(s * 0.60f, 0.43f, e * 0.10f), 0.034f, Timber, 0.03f);
            Hard(Y * 0.24f, V(1.7f, 0.5f, 0.42f));
        }

        /// <summary>The spyglass of a lookout, on three legs.</summary>
        internal void Spyglass()
        {
            for (int i = 0; i < 3; i++) Rod(Radial(i * Tau / 3f + 0.5f) * 0.45f - Y * 0.04f, Y * 1.22f + Radial(i * Tau / 3f + 0.5f) * 0.04f, 0.024f, Timber, 0.018f);
            Lump(Y * 1.25f, V(0.065f, 0.05f, 0.065f), Brass);
            var dir = V(0f, -0.10f, 1f).normalized;
            var p = Y * 1.36f;
            Rod(p - dir * 0.42f, p + dir * 0.02f, 0.034f, Brass, 0.040f, 12);
            Rod(p + dir * 0.02f, p + dir * 0.30f, 0.046f, Leather, 0.048f, 12);
            Rod(p + dir * 0.30f, p + dir * 0.46f, 0.052f, Brass, 0.066f, 12);
            Rod(p - dir * 0.47f, p - dir * 0.42f, 0.045f, Copper, 0.036f, 12);
            foreach (var t in new[] { 0.02f, 0.30f, 0.45f }) Ring(p + dir * t, dir, t > 0.4f ? 0.068f : 0.050f, 0.008f, Brass, 14);
            Hard(Y * 0.65f, V(0.5f, 1.4f, 0.5f), true);
        }
    }
}
