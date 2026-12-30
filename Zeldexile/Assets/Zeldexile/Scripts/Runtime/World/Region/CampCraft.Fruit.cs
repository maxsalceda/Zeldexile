using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The fruit of the crates, baskets, sacks and stands: the same models the hero picks up, in a light cut and
    /// painted from the same sheet, laid into the mesh of the piece.</summary>
    internal sealed partial class CampCraft
    {
        // Camp.shader reads the paint of the fruit at this finish; the colour only shades it.
        private const float FruitPaint = 0.12f;
        /// <summary>Half the width of an orange or a pear, and of an apple, in metres.</summary>
        private const float OrangeRadius = 0.0565f, AppleRadius = 0.055f;

        /// <summary>One fruit, the middle of its flesh at p.</summary>
        private void Lay(string id, Vector3 p, Quaternion turn, float size, float tone)
        {
            if (!FruitModels.TryHeap(id, out var cut)) return;
            int first = Solid.Vertices.Count;
            var colour = new Color(tone, tone, tone, FruitPaint);
            for (int i = 0; i < cut.Points.Length; i++)
                Solid.Add(p + turn * ((cut.Points[i] - Y * cut.Middle) * size), turn * cut.Normals[i], colour, default, cut.Marks[i]);
            foreach (var corner in cut.Triangles) Solid.Triangles.Add(first + corner);
        }

        /// <summary>One orange, pear or chestnut of a heap, by the colour of the load. away: from the middle of the heap,
        /// where the neck of a pear points; none = anywhere. flat: it lies on the ground instead of leaning on others.</summary>
        private void Fruit(Vector3 p, float r, Color colour, Vector3 away = default, bool flat = false)
        {
            var load = LoadOf(colour);
            if (load == "castanha")
            {
                Lump(p, V(r, r * 0.95f, r), Tint(colour, Roll(0.90f, 1.08f)), Roll(0f, 360f), 0f, 12);
                return;
            }
            float tone = Roll(0.90f, 1.04f), spin = Roll(0f, 360f), lean = Roll(0f, 1f);
            away.y = 0f;
            var to = away.sqrMagnitude > 1e-5f ? Quaternion.Euler(0f, Roll(-35f, 35f), 0f) * away.normalized : Radial(Roll(0f, Tau));
            // A pear lies on its belly; an orange shows its leaves, now and then its side.
            float tilt = load == "pera_dourada" ? flat ? 98f : Mathf.Lerp(28f, 82f, lean) : lean > 0.8f ? 105f : flat ? 14f * lean : 48f * lean;
            Lay(load, p, Quaternion.AngleAxis(tilt, Vector3.Cross(Y, to)) * Quaternion.Euler(0f, spin, 0f), r / OrangeRadius, tone);
        }

        /// <summary>Round fruit of radius r stacked over the floor at p: how many in each layer, from the bottom. Each layer
        /// rests in the hollows of the one below. three: the first layer is a trefoil instead of a flower of seven.</summary>
        private void Stack(Vector3 p, float r, int[] layers, Action<Vector3> one, bool three = false)
        {
            float step = 2.02f * r;
            for (int k = 0; k < layers.Length; k++)
            {
                int shift = (k + (three ? 1 : 0)) % 3;
                var off = V(step * 0.5f, 0f, step * 0.2887f) * (shift == 0 ? 0f : shift == 1 ? 1f : -1f);
                var places = new System.Collections.Generic.List<Vector3>();
                for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                    places.Add(V((i + j * 0.5f) * step, 0f, j * step * 0.866f) + off);
                places.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
                for (int n = 0; n < layers[k] && n < places.Count; n++)
                    one(p + places[n] + V(Roll(-0.05f, 0.05f), Roll(-0.06f, 0.02f), Roll(-0.05f, 0.05f)) * r + Y * (r + k * 1.62f * r));
            }
        }
    }
}
