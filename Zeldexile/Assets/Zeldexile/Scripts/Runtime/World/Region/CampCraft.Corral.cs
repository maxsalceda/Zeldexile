using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The wood of the corral: the fence of rough posts, the leaf of the gate, the trough, the manger and rail of the horse and
    /// the trestle that holds the saddle.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>Middle of the two poles of the trestle over the ground, and half of what is between them (m).</summary>
        internal const float TrestleTall = 0.92f, TrestleGap = 0.125f;
        /// <summary>Where the rope of the horse is tied to its rail, from the manger.</summary>
        internal static readonly Vector3 HorseKnot = new Vector3(0.38f, 1.16f, 0.54f);
        internal const float GateTall = 1.22f;

        /// <summary>A stout post with its top cut askew, bark still on it here and there.</summary>
        private void Stake(Vector3 foot, float tall, float r)
        {
            var lean = V(Roll(-0.03f, 0.03f), 0f, Roll(-0.03f, 0.03f));
            var wood = Tint(Color.Lerp(Timber, Grey, Roll(0.25f, 0.8f)), Roll(0.85f, 1.1f));
            Rod(foot - Y * 0.35f, foot + Y * tall + lean, r, wood, r * 0.9f, 10);
            Lump(foot + Y * (tall + 0.004f) + lean, V(r * 0.86f, 0.018f, r * 0.86f), Tint(Split, Roll(0.75f, 0.95f)), Roll(0f, 360f), 0.05f, 10);
            Lump(foot + Y * 0.02f, V(r * 1.7f, 0.06f, r * 1.6f), Tint(Timber, 0.62f), Roll(0f, 360f), 0.16f, 9);
        }

        /// <summary>A cattle fence through points already on the ground: thick posts, three round rails tied with rope, a new one among
        /// the grey ones. The first and the last post hold the gate.</summary>
        internal void CattleFence(IReadOnlyList<Vector3> feet)
        {
            for (int i = 0; i < feet.Count; i++)
            {
                var p = feet[i];
                bool gate = i == 0 || i == feet.Count - 1;
                Stake(p, gate ? 1.62f : Roll(1.30f, 1.42f), gate ? 0.105f : 0.078f);
                if (i == 0) continue;
                var q = feet[i - 1];
                var along = (p - q).normalized;
                var side = Vector3.Cross(Y, along).normalized;
                for (int k = 0; k < 3; k++)
                {
                    float y = 0.40f + k * 0.40f, r = Roll(0.038f, 0.048f);
                    var wood = _rng.Next(6) == 0 ? Tint(Split, 0.82f) : Tint(Color.Lerp(Timber, Grey, Roll(0.4f, 1f)), Roll(0.85f, 1.2f));
                    // Each rail runs a little past its posts, on the side of the cattle, and sags by its own weight.
                    var a = q + Y * (y + Roll(-0.03f, 0.03f)) - side * (0.085f + 0.02f * (i % 2)) - along * 0.10f;
                    var b = p + Y * (y + Roll(-0.03f, 0.03f)) - side * (0.085f + 0.02f * (i % 2)) + along * 0.10f;
                    float sag = Roll(0.004f, 0.022f);
                    Bend(t => Vector3.Lerp(a, b, t) - Y * (sag * 4f * t * (1f - t)), Y, r, wood, 6, 8);
                    foreach (var end in new[] { a - along * 0.002f, b + along * 0.002f }) Lump(end, V(r * 0.9f, r * 0.9f, r * 0.9f) * 0.98f, Tint(wood, 1.1f), 0f, 0.05f, 6);
                    int post = i;
                    Fine(() => Lash(feet[post] + Y * y - side * 0.045f, side, 0.074f, 2, 0.011f));
                }
                var mid = (p + q) * 0.5f;
                Blocks.Add(new Block { Centre = mid + Y * 0.68f, Size = V(0.16f, 1.40f, (p - q).magnitude), Turn = Quaternion.LookRotation(p - q), Thin = true });
            }
        }

        /// <summary>The leaf of the gate, from its hinge along +X: five bars, a brace and two uprights.</summary>
        internal void GateLeaf(float wide)
        {
            float from = 0.12f, to = wide - 0.13f;
            foreach (var x in new[] { from, to }) Plank(V(x, 0.14f, 0f), V(x, GateTall, 0f), 0.095f, 0.062f, Tint(Timber, 0.95f), Vector3.forward);
            for (int k = 0; k < 5; k++)
            {
                float y = 0.24f + k * 0.225f;
                Plank(V(from - 0.05f, y + Roll(-0.008f, 0.008f), 0.046f), V(to + 0.06f, y + Roll(-0.008f, 0.008f), 0.046f), 0.105f, 0.030f, Tint(k == 2 ? Tint(Split, 0.8f) : Color.Lerp(Timber, Grey, 0.55f), Roll(0.9f, 1.15f)), Vector3.forward);
            }
            Plank(V(from + 0.04f, 0.22f, -0.036f), V(to - 0.04f, 1.12f, -0.036f), 0.090f, 0.026f, Tint(Timber, 1.05f), Vector3.forward);
            foreach (var y in new[] { 0.34f, 1.02f })
            {
                Rod(V(-0.02f, y, 0f), V(from + 0.24f, y, 0.068f), 0.013f, Iron, 0.010f, 6);
                Ring(V(0.0f, y, 0f), Y, 0.030f, 0.010f, Iron, 10);
            }
            for (int k = 0; k < 5; k++) foreach (var x in new[] { from, to }) Lump(V(x, 0.24f + k * 0.225f, 0.064f), V(0.012f, 0.012f, 0.008f), Iron, 0f, 0f, 6);
            // The loop of rope that keeps it shut.
            Ring(V(to + 0.06f, 0.98f, 0f), V(0f, 0.25f, 1f).normalized, 0.085f, 0.012f, Rope, 16);
        }

        /// <summary>A trough of thick boards on two sleepers, three fingers of water short of the brim.</summary>
        internal void CattleTrough()
        {
            const float half = 0.92f, wide = 0.27f, top = 0.50f;
            foreach (var x in new[] { -0.62f, 0.62f }) Rod(V(x, 0.03f, -0.36f), V(x, 0.03f, 0.36f), 0.065f, Walnut, 0.060f, 9);
            foreach (var s in new[] { -1f, 1f })
            {
                for (int k = 0; k < 2; k++) Plank(V(-half, 0.20f + k * 0.205f, s * wide), V(half, 0.20f + k * 0.205f, s * wide), 0.20f, 0.052f, Tint(Color.Lerp(Timber, Grey, 0.35f), Roll(0.8f, 1.05f)), Vector3.forward * s);
                Plank(V(s * (half - 0.05f), 0.30f, -wide), V(s * (half - 0.05f), 0.30f, wide), 0.40f, 0.052f, Tint(Timber, 0.85f), X * s);
                foreach (var x in new[] { -0.55f, 0.55f }) Plank(V(x, 0.05f, s * (wide + 0.045f)), V(x, top + 0.02f, s * (wide + 0.045f)), 0.085f, 0.040f, Walnut, Vector3.forward * s);
            }
            Plank(V(-half + 0.06f, 0.10f, 0f), V(half - 0.06f, 0.10f, 0f), wide * 2f, 0.05f, Tint(Timber, 0.6f), Y);
            Plank(V(-half + 0.06f, top - 0.085f, 0f), V(half - 0.06f, top - 0.085f, 0f), wide * 2f - 0.05f, 0.010f, Finish(Tint(Color.Lerp(Peacock, Walnut, 0.42f), 0.62f), 0.2f), Y);
            Hard(Y * 0.26f, V(half * 2f, 0.52f, 0.66f));
        }

        /// <summary>A manger on crossed legs, full of hay, and behind it the rail the horse is tied to.</summary>
        internal void HorseManger()
        {
            foreach (var x in new[] { -0.52f, 0.52f })
            {
                Rod(V(x, -0.12f, -0.30f), V(x, 0.92f, 0.27f), 0.040f, Walnut, 0.034f, 8);
                Rod(V(x + 0.07f, -0.12f, 0.30f), V(x + 0.07f, 0.92f, -0.27f), 0.040f, Walnut, 0.034f, 8);
                Lash(V(x + 0.035f, 0.42f, 0f), X, 0.062f, 3, 0.011f);
            }
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 3; k++)
                {
                    float up = 0.50f + k * 0.13f, off = 0.075f + k * 0.072f;
                    Plank(V(-0.66f, up, s * off), V(0.66f, up, s * off), 0.115f, 0.028f, Tint(Color.Lerp(Timber, Grey, 0.4f), Roll(0.85f, 1.15f)), V(0f, 0.48f, s * 0.88f));
                }
            // Hay heaped over the brim, loose straw hanging out of it and lying around.
            for (int i = 0; i < 13; i++)
            {
                // Thin at the ends: an armful thrown in, not a ball.
                float x = -0.60f + i * 0.10f, full = Mathf.Sqrt(Mathf.Max(0.06f, 1f - x * x * 2.5f));
                Lump(V(x, 0.70f + 0.05f * full + Roll(-0.03f, 0.04f), Roll(-0.06f, 0.06f)), V(0.11f, 0.05f + 0.085f * full, 0.10f + 0.10f * full), Tint(Haystack, Roll(0.82f, 1.05f)), Roll(-24f, 24f), 0.16f, 9);
            }
            Fine(() =>
            {
                for (int i = 0; i < 210; i++)
                {
                    float x = Roll(-0.68f, 0.68f), full = 1f - x * x * 1.6f;
                    var p = V(x, 0.70f + 0.13f * full + Roll(-0.10f, 0.03f), Roll(-0.21f, 0.21f));
                    Rod(p, p + V(x * 0.10f + Roll(-0.13f, 0.13f), Roll(-0.11f, 0.06f), Roll(-0.15f, 0.15f)), 0.0045f, Tint(Straw, Roll(0.8f, 1.3f)), 0.0020f, 3);
                }
                for (int i = 0; i < 70; i++)
                {
                    var p = V(Roll(-0.85f, 0.85f), 0.012f, Roll(-0.55f, 0.40f));
                    Rod(p, p + V(Roll(-0.13f, 0.13f), Roll(-0.004f, 0.014f), Roll(-0.13f, 0.13f)), 0.0035f, Tint(Haystack, Roll(0.75f, 1.2f)), 0.0025f, 3);
                }
            });
            Hard(Y * 0.45f, V(1.34f, 0.92f, 0.50f), true);
            foreach (var x in new[] { -0.95f, 0.95f }) Stake(V(x, 0f, HorseKnot.z), 1.36f, 0.072f);
            Rod(V(-1.22f, HorseKnot.y, HorseKnot.z - 0.02f), V(1.22f, HorseKnot.y + 0.03f, HorseKnot.z - 0.02f), 0.052f, Tint(Timber, 1.05f), 0.046f, 9);
            foreach (var x in new[] { -0.95f, 0.95f }) Lash(V(x, HorseKnot.y, HorseKnot.z), Vector3.forward, 0.092f, 3, 0.012f);
            Lash(V(HorseKnot.x, HorseKnot.y + 0.015f, HorseKnot.z - 0.02f), X, 0.060f, 4, 0.012f);
            Hard(V(0f, 0.70f, HorseKnot.z), V(2.1f, 1.40f, 0.16f), true);
        }

        /// <summary>A rustic trestle: two barked poles side by side on splayed legs, tied with rope. The saddle sits on it.</summary>
        internal void SaddleTrestle()
        {
            const float half = 0.68f, foot = 0.80f;
            Color Bark() => Tint(Color.Lerp(Walnut, Timber, Roll(0.35f, 0.8f)), Roll(0.95f, 1.15f));
            foreach (var s in new[] { -1f, 1f })
            {
                var a = V(s * TrestleGap, TrestleTall, -half);
                var b = V(s * TrestleGap, TrestleTall + 0.008f, half);
                Bend(t => Vector3.Lerp(a, b, t) + Y * (0.010f * Mathf.Sin(t * 7f + s)), Y, 0.047f, Bark(), 10, 9);
                foreach (var end in new[] { a, b }) Lump(end, V(0.044f, 0.044f, 0.010f), Tint(Split, 0.95f), 0f, 0.03f, 10);
            }
            foreach (var e in new[] { -1f, 1f })
            {
                var top = V(0f, TrestleTall - 0.03f, e * (half - 0.10f));
                foreach (var s in new[] { -1f, 1f })
                {
                    // The legs cross under the poles and stick out above them, as whoever tied them left it.
                    var down = V(s * 0.40f, -0.06f, e * foot);
                    var up = V(-s * 0.075f, TrestleTall + 0.075f, e * (half - 0.13f));
                    Rod(down, up, 0.046f, Bark(), 0.036f, 9);
                    Lump(up, V(0.033f, 0.012f, 0.033f), Tint(Split, 0.9f), 0f, 0.05f, 8);
                }
                Lash(top + Y * -0.035f, V(0f, 0f, 1f), 0.105f, 4, 0.013f);
                Rod(V(-0.31f, 0.27f, e * (foot - 0.055f)), V(0.31f, 0.30f, e * (foot - 0.055f)), 0.030f, Bark(), 0.026f, 8);
            }
            Rod(V(0f, 0.285f, -foot + 0.02f), V(0f, 0.285f, foot - 0.02f), 0.032f, Bark(), 0.028f, 8);
            foreach (var e in new[] { -1f, 1f }) Lash(V(0f, 0.285f, e * (foot - 0.055f)), X, 0.050f, 3, 0.011f);
            Hard(Y * 0.62f, V(0.62f, 1.24f, 1.62f), true);
        }

        /// <summary>One metre of rope along X: whoever asks for it bends it.</summary>
        internal void Tether() => Bend(t => V(t, 0f, 0f), Y, 0.012f, Rope, 18, 5);

        /// <summary>The tent of the drover: green canvas and a band of raw cloth, tall enough for his hat beside the bed.</summary>
        internal void DroverTent() => SleepingTent(Leafy, Cream, Finish(new Color(0.24f, 0.40f, 0.36f), 0.6f), Cream, false, true);
    }
}
