using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The wagon of the merchant dancer: red, black and gold, its side open over what she sells. The open side looks
    /// to the front (z) and the shafts to the right (x).</summary>
    internal sealed partial class CampCraft
    {
        private static readonly Color RedPaint = new Color(0.56f, 0.075f, 0.07f, 0f), BlackPaint = new Color(0.10f, 0.075f, 0.08f, 0f);
        private static readonly Color Velvet = new Color(0.12f, 0.055f, 0.085f, 0.1f), Silk = new Color(0.70f, 0.08f, 0.10f, 0.1f);

        /// <summary>A flat curl of gold leaf. right, up: the plane it lies on.</summary>
        private void Scroll(Vector3 c, float size, Vector3 right, Vector3 up, float cord = 0.010f)
        {
            Bend(t =>
            {
                float a = t * 7.6f, r = size * (1f - 0.86f * t);
                return c + right * (Mathf.Cos(a) * r - size * 0.35f) + up * (Mathf.Sin(a) * r);
            }, Vector3.Cross(right, up), cord, Gold, 30, 5);
        }

        internal void TreasureWagon()
        {
            const float l = 1.62f, d = 0.82f, floor = 0.86f, sill = 1.20f, head = 2.24f, eave = 2.42f, rise = 0.46f;
            float Arch(float z) => eave + rise * Mathf.Cos(Mathf.Clamp(z / (d + 0.20f), -1f, 1f) * Mathf.PI * 0.5f);

            // Under it all: axles, springs and four painted wheels.
            for (int i = 0; i < 8; i++) Plank(V(-l, floor, -d + 0.10f + i * 0.206f), V(l, floor, -d + 0.10f + i * 0.206f), 0.20f, 0.05f, Tint(Timber, 0.9f), Y);
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(-l - 0.05f, floor - 0.09f, s * 0.52f), V(l + 0.05f, floor - 0.09f, s * 0.52f), 0.10f, 0.13f, Walnut, Y);
                float x = s * 1.02f;
                Rod(V(x, 0.54f, -d - 0.10f), V(x, 0.54f, d + 0.10f), 0.045f, Walnut, 0.045f, 9);
                for (int e = -1; e <= 1; e += 2)
                {
                    Wheel(V(x, 0.54f, e * (d + 0.07f)), Vector3.forward * e, 0.54f);
                    Ring(V(x, 0.54f, e * (d + 0.115f)), Vector3.forward, 0.33f, 0.011f, Gold, 30);
                    for (int k = 0; k < 12; k++) Lump(V(x + Mathf.Cos(k * Tau / 12f) * 0.33f, 0.54f + Mathf.Sin(k * Tau / 12f) * 0.33f, e * (d + 0.115f)), V(0.024f, 0.024f, 0.014f), RedPaint, 0f, 0f, 7);
                    Bend(t => V(x - 0.30f + 0.60f * t, floor - 0.13f - 0.13f * Mathf.Sin(t * Mathf.PI), e * 0.60f), Vector3.forward, 0.016f, Iron, 8, 5);
                }
                Hard(V(x, 0.54f, 0f), V(0.95f, 1.08f, 2f * d + 0.36f));
            }

            // The body: red boards framed in black, gold on every edge.
            void Side(float x0, float x1, float y0, float y1, float z, float face)
            {
                int count = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.135f));
                float step = (x1 - x0) / count;
                for (int i = 0; i < count; i++) Plank(V(x0 + (i + 0.5f) * step, y0, z), V(x0 + (i + 0.5f) * step, y1, z), step - 0.004f, 0.034f, Tint(RedPaint, i % 2 == 0 ? 1f : 1.12f), Vector3.forward * face);
            }
            void Rail(Vector3 a, Vector3 b, Vector3 face, float wide = 0.075f)
            {
                Plank(a, b, wide, 0.050f, BlackPaint, face);
                Plank(a + face * 0.026f, b + face * 0.026f, wide * 0.22f, 0.010f, Gold, face);
            }
            Side(-l, l, floor, eave, -d, -1f);
            Side(-l, l, floor, sill, d, 1f);
            Side(-l, -1.22f, sill, eave, d, 1f);
            Side(1.22f, l, sill, eave, d, 1f);
            Side(-1.22f, 1.22f, head, eave, d, 1f);
            for (int e = -1; e <= 1; e += 2)
            {
                var face = X * e;
                for (int i = 0; i < 12; i++)
                {
                    float z = -d + (i + 0.5f) * 2f * d / 12f;
                    Plank(V(e * l, floor, z), V(e * l, Arch(z) - 0.03f, z), 2f * d / 12f - 0.004f, 0.034f, Tint(RedPaint, i % 2 == 0 ? 1f : 1.12f), face);
                }
                foreach (var z in new[] { -d, d }) Rail(V(e * (l + 0.012f), floor - 0.02f, z * 0.985f), V(e * (l + 0.012f), eave, z * 0.985f), face);
                Rail(V(e * (l + 0.014f), floor + 0.03f, -d), V(e * (l + 0.014f), floor + 0.03f, d), face);
                // A round window of coloured glass at the front; the door is at the back.
                if (e > 0)
                {
                    Ring(V(l + 0.03f, 1.86f, 0f), X, 0.25f, 0.030f, Gold, 30);
                    Put0(V(l + 0.018f, 1.86f, 0f), 0f, () => Vessel(Vector3.zero, 24, (0f, 0.24f, Honey), (0.006f, 0f, Tint(Honey, 1.2f))), Quaternion.Euler(0f, 0f, -90f));
                    for (int k = 0; k < 3; k++) Rod(V(l + 0.030f, 1.86f, 0f) + V(0f, Mathf.Cos(k * 1.047f), Mathf.Sin(k * 1.047f)) * 0.25f, V(l + 0.030f, 1.86f, 0f) - V(0f, Mathf.Cos(k * 1.047f), Mathf.Sin(k * 1.047f)) * 0.25f, 0.012f, Gold, 0.012f, 6);
                    for (int s = -1; s <= 1; s += 2) Scroll(V(l + 0.030f, 1.26f, s * 0.36f), 0.19f, Vector3.forward * -s, Y);
                }
                else
                {
                    Plank(V(-l - 0.026f, floor + 0.06f, 0f), V(-l - 0.026f, 2.36f, 0f), 0.70f, 0.030f, BlackPaint, face);
                    Rail(V(-l - 0.040f, floor + 0.06f, -0.36f), V(-l - 0.040f, 2.38f, -0.36f), face, 0.06f);
                    Rail(V(-l - 0.040f, floor + 0.06f, 0.36f), V(-l - 0.040f, 2.38f, 0.36f), face, 0.06f);
                    Rail(V(-l - 0.040f, 2.38f, -0.39f), V(-l - 0.040f, 2.38f, 0.39f), face, 0.06f);
                    Moon(V(-l - 0.050f, 1.86f, 0f), 0.15f, Vector3.forward, Y, Gold);
                    Lump(V(-l - 0.065f, 1.52f, -0.27f), V(0.025f, 0.025f, 0.025f), Gold, 0f, 0f, 8);
                    // Three steps down to the grass.
                    for (int k = 0; k < 3; k++)
                    {
                        Plank(V(-l - 0.24f - k * 0.24f, floor - 0.20f - k * 0.235f, -0.34f), V(-l - 0.24f - k * 0.24f, floor - 0.20f - k * 0.235f, 0.34f), 0.24f, 0.045f, k % 2 == 0 ? RedPaint : BlackPaint, Y);
                        Hard(V(-l - 0.24f - k * 0.24f, (floor - 0.18f - k * 0.235f) * 0.5f, 0f), V(0.26f, floor - 0.18f - k * 0.235f, 0.72f));
                    }
                    for (int s = -1; s <= 1; s += 2) Plank(V(-l - 0.10f, floor - 0.12f, s * 0.35f), V(-l - 0.88f, 0.02f, s * 0.35f), 0.13f, 0.035f, Walnut, Vector3.forward * s);
                }
            }
            foreach (var z in new[] { -d, d })
            {
                var face = Vector3.forward * Mathf.Sign(z);
                Rail(V(-l, floor + 0.02f, z) + face * 0.018f, V(l, floor + 0.02f, z) + face * 0.018f, face);
                Rail(V(-l, eave - 0.03f, z) + face * 0.018f, V(l, eave - 0.03f, z) + face * 0.018f, face);
            }
            Rail(V(-1.24f, sill, d + 0.018f), V(-1.24f, eave - 0.05f, d + 0.018f), Vector3.forward);
            Rail(V(1.24f, sill, d + 0.018f), V(1.24f, eave - 0.05f, d + 0.018f), Vector3.forward);
            Rail(V(-1.24f, head, d + 0.018f), V(1.24f, head, d + 0.018f), Vector3.forward);
            for (int s = -1; s <= 1; s += 2)
            {
                Scroll(V(s * 1.43f, 1.62f, d + 0.026f), 0.125f, X * s, Y, 0.008f);
                Scroll(V(s * 1.43f, 1.98f, d + 0.026f), 0.125f, X * s, -Y, 0.008f);
                for (int k = 0; k < 3; k++)
                {
                    Scroll(V(s * (0.36f + k * 0.44f), 1.035f, d + 0.026f), 0.10f, X * s, k % 2 == 0 ? Y : -Y, 0.008f);
                    Scroll(V(s * (0.36f + k * 0.44f), 1.52f, -d - 0.026f), 0.19f, X * s, k % 2 == 0 ? Y : -Y);
                }
            }
            Put0(V(0f, 1.035f, d + 0.022f), 0f, () => Gem(0.055f, new Color(0.90f, 0.10f, 0.14f, 0.2f)), Quaternion.Euler(90f, 0f, 0f));
            Ring(V(0f, 1.035f, d + 0.026f), Vector3.forward, 0.080f, 0.010f, Gold, 18);

            // The bowed roof of tarred cloth, striped, with a golden ridge and a fringe of coins.
            Panels(9, 3, 16, (u, v) =>
            {
                float z = (2f * v - 1f) * (d + 0.20f);
                return V((2f * u - 1f) * (l + 0.20f), Arch(z) + 0.012f, z);
            }, null, Finish(RedPaint, 0.1f), Finish(BlackPaint, 0.1f));
            for (int e = -1; e <= 1; e += 2)
            {
                Bend(t => { float z = (2f * t - 1f) * (d + 0.20f); return V(e * (l + 0.20f), Arch(z) + 0.004f, z); }, X, 0.030f, BlackPaint, 18, 8);
                Bend(t => { float z = (2f * t - 1f) * (d + 0.20f); return V(e * (l + 0.225f), Arch(z) + 0.004f, z); }, X, 0.012f, Gold, 18, 6);
                Rod(V(-l - 0.22f, eave + 0.01f, e * (d + 0.20f)), V(l + 0.22f, eave + 0.01f, e * (d + 0.20f)), 0.026f, BlackPaint, 0.026f, 8);
                Lump(V(e * (l + 0.20f), eave + rise + 0.06f, 0f), V(0.055f, 0.075f, 0.055f), Gold, 0f, 0f, 10);
                for (int k = 0; k < 15; k++)
                {
                    if (e > 0 && k > 1 && k < 13) continue;
                    var pin = V((k / 14f * 2f - 1f) * (l + 0.12f), eave - 0.018f, e * (d + 0.20f));
                    Rod(pin, pin - Y * 0.045f, 0.003f, Gold, 0.003f, 4);
                    Put0(pin - Y * 0.075f, 0f, () => Vessel(Vector3.zero, 12, (0f, 0f, Gold), (0f, 0.028f, Gold), (0.005f, 0.028f, Gold), (0.005f, 0f, Gold)), Quaternion.Euler(90f, 0f, 0f));
                }
            }
            Rod(V(-l - 0.2f, eave + rise + 0.018f, 0f), V(l + 0.2f, eave + rise + 0.018f, 0f), 0.020f, Gold, 0.020f, 8);
            // The little stove pipe of her kitchen.
            Rod(V(1.10f, eave + 0.28f, -0.34f), V(1.10f, 3.34f, -0.34f), 0.060f, Iron, 0.058f, 12);
            Vessel(V(1.10f, 3.38f, -0.34f), 12, (0f, 0.115f, Iron), (0.01f, 0.112f, Iron), (0.075f, 0.02f, Iron), (0.08f, 0f, Iron));

            // The side lifts into an awning on two poles, with a scalloped hem.
            Vector3 Awning(float u, float v) => V((2f * u - 1f) * 1.30f, Mathf.Lerp(head + 0.10f, 2.36f, v) - 0.06f * Mathf.Sin(Mathf.PI * v) - 0.022f * Mathf.Sin(u * Mathf.PI) * v, Mathf.Lerp(d + 0.05f, d + 1.16f, v));
            Panels(10, 3, 6, Awning, (u, v) => 0.10f * v * (1f - v), Scarlet, Raven);
            Panels(10, 7, 3, (u, v) => Awning(u, 1f) - Y * (v * (0.07f + 0.13f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(u * 10f * Mathf.PI))))) + Vector3.forward * (0.010f * v), (u, v) => 0.25f * v, Raven, Scarlet);
            Cloth(80, 1, (u, v) => Awning(u, 1f) - Y * ((0.82f + 0.20f * v) * (0.07f + 0.13f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(u * 10f * Mathf.PI))))) + Vector3.forward * 0.022f, (u, v) => Gilt, (u, v) => 0.22f);
            for (int k = 0; k <= 10; k++)
            {
                var pin = Awning(k / 10f, 1f) - Y * 0.07f;
                Rod(pin, pin - Y * 0.055f, 0.003f, Gold, 0.003f, 4);
                Lump(pin - Y * 0.078f, V(0.018f, 0.026f, 0.018f), Gold, 0f, 0f, 7);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 1.27f, sill + 0.02f, d + 0.06f), V(s * 1.27f, 2.33f, d + 1.13f), 0.020f, BlackPaint, 0.018f, 8);
                Lump(V(s * 1.27f, 2.38f, d + 1.15f), V(0.030f, 0.036f, 0.030f), Gold, 0f, 0f, 8);
                Put0(V(s * 1.36f, 1.80f, d + 0.98f), 0f, LampBody);
                Rod(V(s * 1.24f, 2.31f, d + 1.04f), V(s * 1.38f, 2.31f, d + 0.97f), 0.010f, Iron, 0.008f, 6);
                Rod(V(s * 1.36f, 2.31f, d + 0.98f), V(s * 1.36f, 2.22f, d + 0.98f), 0.006f, Iron, 0.006f, 5);
            }

            Fine(() => WagonGoods(l, d, floor, sill));

            // Shafts resting on their prop.
            for (int s = -1; s <= 1; s += 2)
            {
                Bend(t => V(l + 0.02f + 1.55f * t, floor - 0.10f + 0.10f * Mathf.Sin(t * 2.6f), s * Mathf.Lerp(0.48f, 0.34f, t)), Vector3.forward, 0.040f, BlackPaint, 9, 8);
                Ring(V(l + 1.50f, floor - 0.02f, s * 0.35f), X, 0.050f, 0.011f, Gold, 12);
            }
            Rod(V(l + 1.20f, floor - 0.04f, -0.42f), V(l + 1.20f, floor - 0.04f, 0.42f), 0.030f, Walnut, 0.030f, 8);
            Rod(V(l + 1.20f, -0.05f, 0f), V(l + 1.20f, floor - 0.04f, 0f), 0.036f, Timber, 0.036f, 8);
            Hard(V(0f, 1.72f, -d), V(2f * l + 0.1f, 1.9f, 0.16f));
            Hard(V(0f, 0.98f, 0f), V(2f * l + 0.1f, 0.50f, 2f * d + 0.05f));
            foreach (var s in new[] { -1f, 1f }) Hard(V(s * l, 1.72f, 0f), V(0.16f, 1.9f, 2f * d));
            foreach (var s in new[] { -1f, 1f }) Hard(V(s * 1.42f, 1.72f, d), V(0.42f, 1.9f, 0.12f));
            Hard(V(0f, eave + 0.24f, 0f), V(2f * l + 0.4f, 0.46f, 2f * d + 0.2f), true);
            Hard(V(l + 0.85f, floor - 0.05f, 0f), V(1.6f, 0.16f, 0.95f), true);
        }

        private void Gem(float r, Color colour)
        {
            Vessel(Vector3.zero, 7, (-r * 0.9f, 0f, colour), (0f, r, colour), (r * 0.02f, r * 0.99f, Tint(colour, 1.25f)), (r * 0.36f, r * 0.62f, Tint(colour, 1.4f)), (r * 0.38f, 0f, Tint(colour, 1.6f)));
        }

        private void Coin(Vector3 p, float yaw, float tilt) => Put0(p, 0f, () => Vessel(Vector3.zero, 10, (0f, 0f, Gold), (0f, 0.024f, Gold), (0.005f, 0.024f, Tint(Gold, 1.15f)), (0.0055f, 0.018f, Tint(Gold, 0.8f)), (0.005f, 0f, Gold)), Quaternion.Euler(tilt, yaw, 0f));

        /// <summary>A chest thrown open on what it holds, looking to its front.</summary>
        private void OpenChest(bool coins)
        {
            const float w = 0.40f, d = 0.24f, h = 0.32f;
            var wood = Tint(Walnut, 1.2f);
            Plank(V(-w, 0.03f, 0f), V(w, 0.03f, 0f), 2f * d, 0.04f, wood, Y);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 2; k++) Plank(V(-w, 0.09f + k * 0.155f, s * d), V(w, 0.09f + k * 0.155f, s * d), 0.153f, 0.028f, wood, Vector3.forward * s);
                Plank(V(s * w, 0.165f, -d), V(s * w, 0.165f, d), 0.31f, 0.028f, wood, X * s);
                foreach (var x in new[] { -w + 0.03f, 0f, w - 0.03f }) Plank(V(x, 0.02f, s * (d + 0.016f)), V(x, h, s * (d + 0.016f)), 0.045f, 0.008f, Gold, Vector3.forward * s);
                Plank(V(-w - 0.01f, h - 0.006f, s * d), V(w + 0.01f, h - 0.006f, s * d), 0.040f, 0.020f, Gold, Y);
                Plank(V(s * w, h - 0.006f, -d), V(s * w, h - 0.006f, d), 0.040f, 0.020f, Gold, Y);
            }
            Put0(V(0f, h, -d - 0.01f), 0f, () =>
            {
                // The lid leans back on its chains.
                const float high = 0.13f;
                Cloth(10, 8, (u, v) => { float a = v * Mathf.PI; return V((2f * u - 1f) * w, Mathf.Sin(a) * high, d - Mathf.Cos(a) * d); }, (u, v) => Tint(wood, 0.9f + 0.2f * Mathf.Abs(Mathf.Sin(v * 14f))));
                for (int s = -1; s <= 1; s += 2) Cloth(8, 2, (u, v) => { float a = u * Mathf.PI; return V(s * w, Mathf.Sin(a) * high * v, d - Mathf.Cos(a) * d); }, (u, v) => wood);
                foreach (var x in new[] { -w + 0.03f, 0f, w - 0.03f }) Bend(t => V(x, Mathf.Sin(t * Mathf.PI) * (high + 0.006f), d - Mathf.Cos(t * Mathf.PI) * (d + 0.004f)), X, 0.013f, Gold, 12, 6);
            }, Quaternion.Euler(-102f, 0f, 0f));
            if (coins)
            {
                Cloth(14, 10, (u, v) =>
                {
                    float x = 2f * u - 1f, z = 2f * v - 1f, dome = Mathf.Sqrt(Mathf.Max(0f, (1f - x * x) * (1f - z * z)));
                    return V(x * (w - 0.02f), h - 0.09f + 0.155f * dome + 0.010f * Mathf.Sin(u * 41f) * Mathf.Sin(v * 37f), z * (d - 0.02f));
                }, (u, v) => Tint(Gold, 0.72f));
                for (int i = 0; i < 74; i++)
                {
                    float x = Roll(-0.88f, 0.88f), z = Roll(-0.88f, 0.88f), dome = Mathf.Sqrt((1f - x * x) * (1f - z * z));
                    Coin(V(x * (w - 0.02f), h - 0.080f + 0.155f * dome, z * (d - 0.02f)), Roll(0f, 360f), Roll(-42f, 42f));
                }
                var stones = new[] { new Color(0.88f, 0.08f, 0.12f, 0.2f), new Color(0.10f, 0.70f, 0.36f, 0.2f), new Color(0.16f, 0.42f, 0.90f, 0.2f), new Color(0.72f, 0.40f, 0.95f, 0.2f) };
                for (int i = 0; i < 9; i++)
                {
                    float x = Roll(-0.7f, 0.7f), z = Roll(-0.6f, 0.75f), dome = Mathf.Sqrt((1f - x * x) * (1f - z * z));
                    Put0(V(x * w, h - 0.055f + 0.155f * dome, z * d), Roll(0f, 360f), () => Gem(Roll(0.022f, 0.036f), stones[i % 4]), Quaternion.Euler(Roll(-30f, 30f), 0f, Roll(-30f, 30f)));
                }
                Bend(t => V(-0.28f + 0.50f * t, h + 0.055f + 0.035f * Mathf.Sin(t * 9f), d * (0.30f + 0.80f * t * t)) - Y * (0.17f * Mathf.Pow(t, 4f)), Y, 0.0075f, Finish(Moonlit, 0.2f), 40, 6);
            }
            else
            {
                // Folded silks and a fall of brocade over the brim.
                var dyes = new[] { Finish(Peacock, 0.1f), Silk, Finish(Gilt, 0.1f), Finish(Plum, 0.1f) };
                for (int k = 0; k < 4; k++) Cushion(V(-0.27f + k * 0.18f, h - 0.02f, 0f), 0.082f, d - 0.03f, 0.060f, dyes[k], Tint(dyes[k], 1.4f), false);
                Cloth(8, 14, (u, v) =>
                {
                    float z = Mathf.Lerp(-0.05f, 0.56f, v), over = Mathf.Max(0f, z - d - 0.02f);
                    return V(0.08f + u * 0.24f + 0.02f * Mathf.Sin(v * 6f), h + 0.055f - 0.03f * v - over * 0.98f, z - over * 0.96f + 0.012f * Mathf.Sin(u * 15f) * Mathf.Min(1f, over * 8f));
                }, (u, v) => u < 0.1f || u > 0.9f || v > 0.94f ? Finish(Gilt, 0.1f) : Silk);
            }
        }

        /// <summary>A bust of black velvet wearing a necklace of gold and stones.</summary>
        private void NecklaceBust(Vector3 p, float yaw, Color stone, float s = 1f) => Put0(p, yaw, () =>
        {
            Vessel(Vector3.zero, 18, (0f, 0f, BlackPaint), (0f, 0.085f * s, BlackPaint), (0.018f * s, 0.080f * s, BlackPaint), (0.030f * s, 0.040f * s, Gold), (0.050f * s, 0.045f * s, Velvet), (0.10f * s, 0.100f * s, Velvet), (0.155f * s, 0.105f * s, Velvet), (0.205f * s, 0.060f * s, Velvet), (0.25f * s, 0.040f * s, Velvet), (0.285f * s, 0.043f * s, Velvet), (0.29f * s, 0f, Velvet));
            foreach (var (drop, cord) in new[] { (0f, 0.0055f), (0.045f, 0.0045f) })
            {
                Vector3 On(float t)
                {
                    float a = (t - 0.5f) * 3.7f, low = Mathf.Cos(a);
                    float y = 0.205f - (0.040f + drop) * Mathf.Max(0f, low), r = y > 0.155f ? Mathf.Lerp(0.110f, 0.064f, (y - 0.155f) / 0.05f) : 0.110f;
                    return V(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r) * s;
                }
                Bend(On, Y, cord * s, Gold, 26, 6);
                for (int k = -3; k <= 3; k++) Lump(On(0.5f + k * 0.085f) + V(0f, -0.006f, 0.004f) * s, Vector3.one * ((k == 0 ? 0.013f : 0.008f) * s), k % 2 == 0 ? stone : Gold, 0f, 0f, 8);
            }
        });

        private void Goblet(Vector3 p, float s, Color metal) =>
            Vessel(p, 16, (0f, 0f, metal), (0f, 0.038f * s, metal), (0.010f * s, 0.034f * s, metal), (0.020f * s, 0.010f * s, metal), (0.055f * s, 0.009f * s, metal), (0.062f * s, 0.018f * s, metal), (0.070f * s, 0.010f * s, metal), (0.085f * s, 0.022f * s, metal),
                (0.115f * s, 0.042f * s, metal), (0.160f * s, 0.046f * s, metal), (0.160f * s, 0.040f * s, metal), (0.110f * s, 0.030f * s, Tint(metal, 0.6f)), (0.105f * s, 0f, Tint(metal, 0.5f)));

        private void Candelabrum(Vector3 p, float s)
        {
            Vessel(p, 16, (0f, 0f, Gold), (0f, 0.070f * s, Gold), (0.012f * s, 0.062f * s, Gold), (0.030f * s, 0.018f * s, Gold), (0.10f * s, 0.013f * s, Gold), (0.115f * s, 0.026f * s, Gold), (0.13f * s, 0.013f * s, Gold), (0.24f * s, 0.011f * s, Gold), (0.25f * s, 0f, Gold));
            for (int k = -2; k <= 2; k++)
            {
                float x = k * 0.068f * s, y = (k == 0 ? 0.30f : 0.27f) * s;
                if (k != 0) Bend(t => p + V(x * Mathf.Sin(t * Mathf.PI * 0.5f), (0.14f + (0.13f) * (1f - Mathf.Cos(t * Mathf.PI * 0.5f)) - 0.03f * Mathf.Sin(t * Mathf.PI)) * s, 0f), Vector3.forward, 0.0075f * s, Gold, 10, 6);
                Vessel(p + V(x, y - 0.02f * s, 0f), 10, (0f, 0f, Gold), (0f, 0.012f * s, Gold), (0.012f * s, 0.024f * s, Gold), (0.016f * s, 0.022f * s, Gold), (0.012f * s, 0f, Gold));
                Rod(p + V(x, y - 0.01f * s, 0f), p + V(x, y + 0.075f * s, 0f), 0.0095f * s, Wax, 0.0085f * s, 7);
                Tongue(p + V(x, y + 0.078f * s, 0f), 0.010f, 0.050f);
            }
        }

        private void WagonGoods(float l, float d, float floor, float sill)
        {
            // Black velvet behind everything, held by a golden rod.
            Cloth(60, 6, (u, v) => V((2f * u - 1f) * (l - 0.06f), Mathf.Lerp(2.36f, sill - 0.10f, v), -d + 0.085f + 0.022f * Mathf.Sin(u * 74f) * (0.4f + 0.6f * v)), (u, v) => Tint(Velvet, 1f + 0.35f * Mathf.Sin(u * 74f)));
            Rod(V(-l + 0.04f, 2.33f, -d + 0.13f), V(l - 0.04f, 2.33f, -d + 0.13f), 0.013f, Gold, 0.013f, 8);

            // Two shelves of gold, porcelain and curiosities.
            foreach (var y in new[] { 1.62f, 1.97f })
            {
                Plank(V(-l + 0.05f, y, -d + 0.27f), V(l - 0.05f, y, -d + 0.27f), 0.28f, 0.030f, BlackPaint, Y);
                Plank(V(-l + 0.05f, y, -d + 0.412f), V(l - 0.05f, y, -d + 0.412f), 0.036f, 0.010f, Gold, Vector3.forward);
            }
            foreach (var x in new[] { -0.52f, 0.52f }) Plank(V(x, floor, -d + 0.27f), V(x, 2.30f, -d + 0.27f), 0.27f, 0.026f, BlackPaint, X);
            float back = -d + 0.27f, a = 1.637f, b = 1.987f;
            Color ruby = new Color(0.90f, 0.08f, 0.14f, 0.2f), jade = new Color(0.12f, 0.66f, 0.40f, 0.2f), sea = new Color(0.14f, 0.42f, 0.90f, 0.2f), pearl = new Color(0.92f, 0.88f, 0.84f, 0.2f);
            Goblet(V(-1.10f, a, back), 1.25f, Gold);
            Goblet(V(-0.95f, a, back + 0.05f), 1.05f, Silver);
            NecklaceBust(V(-0.72f, a, back), 6f, jade, 0.98f);
            Candelabrum(V(-0.24f, a, back - 0.02f), 0.82f);
            NecklaceBust(V(0.06f, a, back + 0.03f), 0f, ruby, 1.0f);
            Goblet(V(0.32f, a, back + 0.02f), 1.2f, Gold);
            // A mirror in a golden sun.
            Put0(V(0.86f, a + 0.150f, back - 0.05f), 0f, () =>
            {
                Vessel(Vector3.zero, 26, (0f, 0.118f, Gold), (0.012f, 0.128f, Gold), (0.022f, 0.118f, Gold), (0.024f, 0.104f, Gold), (0.0205f, 0.102f, new Color(0.80f, 0.86f, 0.92f, 0.2f)), (0.021f, 0f, new Color(0.86f, 0.92f, 0.97f, 0.2f)));
                for (int k = 0; k < 16; k++) Rod(Radial(k * Tau / 16f) * 0.122f + Y * 0.012f, Radial(k * Tau / 16f) * (k % 2 == 0 ? 0.168f : 0.150f) + Y * 0.010f, 0.010f, Gold, 0.002f, 5);
            }, Quaternion.Euler(78f, 0f, 0f));
            NecklaceBust(V(1.18f, a, back), -8f, sea, 0.95f);
            for (int k = 0; k < 9; k++)
            {
                float x = -1.22f + k * 0.305f;
                if (Mathf.Abs(Mathf.Abs(x) - 0.52f) < 0.09f) x += 0.10f;
                var p = V(x, b, back + Roll(-0.03f, 0.03f));
                switch (k % 5)
                {
                    case 0: Potion(p, k == 0 ? Ruby : Azure, 1.05f, true); break;
                    case 1: Put0(p, 0f, () => Vessel(Vector3.zero, 18, (0f, 0f, pearl), (0f, 0.045f, pearl), (0.03f, 0.068f, sea), (0.075f, 0.082f, pearl), (0.125f, 0.070f, sea), (0.165f, 0.036f, pearl), (0.185f, 0.040f, Gold), (0.195f, 0.052f, Gold), (0.19f, 0.040f, Gold), (0.15f, 0f, Char))); break;
                    case 2: Mask(p + Y * 0.115f, k == 2 ? Gold : ruby); break;
                    case 3: Goblet(p, 1.25f, k == 3 ? Silver : Gold); break;
                    default: Put0(p, 0f, () => { Slab(Y * 0.04f, V(0.15f, 0.08f, 0.10f), Finish(RedPaint, 0.3f)); Slab(Y * 0.083f, V(0.158f, 0.012f, 0.108f), Gold); Put0(Y * 0.095f, 20f, () => Gem(0.026f, jade)); }); break;
                }
            }

            // Behind the counter, on a trunk, the chest everybody looks at.
            Put0(V(-0.10f, floor + 0.025f, -0.02f), 0f, () => Coffer(1.50f, 0.24f, 0.56f));
            Plank(V(-0.86f, floor + 0.285f, -0.02f), V(0.66f, floor + 0.285f, -0.02f), 0.60f, 0.03f, Velvet, Y);
            Put0(V(-0.44f, floor + 0.30f, -0.03f), 5f, () => OpenChest(true));
            Put0(V(0.42f, floor + 0.30f, 0f), -8f, () => Coffret(ruby));

            // The counter: a board on brackets under a cloth of gold and red.
            float top = sill + 0.02f;
            Plank(V(-1.24f, top, d + 0.20f), V(1.24f, top, d + 0.20f), 0.42f, 0.045f, BlackPaint, Y);
            for (int s = -1; s <= 1; s++) Bend(t => V(s * 1.05f, top - 0.03f - 0.24f * Mathf.Cos(t * Mathf.PI * 0.5f), d + 0.02f + 0.32f * Mathf.Sin(t * Mathf.PI * 0.5f)), X, 0.014f, Gold, 8, 6);
            Cloth(60, 10, (u, v) =>
            {
                float z = Mathf.Lerp(d + 0.03f, d + 0.66f, v), over = Mathf.Max(0f, z - (d + 0.425f)), x = (2f * u - 1f) * 1.19f;
                float hem = 1f - 0.22f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f));
                return V(x, top + 0.027f - over * hem, z - over * 0.98f + 0.014f * Mathf.Sin(x * 19f) * Mathf.Min(1f, over * 7f));
            }, (u, v) => v > 0.91f ? Finish(Gilt, 0.1f) : Mathf.Abs(Mathf.Repeat(u * 7f, 1f) - 0.5f) < 0.08f && v > 0.62f ? Finish(Gilt, 0.1f) : Silk);
            top += 0.030f;
            // A pair of brass scales, coins in columns, rings on a cushion, a tray of cut stones, scents.
            Put0(V(0.84f, top, d + 0.20f), -12f, Scales);
            for (int k = 0; k < 7; k++)
            {
                var p = V(0.38f + (k % 4) * 0.062f, top, d + 0.15f + (k / 4) * 0.066f);
                for (int q = 0; q < 3 + (k * 5) % 6; q++) Coin(p + V(Roll(-0.002f, 0.002f), q * 0.0056f, Roll(-0.002f, 0.002f)), 0f, 0f);
            }
            Coin(V(0.33f, top + 0.001f, d + 0.32f), 0f, 0f);
            Coin(V(0.57f, top + 0.001f, d + 0.33f), 0f, 0f);
            Put0(V(-0.02f, top, d + 0.20f), 0f, () =>
            {
                Slab(Y * 0.012f, V(0.36f, 0.022f, 0.22f), BlackPaint);
                Slab(Y * 0.024f, V(0.33f, 0.006f, 0.19f), Finish(Dusk, 0.1f));
                var stones = new[] { ruby, jade, sea, new Color(0.95f, 0.70f, 0.18f, 0.2f), new Color(0.66f, 0.34f, 0.92f, 0.2f), pearl };
                for (int i = 0; i < 6; i++) for (int j = 0; j < 3; j++) Put0(V(-0.130f + i * 0.052f, 0.044f, -0.058f + j * 0.058f), i * 40f + j * 25f, () => Gem(Roll(0.015f, 0.021f), stones[(i + j * 2) % 6]));
            });
            Put0(V(-0.44f, top + 0.035f, d + 0.20f), 8f, () =>
            {
                Cushion(Vector3.zero, 0.115f, 0.085f, 0.034f, Velvet, Finish(Gilt, 0.1f), false);
                for (int k = 0; k < 6; k++) { var p = V(-0.070f + (k % 3) * 0.070f, 0.040f, -0.026f + (k / 3) * 0.052f); Ring(p, V(1f, 0.2f, 0.3f), 0.013f, 0.0028f, k % 2 == 0 ? Gold : Silver, 14); Lump(p + Y * 0.015f, Vector3.one * 0.0062f, new[] { ruby, sea, jade }[k % 3], 0f, 0f, 7); }
            });
            foreach (var (x, z, c, s, tall) in new[] { (-0.72f, 0.14f, Ruby, 0.72f, false), (-0.82f, 0.23f, Violet, 0.8f, true), (-0.66f, 0.27f, Honey, 0.62f, true), (-0.92f, 0.12f, Azure, 0.68f, false) }) Potion(V(x, top, d + z), c, s, tall);
            Candle(V(1.10f, top, d + 0.12f), 0.12f);

            // On the grass before it: a rug, a chest of silks, rolled carpets, a tall vase and a cushioned stool.
            Put0(V(0.10f, 0.004f, d + 1.55f), 0f, () =>
            {
                Color red = Finish(new Color(0.60f, 0.10f, 0.10f), 0.60f);
                Fabric(16, 10, (u, v) => V((u - 0.5f) * 2.5f, 0.016f + 0.004f * Mathf.Sin(u * 13f + v * 7f), (v - 0.5f) * 1.30f), red);
                for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 28; i++) { float z = (i / 27f - 0.5f) * 1.27f; Rod(V(s * 1.25f, 0.012f, z), V(s * 1.31f, 0.008f, z + Roll(-0.01f, 0.01f)), 0.005f, Finish(Gilt, 0.1f), 0.003f, 3); }
            });
            // The soles tread on the rug, not in it.
            Hard(V(0.10f, 0.010f, d + 1.55f), V(2.50f, 0.020f, 1.30f));
            Put0(V(1.62f, 0f, d + 0.72f), -28f, () => OpenChest(false));
            for (int k = 0; k < 3; k++)
            {
                var foot = V(-1.74f + k * 0.17f, 0f, d + 0.34f - k * 0.03f);
                RolledCarpet(foot, foot + V(0.05f - k * 0.05f, 1.22f - k * 0.17f, -0.20f), 0.078f, new[] { Silk, Finish(Peacock, 0.1f), Finish(Mustard, 0.1f) }[k]);
            }
            Put0(V(-2.12f, 0f, d + 0.40f), 0f, () =>
            {
                Vessel(Vector3.zero, 26, (0f, 0f, BlackPaint), (0f, 0.105f, Gold), (0.03f, 0.100f, Gold), (0.05f, 0.092f, pearl), (0.16f, 0.165f, pearl), (0.27f, 0.195f, sea), (0.30f, 0.197f, sea), (0.38f, 0.180f, pearl), (0.50f, 0.092f, pearl), (0.56f, 0.070f, sea), (0.62f, 0.082f, Gold), (0.65f, 0.110f, Gold), (0.65f, 0.098f, Gold), (0.58f, 0.06f, Char), (0.50f, 0f, Char));
                for (int k = 0; k < 7; k++) Bend(t => Y * (0.55f + 0.66f * t) + Radial(k * 0.9f) * (0.03f + 0.17f * t * t), Vector3.Cross(Radial(k * 0.9f), Y), 0.006f, Finish(Leafy, 0.1f), 8, 4);
                for (int k = 0; k < 7; k++) RedRose(Y * 1.21f + Radial(k * 0.9f) * 0.20f, 0.052f);
                Hard(Y * 0.33f, V(0.34f, 0.66f, 0.34f));
            });
            Hard(V(1.62f, 0.2f, d + 0.72f), V(0.80f, 0.42f, 0.56f), false, -28f);
            Hard(V(-1.57f, 0.4f, d + 0.26f), V(0.54f, 0.8f, 0.30f), true);
            Hard(V(0f, 0.62f, d + 0.20f), V(2.5f, 1.24f, 0.44f));
        }

        private void RolledCarpet(Vector3 a, Vector3 b, float r, Color dye)
        {
            var axis = (b - a).normalized;
            Rod(a, b, r, dye, r, 16);
            foreach (var t in new[] { 0.06f, 0.94f }) Ring(Vector3.Lerp(a, b, t), axis, r * 1.01f, 0.010f, Finish(Gilt, 0.1f), 18);
            foreach (var t in new[] { 0.30f, 0.70f }) Lash(Vector3.Lerp(a, b, t), axis, r + 0.006f, 3, 0.010f);
            var q = Quaternion.FromToRotation(Y, axis);
            Bend(t => b + axis * 0.004f + q * Radial(t * 19f) * (r * 0.94f * (1f - 0.92f * t)), axis, 0.0055f, Finish(Gilt, 0.1f), 60, 4);
        }

        private void RedRose(Vector3 p, float r)
        {
            var red = new Color(0.78f, 0.06f, 0.09f, 0.1f);
            for (int k = 0; k < 11; k++)
            {
                float a = k * 2.4f, open = Mathf.Lerp(0.15f, 1f, k / 10f);
                var dir = (Radial(a) * open + Y * (1.15f - open * 0.75f)).normalized;
                Leaf(p - Y * r * 0.4f, dir, r * Mathf.Lerp(0.75f, 1.25f, open), r * 0.95f, Tint(red, 0.70f + 0.45f * open));
            }
        }

        /// <summary>A carnival mask standing on its chin.</summary>
        private void Mask(Vector3 c, Color metal)
        {
            Cloth(16, 10, (u, v) =>
            {
                float x = 2f * u - 1f, y = 1f - 2f * v, w = 0.072f * Mathf.Sqrt(Mathf.Max(0.02f, 1f - 0.55f * y * y - (y < 0f ? 0.25f * y * y : 0f)));
                float nose = 0.022f * Mathf.Exp(-(x * x) / 0.03f) * Mathf.Exp(-Mathf.Pow((y + 0.10f) / 0.35f, 2f));
                float eye = Mathf.Exp(-(Mathf.Pow((Mathf.Abs(x) - 0.46f) / 0.26f, 2f) + Mathf.Pow((y - 0.18f) / 0.15f, 2f)));
                return c + V(x * w, y * 0.105f, 0.045f * Mathf.Cos(x * 1.35f) + nose - 0.016f * eye);
            }, (u, v) =>
            {
                float x = 2f * u - 1f, y = 1f - 2f * v;
                bool eye = Mathf.Pow((Mathf.Abs(x) - 0.46f) / 0.24f, 2f) + Mathf.Pow((y - 0.18f) / 0.12f, 2f) < 1f, lips = Mathf.Abs(x) < 0.3f && Mathf.Abs(y + 0.52f) < 0.08f;
                return eye ? Char : lips ? Finish(RedPaint, 0.3f) : metal;
            });
            for (int k = -2; k <= 2; k++) Plume(c + V(k * 0.022f, 0.095f, 0.02f), V(k * 0.22f, 1f, -0.05f).normalized, 0.13f - 0.012f * Mathf.Abs(k), k % 2 == 0 ? Finish(Silk, 0.1f) : Finish(BlackPaint, 0.1f));
        }

        /// <summary>A small casket of lacquer and gold, half open on a red stone.</summary>
        private void Coffret(Color stone)
        {
            Slab(Y * 0.085f, V(0.40f, 0.17f, 0.28f), Finish(RedPaint, 0.3f));
            foreach (var y in new[] { 0.012f, 0.165f }) Slab(Y * y, V(0.42f, 0.018f, 0.30f), Gold);
            for (int s = -1; s <= 1; s += 2) Scroll(V(s * 0.11f, 0.09f, 0.146f), 0.048f, X * s, Y, 0.005f);
            Cushion(Y * 0.18f, 0.175f, 0.115f, 0.030f, Velvet, Finish(Gilt, 0.1f), false);
            Put0(Y * 0.245f, 20f, () => Gem(0.050f, stone));
            Put0(V(0f, 0.175f, -0.15f), 0f, () => { Slab(V(0f, 0.022f, 0.14f), V(0.40f, 0.045f, 0.28f), Finish(RedPaint, 0.3f)); Slab(V(0f, 0.048f, 0.14f), V(0.42f, 0.014f, 0.30f), Gold); }, Quaternion.Euler(-96f, 0f, 0f));
        }

        /// <summary>Brass scales, one pan a little heavier.</summary>
        private void Scales()
        {
            Vessel(Vector3.zero, 16, (0f, 0f, Brass), (0f, 0.072f, Brass), (0.014f, 0.064f, Brass), (0.026f, 0.014f, Brass), (0.32f, 0.010f, Brass), (0.345f, 0.020f, Gold), (0.37f, 0f, Gold));
            const float tilt = 0.10f;
            Bend(t => V((2f * t - 1f) * 0.165f, 0.315f + (2f * t - 1f) * tilt * 0.165f + 0.016f * Mathf.Sin(t * Mathf.PI), 0f), Vector3.forward, 0.0065f, Brass, 12, 6);
            for (int s = -1; s <= 1; s += 2)
            {
                var pin = V(s * 0.165f, 0.315f + s * tilt * 0.165f, 0f);
                var pan = pin - Y * 0.17f;
                for (int k = 0; k < 3; k++) Rod(pin, pan + Radial(k * Tau / 3f) * 0.058f, 0.0022f, Gold, 0.0022f, 4);
                Vessel(pan - Y * 0.014f, 16, (0f, 0f, Brass), (0.003f, 0.036f, Brass), (0.014f, 0.062f, Brass), (0.012f, 0.056f, Brass), (0.005f, 0.030f, Gold), (0.004f, 0f, Gold));
                if (s < 0) for (int k = 0; k < 4; k++) Coin(pan + V(0.012f * Mathf.Cos(k * 2f), -0.008f + 0.005f * k, 0.012f * Mathf.Sin(k * 2f)), 0f, 0f);
                else Lump(pan + Y * 0.012f, V(0.022f, 0.018f, 0.020f), new Color(0.95f, 0.60f, 0.14f, 0.2f), 0f, 0.12f, 7);
            }
        }
    }
}
