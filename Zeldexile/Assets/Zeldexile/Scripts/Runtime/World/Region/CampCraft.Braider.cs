using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>What is inside the tent of Chiquinha: the head of wood with the braid she works on, the stool and the mirror of
    /// whoever has the hair done, her table of ribbons and combs, and her bed. The tent itself is BraiderTent.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>Half the width between the canvas walls, half the depth, and how high the walls and the ridge are.</summary>
        internal const float BraidWide = 1.40f, BraidDeep = 1.28f, BraidWall = 2.05f, BraidRidge = 2.80f;

        internal void BraiderGoods()
        {
            const float w = BraidWide, d = BraidDeep;
            // The floor is the canvas of the model; on it, a rug in the colours of the tent.
            void Lay(float x, float z, float y, Color dye) => Fabric(10, 12, (u, v) => V(0.52f + (u - 0.5f) * x, y + 0.002f * Mathf.Sin(u * 12f + v * 8f), 0.52f + (v - 0.5f) * z), Finish(dye, 0.1f));
            Lay(1.16f, 1.36f, 0.052f, Mustard);
            Lay(1.04f, 1.24f, 0.057f, Teal);
            for (int k = -1; k <= 1; k++)
                foreach (var (size, y, dye) in new[] { (0.30f, 0.062f, Mustard), (0.20f, 0.067f, Brick), (0.09f, 0.072f, Cream) })
                {
                    float z = 0.52f + k * 0.38f;
                    Fabric(4, 4, (u, v) => V(0.52f + (u - v) * size, y, z + (u + v - 1f) * size * 0.60f), Finish(dye, 0.1f));
                }

            Put0(V(-0.76f, -0.10f, -0.22f), 0f, () => Bed(Finish(Mustard, 0.6f)));
            Put0(V(Encampment.BraidStool.right, 0.03f, Encampment.BraidStool.front), 0f, () =>
            {
                Stool();
                Cushion(V(0f, 0.505f, 0f), 0.165f, 0.165f, 0.040f, Finish(Brick, 0.1f), Finish(Mustard, 0.1f));
            });
            // She stands three quarters to the open side: with the head between her and whoever comes, her face would not be seen.
            float turn = Encampment.BraidTurn * Mathf.Deg2Rad;
            Put0(V(Encampment.Braiding.right + Mathf.Sin(turn) * Encampment.BraidReach, 0.03f, Encampment.Braiding.front + Mathf.Cos(turn) * Encampment.BraidReach), Encampment.BraidTurn, WoodenHead);
            Put0(V(1.14f, 0.03f, -0.52f), -90f, RibbonTable);
            // By the stool, turned a little to the open side: whoever comes sees the glass and not its back.
            Put0(V(1.15f, 0.03f, 0.84f), 292f, StandingMirror);
            // Ribbons and finished braids on a cord along the back.
            Line(V(-w + 0.06f, 1.86f, -d + 0.10f), V(w - 0.06f, 1.86f, -d + 0.10f), 0.10f, 0.007f, 14);
            Fine(() =>
            {
                var dyes = new[] { Brick, Mustard, Teal, Rose, Plum, Cream };
                for (int k = 0; k < 13; k++)
                {
                    float x = -1.20f + k * 0.20f, top = 1.86f - 0.10f * (1f - Mathf.Pow(x / (w - 0.06f), 2f)), fall = 0.36f + 0.13f * Mathf.Abs(Mathf.Sin(k * 2.3f));
                    var pin = V(x, top, -d + 0.10f);
                    if (k % 3 == 1) { Plaited(pin, pin - Y * (fall + 0.10f), 0.017f, k % 2 == 0 ? Raven : Nut, 7); Tie(pin - Y * (fall + 0.10f), dyes[k % 6]); continue; }
                    var dye = dyes[k % 6];
                    for (int s = -1; s <= 1; s += 2) Cloth(1, 7, (u, v) => pin + V(s * 0.016f + (u - 0.5f) * 0.032f + 0.012f * Mathf.Sin(v * 6f + k), -v * fall * (s < 0 ? 1f : 0.82f), 0.012f * Mathf.Sin(v * 8f + k)), (u, v) => dye, (u, v) => v * 0.35f);
                }
            });
            // The lamp under the ridge.
            Rod(V(0.10f, BraidRidge - 0.06f, 0f), V(0.10f, 2.44f, 0f), 0.005f, Rope, 0.005f, 4);
            Put0(V(0.10f, 1.98f, 0f), 0f, LampBody);

            // What stops a body and the view: the canvas of the model.
            for (int s = -1; s <= 1; s += 2)
            {
                Hard(V(s * (w + 0.04f), BraidWall * 0.5f, 0f), V(0.12f, BraidWall, d * 2f + 0.20f));
                float run = d + 0.10f, slope = Mathf.Sqrt(run * run + (BraidRidge - BraidWall) * (BraidRidge - BraidWall));
                Blocks.Add(new Block { Centre = V(0f, (BraidRidge + BraidWall) * 0.5f, s * run * 0.5f), Size = V(w * 2f + 0.3f, 0.05f, slope), Turn = Quaternion.Euler(s * Mathf.Atan2(BraidRidge - BraidWall, run) * Mathf.Rad2Deg, 0f, 0f) });
            }
            Hard(V(0f, BraidWall * 0.5f, -d - 0.05f), V(w * 2f, BraidWall, 0.10f));
        }

        /// <summary>Three strands that pass one over the other from a to b.</summary>
        private void Plaited(Vector3 a, Vector3 b, float r, Color hair, int turns)
        {
            var along = (b - a).normalized;
            var side = Vector3.Cross(along, Vector3.forward).normalized;
            var front = Vector3.Cross(side, along);
            for (int k = 0; k < 3; k++)
            {
                float phase = k * Tau / 3f;
                Bend(t =>
                {
                    float p = t * turns * Tau * 0.5f + phase, thin = Mathf.Lerp(1f, 0.62f, t);
                    return Vector3.Lerp(a, b, t) + side * (r * 0.95f * thin * Mathf.Sin(p)) + front * (r * 0.60f * thin * Mathf.Sin(2f * p));
                }, front, r * 0.72f, Tint(hair, 0.90f + 0.14f * k), turns * 7, 6);
            }
        }

        /// <summary>A ribbon tied at the end of a braid: two loops and two tails, and what is left of the hair.</summary>
        private void Tie(Vector3 p, Color dye)
        {
            Lump(p, V(0.017f, 0.013f, 0.017f), dye, 0f, 0.05f, 8);
            for (int s = -1; s <= 1; s += 2)
            {
                Bend(t => p + V(s * 0.040f * Mathf.Sin(t * Mathf.PI), 0.020f * Mathf.Sin(t * Tau) + 0.004f, 0.010f), Vector3.forward, 0.006f, dye, 10, 5);
                Cloth(1, 4, (u, v) => p + V(s * (0.008f + 0.030f * v) + (u - 0.5f) * 0.018f, -0.085f * v, 0.012f), (u, v) => dye, (u, v) => v * 0.3f);
            }
            Rod(p, p - Y * 0.065f, 0.010f, Raven, 0.003f, 7);
        }

        /// <summary>A turned head on a pole, with hair for practice: it looks to +z and the braid falls behind, to whoever works on it.</summary>
        private void WoodenHead()
        {
            for (int k = 0; k < 3; k++) Rod(Radial(k * Tau / 3f + 0.5f) * 0.20f + Y * 0.02f, Y * 0.20f, 0.020f, Walnut, 0.018f, 7);
            Vessel(Vector3.zero, 20, (0.14f, 0f, Walnut), (0.14f, 0.030f, Walnut), (0.22f, 0.034f, Timber), (0.25f, 0.024f, Timber), (0.70f, 0.021f, Timber), (0.72f, 0.034f, Walnut), (0.76f, 0.034f, Walnut), (0.78f, 0.022f, Timber),
                (1.10f, 0.024f, Timber), (1.12f, 0.062f, Split), (1.15f, 0.066f, Split), (1.19f, 0.044f, Split), (1.24f, 0.042f, Split), (1.27f, 0f, Split));
            Lump(V(0f, 1.345f, 0.012f), V(0.076f, 0.112f, 0.092f), Split, 0f, 0f, 34);
            Lump(V(0f, 1.325f, 0.100f), V(0.012f, 0.022f, 0.016f), Split, 0f, 0f, 8);
            var hair = new Color(0.17f, 0.095f, 0.065f, 0.3f);
            Lump(V(0f, 1.372f, -0.014f), V(0.088f, 0.104f, 0.092f), hair, 0f, 0f, 34);
            // Rows combed back from the brow to the nape.
            for (int k = -4; k <= 4; k++)
            {
                float a = k * 0.30f;
                Bend(t =>
                {
                    float up = Mathf.Lerp(0.42f, 3.0f, t), close = 1f - 0.72f * t * t;
                    return V(0.091f * Mathf.Sin(a) * close, 1.372f + 0.107f * Mathf.Sin(up) * Mathf.Cos(a * 0.75f), -0.014f + 0.095f * Mathf.Cos(up));
                }, X, 0.012f, Tint(hair, k % 2 == 0 ? 1.35f : 1.0f), 30, 10);
            }
            Lump(V(0f, 1.300f, -0.104f), V(0.026f, 0.022f, 0.022f), Mustard, 0f, 0.05f, 10);
            Plaited(V(0f, 1.300f, -0.108f), V(0f, 0.930f, 0f - 0.030f), 0.026f, hair, 11);
            Tie(V(0f, 0.925f, -0.030f), Teal);
            Hard(Y * 0.70f, V(0.15f, 1.40f, 0.15f));
        }

        /// <summary>A tall glass in a frame that leans on two feet; it looks to +z.</summary>
        private void StandingMirror()
        {
            const float rx = 0.27f, ry = 0.60f, at = 0.92f;
            var glass = new Color(0.63f, 0.76f, 0.80f, 0.2f);
            Put0(V(0f, at, 0f), 0f, () =>
            {
                // In rows and not in rings: rings of light on the glass made a target of it.
                Cloth(8, 30, (u, v) => { float y = Mathf.Sin((v - 0.5f) * Mathf.PI); return V((u * 2f - 1f) * rx * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), y * ry, 0.004f); }, (u, v) => Tint(glass, 0.92f + 0.16f * v));
                Cloth(36, 2, (a, b) => V(Mathf.Cos(a * Tau) * (rx + 0.02f) * b, Mathf.Sin(a * Tau) * (ry + 0.02f) * b, -0.016f), (a, b) => Timber);
                // Two strokes of light across it.
                foreach (var (x, wide) in new[] { (-0.05f, 0.050f), (0.045f, 0.018f) })
                    Cloth(1, 6, (u, v) => V(x + (u - 0.5f) * wide + (v - 0.5f) * 0.20f, (v - 0.5f) * 0.62f, 0.008f), (u, v) => Tint(glass, 1.28f));
                Bend(t => V(Mathf.Cos(t * Tau) * rx, Mathf.Sin(t * Tau) * ry, 0f), Vector3.forward, 0.026f, Walnut, 44, 8);
                Bend(t => V(Mathf.Cos(t * Tau) * (rx - 0.020f), Mathf.Sin(t * Tau) * (ry - 0.020f), 0.012f), Vector3.forward, 0.008f, Finish(Gilt, 0.2f), 44, 6);
                Lump(V(0f, ry + 0.035f, 0f), V(0.060f, 0.040f, 0.026f), Timber, 0f, 0.02f, 12);
                for (int s = -1; s <= 1; s += 2) Lump(V(s * (rx + 0.030f), 0f, 0f), V(0.020f, 0.020f, 0.020f), Brass, 0f, 0f, 8);
            }, Quaternion.Euler(-6f, 0f, 0f));
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * (rx + 0.050f), 0.05f, 0f), V(s * (rx + 0.050f), at + 0.10f, 0f), 0.022f, Timber, 0.018f, 8);
                Lump(V(s * (rx + 0.050f), at + 0.125f, 0f), V(0.026f, 0.030f, 0.026f), Walnut, 0f, 0f, 8);
                Bend(t => V(s * (rx + 0.050f), 0.03f + 0.055f * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(-0.24f, 0.24f, t)), X, 0.022f, Walnut, 12, 7);
            }
            Rod(V(-rx - 0.05f, 0.20f, 0f), V(rx + 0.05f, 0.20f, 0f), 0.016f, Timber, -1f, 7);
            // Somebody tied a ribbon to it.
            Put0(V(-rx - 0.05f, at + 0.06f, 0.024f), 0f, () => { Fine(() => { for (int s = -1; s <= 1; s += 2) Cloth(1, 6, (u, v) => V(s * 0.025f * v + (u - 0.5f) * 0.026f, -0.26f * v, 0.010f * Mathf.Sin(v * 7f + s)), (u, v) => s < 0 ? Brick : Mustard, (u, v) => v * 0.6f); }); });
            Hard(V(0f, 0.80f, 0f), V(0.68f, 1.60f, 0.16f), true);
        }

        /// <summary>A narrow table against the canvas: reels of ribbon, combs in a mug, a bowl of beads, pots of oil. It looks to +z.</summary>
        private void RibbonTable()
        {
            const float half = 0.46f, deep = 0.19f, top = 0.80f;
            foreach (var x in new[] { -half + 0.05f, half - 0.05f })
                foreach (var z in new[] { -deep + 0.04f, deep - 0.04f }) Rod(V(x, 0f, z), V(x, top - 0.02f, z), 0.021f, Walnut, 0.024f, 7);
            for (int k = -1; k <= 1; k++) Plank(V(-half, top, k * 0.125f), V(half, top, k * 0.125f), 0.120f, 0.028f, Tint(Timber, 1f + 0.08f * k), Y);
            Plank(V(-half + 0.05f, 0.26f, 0f), V(half - 0.05f, 0.26f, 0f), 0.30f, 0.022f, Timber, Y);
            // A runner over the front.
            Cloth(4, 10, (u, v) => { float z = Mathf.Lerp(-deep, deep + 0.24f, v), over = Mathf.Max(0f, z - deep - 0.012f); return V((u - 0.5f) * 0.34f, top + 0.019f - over, z - over); }, (u, v) => v > 0.88f ? Mustard : Teal);
            Fine(() =>
            {
                var dyes = new[] { Brick, Mustard, Teal, Rose, Plum };
                for (int k = 0; k < 5; k++)
                {
                    var p = V(-0.38f + (k % 3) * 0.085f, top + 0.016f, k < 3 ? -0.10f : 0.005f);
                    var dye = Finish(dyes[k], 0.1f);
                    Vessel(p, 14, (0f, 0f, Split), (0f, 0.036f, Split), (0.008f, 0.036f, Split), (0.009f, 0.030f, dye), (0.046f, 0.030f, dye), (0.047f, 0.036f, Split), (0.055f, 0.036f, Split), (0.055f, 0f, Split));
                    if (k == 4) Cloth(1, 8, (u, v) => p + V(0.030f + 0.16f * v, 0.010f + 0.030f * (1f - v) * (1f - v), (u - 0.5f) * 0.030f + 0.030f * Mathf.Sin(v * 5f)), (u, v) => dye);
                }
                // Combs standing in a mug of clay, and one lying.
                var cup = V(0.10f, top + 0.016f, -0.09f);
                Vessel(cup, 14, (0f, 0f, Clay), (0f, 0.040f, Clay), (0.095f, 0.047f, Clay), (0.100f, 0.044f, Tint(Clay, 1.2f)), (0.090f, 0.040f, Tint(Clay, 0.6f)), (0.02f, 0.034f, Char), (0.02f, 0f, Char));
                for (int k = 0; k < 3; k++) Put0(cup + V((k - 1) * 0.016f, 0.05f, 0.008f * k), 0f, () => Comb(0.13f + 0.02f * k, k == 1 ? Split : Walnut), Quaternion.Euler(6f - 7f * k, k * 38f, (k - 1) * 12f));
                Put0(V(-0.02f, top + 0.030f, 0.105f), 0f, () => Comb(0.15f, Timber), Quaternion.Euler(90f, 24f, 0f));
                // Beads in a bowl, and the oils.
                var bowl = V(0.25f, top + 0.016f, 0.05f);
                Vessel(bowl, 16, (0f, 0f, Split), (0f, 0.030f, Split), (0.040f, 0.066f, Split), (0.044f, 0.063f, Tint(Split, 1.15f)), (0.026f, 0.050f, Tint(Split, 0.7f)), (0.024f, 0f, Tint(Split, 0.7f)));
                for (int k = 0; k < 15; k++) Lump(bowl + Radial(k * 2.4f) * (0.011f * Mathf.Sqrt(k)) + Y * (0.036f - 0.0006f * k), V(0.0085f, 0.0085f, 0.0085f), Finish(dyes[k * 3 % 5], 0.3f), 0f, 0f, 7);
                Flagon(V(0.36f, top + 0.016f, -0.10f), Amber, 0.62f);
                Jar(V(0.27f, top + 0.016f, -0.11f), Peacock, 0.70f);
            });
            // Folded cloths and a basket of hair under it.
            for (int k = 0; k < 3; k++) Plank(V(-0.36f, 0.295f + k * 0.045f, 0f), V(-0.10f, 0.295f + k * 0.045f, 0f), 0.22f - 0.02f * k, 0.042f, new[] { Finish(Cream, 0.1f), Finish(Mustard, 0.1f), Finish(Rose, 0.1f) }[k], Y);
            Vessel(V(0.20f, 0.272f, 0f), 16, (0f, 0f, Wicker), (0f, 0.095f, Wicker), (0.14f, 0.120f, Wicker), (0.150f, 0.126f, Tint(Wicker, 1.1f)), (0.155f, 0.112f, Wicker), (0.10f, 0.105f, Tint(Wicker, 0.5f)), (0.10f, 0f, Tint(Wicker, 0.5f)));
            Fine(() => { for (int k = 0; k < 4; k++) { var p = V(0.20f, 0.395f, 0f) + Radial(k * 1.6f) * 0.045f; Bend(t => p + Radial(k * 1.6f + t * 5f) * 0.042f + Y * (0.012f * k), Y, 0.015f, k % 2 == 0 ? Raven : Nut, 14, 6); } });
            Hard(Y * (top * 0.5f), V(half * 2f, top, deep * 2f));
        }

        /// <summary>A wooden comb standing on its teeth: the back is up.</summary>
        private void Comb(float tall, Color wood)
        {
            float wide = tall * 0.42f, back = tall * 0.42f;
            Plank(V(-wide, tall - back * 0.5f, 0f), V(wide, tall - back * 0.5f, 0f), back, 0.007f, wood, Vector3.forward);
            for (int k = 0; k < 9; k++) { float x = Mathf.Lerp(-wide + 0.004f, wide - 0.004f, k / 8f); Rod(V(x, tall - back, 0f), V(x, 0f, 0f), 0.0026f, wood, 0.0014f, 4); }
        }
    }
}
