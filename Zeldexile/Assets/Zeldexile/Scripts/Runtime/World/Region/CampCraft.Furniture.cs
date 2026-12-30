using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>What fills the taverns, the manors and the barn. Every piece stands on y = 0 and looks to its front (z).</summary>
    internal sealed partial class CampCraft
    {
        private static readonly Color Pewter = new Color(0.55f, 0.56f, 0.55f, 0.2f), Wax = new Color(0.94f, 0.86f, 0.66f, 0.3f), Foam = new Color(0.96f, 0.91f, 0.80f, 0.3f);
        private static readonly Color Bread = new Color(0.74f, 0.46f, 0.20f, 0.3f), Cheese = new Color(0.93f, 0.72f, 0.27f, 0.3f), Bottle = new Color(0.10f, 0.29f, 0.18f, 0.2f);
        private static readonly Color Amber = new Color(0.55f, 0.25f, 0.06f, 0.2f), Oaken = new Color(0.40f, 0.235f, 0.13f, 0f), Page = new Color(0.90f, 0.82f, 0.62f, 0.1f);

        // ---------------------------------------------------------------- small things

        private void Mug(Vector3 p, float turn = 0f)
        {
            Vessel(p, 9, (0f, 0f, Oaken), (0f, 0.048f, Oaken), (0.115f, 0.043f, Timber), (0.115f, 0.036f, Timber), (0.10f, 0.035f, Walnut), (0.10f, 0f, Foam));
            Ring(p + Y * 0.025f, Y, 0.047f, 0.005f, Iron, 9);
            Ring(p + Y * 0.092f, Y, 0.044f, 0.005f, Iron, 9);
            var side = Radial(turn);
            Bend(t => p + side * (0.044f + 0.034f * Mathf.Sin(t * Mathf.PI)) + Y * (0.025f + t * 0.068f), Vector3.Cross(side, Y), 0.007f, Timber, 6, 4);
        }

        private void Plate(Vector3 p, int meal)
        {
            Vessel(p, 14, (0f, 0f, Clay), (0f, 0.07f, Clay), (0.018f, 0.118f, Finish(Linen, 0.3f)), (0.016f, 0.105f, Finish(Linen, 0.3f)), (0.009f, 0.07f, Clay), (0.009f, 0f, Clay));
            if (meal == 0) Lump(p + Y * 0.045f, V(0.075f, 0.045f, 0.052f), Bread, Roll(0f, 360f), 0.05f, 9);
            else if (meal == 1)
            {
                Vessel(p + Y * 0.009f, 12, (0f, 0.07f, Cheese), (0.045f, 0.07f, Cheese), (0.046f, 0.066f, Tint(Cheese, 1.1f)), (0.046f, 0f, Tint(Cheese, 1.1f)));
            }
            else Stack(p + Y * 0.009f, 0.046f, new[] { 3 }, at => Fruit(at, 0.046f, meal == 2 ? Orange : Pear, at - p, true), true);
        }

        private void Candle(Vector3 p, float tall = 0.10f, bool dish = true)
        {
            if (dish) Vessel(p, 10, (0f, 0f, Brass), (0f, 0.05f, Brass), (0.014f, 0.058f, Brass), (0.010f, 0.05f, Brass), (0.006f, 0f, Brass));
            Rod(p, p + Y * tall, 0.016f, Wax, 0.014f, 7);
            Tongue(p + Y * (tall + 0.006f), 0.011f, 0.058f);
        }

        private void Flagon(Vector3 p, Color glass, float s = 1f)
        {
            Vessel(p, 8, (0f, 0f, glass), (0f, 0.040f * s, glass), (0.13f * s, 0.043f * s, glass), (0.18f * s, 0.018f * s, glass), (0.245f * s, 0.016f * s, glass), (0.25f * s, 0f, Sack));
        }

        private void Jar(Vector3 p, Color glaze, float s = 1f) =>
            Vessel(p, 10, (0f, 0f, Clay), (0f, 0.05f * s, Clay), (0.07f * s, 0.075f * s, Finish(glaze, 0.3f)), (0.13f * s, 0.066f * s, Finish(glaze, 0.3f)), (0.155f * s, 0.045f * s, Clay), (0.17f * s, 0.055f * s, Sack), (0.185f * s, 0.05f * s, Sack), (0.19f * s, 0f, Sack));

        private void Books(Vector3 p, Vector3 along, int count)
        {
            var dyes = new[] { Russet, Peacock, Indigo, Leather, Walnut };
            float x = 0f;
            for (int i = 0; i < count; i++)
            {
                float thick = Roll(0.028f, 0.05f), tall = Roll(0.17f, 0.23f);
                Plank(p + along * (x + thick * 0.5f), p + along * (x + thick * 0.5f) + Y * tall, 0.15f, thick, Finish(dyes[_rng.Next(dyes.Length)], 0.3f), along);
                x += thick + 0.003f;
            }
        }

        // ---------------------------------------------------------------- tables and seats

        /// <summary>A long table of thick boards on trestles, laid with what the last guests left.</summary>
        internal void Table(float length, float width = 0.86f, bool laid = true)
        {
            const float h = 0.77f;
            for (int i = 0; i < 4; i++) Plank(V(-length / 2f, h, (i - 1.5f) * width / 4f), V(length / 2f, h, (i - 1.5f) * width / 4f), width / 4f - 0.006f, 0.055f, Tint(Timber, 1.06f), Y);
            foreach (var s in new[] { -1f, 1f })
            {
                float x = s * (length / 2f - 0.26f);
                Plank(V(x, h - 0.065f, -width * 0.43f), V(x, h - 0.065f, width * 0.43f), 0.10f, 0.075f, Walnut, Y);
                for (int e = -1; e <= 1; e += 2) Plank(V(x, 0f, e * width * 0.40f), V(x, h - 0.08f, e * width * 0.20f), 0.09f, 0.075f, Walnut, X);
                Plank(V(x, 0.26f, -width * 0.30f), V(x, 0.26f, width * 0.30f), 0.085f, 0.05f, Walnut, X);
            }
            Plank(V(-length / 2f + 0.2f, 0.26f, 0f), V(length / 2f - 0.2f, 0.26f, 0f), 0.09f, 0.05f, Walnut, Y);
            Hard(Y * (h * 0.5f + 0.01f), V(length, h + 0.03f, width));
            if (!laid) return;
            const float top = h + 0.028f;
            Candle(V(Roll(-0.1f, 0.1f), top, Roll(-0.05f, 0.05f)));
            int seats = Mathf.RoundToInt(length / 0.62f);
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < seats; i++)
            {
                if (_rng.Next(4) == 0) continue;
                float x = (i + 0.5f) / seats * length - length / 2f + Roll(-0.05f, 0.05f);
                Mug(V(x + 0.13f, top, s * Roll(0.20f, 0.27f)), Roll(0f, Tau));
                if (_rng.Next(5) > 1) Plate(V(x - 0.07f, top, s * Roll(0.24f, 0.29f)), _rng.Next(4));
            }
            Flagon(V(length * 0.24f, top, 0.03f), _rng.Next(2) == 0 ? Bottle : Amber);
        }

        internal void Stool()
        {
            Vessel(Vector3.zero, 12, (0.43f, 0f, Timber), (0.43f, 0.165f, Timber), (0.475f, 0.17f, Timber), (0.48f, 0.155f, Tint(Timber, 1.15f)), (0.48f, 0f, Tint(Timber, 1.15f)));
            for (int i = 0; i < 3; i++) Rod(Radial(i * Tau / 3f) * 0.20f, Radial(i * Tau / 3f) * 0.10f + Y * 0.44f, 0.022f, Walnut, 0.019f, 6);
            Hard(Y * 0.24f, V(0.34f, 0.48f, 0.34f));
        }

        internal void Chair(Color seat, bool rocking = false)
        {
            float lean = rocking ? 0.11f : 0.05f;
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 0.21f, rocking ? 0.05f : 0f, 0.20f), V(s * 0.20f, rocking ? 0.66f : 0.46f, 0.19f), 0.021f, Walnut, 0.018f, 6);
                Rod(V(s * 0.20f, rocking ? 0.05f : 0f, -0.19f), V(s * 0.18f, 1.06f, -0.24f - lean), 0.022f, Walnut, 0.016f, 6);
                if (!rocking) continue;
                Bend(t => V(s * 0.21f, 0.03f + 0.16f * Mathf.Pow(2f * t - 1f, 2f), Mathf.Lerp(-0.48f, 0.42f, t)), X, 0.021f, Timber, 10, 6);
                Plank(V(s * 0.22f, 0.67f, 0.24f), V(s * 0.205f, 0.66f, -0.27f), 0.06f, 0.025f, Timber, Y);
            }
            for (int k = 0; k < 4; k++) Plank(V(-0.19f, 0.58f + k * 0.135f, -0.215f - lean * (0.25f + k * 0.21f)), V(0.19f, 0.58f + k * 0.135f, -0.215f - lean * (0.25f + k * 0.21f)), 0.075f, 0.018f, Timber, Vector3.forward);
            // A frame of rods and the woven seat between them, worn hollow by whoever sat here.
            foreach (var z in new[] { 0.215f, -0.205f }) Rod(V(-0.215f, 0.462f, z), V(0.215f, 0.462f, z), 0.019f, Walnut, -1f, 9);
            foreach (var x in new[] { -0.215f, 0.215f }) Rod(V(x, 0.462f, -0.205f), V(x, 0.462f, 0.215f), 0.019f, Walnut, -1f, 9);
            Cloth(12, 12, (u, v) => V((0.5f - u) * 0.436f, 0.478f - 0.030f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) - 0.012f * (Mathf.Pow(Mathf.Abs(2f * u - 1f), 8f) + Mathf.Pow(Mathf.Abs(2f * v - 1f), 8f)), (v - 0.5f) * 0.436f + 0.005f), (u, v) => Wicker);
            Cushion(V(0f, 0.494f, 0.005f), 0.198f, 0.192f, 0.033f, Finish(seat, 0.1f), Tint(Finish(seat, 0.1f), 1.5f));
            // The bows that hold it to the back.
            for (int s = -1; s <= 1; s += 2) for (int k = -1; k <= 1; k += 2) Bend(t => V(s * 0.185f + k * 0.030f * Mathf.Sin(t * Mathf.PI), 0.492f - 0.030f * t + 0.018f * Mathf.Sin(t * Tau), -0.222f - 0.012f * Mathf.Sin(t * Mathf.PI)), Vector3.forward, 0.0042f, Tint(Finish(seat, 0.1f), 1.5f), 9, 5);
            if (rocking) Cushion(V(0f, 0.795f, -0.232f - lean * 0.55f), 0.165f, 0.165f, 0.036f, Finish(Cream, 0.1f), Finish(seat, 0.1f), true, Quaternion.Euler(84f, 0f, 0f));
            foreach (var z in new[] { 0.19f, -0.20f }) Rod(V(-0.20f, 0.22f, z), V(0.20f, 0.22f, z), 0.013f, Walnut, -1f, 5);
            Hard(V(0f, 0.27f, 0f), V(0.44f, 0.54f, 0.44f));
            Hard(V(0f, 0.75f, -0.24f), V(0.42f, 0.6f, 0.10f), true);
        }

        internal void Rug(float length, float width)
        {
            Fabric(10, 6, (u, v) => V((u - 0.5f) * length, 0.016f + 0.004f * Mathf.Sin(u * 13f + v * 7f), (v - 0.5f) * width), new Color(0.60f, 0.17f, 0.10f, 0.60f));
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 22; i++)
            {
                float z = (i / 21f - 0.5f) * width * 0.98f;
                Rod(V(s * length * 0.5f, 0.012f, z), V(s * (length * 0.5f + 0.055f), 0.008f, z + Roll(-0.01f, 0.01f)), 0.005f, Linen, 0.003f, 3);
            }
        }

        // ---------------------------------------------------------------- the bar

        /// <summary>The counter: the guests stand at its front (z).</summary>
        internal void Counter(float length)
        {
            const float h = 1.06f, d = 0.56f;
            int boards = Mathf.RoundToInt(length / 0.19f);
            for (int i = 0; i < boards; i++)
            {
                float x = ((i + 0.5f) / boards - 0.5f) * length;
                Plank(V(x, 0.10f, d * 0.40f), V(x, h - 0.05f, d * 0.40f), length / boards - 0.006f, 0.035f, i % 2 == 0 ? Timber : Oaken, Vector3.forward);
            }
            Plank(V(-length / 2f, 0.06f, d * 0.42f), V(length / 2f, 0.06f, d * 0.42f), 0.13f, 0.05f, Walnut, Vector3.forward);
            Plank(V(-length / 2f, h - 0.12f, d * 0.43f), V(length / 2f, h - 0.12f, d * 0.43f), 0.10f, 0.05f, Walnut, Vector3.forward);
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 3; k++) Plank(V(s * length / 2f, 0.08f, (k - 1) * d * 0.29f), V(s * length / 2f, h - 0.04f, (k - 1) * d * 0.29f), d * 0.29f, 0.035f, Oaken, X * s);
            for (int k = 0; k < 3; k++) Plank(V(-length / 2f - 0.07f, h, (k - 1) * 0.225f + 0.02f), V(length / 2f + 0.07f, h, (k - 1) * 0.225f + 0.02f), 0.222f, 0.06f, Tint(Split, 0.78f), Y);
            Bend(t => V((t - 0.5f) * length, 0.20f, d * 0.40f + 0.16f), Y, 0.018f, Brass, 2, 7);
            for (int k = 0; k <= 3; k++) Rod(V((k / 3f - 0.5f) * length * 0.94f, 0.20f, d * 0.40f), V((k / 3f - 0.5f) * length * 0.94f, 0.20f, d * 0.40f + 0.16f), 0.012f, Brass, -1f, 5);
            Hard(V(0f, h * 0.5f, 0.02f), V(length + 0.1f, h + 0.06f, 0.66f));
            const float top = h + 0.031f;
            for (int i = 0; i < 5; i++) Mug(V(-length * 0.42f + i * 0.12f + Roll(-0.01f, 0.01f), top, -0.16f + (i % 2) * 0.11f), Roll(0f, Tau));
            Mug(V(length * 0.10f, top, 0.19f), 1f);
            Plate(V(length * 0.20f, top, 0.12f), 0);
            Candle(V(length * 0.04f, top, 0.16f), 0.14f);
            // At the end of the counter, clear of the face of whoever serves.
            Put0(V(length * 0.43f, top, -0.06f), 0f, () => Keg(0.17f, 0.34f));
            Books(V(length * 0.27f, top + 0.0f, -0.16f), X, 3);
        }

        /// <summary>A little cask on its cradle, lying along x with the tap to the front.</summary>
        private void Keg(float r, float length)
        {
            for (int s = -1; s <= 1; s += 2) Plank(V(-r * 0.9f, 0.03f, s * length * 0.28f), V(r * 0.9f, 0.03f, s * length * 0.28f), 0.05f, 0.06f, Walnut, Y);
            float y = r + 0.05f;
            Put0(V(0f, y, -length * 0.5f), 0f, () => Cask(r, length), Quaternion.Euler(90f, 0f, 0f));
            Rod(V(0f, y - r * 0.45f, length * 0.48f), V(0f, y - r * 0.45f, length * 0.5f + 0.085f), 0.014f, Brass, 0.012f, 6);
            Rod(V(0f, y - r * 0.45f, length * 0.5f + 0.06f), V(0f, y - r * 0.45f - 0.05f, length * 0.5f + 0.07f), 0.010f, Brass, 0.009f, 5);
            Rod(V(-0.03f, y - r * 0.45f + 0.035f, length * 0.5f + 0.05f), V(0.03f, y - r * 0.45f + 0.035f, length * 0.5f + 0.05f), 0.009f, Oaken, -1f, 5);
        }

        /// <summary>Staves and hoops standing on y = 0.</summary>
        private void Cask(float r, float length)
        {
            Vessel(Vector3.zero, 14, (0f, 0f, Oaken), (0f, r * 0.80f, Oaken), (length * 0.18f, r * 0.92f, Timber), (length * 0.5f, r, Timber), (length * 0.82f, r * 0.92f, Timber), (length, r * 0.80f, Oaken), (length, r * 0.72f, Walnut),
                (length * 0.965f, r * 0.71f, Walnut), (length * 0.965f, 0f, Split));
            foreach (var (t, w) in new[] { (0.08f, 0.87f), (0.27f, 0.965f), (0.73f, 0.965f), (0.92f, 0.87f) }) Ring(Y * (length * t), Y, r * w, r * 0.045f + 0.004f, Iron, 14);
        }

        /// <summary>Great barrels lying in two tiers against a wall, each with its tap.</summary>
        internal void BarrelRack(int wide = 3)
        {
            const float r = 0.37f, length = 0.92f;
            float run = wide * 0.80f;
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(-run / 2f - 0.08f, 0.12f, s * 0.26f), V(run / 2f + 0.08f, 0.12f, s * 0.26f), 0.12f, 0.16f, Walnut, Y);
                Plank(V(-run / 2f + 0.2f, 0.96f, s * 0.26f), V(run / 2f - 0.2f, 0.96f, s * 0.26f), 0.10f, 0.08f, Walnut, Y);
            }
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < wide - row; i++)
            {
                float x = (i - (wide - row - 1) * 0.5f) * 0.80f, y = 0.20f + r + row * 0.80f;
                Put0(V(x, y, -length * 0.5f), 0f, () => Cask(r, length), Quaternion.Euler(90f, 0f, Roll(-20f, 20f)));
                Rod(V(x, y - 0.17f, length * 0.46f), V(x, y - 0.17f, length * 0.5f + 0.11f), 0.018f, Brass, 0.015f, 6);
                Rod(V(x, y - 0.17f, length * 0.5f + 0.08f), V(x, y - 0.25f, length * 0.5f + 0.09f), 0.013f, Brass, 0.011f, 5);
                Rod(V(x - 0.045f, y - 0.125f, length * 0.5f + 0.06f), V(x + 0.045f, y - 0.125f, length * 0.5f + 0.06f), 0.012f, Oaken, -1f, 5);
            }
            Hard(V(0f, 0.55f, 0f), V(run, 1.1f, length));
            Hard(V(0f, 1.35f, 0f), V(run - 0.8f, 0.7f, length));
        }

        /// <summary>Shelves on a wall (its back at z = 0), full of bottles, jars, mugs and plates.</summary>
        internal void Shelves(float length, float from, int rows, bool closedBelow)
        {
            const float d = 0.27f;
            for (int k = 0; k < rows; k++)
            {
                float y = from + k * 0.42f;
                Plank(V(-length / 2f, y, d * 0.5f), V(length / 2f, y, d * 0.5f), d, 0.035f, Timber, Y);
                float x = -length / 2f + 0.10f;
                while (x < length / 2f - 0.10f)
                {
                    var p = V(x, y + 0.018f, d * 0.5f + Roll(-0.03f, 0.03f));
                    int kind = _rng.Next(8);
                    if (kind < 3) { Flagon(p, kind == 0 ? Amber : kind == 1 ? Bottle : Tint(Bottle, 1.7f), Roll(0.9f, 1.15f)); x += 0.115f; }
                    else if (kind < 5) { Jar(p, kind == 3 ? Peacock : Russet, Roll(0.85f, 1.15f)); x += 0.185f; }
                    else if (kind == 5) { Mug(p, Roll(0f, Tau)); x += 0.15f; }
                    else if (kind == 6) { Put0(p + V(0.05f, 0.10f, -0.06f), 0f, () => Plate(Vector3.zero, 9), Quaternion.Euler(76f, 0f, 0f)); x += 0.24f; }
                    else x += 0.12f;
                }
            }
            foreach (var x in new[] { -length / 2f, 0f, length / 2f }) Plank(V(x, closedBelow ? 0f : from - 0.16f, d * 0.46f), V(x, from + (rows - 1) * 0.42f + 0.34f, d * 0.46f), d * 0.92f, 0.035f, Walnut, X);
            if (!closedBelow) return;
            Plank(V(-length / 2f, from - 0.05f, 0.21f), V(length / 2f, from - 0.05f, 0.21f), 0.44f, 0.045f, Tint(Split, 0.75f), Y);
            int doors = Mathf.Max(2, Mathf.RoundToInt(length / 0.52f));
            for (int i = 0; i < doors; i++)
            {
                float x = ((i + 0.5f) / doors - 0.5f) * length, w = length / doors;
                Plank(V(x, 0.08f, 0.40f), V(x, from - 0.09f, 0.40f), w - 0.012f, 0.03f, Timber, Vector3.forward);
                foreach (var y in new[] { 0.20f, from - 0.20f }) Plank(V(x - w * 0.42f, y, 0.418f), V(x + w * 0.42f, y, 0.418f), 0.06f, 0.014f, Walnut, Vector3.forward);
                Lump(V(x + (i % 2 == 0 ? 0.4f : -0.4f) * w, from * 0.55f, 0.43f), V(0.016f, 0.016f, 0.016f), Brass, 0f, 0f, 6);
            }
            Hard(V(0f, from * 0.5f, 0.21f), V(length, from, 0.44f));
        }

        // ---------------------------------------------------------------- light

        /// <summary>A cartwheel hung from a beam, with its ring of candles. The hook is at y = 0.</summary>
        internal void Chandelier(float drop, float r = 0.62f)
        {
            var hub = Y * -drop;
            Rod(Vector3.zero, hub + Y * 0.62f, 0.012f, Iron, -1f, 5);
            Bend(t => hub + Radial(t * Tau) * r, Y, 0.040f, Oaken, 24, 6);
            for (int i = 0; i < 4; i++) Rod(hub + Radial(i * Tau / 8f) * r, hub - Radial(i * Tau / 8f) * r, 0.022f, Timber, -1f, 6);
            Vessel(hub - Y * 0.05f, 10, (0f, 0f, Iron), (0f, 0.055f, Iron), (0.10f, 0.055f, Iron), (0.10f, 0f, Iron));
            for (int i = 0; i < 4; i++) Rod(hub + Radial(i * Tau / 4f) * r * 0.97f, hub + Y * 0.62f, 0.007f, Iron, -1f, 4);
            for (int i = 0; i < 8; i++)
            {
                var p = hub + Radial(i * Tau / 8f + 0.2f) * r + Y * 0.04f;
                Candle(p, Roll(0.07f, 0.12f));
            }
            Lamps.Add(hub + Y * 0.1f);
        }

        /// <summary>A lantern on an iron arm; the wall is at z = 0.</summary>
        internal void WallLamp()
        {
            Plank(V(0f, -0.15f, 0.015f), V(0f, 0.15f, 0.015f), 0.08f, 0.03f, Walnut, Vector3.forward);
            Bend(t => V(0f, 0.08f + 0.10f * Mathf.Sin(t * Mathf.PI * 0.8f), 0.02f + t * 0.30f), X, 0.013f, Iron, 8, 5);
            Bend(t => V(0f, -0.10f + 0.22f * t, 0.02f + 0.20f * t), X, 0.009f, Iron, 6, 4);
            Put0(V(0f, -0.37f, 0.31f), 0f, LampBody);
        }

        // ---------------------------------------------------------------- the hearths

        /// <summary>Logs burning on iron dogs, with a pot hanging over them. Looks to the front.</summary>
        internal void HearthFire(bool pot)
        {
            Lump(Y * 0.015f, V(0.52f, 0.045f, 0.32f), Tint(Hearthstone, 0.8f), 0f, 0.06f, 14);
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * 0.42f, 0f, 0.30f), V(s * 0.42f, 0.36f, 0.30f), 0.020f, Iron, 0.017f, 6);
                Lump(V(s * 0.42f, 0.38f, 0.30f), V(0.032f, 0.036f, 0.032f), Brass, 0f, 0f, 7);
                Rod(V(s * 0.42f, 0.13f, 0.30f), V(s * 0.42f, 0.13f, -0.28f), 0.018f, Iron, -1f, 5);
            }
            foreach (var (y, z, r, turn) in new[] { (0.205f, 0.14f, 0.075f, 2f), (0.21f, -0.05f, 0.085f, -3f), (0.20f, -0.21f, 0.07f, 1f), (0.335f, 0.03f, 0.07f, 6f), (0.32f, -0.14f, 0.06f, -8f) })
            {
                var d = Quaternion.Euler(0f, turn, Roll(-2f, 2f)) * X * Roll(0.44f, 0.56f);
                Rod(V(0f, y, z) - d, V(0f, y, z) + d, r, Tint(Walnut, 0.7f), r * 0.9f, 8);
                for (int s = -1; s <= 1; s += 2) Rod(V(0f, y, z) + d * s, V(0f, y, z) + d * (s * 1.008f), r * 0.8f, Split, r * 0.8f, 8);
            }
            for (int i = 0; i < 18; i++) Lump(V(Roll(-0.40f, 0.40f), Roll(0.06f, 0.13f), Roll(-0.24f, 0.22f)), V(0.055f, 0.04f, 0.05f), new Color(1f, Roll(0.22f, 0.38f), 0.04f, 0.7f), i * 50f, 0.12f, 6);
            Blaze(V(0f, 0.19f, 0f), 0.42f, 0.20f, pot ? 0.52f : 0.78f);
            Halo(Y * 0.42f, 1.5f, new Color(1f, 0.44f, 0.11f), 0.42f);
            if (!pot) return;
            Rod(V(0f, 1.62f, -0.02f), V(0f, 1.04f, -0.02f), 0.010f, Iron, -1f, 4);
            Bend(t => V(Mathf.Cos(t * Mathf.PI) * 0.23f, 0.86f + Mathf.Sin(t * Mathf.PI) * 0.19f, -0.02f), Vector3.forward, 0.011f, Iron, 10, 5);
            Vessel(V(0f, 0.56f, -0.02f), 14, (0f, 0f, Char), (0.01f, 0.12f, Char), (0.09f, 0.225f, Iron), (0.20f, 0.245f, Iron), (0.29f, 0.20f, Iron), (0.33f, 0.225f, Iron), (0.325f, 0.20f, Iron), (0.27f, 0.19f, Char), (0.27f, 0f, new Color(0.62f, 0.36f, 0.12f, 0.38f)));
        }

        /// <summary>The wood stove of a country kitchen: whitewashed brick, an iron top with its rings, pots, and a pipe up to the flue.</summary>
        internal void Stove(float pipe)
        {
            var lime = new Color(0.84f, 0.74f, 0.58f, 0.3f);
            const float w = 0.92f, h = 0.84f, d = 0.42f;
            for (int k = 0; k < 6; k++)
            for (int s = 0; s < 4; s++)
            {
                // Courses of brick under the lime.
                float y = k * h / 6f + 0.07f;
                bool side = s > 1;
                float sign = s % 2 == 0 ? 1f : -1f, run = side ? d : w;
                if (s == 0 && k > 1 && k < 5) continue;
                Plank(side ? V(sign * w, y, -d) : V(-w, y, sign * d), side ? V(sign * w, y, d) : V(w, y, sign * d), h / 6f - 0.006f, 0.08f, Tint(lime, Roll(0.92f, 1.05f)), side ? X * sign : Vector3.forward * sign);
            }
            foreach (var (a, b) in new[] { (-w, -0.62f), (-0.10f, 0.10f), (0.62f, w) }) Plank(V(a, 0.42f, d), V(b, 0.42f, d), 0.42f, 0.08f, lime, Vector3.forward);
            Plank(V(-w, 0.03f, 0f), V(w, 0.03f, 0f), d * 2f, 0.06f, Hearthstone, Y);
            // Two mouths: the fire and the ashes; embers glow behind the bars.
            foreach (var x in new[] { -0.36f, 0.36f })
            {
                for (int k = 0; k < 6; k++) Rod(V(x - 0.24f + k * 0.096f, 0.22f, d + 0.02f), V(x - 0.24f + k * 0.096f, 0.62f, d + 0.02f), 0.012f, Iron, -1f, 5);
                foreach (var y in new[] { 0.22f, 0.62f }) Rod(V(x - 0.27f, y, d + 0.02f), V(x + 0.27f, y, d + 0.02f), 0.016f, Iron, -1f, 5);
                Plank(V(x - 0.26f, 0.42f, d - 0.20f), V(x + 0.26f, 0.42f, d - 0.20f), 0.42f, 0.02f, Char, Vector3.forward);
                for (int i = 0; i < 9; i++) Lump(V(x + Roll(-0.20f, 0.20f), Roll(0.24f, 0.32f), d - Roll(0.05f, 0.16f)), V(0.05f, 0.04f, 0.04f), new Color(1f, Roll(0.20f, 0.36f), 0.03f, 0.7f), i * 40f, 0.12f, 6);
                for (int i = 0; i < 3; i++) Tongue(V(x + (i - 1) * 0.13f, 0.28f, d - 0.11f), 0.055f, Roll(0.20f, 0.28f));
            }
            Plank(V(-w - 0.05f, h + 0.02f, 0f), V(w + 0.05f, h + 0.02f, 0f), d * 2f + 0.12f, 0.05f, Iron, Y);
            foreach (var x in new[] { -0.55f, 0f, 0.55f }) for (int k = 1; k <= 3; k++) Ring(V(x, h + 0.046f, 0.06f), Y, 0.055f * k, 0.006f, Tint(Iron, 0.7f), 16);
            Vessel(V(-0.55f, h + 0.045f, 0.06f), 14, (0f, 0f, Iron), (0f, 0.15f, Iron), (0.18f, 0.165f, Iron), (0.20f, 0.175f, Iron), (0.215f, 0.15f, Copper), (0.24f, 0.05f, Copper), (0.27f, 0.03f, Brass), (0.28f, 0f, Brass));
            Vessel(V(0.55f, h + 0.045f, 0.08f), 14, (0f, 0f, Copper), (0f, 0.10f, Copper), (0.07f, 0.145f, Copper), (0.14f, 0.12f, Copper), (0.17f, 0.05f, Copper), (0.19f, 0.03f, Brass), (0.20f, 0f, Brass));
            Bend(t => V(0.55f + Mathf.Cos(t * Mathf.PI) * 0.11f, h + 0.19f + Mathf.Sin(t * Mathf.PI) * 0.13f, 0.08f), Vector3.forward, 0.008f, Iron, 8, 4);
            Bend(t => V(0.66f + t * 0.13f, h + 0.10f + t * 0.10f, 0.08f), Vector3.forward, 0.020f, Copper, 4, 6);
            Rod(V(0f, h, -0.22f), V(0f, pipe, -0.22f), 0.085f, Iron, 0.085f, 10);
            foreach (var y in new[] { h + 0.05f, 1.55f, 2.25f }) Ring(V(0f, y, -0.22f), Y, 0.092f, 0.014f, Tint(Iron, 0.8f), 12);
            Hard(V(0f, h * 0.5f, 0f), V(w * 2f + 0.1f, h + 0.08f, d * 2f + 0.1f));
            Hard(V(0f, 1.6f, -0.22f), V(0.2f, 1.6f, 0.2f), true);
            Halo(V(-0.36f, 0.36f, d + 0.04f), 0.8f, new Color(1f, 0.44f, 0.11f), 0.34f);
        }

        // ---------------------------------------------------------------- the bedrooms

        /// <summary>A bed with its head at the back (-z).</summary>
        internal void Bed(Color quilt, bool wide = false)
        {
            float w = wide ? 0.72f : 0.48f;
            const float l = 1.02f;
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(V(s * w, 0f, -l), V(s * w, 1.08f, -l), 0.036f, Walnut, 0.030f);
                Rod(V(s * w, 0f, l), V(s * w, 0.70f, l), 0.036f, Walnut, 0.030f);
                Lump(V(s * w, 1.10f, -l), V(0.045f, 0.045f, 0.045f), Timber, 0f, 0f, 8);
                Lump(V(s * w, 0.72f, l), V(0.045f, 0.045f, 0.045f), Timber, 0f, 0f, 8);
                Plank(V(s * w, 0.34f, -l), V(s * w, 0.34f, l), 0.17f, 0.04f, Timber, X * s);
            }
            for (int k = 0; k < 3; k++) Plank(V(-w, 0.55f + k * 0.17f, -l), V(w, 0.55f + k * 0.17f, -l), 0.15f, 0.028f, Tint(Timber, 1f + 0.06f * k), Vector3.forward);
            Plank(V(-w, 0.475f, l), V(w, 0.475f, l), 0.27f, 0.028f, Timber, Vector3.forward);
            // The straps under the straw.
            Plank(V(0f, 0.352f, -l + 0.02f), V(0f, 0.352f, l - 0.02f), w * 2f - 0.04f, 0.022f, Walnut, Y);
            Plank(V(0f, 0.45f, -l + 0.03f), V(0f, 0.45f, l - 0.03f), w * 2f - 0.06f, 0.17f, Finish(Linen, 0.1f), Y);
            Fabric(36, 14, (u, v) =>
            {
                float z = Mathf.Lerp(-0.42f, l - 0.05f, v);
                var p = Hung((u - 0.5f) * 2f * (w + 0.35f), w, 0f, z);
                return V(p.x, 0.560f + 0.010f * Mathf.Sin(p.x * 13f + z * 6f) * Mathf.Clamp01(1f - p.y * 12f) - p.y, z);
            }, new Color(quilt.r, quilt.g, quilt.b, 0.60f), null, true);
            // The sheet turned down over its edge falls with it.
            Fabric(32, 3, (u, v) =>
            {
                float z = Mathf.Lerp(-0.52f, -0.34f, v);
                var p = Hung((u - 0.5f) * 2f * (w + 0.29f), w, 0.011f, z);
                return V(p.x, 0.577f + 0.010f * Mathf.Sin(p.x * 13f + z * 6f) * Mathf.Clamp01(1f - p.y * 12f) - 0.004f * v - p.y, z);
            }, Finish(Linen, 0.1f), null, true);
            for (int k = 0; k < (wide ? 2 : 1); k++) Cushion(V(wide ? (k - 0.5f) * 0.66f : 0f, 0.605f, -l + 0.27f), 0.29f, 0.175f, 0.082f, Finish(Cream, 0.1f), Finish(new Color(quilt.r, quilt.g, quilt.b), 0.1f), false, Quaternion.Euler(-4f, Roll(-6f, 6f), 0f));
            Hard(V(0f, 0.32f, 0f), V(w * 2f, 0.6f, l * 2f));
        }

        /// <summary>A cloth laid over a bed: how far to the side a point of it comes and how far down it hangs. along: metres
        /// from its middle, measured on the cloth. It rounds the edge clear of the rail and of the posts, and falls straight.</summary>
        private static Vector2 Hung(float along, float half, float over, float z)
        {
            float flat = half - 0.02f, r = 0.072f + over, a = Mathf.Abs(along) - flat, side = Mathf.Sign(along);
            if (a <= 0f) return new Vector2(along, 0f);
            var turn = a / r;
            if (turn < Mathf.PI * 0.5f) return new Vector2(side * (flat + r * Mathf.Sin(turn)), r * (1f - Mathf.Cos(turn)));
            var fall = a - r * Mathf.PI * 0.5f;
            // The folds only open outwards.
            var fold = Mathf.Min(1f, fall * 5f) * (0.011f * (1f + Mathf.Sin(z * 15f + side)) + 0.004f * (1f + Mathf.Sin(z * 34f)));
            return new Vector2(side * (flat + r + fold), r + fall);
        }

        internal void NightStand()
        {
            foreach (var (x, z) in new[] { (-0.18f, -0.15f), (0.18f, -0.15f), (-0.18f, 0.15f), (0.18f, 0.15f) }) Rod(V(x, 0f, z), V(x, 0.56f, z), 0.019f, Walnut, -1f, 6);
            Plank(V(-0.24f, 0.57f, 0f), V(0.24f, 0.57f, 0f), 0.40f, 0.03f, Timber, Y);
            Plank(V(-0.18f, 0.47f, 0.15f), V(0.18f, 0.47f, 0.15f), 0.14f, 0.022f, Timber, Vector3.forward);
            Lump(V(0f, 0.47f, 0.17f), V(0.014f, 0.014f, 0.014f), Brass, 0f, 0f, 6);
            Candle(V(0.06f, 0.586f, 0f), 0.09f);
            Books(V(-0.17f, 0.586f, -0.02f), X, 2);
            Hard(Y * 0.3f, V(0.48f, 0.6f, 0.40f));
        }

        internal void Wardrobe(Color paint)
        {
            const float w = 0.62f, h = 1.92f, d = 0.29f;
            var body = Finish(paint, 0f);
            for (int s = -1; s <= 1; s += 2) Plank(V(s * w, 0.06f, 0f), V(s * w, h, 0f), d * 2f, 0.035f, body, X * s);
            Plank(V(-w, 1f, -d), V(w, 1f, -d), h - 0.1f, 0.02f, Walnut, Vector3.back);
            Plank(V(-w - 0.06f, h + 0.02f, 0f), V(w + 0.06f, h + 0.02f, 0f), d * 2f + 0.12f, 0.06f, Tint(body, 0.85f), Y);
            Plank(V(-w, 0.10f, 0f), V(w, 0.10f, 0f), d * 2f, 0.05f, Walnut, Y);
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(s * w * 0.5f, 0.15f, d), V(s * w * 0.5f, h - 0.03f, d), w - 0.012f, 0.03f, Tint(body, 1.05f), Vector3.forward);
                foreach (var (from, to) in new[] { (0.28f, 0.90f), (1.04f, 1.76f) }) Plank(V(s * w * 0.5f, from, d + 0.018f), V(s * w * 0.5f, to, d + 0.018f), w - 0.20f, 0.014f, Tint(body, 1.3f), Vector3.forward);
                Lump(V(s * 0.05f, 0.98f, d + 0.035f), V(0.018f, 0.018f, 0.018f), Brass, 0f, 0f, 6);
            }
            Hard(V(0f, h * 0.5f, 0f), V(w * 2f, h, d * 2f));
        }

        internal void Trunk(Color cloth)
        {
            Chest();
            Fabric(6, 4, (u, v) => V((u - 0.5f) * 0.5f, 0.515f + 0.01f * Mathf.Sin(u * 11f) - 0.35f * Mathf.Pow(Mathf.Max(0f, Mathf.Abs(v - 0.5f) - 0.25f), 1.1f), (v - 0.5f) * 0.5f), Finish(cloth, 0.60f), null, true);
        }

        // ---------------------------------------------------------------- on the walls

        /// <summary>Strings of garlic, peppers and herbs under a beam, along x.</summary>
        internal void Herbs(float length)
        {
            Rod(V(-length / 2f, 0f, 0f), V(length / 2f, 0f, 0f), 0.014f, Timber, -1f, 5);
            int count = Mathf.RoundToInt(length / 0.24f);
            for (int i = 0; i < count; i++)
            {
                float x = ((i + 0.5f) / count - 0.5f) * length;
                int kind = _rng.Next(3);
                Rod(V(x, 0f, 0f), V(x, -0.12f, 0f), 0.005f, Rope, -1f, 3);
                if (kind == 0) for (int k = 0; k < 9; k++) Lump(V(x, -0.12f - k * 0.035f, 0f) + Radial(k * 2.1f) * 0.032f, V(0.024f, 0.024f, 0.024f), Finish(Cream, 0.3f), k * 40f, 0.05f, 6);
                else if (kind == 1) for (int k = 0; k < 14; k++) Rod(V(x, -0.12f - k * 0.024f, 0f), V(x, -0.17f - k * 0.024f, 0f) + Radial(k * 2.3f) * 0.05f, 0.011f, Finish(Brick, 0.3f), 0.003f, 5);
                else for (int k = 0; k < 9; k++) Leaf(V(x, -0.10f, 0f), (V(0f, -1f, 0f) + Radial(k * 0.7f) * 0.32f).normalized, Roll(0.20f, 0.30f), 0.045f, Finish(Leafy, 0.1f));
            }
        }

        /// <summary>A shield, crossed tools or a woven hanging; the wall is at z = 0.</summary>
        internal void Hanging(Color dye, float width = 0.9f, float height = 1.3f)
        {
            Rod(V(-width * 0.56f, 0f, 0.04f), V(width * 0.56f, 0f, 0.04f), 0.018f, Walnut, -1f, 6);
            for (int s = -1; s <= 1; s += 2) Lump(V(s * width * 0.57f, 0f, 0.04f), V(0.03f, 0.03f, 0.03f), Brass, 0f, 0f, 6);
            Fabric(12, 10, (u, v) => V((0.5f - u) * width, -v * (height - 0.10f * Mathf.Abs(2f * u - 1f)), 0.045f + 0.012f * Mathf.Sin(u * 19f) * v), new Color(dye.r, dye.g, dye.b, 0.55f), null, true);
        }

        internal void ToolRack()
        {
            Plank(V(-1.1f, 1.62f, 0.03f), V(1.1f, 1.62f, 0.03f), 0.12f, 0.04f, Walnut, Vector3.forward);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.95f + i * 0.38f;
                Rod(V(x, 1.62f, 0.05f), V(x, 1.66f, 0.13f), 0.012f, Iron, -1f, 5);
                Rod(V(x + 0.02f, 0.18f, 0.12f), V(x, 1.72f, 0.09f), 0.018f, Split, 0.016f, 6);
                if (i % 3 == 0) for (int k = 0; k < 4; k++) Bend(t => V(x - 0.105f + k * 0.07f, 0.18f - 0.20f * t, 0.12f + 0.05f * Mathf.Sin(t * Mathf.PI)), X, 0.007f, Iron, 4, 4);
                else if (i % 3 == 1) Plank(V(x, 0.20f, 0.12f), V(x, -0.02f + 0.02f, 0.14f), 0.19f, 0.014f, Iron, Vector3.forward);
                else Bend(t => V(x + Mathf.Sin(t * 2.4f) * 0.34f, 0.20f - 0.02f * t + 0.16f * (1f - Mathf.Cos(t * 1.6f)), 0.12f), Vector3.forward, 0.012f, Iron, 9, 4);
            }
            Hard(V(0f, 0.85f, 0.08f), V(2.2f, 1.7f, 0.16f), true);
        }

        /// <summary>A net with its floats drying on a wall, for the people of the pier.</summary>
        internal void FishNet(float width, float height)
        {
            Vector3 At(float u, float v) => V((u - 0.5f) * width, -height * v - 0.24f * Mathf.Sin(u * Mathf.PI) * (0.35f + 0.65f * v), 0.06f + 0.05f * Mathf.Sin(u * 9f + v * 4f));
            for (int i = 0; i <= 14; i++) { float u = i / 14f; Bend(t => At(u, t), X, 0.005f, Rope, 8, 3); }
            for (int j = 0; j <= 9; j++) { float v = j / 9f; Bend(t => At(t, v), Y, 0.005f, Rope, 14, 3); }
            for (int i = 0; i <= 7; i++) Lump(At(i / 7f, 0f), V(0.045f, 0.045f, 0.045f), i % 2 == 0 ? Finish(Mustard, 0.3f) : Finish(Brick, 0.3f), 0f, 0f, 8);
        }

        // ---------------------------------------------------------------- outside

        /// <summary>A board under its own little roof, full of notes held by nails.</summary>
        internal void NoticeBoard()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Plank(V(s * 0.72f, -0.3f, 0f), V(s * 0.72f, 2.12f, 0f), 0.11f, 0.11f, Walnut, X);
                Plank(V(0f, 2.36f, s * 0.02f), V(0f, 2.12f, s * 0.34f), 1.86f, 0.035f, Finish(Russet, 0f), V(0f, 0.3f, s * 0.24f));
            }
            for (int k = 0; k < 5; k++) Plank(V(-0.70f, 0.98f + k * 0.21f, 0f), V(0.70f, 0.98f + k * 0.21f, 0f), 0.20f, 0.035f, Timber, Vector3.forward);
            for (int k = 0; k < 9; k++)
            {
                var p = V(-0.50f + (k % 4) * 0.33f + Roll(-0.04f, 0.04f), 1.20f + (k / 4) * 0.27f + Roll(-0.03f, 0.03f), 0.022f + 0.002f * k);
                float w = Roll(0.11f, 0.14f), h = Roll(0.13f, 0.18f), turn = Roll(-8f, 8f);
                var q = Quaternion.Euler(0f, 0f, turn);
                Cloth(3, 4, (u, v) => p + q * V((0.5f - u) * w * 2f, (0.5f - v) * h * 2f, 0.018f * v * v), (u, v) => Tint(Page, Mathf.Lerp(0.9f, 1.05f, u)));
                for (int l = 0; l < 4; l++) Plank(p + q * V(-w * 0.75f, h * (0.5f - l * 0.36f), 0.016f), p + q * V(w * (l == 3 ? 0.1f : 0.75f), h * (0.5f - l * 0.36f), 0.016f), 0.010f, 0.002f, Char, Vector3.forward);
                Lump(p + q * V(0f, h * 0.88f, 0.014f), V(0.014f, 0.014f, 0.014f), k % 3 == 0 ? Finish(Brick, 0.3f) : Iron, 0f, 0f, 6);
            }
            Hard(Y * 1.1f, V(1.6f, 2.2f, 0.16f));
        }

        internal enum Emblem { Cauldron, Bridge, Peak }

        /// <summary>The hanging sign of a tavern on an iron arm, seen from both sides; the wall is at z = 0.</summary>
        internal void HangingSign(Emblem emblem)
        {
            Plank(V(0f, -0.34f, 0.02f), V(0f, 0.30f, 0.02f), 0.09f, 0.04f, Walnut, Vector3.forward);
            Rod(V(0f, 0.20f, 0.02f), V(0f, 0.20f, 1.28f), 0.020f, Iron, 0.017f, 6);
            Bend(t => V(0f, -0.24f + 0.42f * Mathf.Sin(t * Mathf.PI * 0.5f), 0.02f + 0.62f * (1f - Mathf.Cos(t * Mathf.PI * 0.5f))), X, 0.013f, Iron, 10, 5);
            Bend(t => V(0f, 0.20f + 0.10f * Mathf.Sin(t * 5f) * (1f - t * 0.5f), 1.28f + 0.09f * Mathf.Sin(t * 3f)), X, 0.012f, Iron, 9, 5);
            foreach (var z in new[] { 0.42f, 1.10f }) for (int k = 0; k < 3; k++) Ring(V(0f, 0.165f - k * 0.045f, z), k % 2 == 0 ? X : Vector3.forward, 0.026f, 0.006f, Iron, 8);
            var mid = V(0f, -0.30f, 0.76f);
            for (int k = 0; k < 4; k++) Plank(mid + V(0f, 0.27f - k * 0.18f, -0.44f), mid + V(0f, 0.27f - k * 0.18f, 0.44f), 0.176f, 0.045f, Finish(Peacock, 0f), X);
            foreach (var z in new[] { -0.45f, 0.45f }) Plank(mid + V(0f, -0.38f, z), mid + V(0f, 0.38f, z), 0.055f, 0.065f, Finish(Mustard, 0f), X);
            foreach (var y in new[] { -0.37f, 0.37f }) Plank(mid + V(0f, y, -0.47f), mid + V(0f, y, 0.47f), 0.055f, 0.065f, Finish(Mustard, 0f), X);
            for (int s = -1; s <= 1; s += 2)
            {
                var face = mid + X * (s * 0.026f);
                Vector3 P(float a, float y) => face + V(0f, y, a);
                var gold = Finish(Mustard, 0f);
                void Bar(float a, float b, float c, float d, float thick, Color colour) => Plank(P(a, b), P(c, d), thick, 0.014f, colour, X * s);
                if (emblem == Emblem.Cauldron)
                {
                    foreach (var (y, w) in new[] { (0.06f, 0.23f), (0.0f, 0.245f), (-0.06f, 0.235f), (-0.12f, 0.20f), (-0.175f, 0.14f) }) Bar(-w, y, w, y, 0.064f, Char);
                    Bar(-0.27f, 0.10f, 0.27f, 0.10f, 0.04f, gold);
                    for (int k = 0; k < 3; k++) for (int q = 0; q < 4; q++)
                    {
                        float a = -0.13f + k * 0.13f;
                        Bar(a + 0.02f * Mathf.Sin(q * 1.5f), 0.14f + q * 0.045f, a + 0.02f * Mathf.Sin((q + 1) * 1.5f), 0.14f + (q + 1) * 0.045f, 0.022f, Finish(Cream, 0f));
                    }
                    foreach (var a in new[] { -0.17f, 0.17f }) Bar(a, -0.17f, a * 1.15f, -0.26f, 0.03f, Char);
                }
                else if (emblem == Emblem.Bridge)
                {
                    for (int q = 0; q < 8; q++)
                    {
                        float a = Mathf.PI * q / 8f, b = Mathf.PI * (q + 1) / 8f;
                        Bar(-Mathf.Cos(a) * 0.30f, -0.12f + Mathf.Sin(a) * 0.20f, -Mathf.Cos(b) * 0.30f, -0.12f + Mathf.Sin(b) * 0.20f, 0.075f, gold);
                    }
                    Bar(-0.36f, 0.15f, 0.36f, 0.15f, 0.05f, gold);
                    for (int q = 0; q < 5; q++) Bar(-0.28f + q * 0.14f, 0.15f, -0.28f + q * 0.14f, 0.25f, 0.03f, gold);
                    for (int q = 0; q < 6; q++) Bar(-0.36f + q * 0.12f, -0.20f + 0.02f * (q % 2), -0.26f + q * 0.12f, -0.22f + 0.02f * (q % 2), 0.025f, Finish(Cream, 0f));
                }
                else
                {
                    foreach (var (a, top) in new[] { (-0.13f, 0.14f), (0.15f, 0.24f) })
                        for (int q = 0; q < 6; q++) { float y = Mathf.Lerp(-0.18f, top, (q + 0.5f) / 6f), w = 0.26f * (1f - (q + 0.5f) / 6f) + 0.01f; Bar(a - w, y, a + w, y, (top + 0.18f) / 6f + 0.004f, q > 3 ? Finish(Cream, 0f) : gold); }
                    Bar(-0.36f, -0.23f, 0.36f, -0.23f, 0.04f, gold);
                }
            }
        }

        /// <summary>A window box or a tub of flowers, along x.</summary>
        internal void FlowerBox(float length, bool tub = false)
        {
            if (tub)
            {
                Vessel(Vector3.zero, 12, (0f, 0f, Walnut), (0f, 0.22f, Walnut), (0.30f, 0.27f, Timber), (0.30f, 0.245f, Timber), (0.25f, 0.24f, Char), (0.25f, 0f, Char));
                foreach (var y in new[] { 0.06f, 0.24f }) Ring(Y * y, Y, 0.235f + y * 0.13f, 0.012f, Iron, 14);
                Hard(Y * 0.16f, V(0.46f, 0.34f, 0.46f));
            }
            else
            {
                foreach (var z in new[] { 0f, 0.20f }) Plank(V(-length / 2f, 0.08f, z), V(length / 2f, 0.08f, z), 0.17f, 0.022f, Timber, Vector3.forward);
                foreach (var s in new[] { -1f, 1f }) Plank(V(s * length / 2f, 0.08f, 0f), V(s * length / 2f, 0.08f, 0.20f), 0.17f, 0.022f, Timber, X * s);
                Plank(V(-length / 2f, 0.12f, 0.10f), V(length / 2f, 0.12f, 0.10f), 0.19f, 0.03f, Char, Y);
            }
            var dyes = new[] { Rose, Brick, Mustard, Cream };
            int count = tub ? 13 : Mathf.RoundToInt(length / 0.075f);
            for (int i = 0; i < count; i++)
            {
                var root = tub ? Radial(i * 2.4f) * (0.055f * Mathf.Sqrt(i)) + Y * 0.25f : V(((i + 0.5f) / count - 0.5f) * length, 0.13f, 0.10f + Roll(-0.05f, 0.05f));
                var stem = root + V(Roll(-0.06f, 0.06f), Roll(0.12f, 0.24f), Roll(-0.03f, 0.08f));
                Rod(root, stem, 0.006f, Finish(Leafy, 0.1f), 0.004f, 3);
                for (int k = 0; k < 3; k++) Leaf(Vector3.Lerp(root, stem, 0.2f + k * 0.2f), (Radial(k * 2.1f + i) + Y * 0.5f).normalized, 0.10f, 0.045f, Finish(Leafy, 0.1f));
                var dye = Finish(dyes[_rng.Next(dyes.Length)], 0.3f);
                for (int k = 0; k < 5; k++) Lump(stem + Radial(k * Tau / 5f) * 0.024f, V(0.022f, 0.013f, 0.022f), dye, k * 72f, 0f, 5);
                Lump(stem + Y * 0.006f, V(0.013f, 0.013f, 0.013f), Finish(Mustard, 0.3f), 0f, 0f, 5);
            }
        }

        /// <summary>A trough, a hitching rail and a saddle over it.</summary>
        internal void HitchingRail()
        {
            foreach (var x in new[] { -1.15f, 1.15f }) Rod(V(x, -0.3f, 0f), V(x, 1.02f, 0f), 0.065f, Walnut, 0.055f);
            Rod(V(-1.35f, 0.92f, 0f), V(1.35f, 0.92f, 0f), 0.048f, Timber, 0.044f);
            Fabric(8, 8, (u, v) => { float a = (v - 0.5f) * 3.6f; return V(-0.45f + (u - 0.5f) * 0.62f, 0.90f + 0.10f * Mathf.Cos(a) - 0.16f * Mathf.Max(0f, Mathf.Abs(a) - 1.2f), Mathf.Sin(Mathf.Clamp(a, -1.57f, 1.57f)) * 0.12f); }, new Color(0.62f, 0.16f, 0.10f, 0.60f), null, true);
            Lump(V(-0.45f, 1.03f, 0f), V(0.22f, 0.07f, 0.15f), Leather, 90f, 0.05f, 10);
            Lump(V(-0.24f, 1.10f, 0f), V(0.05f, 0.09f, 0.07f), Leather, 0f, 0.05f, 8);
            Hard(Y * 0.5f, V(2.5f, 1.02f, 0.14f), true);
        }
    }
}
