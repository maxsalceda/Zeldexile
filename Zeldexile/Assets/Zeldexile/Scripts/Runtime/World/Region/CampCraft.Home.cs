using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>What makes a house a home: cushions, curtains, pictures, cloths, flowers and the things people hang on walls.
    /// Pieces for the wall have it at z = 0 and look to +z.</summary>
    internal sealed partial class CampCraft
    {
        private static readonly Color Wicker = new Color(0.86f, 0.66f, 0.33f, 0.265f), Haystack = new Color(0.79f, 0.66f, 0.40f, 0.28f);

        // ---------------------------------------------------------------- cloth

        /// <summary>A stuffed cushion with corded seams, a little empty at the sides. Half sizes; the button pulls its middle in.</summary>
        private void Cushion(Vector3 c, float w, float d, float h, Color dye, Color cord, bool button = true, Quaternion? tilt = null)
        {
            var q = tilt ?? Quaternion.identity;
            float phase = Roll(0f, Tau);
            Vector3 Edge(float a, float b) => V(w * a * (1f - 0.075f * (1f - b * b)), 0f, d * b * (1f - 0.075f * (1f - a * a)));
            float High(float a, float b)
            {
                float full = Mathf.Pow(Mathf.Max(0f, (1f - Mathf.Pow(Mathf.Abs(a), 3.4f)) * (1f - Mathf.Pow(Mathf.Abs(b), 3.4f))), 0.55f);
                float pull = button ? 0.46f * Mathf.Exp(-(a * a + b * b) / 0.05f) : 0f;
                // Creases run from the seams to the button.
                float crease = 0.05f * Mathf.Sin(Mathf.Atan2(b, a) * 9f + phase) * Mathf.Clamp01(a * a + b * b);
                return h * full * (1f - pull + crease);
            }

            for (int s = 1; s >= -1; s -= 2)
                Fabric(14, 14, (u, v) =>
                {
                    float a = (2f * u - 1f) * s, b = 2f * v - 1f;
                    return c + q * (Edge(a, b) + Y * (s * High(a, b)));
                }, dye);
            Vector3 Seam(float t)
            {
                t = (t % 1f + 1f) % 1f * 4f;
                int side = Mathf.Min(3, (int)t);
                float f = (t - side) * 2f - 1f;
                return c + q * (side == 0 ? Edge(f, -1f) : side == 1 ? Edge(1f, f) : side == 2 ? Edge(-f, 1f) : Edge(-1f, -f));
            }

            Bend(Seam, q * Y, Mathf.Clamp(h * 0.14f, 0.0045f, 0.008f), cord, 44, 5);
            if (!button) return;
            Lump(c + q * (Y * (h * 0.56f)), V(0.013f, 0.006f, 0.013f), cord, 0f, 0f, 8);
        }

        /// <summary>A pair of curtains gathered beside a window, tied at the waist, under a gathered frill.
        /// Origin at the top of the opening, on the face of the wall; width and height of the opening.</summary>
        internal void Curtains(float width, float height, Color dye, bool shortOnes = false)
        {
            float half = width * 0.5f, top = 0.15f, reach = half + 0.36f, fall = shortOnes ? height + 0.16f : height + 0.30f;
            Rod(V(-reach - 0.05f, top, 0.10f), V(reach + 0.05f, top, 0.10f), 0.0135f, Walnut, -1f, 9);
            for (int s = -1; s <= 1; s += 2)
            {
                Lump(V(s * (reach + 0.07f), top, 0.10f), V(0.027f, 0.027f, 0.027f), Brass, 0f, 0f, 10);
                Rod(V(s * (reach - 0.02f), top, 0f), V(s * (reach - 0.02f), top, 0.10f), 0.009f, Iron, -1f, 6);
                float turn = Roll(0f, Tau);
                float Waist(float v) => 1f - 0.52f * Mathf.Exp(-Mathf.Pow((v - 0.60f) / 0.13f, 2f));
                Fabric(26, 14, (u, v) =>
                {
                    float gather = Waist(v), x = half + 0.012f + 0.33f * (u * gather + (1f - gather) * 0.82f);
                    float fold = Mathf.Sin(u * 33f + turn + 0.7f * Mathf.Sin(v * 3f)) * (0.030f * Mathf.Lerp(0.55f, 1f, v)) * Mathf.Lerp(0.55f, 1f, gather);
                    return V(s * x, top - 0.012f - v * fall + 0.012f * Mathf.Sin(u * 9f) * v, 0.095f + fold);
                }, dye, null, true);
                float waist = top - 0.012f - 0.60f * fall;
                // The sash that ties it back to a peg.
                Bend(t => V(s * (half + 0.205f + 0.095f * Mathf.Cos(t * Tau)), waist + 0.022f * Mathf.Cos(t * Tau), 0.095f + 0.043f * Mathf.Sin(t * Tau)), Y, 0.0115f, Tint(Mustard, 0.9f), 20, 6);
                Rod(V(s * (half + 0.30f), waist + 0.02f, 0f), V(s * (half + 0.30f), waist + 0.02f, 0.09f), 0.008f, Brass, 0.011f, 7);
            }

            // Rings over the rod, and the frill.
            for (int i = 0; i < 14; i++)
            {
                float x = Mathf.Lerp(-reach, reach, (i + 0.5f) / 14f);
                Ring(V(x, top, 0.10f), X, 0.021f, 0.0035f, Brass, 9);
            }

            Fabric(72, 4, (u, v) =>
            {
                float x = (2f * u - 1f) * (reach - 0.01f), scallop = 0.028f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f));
                return V(x, top - 0.006f - v * (0.135f + scallop), 0.122f + 0.012f * Mathf.Sin(u * 96f) * (0.4f + 0.6f * v));
            }, Tint(dye, 1.08f), null, true);
        }

        /// <summary>A long cloth down the middle of a table, embroidered, hanging at both ends. y = 0 is the table top.</summary>
        internal void Runner(float length, float width, Color dye)
        {
            float half = length * 0.5f;
            Fabric(40, 8, (u, v) =>
            {
                float x = (2f * u - 1f) * (half + 0.24f), over = Mathf.Max(0f, Mathf.Abs(x) - half - 0.012f);
                return V(Mathf.Sign(x) * (Mathf.Min(Mathf.Abs(x), half + 0.012f) + over * 0.08f), 0.0035f - over, (v - 0.5f) * width * 0.46f + 0.006f * Mathf.Sin(u * 21f) * (over > 0f ? 1f : 0.3f));
            }, new Color(dye.r, dye.g, dye.b, 0.60f), null, true);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 13; i++)
                {
                    float z = (i / 12f - 0.5f) * width * 0.45f;
                    Rod(V(s * (half + 0.030f), -0.222f, z), V(s * (half + 0.032f), -0.268f, z + Roll(-0.004f, 0.004f)), 0.0035f, Linen, 0.002f, 4);
                }
        }

        // ---------------------------------------------------------------- on the walls

        /// <summary>A painting in a carved frame, middle at y = 0: 0 the lake and its mountains, 1 an araucaria at dusk,
        /// 2 oranges and pears, 3 the bridge under the moon.</summary>
        internal void Picture(float width, float height, int subject)
        {
            float w = width * 0.5f, h = height * 0.5f;
            Color Paint(float u, float v)
            {
                float x = 1f - u, y = 1f - v;
                Color sky, c;
                float Hill(float at, float high, float rough, float seed) => at + high * Mathf.Sin(x * rough + seed) + high * 0.5f * Mathf.Sin(x * rough * 2.3f + seed * 2f);
                if (subject == 2)
                {
                    c = Color.Lerp(new Color(0.30f, 0.17f, 0.11f), new Color(0.47f, 0.29f, 0.17f), y);
                    if (y < 0.30f) c = Color.Lerp(new Color(0.62f, 0.44f, 0.26f), new Color(0.78f, 0.60f, 0.38f), y / 0.30f);
                    foreach (var (a, b, r, tone) in new[] { (0.30f, 0.37f, 0.15f, Orange), (0.52f, 0.36f, 0.14f, Orange), (0.71f, 0.40f, 0.14f, Pear), (0.42f, 0.55f, 0.13f, Pear) })
                    {
                        float d = new Vector2((x - a) * width / height, y - b).magnitude / r;
                        if (d < 1f) c = Color.Lerp(Tint(tone, 1.15f), Tint(tone, 0.55f), Mathf.Clamp01(d * d + (x - a) * 1.5f - (y - b) * 1.5f));
                    }
                    c.a = 0.1f;
                    return c;
                }

                sky = subject == 1 ? Color.Lerp(new Color(0.97f, 0.62f, 0.26f), new Color(0.38f, 0.30f, 0.50f), y) : subject == 3 ? Color.Lerp(new Color(0.24f, 0.36f, 0.52f), new Color(0.07f, 0.12f, 0.26f), y) : Color.Lerp(new Color(0.95f, 0.86f, 0.62f), new Color(0.36f, 0.62f, 0.78f), y);
                c = sky;
                float sun = new Vector2((x - 0.70f) * width / height, y - (subject == 1 ? 0.45f : 0.74f)).magnitude;
                if (sun < 0.095f) c = subject == 3 ? new Color(0.94f, 0.93f, 0.82f) : new Color(1f, 0.90f, 0.55f);
                if (y < Hill(0.56f, 0.07f, 7f, 1.3f)) c = Color.Lerp(sky, new Color(0.24f, 0.36f, 0.46f), 0.62f);
                if (y < Hill(0.42f, 0.05f, 9f, 4.1f)) c = Color.Lerp(sky, new Color(0.17f, 0.34f, 0.24f), 0.82f);
                if (subject == 1)
                {
                    if (y < 0.24f + 0.03f * Mathf.Sin(x * 8f)) c = new Color(0.17f, 0.20f, 0.11f);
                    // The candelabrum of the araucaria.
                    float dx = (x - 0.34f) * width / height, crown = 0.80f - 0.55f * dx * dx;
                    if (Mathf.Abs(dx) < 0.020f && y > 0.2f && y < 0.76f || Mathf.Abs(dx) < 0.31f && y > crown - 0.105f && y < crown + 0.02f * Mathf.Sin(dx * 60f)) c = new Color(0.10f, 0.15f, 0.10f);
                }
                else if (y < 0.30f)
                {
                    c = Color.Lerp(subject == 3 ? new Color(0.08f, 0.17f, 0.30f) : new Color(0.16f, 0.44f, 0.55f), sky, 0.25f + 0.22f * Mathf.Sin(y * 90f + x * 5f));
                    if (Mathf.Abs(x - 0.70f) < 0.03f + 0.03f * Mathf.Sin(y * 60f)) c = Color.Lerp(c, new Color(1f, 0.92f, 0.66f), 0.7f);
                }

                if (subject == 3)
                {
                    float arch = 0.30f + 0.17f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((x - 0.36f) / 0.22f, 2f)));
                    if (y > arch - 0.02f && y > 0.27f && y < 0.54f && x < 0.72f && (Mathf.Abs(x - 0.36f) > 0.22f || y > arch)) c = new Color(0.34f, 0.29f, 0.27f);
                }
                c.a = 0.1f;
                return c;
            }

            Cloth(40, 30, (u, v) => V((0.5f - u) * width, (0.5f - v) * height, 0.018f), Paint);
            var gilt = Tint(Timber, 1.12f);
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(-w - 0.045f, s * (h + 0.022f), 0.022f), V(w + 0.045f, s * (h + 0.022f), 0.022f), 0.052f, 0.038f, gilt, Vector3.forward);
                Plank(V(s * (w + 0.022f), -h, 0.022f), V(s * (w + 0.022f), h, 0.022f), 0.052f, 0.038f, gilt, Vector3.forward);
                Rod(V(-w, s * (h - 0.004f), 0.034f), V(w, s * (h - 0.004f), 0.034f), 0.006f, Brass, -1f, 6);
                Rod(V(s * (w - 0.004f), -h, 0.034f), V(s * (w - 0.004f), h, 0.034f), 0.006f, Brass, -1f, 6);
                Line(V(s * w * 0.7f, h + 0.045f, 0.012f), V(0f, h + 0.17f, 0.010f), 0f, 0.003f, 2);
            }
            Lump(V(0f, h + 0.17f, 0.012f), V(0.011f, 0.011f, 0.011f), Iron, 0f, 0f, 7);
        }

        /// <summary>Painted plates over a stove or a bar.</summary>
        internal void WallPlates(int count)
        {
            var glazes = new[] { Peacock, Russet, Mustard, Indigo };
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 0.33f, r = Roll(0.115f, 0.145f), y = (i % 2 == 0 ? 0f : 0.075f) + Roll(-0.01f, 0.01f);
                var glaze = Finish(glazes[_rng.Next(glazes.Length)], 0.3f);
                Put0(V(x, y, 0.012f), 0f, () => Vessel(Vector3.zero, 20, (0f, 0f, Clay), (0f, r * 0.55f, Clay), (0.022f, r, glaze), (0.026f, r * 0.97f, glaze), (0.014f, r * 0.74f, Finish(Linen, 0.3f)), (0.008f, r * 0.56f, Finish(Linen, 0.3f)),
                    (0.0085f, r * 0.40f, glaze), (0.0085f, r * 0.30f, Finish(Linen, 0.3f)), (0.0085f, 0f, glaze)), Quaternion.Euler(90f, 0f, 0f));
            }
        }

        /// <summary>A row of pegs by the door: a straw hat, a cloak and a bag.</summary>
        internal void Pegs(Color cloak)
        {
            Plank(V(-0.52f, 0f, 0.014f), V(0.52f, 0f, 0.014f), 0.13f, 0.026f, Walnut, Vector3.forward);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.42f + i * 0.21f;
                Rod(V(x, -0.01f, 0.02f), V(x, 0.022f, 0.105f), 0.0105f, Timber, 0.014f, 8);
                Lump(V(x, 0.024f, 0.108f), V(0.017f, 0.017f, 0.012f), Timber, 0f, 0f, 9);
            }

            // The cloak hangs from its hood in deep folds.
            Fabric(24, 14, (u, v) =>
            {
                float open = Mathf.Lerp(0.05f, 0.19f, Mathf.Pow(v, 0.6f)), a = (u - 0.5f) * 2f;
                return V(-0.21f + a * open, 0.005f - v * 0.98f + 0.05f * a * a * (1f - v), 0.075f + 0.030f * v + 0.030f * Mathf.Sin(u * 24f) * Mathf.Sqrt(v) + 0.03f * (1f - a * a) * v);
            }, Finish(cloak, 0.1f), null, true);
            Lump(V(-0.21f, -0.045f, 0.085f), V(0.075f, 0.095f, 0.045f), Finish(cloak, 0.1f), 0f, 0.05f, 12);
            // The hat.
            Put0(V(0.21f, -0.035f, 0.065f), 0f, () => Vessel(Vector3.zero, 22, (0f, 0f, Wicker), (0f, 0.165f, Wicker), (0.008f, 0.17f, Tint(Wicker, 0.85f)), (0.016f, 0.16f, Wicker), (0.020f, 0.092f, Wicker), (0.034f, 0.090f, Finish(Russet, 0.1f)), (0.052f, 0.087f, Finish(Russet, 0.1f)), (0.085f, 0.078f, Wicker), (0.105f, 0.055f, Wicker), (0.108f, 0f, Wicker)),
                Quaternion.Euler(74f, 0f, 0f));
            // The bag on its strap.
            for (int s = -1; s <= 1; s += 2) Line(V(0.42f, 0.015f, 0.075f), V(0.42f + s * 0.095f, -0.33f, 0.055f), 0f, 0.007f, 2);
            Cushion(V(0.42f, -0.43f, 0.060f), 0.115f, 0.115f, 0.050f, Leather, Tint(Leather, 0.7f), false, Quaternion.Euler(90f, 0f, 0f));
            Cushion(V(0.42f, -0.385f, 0.105f), 0.110f, 0.065f, 0.016f, Tint(Leather, 1.2f), Tint(Leather, 0.7f), false, Quaternion.Euler(82f, 0f, 0f));
            Lump(V(0.42f, -0.445f, 0.122f), V(0.014f, 0.014f, 0.009f), Brass, 0f, 0f, 9);
        }

        /// <summary>A little house of a clock, as they carve them in the hills of the south: roof, dial, door of the bird and
        /// a swinging pine cone for a weight.</summary>
        internal void Cuckoo()
        {
            Plank(V(0f, -0.17f, 0.065f), V(0f, 0.13f, 0.065f), 0.235f, 0.12f, Oaken, Vector3.forward);
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(0f, 0.245f, 0.075f), V(s * 0.195f, 0.095f, 0.075f), 0.215f, 0.020f, Walnut, V(s * 0.6f, 0.8f, 0f));
                for (int k = 0; k < 4; k++) Lump(V(s * (0.035f + k * 0.045f), 0.208f - k * 0.035f, 0.185f), V(0.016f, 0.021f, 0.010f), Tint(Timber, 1.1f), 0f, 0f, 8);
                Leaf(V(s * 0.05f, -0.175f, 0.128f), V(s * 0.9f, 0.5f, 0.15f).normalized, 0.13f, 0.055f, Finish(Leafy, 0.1f));
            }
            Plank(V(0f, 0.125f, 0.068f), V(0f, 0.19f, 0.068f), 0.10f, 0.10f, Oaken, Vector3.forward);
            Plank(V(0f, 0.070f, 0.128f), V(0f, 0.150f, 0.128f), 0.058f, 0.010f, Finish(Russet, 0f), Vector3.forward);
            Put0(V(0f, -0.035f, 0.126f), 0f, () => Vessel(Vector3.zero, 24, (0f, 0f, Walnut), (0f, 0.082f, Walnut), (0.012f, 0.080f, Walnut), (0.013f, 0.066f, Finish(Cream, 0.3f)), (0.013f, 0f, Finish(Cream, 0.3f))), Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < 12; i++)
            {
                float a = i * Tau / 12f;
                Rod(V(Mathf.Sin(a) * 0.053f, -0.035f + Mathf.Cos(a) * 0.053f, 0.1395f), V(Mathf.Sin(a) * 0.061f, -0.035f + Mathf.Cos(a) * 0.061f, 0.1395f), 0.0025f, Char, -1f, 4);
            }
            Rod(V(0f, -0.035f, 0.143f), V(0.028f, -0.012f, 0.143f), 0.0035f, Char, 0.002f, 4);
            Rod(V(0f, -0.035f, 0.145f), V(-0.014f, 0.018f, 0.145f), 0.003f, Char, 0.0015f, 4);
            Rod(V(0f, -0.17f, 0.06f), V(0.018f, -0.41f, 0.06f), 0.0035f, Brass, -1f, 5);
            Put0(V(0.019f, -0.43f, 0.055f), 0f, () => Vessel(Vector3.zero, 16, (0f, 0f, Brass), (0f, 0.028f, Brass), (0.007f, 0.030f, Brass), (0.012f, 0f, Brass)), Quaternion.Euler(90f, 0f, 0f));
            foreach (var (x, drop) in new[] { (-0.05f, 0.52f), (0.065f, 0.33f) })
            {
                Rod(V(x, -0.17f, 0.05f), V(x, -0.17f - drop, 0.05f), 0.0022f, Iron, -1f, 4);
                for (int k = 0; k < 7; k++) Lump(V(x, -0.18f - drop - k * 0.014f, 0.05f), V(0.010f + 0.012f * Mathf.Sin(k / 6f * 2.6f + 0.3f), 0.010f, 0.010f + 0.012f * Mathf.Sin(k / 6f * 2.6f + 0.3f)), Walnut, k * 30f, 0.10f, 8);
            }
        }

        /// <summary>The round target of the taverns, with three darts in it.</summary>
        internal void Target()
        {
            Put0(V(0f, 0f, 0.01f), 0f, () => Vessel(Vector3.zero, 28, (0f, 0f, Walnut), (0f, 0.255f, Walnut), (0.045f, 0.255f, Walnut), (0.050f, 0.235f, Walnut), (0.046f, 0.232f, Wicker), (0.0462f, 0.175f, Wicker), (0.0465f, 0.174f, Finish(Russet, 0.265f)), (0.0467f, 0.120f, Finish(Russet, 0.265f)),
                (0.047f, 0.119f, Wicker), (0.0472f, 0.066f, Wicker), (0.0475f, 0.065f, Finish(Peacock, 0.265f)), (0.048f, 0.026f, Finish(Peacock, 0.265f)), (0.0482f, 0.025f, Finish(Mustard, 0.265f)), (0.0485f, 0f, Finish(Mustard, 0.265f))), Quaternion.Euler(90f, 0f, 0f));
            foreach (var (x, y) in new[] { (0.05f, 0.09f), (-0.10f, -0.03f), (0.02f, -0.02f) })
            {
                var tail = V(x + Roll(-0.02f, 0.02f), y + 0.025f, 0.20f);
                Rod(V(x, y, 0.05f), tail, 0.0045f, Split, 0.006f, 6);
                for (int k = 0; k < 3; k++) Leaf(Vector3.Lerp(V(x, y, 0.05f), tail, 0.78f), (Quaternion.Euler(0f, 0f, k * 120f) * Y * 0.6f + Vector3.forward).normalized, 0.05f, 0.022f, Finish(Brick, 0.1f));
            }
        }

        // ---------------------------------------------------------------- on tables and floors

        /// <summary>A jug of field flowers; y = 0 is what it stands on.</summary>
        internal void Vase(Color glaze, int stems = 9)
        {
            Bouquets.Add(Y * 0.26f);
            var g = Finish(glaze, 0.3f);
            Vessel(Vector3.zero, 18, (0f, 0f, Clay), (0f, 0.045f, Clay), (0.012f, 0.050f, g), (0.065f, 0.074f, g), (0.120f, 0.058f, g), (0.155f, 0.036f, g), (0.185f, 0.040f, Clay), (0.196f, 0.047f, Clay), (0.193f, 0.036f, Clay), (0.15f, 0.028f, Char), (0.14f, 0f, Char));
            var dyes = new[] { Rose, Brick, Mustard, Cream };
            for (int i = 0; i < stems; i++)
            {
                var lean = Radial(i * 2.4f) * Mathf.Sqrt((i + 0.5f) / stems) * 0.125f;
                Vector3 root = Y * 0.16f + lean * 0.15f, head = Y * Roll(0.32f, 0.42f) + lean;
                Bend(t => Vector3.Lerp(root, head, t) + lean * (0.25f * Mathf.Sin(t * Mathf.PI)), X, 0.0028f, Finish(Leafy, 0.1f), 5, 4);
                for (int k = 0; k < 2; k++) Leaf(Vector3.Lerp(root, head, 0.45f + k * 0.2f), (Radial(k * 2.8f + i) + Y * 0.7f).normalized, 0.075f, 0.028f, Tint(Finish(Leafy, 0.1f), Roll(0.8f, 1.15f)));
                var dye = Finish(dyes[(i + _rng.Next(2)) % dyes.Length], 0.1f);
                for (int k = 0; k < 7; k++) Leaf(head, (Radial(k * Tau / 7f) + Y * 0.45f).normalized, 0.036f, 0.019f, Tint(dye, Roll(0.9f, 1.1f)));
                Lump(head + Y * 0.004f, V(0.010f, 0.008f, 0.010f), Finish(Mustard, 0.3f), 0f, 0f, 8);
            }
        }

        /// <summary>A washstand: basin, jug and a towel over its rail.</summary>
        internal void Washstand(Color towel)
        {
            foreach (var x in new[] { -0.26f, 0.26f }) foreach (var z in new[] { 0.05f, 0.36f }) Rod(V(x, 0f, z), V(x, 0.74f, z), 0.019f, Walnut, 0.017f, 9);
            Plank(V(-0.30f, 0.75f, 0.205f), V(0.30f, 0.75f, 0.205f), 0.40f, 0.032f, Timber, Y);
            Plank(V(-0.27f, 0.20f, 0.205f), V(0.27f, 0.20f, 0.205f), 0.32f, 0.024f, Timber, Y);
            Plank(V(-0.30f, 0.86f, 0.015f), V(0.30f, 0.86f, 0.015f), 0.20f, 0.024f, Timber, Vector3.forward);
            var white = Finish(Cream, 0.3f);
            Vessel(V(-0.06f, 0.766f, 0.21f), 24, (0f, 0f, white), (0f, 0.075f, white), (0.022f, 0.085f, white), (0.075f, 0.165f, white), (0.088f, 0.178f, Finish(Peacock, 0.3f)), (0.092f, 0.170f, Finish(Peacock, 0.3f)), (0.070f, 0.145f, white), (0.045f, 0.105f, Finish(Peacock, 0.2f)), (0.045f, 0f, Finish(Peacock, 0.2f)));
            Vessel(V(0.20f, 0.766f, 0.20f), 18, (0f, 0f, white), (0f, 0.045f, white), (0.06f, 0.072f, white), (0.13f, 0.060f, white), (0.19f, 0.036f, Finish(Peacock, 0.3f)), (0.235f, 0.046f, white), (0.23f, 0.036f, white), (0.15f, 0f, white));
            Bend(t => V(0.20f + 0.050f + 0.052f * Mathf.Sin(t * Mathf.PI), 0.766f + 0.075f + t * 0.14f, 0.20f), Vector3.forward, 0.008f, white, 9, 6);
            Rod(V(0.31f, 0.60f, 0.05f), V(0.31f, 0.60f, 0.37f), 0.009f, Brass, -1f, 7);
            Fabric(10, 14, (u, v) => { float a = (v - 0.45f) * 0.86f; return V(0.31f + 0.018f * Mathf.Sin(Mathf.Clamp(a * 40f, -1.57f, 1.57f)), 0.612f - Mathf.Max(0f, Mathf.Abs(a) - 0.02f), 0.21f + (u - 0.5f) * 0.22f + 0.006f * Mathf.Sin(v * 14f)); }, Finish(towel, 0.1f), null, true);
            Vessel(V(0f, 0.212f, 0.20f), 18, (0f, 0f, Wicker), (0f, 0.13f, Wicker), (0.12f, 0.15f, Wicker), (0.135f, 0.155f, Tint(Wicker, 0.8f)), (0.13f, 0.135f, Wicker), (0.09f, 0f, Finish(Linen, 0.1f)));
            Hard(V(0f, 0.4f, 0.2f), V(0.62f, 0.8f, 0.40f));
        }

        /// <summary>Balls of wool and two needles in a basket.</summary>
        internal void Wool()
        {
            Vessel(Vector3.zero, 22, (0f, 0f, Wicker), (0f, 0.12f, Wicker), (0.08f, 0.16f, Wicker), (0.15f, 0.165f, Tint(Wicker, 0.8f)), (0.15f, 0.148f, Tint(Wicker, 0.8f)), (0.06f, 0.13f, Tint(Wicker, 0.6f)), (0.06f, 0f, Tint(Wicker, 0.5f)));
            var dyes = new[] { Russet, Peacock, Mustard, Rose, Cream };
            for (int i = 0; i < 5; i++)
            {
                var p = Radial(i * 1.35f) * (i == 4 ? 0f : 0.082f) + Y * (i == 4 ? 0.19f : 0.135f);
                var dye = Finish(dyes[i], 0.1f);
                Lump(p, V(0.058f, 0.056f, 0.058f), dye, 0f, 0f, 14);
                for (int k = 0; k < 5; k++) Ring(p, V(Mathf.Sin(k * 1.9f), Mathf.Cos(k * 1.3f), Mathf.Sin(k * 2.7f + 1f)).normalized, 0.0565f, 0.0035f, Tint(dye, k % 2 == 0 ? 0.82f : 1.12f), 14);
            }
            foreach (var s in new[] { -1f, 1f }) Rod(V(s * 0.03f, 0.17f, 0.02f), V(s * 0.12f, 0.40f, 0.05f + s * 0.03f), 0.0035f, Split, 0.0045f, 5);
        }

        /// <summary>The spinning wheel of a sheep country.</summary>
        internal void SpinningWheel()
        {
            Plank(V(-0.42f, 0.42f, 0f), V(0.38f, 0.50f, 0f), 0.17f, 0.045f, Timber, Y);
            foreach (var (x, z) in new[] { (-0.36f, 0.16f), (-0.36f, -0.16f), (0.32f, 0f) }) Rod(V(x * 1.12f, 0f, z), V(x * 0.9f, x > 0f ? 0.48f : 0.42f, z * 0.35f), 0.020f, Walnut, 0.017f, 9);
            var hub = V(-0.18f, 0.82f, 0f);
            foreach (var z in new[] { -0.055f, 0.055f }) Rod(V(-0.18f, 0.43f, z), V(-0.18f, 0.86f, z), 0.017f, Walnut, 0.013f, 9);
            Ring(hub, Vector3.forward, 0.31f, 0.021f, Timber, 32);
            for (int i = 0; i < 10; i++) Rod(hub + Quaternion.Euler(0f, 0f, i * 36f) * Y * 0.03f, hub + Quaternion.Euler(0f, 0f, i * 36f) * Y * 0.30f, 0.008f, Split, 0.007f, 7);
            Rod(hub - Vector3.forward * 0.07f, hub + Vector3.forward * 0.07f, 0.024f, Walnut, 0.024f, 12);
            Rod(V(0.27f, 0.50f, 0f), V(0.29f, 0.76f, 0f), 0.015f, Walnut, 0.012f, 9);
            Rod(V(0.29f, 0.73f, -0.10f), V(0.29f, 0.73f, 0.10f), 0.010f, Split, 0.008f, 8);
            Lump(V(0.29f, 0.73f, 0f), V(0.034f, 0.034f, 0.050f), Finish(Cream, 0.1f), 0f, 0f, 12);
            Rod(V(0.32f, 0.50f, 0f), V(0.40f, 1.12f, 0f), 0.011f, Walnut, 0.008f, 8);
            Lump(V(0.40f, 1.08f, 0f), V(0.055f, 0.12f, 0.055f), Finish(Cream, 0.1f), 0f, 0.10f, 14);
            Line(V(-0.12f, 1.12f, 0f), V(0.29f, 0.765f, 0f), 0f, 0.0025f, 2);
            Line(V(-0.12f, 0.52f, 0f), V(0.29f, 0.70f, 0f), 0f, 0.0025f, 2);
            Hard(V(0f, 0.5f, 0f), V(0.9f, 1f, 0.4f));
        }

        // ---------------------------------------------------------------- old paving

        /// <summary>Flat stones trodden into the turf along a path, each of its own shape, thinning out at the sides.
        /// The ground is asked under every corner, so none floats and none drowns.</summary>
        internal void Flagstones(IReadOnlyList<Vector2> way, float half, Func<float, float, float> ground)
        {
            const float pitch = 0.66f;
            for (int leg = 1; leg < way.Count; leg++)
            {
                Vector2 a = way[leg - 1], b = way[leg], along = (b - a).normalized, across = new Vector2(along.y, -along.x);
                int rows = Mathf.RoundToInt((b - a).magnitude / pitch), columns = Mathf.CeilToInt(half / pitch);
                for (int r = 0; r < rows; r++)
                for (int k = -columns; k <= columns; k++)
                {
                    float side = (k + (r % 2) * 0.5f + Roll(-0.14f, 0.14f)) * pitch * 1.08f;
                    float edge = Mathf.Abs(side) / half;
                    if (edge > 1.05f || _rng.NextDouble() < 0.10f + 0.55f * edge * edge * edge) continue;
                    var c = Vector2.Lerp(a, b, (r + 0.5f + Roll(-0.16f, 0.16f)) / rows) + across * side;
                    Flagstone(c, Roll(0.27f, 0.385f) * (1f - 0.22f * edge), Roll(0.030f, 0.055f), ground);
                }
            }
        }

        private void Flagstone(Vector2 c, float reach, float proud, Func<float, float, float> ground)
        {
            // Broken from a bed of rock: five to seven uneven sides, worn round at the edge.
            int corners = 5 + _rng.Next(3);
            const int cut = 3;
            float turn = Roll(0f, Tau), squash = Roll(0.78f, 1f);
            var rim = new Vector2[corners * cut];
            var points = new Vector2[corners];
            for (int i = 0; i < corners; i++)
            {
                float angle = turn + (i + Roll(-0.24f, 0.24f)) * Tau / corners;
                points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * squash) * (reach * Roll(0.86f, 1.10f));
            }

            for (int i = 0; i < corners; i++)
            {
                // Each corner is rounded; the sides between them stay almost straight.
                Vector2 p = points[i], q = points[(i + 1) % corners], o = points[(i + corners - 1) % corners];
                rim[i * cut] = Vector2.Lerp(p, o, 0.20f);
                rim[i * cut + 1] = p * 0.955f;
                rim[i * cut + 2] = Vector2.Lerp(p, q, 0.20f);
            }

            var stone = Tint(Hearthstone, Roll(1.05f, 1.45f));
            stone.r *= Roll(0.97f, 1.07f);
            var lean = V(Roll(-0.05f, 0.05f), 1f, Roll(-0.05f, 0.05f)).normalized;
            Vector3 At(Vector2 p, float rise) => V(c.x + p.x, ground(c.x + p.x, c.y + p.y) + rise + lean.x * p.x + lean.z * p.y, c.y + p.y);
            int hub = Solid.Add(At(Vector2.zero, proud + 0.004f), lean, stone, default, c);
            var inside = At(Vector2.zero, -0.3f);
            var rings = new[] { (0.90f, proud, 0.10f, 1.02f), (0.975f, proud - 0.010f, 0.55f, 1.10f), (1.0f, proud - 0.032f, 1.6f, 0.80f), (1.01f, -0.10f, 5f, 0.45f) };
            int n = rim.Length, first = Solid.Vertices.Count;
            foreach (var (wide, rise, slope, light) in rings)
                for (int i = 0; i < n; i++)
                {
                    var away = rim[i].normalized;
                    Solid.Add(At(rim[i] * wide, rise), (lean + V(away.x, 0f, away.y) * slope).normalized, Tint(stone, light), default, c + rim[i]);
                }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Solid.Tri(hub, first + i, first + j, inside);
                for (int k = 0; k < rings.Length - 1; k++)
                {
                    int s = first + k * n, t = s + n;
                    Solid.Tri(s + i, t + i, t + j, inside);
                    Solid.Tri(s + i, t + j, s + j, inside);
                }
            }
        }

        // ---------------------------------------------------------------- the barn

        /// <summary>Loose straw trodden over the floor.</summary>
        internal void Litter(float length, float width, int stalks)
        {
            for (int i = 0; i < stalks; i++)
            {
                var p = V((float)(_rng.NextDouble() - _rng.NextDouble()) * length * 0.6f, 0.004f, (float)(_rng.NextDouble() - _rng.NextDouble()) * width * 0.6f);
                var d = Radial(Roll(0f, Tau)) * Roll(0.05f, 0.15f);
                Rod(p + Y * Roll(0f, 0.012f), p + d + Y * Roll(0f, 0.035f), 0.0035f, Tint(Straw, Roll(0.8f, 1.3f)), 0.002f, 3);
            }
        }

        /// <summary>Loose hay thrown in a heap: no outline of its own, only stalks over stalks thinning into the floor.</summary>
        internal void Mound(float reach, float height)
        {
            const int rings = 11, sides = 34;
            float a = Roll(0f, Tau), b = Roll(0f, Tau), c = Roll(0f, Tau);
            Vector3 At(float t, float angle)
            {
                float r = reach * t * (1f + 0.13f * Mathf.Sin(angle * 2f + a) + 0.09f * Mathf.Sin(angle * 5f + b) + 0.05f * Mathf.Sin(angle * 11f + c));
                float lump = 1f + 0.16f * Mathf.Sin(angle * 3f + a + t * 5f) * t + 0.10f * Mathf.Sin(angle * 7f - b + t * 9f) * t;
                float h = height * Mathf.Pow(Mathf.Clamp01(1f - t * t), 0.85f) * lump + height * 0.05f * Mathf.Sin(t * 26f + angle * 3f) * (1f - t);
                return Radial(angle) * r + Y * (h - 0.012f);
            }

            int first = Solid.Vertices.Count;
            for (int j = 0; j <= rings; j++)
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)j / rings, angle = i * Tau / sides;
                var p = At(t, angle);
                var n = j == 0 ? Y : Vector3.Cross(At(t, angle + 0.05f) - At(t, angle - 0.05f), At(Mathf.Min(1f, t + 0.03f), angle) - At(t - 0.03f, angle)).normalized;
                if (n.y < 0f) n = -n;
                int k = Solid.Add(p, n, Tint(Haystack, 0.72f + 0.30f * p.y / Mathf.Max(0.05f, height) + 0.08f * Mathf.Sin(angle * 9f + t * 14f)), default, new Vector2(p.x, p.z));
                if (i > 0 && j > 0) Quad(Solid, k - sides - 2, k - 1, k, k - sides - 1);
            }

            int stalks = Mathf.RoundToInt(reach * (70f + 90f * height));
            for (int i = 0; i < stalks; i++)
            {
                float t = Mathf.Sqrt(Roll(0.02f, 1.35f)), angle = Roll(0f, Tau);
                var p = t < 1f ? At(t, angle) : Radial(angle) * (reach * t) + Y * 0.004f;
                var d = (Radial(angle + Roll(-1.3f, 1.3f)) + Y * (t < 1f ? Roll(-0.5f, 0.45f) * height / reach : 0.02f)).normalized;
                Rod(p + Y * 0.012f, p + d * Roll(0.09f, 0.22f) + Y * 0.018f, 0.0042f, Tint(Straw, Roll(0.75f, 1.2f)), 0.002f, 3);
            }
            if (height > 0.5f) Hard(Y * height * 0.35f, V(reach * 1.25f, height * 0.7f, reach * 1.25f));
        }

        /// <summary>A pulley under a beam, with its rope and its iron hook.</summary>
        internal void Pulley(float drop)
        {
            Rod(V(0f, 0.30f, 0f), V(0f, 0.09f, 0f), 0.012f, Iron, -1f, 8);
            for (int s = -1; s <= 1; s += 2) Plank(V(s * 0.040f, 0.11f, 0f), V(s * 0.040f, -0.13f, 0f), 0.10f, 0.022f, Walnut, X);
            Ring(V(0f, -0.02f, 0f), X, 0.075f, 0.017f, Timber, 22);
            Rod(V(-0.055f, -0.02f, 0f), V(0.055f, -0.02f, 0f), 0.013f, Iron, -1f, 10);
            Bend(t => V(0f, -0.02f + Mathf.Sin(t * Mathf.PI) * 0.093f, Mathf.Cos(t * Mathf.PI) * 0.093f), X, 0.011f, Rope, 14, 7);
            Rod(V(0f, -0.02f, 0.093f), V(0f, -drop, 0.093f), 0.011f, Rope, -1f, 7);
            Bend(t => V(0.05f * Mathf.Sin(t * 5f), Mathf.Lerp(-0.02f, -drop - 0.25f, t), -0.093f - 0.05f * Mathf.Sin(t * 2.6f)), X, 0.011f, Rope, 18, 7);
            Bend(t => V(0f, -drop - 0.03f - 0.10f * Mathf.Min(1f, t * 2.4f) - 0.045f * Mathf.Sin(Mathf.Clamp01(t * 1.7f - 0.7f) * Mathf.PI), 0.093f + 0.045f * (1f - Mathf.Cos(Mathf.Clamp01(t * 1.7f - 0.7f) * Mathf.PI))), X, 0.012f, Iron, 18, 7);
            Ring(V(0f, -drop, 0.093f), X, 0.026f, 0.008f, Iron, 12);
        }

        /// <summary>A hay fork stuck in a bale.</summary>
        internal void Pitchfork()
        {
            var foot = V(0f, 0.62f, 0f);
            var up = V(0.30f, 1f, 0.16f).normalized;
            Rod(foot, foot + up * 1.35f, 0.015f, Split, 0.017f, 9);
            for (int i = -1; i <= 1; i++) Bend(t => foot + up * (0.02f - 0.30f * t) + X * (i * 0.075f * Mathf.Sin(Mathf.Min(1f, t * 2.2f) * Mathf.PI * 0.5f)) + V(0f, 0f, 0.05f * t * (1f - t)), Vector3.forward, 0.006f, Iron, 10, 5);
        }

        /// <summary>A spare wheel leaning on a wall, coils of rope and a horse collar on pegs. The wall is at z = 0.</summary>
        internal void Tack()
        {
            Wheel(V(-0.75f, 0.50f, 0.20f), V(0f, -0.26f, 1f).normalized, 0.52f);
            Plank(V(-0.10f, 1.60f, 0.02f), V(1.30f, 1.60f, 0.02f), 0.13f, 0.035f, Walnut, Vector3.forward);
            foreach (var x in new[] { 0.10f, 0.60f, 1.10f }) Rod(V(x, 1.60f, 0.02f), V(x, 1.64f, 0.17f), 0.014f, Timber, 0.017f, 8);
            for (int k = 0; k < 5; k++) Ring(V(0.10f, 1.44f - k * 0.008f, 0.075f + k * 0.017f), Quaternion.Euler(0f, 0f, Roll(-5f, 5f)) * Vector3.forward, 0.165f + Roll(-0.008f, 0.008f), 0.0115f, Tint(Rope, Roll(0.85f, 1.1f)), 26);
            Bend(t => V(0.60f + Mathf.Cos(t * Tau) * 0.155f, 1.36f + Mathf.Sin(t * Tau) * 0.265f, 0.10f), Vector3.forward, 0.045f, Leather, 30, 10);
            Bend(t => V(0.60f + Mathf.Cos(t * Tau) * 0.195f, 1.36f + Mathf.Sin(t * Tau) * 0.305f, 0.12f), Vector3.forward, 0.014f, Walnut, 30, 8);
            Bend(t => V(1.10f + Mathf.Sin(t * Tau) * 0.09f, 1.62f - 0.52f * Mathf.Sin(t * Mathf.PI), 0.10f + 0.02f * Mathf.Sin(t * 9f)), Vector3.forward, 0.009f, Leather, 24, 6);
            Ring(V(1.10f, 1.08f, 0.11f), Vector3.forward, 0.030f, 0.006f, Brass, 14);
            Hard(V(-0.75f, 0.5f, 0.2f), V(1f, 1f, 0.35f));
        }
    }
}
