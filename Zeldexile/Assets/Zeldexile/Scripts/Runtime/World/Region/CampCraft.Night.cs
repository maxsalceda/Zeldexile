using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>The corners where two of the first camp change for the night: the rail of a curtain and what holds it.</summary>
    internal sealed partial class CampCraft
    {
        /// <summary>An iron rail that comes out of the wall of the hut and goes back to it. x to the right of whoever stands inside
        /// looking out, z to the front; "ends" is where the wall is.</summary>
        internal static Mesh SmithRail(Vector3[] rail, float high, float ends)
        {
            var craft = new CampCraft(null, Vector3.zero, 970) { Floor = _ => 0f };
            craft.Rail(rail, high, Iron, 0.011f);
            foreach (var side in new[] { rail[0], rail[rail.Length - 1] })
            {
                // A plate on the boards and a scroll under the bar carry it.
                var wall = V(side.x, high, ends);
                craft.Plank(wall + V(0f, -0.10f, 0.010f), wall + V(0f, 0.05f, 0.010f), 0.055f, 0.014f, Iron, Vector3.forward);
                craft.Bend(t => wall + V(0f, -0.09f * (1f - t) * (1f - t) - 0.004f, 0.012f + 0.17f * Mathf.Sin(t * Mathf.PI * 0.5f)), X, 0.007f, Iron, 10, 6);
                craft.Lump(wall + V(0f, -0.075f, 0.022f), V(0.009f, 0.009f, 0.006f), Tint(Iron, 1.3f), 0f, 0f, 7);
                craft.Lump(wall + V(0f, 0.028f, 0.022f), V(0.009f, 0.009f, 0.006f), Tint(Iron, 1.3f), 0f, 0f, 7);
            }
            return Kept(craft, "Varão da cortina");
        }

        /// <summary>A ring of bent wood hung from the ridge of a tent by three cords. "ridge" is a point of the pole above, in the same axes.</summary>
        internal static Mesh TentRing(Vector3[] rail, float high)
        {
            var craft = new CampCraft(null, Vector3.zero, 971) { Floor = _ => 0f };
            craft.Rail(rail, high, Walnut, 0.011f);
            for (var k = 0; k < 3; k++)
            {
                var p = rail[(k * (rail.Length - 1)) / 3];
                p.y = high;
                craft.Lash(p, V(p.z, 0f, -p.x).normalized, 0.014f, 3, 0.004f);
            }
            return Kept(craft, "Argola da cortina");
        }

        /// <summary>The three turns of rope on the ridge pole from which the ring hangs.</summary>
        internal static Mesh RidgeKnots(Vector3[] knots)
        {
            var craft = new CampCraft(null, Vector3.zero, 973) { Floor = _ => 0f };
            foreach (var knot in knots) craft.Lash(knot, Vector3.forward, 0.036f, 3, 0.005f);
            return Kept(craft, "Nós da cumeeira");
        }

        /// <summary>One metre of thin rope along +y, to be stretched between two points.</summary>
        internal static Mesh HoistRope()
        {
            var craft = new CampCraft(null, Vector3.zero, 974) { Floor = _ => 0f };
            craft.Rod(Vector3.zero, Vector3.up, 0.0045f, Rope, 0.0045f, 5);
            return Kept(craft, "Corda da argola");
        }

        /// <summary>Two wooden pegs with an iron tip, for a great sword to hang by its guard. Along +z, out of the wall.</summary>
        internal static Mesh SwordPegs(float apart, float reach)
        {
            var craft = new CampCraft(null, Vector3.zero, 972) { Floor = _ => 0f };
            craft.Plank(V(-apart * 0.5f - 0.05f, 0f, 0.012f), V(apart * 0.5f + 0.05f, 0f, 0.012f), 0.07f, 0.024f, Walnut, Vector3.forward);
            foreach (var s in new[] { -0.5f, 0.5f })
            {
                craft.Rod(V(s * apart, 0f, 0.01f), V(s * apart, 0.018f, reach), 0.012f, Timber, 0.010f, 7);
                craft.Lump(V(s * apart, 0.022f, reach), V(0.014f, 0.014f, 0.010f), Iron, 0f, 0f, 8);
            }
            return Kept(craft, "Cavilhas da espada");
        }

        private void Rail(Vector3[] rail, float high, Color colour, float thick)
        {
            for (var i = 1; i < rail.Length; i++)
            {
                Vector3 a = rail[i - 1], b = rail[i];
                a.y = b.y = high;
                Rod(a, b + (b - a).normalized * 0.004f, thick, colour, thick, 8);
            }
        }

        private static Mesh Kept(CampCraft craft, string name)
        {
            var mesh = StylizedTree.Finish(craft.Solid, name);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return mesh;
        }

        /// <summary>The cloths of a curtain: 0 the field, 1 the narrow bands, 2 the wide one.</summary>
        internal static Color CurtainCloth(bool smith, int cloth)
        {
            return Finish(cloth switch
            {
                1 => smith ? new Color(0.13f, 0.24f, 0.36f) : new Color(0.12f, 0.50f, 0.50f),
                2 => smith ? new Color(0.90f, 0.86f, 0.74f) : new Color(0.80f, 0.27f, 0.20f),
                _ => smith ? new Color(0.30f, 0.52f, 0.70f) : new Color(0.95f, 0.80f, 0.46f)
            }, 0.1f);
        }
    }
}
