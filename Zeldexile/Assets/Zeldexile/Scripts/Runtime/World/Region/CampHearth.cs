using UnityEngine;

namespace Zeldexile.World.Region
{
    internal sealed partial class CampCraft
    {
        // Open side of the tripod faces the approach from the orchard.
        private static readonly Vector3 Back = V(0.84f, 0f, 0.54f).normalized;
        private static readonly Vector3 Across = Vector3.Cross(Y, Back);

        internal void Hearth()
        {
            var ember = new Color(1f, 0.25f, 0.025f, 0.7f);
            for (int i = 0; i < 14; i++)
            {
                float a = i * Tau / 14 + Roll(-0.037f, 0.037f);
                var stone = Ground(Radial(a) * Roll(0.74f, 0.80f), 0.054f);
                var size = V(Roll(0.165f, 0.212f), Roll(0.12f, 0.19f), Roll(0.14f, 0.195f));
                Lump(stone, size, Tint(Hearthstone, Roll(0.70f, 1.32f)), -90f - a * Mathf.Rad2Deg, 0.137f);
                if (i % 3 != 0)
                {
                    var chip = Ground(Radial(a + 0.20f) * Roll(0.92f, 1.07f), 0.014f);
                    Lump(chip, size * 0.37f, Tint(Hearthstone, Roll(0.72f, 1.11f)), i * 46f, 0.13f, 6);
                }
            }

            // Embers sit between the splits. Keep sawn ends visible past the
            // charcoal so that this still reads as fuel in full sunlight.
            for (int i = 0; i < 7; i++)
            {
                float angle = i * Tau / 7f;
                var outer = Ground(Radial(angle) * Roll(0.58f, 0.67f), 0.092f);
                var inner = Y * Roll(0.16f, 0.25f) + Radial(angle + 1.12f) * 0.15f;
                var axis = (outer - inner).normalized;
                var edge = Vector3.Lerp(inner, outer, Roll(0.54f, 0.68f));
                Rod(inner, edge, 0.07f, Char, 0.096f);
                Rod(edge, outer, 0.098f, Tint(Walnut, Roll(0.82f, 1.26f)), 0.087f);
                Rod(outer, outer + axis * 0.007f, 0.069f, Split);
                Rod(outer + axis * 0.006f, outer + axis * 0.009f, 0.034f, Tint(Split, 0.72f));
                Ring(edge, axis, 0.095f, 0.009f, ember, 9);
                var coal = Ground(Radial(angle + 0.42f) * 0.43f, 0.05f);
                Lump(coal, V(0.126f, 0.06f, 0.083f), Char, 52f * i, 0.2f, 6);
                Lump(coal + Y * 0.045f, V(0.083f, 0.022f, 0.048f), ember, 52f * i, 0.16f, 6);
            }
            Blaze(Y * 0.10f, 0.36f, 0.36f, 0.92f);
            Tripod();
            Kettle();
            if (_world != null) Seats();
        }

        // One flame: a card that turns to the eye, all its corners at its foot. Flame.shader opens it and gives it its shape.
        private void Lick(Vector3 root, float half, float height)
        {
            var mark = new Vector4(Roll(0f, Tau), height, half, 0f);
            int a = Flames.Add(root, Y, Color.white, mark, new Vector2(-1f, 0f));
            Flames.Add(root, Y, Color.white, mark, new Vector2(-1f, 1f));
            Flames.Add(root, Y, Color.white, mark, new Vector2(1f, 1f));
            Flames.Add(root, Y, Color.white, mark, new Vector2(1f, 0f));
            Flames.Triangles.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
        }

        /// <summary>A small flame of its own: a candle, a torch, the mouth of a stove.</summary>
        private void Tongue(Vector3 root, float width, float height) => Lick(root - Y * (height * 0.06f), width * 1.9f, height * 1.2f);

        /// <summary>A fire over its fuel: a tall body in the middle, others around it at their own pace, licks along the edge.</summary>
        private void Blaze(Vector3 at, float reachX, float reachZ, float height)
        {
            float reach = Mathf.Sqrt(reachX * reachZ);
            Lick(at, reach * 1.25f, height);
            for (int i = 0; i < 4; i++)
            {
                var d = Radial(i * Tau / 4f + 0.6f);
                Lick(at + V(d.x * reachX, 0f, d.z * reachZ) * 0.46f - Y * 0.02f, reach * Roll(0.72f, 0.88f), height * Roll(0.62f, 0.80f));
            }
            for (int i = 0; i < 7; i++)
            {
                var d = Radial(i * Tau / 7f + 0.2f);
                Lick(at + V(d.x * reachX, 0f, d.z * reachZ) * Roll(0.78f, 0.98f) - Y * 0.03f, reach * Roll(0.34f, 0.46f), height * Roll(0.26f, 0.44f));
            }
        }

        private void Tripod()
        {
            var joint = Y * 1.625f;
            for (int i = 0; i < 3; i++)
            {
                float a = i == 0 ? -0.32f : i * Tau / 3f;
                var dir = Back * Mathf.Cos(a) + Across * Mathf.Sin(a);
                var foot = Ground(dir * 1.045f, -0.046f);
                var tip = joint + dir * 0.032f;
                var axis = (tip - foot).normalized;
                var end = tip + axis * (0.22f + 0.048f * i);
                Rod(foot, end, 0.056f, Tint(Timber, 0.88f + i * 0.08f), 0.036f);
                Rod(end, end + axis * 0.007f, 0.031f, Split);
                Rod(foot + axis * 0.08f, foot + axis * 0.185f, 0.061f, Iron, 0.059f);
                Lash(foot + axis * 0.25f, axis, 0.057f, 3, 0.010f);
            }
            Lash(joint, Y, 0.094f, 5, 0.018f);
            for (int i = 0; i < 4; i++)
            {
                var center = Y * (1.552f - 0.071f * i);
                var axis = i % 2 == 0 ? Across : Back;
                Bend(t => center + axis * (Mathf.Sin(Tau * t) * 0.031f) + Y * (Mathf.Cos(Tau * t) * 0.050f),
                    Vector3.Cross(Y, axis), 0.009f, i == 3 ? Brass : Iron, 10);
            }
        }

        private void Kettle()
        {
            var belly = Finish(Tint(Iron, 0.86f), 0.22f);
            var iron = Finish(Iron, 0.22f);
            var rim = Finish(Copper, 0.24f);
            Vessel(Vector3.zero, 24,
                (0.47f, 0f, Char), (0.47f, 0.165f, Char), (0.509f, 0.268f, belly),
                (0.574f, 0.348f, belly), (0.685f, 0.392f, iron), (0.76f, 0.39f, iron),
                (0.845f, 0.359f, rim), (0.878f, 0.357f, iron), (0.918f, 0.363f, Copper),
                (0.938f, 0.39f, Brass), (0.961f, 0.387f, Copper), (0.965f, 0.352f, Iron),
                (0.93f, 0.338f, belly), (0.875f, 0.331f, belly), (0.793f, 0.34f, belly));
            Ring(Y * 0.852f, Y, 0.358f, 0.011f, Brass, 24);
            Ring(Y * 0.581f, Y, 0.35f, 0.012f, Copper, 24);
            for (int i = 0; i < 14; i++)
            {
                var dir = Radial(i * Tau / 14f);
                var rivet = dir * 0.348f + Y * 0.868f;
                Rod(rivet, rivet + dir * 0.025f, 0.013f, Brass, 0.009f, 6);
            }

            // The bail pivots on brass pins beneath a rolled copper lip.
            for (int side = -1; side <= 1; side += 2)
            {
                var outwards = Across * side;
                var pivot = Y * 0.802f + outwards * 0.367f;
                Rod(pivot, pivot + outwards * 0.068f, 0.053f, Copper, 0.048f);
                Ring(pivot + outwards * 0.052f, outwards, 0.061f, 0.014f, Iron);
                Rod(pivot + outwards * 0.063f, pivot + outwards * 0.081f, 0.024f, Brass, 0.018f);
            }
            Bend(t => Across * (Mathf.Cos(t * Mathf.PI) * 0.419f) + Y * (0.844f + Mathf.Sin(t * Mathf.PI) * 0.473f),
                Back, 0.014f, Iron, 22, 7);
            Rod(-Across * 0.102f + Y * 1.313f, Across * 0.102f + Y * 1.313f, 0.020f, Copper);

            var broth = new Color(0.91f, 0.42f, 0.093f, 0.4f);
            Vessel(Vector3.zero, 24, (0.914f, 0.344f, broth), (0.909f, 0f, broth));
            for (int j = 0; j < 11; j++)
            {
                var center = Radial(j * 2.40f) * Roll(0.06f, 0.265f) + Y * 0.909f;
                var carrot = new Color(1f, 0.36f, 0.065f, 0.3f);
                var herb = new Color(0.35f, 0.65f, 0.13f, 0.3f);
                if (j % 3 == 0)
                    Rod(center - Y * 0.012f, center + Y * 0.019f, 0.044f, carrot, 0.036f, 7);
                else
                    Lump(center, V(0.051f, 0.019f, 0.025f), j % 2 == 0 ? herb : Linen, j * 98f, 0.09f, 6);
            }
            var grip = Across * 0.27f + Back * 0.12f + Y * 0.895f;
            var tip = grip + Across * 0.28f + Y * 0.34f + Back * 0.135f;
            var handle = (tip - grip).normalized;
            Rod(grip, tip, 0.017f, Split, 0.024f);
            Lash(tip - handle * 0.071f, handle, 0.025f, 4, 0.007f);
            Ring(tip + handle * 0.024f, Back, 0.029f, 0.008f, Copper, 9);
        }

        private void Seats()
        {
            foreach (var (du, dv, yaw) in CampfireLook.Seats)
            {
                var dir = Quaternion.Euler(0f, yaw, 0f) * X;
                var p = V(du, 0f, dv);
                var a = Ground(p - dir * 1.11f, 0.117f);
                var b = Ground(p + dir * 1.11f, 0.117f);
                var axis = (b - a).normalized;
                var right = Vector3.Cross(axis, Y).normalized;
                var up = Vector3.Cross(right, axis);
                Rod(a, b, 0.177f, Walnut, 0.16f, 11);
                for (int side = -1; side <= 1; side += 2)
                {
                    var end = side < 0 ? a : b;
                    var n = axis * side;
                    Rod(end, end + n * 0.009f, 0.136f, Split, 0.133f, 11);
                    Ring(end + n * 0.008f, axis, 0.092f, 0.004f, Tint(Split, 0.64f), 11);
                    Lash(end - n * 0.166f, axis, side < 0 ? 0.176f : 0.161f, 3, 0.012f);
                }
                // A woven saddle blanket drapes over the upper part of each log.
                var seat = (a + b) / 2f + axis * 0.21f;
                Fabric(8, 14, (u, v) =>
                {
                    float t = (v - 0.5f) * 3.84f;
                    float r = 0.186f + Mathf.Sin(u * 11.4f + v * 2.1f) * 0.007f;
                    return seat + axis * ((u - 0.5f) * 0.65f) + (up * Mathf.Cos(t) + right * Mathf.Sin(t)) * r;
                }, Finish(du < 0f ? Russet : Peacock, 0.6f), null, true);
            }

            // Dry split wood stowed beyond the northern bench, off the approach.
            for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3 - j; i++)
            {
                var p = V(-1.02f, 0f, 3.18f + 0.151f * i + 0.077f * j);
                var dir = Quaternion.Euler(0f, Roll(-9f, 6f), 0f) * X;
                var mid = Ground(p, 0.068f + j * 0.127f);
                var a = mid - dir * Roll(0.39f, 0.52f);
                var b = mid + dir * Roll(0.42f, 0.54f);
                Rod(a, b, 0.081f, Tint(Timber, Roll(0.70f, 1f)), 0.072f, 7);
                Rod(a, a - dir * 0.01f, 0.065f, Split, 0.059f, 7);
                Rod(b, b + dir * 0.01f, 0.063f, Split, 0.055f, 7);
            }
        }
    }
}
