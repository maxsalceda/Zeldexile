using System.Collections.Generic;
using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>What the people of the valley hold while they work, and the little bells of Tico. Metres, along +Y.</summary>
    internal sealed partial class CampCraft
    {
        internal enum Prop { Broom, Spoon, Mug, Bell, Oranges, Pears, Quilt, Pipe, Fan, Hammer, Tongs, Lollipop, Greatsword, Ladle, Tongue, Cane, DogStick }

        private static readonly Mesh[] Held = new Mesh[17];

        /// <summary>The shared mesh of a prop. Its shader is Zeldexile/Camp.</summary>
        internal static Mesh PropMesh(Prop prop)
        {
            var i = (int)prop;
            if (Held[i] != null) return Held[i];
            var craft = new CampCraft(null, Vector3.zero, 900 + i) { Floor = _ => 0f };
            switch (prop)
            {
                case Prop.Broom: craft.BroomPiece(); break;
                case Prop.Spoon: craft.SpoonPiece(); break;
                case Prop.Mug: craft.MugPiece(); break;
                case Prop.Oranges: craft.Basket(Orange); break;
                case Prop.Pears: craft.Basket(Pear); break;
                case Prop.Pipe: craft.PipePiece(); break;
                case Prop.Fan: craft.FanPiece(); break;
                case Prop.Hammer: craft.HammerPiece(); break;
                case Prop.Tongs: craft.TongsPiece(); break;
                case Prop.Lollipop: craft.LollipopPiece(); break;
                case Prop.Greatsword: craft.GreatswordPiece(); break;
                case Prop.Ladle: craft.LadlePiece(); break;
                case Prop.Tongue: craft.TonguePiece(); break;
                case Prop.Cane: craft.CanePiece(); break;
                case Prop.DogStick: craft.DogStickPiece(); break;
                default: craft.BellPiece(); break;
            }
            Held[i] = StylizedTree.Finish(craft.Solid, prop.ToString());
            Held[i].hideFlags = HideFlags.HideAndDontSave;
            return Held[i];
        }

        private static readonly Dictionary<(Color, float, int, int, bool), Mesh> Covers = new Dictionary<(Color, float, int, int, bool), Mesh>();

        /// <summary>The quilt of a bed over somebody who sleeps under it: the same cloth, raised by the body. Its origin is the
        /// middle of the bed at the height of the mattress, so flattening it lays it down again. gown: 1 a long skirt, 2 a full one, 3 a long one under a thick apron.</summary>
        internal static Mesh SleepingQuilt(Color quilt, float half, float body, int gown = 0, bool flat = false)
        {
            var key = (quilt, half, Mathf.RoundToInt(body * 50f), gown, flat);
            if (Covers.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var craft = new CampCraft(null, Vector3.zero, 950) { Floor = _ => 0f };
            craft.QuiltPiece(quilt, half, body, gown, flat);
            mesh = StylizedTree.Finish(craft.Solid, "Coberta");
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return Covers[key] = mesh;
        }

        private const int CoverCols = 48, CoverRows = 64, TurnRows = 14;
        private static readonly List<Vector3> Lain = new List<Vector3>(), Facing = new List<Vector3>(), Drawn = new List<Vector3>(), Turned = new List<Vector3>();

        /// <summary>
        /// The quilt on its way up from the foot of the bed: the cloth slides over the very surface it will lie on, so it goes over
        /// feet and knees and never through them. gone: 1 all of it behind the foot board, 0 in its place.
        /// </summary>
        internal static void DrawQuilt(Mesh lain, Mesh moving, float gone)
        {
            const int cols = CoverCols + 1, side = cols * (CoverRows + 1);
            lain.GetVertices(Lain);
            lain.GetNormals(Facing);
            Drawn.Clear();
            Turned.Clear();
            (Vector3 at, Vector3 facing) Over(int first, int col, float row)
            {
                row = Mathf.Clamp(row, 0f, CoverRows);
                var j = Mathf.Min((int)row, CoverRows - 1);
                int a = first + j * cols + col, b = a + cols;
                return (Vector3.Lerp(Lain[a], Lain[b], row - j), Vector3.Lerp(Facing[a], Facing[b], row - j));
            }

            var slid = gone * CoverRows;
            for (var i = 0; i < side * 2; i++)
            {
                var local = i % side;
                var (at, facing) = Over(i - local, local % cols, local / cols + slid);
                Drawn.Add(at);
                Turned.Add(facing);
            }
            // The turned down sheet rides on the quilt under it.
            var middle = CoverCols / 2;
            float head = Lain[middle].z, step = Lain[middle + cols].z - head;
            for (var i = side * 2; i < Lain.Count; i++)
            {
                var col = (i - side * 2) % cols;
                var row = (Lain[i].z - head) / step;
                Drawn.Add(Lain[i] + Over(0, col, row + slid).at - Over(0, col, row).at);
                Turned.Add(Facing[i]);
            }
            moving.SetVertices(Drawn);
            moving.SetNormals(Turned);
            moving.RecalculateBounds();
        }

        /// <summary>How far from the middle of a bed its sleeper lies: on one of the two pillows of a wide one.</summary>
        internal static float Aside(float half) => half > 0.6f ? 0.27f : 0f;

        private void QuiltPiece(Color quilt, float w, float body, int gown, bool flat)
        {
            const float foot = 1.02f;
            // Measured on the sleepers: chest, folded hands, belly, knees and toes, and how the arms widen it.
            var ridge = new[] { (-0.42f, 0.22f), (-0.30f, 0.265f), (-0.20f, 0.305f), (-0.12f, 0.35f), (0f, 0.40f), (0.14f, 0.385f), (0.30f, 0.345f), (0.52f, 0.31f), (0.74f, 0.305f), (0.90f, 0.235f), (1.20f, 0.165f), (1.30f, 0.14f) };
            // The five of the first camp lie on their backs with the hands on the belly, lower than the others.
            if (flat) ridge = gown > 0 ? new[] { (-0.42f, 0.205f), (-0.30f, 0.225f), (-0.20f, 0.24f), (-0.10f, 0.25f), (0f, 0.25f), (0.14f, 0.25f), (0.30f, 0.26f), (0.52f, 0.25f), (0.74f, 0.19f), (0.90f, 0.14f), (1.20f, 0.12f), (1.30f, 0.10f) }
                : new[] { (-0.42f, 0.20f), (-0.30f, 0.225f), (-0.20f, 0.25f), (-0.10f, 0.29f), (-0.04f, 0.31f), (0.14f, 0.315f), (0.28f, 0.335f), (0.38f, 0.30f), (0.47f, 0.225f), (0.59f, 0.185f), (0.74f, 0.15f), (0.90f, 0.125f), (1.20f, 0.12f), (1.30f, 0.10f) };
            var arch = new[] { (0f, 1f), (0.10f, 1f), (0.24f, 0.96f), (0.36f, 0.74f), (0.46f, 0.47f), (0.60f, 0f) };
            var shift = Village.VillagerActor.BedShift(body);
            var aside = Aside(w);
            // Long legs reach over the board, under the cloth.
            var brim = Mathf.Max(foot + 0.04f, 1.22f * body + shift);
            float Along((float at, float high)[] line, float x)
            {
                if (x <= line[0].at) return line[0].high;
                for (var i = 1; i < line.Length; i++)
                    if (x <= line[i].at) return Mathf.Lerp(line[i - 1].high, line[i].high, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(line[i - 1].at, line[i].at, x)));
                return line[line.Length - 1].high;
            }

            // A full skirt spreads from the hips down and lifts the cloth to both sides.
            float Hump(float x, float z)
            {
                var at = (z - shift) / body;
                var full = gown == 0 ? 0f : Mathf.SmoothStep(0f, 1f, gown == 2 ? Mathf.InverseLerp(-0.10f, 0.40f, at) : Mathf.InverseLerp(0.20f, 0.54f, at)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, at)));
                // The pocket of an apron, full of combs, stands a little higher than the belly.
                if (gown == 3) full = Mathf.Max(full, 0.22f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.19f, -0.09f, at)) * Mathf.InverseLerp(1f, 0.7f, at));
                return body * (Along(ridge, (z - shift) / body) + (gown == 2 ? 0.235f : 0.150f) * full) * Along(arch, Mathf.Abs(x) / body / (1f + 0.55f * full) * Mathf.Lerp(1.16f, 1f, Mathf.InverseLerp(-0.26f, -0.02f, (z - shift) / body)));
            }

            var head = -0.235f * body + shift;
            // Whatever lifts the cloth on top, its border hangs level.
            float Hem(float drop) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.09f, 0.33f, drop));
            float Folds(float x, float z, float drop) => (0.009f * Mathf.Sin(x * 10f + z * 6f) + 0.007f * Mathf.Sin(x * 18f - z * 9f)) * Mathf.Clamp01(1f - drop * 8f);
            Fabric(CoverCols, CoverRows, (u, v) =>
            {
                // Across the bed; the sleeper of a wide one lies to a side.
                // The last stretch hangs over the board at the foot of the bed. All the cloths of a bed fall in the same folds,
                // the made bed under these included, or one would come through the other.
                float z = Mathf.Lerp(head, brim + 0.17f, v), over = Mathf.Max(0f, z - brim);
                var hang = Hung((u - 0.5f) * 2f * (w + 0.37f), w, 0.022f, z);
                float x = hang.x, drop = hang.y;
                return V(x + aside, 0.032f + Hump(x + aside, Mathf.Min(z, brim)) * Hem(drop) + Folds(x, z, drop) - drop - over * 1.6f, Mathf.Min(z, brim) + over * 0.10f);
            }, new Color(quilt.r, quilt.g, quilt.b, 0.60f), null, true);
            // The sheet turned down over the edge, at the chest: its border falls on the sleeper, or the bed would gape like a tent.
            Fabric(CoverCols, TurnRows, (u, v) =>
            {
                float z = Mathf.Lerp(-0.290f, -0.150f, v) * body + shift;
                var hang = Hung((u - 0.5f) * 2f * (w + 0.31f), w, 0.046f, z);
                float x = hang.x;
                return V(x + aside, 0.056f + Hump(x + aside, z) * Hem(hang.y) + Folds(x, z, hang.y) - (gown > 1 ? 0.016f : 0.040f) * body * Mathf.Pow(Mathf.InverseLerp(head, -0.290f * body + shift, z), 2f) * Hem(hang.y) * Along(arch, Mathf.Abs(x + aside) / body) + 0.003f * Mathf.Sin(u * 23f) - hang.y, z);
            }, Finish(Linen, 0.1f), null, true);
        }

        /// <summary>A yard broom of tied twigs; the tips of the straw are at y = 0.</summary>
        private void BroomPiece()
        {
            Rod(Y * 0.30f, Y * 1.42f, 0.016f, Split, 0.014f, 7);
            var straw = Finish(new Color(0.80f, 0.60f, 0.27f), 0.3f);
            for (var i = 0; i < 26; i++)
            {
                var a = i * 2.399f;
                var out1 = Radial(a) * (0.030f * Mathf.Sqrt((i % 13 + 1) / 13f));
                Rod(Y * 0.44f + out1, Radial(a) * (0.115f * Mathf.Sqrt((i % 13 + 1) / 13f)) + Y * Roll(0f, 0.03f), 0.011f, Tint(straw, Roll(0.78f, 1.12f)), 0.006f, 4);
            }
            foreach (var y in new[] { 0.34f, 0.39f }) Vessel(Y * y, 9, (0f, 0.040f, Rope), (0.012f, 0.045f, Rope), (0.024f, 0.040f, Rope));
        }

        /// <summary>A long wooden spoon: the bowl at the bottom, the end of the handle at y = 0.62.</summary>
        private void SpoonPiece()
        {
            Rod(Y * 0.05f, Y * 0.62f, 0.012f, Split, 0.010f, 6);
            Lump(Y * 0.03f, V(0.034f, 0.052f, 0.012f), Split, 0f, 0f, 9);
        }

        /// <summary>A clay mug, open at the top; its handle looks to +X. The hand holds it at y = 0.05.</summary>
        private void MugPiece()
        {
            var glaze = Tint(Clay, 1.1f);
            Vessel(Vector3.zero, 12, (0f, 0f, glaze), (0f, 0.036f, glaze), (0.012f, 0.041f, glaze), (0.060f, 0.045f, glaze), (0.108f, 0.041f, glaze),
                (0.112f, 0.038f, glaze), (0.090f, 0.036f, Char), (0.088f, 0f, new Color(0.30f, 0.13f, 0.06f, 0.3f)));
            Bend(t => V(0.040f + 0.034f * Mathf.Sin(t * Mathf.PI), Mathf.Lerp(0.086f, 0.026f, t), 0f), Vector3.forward, 0.008f, glaze, 7, 5);
        }

        /// <summary>A guizo: a round brass bell the size of a plum, slit below, on a red ribbon.</summary>
        private void BellPiece()
        {
            var gold = Tint(Brass, 1.18f);
            Vessel(Y * -0.055f, 14, (0f, 0f, gold), (0.006f, 0.026f, gold), (0.024f, 0.047f, gold), (0.050f, 0.056f, gold), (0.054f, 0.061f, gold), (0.062f, 0.061f, gold),
                (0.066f, 0.056f, gold), (0.090f, 0.046f, gold), (0.106f, 0.026f, gold), (0.112f, 0f, gold));
            Plank(V(-0.048f, -0.036f, 0f), V(0.048f, -0.036f, 0f), 0.013f, 0.030f, Char, Y);
            foreach (var s in new[] { -1f, 1f }) Lump(V(s * 0.047f, -0.030f, 0f), V(0.010f, 0.010f, 0.012f), Char, 0f, 0f, 6);
            Bend(t => V(Mathf.Cos(t * Tau) * 0.017f, 0.074f + Mathf.Sin(t * Tau) * 0.017f, 0f), Vector3.forward, 0.0045f, gold, 9, 5);
            foreach (var s in new[] { -1f, 1f })
            {
                Bend(t => V(s * (0.006f + 0.060f * Mathf.Sin(t * Mathf.PI)), 0.090f + 0.030f * Mathf.Sin(t * Mathf.PI * 0.9f), 0f), Vector3.forward, 0.0085f, Russet, 8, 4);
                Bend(t => V(s * (0.004f + 0.030f * t), 0.086f - 0.085f * t, 0.052f * Mathf.Sin(t * 1.5f)), Vector3.forward, 0.0065f, Russet, 5, 4);
            }
        }

        // ---------------------------------------------------------------- the camp
        // What a closed hand holds: the fist is at the origin, +Y leaves it by the thumb and +Z is where its fingers would point.

        /// <summary>The mouthpiece of the pipe and the top of its bowl.</summary>
        internal static readonly Vector3 PipeMouth = new Vector3(0f, 0.128f, 0.004f), PipeBowl = new Vector3(0f, -0.066f, 0.034f);

        /// <summary>A pipe of dark wood and clay with a long straight stem.</summary>
        private void PipePiece()
        {
            Rod(V(0f, -0.054f, -0.006f), V(0f, 0.060f, 0f), 0.0085f, Walnut, 0.0065f, 9);
            Rod(V(0f, 0.058f, 0f), V(0f, 0.128f, 0.004f), 0.0062f, Tint(Walnut, 0.45f), 0.0045f, 8);
            Ring(V(0f, 0.059f, 0f), Y, 0.0072f, 0.0022f, Brass, 10);
            Put0(V(0f, -0.066f, -0.020f), 0f, () => Vessel(Vector3.zero, 14, (0f, 0f, Clay), (0f, 0.011f, Clay), (0.012f, 0.0195f, Clay), (0.030f, 0.0215f, Clay), (0.050f, 0.0205f, Tint(Clay, 0.75f)), (0.054f, 0.0190f, Tint(Clay, 0.6f)), (0.053f, 0.0145f, Char),
                (0.045f, 0.0140f, Char), (0.046f, 0.009f, new Color(1f, 0.30f, 0.05f, 0.7f)), (0.047f, 0f, new Color(1f, 0.38f, 0.07f, 0.7f))), Quaternion.Euler(90f, 0f, 0f));
        }

        /// <summary>An open fan of red and black lace with golden ribs. Its faces look to ±X.</summary>
        private void FanPiece()
        {
            const float r = 0.265f, inner = 0.090f, half = 0.95f, aside = 0.38f;
            const int folds = 20;
            // It opens away from the bracelets.
            Vector3 At(float a, float d, float lift) => V(lift, Mathf.Cos(a + aside) * d - 0.028f, Mathf.Sin(a + aside) * d);
            for (int k = 0; k < folds; k++)
            {
                float a0 = Mathf.Lerp(-half, half, k / (float)folds), a1 = Mathf.Lerp(-half, half, (k + 1f) / folds), z0 = k % 2 == 0 ? -0.006f : 0.006f;
                Color inside = k % 4 < 2 ? Finish(Scarlet, 0.1f) : Tint(Finish(Scarlet, 0.1f), 1.25f);
                foreach (var (from, to, dye) in new[] { (inner, 0.165f, Finish(Raven, 0.1f)), (0.165f, 0.172f, Finish(Gilt, 0.1f)), (0.172f, 0.236f, inside), (0.236f, 0.242f, Finish(Gilt, 0.1f)), (0.242f, r, Finish(Raven, 0.1f)) })
                    Cloth(1, 2, (u, v) =>
                    {
                        float d = Mathf.Lerp(from, to, v);
                        if (to == r && v > 0.99f) d += 0.007f * Mathf.Sin(u * Mathf.PI);
                        return At(Mathf.Lerp(a0, a1, u), d, Mathf.Lerp(z0, -z0, u) * (d / r));
                    }, (u, v) => dye);
            }
            for (int k = 0; k <= folds; k += 2)
            {
                float a = Mathf.Lerp(-half, half, k / (float)folds);
                bool guard = k == 0 || k == folds;
                Rod(At(a, -0.004f, 0f), At(a, guard ? r * 0.985f : inner + 0.055f, -0.004f), guard ? 0.0052f : 0.0032f, Gold, guard ? 0.0046f : 0.0024f, 6);
            }
            Lump(V(0f, -0.028f, 0f), V(0.010f, 0.0075f, 0.0075f), Gold, 0f, 0f, 8);
            // A tassel falls from the pin.
            Rod(V(0f, -0.030f, 0f), V(0f, -0.050f, 0.006f), 0.0018f, Finish(Scarlet, 0.1f), 0.0018f, 4);
            for (int k = 0; k < 9; k++) Rod(V(0f, -0.048f, 0.006f), V(0f, -0.086f, 0.006f) + Radial(k * 0.7f) * 0.010f, 0.0022f, Finish(k % 3 == 0 ? Gilt : Scarlet, 0.1f), 0.0014f, 4);
        }

        /// <summary>The hammer of a smith: held near the end, its face looks to +Z.</summary>
        private void HammerPiece()
        {
            Rod(Y * -0.085f, Y * 0.300f, 0.0150f, Split, 0.0135f, 9);
            foreach (var y in new[] { -0.070f, -0.052f, 0.052f, 0.070f }) Ring(Y * y, Y, 0.0150f, 0.0025f, Leather, 10);
            var forged = new Color(0.34f, 0.37f, 0.41f, 0.2f);
            Plank(V(0f, 0.292f, -0.062f), V(0f, 0.292f, 0.058f), 0.050f, 0.050f, forged, Y);
            Plank(V(0f, 0.292f, 0.054f), V(0f, 0.292f, 0.074f), 0.058f, 0.058f, Tint(forged, 1.7f), Y);
            Cloth(4, 6, (u, v) => { float a = Mathf.Lerp(-1f, 1f, v), t = Mathf.Abs(a); return V((2f * u - 1f) * 0.024f, 0.292f + a * 0.024f, -0.108f + 0.050f * t); }, (u, v) => Tint(forged, 1.35f));
            Rod(Y * 0.315f, Y * 0.322f, 0.010f, Split, 0.010f, 7);
        }

        /// <summary>Long tongs: held by the reins, the jaws half a metre beyond the thumb.</summary>
        private void TongsPiece()
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Bend(t => V(s * (0.012f + 0.010f * Mathf.Sin(t * Mathf.PI)) * (1f - 0.85f * t), -0.10f + 0.46f * t, 0f), Vector3.forward, 0.0075f, Iron, 9, 6);
                Bend(t => V(-s * 0.026f * Mathf.Sin(t * Mathf.PI * 0.86f), 0.36f + 0.14f * t, 0f), Vector3.forward, 0.0085f, Iron, 8, 6);
            }
            Rod(V(0f, 0.36f, -0.014f), V(0f, 0.36f, 0.014f), 0.013f, Tint(Iron, 1.5f), 0.013f, 9);
        }

        /// <summary>A tongue: its root is the origin and its tip looks to +Z, with the groove along the middle.</summary>
        private void TonguePiece()
        {
            var pink = new Color(1f, 0.56f, 0.54f, 0.14f);
            for (int s = -1; s <= 1; s += 2)
            {
                float side = s;
                // Short, broad and thick, round at the tip and hollow along the middle: it dips over the lower lip and curls up.
                Cloth(12, 18, (u, v) =>
                {
                    float x = Mathf.Sin((2f * u - 1f) * Mathf.PI * 0.5f), tip = Mathf.Max(0f, (v - 0.24f) / 0.76f), wide = 0.0136f * Mathf.Sqrt(Mathf.Max(0f, 1f - tip * tip)) * (0.90f + 0.10f * Mathf.Sin(v * Mathf.PI));
                    float thick = 0.0052f * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x)) * Mathf.Sqrt(Mathf.Max(0f, 1f - tip * tip));
                    float bow = -0.0042f * Mathf.Sin(v * Mathf.PI) + 0.0110f * v * v * v + 0.0022f * x * x;
                    return V(x * wide, bow + side * thick - (side > 0 ? 0.0013f * Mathf.Exp(-x * x * 18f) * (1f - tip) : 0f), -0.018f + 0.038f * v);
                }, (u, v) => Tint(pink, side > 0 ? 1.06f - 0.30f * Mathf.Exp(-Mathf.Pow((2f * u - 1f) * 4f, 2f)) * (1f - v * 0.6f) : 1.16f - 0.16f * Mathf.Exp(-Mathf.Pow((2f * u - 1f) * 5f, 2f))));
            }
        }

        /// <summary>A little swirl of sugar on a stick, small enough for a mouth; its faces look to ±Z and its middle is at y = 0.150.</summary>
        private void LollipopPiece()
        {
            Rod(Y * -0.045f, Y * 0.140f, 0.0026f, Finish(Cream, 0.1f), 0.0026f, 7);
            const float r = 0.0168f;
            var dyes = new[] { new Color(0.95f, 0.14f, 0.20f, 0.3f), new Color(1f, 0.95f, 0.86f, 0.3f), new Color(1f, 0.74f, 0.12f, 0.3f), new Color(1f, 0.95f, 0.86f, 0.3f) };
            var c = Y * 0.150f;
            for (int s = -1; s <= 1; s += 2)
            for (int k = 0; k < 8; k++)
            {
                float from = k / 8f, side = s;
                Cloth(4, 9, (u, v) =>
                {
                    float a = (from + u / 8f) * Tau + v * 4.4f, d = r * v;
                    return c + V(Mathf.Cos(a) * d, Mathf.Sin(a) * d, side * 0.0054f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(v, 3f))));
                }, (u, v) => dyes[k % 4]);
            }
            // A ribbon tied under it.
            for (int s = -1; s <= 1; s += 2) Cloth(4, 2, (u, v) => V(s * 0.014f * u, 0.078f + 0.004f * Mathf.Sin(u * 3f) + (v - 0.5f) * 0.009f * u, 0.0032f), (u, v) => Finish(Teal, 0.1f));
            Lump(V(0f, 0.078f, 0.0032f), V(0.0030f, 0.0030f, 0.0030f), Finish(Teal, 0.1f), 0f, 0f, 6);
        }

        /// <summary>The great sword of the smith, worn on the back: the guard is the origin, the point is down and the flat looks to ±Z.</summary>
        private void GreatswordPiece()
        {
            var blue = new Color(0.20f, 0.42f, 0.62f, 0.3f);
            Blade(Vector3.zero, -Y, Vector3.forward, 1.12f, 0.064f, 0.0105f, new Color(0.74f, 0.79f, 0.85f, 0.2f), blue, 0.185f, new Color(0.62f, 0.66f, 0.70f, 0.2f));
            // Wings of steel under the guard and a stone set on each face.
            for (int s = -1; s <= 1; s += 2)
            {
                Blade(V(s * 0.040f, -0.045f, 0f), V(s * 0.75f, -0.66f, 0f).normalized, Vector3.forward, 0.115f, 0.020f, 0.008f, Steel, Steel);
                Lump(V(0f, -0.006f, s * 0.022f), V(0.030f, 0.030f, 0.014f), Gold, 0f, 0f, 12);
                Lump(V(0f, -0.006f, s * 0.031f), V(0.020f, 0.020f, 0.012f), new Color(0.28f, 0.66f, 0.95f, 0.2f), 0f, 0f, 12);
            }
            Rod(Y * 0.36f, Y * 0.40f, 0.016f, Gold, 0.006f, 9);
            // The leather that carries it, buckled around the blade.
            foreach (var y in new[] { -0.20f, -0.62f })
            {
                float half = y > -0.4f ? 0.070f : 0.066f;
                Plank(V(-half, y, 0.016f), V(half, y, 0.016f), 0.050f, 0.008f, Leather, Vector3.forward);
                Plank(V(-half, y, -0.016f), V(half, y, -0.016f), 0.050f, 0.008f, Leather, Vector3.back);
                for (int s = -1; s <= 1; s += 2) Plank(V(s * half, y - 0.025f, 0f), V(s * half, y + 0.025f, 0f), 0.038f, 0.008f, Leather, X * s);
                Ring(V(0f, y, 0.022f), Vector3.forward, 0.018f, 0.004f, Brass, 10);
                // Two thick loops of leather hold it to the back.
                for (int s = -1; s <= 1; s += 2) Plank(V(s * 0.042f, y, 0.012f), V(s * 0.042f, y, 0.062f), 0.034f, 0.036f, Leather, Y);
            }
        }

        /// <summary>A long ladle of carved wood: the bowl hangs under the fist.</summary>
        private void LadlePiece()
        {
            Rod(Y * -0.72f, Y * 0.27f, 0.0105f, Walnut, 0.0125f, 8);
            Lump(Y * 0.28f, V(0.017f, 0.020f, 0.017f), Walnut, 0f, 0f, 9);
            foreach (var y in new[] { 0.195f, 0.225f }) Ring(Y * y, Y, 0.0125f, 0.003f, Gold, 10);
            Lump(Y * -0.74f, V(0.046f, 0.052f, 0.024f), Tint(Walnut, 1.2f), 0f, 0f, 12);
        }

        /// <summary>A walking stick cut from a branch, its foot on y = 0 and its crook at 0.92 m.</summary>
        private void CanePiece()
        {
            Vector3 On(float t) => V(0.010f * Mathf.Sin(t * 7f), 0.80f * t, 0.008f * Mathf.Sin(t * 5f + 1f));
            Bend(On, Vector3.forward, 0.0155f, Tint(Walnut, 1.35f), 16, 9);
            Bend(t => On(1f) + V(0.050f - 0.050f * Mathf.Cos(t * 3.5f), 0.075f * Mathf.Sin(t * 3.5f) * 1.25f, 0f), Vector3.forward, 0.0165f, Tint(Walnut, 1.55f), 16, 9);
            foreach (var t in new[] { 0.22f, 0.46f, 0.71f }) Lump(On(t) + V(0.009f, 0f, 0.004f), V(0.014f, 0.018f, 0.014f), Walnut, t * 300f, 0.1f, 8);
            Rod(Y * -0.004f, Y * 0.035f, 0.0165f, Iron, 0.0165f, 9);
            foreach (var y in new[] { 0.775f, 0.79f, 0.805f }) Ring(On(0.98f) + Y * (y - 0.79f), Y, 0.0165f, 0.0032f, y == 0.79f ? Finish(Moonlit, 0.1f) : Finish(Raven, 0.1f), 10);
        }
    }
}
