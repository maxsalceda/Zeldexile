using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The hut of the smith: a stone forge with its bellows, the anvil, the tub, blades on the wall and a bed in the
    /// corner. It stands on y = 0, open to its front (z).</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>Half the width and half the depth of the hut.</summary>
        internal const float ForgeWide = 2.85f, ForgeDeep = 2.25f;
        /// <summary>Where the anvil stands and how high its face is.</summary>
        internal static readonly Vector3 AnvilAt = new Vector3(0.30f, 0.86f, 0.95f);
        /// <summary>Middle of the coals of the forge.</summary>
        internal static readonly Vector3 ForgeCoals = new Vector3(-1.72f, 0.90f, -1.22f);
        /// <summary>The drum of Jorge, in the front corner under the lamp: seen from outside, clear of the way to the rack.</summary>
        internal static readonly Vector3 DrumAt = new Vector3(-1.80f, 0.022f, 2.00f);

        private static readonly Color Steel = new Color(0.66f, 0.70f, 0.74f, 0.2f), Slate = new Color(0.36f, 0.41f, 0.47f, 0f), SkyCloth = new Color(0.36f, 0.62f, 0.82f, 0.63f);

        internal void Smithy()
        {
            const float w = ForgeWide, d = ForgeDeep, front = 2.52f, back = 2.30f, ridge = 3.72f, ridgeZ = -0.10f;
            // A floor of flat stones within a kerb.
            Plank(V(-w - 0.16f, -0.34f, 0f), V(w + 0.16f, -0.34f, 0f), 2f * d + 0.34f, 0.70f, Tint(Hearthstone, 0.62f), Y);
            for (int i = 0; i < 11; i++)
            for (int j = 0; j < 9; j++)
            {
                var c = new Vector2(-w + 0.27f + i * 0.516f + (j % 2) * 0.16f - 0.08f + Roll(-0.03f, 0.03f), -d + 0.27f + j * 0.495f + Roll(-0.03f, 0.03f));
                if (Mathf.Abs(c.x) < w && Mathf.Abs(c.y) < d) Flagstone(c, Roll(0.27f, 0.31f), Roll(0.018f, 0.030f), (x, z) => 0f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 13; i++) Lump(V(-w + 0.22f + i * 0.448f, -0.085f, s * (d + 0.12f)), V(0.24f, 0.115f, 0.13f), Tint(Hearthstone, Roll(0.75f, 1.2f)), Roll(-5f, 5f), 0.10f, 9);
                for (int i = 0; i < 10; i++) Lump(V(s * (w + 0.12f), -0.085f, -d + 0.20f + i * 0.46f), V(0.13f, 0.115f, 0.25f), Tint(Hearthstone, Roll(0.75f, 1.2f)), Roll(-5f, 5f), 0.10f, 9);
            }
            Hard(V(0f, -0.36f, 0f), V(2f * w + 0.4f, 0.76f, 2f * d + 0.4f));

            // Posts with braces, beams and the ridge.
            foreach (var x in new[] { -w, 0f, w })
            foreach (var s in new[] { -1f, 1f })
            {
                if (x == 0f && s > 0f) continue;
                float top = s > 0f ? front : back;
                Rod(V(x, -0.02f, s * d), V(x, top + 0.02f, s * d), 0.115f, Tint(Timber, 0.92f), 0.100f, 10);
                Lump(V(x, 0.04f, s * d), V(0.20f, 0.10f, 0.20f), Tint(Hearthstone, 0.95f), x * 30f, 0.10f, 9);
                Hard(V(x, top * 0.5f, s * d), V(0.22f, top, 0.22f), true);
                foreach (var side in new[] { -1f, 1f })
                {
                    if (Mathf.Abs(x + side * 0.55f) > w) continue;
                    Rod(V(x + side * 0.02f, top - 0.62f, s * d), V(x + side * 0.58f, top - 0.02f, s * d), 0.055f, Timber, 0.050f, 7);
                }
            }
            Rod(V(-w - 0.32f, front + 0.06f, d), V(w + 0.32f, front + 0.06f, d), 0.105f, Walnut, 0.095f, 10);
            Rod(V(-w - 0.32f, back + 0.06f, -d), V(w + 0.32f, back + 0.06f, -d), 0.10f, Walnut, 0.095f, 10);
            Rod(V(-w - 0.42f, ridge - 0.07f, ridgeZ), V(w + 0.42f, ridge - 0.07f, ridgeZ), 0.10f, Walnut, 0.095f, 10);
            foreach (var x in new[] { -w, 0f, w })
            {
                Rod(V(x, back + 0.05f, -d - 0.12f), V(x, front + 0.05f, d + 0.12f), 0.080f, Walnut, 0.080f, 9);
                Rod(V(x, 2.40f, ridgeZ), V(x, ridge - 0.10f, ridgeZ), 0.070f, Timber, 0.065f, 8);
                Rod(V(x, 2.46f, d * 0.52f), V(x, 3.32f, 0.42f), 0.050f, Timber, 0.045f, 7);
                Rod(V(x, 2.36f, -d * 0.52f), V(x, 3.22f, -0.62f), 0.050f, Timber, 0.045f, 7);
                foreach (var pin in new[] { V(x, front + 0.06f, d), V(x, back + 0.06f, -d) }) Lash(pin, X, 0.115f, 4, 0.017f);
            }

            // Shingles: split boards in rows, each lapping over the one below, moss on some of them.
            foreach (var s in new[] { 1f, -1f })
            {
                Vector3 up = V(0f, ridge + 0.10f, ridgeZ), low = s > 0f ? V(0f, front + 0.03f, d + 0.46f) : V(0f, back - 0.01f, -d - 0.42f);
                var fall = (low - up).normalized;
                var normal = Vector3.Cross(fall, X) * s;
                if (normal.y < 0f) normal = -normal;
                float run = (low - up).magnitude;
                for (int k = 0; k < 5; k++)
                {
                    // Laths under the shingles, seen from inside.
                    var p = Vector3.Lerp(up, low, (k + 0.5f) / 5f) - normal * 0.045f;
                    Rod(p - X * (w + 0.36f), p + X * (w + 0.36f), 0.030f, Timber, 0.028f, 6);
                }
                const int rows = 9;
                for (int j = rows - 1; j >= 0; j--)
                {
                    float x = -w - 0.40f + (j % 2) * 0.10f;
                    while (x < w + 0.30f)
                    {
                        float wide = Mathf.Min(Roll(0.19f, 0.31f), w + 0.42f - x), t0 = j / (float)rows, t1 = Mathf.Min(1f, (j + 1.42f + Roll(-0.10f, 0.07f)) / rows);
                        var a = up + fall * (t0 * run) + X * (x + wide * 0.5f) + normal * 0.012f;
                        var b = up + fall * (t1 * run) + X * (x + wide * 0.5f + Roll(-0.008f, 0.008f)) + normal * 0.052f;
                        if (s < 0f && Mathf.Abs(x + wide * 0.5f - ForgeCoals.x) < 0.17f && Mathf.Abs((a.z + b.z) * 0.5f - ForgeCoals.z) < 0.19f) { x += wide + 0.006f; continue; }
                        var tone = _rng.Next(7) == 0 ? new Color(0.36f, 0.42f, 0.27f, 0f) : _rng.Next(3) == 0 ? new Color(0.44f, 0.36f, 0.28f, 0f) : new Color(0.38f, 0.29f, 0.21f, 0f);
                        Plank(a, b, wide, 0.026f, Tint(tone, Roll(0.82f, 1.18f)), normal);
                        x += wide + 0.006f;
                    }
                }
                var mid = (up + low) * 0.5f;
                Blocks.Add(new Block { Centre = mid, Size = V(2f * w + 0.8f, 0.08f, run), Turn = Quaternion.LookRotation(fall, normal) });
            }
            for (int s = -1; s <= 1; s += 2) Plank(V(-w - 0.44f, ridge + 0.140f, ridgeZ + s * 0.095f), V(w + 0.44f, ridge + 0.140f, ridgeZ + s * 0.095f), 0.23f, 0.03f, Tint(Walnut, 1.25f), V(0f, 0.8f, s * 0.6f));

            // Walls: field stones below, boards above. The right one stays open over the bench, for the light.
            void Stones(Vector3 from, Vector3 to, float height)
            {
                var along = (to - from).normalized;
                float length = (to - from).magnitude;
                int courses = Mathf.RoundToInt(height / 0.235f);
                Plank((from + Y * (height * 0.5f)), (to + Y * (height * 0.5f)), 0.16f, height - 0.05f, Tint(Hearthstone, 0.42f), Vector3.up);
                for (int c = 0; c < courses; c++)
                {
                    float x = (c % 2) * 0.10f;
                    while (x < length - 0.04f)
                    {
                        float wide = Mathf.Min(Roll(0.30f, 0.48f), length - x);
                        Lump(from + along * (x + wide * 0.5f) + Y * (0.12f + c * 0.235f), V(wide * 0.54f, 0.128f, 0.155f), Tint(Hearthstone, Roll(0.72f, 1.22f)), -Mathf.Atan2(along.z, along.x) * Mathf.Rad2Deg + Roll(-3f, 3f), 0.10f, 10);
                        x += wide;
                    }
                }
            }
            void Boards(Vector3 from, Vector3 to, float y0, float y1, Vector3 face)
            {
                var along = (to - from).normalized;
                int count = Mathf.RoundToInt((to - from).magnitude / 0.215f);
                float step = (to - from).magnitude / count;
                for (int i = 0; i < count; i++)
                {
                    var p = from + along * ((i + 0.5f) * step);
                    Plank(p + Y * (y0 + Roll(-0.02f, 0.02f)), p + Y * (y1 + Roll(-0.01f, 0.03f)), step - 0.007f, 0.036f, i % 3 == 0 ? Tint(Timber, 0.86f) : i % 3 == 1 ? Grey : Timber, face);
                }
                foreach (var y in new[] { y0 + 0.14f, y1 - 0.16f }) Plank(from + Y * y + face * 0.035f, to + Y * y + face * 0.035f, 0.10f, 0.034f, Walnut, face);
            }
            Stones(V(-w, 0f, -d), V(w, 0f, -d), 0.94f);
            Stones(V(-w, 0f, -d), V(-w, 0f, d - 0.75f), 0.94f);
            Stones(V(w, 0f, -d), V(w, 0f, d - 0.55f), 0.94f);
            Boards(V(-w, 0f, -d), V(w, 0f, -d), 0.94f, back + 0.02f, Vector3.forward);
            Boards(V(-w, 0f, -d), V(-w, 0f, d - 0.75f), 0.94f, 2.34f, X);
            Boards(V(w, 0f, -d), V(w, 0f, -0.24f), 0.94f, 2.34f, -X);
            Plank(V(w, 0.975f, -0.24f), V(w, 0.975f, d - 0.50f), 0.30f, 0.05f, Tint(Split, 0.72f), Y);
            Hard(V(0f, 1.2f, -d), V(2f * w, 2.4f, 0.24f));
            Hard(V(-w, 1.2f, -0.38f), V(0.24f, 2.4f, 2f * d - 0.75f));
            Hard(V(w, 1.2f, -1.23f), V(0.24f, 2.4f, 2.02f));
            Hard(V(w, 0.5f, 0.55f), V(0.26f, 1.0f, 2.3f));

            Put0(V(ForgeCoals.x, 0f, ForgeCoals.z), 0f, ForgeHearth);
            Put0(V(-0.42f, 0f, -1.52f), -90f, Bellows);
            Put0(V(AnvilAt.x, 0f, AnvilAt.z), 0f, Anvil);
            Fine(() =>
            {
            Put0(V(-0.72f, 0f, 1.12f), 0f, QuenchTub);
            Put0(V(1.66f, -0.10f, -1.66f), 90f, () => Bed(Finish(new Color(0.24f, 0.44f, 0.62f), 0.6f)));
            Put0(V(w - 0.44f, 0f, 0.58f), -90f, SmithBench);
            Put0(V(-w + 0.17f, 0f, 0.42f), 90f, WeaponRack);
            Put0(V(1.98f, 0f, 1.86f), -24f, Grindstone);
            Put0(V(-2.39f, 0f, 1.73f), 90f, CoalBox);

            // Trophies over the bed: the round shield and two blades crossed behind it.
            Put0(V(1.62f, 1.72f, -d + 0.085f), 0f, () =>
            {
                Blade(V(-0.46f, -0.32f, 0f), V(1f, 0.66f, 0f).normalized, Vector3.forward, 0.92f, 0.036f, 0.007f, Steel, Leather);
                Blade(V(0.46f, -0.32f, 0f), V(-1f, 0.66f, 0f).normalized, Vector3.forward, 0.92f, 0.036f, 0.007f, Steel, Leather);
                Put0(V(0f, 0.02f, 0.030f), 0f, () => RoundShield(0.29f), Quaternion.Euler(90f, 0f, 0f));
            });
            // Horseshoes for luck on the post, lamps under the beam and the sign over the entrance.
            for (int k = 0; k < 3; k++) Put0(V(w - 0.01f, 1.50f + k * 0.21f, d + 0.112f), 0f, () => Horseshoe(0.062f));
            });
            Put0(V(-1.30f, front - 0.50f, d - 0.06f), 0f, LampBody);
            Rod(V(-1.30f, front, d - 0.06f), V(-1.30f, front - 0.08f, d - 0.06f), 0.008f, Iron, 0.008f, 5);
            Put0(V(1.30f, 1.86f, 0.0f), 0f, LampBody);
            Rod(V(1.30f, 2.42f, 0f), V(1.30f, 2.26f, 0f), 0.008f, Iron, 0.008f, 5);
            Put0(V(0f, front - 0.03f, d + 0.34f), 0f, SmithSign);
            // A pennant of light blue at each corner of the roof.
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * (w + 0.36f), ridge - 0.1f, ridgeZ), V(s * (w + 0.36f), ridge + 0.95f, ridgeZ), 0.026f, Walnut, 0.018f);
                Lump(V(s * (w + 0.36f), ridge + 0.99f, ridgeZ), V(0.038f, 0.045f, 0.038f), Silver, 0f, 0f, 8);
                Pennant(V(s * (w + 0.36f), ridge + 0.74f, ridgeZ), X * s, 0.62f, 0.27f, SkyCloth);
            }
        }

        /// <summary>The forge itself: a block of stone with a bed of live coals, a copper hood and its flue through the roof.</summary>
        private void ForgeHearth()
        {
            const float w = 0.74f, d = 0.60f, h = 0.80f;
            Plank(V(-w + 0.06f, h * 0.5f, 0f), V(w - 0.06f, h * 0.5f, 0f), 2f * d - 0.10f, h - 0.02f, Tint(Hearthstone, 0.48f), Y);
            for (int c = 0; c < 4; c++)
            {
                float y = 0.10f + c * 0.20f;
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int i = 0; i < 4; i++) Lump(V(-w + 0.19f + i * 0.37f + (c % 2) * 0.05f - 0.02f, y, s * d), V(0.198f, 0.108f, 0.095f), Tint(Hearthstone, Roll(0.68f, 1.16f)), Roll(-3f, 3f), 0.09f, 10);
                    for (int i = 0; i < 3; i++) Lump(V(s * w, y, -d + 0.20f + i * 0.40f), V(0.095f, 0.108f, 0.205f), Tint(Hearthstone, Roll(0.68f, 1.16f)), Roll(-3f, 3f), 0.09f, 10);
                }
            }
            // The rim, the pan of coals and the fire that lives in it.
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 5; i++) Lump(V(-w + 0.10f + i * 0.335f, h + 0.045f, s * (d - 0.04f)), V(0.178f, 0.066f, 0.115f), Tint(Hearthstone, Roll(0.55f, 0.95f)), 0f, 0.08f, 9);
                for (int i = 0; i < 3; i++) Lump(V(s * (w - 0.04f), h + 0.045f, -0.35f + i * 0.35f), V(0.115f, 0.066f, 0.185f), Tint(Hearthstone, Roll(0.55f, 0.95f)), 0f, 0.08f, 9);
            }
            Plank(V(-w + 0.08f, h, 0f), V(w - 0.08f, h, 0f), 2f * d - 0.14f, 0.05f, Char, Y);
            for (int i = 0; i < 62; i++)
            {
                float t = Mathf.Sqrt((i + 0.5f) / 62f);
                var p = V(Mathf.Cos(i * 2.4f) * t * 0.52f, 0f, Mathf.Sin(i * 2.4f) * t * 0.40f);
                bool live = t < 0.74f || i % 5 == 0;
                Lump(p + Y * (h + 0.045f + 0.060f * (1f - t * t)), V(Roll(0.045f, 0.065f), Roll(0.035f, 0.050f), Roll(0.045f, 0.060f)), live ? new Color(1f, Roll(0.24f, 0.44f), 0.05f, 0.7f) : Char, i * 51f, 0.22f, 6);
            }
            Blaze(V(0f, h + 0.075f, 0f), 0.30f, 0.22f, 0.40f);
            // A blade waits in the coals, white at the end.
            Plank(V(0.02f, h + 0.115f, 0.06f), V(0.36f, h + 0.135f, 0.30f), 0.052f, 0.012f, new Color(1f, 0.62f, 0.22f, 0.7f), Y);
            Plank(V(0.36f, h + 0.135f, 0.30f), V(0.72f, h + 0.157f, 0.555f), 0.050f, 0.012f, Iron, Y);

            // The hood of beaten copper on four iron legs, riveted, black with soot inside.
            foreach (var (x, z) in new[] { (-0.60f, -0.46f), (0.60f, -0.46f), (-0.60f, 0.46f), (0.60f, 0.46f) }) Rod(V(x, h + 0.05f, z), V(x * 0.92f, 1.60f, z * 0.92f), 0.017f, Iron, 0.017f, 6);
            Vector3 Hood(float u, float y, float grow)
            {
                // From the square of the forge to the round of the flue.
                float k = Mathf.Clamp01((y - 1.56f) / 0.62f), a = u * Tau, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float q = Mathf.Lerp(5f, 2f, Mathf.Pow(k, 0.5f)), round = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), q) + Mathf.Pow(Mathf.Abs(s), q), -1f / q);
                float ease = Mathf.Pow(1f - k, 1.35f);
                return V(c * round * (Mathf.Lerp(0.155f, 0.70f, ease) + grow), y, s * round * (Mathf.Lerp(0.155f, 0.56f, ease) + grow));
            }
            Cloth(48, 9, (u, v) => Hood(u, Mathf.Lerp(1.56f, 2.18f, v), 0f), (u, v) => Tint(Copper, 0.86f + 0.20f * Mathf.Sin(u * 61f + v * 17f)));
            Bend(t => Hood(t, 1.56f, 0.010f), Y, 0.020f, Tint(Copper, 0.7f), 48, 7);
            Bend(t => Hood(t, 1.70f, 0.004f), Y, 0.009f, Brass, 48, 5);
            for (int i = 0; i < 24; i++) Lump(Hood((i + 0.5f) / 24f, 1.63f, 0.003f), V(0.012f, 0.012f, 0.012f), Brass, 0f, 0f, 6);
            Rod(V(0f, 2.16f, 0f), V(0f, 4.42f, 0f), 0.158f, Tint(Copper, 0.72f), 0.150f, 16);
            foreach (var y in new[] { 2.20f, 2.86f, 3.62f, 4.40f }) Ring(Y * y, Y, 0.162f, 0.016f, Iron, 18);
            // A collar where it leaves the shingles, and its little hat.
            Vessel(Y * 3.22f, 18, (-0.36f, 0.27f, Iron), (0f, 0.27f, Iron), (0.02f, 0.255f, Iron), (0.12f, 0.185f, Iron), (0.18f, 0.166f, Iron));
            for (int i = 0; i < 4; i++) Rod(Radial(i * Tau / 4f + 0.4f) * 0.145f + Y * 4.40f, Radial(i * Tau / 4f + 0.4f) * 0.20f + Y * 4.60f, 0.010f, Iron, 0.010f, 5);
            Vessel(Y * 4.58f, 16, (0f, 0.27f, Copper), (0.015f, 0.265f, Copper), (0.13f, 0.045f, Copper), (0.17f, 0.02f, Brass), (0.18f, 0f, Brass));
            Chimneys.Add(Y * 4.62f);
            // Tongs and a poker hang from the rim, on the side of the smith.
            for (int i = 0; i < 3; i++)
            {
                var pin = V(w + 0.10f, h + 0.02f, -0.10f + i * 0.17f);
                Rod(pin - X * 0.10f, pin, 0.009f, Iron, 0.009f, 5);
                if (i == 1) { Rod(pin + Y * 0.02f, pin - Y * 0.66f, 0.010f, Iron, 0.008f, 5); Ring(pin + Y * 0.045f, Vector3.right, 0.026f, 0.008f, Iron, 10); }
                else Put0(pin - Y * 0.50f, 90f, TongsPiece);
            }
            Hard(Y * 0.45f, V(2f * w + 0.18f, 0.94f, 2f * d + 0.18f));
            Hard(Y * 2.6f, V(0.62f, 2.1f, 0.62f), true);
            Halo(Y * (h + 0.30f), 1.35f, new Color(1f, 0.42f, 0.10f), 0.40f);
        }

        /// <summary>The great bellows on its trestle; the nozzle looks to the front.</summary>
        private void Bellows()
        {
            Vector2 Outline(float a)
            {
                // A drop: wide at the back, narrow at the nozzle.
                float t = a * Tau, z = Mathf.Cos(t);
                return new Vector2(Mathf.Sin(t) * 0.33f * Mathf.Pow(Mathf.Clamp01(0.58f - 0.42f * z + 0.12f * (1f - z * z)), 0.85f) * 1.25f, z * 0.52f);
            }
            Vector3 At(float a, float y, float grow, float tilt) { var p = Outline(a) * grow; return V(p.x, y + tilt * (0.52f - p.y), p.y); }
            const float low = 0.62f, lift = 0.30f;
            Color wood = Tint(Walnut, 1.25f);
            foreach (var (y, tilt, up) in new[] { (low, 0f, -1f), (low + 0.10f, lift, 1f) })
            {
                Cloth(32, 4, (a, b) => Vector3.Lerp(At(0f, y, 0f, tilt), At(a, y, 1.06f, tilt), b) + Y * (0.020f * up), (a, b) => wood);
                Cloth(32, 1, (a, b) => At(a, y, 1.06f, tilt) + Y * Mathf.Lerp(-0.022f, 0.022f, b), (a, b) => Tint(wood, 1.15f));
            }
            // Leather in folds between the boards, tacked with brass.
            Cloth(40, 18, (a, b) =>
            {
                float fold = 1f - 0.13f * Mathf.Abs(Mathf.Sin(b * Mathf.PI * 4f));
                return Vector3.Lerp(At(a, low + 0.02f, fold, 0f), At(a, low + 0.08f, fold, lift), b);
            }, (a, b) => Tint(Leather, Mathf.Abs(Mathf.Sin(b * Mathf.PI * 4f)) > 0.6f ? 0.70f : 1.10f));
            for (int i = 0; i < 22; i++) Lump(At(i / 22f, low + 0.10f, 1.065f, lift), V(0.011f, 0.011f, 0.011f), Brass, 0f, 0f, 6);
            Rod(V(0f, low + 0.03f, 0.48f), V(0f, low + 0.12f, 0.98f), 0.050f, Iron, 0.026f, 10);
            Ring(V(0f, low + 0.05f, 0.56f), Vector3.forward, 0.054f, 0.010f, Brass, 12);
            // The trestle and the pole he pulls.
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 0.30f, 0f, 0.26f), V(s * 0.22f, low - 0.02f, 0.22f), 0.035f, Timber, 0.032f, 7);
                Rod(V(s * 0.38f, 0f, -0.34f), V(s * 0.28f, low - 0.02f, -0.28f), 0.035f, Timber, 0.032f, 7);
                Rod(V(s * 0.33f, 0.22f, 0.25f), V(s * 0.345f, 0.22f, -0.31f), 0.022f, Timber, 0.022f, 6);
                Rod(V(s * 0.46f, 0f, -0.10f), V(s * 0.46f, 1.72f, -0.10f), 0.040f, Timber, 0.034f, 8);
            }
            Rod(V(-0.52f, 1.68f, -0.10f), V(0.52f, 1.68f, -0.10f), 0.036f, Walnut, 0.036f, 8);
            Rod(V(0f, 1.60f, 0.42f), V(0f, 1.88f, -0.92f), 0.028f, Timber, 0.024f, 7);
            Lash(V(0f, 1.70f, -0.10f), X, 0.045f, 4, 0.012f);
            Rod(V(0f, 1.79f, -0.46f), V(0f, low + 0.10f + lift * 0.98f, -0.46f), 0.007f, Rope, 0.007f, 5);
            Rod(V(0f, 1.87f, -0.88f), V(0f, 1.20f, -0.88f), 0.007f, Rope, 0.007f, 5);
            Rod(V(-0.08f, 1.20f, -0.88f), V(0.08f, 1.20f, -0.88f), 0.015f, Split, 0.015f, 7);
            Hard(V(0f, 0.52f, -0.02f), V(0.90f, 1.04f, 1.06f));
        }

        /// <summary>A box with bevelled edges, by its middle, size and turn.</summary>
        private void Slab(Vector3 c, Vector3 size, Color colour, float yaw = 0f)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Plank(c - q * X * (size.x * 0.5f), c + q * X * (size.x * 0.5f), size.z, size.y, colour, Y);
        }

        /// <summary>The anvil on its hooped block, the horn to the right, a glowing bar on its face.</summary>
        private void Anvil()
        {
            float top = AnvilAt.y;
            const float block = 0.50f;
            Vessel(Vector3.zero, 18, (0f, 0.315f, Walnut), (0.05f, 0.295f, Walnut), (block - 0.02f, 0.275f, Timber), (block, 0.262f, Split), (block, 0.20f, Tint(Split, 0.75f)), (block, 0.14f, Split), (block + 0.001f, 0f, Tint(Split, 0.8f)));
            foreach (var y in new[] { 0.10f, 0.40f }) Ring(Y * y, Y, 0.300f - y * 0.05f, 0.016f, Iron, 22);
            var forged = new Color(0.30f, 0.33f, 0.36f, 0.2f);
            // Foot, waist, body: cut along the length, so the horn grows out of it.
            Vector3 At(float x, float side, float y) => V(x, y, side);
            var rows = new[] { (0f, 0.185f, 0.125f), (0.055f, 0.180f, 0.120f), (0.075f, 0.130f, 0.085f), (0.135f, 0.095f, 0.062f), (0.190f, 0.120f, 0.070f), (0.222f, 0.235f, 0.082f), (top - block, 0.240f, 0.084f) };
            for (int k = 0; k + 1 < rows.Length; k++)
            {
                var (y0, x0, z0) = rows[k];
                var (y1, x1, z1) = rows[k + 1];
                for (int s = 0; s < 4; s++)
                {
                    float sx = s < 2 ? (s == 0 ? 1f : -1f) : 0f, sz = s >= 2 ? (s == 2 ? 1f : -1f) : 0f;
                    Cloth(1, 1, (u, v) =>
                    {
                        float y = block + Mathf.Lerp(y0, y1, v), hx = Mathf.Lerp(x0, x1, v), hz = Mathf.Lerp(z0, z1, v), w = 2f * u - 1f;
                        return sx != 0f ? At(sx * hx, w * hz, y) : At(w * hx, sz * hz, y);
                    }, (u, v) => forged);
                }
            }
            Slab(V(-0.03f, top - 0.012f, 0f), V(0.45f, 0.030f, 0.172f), Steel);
            // The horn, a cone with a flat back; the heel with its square hole.
            Bend(t => V(0.18f + 0.37f * t, top - 0.060f + 0.040f * t, 0f), Y, 0.045f, forged, 3, 12);
            Vector3 Horn(float u, float v) { float a = u * Tau, r = Mathf.Lerp(0.074f, 0.010f, Mathf.Pow(v, 1.15f)); return V(0.18f + 0.40f * v, top - 0.072f + 0.062f * v + Mathf.Sin(a) * r, Mathf.Cos(a) * r); }
            Cloth(18, 8, Horn, (u, v) => Tint(Steel, 0.85f));
            Slab(V(-0.30f, top - 0.024f, 0f), V(0.14f, 0.046f, 0.135f), Steel);
            Slab(V(-0.325f, top + 0.0005f, 0.012f), V(0.024f, 0.003f, 0.024f), Char);
            // What he is making: a blade still red.
            Plank(V(-0.30f, top + 0.012f, 0.050f), V(-0.02f, top + 0.012f, 0.047f), 0.050f, 0.014f, new Color(0.62f, 0.12f, 0.04f, 0.2f), Y);
            Plank(V(-0.02f, top + 0.012f, 0.047f), V(0.19f, top + 0.012f, 0.045f), 0.054f, 0.014f, new Color(1f, 0.48f, 0.10f, 0.7f), Y);
            for (int i = 0; i < 4; i++) Rod(Radial(i * Tau / 4f + 0.785f) * 0.17f + Y * block, Radial(i * Tau / 4f + 0.785f) * 0.155f + Y * (block + 0.075f), 0.012f, Iron, 0.010f, 6);
            Hard(Y * (top * 0.5f), V(0.50f, top, 0.46f));
            // The horn is iron too: whoever walks by goes round its tip, coat and all.
            Hard(V(0.46f, top - 0.10f, 0f), V(0.46f, 0.20f, 0.12f));
        }

        private void QuenchTub()
        {
            Vessel(Vector3.zero, 22, (0f, 0f, Walnut), (0f, 0.265f, Walnut), (0.25f, 0.305f, Timber), (0.52f, 0.320f, Timber), (0.56f, 0.318f, Timber), (0.56f, 0.285f, Timber), (0.46f, 0.280f, Walnut));
            foreach (var y in new[] { 0.09f, 0.45f }) Ring(Y * y, Y, 0.280f + y * 0.09f, 0.016f, Iron, 24);
            var water = new Color(0.10f, 0.20f, 0.24f, 0.2f);
            Vessel(Y * 0.47f, 22, (0f, 0.284f, water), (0.002f, 0f, Tint(water, 1.3f)));
            Put0(V(0.16f, 0.12f, 0.02f), 40f, TongsPiece, Quaternion.Euler(0f, 0f, -17f));
            Hard(Y * 0.28f, V(0.54f, 0.56f, 0.54f));
        }

        private void CoalBox()
        {
            Coffer(0.78f, 0.34f, 0.52f);
            for (int i = 0; i < 46; i++)
            {
                float t = Mathf.Sqrt((i + 0.5f) / 46f);
                Lump(V(Mathf.Cos(i * 2.4f) * t * 0.33f, 0.30f + 0.12f * (1f - t * t), Mathf.Sin(i * 2.4f) * t * 0.21f), V(Roll(0.05f, 0.075f), Roll(0.04f, 0.055f), Roll(0.045f, 0.065f)), Tint(Char, Roll(0.7f, 1.3f)), i * 49f, 0.25f, 6);
            }
            Rod(V(0.12f, 0.36f, 0.05f), V(0.36f, 1.02f, 0.18f), 0.016f, Split, 0.018f, 7);
            Plank(V(0.12f, 0.38f, 0.05f), V(0.03f, 0.17f, 0f), 0.20f, 0.012f, Iron, V(0.3f, 0f, 1f));
            Hard(Y * 0.2f, V(0.80f, 0.42f, 0.54f));
        }

        /// <summary>The bench under the open side: hammers, nails, a helm he is mending. Looks to the front.</summary>
        private void SmithBench()
        {
            const float w = 1.72f, d = 0.58f, h = 0.86f;
            for (int k = 0; k < 3; k++) Plank(V(-w * 0.5f, h, (k - 1) * d / 3f), V(w * 0.5f, h, (k - 1) * d / 3f), d / 3f - 0.005f, 0.07f, k == 1 ? Timber : Tint(Timber, 0.88f), Y);
            foreach (var x in new[] { -0.70f, 0.70f })
            {
                foreach (var z in new[] { -0.21f, 0.21f }) Plank(V(x, 0f, z), V(x, h - 0.03f, z), 0.10f, 0.09f, Walnut, X);
                Plank(V(x, 0.22f, -0.21f), V(x, 0.22f, 0.21f), 0.09f, 0.05f, Walnut, X);
            }
            Plank(V(-0.72f, 0.25f, 0f), V(0.72f, 0.25f, 0f), 0.44f, 0.03f, Timber, Y);
            const float top = h + 0.036f;
            // A helm, a gauntlet laid flat, a dagger waiting for its handle.
            Put0(V(0.50f, top, -0.05f), 160f, () =>
            {
                Vessel(Vector3.zero, 20, (0f, 0.118f, Steel), (0.012f, 0.124f, Brass), (0.032f, 0.122f, Brass), (0.034f, 0.116f, Steel), (0.10f, 0.122f, Steel), (0.17f, 0.104f, Steel), (0.215f, 0.062f, Steel), (0.232f, 0f, Steel));
                Plank(V(0f, 0.01f, 0.122f), V(0f, 0.150f, 0.128f), 0.030f, 0.010f, Brass, Vector3.forward);
                Bend(t => V(0f, 0.10f + 0.150f * Mathf.Sin(t * Mathf.PI), 0.128f * Mathf.Cos(t * Mathf.PI)), X, 0.010f, Brass, 14, 6);
                for (int s = -1; s <= 1; s += 2) Lump(V(s * 0.045f, 0.075f, 0.112f), V(0.026f, 0.011f, 0.012f), Char, 0f, 0f, 8);
            });
            Put0(V(-0.10f, top + 0.012f, 0.02f), 0f, () => Blade(V(-0.18f, 0f, 0f), X, Y, 0.30f, 0.022f, 0.005f, Steel, Split));
            Put0(V(-0.52f, top + 0.022f, 0.10f), 62f, () => Put0(Vector3.zero, 0f, HammerPiece, Quaternion.Euler(0f, 0f, 90f)));
            Put0(V(-0.60f, top + 0.018f, -0.14f), 100f, () => Put0(Vector3.zero, 0f, HammerPiece, Quaternion.Euler(0f, 0f, 90f)));
            for (int i = 0; i < 14; i++) Rod(V(0.10f, top + 0.006f, -0.17f) + Radial(i * 2.4f) * 0.014f * Mathf.Sqrt(i), V(0.10f, top + 0.006f, -0.17f) + Radial(i * 2.4f) * (0.014f * Mathf.Sqrt(i) + 0.045f), 0.003f, Iron, 0.0015f, 4);
            Candle(V(0.22f, top, -0.17f), 0.09f);
            // Ingots stacked below, a coil of chain.
            for (int k = 0; k < 6; k++) Slab(V(-0.45f + (k % 3) * 0.115f + (k / 3) * 0.05f, 0.29f + (k / 3) * 0.052f, 0f), V(0.095f, 0.048f, 0.26f), k == 4 ? Copper : Iron);
            for (int k = 0; k < 16; k++) Ring(V(0.42f, 0.285f + 0.006f * (k % 5), 0f) + Radial(k * 0.79f) * (0.095f + 0.004f * k * 0.5f), k % 2 == 0 ? Y : Radial(k * 0.79f), 0.022f, 0.0055f, Iron, 10);
            Hard(Y * (h * 0.5f), V(w, h + 0.07f, d));
        }

        /// <summary>A blade with its guard, grip and pommel. root: the guard; dir: to the point; flat: which way its face looks.</summary>
        private void Blade(Vector3 root, Vector3 dir, Vector3 flat, float length, float half, float thick, Color steel, Color grip, float guard = 0f, Color? trim = null)
        {
            var side = Vector3.Cross(dir, flat).normalized;
            var metal = trim ?? Brass;
            for (int s = -1; s <= 1; s += 2)
                Cloth(4, 14, (u, v) =>
                {
                    // Straight, then a long point; a groove runs down the middle.
                    float w = 2f * u - 1f, taper = v < 0.80f ? Mathf.Lerp(1f, 0.82f, v / 0.80f) : 0.82f * Mathf.Sqrt(Mathf.Max(0f, 1f - (v - 0.80f) / 0.20f));
                    float ridge = Mathf.Abs(w) > 0.99f ? 0f : Mathf.Abs(w) > 0.4f ? 1f : v < 0.62f ? 0.45f : 1f;
                    return root + dir * (length * v) + side * (half * taper * w) + flat * (s * thick * ridge * Mathf.Min(1f, taper * 1.6f));
                }, (u, v) => Tint(steel, Mathf.Abs(u - 0.5f) > 0.4f ? 1.30f : Mathf.Abs(u - 0.5f) < 0.1f && v < 0.62f ? 0.72f : 1f));
            float reach = guard > 0f ? guard : half * 2.7f, hold = guard > 0f ? 0.30f : 0.125f, fat = Mathf.Max(half * 0.34f, 0.011f);
            Bend(t => root + side * ((2f * t - 1f) * reach) + dir * (reach * 0.16f * (2f * t - 1f) * (2f * t - 1f)), flat, fat, metal, 12, 8);
            for (int s = -1; s <= 1; s += 2) Lump(root + side * (s * reach) + dir * (reach * 0.16f), Vector3.one * (fat * 1.5f), metal, 0f, 0f, 9);
            Rod(root, root - dir * hold, fat * 1.05f, grip, fat * 0.95f, 9);
            for (int k = 0; k < 7; k++) Ring(root - dir * (hold * (k + 0.7f) / 7.4f), dir, fat * 1.08f, fat * 0.16f, Tint(grip, 0.55f), 9);
            Lump(root - dir * (hold + fat * 1.2f), Vector3.one * (fat * 1.9f), metal, 0f, 0f, 12);
        }

        /// <summary>Arms ready for whoever will carry them, standing in a rack against the wall (its back at z = 0).</summary>
        private void WeaponRack()
        {
            foreach (var x in new[] { -0.86f, 0.86f }) Plank(V(x, 0f, 0.05f), V(x, 1.92f, 0.05f), 0.08f, 0.09f, Walnut, X);
            Plank(V(-0.90f, 0.14f, 0.20f), V(0.90f, 0.14f, 0.20f), 0.34f, 0.05f, Walnut, Y);
            Plank(V(-0.90f, 1.12f, 0.12f), V(0.90f, 1.12f, 0.12f), 0.11f, 0.045f, Timber, Y);
            Plank(V(-0.90f, 1.72f, 0.09f), V(0.90f, 1.72f, 0.09f), 0.09f, 0.045f, Timber, Y);
            // Three swords of different make, point down; two spears and an axe.
            var grips = new[] { Leather, Finish(Indigo, 0.3f), Finish(Brick, 0.3f) };
            for (int k = 0; k < 3; k++)
            {
                var root = V(-0.66f + k * 0.27f, 1.19f - k * 0.05f, 0.215f);
                Blade(root, V(0f, -1f, -0.02f).normalized, Vector3.forward, 0.96f - k * 0.05f, 0.032f + 0.006f * k, 0.007f, Steel, grips[k], 0f, k == 1 ? Silver : Brass);
            }
            for (int k = 0; k < 2; k++)
            {
                float x = 0.22f + k * 0.19f, tall = 2.02f + k * 0.10f;
                Rod(V(x, 0.17f, 0.24f), V(x, tall, 0.15f), 0.016f, Timber, 0.014f, 8);
                Blade(V(x, tall, 0.15f), Y, Vector3.forward, 0.26f, 0.034f, 0.008f, Steel, Timber);
                Lash(V(x, tall - 0.06f, 0.152f), Y, 0.018f, 5, 0.007f);
            }
            Rod(V(0.66f, 0.17f, 0.24f), V(0.66f, 1.62f, 0.16f), 0.019f, Timber, 0.017f, 8);
            for (int s = -1; s <= 1; s += 2)
                Cloth(8, 5, (u, v) =>
                {
                    float b = 2f * v - 1f;
                    return V(0.66f + s * (0.012f + u * 0.150f - 0.030f * u * b * b), 1.50f + b * (0.045f + 0.085f * u * u), 0.166f);
                }, (u, v) => Tint(Steel, u > 0.8f ? 1.25f : 0.9f));
            Rod(V(0.66f, 1.42f, 0.165f), V(0.66f, 1.58f, 0.165f), 0.028f, Iron, 0.028f, 8);
            Hard(V(0f, 0.95f, 0.18f), V(1.84f, 1.9f, 0.38f), true);
        }

        /// <summary>A round shield lying face up: boards, an iron rim and a boss.</summary>
        private void RoundShield(float r)
        {
            var paint = new Color(0.30f, 0.52f, 0.70f, 0f);
            Vessel(Vector3.zero, 36, (0f, r, Iron), (0.012f, r * 1.02f, Iron), (0.022f, r * 0.99f, Iron), (0.024f, r * 0.93f, Iron), (0.026f, r * 0.92f, paint), (0.045f, r * 0.62f, paint), (0.046f, r * 0.61f, Finish(Moonlit, 0f)), (0.050f, r * 0.54f, Finish(Moonlit, 0f)),
                (0.051f, r * 0.53f, paint), (0.060f, r * 0.27f, paint), (0.062f, r * 0.26f, Iron), (0.085f, r * 0.21f, Steel), (0.105f, r * 0.11f, Steel), (0.112f, 0f, Steel));
            for (int i = 0; i < 12; i++) Lump(Radial(i * Tau / 12f) * (r * 0.955f) + Y * 0.024f, Vector3.one * 0.010f, Brass, 0f, 0f, 6);
        }

        private void Horseshoe(float r)
        {
            Bend(t => V(Mathf.Sin((t - 0.5f) * 4.7f) * r, -Mathf.Cos((t - 0.5f) * 4.7f) * r * 1.12f, 0.008f), Vector3.forward, r * 0.17f, Iron, 14, 6);
        }

        /// <summary>A wheel of sandstone on its frame, with the crank and the little can that wets it.</summary>
        private void Grindstone()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 0.15f, 0f, -0.42f), V(s * 0.13f, 0.62f, 0f), 0.032f, Timber, 0.030f, 7);
                Rod(V(s * 0.15f, 0f, 0.42f), V(s * 0.13f, 0.62f, 0f), 0.032f, Timber, 0.030f, 7);
                Rod(V(s * 0.145f, 0.20f, -0.30f), V(s * 0.145f, 0.20f, 0.30f), 0.020f, Timber, 0.020f, 6);
            }
            var sand = new Color(0.62f, 0.53f, 0.42f, 0.335f);
            Put0(V(-0.052f, 0.62f, 0f), 0f, () => Vessel(Vector3.zero, 34, (0f, 0f, sand), (0f, 0.315f, sand), (0.008f, 0.330f, sand), (0.096f, 0.330f, sand), (0.104f, 0.315f, sand), (0.104f, 0f, sand)), Quaternion.Euler(0f, 0f, -90f));
            Rod(V(-0.20f, 0.62f, 0f), V(0.24f, 0.62f, 0f), 0.017f, Iron, 0.017f, 8);
            Rod(V(0.235f, 0.62f, 0f), V(0.235f, 0.44f, 0.08f), 0.013f, Iron, 0.013f, 6);
            Rod(V(0.235f, 0.44f, 0.08f), V(0.36f, 0.44f, 0.08f), 0.017f, Split, 0.015f, 7);
            Hard(Y * 0.46f, V(0.32f, 0.92f, 0.70f));
        }

        /// <summary>The sign over the entrance: a board on chains with an anvil and a sword of iron. Hangs from y = 0.</summary>
        private void SmithSign()
        {
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 4; k++) Ring(V(s * 0.44f, -0.03f - k * 0.045f, 0f), k % 2 == 0 ? X : Vector3.forward, 0.026f, 0.006f, Iron, 10);
            var board = Finish(new Color(0.20f, 0.33f, 0.44f), 0f);
            for (int k = 0; k < 2; k++) Plank(V(-0.62f, -0.29f - k * 0.19f, 0f), V(0.62f, -0.29f - k * 0.19f, 0f), 0.187f, 0.045f, board, Vector3.forward);
            foreach (var y in new[] { -0.19f, -0.585f }) Plank(V(-0.65f, y, 0f), V(0.65f, y, 0f), 0.045f, 0.060f, Walnut, Vector3.forward);
            foreach (var x in new[] { -0.64f, 0.64f }) Plank(V(x, -0.19f, 0f), V(x, -0.585f, 0f), 0.045f, 0.060f, Walnut, Vector3.forward);
            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * 0.030f;
                foreach (var (y, a, b, thick) in new[] { (-0.330f, -0.17f, 0.15f, 0.050f), (-0.375f, -0.10f, 0.10f, 0.040f), (-0.420f, -0.060f, 0.060f, 0.055f), (-0.470f, -0.105f, 0.105f, 0.045f) })
                    Plank(V(a, y, z), V(b, y, z), thick, 0.018f, Steel, Vector3.forward * s);
                Rod(V(0.14f, -0.335f, z), V(0.27f, -0.318f, z), 0.021f, Steel, 0.004f, 7);
                for (int q = -1; q <= 1; q += 2) Lump(V(q * 0.46f, -0.385f, z), V(0.045f, 0.045f, 0.012f), Brass, 0f, 0f, 10);
            }
        }
    }
}
