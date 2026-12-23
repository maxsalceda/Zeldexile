using UnityEngine;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World.Region
{
    internal sealed partial class HouseCraft
    {
        /// <summary>The leaf of a front door around its hinge: boards, ledges, iron straps and a ring on both sides.</summary>
        internal Builder Leaf(Door door)
        {
            var b = new Builder();
            const int boards = 5;
            float w = door.Width / boards, t = door.Thick;
            for (var k = 0; k < boards; k++)
                Beam(b, V((k + 0.5f) * w, 0.015f, 0f), V((k + 0.5f) * w, door.Height, 0f), w - 0.006f, t * 0.62f, Tint(door.Board, Roll(0.92f, 1.08f)), Vector3.forward, 0.008f);
            foreach (var y in new[] { 0.28f, door.Height * 0.52f, door.Height - 0.28f })
            {
                Beam(b, V(0.05f, y, -t * 0.46f), V(door.Width - 0.05f, y, -t * 0.46f), 0.17f, t * 0.5f, Tint(door.Board, 0.8f), Vector3.back, 0.010f);
                if (y > 0.5f && y < door.Height - 0.5f) continue;
                Beam(b, V(0f, y, t * 0.36f), V(door.Width * 0.78f, y, t * 0.36f), 0.055f, 0.014f, door.Strap, Vector3.forward, 0.004f);
                Block(b, V(door.Width * 0.80f, y, t * 0.36f), V(0.045f, 0.045f, 0.007f), Quaternion.Euler(0f, 0f, 45f), 0.003f, door.Strap);
                for (var k = 0; k < 4; k++) Block(b, V(0.10f + k * door.Width * 0.18f, y, t * 0.48f), V(0.012f, 0.012f, 0.008f), Quaternion.Euler(0f, 0f, 45f), 0.003f, Tint(door.Strap, 1.4f));
            }
            for (var s = -1; s <= 1; s += 2)
            {
                var hub = V(door.Width - 0.13f, 1.02f, s * (t * 0.5f + (s < 0 ? 0.022f : 0f)));
                Block(b, hub, V(0.045f, 0.075f, 0.010f), Quaternion.identity, 0.004f, door.Strap);
                for (var k = 0; k < 10; k++)
                {
                    Vector3 P(int i) => hub + V(Mathf.Sin(i * Mathf.PI / 5f) * 0.055f, -0.055f + Mathf.Cos(i * Mathf.PI / 5f) * 0.055f, s * 0.024f);
                    Beam(b, P(k), P(k + 1), 0.014f, 0.014f, Tint(door.Strap, 1.25f), Vector3.forward, 0.003f);
                }
            }
            return b;
        }
    }
}
