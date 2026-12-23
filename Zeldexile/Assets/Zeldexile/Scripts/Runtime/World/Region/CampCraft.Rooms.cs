using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>Lights and furniture that hang on walls or stand under a roof.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>A burning torch in an iron cradle on a wall (point on the wall, direction away from it).</summary>
        internal void WallTorch(Vector3 at, Vector3 wall)
        {
            var side = Vector3.Cross(Y, wall).normalized;
            var foot = at + wall * 0.10f - Y * 0.34f;
            var head = at + wall * 0.32f + Y * 0.30f;
            var axis = (head - foot).normalized;
            Rod(at - wall * 0.12f, at + wall * 0.03f, 0.085f, Iron, 0.075f, 6);
            Rod(at - Y * 0.17f - wall * 0.12f, at - Y * 0.17f + wall * 0.02f, 0.055f, Iron, 0.05f, 6);
            Bend(t => Vector3.Lerp(at, foot + axis * 0.38f, t) - Y * (0.05f * Mathf.Sin(t * Mathf.PI)), side, 0.016f, Iron, 6, 5);
            Bend(t => Vector3.Lerp(at - Y * 0.17f, foot + axis * 0.14f, t) - Y * (0.03f * Mathf.Sin(t * Mathf.PI)), side, 0.014f, Iron, 6, 5);
            Rod(foot, head, 0.027f, Timber, 0.040f, 7);
            Ring(foot + axis * 0.38f, axis, 0.043f, 0.011f, Iron, 9);
            Ring(foot + axis * 0.14f, axis, 0.038f, 0.010f, Iron, 9);
            Lash(head - axis * 0.05f, axis, 0.046f, 5, 0.013f);
            for (int i = 0; i < 5; i++)
            {
                var dir = Radial(i * Tau / 5f + 0.3f);
                Bend(t => head + axis * (t * 0.17f) + dir * (0.035f + 0.045f * Mathf.Sin(t * 2.2f)), Vector3.Cross(dir, Y), 0.008f, Iron, 5, 4);
            }
            Lump(head + axis * 0.06f, V(0.055f, 0.07f, 0.055f), new Color(1f, 0.28f, 0.03f, 0.7f), 0f, 0.1f, 7);
            var crown = head + axis * 0.07f;
            Tongue(crown, 0.085f, 0.50f);
            for (int i = 0; i < 4; i++) Tongue(crown + Radial(i * Tau / 4f + 0.5f) * 0.035f, Roll(0.050f, 0.064f), Roll(0.24f, 0.36f));
            Halo(head + Y * 0.22f, 0.9f, new Color(1f, 0.46f, 0.12f), 0.62f);
        }

        /// <summary>A floor of rough boards on two beams, laid across an old tower (x along the boards).</summary>
        internal void Lookout(float length, float depth)
        {
            foreach (var z in new[] { -depth * 0.32f, depth * 0.32f }) Rod(V(-length * 0.5f - 0.1f, -0.17f, z), V(length * 0.5f + 0.1f, -0.15f, z), 0.09f, Walnut, 0.08f, 7);
            var count = Mathf.RoundToInt(depth / 0.27f);
            for (var k = 0; k < count; k++)
            {
                var z = ((k + 0.5f) / count - 0.5f) * depth;
                Plank(V(-length * 0.5f + Roll(-0.10f, 0.10f), -0.03f, z), V(length * 0.5f + Roll(-0.10f, 0.10f), -0.03f, z), depth / count - 0.015f, 0.055f, k % 3 == 0 ? Split : Timber, Y);
            }
            Hard(V(0f, -0.06f, 0f), V(length, 0.12f, depth));
        }

        private void Halo(Vector3 p, float size, Color tint, float strength)
        {
            var mark = new Vector4(size, size, 0.22f, strength);
            int a = Halos.Add(p, Y, tint, mark, new Vector2(-1f, -1f));
            Halos.Add(p, Y, tint, mark, new Vector2(-1f, 1f));
            Halos.Add(p, Y, tint, mark, new Vector2(1f, 1f));
            Halos.Add(p, Y, tint, mark, new Vector2(1f, -1f));
            Halos.Triangles.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
        }
    }
}
