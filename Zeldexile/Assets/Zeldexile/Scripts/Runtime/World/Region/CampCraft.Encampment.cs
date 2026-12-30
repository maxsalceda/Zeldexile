using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The first camp of the journey: the tent of the sorceress with its cauldron, the stump of the old storyteller,
    /// the baskets of the boy and where they all sleep. Every piece stands on y = 0 and looks to its front (z).</summary>
    internal sealed partial class CampCraft
    {
        private static readonly Color Plum = new Color(0.34f, 0.13f, 0.40f, 0.63f), Dusk = new Color(0.15f, 0.12f, 0.33f, 0.63f), Gilt = new Color(0.93f, 0.66f, 0.21f, 0.63f);
        private static readonly Color Moonlit = new Color(0.86f, 0.84f, 0.78f, 0.63f), Scarlet = new Color(0.66f, 0.07f, 0.07f, 0.63f), Raven = new Color(0.085f, 0.065f, 0.075f, 0.63f);
        private static readonly Color Gold = new Color(1f, 0.68f, 0.20f, 0.2f), Silver = new Color(0.72f, 0.75f, 0.78f, 0.2f), Bone = new Color(0.88f, 0.82f, 0.68f, 0.3f);
        private static readonly Color Emerald = new Color(0.10f, 0.72f, 0.34f, 0.38f), Violet = new Color(0.52f, 0.18f, 0.82f, 0.38f), Ruby = new Color(0.86f, 0.10f, 0.16f, 0.38f);
        private static readonly Color Azure = new Color(0.10f, 0.52f, 0.88f, 0.38f), Honey = new Color(0.95f, 0.58f, 0.08f, 0.38f);

        /// <summary>Where smoke leaves the pieces, in the axes of the site.</summary>
        internal readonly System.Collections.Generic.List<Vector3> Chimneys = new System.Collections.Generic.List<Vector3>();

        // ---------------------------------------------------------------- cut-outs sewn on cloth

        /// <summary>A figure cut out of cloth and sewn on a sheet, a hair above it. shape: angle and share of the way out → metres.</summary>
        private void Sewn(Func<float, float, Vector3> sheet, float u0, float v0, float outwards, Func<float, float, Vector2> shape, Color dye, float wind = 0f, int cols = 20, int rows = 1)
        {
            var across = (sheet(Mathf.Min(1f, u0 + 0.01f), v0) - sheet(u0 - 0.01f, v0)) / 0.02f;
            var down = (sheet(u0, Mathf.Min(1f, v0 + 0.01f)) - sheet(u0, v0 - 0.01f)) / 0.02f;
            var normal = Vector3.Cross(down, across).normalized * outwards;
            Cloth(cols, rows, (a, b) =>
            {
                var p = shape(a, b);
                return sheet(Mathf.Clamp01(u0 + p.x / across.magnitude), Mathf.Clamp01(v0 - p.y / down.magnitude)) + normal * 0.016f;
            }, (a, b) => dye, (a, b) => wind);
        }

        private static Vector2 Crescent(float a, float b, float r)
        {
            // From horn to horn; the inner edge is a smaller circle moved aside.
            float t = Mathf.Lerp(-2.25f, 2.25f, a) + Mathf.PI;
            var outer = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r;
            float s = Mathf.Lerp(-1.72f, 1.72f, a) + Mathf.PI;
            var inner = new Vector2(Mathf.Cos(s) * r * 0.79f + r * 0.51f, Mathf.Sin(s) * r * 0.786f);
            return Vector2.Lerp(inner, outer, b);
        }

        private static Vector2 Star(float a, float b, float r, int points)
        {
            float t = a * Tau, beam = Mathf.Pow(Mathf.Abs(Mathf.Cos(t * points * 0.5f)), 3f);
            return new Vector2(Mathf.Sin(t), Mathf.Cos(t)) * (r * b * Mathf.Lerp(0.30f, 1f, beam));
        }

        /// <summary>A crescent of beaten metal standing in the plane of two axes.</summary>
        private void Moon(Vector3 c, float r, Vector3 right, Vector3 up, Color metal)
        {
            var face = Vector3.Cross(right, up) * 0.008f;
            foreach (var s in new[] { -1f, 1f })
                Cloth(22, 2, (a, b) => { var p = Crescent(a, b, r); return c + right * p.x + up * p.y + face * (s * Mathf.Sin(b * Mathf.PI)); }, (a, b) => metal);
        }

        // ---------------------------------------------------------------- the tent of the sorceress

        /// <summary>Half the opening of the great tent and its radius.</summary>
        internal const float GreatDoor = 0.33f, GreatRadius = 3.0f;
        /// <summary>The end of the rail on the right of its doorway, in the axes of the tent: just inside the posts.</summary>
        internal static readonly Vector3 DoorRail = V(1.055f, 1.985f, 2.758f);

        /// <summary>A great round tent of plum and night, moons sewn on it, open at the top over the cauldron.</summary>
        internal void GreatTent()
        {
            const float r = GreatRadius, wall = 2.02f, peak = 4.25f, crown = 0.42f, door = GreatDoor;
            Vector3 Roof(float u, float v)
            {
                float angle = u * Tau, gore = Mathf.Abs(Mathf.Sin(angle * 6f));
                float y = Mathf.Lerp(peak, wall + 0.09f, v) - 0.36f * Mathf.Sin(Mathf.PI * v) - 0.085f * gore * Mathf.Sin(Mathf.PI * v * 0.8f);
                return V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (crown + (r + 0.18f - crown) * v * (1f - 0.02f * gore)) + Y * y;
            }
            float Breath(float u, float v) => 0.15f * Mathf.Sin(Mathf.PI * v);
            Panels(12, 5, 12, Roof, Breath, Plum, Dusk);
            // Bands of gold thread around the roof.
            foreach (var (from, wide) in new[] { (0.905f, 0.035f), (0.20f, 0.020f) })
                foreach (var s in new[] { 1f })
                    Cloth(96, 1, (u, v) => Roof(u, from + v * wide) + (Radialled(u) * 0.55f + Y * 0.8f) * (0.012f * s), (u, v) => Gilt, (u, v) => Breath(u, from));
            for (int k = 0; k < 12; k++)
            {
                float u = (k + 0.5f) / 12f;
                if (k % 2 == 0) Sewn(Roof, u, 0.62f, 1f, (a, b) => Crescent(a, b, 0.30f), Gilt, Breath(u, 0.62f), 22, 2);
                else Sewn(Roof, u, 0.62f, 1f, (a, b) => Star(a, b, 0.27f, 8), Moonlit, Breath(u, 0.62f), 32, 3);
                Sewn(Roof, u, 0.36f, 1f, (a, b) => Star(a, b, 0.11f, 4), k % 2 == 0 ? Moonlit : Gilt, Breath(u, 0.36f), 16, 2);
            }
            // The scalloped eave, edged in gold, with a drop of brass at every point.
            Vector3 Eave(float u, float v)
            {
                float lobe = 0.13f + 0.17f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(u * Tau * 9f)));
                var p = Roof(u, 1f);
                return p + V(p.x, 0f, p.z) * (0.014f * v) - Y * (lobe * v);
            }
            Panels(18, 8, 3, Eave, (u, v) => v * 0.35f, Dusk, Plum);
            Panels(18, 8, 1, (u, v) => Eave(u, 0.80f + v * 0.215f) + Radialled(u) * 0.012f, (u, v) => 0.35f * (0.8f + 0.2f * v), Gilt);
            for (int k = 0; k < 18; k++)
            {
                var p = Eave((k + 0.5f) / 18f, 1f);
                Rod(p, p - Y * 0.07f, 0.004f, Rope, 0.004f, 4);
                Lump(p - Y * 0.095f, V(0.020f, 0.032f, 0.020f), Brass, 0f, 0f, 7);
            }

            Vector3 Wall(float u, float v)
            {
                float angle = door + u * (Tau - 2f * door), fold = 0.034f * Mathf.Sin(u * 150f) * v;
                return V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (r - 0.02f + 0.07f * v + fold) + Y * Mathf.Lerp(wall, 0.02f, v);
            }
            float Flutter(float u, float v) => 0.08f * Mathf.Sin(Mathf.PI * v);
            Panels(15, 5, 7, Wall, Flutter, Tint(Dusk, 1.06f), Tint(Plum, 0.94f), Tint(Plum, 1.04f));
            foreach (var (from, wide) in new[] { (0.90f, 0.045f), (0.965f, 0.018f) })
                Cloth(150, 1, (u, v) => Wall(u, from + v * wide) + RadialledDoor(u, door) * 0.012f, (u, v) => Gilt, (u, v) => Flutter(u, from));
            for (int k = 0; k < 7; k++)
            {
                // The phases of the moon go around the tent.
                float u = (k + 0.5f) / 7f;
                float full = 1f - Mathf.Abs(k - 3) / 3f;
                if (k == 3) Sewn(Wall, u, 0.40f, 1f, (a, b) => new Vector2(Mathf.Sin(a * Tau), Mathf.Cos(a * Tau)) * (0.30f * b), Moonlit, Flutter(u, 0.4f), 28, 3);
                else Sewn(Wall, u, 0.40f, 1f, (a, b) => { var p = Crescent(a, b, 0.24f + 0.05f * full); return k < 3 ? p : new Vector2(-p.x, p.y); }, k % 2 == 0 ? Gilt : Moonlit, Flutter(u, 0.4f), 22, 2);
            }

            // The doorway: posts wound with cord, the rail of the curtain (DoorCurtain) between them, a string of feathers over the head.
            for (int s = -1; s <= 1; s += 2)
            {
                var jamb = V(Mathf.Sin(s * door), 0f, Mathf.Cos(s * door)) * r;
                Rod(jamb - Y * 0.10f, jamb + Y * (wall + 0.10f), 0.055f, Timber, 0.048f);
                foreach (var y in new[] { 0.55f, 1.18f, 1.84f }) Lash(jamb + Y * y, Y, 0.058f, 5, 0.012f);
                Lump(jamb + Y * (wall + 0.16f), V(0.070f, 0.075f, 0.070f), Gold, 0f, 0f, 10);
                Put0(jamb * 1.055f + V(s * 0.10f, 1.32f, 0f), 0f, LampBody);
                Bend(t => jamb + (jamb * 0.055f + V(s * 0.10f, 0f, 0f)) * t + Y * (1.72f + 0.12f * Mathf.Sin(t * Mathf.PI * 0.8f)), Vector3.Cross(jamb, Y), 0.012f, Iron, 7, 5);
            }
            Vector3 left = V(-Mathf.Sin(door), 0f, Mathf.Cos(door)) * (r + 0.06f) + Y * (wall - 0.02f), right = V(-left.x, left.y, left.z);
            Line(left, right, 0.16f, 0.008f, 14);
            Vector3 railEnd = V(DoorRail.x, DoorRail.y, DoorRail.z), other = V(-railEnd.x, railEnd.y, railEnd.z);
            Rod(other, railEnd, 0.016f, Walnut, 0.016f, 9);
            foreach (var end in new[] { other, railEnd })
            {
                Lump(end + X * (Mathf.Sign(end.x) * 0.030f), V(0.036f, 0.030f, 0.030f), Gold, 0f, 0f, 10);
                Lash(end - X * (Mathf.Sign(end.x) * 0.085f) + Vector3.forward * 0.030f, Vector3.forward, 0.034f, 3, 0.008f);
            }
            for (int k = 1; k < 12; k++)
            {
                float t = k / 12f;
                var pin = Vector3.Lerp(left, right, t) - Y * (0.64f * t * (1f - t));
                if (k % 3 == 0) { Lump(pin - Y * 0.05f, V(0.024f, 0.034f, 0.024f), k == 6 ? Silver : Finish(Peacock, 0.2f), 0f, 0f, 7); continue; }
                Plume(pin, (V(Roll(-0.16f, 0.16f), -1f, 0.08f)).normalized, Roll(0.15f, 0.21f), k % 2 == 0 ? Bone : Walnut);
            }

            // Frame of bent poles meeting at the crown, seen from inside.
            Ring(Y * (peak + 0.01f), Y, crown + 0.02f, 0.045f, Timber, 30);
            for (int k = 0; k < 12; k++)
            {
                float u = k / 12f, angle = u * Tau;
                Bend(t => Roof(u, Mathf.Lerp(0f, 0.97f, t)) - Y * 0.055f, V(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)), 0.030f, Timber, 9, 7);
                if (Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, 0f)) < 10f) continue;
                var foot = V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (r - 0.12f);
                Rod(foot - Y * 0.1f, foot + Y * (wall + 0.10f), 0.038f, Timber, 0.032f);
            }
            // The cap over the smoke hole, and the brass moon.
            Panels(6, 4, 4, (u, v) => Radialled(u) * (0.02f + 0.66f * v) + Y * (peak + 0.86f - 0.40f * v - 0.10f * Mathf.Sin(Mathf.PI * v)), (u, v) => 0.12f * v, Gilt, Plum);
            for (int k = 0; k < 6; k++) Rod(Radial(k * Tau / 6f) * (crown + 0.01f) + Y * peak, Radial(k * Tau / 6f) * (crown + 0.06f) + Y * (peak + 0.52f), 0.018f, Timber, 0.016f, 6);
            Rod(Y * (peak + 0.78f), Y * (peak + 1.22f), 0.026f, Brass, 0.016f);
            Lump(Y * (peak + 0.92f), V(0.060f, 0.060f, 0.060f), Gold, 0f, 0f, 10);
            Moon(Y * (peak + 1.43f), 0.23f, X, Y, Gold);

            for (int i = 0; i < 12; i++)
            {
                float angle = door + 0.17f + i * (Tau - 2f * door - 0.34f) / 11f;
                var dir = V(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                Line(dir * (r + 0.16f) + Y * (wall + 0.06f), dir * (r + 1.02f) + Y * 0.05f, 0.02f, 0.014f, 5);
                Rod(dir * (r + 1.00f) - Y * 0.14f, dir * (r + 1.07f) + Y * 0.12f, 0.024f, Timber, 0.019f, 5);
                // Beside the doorway the wall ends at its post: neither the hero nor the view bumps into it before that.
                var beside = i == 0 || i == 11;
                float turn = beside ? angle + (i == 0 ? 0.045f : -0.045f) : angle;
                Hard(V(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * r + Y * 1.0f, V(beside ? 1.24f : 1.62f, 2.0f, 0.12f), false, turn * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 12; i++)
            {
                // The slope of the roof in two tiers, so nobody falls in from above.
                float angle = i * 30f;
                var turn = Quaternion.Euler(0f, angle, 0f);
                foreach (var (from, to, wide) in new[] { (1f, 0.52f, 1.72f), (0.52f, 0.04f, 1.02f) })
                {
                    Vector3 a = Roof(i / 12f, from), b = Roof(i / 12f, to);
                    a = V(0f, a.y, new Vector2(a.x, a.z).magnitude);
                    b = V(0f, b.y, new Vector2(b.x, b.z).magnitude);
                    Blocks.Add(new Block { Centre = turn * ((a + b) * 0.5f), Size = V(wide, 0.06f, (b - a).magnitude), Turn = turn * Quaternion.FromToRotation(Vector3.forward, a - b) });
                }
            }

            Fine(GreatTentInside);
        }

        /// <summary>What the curtain of the great tent is made of: 0 its face, 1 the lining, 2 the gold bands, 4 the rings, 5 the tassels.</summary>
        internal static Color CurtainDye(int part) => part switch
        {
            1 => Tint(Dusk, 1.10f), 2 => Gilt, 4 => Brass, 5 => Finish(Gilt, 0.1f), _ => Tint(Plum, 1.12f)
        };

        private static Vector3 Radialled(float u) => V(Mathf.Sin(u * Tau), 0f, Mathf.Cos(u * Tau));
        private static Vector3 RadialledDoor(float u, float door) => Radialled((door + u * (Tau - 2f * door)) / Tau);

        /// <summary>A feather: a quill and two thin vanes, darker towards the tip.</summary>
        private void Plume(Vector3 root, Vector3 dir, float length, Color dye)
        {
            var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Y).normalized;
            Rod(root, root + dir * length, 0.0032f, Bone, 0.0015f, 4);
            Cloth(4, 8, (u, v) =>
            {
                float w = 0.024f * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.Pow(Mathf.Clamp01(v), 0.7f) * Mathf.PI)));
                return root + dir * (length * (0.16f + 0.84f * v)) + side * ((2f * u - 1f) * w) + Vector3.Cross(dir, side) * (0.006f * Mathf.Abs(2f * u - 1f));
            }, (u, v) => Finish(Tint(dye, v > 0.7f ? 0.55f : 1f), 0.1f));
        }

        private void GreatTentInside()
        {
            const float r = GreatRadius;
            // Carpets one over the other: night, gold, plum, and the wheel of the moons.
            Color night = Finish(Tint(Dusk, 0.95f), 0.1f), plum = Finish(Tint(Plum, 1.05f), 0.1f), gold = Finish(Gilt, 0.1f), pale = Finish(Moonlit, 0.1f);
            Vessel(V(0f, 0.002f, 0f), 44, (0f, 2.62f, night), (0.014f, 2.62f, night), (0.018f, 2.55f, gold), (0.0185f, 2.47f, gold), (0.019f, 2.46f, night), (0.0195f, 2.18f, night),
                (0.020f, 2.17f, gold), (0.0205f, 2.12f, gold), (0.021f, 2.11f, plum), (0.0215f, 1.32f, plum), (0.022f, 1.31f, pale), (0.0225f, 1.26f, pale), (0.023f, 1.25f, night), (0.024f, 0f, night));
            Vector3 Carpet(float u, float v) => V((u - 0.5f) * 6f, 0.020f, (0.5f - v) * 6f);
            for (int k = 0; k < 12; k++)
            {
                var at = Radialled((k + 0.5f) / 12f) * 1.72f;
                Sewn(Carpet, 0.5f + at.x / 6f, 0.5f - at.z / 6f, Mathf.Sign(Vector3.Cross(Vector3.back, X).y), (a, b) => k % 2 == 0 ? Crescent(a, b, 0.15f) : Star(a, b, 0.14f, 6), k % 2 == 0 ? gold : pale, 0f, 24, 2);
            }

            Put0(V(0f, 0.022f, 0.10f), 0f, Cauldron);
            Put0(V(0f, 0f, 0f), 180f, () => PotionShelves(r - 0.16f));
            Put0(V(-1.98f, 0f, 0.42f), 102f, AlchemyTable);
            Put0(V(2.02f, -0.12f, -0.28f), 176f, () => Bed(Finish(Violet, 0.6f)));
            Put0(V(1.98f, 0f, 1.42f), -118f, Chest);
            Put0(V(-1.42f, 0f, 1.78f), 0f, FeatherPerch);

            // What hangs from the poles: bundles of herbs, bottles on strings, a brass moon over the cauldron.
            for (int k = 0; k < 11; k++)
            {
                float angle = 0.75f + k * 0.48f;
                if (k == 5) continue;
                var pin = V(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Roll(1.35f, 1.95f);
                pin.y = Mathf.Lerp(4.0f, 2.25f, pin.magnitude / 3f) - 0.30f;
                float drop = Roll(0.10f, 0.34f);
                Rod(pin + Y * 0.12f, pin - Y * drop, 0.005f, Rope, 0.005f, 4);
                pin -= Y * drop;
                if (k % 3 == 1)
                {
                    Potion(pin - Y * 0.17f, new[] { Emerald, Violet, Honey, Azure }[k % 4], 0.85f, false);
                    continue;
                }
                var leaf = k % 3 == 0 ? Finish(Leafy, 0.1f) : new Color(0.52f, 0.40f, 0.58f, 0.1f);
                Lash(pin - Y * 0.02f, Y, 0.022f, 4, 0.008f);
                for (int q = 0; q < 17; q++) Leaf(pin, (V(0f, -1f, 0f) + Radial(q * 2.4f) * Roll(0.06f, 0.40f)).normalized, Roll(0.18f, 0.32f), 0.036f, Tint(leaf, Roll(0.75f, 1.2f)));
            }
            Rod(V(0f, 4.2f, 0f), V(0f, 3.10f, 0f), 0.004f, Brass, 0.004f, 4);
            Moon(V(0f, 2.92f, 0f), 0.19f, X, Y, Silver);
            Lump(V(0.09f, 2.92f, 0f), V(0.030f, 0.030f, 0.030f), Gold, 0f, 0f, 8);

            // Cushions for whoever comes to hear their fortune.
            Cushion(V(0.92f, 0.11f, 1.42f), 0.27f, 0.27f, 0.095f, Finish(Peacock, 0.1f), Finish(Gilt, 0.1f));
            Cushion(V(1.12f, 0.24f, 1.62f), 0.23f, 0.23f, 0.075f, Finish(Russet, 0.1f), Finish(Gilt, 0.1f), true, Quaternion.Euler(-24f, 30f, 8f));
        }

        /// <summary>An iron cauldron of green brew on three clawed feet, over stones and coals, on y = 0.</summary>
        private void Cauldron()
        {
            for (int i = 0; i < 13; i++)
            {
                float a = i * Tau / 13f + Roll(-0.06f, 0.06f);
                // On the side of whoever stirs they are small and pushed in under the belly: there are toes there.
                var near = Mathf.InverseLerp(1.05f, 0.65f, Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, -90f)) * Mathf.Deg2Rad);
                Lump(Radial(a) * Mathf.Lerp(0.54f, 0.435f, near) + Y * Mathf.Lerp(0.055f, 0.040f, near), V(Roll(0.095f, 0.125f), Roll(0.075f, 0.105f), Roll(0.075f, 0.095f)) * Mathf.Lerp(1f, 0.70f, near), Tint(Hearthstone, Roll(0.72f, 1.25f)), 90f - a * Mathf.Rad2Deg, 0.12f, 9);
            }
            Vessel(Vector3.zero, 20, (0.02f, 0.48f, Char), (0.05f, 0.40f, Char), (0.07f, 0f, Char));
            for (int i = 0; i < 26; i++)
            {
                var p = Radial(i * 2.4f) * (0.085f * Mathf.Sqrt(i));
                Lump(p + Y * Roll(0.075f, 0.115f), V(0.060f, 0.040f, 0.052f), new Color(1f, Roll(0.22f, 0.38f), 0.04f, 0.7f), i * 70f, 0.2f, 6);
            }
            for (int i = 0; i < 5; i++)
            {
                var dir = Radial(i * 1.257f + 0.4f);
                Rod(dir * 0.46f + Y * 0.09f, -dir * 0.10f + Y * 0.15f, 0.045f, Tint(Walnut, 0.6f), 0.035f, 7);
            }
            for (int i = 0; i < 9; i++) Tongue(Radial(i * Tau / 9f + 0.2f) * 0.30f + Y * 0.12f, Roll(0.050f, 0.070f), Roll(0.16f, 0.27f));

            const float foot = 0.30f;
            Vessel(Y * foot, 30, (0f, 0f, Char), (0.012f, 0.15f, Char), (0.075f, 0.295f, Iron), (0.19f, 0.395f, Iron), (0.33f, 0.425f, Iron), (0.46f, 0.395f, Iron), (0.545f, 0.350f, Iron),
                (0.580f, 0.385f, Iron), (0.612f, 0.392f, Iron), (0.622f, 0.372f, Iron), (0.600f, 0.342f, Iron), (0.545f, 0.325f, Char));
            var brew = new Color(0.16f, 0.78f, 0.36f, 0.40f);
            Vessel(Y * (foot + 0.548f), 30, (0f, 0.330f, brew), (0.006f, 0.20f, Tint(brew, 1.18f)), (0.004f, 0f, Tint(brew, 1.25f)));
            foreach (var y in new[] { 0.20f, 0.43f }) Ring(Y * (foot + y), Y, y < 0.3f ? 0.404f : 0.408f, 0.012f, Tint(Iron, 0.75f), 30);
            for (int i = 0; i < 3; i++)
            {
                var dir = Radial(i * Tau / 3f + 0.5f);
                Bend(t => Y * (foot + 0.13f - t * (foot + 0.11f)) + dir * (0.30f + 0.17f * Mathf.Sin(t * 1.9f)), Vector3.Cross(dir, Y), 0.036f, Iron, 9, 8);
                Lump(dir * 0.462f + Y * 0.035f, V(0.060f, 0.034f, 0.050f), Iron, -90f + 0f, 0.05f, 8);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Lump(V(s * 0.415f, foot + 0.45f, 0f), V(0.030f, 0.040f, 0.050f), Iron, 0f, 0f, 8);
                Ring(V(s * 0.455f, foot + 0.40f, 0f), X, 0.062f, 0.012f, Brass, 14);
                // A moon stamped on each flank.
                Put0(V(0f, foot + 0.30f, s * 0.425f), 0f, () => Moon(Vector3.zero, 0.085f, X, Y, Brass));
            }
            Hard(Y * 0.46f, V(0.80f, 0.92f, 0.80f));
            Halo(Y * (foot + 0.66f), 0.75f, new Color(0.25f, 1f, 0.52f), 0.30f);
        }

        /// <summary>A flask of brew with its cork: round-bellied, or tall like a drop. y = 0 is its foot.</summary>
        private void Potion(Vector3 p, Color brew, float s = 1f, bool tall = false)
        {
            var glass = new Color(Mathf.Lerp(brew.r, 0.85f, 0.55f), Mathf.Lerp(brew.g, 0.92f, 0.55f), Mathf.Lerp(brew.b, 0.90f, 0.55f), 0.2f);
            if (tall)
                Vessel(p, 12, (0f, 0f, brew), (0f, 0.036f * s, brew), (0.05f * s, 0.044f * s, brew), (0.12f * s, 0.034f * s, brew), (0.124f * s, 0.033f * s, glass), (0.17f * s, 0.017f * s, glass),
                    (0.21f * s, 0.015f * s, glass), (0.215f * s, 0.021f * s, glass), (0.225f * s, 0.021f * s, glass), (0.226f * s, 0.013f * s, Sack), (0.255f * s, 0.015f * s, Sack), (0.256f * s, 0f, Sack));
            else
                Vessel(p, 14, (0f, 0f, brew), (0f, 0.030f * s, brew), (0.022f * s, 0.057f * s, brew), (0.055f * s, 0.066f * s, brew), (0.085f * s, 0.058f * s, brew), (0.088f * s, 0.057f * s, glass),
                    (0.115f * s, 0.028f * s, glass), (0.150f * s, 0.018f * s, glass), (0.155f * s, 0.025f * s, glass), (0.166f * s, 0.025f * s, glass), (0.167f * s, 0.015f * s, Sack), (0.196f * s, 0.017f * s, Sack), (0.197f * s, 0f, Sack));
            Ring(p + Y * ((tall ? 0.19f : 0.138f) * s), Y, 0.020f * s, 0.0035f, Rope, 8);
        }

        /// <summary>Curved shelves against the cloth of a round tent, seen from its middle: they span the front of the piece at distance r.</summary>
        private void PotionShelves(float r)
        {
            const float half = 0.62f, deep = 0.25f;
            Vector3 On(float a, float back, float y) => V(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (r - back) + Y * y;
            var levels = new[] { 0.10f, 0.56f, 0.98f, 1.38f, 1.74f };
            var brews = new[] { Emerald, Violet, Ruby, Azure, Honey };
            foreach (var y in levels)
                for (int k = 0; k < 6; k++)
                {
                    float a = Mathf.Lerp(-half, half, k / 6f), b = Mathf.Lerp(-half, half, (k + 1) / 6f);
                    var p = (On(a, deep * 0.5f, y) + On(b, deep * 0.5f, y)) * 0.5f;
                    var along = (On(b, deep * 0.5f, y) - On(a, deep * 0.5f, y)) * 0.52f;
                    Plank(p - along, p + along, deep, 0.032f, k % 2 == 0 ? Walnut : Tint(Walnut, 1.25f), Y);
                }
            for (int k = 0; k <= 3; k++)
            {
                float a = Mathf.Lerp(-half, half, k / 3f);
                var out1 = V(Mathf.Cos(a), 0f, -Mathf.Sin(a));
                foreach (var back in new[] { 0.03f, deep - 0.02f }) Plank(On(a, back, 0f), On(a, back, 1.98f), 0.05f, 0.045f, Timber, out1);
                Lump(On(a, deep - 0.02f, 2.0f), V(0.035f, 0.035f, 0.035f), Brass, 0f, 0f, 8);
            }
            for (int row = 0; row < levels.Length; row++)
            {
                float y = levels[row] + 0.017f, a = -half + 0.055f, end = half - 0.05f;
                while (a < end)
                {
                    int kind = row == 0 ? 7 + _rng.Next(2) : row == 1 ? _rng.Next(9) : _rng.Next(7);
                    var p = On(a, Roll(0.09f, 0.16f), y);
                    float wide;
                    if (kind < 2) { Potion(p, brews[_rng.Next(5)], Roll(0.95f, 1.25f)); wide = 0.165f; }
                    else if (kind < 4) { Potion(p, brews[_rng.Next(5)], Roll(0.95f, 1.2f), true); wide = 0.115f; }
                    else if (kind == 4) { Jar(p, _rng.Next(2) == 0 ? Peacock : Finish(Plum, 0.3f), Roll(0.95f, 1.2f)); wide = 0.19f; }
                    else if (kind == 5) { Candle(p, Roll(0.07f, 0.15f)); wide = 0.14f; }
                    else if (kind == 6) { Skull(p, a * Mathf.Rad2Deg + 180f + Roll(-14f, 14f)); wide = 0.20f; }
                    else if (kind == 7) { Books(p, V(Mathf.Cos(a), 0f, -Mathf.Sin(a)), 4); wide = 0.20f; }
                    else { Put0(p, a * Mathf.Rad2Deg, () => Vessel(Vector3.zero, 16, (0f, 0f, Wicker), (0f, 0.09f, Wicker), (0.12f, 0.115f, Wicker), (0.13f, 0.118f, Tint(Wicker, 0.8f)), (0.12f, 0.10f, Wicker), (0.10f, 0f, Finish(Leafy, 0.1f)))); wide = 0.26f; }
                    a += wide / r;
                }
            }
            for (int k = -1; k <= 1; k++) Hard(On(k * 0.42f, deep * 0.5f, 1.0f), V(1.22f, 2.0f, deep), true, k * 0.42f * Mathf.Rad2Deg);
        }

        /// <summary>The bare skull of a small beast, looking to the front.</summary>
        private void Skull(Vector3 p, float yaw) => Put0(p, yaw, () =>
        {
            Lump(V(0f, 0.062f, -0.02f), V(0.055f, 0.055f, 0.062f), Bone, 0f, 0.03f, 10);
            Lump(V(0f, 0.036f, 0.052f), V(0.030f, 0.026f, 0.055f), Bone, 0f, 0.03f, 9);
            for (int s = -1; s <= 1; s += 2)
            {
                Lump(V(s * 0.028f, 0.066f, 0.030f), V(0.015f, 0.016f, 0.012f), Char, 0f, 0f, 7);
                Bend(t => V(s * (0.035f + 0.075f * t), 0.105f + 0.055f * Mathf.Sin(t * 2.2f), -0.02f - 0.03f * t), Vector3.forward, 0.009f, Tint(Bone, 0.7f), 6, 5);
            }
        });

        /// <summary>The work table of the sorceress: alembic, mortar, the open book, cards and crystals.</summary>
        private void AlchemyTable()
        {
            const float w = 1.42f, d = 0.62f, h = 0.80f;
            for (int k = 0; k < 3; k++) Plank(V(-w * 0.5f, h, (k - 1) * d / 3f), V(w * 0.5f, h, (k - 1) * d / 3f), d / 3f - 0.004f, 0.045f, Walnut, Y);
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) }) Rod(V(x * (w * 0.5f - 0.10f), 0f, z * (d * 0.5f - 0.08f)), V(x * (w * 0.5f - 0.14f), h - 0.02f, z * (d * 0.5f - 0.10f)), 0.032f, Timber, 0.040f);
            Plank(V(-w * 0.5f + 0.12f, 0.24f, 0f), V(w * 0.5f - 0.12f, 0.24f, 0f), 0.36f, 0.03f, Timber, Y);
            // A runner with golden ends hangs over both sides.
            float Fall(float v) => Mathf.Max(0f, Mathf.Abs(v - 0.5f) * 1.16f - d * 0.5f - 0.004f);
            Cloth(8, 22, (u, v) => V((u - 0.5f) * 0.52f - 0.04f, h + 0.030f - Fall(v), Mathf.Clamp((v - 0.5f) * 1.16f, -d * 0.5f - 0.012f, d * 0.5f + 0.012f) * (1f + 0.02f * Mathf.Sin(u * 14f) * Fall(v))),
                (u, v) => v < 0.045f || v > 0.955f ? Finish(Gilt, 0.1f) : Finish(Plum, 0.1f));
            const float top = h + 0.024f;
            // The alembic: a copper belly on its trivet, the long beak running to a flask of glass.
            for (int i = 0; i < 3; i++) Rod(V(-0.48f, 0f, 0.02f) + Radial(i * Tau / 3f) * 0.10f + Y * top, V(-0.48f, 0f, 0.02f) + Radial(i * Tau / 3f) * 0.075f + Y * (top + 0.11f), 0.008f, Iron, 0.008f, 5);
            Candle(V(-0.48f, top, 0.02f), 0.045f, false);
            Vessel(V(-0.48f, top + 0.11f, 0.02f), 18, (0f, 0f, Copper), (0.006f, 0.07f, Copper), (0.06f, 0.112f, Copper), (0.12f, 0.090f, Copper), (0.155f, 0.045f, Copper), (0.21f, 0.040f, Brass), (0.26f, 0.062f, Copper), (0.31f, 0.045f, Copper), (0.335f, 0f, Copper));
            Bend(t => V(-0.48f + 0.05f + 0.36f * t, top + 0.40f - 0.27f * t * t, 0.02f + 0.03f * t), Vector3.forward, 0.013f, Copper, 12, 7);
            Potion(V(-0.05f, top, 0.05f), Azure, 1.1f);
            // Mortar and pestle.
            Vessel(V(0.24f, top + 0.006f, 0.14f), 14, (0f, 0f, Hearthstone), (0f, 0.055f, Hearthstone), (0.02f, 0.042f, Hearthstone), (0.055f, 0.074f, Hearthstone), (0.10f, 0.084f, Hearthstone), (0.105f, 0.070f, Hearthstone), (0.05f, 0.045f, Tint(Hearthstone, 0.7f)), (0.04f, 0f, Finish(Leafy, 0.3f)));
            Rod(V(0.24f, top + 0.055f, 0.14f), V(0.34f, top + 0.20f, 0.10f), 0.018f, Tint(Hearthstone, 1.15f), 0.012f, 8);
            // The open book on its page, written by hand.
            Put0(V(0.50f, top + 0.012f, -0.10f), 198f, () =>
            {
                Plank(V(-0.17f, 0.002f, 0f), V(0.17f, 0.002f, 0f), 0.25f, 0.016f, Finish(Violet, 0.3f), Y);
                for (int s = -1; s <= 1; s += 2)
                {
                    Cloth(8, 2, (u, v) => V(s * u * 0.158f, 0.014f + 0.030f * Mathf.Sin(Mathf.Pow(u, 0.6f) * Mathf.PI * 0.92f), (0.5f - v) * 0.225f), (u, v) => Page);
                    for (int l = 0; l < 7; l++)
                    {
                        float z = 0.085f - l * 0.027f, x1 = s > 0 ? 0.030f : -0.140f, x2 = x1 + (l == 6 ? 0.06f : 0.112f);
                        Plank(V(x1, 0.047f, z), V(x2, 0.0455f, z), 0.006f, 0.0014f, Char, Y);
                    }
                }
            });
            for (int i = 0; i < 5; i++) Put0(V(0.06f + i * 0.062f, top + 0.006f + i * 0.0015f, -0.19f + 0.012f * Mathf.Sin(i * 2f)), -14f + i * 7f, () =>
            {
                Plank(V(0f, 0f, -0.055f), V(0f, 0f, 0.055f), 0.070f, 0.003f, Finish(Cream, 0.1f), Y);
                Plank(V(0f, 0.0022f, -0.046f), V(0f, 0.0022f, 0.046f), 0.056f, 0.0012f, Finish(i % 2 == 0 ? Plum : Dusk, 0.1f), Y);
                Lump(V(0f, 0.003f, 0f), V(0.014f, 0.0015f, 0.014f), Gold, 0f, 0f, 8);
            });
            // A cluster of crystals and a ball of glass on brass claws.
            for (int i = 0; i < 6; i++)
            {
                var dir = (Y * 1.4f + Radial(i * 1.05f) * (i == 0 ? 0f : 0.75f)).normalized;
                Rod(V(-0.20f, top, -0.17f), V(-0.20f, top, -0.17f) + dir * Roll(0.08f, 0.15f), 0.020f, new Color(0.70f, 0.50f, 0.95f, 0.2f), 0.004f, 6);
            }
            Vessel(V(0.60f, top, 0.18f), 12, (0f, 0f, Brass), (0f, 0.055f, Brass), (0.02f, 0.045f, Brass), (0.035f, 0.030f, Brass), (0.04f, 0f, Brass));
            Lump(V(0.60f, top + 0.095f, 0.18f), V(0.070f, 0.070f, 0.070f), new Color(0.44f, 0.60f, 0.92f, 0.38f), 0f, 0f, 16);
            Candle(V(-0.64f, top, -0.20f), 0.15f);
            Candle(V(-0.57f, top, -0.24f), 0.08f);
            Put0(V(-0.32f, 0.255f, 0f), 12f, () => Pot(Finish(Peacock, 0.3f)));
            Put0(V(0.18f, 0.255f, 0.02f), 0f, () => { for (int i = 0; i < 3; i++) Put0(V(0f, i * 0.055f, 0f), i * 9f, () => Plank(V(-0.13f, 0.025f, 0f), V(0.13f, 0.025f, 0f), 0.19f, 0.048f, new[] { Leather, Finish(Indigo, 0.3f), Finish(Russet, 0.3f) }[i], Y)); });
            Hard(Y * (h * 0.5f), V(w, h + 0.05f, d));
        }

        /// <summary>A round clay pot with a lid tied down.</summary>
        private void Pot(Color glaze)
        {
            Vessel(Vector3.zero, 14, (0f, 0f, glaze), (0f, 0.075f, glaze), (0.08f, 0.125f, glaze), (0.16f, 0.115f, glaze), (0.20f, 0.080f, glaze), (0.212f, 0.090f, Finish(Linen, 0.1f)), (0.236f, 0.078f, Finish(Linen, 0.1f)), (0.246f, 0f, Finish(Linen, 0.1f)));
            Ring(Y * 0.205f, Y, 0.086f, 0.007f, Rope, 14);
        }

        /// <summary>The perch the sorceress keeps by her door, hung with the feathers of a night bird.</summary>
        private void FeatherPerch()
        {
            Rod(-Y * 0.02f, Y * 1.62f, 0.028f, Walnut, 0.020f);
            for (int i = 0; i < 3; i++) Rod(Radial(i * Tau / 3f) * 0.24f + Y * 0.01f, Y * 0.30f, 0.018f, Walnut, 0.016f, 6);
            Bend(t => V(-0.27f + 0.54f * t, 1.48f + 0.05f * Mathf.Sin(t * Mathf.PI), 0f), Vector3.forward, 0.019f, Timber, 8, 7);
            Moon(Y * 1.76f, 0.10f, X, Y, Silver);
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 4; k++)
            {
                var pin = V(s * (0.10f + k * 0.048f), 1.47f - k * 0.004f, 0f);
                float drop = 0.10f + 0.05f * (k % 2);
                Rod(pin, pin - Y * drop, 0.003f, Rope, 0.003f, 4);
                Lump(pin - Y * drop, V(0.011f, 0.011f, 0.011f), k % 2 == 0 ? Finish(Peacock, 0.2f) : Gold, 0f, 0f, 6);
                Plume(pin - Y * (drop + 0.01f), V(s * 0.08f, -1f, 0.03f).normalized, Roll(0.20f, 0.27f), k % 2 == 0 ? Walnut : Tint(Bone, 0.9f));
            }
            Hard(Y * 0.8f, V(0.16f, 1.6f, 0.16f), true);
        }

        // ---------------------------------------------------------------- where they sleep

        /// <summary>The tent of the old man and the boy, and the one of the dancer.</summary>
        internal void FamilyTent() => SleepingTent(Cream, Teal, Finish(new Color(0.86f, 0.84f, 0.78f), 0.6f), Finish(new Color(0.86f, 0.26f, 0.16f), 0.6f), true);
        internal void SoloTent() => SleepingTent(Scarlet, Raven, Finish(new Color(0.52f, 0.08f, 0.12f), 0.6f), Cream, false);

        /// <summary>A tall ridge tent with a real bed, or two with a way between them.</summary>
        internal void SleepingTent(Color dye, Color band, Color quilt, Color second, bool two, bool tall = false)
        {
            float w = two ? 1.95f : tall ? 1.80f : 1.58f, h = two ? 2.52f : tall ? 2.80f : 2.40f, d = 1.62f;
            Vector3 Slope(float u, float v)
            {
                float e = Mathf.Abs(2f * u - 1f), side = Mathf.Sign(2f * u - 1f);
                float sag = Mathf.Sin(Mathf.PI * Mathf.Clamp01(e)) * (0.070f + 0.045f * Mathf.Sin(Mathf.PI * v));
                float ridge = h - 0.055f * Mathf.Sin(Mathf.PI * v);
                float hem = 0.035f * Mathf.Sin(v * 21f) * e * e;
                return V(side * (e * w * (1f + 0.04f * e) + hem), Mathf.Lerp(ridge, 0.03f, e) - sag, (2f * v - 1f) * d * (1f + 0.05f * e));
            }
            foreach (var (from, to, c) in new[] { (0f, 0.06f, band), (0.06f, 0.17f, dye), (0.17f, 0.205f, band), (0.205f, 0.455f, dye), (0.455f, 0.545f, band), (0.545f, 0.795f, dye), (0.795f, 0.83f, band), (0.83f, 0.94f, dye), (0.94f, 1f, band) })
                Cloth(Mathf.Max(2, Mathf.RoundToInt((to - from) * 26f)), 12, (u, v) => Slope(Mathf.Lerp(from, to, u), v), (u, v) => c,
                    (u, v) => Mathf.Sin(Mathf.PI * v) * 0.22f * Mathf.Sin(Mathf.PI * Mathf.Abs(2f * Mathf.Lerp(from, to, u) - 1f)));
            Cloth(10, 10, (u, v) => V((2f * u - 1f) * w * (1f - v), 0.03f + (h - 0.07f) * v, -d + 0.06f * Mathf.Sin(u * 9f) * (1f - v)), (u, v) => Tint(dye, 0.9f));
            for (int s = -1; s <= 1; s += 2)
            {
                Cloth(6, 12, (u, v) =>
                {
                    float y = Mathf.Lerp(h - 0.08f, 0.04f, v), outer = w * v * 1.02f, pinch = 1f - 0.74f * Mathf.Exp(-Mathf.Pow((v - 0.62f) / 0.20f, 2f));
                    return V(s * (outer - u * 0.44f * v * pinch), y, d + 0.04f + 0.055f * Mathf.Sin(u * 11f) * v);
                }, (u, v) => u > 0.8f ? band : dye, (u, v) => u * v * 0.30f);
                Rod(V(s * (w * 0.62f - 0.12f), h * 0.38f, d + 0.07f), V(s * (w * 0.66f), h * 0.37f, d + 0.05f), 0.016f, Rope);
                for (int e = -1; e <= 1; e += 2)
                {
                    Rod(V(s * 0.36f, -0.08f, e * (d + 0.10f)), V(-s * 0.13f, h + 0.24f, e * (d + 0.02f)), 0.040f, Timber, 0.028f);
                    var peg = V(s * (w + 0.66f), 0.02f, e * (d + 0.25f));
                    Line(V(s * w * 0.42f, h * 0.56f, e * d), peg + Y * 0.05f, 0.02f, 0.008f, 4);
                    Rod(peg - Y * 0.14f, peg + V(s * 0.05f, 0.10f, 0f), 0.022f, Timber, 0.018f, 5);
                }
            }
            Rod(V(0f, h - 0.02f, -d - 0.22f), V(0f, h - 0.02f, d + 0.34f), 0.034f, Walnut);
            for (int e = -1; e <= 1; e += 2) Lash(V(0f, h, e * (d + 0.05f)), Vector3.forward, 0.058f, 4, 0.012f);
            Fabric(10, 12, (u, v) => V((u - 0.5f) * (two ? 0.62f : 1.0f) + (two ? 0f : 0.52f), 0.026f + 0.006f * Mathf.Sin(u * 14f + v * 5f), Mathf.Lerp(d - 0.10f, -d + 0.16f, v)), Finish(Russet, 0.6f));
            float bed = two ? 0.80f : 0.42f;
            Put0(V(-bed, -0.14f, -0.42f), 0f, () => Bed(quilt));
            if (two) Put0(V(bed, -0.14f, -0.42f), 0f, () => Bed(second));
            else
            {
                Put0(V(0.62f, 0f, -1.12f), 0f, Chest);
                Put0(V(0.86f, 0f, -0.30f), -90f, () => Cushion(V(0f, 0.09f, 0f), 0.24f, 0.24f, 0.085f, Finish(Scarlet, 0.1f), Finish(Gilt, 0.1f)));
            }
            Rod(V(0f, h - 0.05f, 0.5f), V(0f, h - 0.30f, 0.5f), 0.005f, Rope, 0.005f, 4);
            Put0(V(0f, h - 0.74f, 0.5f), 0f, LampBody);
            float lean = Mathf.Atan2(w, h) * Mathf.Rad2Deg, side1 = Mathf.Sqrt(w * w + h * h);
            for (int s = -1; s <= 1; s += 2)
                Blocks.Add(new Block { Centre = V(s * w * 0.53f, h * 0.48f, 0f), Size = V(0.08f, side1, d * 2f), Turn = Quaternion.Euler(0f, 0f, s * lean) });
            Hard(V(0f, 0.8f, -d), V(w * 1.2f, 1.6f, 0.1f));
        }

        // ---------------------------------------------------------------- the stump of the storyteller

        /// <summary>How high the seat of the old stump is.</summary>
        internal const float StumpSeat = 0.45f;

        /// <summary>An old stump polished by whoever sits on it, the coffee on another one, a candle and the herbs.</summary>
        internal void ElderStump()
        {
            Trunk(Vector3.zero, 0.31f, StumpSeat, true);
            // The little table: a second, taller cut of the same tree.
            var side = V(0.66f, 0f, 0.02f);
            Trunk(side, 0.21f, 0.58f, false);
            Hard(side + Y * 0.29f, V(0.36f, 0.58f, 0.36f));
            var top = side + Y * 0.585f;
            // Enamelled coffee pot, two small mugs and a white candle in its saucer.
            var enamel = new Color(0.90f, 0.89f, 0.84f, 0.2f);
            Vessel(top + V(-0.03f, 0f, -0.05f), 16, (0f, 0f, enamel), (0f, 0.062f, enamel), (0.05f, 0.060f, enamel), (0.12f, 0.043f, enamel), (0.125f, 0.045f, Indigo), (0.135f, 0.040f, enamel), (0.155f, 0.016f, enamel), (0.170f, 0.012f, Char), (0.182f, 0f, Char));
            Bend(t => top + V(0.027f + 0.060f * Mathf.Sin(t * Mathf.PI), 0.035f + 0.075f * t, -0.05f), Vector3.forward, 0.006f, enamel, 8, 5);
            Rod(top + V(-0.075f, 0.055f, -0.05f), top + V(-0.135f, 0.125f, -0.05f), 0.014f, enamel, 0.008f, 7);
            foreach (var p in new[] { V(0.085f, 0f, 0.085f), V(-0.09f, 0f, 0.095f) })
            {
                Vessel(top + p, 12, (0f, 0f, enamel), (0f, 0.028f, enamel), (0.052f, 0.032f, enamel), (0.055f, 0.034f, Indigo), (0.052f, 0.029f, enamel), (0.042f, 0f, Char));
                Bend(t => top + p + V(0.030f + 0.018f * Mathf.Sin(t * Mathf.PI), 0.044f - 0.034f * t, 0f), Vector3.forward, 0.004f, enamel, 6, 4);
            }
            Candle(top + V(0.10f, 0f, -0.075f), 0.085f);

            // A straw mat under his feet, a pouch of tobacco and a bundle of rue.
            var straw = new Color(0.82f, 0.68f, 0.38f, 0.28f);
            Fabric(12, 16, (u, v) => V((u - 0.5f) * 1.18f, 0.014f + 0.004f * Mathf.Sin(u * 60f), 0.22f + v * 0.92f), straw);
            foreach (var z in new[] { 0.235f, 1.125f }) Rod(V(-0.59f, 0.016f, z), V(0.59f, 0.016f, z), 0.010f, Finish(Raven, 0.1f), 0.010f, 5);
            for (int k = 0; k < 2; k++) Fabric(10, 1, (u, v) => V((u - 0.5f) * 1.18f, 0.0195f, 0.34f + k * 0.62f + v * 0.05f), k == 0 ? Finish(Raven, 0.1f) : Finish(Moonlit, 0.1f));
            Lump(V(0.40f, 0.075f, -0.26f), V(0.075f, 0.080f, 0.060f), Leather, 20f, 0.06f, 10);
            Ring(V(0.40f, 0.140f, -0.26f), Y, 0.026f, 0.006f, Rope, 9);
            // Behind the little table, where nobody comes or goes.
            Hard(V(0.72f, 0.12f, -0.42f), V(0.30f, 0.24f, 0.30f));
            Put0(V(0.72f, 0f, -0.42f), 0f, () =>
            {
                Vessel(Vector3.zero, 14, (0f, 0f, Clay), (0f, 0.10f, Clay), (0.17f, 0.135f, Clay), (0.185f, 0.150f, Clay), (0.21f, 0.148f, Clay), (0.21f, 0.125f, Clay), (0.17f, 0.12f, Char), (0.175f, 0f, Char));
                var rue = new Color(0.36f, 0.55f, 0.36f, 0.1f);
                for (int i = 0; i < 46; i++)
                {
                    var stem = Y * 0.17f + Radial(i * 2.4f) * (0.014f * Mathf.Sqrt(i));
                    var dir = (Y * 1.2f + Radial(i * 2.4f) * Roll(0.15f, 0.75f)).normalized;
                    Leaf(stem + dir * Roll(0.02f, 0.18f), dir, Roll(0.08f, 0.15f), 0.030f, Tint(rue, Roll(0.75f, 1.25f)));
                }
            });
            Hard(Y * (StumpSeat * 0.5f), V(0.46f, StumpSeat, 0.46f));
        }

        /// <summary>The foot of a felled tree: bark with ridges and roots, the rings of its years on top.</summary>
        private void Trunk(Vector3 at, float r, float h, bool roots)
        {
            const int sides = 26;
            float phase = Roll(0f, Tau);
            Vector3 Bark(float a, float y)
            {
                float flare = roots ? 0.55f * Mathf.Pow(1f - y, 4f) * (0.45f + 0.55f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2.5f + phase)), 1.6f)) : 0.10f * Mathf.Pow(1f - y, 3f);
                float ridge = 0.030f * Mathf.Sin(a * 13f + phase + 0.6f * Mathf.Sin(y * 5f)) + 0.018f * Mathf.Sin(a * 5f + phase * 2f);
                return at + Radial(a) * (r * (1f + flare + ridge)) + Y * (h * y - (y <= 0f ? 0.08f : 0f));
            }
            Cloth(sides * 3, 7, (u, v) => Bark(-u * Tau, 1f - v), (u, v) => Tint(Walnut, 0.95f + 0.35f * Mathf.Sin(u * Tau * 13f + phase)));
            // The cut, a little hollow from use: bark, sapwood, and the rings of the years, uneven and closer to each other near the bark.
            const int around = sides * 3;
            float split = Roll(0f, Tau);
            Vector3 Face(float a, float s) { var p = Bark(a, 1f); return V(Mathf.Lerp(at.x, p.x, s), h + at.y - 0.010f * (1f - s * s), Mathf.Lerp(at.z, p.z, s)); }
            float Year(float a, float s) => s + s * (1f - s) * (0.10f * Mathf.Sin(a * 2f + phase) + 0.05f * Mathf.Sin(a * 5f - phase * 1.7f) + 0.03f * Mathf.Sin(a * 9f + phase * 3f));
            var rows = new List<(float s, Color tone)> { (1f, Tint(Walnut, 1.5f)), (0.935f, Tint(Walnut, 1.7f)), (0.925f, Tint(Split, 0.90f)) };
            for (float s = 0.86f, gap = 0.075f; s > 0.05f; s -= gap, gap = Mathf.Min(0.15f, gap * Roll(1.05f, 1.35f)))
            {
                float dark = Roll(0.72f, 0.82f), half = Roll(0.009f, 0.014f), wood = 0.84f + 0.14f * s;
                rows.Add((s + half * 2f, Tint(Split, wood)));
                rows.Add((s, Tint(Split, dark * wood)));
                rows.Add((s - half, Tint(Split, wood)));
            }
            rows.Add((0f, Tint(Split, 0.74f)));
            for (int j = 0; j < rows.Count; j++)
            for (int i = 0; i <= around; i++)
            {
                float turn = i * Tau / around, a = split + turn, s = Mathf.Max(0f, rows[j].s);
                // The grain runs around the heart; where it closes there is the crack.
                int n = Solid.Add(Face(a, j < 3 ? s : Year(a, s)) + Y * 0.0005f, Y, rows[j].tone, default, new Vector2(s * r, turn * r * 0.7f));
                if (i > 0 && j > 0) Quad(Solid, n - around - 2, n - 1, n, n - around - 1);
            }
            // The crack of a log that dries: wide at the bark, crooked, gone before the heart.
            float stops = Roll(0.28f, 0.45f);
            for (int k = 0; k <= 8; k++)
            {
                float t = k / 8f, s = Mathf.Lerp(0.95f, stops, t), wide = r * 0.030f * Mathf.Pow(1f - t, 0.8f), bent = split + 0.05f * Mathf.Sin(t * 7f + phase) * t + 0.025f * (k % 2 == 0 ? 1f : -1f) * t;
                var mid = Face(bent, s) + Y * 0.0022f;
                var side = Vector3.Cross(Y, Radial(bent)).normalized;
                int n = Solid.Add(mid - side * wide, Y, Tint(Walnut, 0.80f), default, new Vector2(0f, s * r));
                Solid.Add(mid + side * wide, Y, Tint(Walnut, 0.80f), default, new Vector2(0.01f, s * r));
                if (k > 0) Quad(Solid, n - 2, n - 1, n + 1, n);
            }
        }

        // ---------------------------------------------------------------- the fruit of the boy

        /// <summary>Baskets and a low stand heaped with fruit, a kite and a pinwheel: the shop and the playground of a boy.</summary>
        internal void FruitCorner()
        {
            // Two crates and a board make the counter, under a cloth of bright stripes.
            foreach (var x in new[] { -0.52f, 0.52f }) Put0(V(x, 0f, -0.10f), 0f, () => Coffer(0.46f, 0.40f, 0.36f));
            for (int k = 0; k < 3; k++) Plank(V(-0.86f, 0.385f, -0.27f + k * 0.17f), V(0.86f, 0.385f, -0.27f + k * 0.17f), 0.165f, 0.035f, k % 2 == 0 ? Split : Tint(Split, 0.85f), Y);
            var dyes = new[] { Finish(Mustard, 0.1f), Finish(Brick, 0.1f), Finish(Cream, 0.1f), Finish(Teal, 0.1f) };
            for (int k = 0; k < 12; k++)
            {
                float x0 = -0.82f + k * 1.64f / 12f;
                Cloth(2, 14, (u, v) =>
                {
                    float z = Mathf.Lerp(-0.36f, 0.42f, v), over = Mathf.Max(0f, z - 0.20f);
                    return V(x0 + u * 1.64f / 12f, 0.412f - over, z - over * 0.96f + 0.012f * Mathf.Sin((x0 + u * 0.137f) * 17f) * Mathf.Min(1f, over * 9f));
                }, (u, v) => dyes[k % 4]);
            }
            void Woven(Vector3 at, float r, float tall, Action load)
            {
                Vessel(at, 24, (0f, 0f, Wicker), (0f, r * 0.72f, Wicker), (tall * 0.4f, r * 0.90f, Tint(Wicker, 0.92f)), (tall * 0.9f, r, Wicker), (tall, r * 1.03f, Tint(Wicker, 0.8f)), (tall, r * 0.94f, Tint(Wicker, 0.8f)), (tall * 0.6f, r * 0.86f, Tint(Wicker, 0.6f)), (tall * 0.6f, 0f, Tint(Wicker, 0.5f)));
                Bend(t => at + Radial(t * Tau) * (r * 0.99f) + Y * (tall + 0.008f + 0.006f * Mathf.Sin(t * Tau * 11f)), Y, 0.013f, Tint(Wicker, 0.88f), 44, 5);
                Put0(at + Y * (tall * 0.6f), Roll(0f, 360f), load);
            }
            void Heap(float r, float size, int count, Action<Vector3> one)
            {
                for (int i = 0; i < count; i++)
                {
                    float s = Mathf.Sqrt((i + 0.4f) / count);
                    one(Radial(i * 2.4f) * (r * 0.80f * s) + Y * (size * 0.8f + r * 0.62f * (1f - s * s)));
                }
            }
            var guava = new Color(0.62f, 0.80f, 0.25f, 0.3f);
            const float table = 0.415f;
            Woven(V(-0.58f, table, -0.10f), 0.215f, 0.15f, () => Stack(Vector3.zero, AppleRadius, new[] { 7, 6, 3 }, p => Lay("maca", p, Quaternion.Euler(Roll(-32f, 32f), Roll(0f, 360f), Roll(-32f, 32f)), 1f, Roll(0.90f, 1.05f))));
            Woven(V(-0.08f, table, -0.13f), 0.205f, 0.13f, () =>
            {
                // Two hands side by side against the rim, a third across them.
                Lay("banana", V(-0.080f, 0.075f, 0f), Quaternion.Euler(0f, 78f, 10f), 1f, 1f);
                Lay("banana", V(0.080f, 0.075f, 0.01f), Quaternion.Euler(0f, -96f, -10f), 1f, 0.96f);
                Lay("banana", V(0f, 0.155f, 0f), Quaternion.Euler(4f, 168f, 0f), 1f, 1.03f);
            });
            Woven(V(0.44f, table, -0.10f), 0.225f, 0.15f, () => Heap(0.225f, 0.052f, 17, p => { Lump(p, V(0.050f, 0.058f, 0.050f), Tint(guava, Roll(0.85f, 1.1f)), 0f, 0.03f, 10); Lump(p + Y * 0.056f, V(0.012f, 0.007f, 0.012f), Walnut, 0f, 0f, 5); }));

            // On the grass: watermelons, one of them cut, and a wide basket of oranges and pears.
            foreach (var (x, z, turn, s) in new[] { (-1.10f, 0.12f, 20f, 1f), (-1.34f, -0.20f, 75f, 0.9f), (-0.94f, -0.36f, -30f, 0.95f) }) Lay("melancia", V(x, 0.128f * s, z), Quaternion.Euler(0f, turn, 0f), s, 1f);
            Put0(V(-1.02f, 0f, 0.58f), 24f, () => MelonHalf());
            Woven(V(1.02f, 0f, 0.42f), 0.30f, 0.24f, () => Stack(Vector3.zero, OrangeRadius, new[] { 13, 12, 6, 1 }, p => Fruit(p, OrangeRadius, _rng.Next(5) < 2 ? Pear : Orange, p)));
            Woven(V(0.44f, 0f, 0.74f), 0.235f, 0.19f, () => Heap(0.235f, 0.030f, 44, p =>
            {
                // Jabuticabas, black and shining.
                Lump(p, V(0.030f, 0.029f, 0.030f), new Color(0.13f, 0.065f, 0.16f, 0.2f), 0f, 0f, 8);
            }));

            // What he plays with between two customers.
            // The kite leans on the back of the counter, out of everybody's way.
            Put0(V(-0.30f, 0.02f, -0.62f), 180f, Kite, Quaternion.Euler(18f, 0f, 0f));
            Hard(V(-0.30f, 0.40f, -0.60f), V(0.74f, 0.80f, 0.40f));
            Rod(V(0.80f, 0.38f, -0.24f), V(0.86f, 1.12f, -0.26f), 0.010f, Split, 0.008f, 6);
            Pinwheel(V(0.86f, 1.10f, -0.235f), 0.155f);
            // Beside the way, not under his feet.
            Put0(V(-0.50f, 0.004f, 1.04f), 30f, () =>
            {
                // A wooden top with its string.
                Vessel(Vector3.zero, 12, (0f, 0.003f, Iron), (0.016f, 0.005f, Iron), (0.06f, 0.040f, Finish(Brick, 0f)), (0.075f, 0.042f, Finish(Mustard, 0f)), (0.095f, 0.025f, Finish(Teal, 0f)), (0.12f, 0.009f, Split), (0.121f, 0f, Split));
            }, Quaternion.Euler(0f, 0f, 66f));
            Bend(t => V(-0.56f - 0.17f * t, 0.012f, 1.08f + 0.05f * Mathf.Sin(t * 9f)), Y, 0.004f, Rope, 16, 4);
            Hard(V(0f, 0.22f, -0.10f), V(1.72f, 0.44f, 0.56f));
            // High enough that nobody's way goes over the fruit.
            Hard(V(1.02f, 0.20f, 0.42f), V(0.50f, 0.42f, 0.50f));
            Hard(V(0.44f, 0.20f, 0.74f), V(0.40f, 0.42f, 0.40f));
            Hard(V(-1.02f, 0.10f, 0.58f), V(0.26f, 0.22f, 0.26f));
            Hard(V(-1.12f, 0.20f, -0.14f), V(0.62f, 0.42f, 0.62f));
        }

        private void Coffer(float w, float h, float d)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    float y = h * (k + 0.5f) / 3f;
                    Plank(V(-w * 0.5f, y, s * d * 0.5f), V(w * 0.5f, y, s * d * 0.5f), h / 3f - 0.012f, 0.018f, k % 2 == 0 ? Timber : Tint(Timber, 1.15f), Vector3.forward * s);
                    Plank(V(s * w * 0.5f, y, -d * 0.5f), V(s * w * 0.5f, y, d * 0.5f), h / 3f - 0.012f, 0.018f, Timber, X * s);
                }
                for (int q = -1; q <= 1; q += 2) Plank(V(s * (w * 0.5f - 0.02f), 0f, q * (d * 0.5f - 0.02f)), V(s * (w * 0.5f - 0.02f), h, q * (d * 0.5f - 0.02f)), 0.04f, 0.04f, Walnut, X);
            }
        }

        /// <summary>Half of a watermelon as wide as the whole ones, its rind in their two greens.</summary>
        private void MelonHalf()
        {
            Color dark = new Color(0.04f, 0.27f, 0.19f, 0.3f), pale = new Color(0.56f, 0.74f, 0.53f, 0.3f), rind = new Color(0.86f, 0.92f, 0.70f, 0.3f), flesh = new Color(0.92f, 0.15f, 0.17f, 0.3f);
            const float s = 0.88f;
            Cloth(80, 12, (u, v) => (Radial(u * Tau) * (0.152f * Mathf.Sin(v * Mathf.PI * 0.5f)) + Y * (0.005f + 0.135f * (1f - Mathf.Cos(v * Mathf.PI * 0.5f)))) * s,
                (u, v) => Mathf.Sin(u * Tau * 9f + 1.1f * Mathf.Sin(v * 11f)) > 0f ? dark : pale);
            Vessel(V(0f, 0.005f * s, 0f), 24, (0.135f * s, 0.152f * s, rind), (0.137f * s, 0.149f * s, rind), (0.138f * s, 0.134f * s, rind), (0.1385f * s, 0.131f * s, flesh), (0.1395f * s, 0f, Tint(flesh, 1.08f)));
            for (int i = 0; i < 18; i++) Lump((Radial(i * 2.4f) * (0.045f + 0.0165f * Mathf.Sqrt(i)) + Y * 0.146f) * s, V(0.0045f, 0.003f, 0.007f), Char, i * 137f, 0f, 5);
        }

        /// <summary>A diamond kite of thin cloth, its tail of ribbons on the grass. Looks to its front.</summary>
        private void Kite()
        {
            const float w = 0.36f, up = 0.30f, down = 0.62f;
            var dyes = new[] { Finish(Brick, 0.63f), Finish(Mustard, 0.63f), Finish(Teal, 0.63f), Finish(Cream, 0.63f) };
            var hub = Y * (down + 0.03f);
            Vector3 Tip(int k) => k == 0 ? hub + Y * up : k == 1 ? hub + X * w : k == 2 ? hub - Y * down : hub - X * w;
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = Tip(k), b = Tip((k + 1) % 4);
                Cloth(4, 4, (u, v) => Vector3.Lerp(hub, Vector3.Lerp(a, b, u), v) - Vector3.forward * (0.03f * v * (1f - v)), (u, v) => dyes[k], (u, v) => 0.05f * v * (1f - v));
                Rod(a, b, 0.004f, Rope, 0.004f, 4);
            }
            Rod(Tip(0), Tip(2), 0.007f, Split, 0.007f, 5);
            Bend(t => Vector3.Lerp(Tip(3), Tip(1), t) - Vector3.forward * (0.035f * Mathf.Sin(t * Mathf.PI)), Y, 0.007f, Split, 8, 5);
            Bend(t => Tip(2) + V(0.10f * Mathf.Sin(t * 8f), -0.02f, 0.02f + 0.62f * t), Y, 0.004f, Rope, 18, 4);
            for (int k = 0; k < 5; k++)
            {
                float t = (k + 0.7f) / 5f;
                var p = Tip(2) + V(0.10f * Mathf.Sin(t * 8f), -0.010f, 0.02f + 0.62f * t);
                for (int s = -1; s <= 1; s += 2) Cloth(2, 1, (u, v) => p + V(s * 0.055f * u, 0.004f + 0.012f * u, (v - 0.5f) * 0.035f * u), (u, v) => dyes[k % 4]);
            }
        }

        /// <summary>A paper pinwheel facing the front.</summary>
        private void Pinwheel(Vector3 c, float r)
        {
            var dyes = new[] { Finish(Brick, 0.1f), Finish(Mustard, 0.1f), Finish(Teal, 0.1f), Finish(Cream, 0.1f) };
            for (int k = 0; k < 8; k++)
            {
                float a = k * Tau / 8f;
                Vector3 P(float angle, float d, float lift) => c + V(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * d + Vector3.forward * lift;
                Cloth(5, 3, (u, v) => Vector3.Lerp(P(a, r * u, 0.004f), P(a + 0.72f * (1f - 0.35f * u), r * u * 0.86f, 0.004f + 0.030f * Mathf.Sin(u * Mathf.PI)), v), (u, v) => dyes[k % 4]);
            }
            Lump(c + Vector3.forward * 0.018f, V(0.014f, 0.014f, 0.012f), Gold, 0f, 0f, 8);
        }
    }
}
