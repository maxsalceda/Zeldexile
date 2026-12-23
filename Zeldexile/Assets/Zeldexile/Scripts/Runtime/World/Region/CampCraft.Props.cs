using System.Collections.Generic;
using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    /// <summary>What the people of the valley hold while they work, and the little bells of Tico. Metres, along +Y.</summary>
    internal sealed partial class CampCraft
    {
        internal enum Prop { Broom, Spoon, Mug, Bell, Oranges, Pears, Quilt }

        private static readonly Mesh[] Held = new Mesh[7];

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
                default: craft.BellPiece(); break;
            }
            Held[i] = StylizedTree.Finish(craft.Solid, prop.ToString());
            Held[i].hideFlags = HideFlags.HideAndDontSave;
            return Held[i];
        }

        private static readonly Dictionary<(Color, float, int), Mesh> Covers = new Dictionary<(Color, float, int), Mesh>();

        /// <summary>The quilt of a bed over somebody who sleeps under it: the same cloth, raised by the body. Its origin is the
        /// middle of the bed at the height of the mattress, so flattening it lays it down again.</summary>
        internal static Mesh SleepingQuilt(Color quilt, float half, float body)
        {
            var key = (quilt, half, Mathf.RoundToInt(body * 50f));
            if (Covers.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var craft = new CampCraft(null, Vector3.zero, 950) { Floor = _ => 0f };
            craft.QuiltPiece(quilt, half, body);
            mesh = StylizedTree.Finish(craft.Solid, "Coberta");
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return Covers[key] = mesh;
        }

        /// <summary>How far from the middle of a bed its sleeper lies: on one of the two pillows of a wide one.</summary>
        internal static float Aside(float half) => half > 0.6f ? 0.27f : 0f;

        private void QuiltPiece(Color quilt, float w, float body)
        {
            const float foot = 1.02f;
            // Measured on the sleepers: chest, folded hands, belly, knees and toes, and how the arms widen it.
            var ridge = new[] { (-0.42f, 0.24f), (-0.30f, 0.30f), (-0.14f, 0.35f), (0f, 0.40f), (0.14f, 0.385f), (0.30f, 0.345f), (0.52f, 0.31f), (0.74f, 0.305f), (0.90f, 0.235f), (1.20f, 0.165f), (1.30f, 0.14f) };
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

            float Hump(float x, float z) => body * Along(ridge, (z - shift) / body) * Along(arch, Mathf.Abs(x) / body);

            Fabric(40, 34, (u, v) =>
            {
                // Across the bed; the sleeper of a wide one lies to a side.
                var hang = Hung((u - 0.5f) * 2f * (w + 0.37f), w, 0.016f, v * 1.4f);
                float x = hang.x, drop = hang.y;
                // The last stretch hangs over the board at the foot of the bed.
                float z = Mathf.Lerp(-0.36f * body + shift, brim + 0.17f, v), over = Mathf.Max(0f, z - brim);
                var folds = 0.009f * Mathf.Sin(u * 17f + v * 9f) + 0.007f * Mathf.Sin(u * 31f - v * 14f);
                return V(x + aside, 0.014f + Hump(x + aside, Mathf.Min(z, brim)) + folds * Mathf.Clamp01(1f - drop * 8f) - drop - over * 1.6f, Mathf.Min(z, brim) + over * 0.10f);
            }, new Color(quilt.r, quilt.g, quilt.b, 0.60f), null, true);
            // The sheet turned down over the edge, at the chest.
            Fabric(40, 3, (u, v) =>
            {
                float z = Mathf.Lerp(-0.43f, -0.27f, v) * body + shift;
                var hang = Hung((u - 0.5f) * 2f * (w + 0.31f), w, 0.028f, z);
                float x = hang.x;
                return V(x + aside, 0.030f + Hump(x + aside, z) + 0.006f * Mathf.Sin(u * 23f) - hang.y, z);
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
    }
}
