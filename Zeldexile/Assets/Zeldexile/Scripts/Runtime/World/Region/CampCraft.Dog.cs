using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The corner of Sereno, the dog of the camp, and the stick he likes thrown.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>How high the awning is behind and before, clear of his head; and half of its width and depth (m).</summary>
        internal static readonly (float low, float high, float side, float depth) DogRoof = (1.24f, 1.62f, 1.02f, 0.93f);

        /// <summary>A low striped awning on four poles over an old blanket, with a bowl of water, a bone and a board with the mark of a paw.
        /// It opens to +Z; he lies along Z, so nothing solid stands between the poles.</summary>
        internal void DogCorner()
        {
            const float wide = 0.92f, back = -0.86f, front = 0.78f;
            float low = DogRoof.low, high = DogRoof.high;
            float Slope(float v) => Mathf.Lerp(low, high, v) - 0.055f * Mathf.Sin(Mathf.PI * v);
            Vector3 Roof(float u, float v)
            {
                float x = 2f * u - 1f;
                return V(x * (wide + 0.10f), Slope(v) - 0.030f * (1f - x * x), Mathf.Lerp(back - 0.10f, front + 0.12f, v));
            }
            const int stripes = 7;
            for (int k = 0; k < stripes; k++)
            {
                float from = (float)k / stripes, to = (k + 1f) / stripes;
                var dye = k % 2 == 0 ? Teal : Cream;
                Cloth(4, 12, (u, v) => Roof(Mathf.Lerp(from, to, u), v), (u, v) => dye, (u, v) => 0.10f * Mathf.Sin(Mathf.PI * v));
                // The hem hangs in one tongue for each stripe, before and behind.
                foreach (var v0 in new[] { 0f, 1f })
                    Cloth(8, 3, (u, v) => Roof(Mathf.Lerp(from, to, u), v0) + V(0f, -v * (0.050f + 0.085f * Mathf.Sin(Mathf.PI * u)), (v0 - 0.5f) * 0.03f * v), (u, v) => v > 0.7f ? Mustard : dye, (u, v) => 0.35f * v);
            }

            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * wide, -0.10f, back), V(s * wide, low + 0.10f, back), 0.030f, Timber, 0.024f);
                Rod(V(s * wide, -0.10f, front), V(s * wide, high + 0.12f, front), 0.032f, Timber, 0.025f);
                Rod(V(s * wide, low - 0.02f, back - 0.10f), V(s * wide, high - 0.02f, front + 0.12f), 0.020f, Walnut, 0.018f);
                Lash(V(s * wide, low - 0.01f, back), Vector3.right, 0.040f, 4, 0.009f);
                Lash(V(s * wide, high - 0.02f, front), Vector3.right, 0.042f, 4, 0.009f);
                foreach (var z in new[] { back, front }) Hard(V(s * wide, 0.75f, z), V(0.09f, 1.5f, 0.09f), true);
                // The ropes hold it against the wind.
                foreach (var (z, h, way) in new[] { (back, low + 0.06f, -1f), (front, high + 0.08f, 1f) })
                {
                    var peg = V(s * (wide + 0.40f), 0.02f, z + way * 0.34f);
                    Line(V(s * wide, h, z), peg + Y * 0.05f, 0.012f, 0.007f, 4);
                    Rod(peg - Y * 0.12f, peg + V(s * 0.03f, 0.09f, 0f), 0.018f, Timber, 0.014f, 5);
                }
            }
            Rod(V(-wide - 0.10f, low, back), V(wide + 0.10f, low, back), 0.020f, Walnut, 0.018f);
            Rod(V(-wide - 0.10f, high, front), V(wide + 0.10f, high, front), 0.022f, Walnut, 0.020f);

            // Straw under an old blanket, turned by many nights of going round before lying down.
            float Hollow(float x, float z) => 0.014f + 0.020f * Mathf.Exp(-Mathf.Pow((Mathf.Sqrt(x * x * 2.1f + z * z) - 0.70f) / 0.16f, 2f));
            var wool = Finish(Brick, 0.1f);
            Fabric(22, 30, (u, v) =>
            {
                float x = (u - 0.5f) * 1.36f, z = (v - 0.5f) * 1.62f - 0.02f;
                float turn = 0.05f * Mathf.Sin(z * 5f + 1f);
                return V(x + turn, Hollow(x, z) + 0.003f * Mathf.Sin(x * 17f + z * 9f) + 0.002f * Mathf.Sin(z * 23f), z + 0.03f * Mathf.Sin(x * 6f));
            }, wool);
            foreach (var z in new[] { -0.70f, -0.62f, 0.60f, 0.68f })
                Fabric(22, 1, (u, v) => { float x = (u - 0.5f) * 1.34f, w = z + v * 0.045f; return V(x + 0.05f * Mathf.Sin(w * 5f + 1f), Hollow(x, w) + 0.003f * Mathf.Sin(x * 17f + w * 9f) + 0.006f, w + 0.03f * Mathf.Sin(x * 6f)); }, Finish(z > 0f == (Mathf.Abs(z) > 0.65f) ? Cream : Mustard, 0.1f));
            for (int i = 0; i < 34; i++)
            {
                float a = Roll(0f, Tau), r = Roll(0.70f, 0.95f);
                var p = V(Mathf.Cos(a) * r * 0.86f, 0.012f, Mathf.Sin(a) * r);
                var d = Radial(a + Roll(-0.9f, 0.9f)) * Roll(0.05f, 0.12f);
                Fine(() => Rod(p, p + d + Y * Roll(0f, 0.02f), 0.0035f, Straw, 0.002f, 4));
            }

            // Water in a bowl of clay, on the side of the hand that fills it.
            Put0(V(-1.22f, 0f, 0.62f), 0f, () =>
            {
                Vessel(Vector3.zero, 22, (0f, 0f, Clay), (0f, 0.120f, Clay), (0.045f, 0.155f, Clay), (0.085f, 0.165f, Clay), (0.095f, 0.160f, Tint(Clay, 1.15f)), (0.090f, 0.146f, Clay), (0.060f, 0.138f, Tint(Clay, 0.8f)));
                var water = new Color(0.16f, 0.36f, 0.42f, 0.2f);
                Vessel(Y * 0.070f, 22, (0f, 0.143f, water), (0.002f, 0f, Tint(water, 1.35f)));
                Hard(Y * 0.05f, V(0.24f, 0.10f, 0.24f), true);
            });
            Fine(() =>
            {
                Vector3 a = V(-0.98f, 0.030f, 0.98f), b = V(-0.80f, 0.030f, 1.06f), side = Vector3.Cross(Y, (b - a).normalized);
                Rod(a, b, 0.0135f, Bone, 0.0135f, 8);
                foreach (var (end, way) in new[] { (a, -1f), (b, 1f) })
                    foreach (var s in new[] { -1f, 1f }) Lump(end + side * (s * 0.014f) + (b - a).normalized * (way * 0.006f), V(0.019f, 0.017f, 0.019f), Bone, 0f, 0f, 8);
            });

            // The board under the beam: a paw, for whoever cannot read.
            float face = front + 0.055f;
            Plank(V(-0.19f, high - 0.20f, face), V(0.19f, high - 0.205f, face), 0.19f, 0.022f, Split, Vector3.forward);
            for (int s = -1; s <= 1; s += 2) Rod(V(s * 0.13f, high - 0.12f, face), V(s * 0.13f, high, front), 0.004f, Rope, 0.004f, 4);
            var mark = Tint(Walnut, 0.75f);
            float board = face + 0.012f, mid = high - 0.215f;
            Lump(V(0f, mid - 0.008f, board), V(0.034f, 0.027f, 0.006f), mark, 0f, 0f, 14);
            foreach (var (x, y) in new[] { (-0.042f, 0.020f), (-0.016f, 0.043f), (0.016f, 0.043f), (0.042f, 0.020f) }) Lump(V(x, mid + y, board), V(0.0125f, 0.0155f, 0.006f), mark, 0f, 0f, 10);
        }

        internal const float StickLength = 0.46f, StickThick = 0.0145f;

        /// <summary>The stick he fetches: a crooked piece of branch along X, bitten in the middle.</summary>
        private void DogStickPiece()
        {
            float half = StickLength * 0.5f;
            Vector3 Along(float t) => V(Mathf.Lerp(-half, half, t), 0.010f * Mathf.Sin(t * 7f + 0.6f), 0.013f * Mathf.Sin(t * 4.6f));
            Bend(Along, Y, StickThick, Timber, 26, 9);
            Lump(Along(0f), V(0.004f, StickThick * 0.96f, StickThick * 0.96f), Split, 0f, 0f, 9);
            Lump(Along(1f), V(0.004f, StickThick * 0.96f, StickThick * 0.96f), Split, 0f, 0f, 9);
            Rod(Along(0.70f), Along(0.70f) + V(0.050f, 0.034f, 0.018f), 0.008f, Timber, 0.005f, 7);
            Lump(Along(0.30f) + Y * 0.004f, V(0.017f, 0.016f, 0.016f), Tint(Timber, 0.85f), 0f, 0.05f, 9);
            foreach (var t in new[] { 0.45f, 0.50f, 0.56f }) Lump(Along(t) + V(0f, StickThick * 0.86f, 0f), V(0.007f, 0.0035f, 0.006f), Split, 20f, 0f, 7);
        }
    }
}
