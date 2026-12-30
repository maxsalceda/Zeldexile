using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The tent of the hero: a wall tent of pale canvas with the fire of the camp sewn over its door, a bed, a few
    /// things of the road and room for the chest.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>Half the width between its walls, half its depth, and how high the walls and the ridge are.</summary>
        internal const float HeroWide = 2.15f, HeroDeep = 2.30f, HeroWall = 1.55f, HeroRidge = 2.95f;
        internal const float HeroFloor = 0.045f;
        private const float HeroEave = 1.42f, HeroOver = HeroWide + 0.30f, HeroDoor = 0.80f;
        /// <summary>Where the chest stands and where one gets into bed, in the axes of the tent.</summary>
        internal static readonly Vector3 HeroChestAt = V(1.20f, 0f, -1.66f), HeroBedside = V(-1.02f, 0f, -0.95f);
        internal const float HeroChestYaw = -10f;

        internal void HeroTent()
        {
            const float w = HeroWide, d = HeroDeep, h = HeroRidge, over = HeroOver, eave = d + 0.24f;
            var cord = Finish(Gilt, 0.1f);
            var canvas = Tint(Cream, 1.02f);
            Vector3 Roof(float u, float v)
            {
                float e = Mathf.Abs(2f * u - 1f), side = Mathf.Sign(2f * u - 1f);
                float sag = Mathf.Sin(Mathf.PI * e) * (0.045f + 0.045f * Mathf.Sin(Mathf.PI * v)) + 0.012f * Mathf.Sin(v * 19f) * e * e;
                return V(side * e * over, Mathf.Lerp(h, HeroEave, e) - sag, (2f * v - 1f) * eave);
            }
            float Top(float x)
            {
                float e = Mathf.Abs(x) / over;
                return Mathf.Lerp(h, HeroEave, e) - Mathf.Sin(Mathf.PI * e) * 0.052f - 0.012f;
            }

            // The roof: teal along the eaves and the ridge, gold between the dyes.
            foreach (var (from, to, dye) in new[] { (0f, 0.050f, Teal), (0.050f, 0.062f, Gilt), (0.062f, 0.440f, canvas), (0.440f, 0.450f, Gilt), (0.450f, 0.550f, Teal), (0.550f, 0.560f, Gilt), (0.560f, 0.938f, canvas), (0.938f, 0.950f, Gilt), (0.950f, 1f, Teal) })
                Cloth(Mathf.Max(2, Mathf.RoundToInt((to - from) * 34f)), 18, (u, v) => Roof(Mathf.Lerp(from, to, u), v), (u, v) => dye,
                    (u, v) => 0.16f * Mathf.Sin(Mathf.PI * v) * Mathf.Sin(Mathf.PI * Mathf.Abs(2f * Mathf.Lerp(from, to, u) - 1f)));
            // Scallops all around its edge.
            for (int s = -1; s <= 1; s += 2)
            {
                Cloth(72, 3, (u, v) => { var p = Roof(s < 0 ? 0f : 1f, u); return V(p.x + s * 0.012f, p.y - v * (0.11f + 0.060f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f))), p.z); }, (u, v) => Teal, (u, v) => v * 0.22f);
                Bend(t => Roof(s < 0 ? 0f : 1f, t) + V(s * 0.016f, 0f, 0f), Y, 0.013f, cord, 18, 6);
                Cloth(84, 3, (u, v) => { var p = Roof(u, s < 0 ? 0f : 1f); return V(p.x, p.y - v * (0.10f + 0.055f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 12f))), p.z + s * 0.012f); }, (u, v) => Teal, (u, v) => v * 0.16f);
                Bend(t => Roof(t, s < 0 ? 0f : 1f) + V(0f, 0f, s * 0.016f), Vector3.forward, 0.013f, cord, 40, 6);
            }

            // Walls: a teal foot, a gold seam, canvas up to the roof. "at" takes the run and the height.
            void Wall(int cols, Func<float, float, Vector3> at, Func<float, float> top, float foot)
            {
                Cloth(cols, 2, (u, v) => at(u, foot + v * 0.25f), (u, v) => Teal);
                Cloth(cols, 1, (u, v) => at(u, foot + 0.25f + v * 0.03f), (u, v) => Gilt);
                Cloth(cols, 9, (u, v) => at(u, Mathf.Lerp(foot + 0.28f, top(u), v)), (u, v) => canvas);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Wall(26, (u, y) =>
                {
                    float z = Mathf.Lerp(-d, d, u), full = Mathf.Sin(Mathf.PI * Mathf.Clamp01(y / HeroWall)) * Mathf.Abs(Mathf.Sin(u * Tau));
                    return V(s * (w + 0.050f * full), y, z);
                }, u => Top(w), -0.04f);
                Wall(12, (u, y) => V(s * Mathf.Lerp(HeroDoor, w, u), y, d + 0.030f * Mathf.Sin(u * 8f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(y / 1.9f))), u => Top(Mathf.Lerp(HeroDoor, w, u)), 0.01f);
            }
            Wall(30, (u, y) => V((2f * u - 1f) * w, y, -d - 0.045f * Mathf.Abs(Mathf.Sin(u * Tau)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(y / 2f))), u => Top((2f * u - 1f) * w), 0.01f);
            // Over the door, and the fire of the camp on it.
            float Lintel(float x) => 2.13f - 0.13f * x * x / (HeroDoor * HeroDoor);
            Cloth(16, 5, (u, v) => { float x = (2f * u - 1f) * HeroDoor; return V(x, Mathf.Lerp(Lintel(x), Top(x), v), d); }, (u, v) => canvas);
            Bend(t => { float x = (2f * t - 1f) * HeroDoor; return V(x, Lintel(x), d + 0.004f); }, Vector3.forward, 0.012f, cord, 16, 6);
            Crest(V(0f, 2.50f, d + 0.012f), 0.225f);

            // The two halves of the door, open and tied to the sides.
            for (int s = -1; s <= 1; s += 2)
            {
                float Waist(float v) => 1f - 0.60f * Mathf.Exp(-Mathf.Pow((v - 0.56f) / 0.15f, 2f));
                Vector3 Flap(float u, float v)
                {
                    float g = Waist(v), x = HeroDoor - 0.03f + 0.46f * (u * g + (1f - g) * 0.45f);
                    float fold = Mathf.Sin(u * 24f + 0.8f * Mathf.Sin(v * 3f)) * 0.034f * Mathf.Lerp(0.35f, 1f, v);
                    return V(s * x, Mathf.Lerp(Mathf.Min(2.06f, Top(x) - 0.10f), 0.05f, v), d + 0.105f + fold);
                }
                foreach (var (from, to, dye, cols) in new[] { (0f, 0.14f, Teal, 5), (0.14f, 0.18f, Gilt, 2), (0.18f, 1f, canvas, 24) })
                    Cloth(cols, 16, (u, v) => Flap(Mathf.Lerp(from, to, u), v), (u, v) => dye, (u, v) => 0.10f * v * v);
                float waist = Mathf.Lerp(2.06f, 0.05f, 0.56f), middle = HeroDoor - 0.03f + 0.46f * (0.5f * 0.40f + 0.60f * 0.45f);
                Bend(t => V(s * (middle + 0.125f * Mathf.Cos(t * Tau)), waist + 0.015f * Mathf.Cos(t * Tau), d + 0.105f + 0.062f * Mathf.Sin(t * Tau)), Y, 0.013f, cord, 22, 6);
                for (int k = 0; k < 2; k++) Rod(V(s * (middle - 0.02f + k * 0.03f), waist, d + 0.170f), V(s * (middle - 0.05f + k * 0.08f), waist - 0.17f - k * 0.03f, d + 0.180f), 0.009f, cord, 0.013f, 6);
            }

            // The frame: posts, rafters that follow the canvas, the ridge and the rails.
            foreach (var z in new[] { -d + 0.05f, 0f, d - 0.05f })
                for (int s = -1; s <= 1; s += 2)
                {
                    Rod(V(s * (w - 0.055f), -0.2f, z), V(s * (w - 0.055f), HeroWall - 0.05f, z), 0.040f, Timber, 0.034f);
                    float at = Mathf.InverseLerp(-eave, eave, z), reach = (w - 0.055f) / over;
                    Bend(t => Roof(0.5f + 0.5f * s * reach * (0.03f + 0.97f * t), at) - Y * 0.052f, Vector3.forward, 0.030f, Timber, 9, 7);
                    Lash(V(s * (w - 0.055f), HeroWall - 0.07f, z), Y, 0.050f, 3, 0.010f);
                }
            for (int s = -1; s <= 1; s += 2)
            {
                // Close under the roof, so no light runs in over the wall.
                Rod(V(s * (w - 0.030f), HeroWall - 0.004f, -d), V(s * (w - 0.030f), HeroWall - 0.004f, d), 0.038f, Timber);
                Rod(V(s * HeroDoor, -0.2f, d - 0.05f), V(s * HeroDoor, Top(HeroDoor) - 0.04f, d - 0.05f), 0.034f, Timber, 0.030f);
                foreach (var z in new[] { -d - 0.05f, 0f, d + 0.05f })
                {
                    var peg = V(s * (over + 0.80f), 0.02f, z * 1.10f);
                    Line(V(s * over, HeroEave, z), peg + Y * 0.06f, 0.02f, 0.008f, 5);
                    Rod(peg - Y * 0.14f, peg + V(s * 0.05f, 0.11f, 0f), 0.022f, Timber, 0.018f, 5);
                }
            }
            Rod(V(0f, h - 0.045f, -eave - 0.10f), V(0f, h - 0.045f, eave + 0.10f), 0.036f, Walnut);
            for (int e = -1; e <= 1; e += 2)
            {
                Lump(V(0f, h - 0.045f, e * (eave + 0.13f)), V(0.055f, 0.055f, 0.055f), Brass, 0f, 0f, 10);
                Lash(V(0f, h - 0.045f, e * (d - 0.05f)), Vector3.forward, 0.052f, 4, 0.011f);
            }
            // A pennant over the door.
            Rod(V(0f, h - 0.02f, eave), V(0f, h + 0.86f, eave), 0.017f, Walnut, 0.012f, 7);
            Lump(V(0f, h + 0.88f, eave), V(0.030f, 0.030f, 0.030f), Brass, 0f, 0f, 8);
            Cloth(14, 4, (u, v) => V(0.015f + u * 0.62f, h + 0.82f - 0.02f * u - (0.03f + v * 0.94f) * 0.30f + (v - 0.5f) * 0.24f * u, eave + 0.03f * Mathf.Sin(u * 7f)), (u, v) => u < 0.10f || u > 0.86f ? Gilt : Teal, (u, v) => u * 0.9f);

            // The floor: a mat of straw over the trodden earth, and a rug.
            Fabric(24, 24, (u, v) => V((u - 0.5f) * (2f * w - 0.02f), HeroFloor + 0.002f * Mathf.Sin(u * 90f), (v - 0.5f) * (2f * d - 0.02f)), new Color(0.78f, 0.64f, 0.38f, 0.28f));
            Hard(Y * (HeroFloor - 0.06f), V(2f * w, 0.12f, 2f * d));
            Put0(V(0.12f, HeroFloor - 0.020f, 0.42f), 0f, () => RoadRug(1.45f, 2.25f));

            // The bed, and what one wants beside it.
            Put0(V(-1.50f, -0.10f, -1.10f), 0f, () => Bed(Finish(new Color(0.10f, 0.42f, 0.44f), 0.6f)));
            Put0(V(-0.66f, HeroFloor - 0.01f, -1.98f), 0f, NightStand);
            // The colours of the camp on the back wall.
            Put0(V(0.10f, 2.06f, -d + 0.02f), 0f, () =>
            {
                const float wide = 0.80f, fall = 1.02f;
                Rod(V(-wide * 0.58f, 0f, 0.04f), V(wide * 0.58f, 0f, 0.04f), 0.018f, Walnut, -1f, 8);
                for (int s = -1; s <= 1; s += 2) Lump(V(s * wide * 0.59f, 0f, 0.04f), V(0.030f, 0.030f, 0.030f), Brass, 0f, 0f, 8);
                // A gold edge under the teal, both cut to a point.
                foreach (var (narrow, at, dye) in new[] { (0f, 0.044f, Gilt), (0.028f, 0.049f, Teal) })
                    Fabric(12, 12, (u, v) => V((0.5f - u) * (wide - 2f * narrow), -v * (fall - narrow * 1.3f - 0.20f * Mathf.Abs(2f * u - 1f)), at + 0.004f * Mathf.Sin(u * 15f) * v), Finish(dye, 0.1f), null, true);
                Crest(V(0f, -0.43f, 0.060f), 0.27f, false);
            });
            // Rolled maps in a basket, the pack he came with, a stool with a mug and a cushion on the rug.
            Put0(V(-1.74f, HeroFloor, 1.72f), 0f, () =>
            {
                var straw = new Color(0.62f, 0.42f, 0.20f, 0.26f);
                Vessel(Vector3.zero, 16, (0f, 0f, straw), (0f, 0.15f, straw), (0.22f, 0.185f, straw), (0.46f, 0.175f, straw), (0.48f, 0.190f, straw), (0.49f, 0.165f, straw), (0.20f, 0.14f, Tint(straw, 0.5f)), (0.20f, 0f, Tint(straw, 0.5f)));
                for (int k = 0; k < 5; k++)
                {
                    var foot = Radial(k * 1.3f) * 0.05f + Y * 0.16f;
                    var tip = Radial(k * 1.3f + 0.2f) * 0.135f + Y * (0.70f + 0.07f * (k % 3));
                    var paper = Finish(k % 2 == 0 ? Cream : new Color(0.86f, 0.74f, 0.50f), 0.1f);
                    Rod(foot, tip, 0.032f, paper, 0.032f, 10);
                    Ring(Vector3.Lerp(foot, tip, 0.80f), tip - foot, 0.034f, 0.006f, Finish(k % 2 == 0 ? Teal : Brick, 0.1f), 10);
                }
                Hard(Y * 0.25f, V(0.34f, 0.5f, 0.34f));
            });
            Put0(V(1.68f, HeroFloor, -0.42f), -80f, TravelPack);
            Put0(V(1.60f, HeroFloor, 1.42f), 20f, () =>
            {
                Stool();
                Mug(V(0.05f, 0.482f, 0.03f), 1.2f);
                Jar(V(-0.07f, 0.482f, -0.04f), Peacock, 0.75f);
            });
            Put0(V(1.24f, HeroFloor, 0.46f), 24f, () => Cushion(V(0f, 0.125f, 0f), 0.25f, 0.25f, 0.125f, Finish(new Color(0.78f, 0.30f, 0.16f), 0.1f), cord));

            // The lamp under the ridge and the one that shows the way in at night.
            Rod(V(0f, h - 0.07f, 0.30f), V(0f, h - 0.30f, 0.30f), 0.005f, Rope, 0.005f, 4);
            Put0(V(0f, h - 0.75f, 0.30f), 0f, LampBody);

            // What stops a body and the view: the canvas; no poles.
            float slope = Mathf.Sqrt(over * over + (h - HeroEave) * (h - HeroEave)), lean = Mathf.Atan2(h - HeroEave, over) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
            {
                Hard(V(s * w, HeroWall * 0.5f, 0f), V(0.10f, HeroWall, d * 2f));
                Hard(V(s * (HeroDoor + w) * 0.5f, 0.95f, d), V(w - HeroDoor, 1.9f, 0.10f));
                Blocks.Add(new Block { Centre = V(s * over * 0.5f, (h + HeroEave) * 0.5f, 0f), Size = V(slope, 0.05f, eave * 2f), Turn = Quaternion.Euler(0f, 0f, -s * lean) });
            }
            Hard(V(0f, 1.10f, -d), V(w * 2f, 2.2f, 0.10f));
        }

        /// <summary>A fire over two crossed logs, on a round of teal with a gold cord: the mark of the chest. It looks to +z.</summary>
        private void Crest(Vector3 c, float r, bool ground = true)
        {
            var gold = Finish(Gilt, 0.1f);
            if (ground)
            {
                Cloth(32, 2, (a, b) => c + V(Mathf.Cos(a * Tau), Mathf.Sin(a * Tau), 0f) * (r * b), (a, b) => Finish(Teal, 0.1f));
                Bend(t => c + V(Mathf.Cos(t * Tau), Mathf.Sin(t * Tau), 0f) * r, Vector3.forward, r * 0.055f, gold, 36, 6);
            }
            // Three tongues, told by angle from the top (degrees) and reach.
            var flame = new[] { (-180f, 0.24f), (-130f, 0.34f), (-90f, 0.40f), (-58f, 0.50f), (-36f, 0.70f), (-22f, 0.55f), (-6f, 0.80f), (5f, 1.02f), (14f, 0.76f), (25f, 0.52f), (40f, 0.62f), (62f, 0.47f), (90f, 0.40f), (130f, 0.34f), (180f, 0.24f) };
            float Reach(float angle)
            {
                for (int k = 1; k < flame.Length; k++)
                    if (angle <= flame[k].Item1) return Mathf.Lerp(flame[k - 1].Item2, flame[k].Item2, Mathf.InverseLerp(flame[k - 1].Item1, flame[k].Item1, angle));
                return flame[0].Item2;
            }
            void Tongues(Vector3 foot, float size, Color dye) => Cloth(72, 2, (a, b) =>
            {
                float angle = a * 360f - 180f, t = angle * Mathf.Deg2Rad, reach = Reach(angle) * size * b;
                return foot + V(Mathf.Sin(t), Mathf.Cos(t), 0f) * reach;
            }, (a, b) => dye);
            var root = c + V(0f, -r * 0.16f, 0.006f);
            Tongues(root, r * 0.82f, gold);
            Tongues(root + V(r * 0.01f, -r * 0.05f, 0.005f), r * 0.44f, Finish(ground ? Teal : new Color(0.95f, 0.87f, 0.69f), 0.1f));
            for (int s = -1; s <= 1; s += 2)
                Rod(c + V(-s * r * 0.50f, -r * 0.68f, 0.010f), c + V(s * r * 0.50f, -r * 0.42f, 0.010f), r * 0.055f, gold, -1f, 6);
        }

        /// <summary>A rug with a border and three diamonds down its middle.</summary>
        private void RoadRug(float width, float length)
        {
            void Lay(float x, float z, float y, Color dye) => Fabric(12, 16, (u, v) => V((u - 0.5f) * x, y + 0.002f * Mathf.Sin(u * 12f + v * 8f), (v - 0.5f) * z), Finish(dye, 0.1f));
            Lay(width, length, 0.024f, Teal);
            Lay(width - 0.16f, length - 0.16f, 0.029f, Gilt);
            Lay(width - 0.22f, length - 0.22f, 0.034f, new Color(0.55f, 0.16f, 0.10f));
            for (int k = -1; k <= 1; k++)
                foreach (var (size, y, dye) in new[] { (0.36f, 0.039f, Gilt), (0.28f, 0.044f, Teal), (0.13f, 0.049f, Cream) })
                {
                    float z = k * 0.66f;
                    Fabric(4, 4, (u, v) => V((u - v) * size, y, z + (u + v - 1f) * size), Finish(dye, 0.1f));
                }
            for (int e = -1; e <= 1; e += 2)
                for (int i = 0; i < 26; i++)
                {
                    float x = (i / 25f - 0.5f) * width * 0.98f;
                    Rod(V(x, 0.022f, e * length * 0.5f), V(x + Roll(-0.01f, 0.01f), 0.018f, e * (length * 0.5f + 0.07f)), 0.005f, Linen, 0.003f, 4);
                }
        }

        /// <summary>A leather pack with a blanket rolled on top; it looks to +z.</summary>
        private void TravelPack()
        {
            var hide = Finish(Leather, 0.3f);
            Lump(V(0f, 0.22f, 0f), V(0.20f, 0.23f, 0.14f), hide, 0f, 0.03f, 18);
            Lump(V(0f, 0.36f, 0.012f), V(0.205f, 0.11f, 0.150f), Tint(hide, 0.78f), 0f, 0.02f, 18);
            Lump(V(0f, 0.16f, 0.130f), V(0.12f, 0.10f, 0.055f), Tint(hide, 1.15f), 0f, 0.03f, 14);
            for (int s = -1; s <= 1; s += 2)
            {
                Bend(t => V(s * 0.095f, 0.46f - 0.25f * t, 0.075f + 0.105f * Mathf.Sin(Mathf.PI * (0.25f + 0.55f * t))), X, 0.011f, Tint(hide, 0.55f), 10, 6);
                Lump(V(s * 0.095f, 0.29f, 0.183f), V(0.019f, 0.022f, 0.010f), Brass, 0f, 0f, 8);
                Rod(V(s * 0.27f, 0.53f, 0f), V(s * 0.275f, 0.53f, 0f), 0.050f, Finish(Cream, 0.1f), 0.050f, 14);
                Ring(V(s * 0.13f, 0.53f, 0f), X, 0.088f, 0.010f, Tint(hide, 0.55f), 16);
            }
            Rod(V(-0.27f, 0.53f, 0f), V(0.27f, 0.53f, 0f), 0.083f, Finish(Brick, 0.1f), 0.083f, 16);
            Hard(V(0f, 0.28f, 0f), V(0.46f, 0.56f, 0.30f));
        }
    }
}
