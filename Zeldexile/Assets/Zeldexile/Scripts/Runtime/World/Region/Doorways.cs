using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>Marks a leaf, a shutter or a sash: a thing that swings, where no climber finds a hold.</summary>
    internal sealed class ClosedToHands : MonoBehaviour { }

    /// <summary>Marks what a camp is made of: canvas, poles, carts and stalls, too weak or too smooth to bear a climber.
    /// He neither takes hold of it from the ground nor slides onto it from a rock beside it.</summary>
    internal sealed class NoHolds : MonoBehaviour { }

    /// <summary>The stretches of wall taken by doors and gates. Nobody climbs there: the walls around them stay climbable.</summary>
    internal static class Doorways
    {
        private struct Opening
        {
            public Transform House;
            public Vector3 Centre;
            public Quaternion Facing;
            public Vector3 Half;
        }

        private static readonly List<Opening> All = new List<Opening>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => All.Clear();

        /// <summary>centre: middle of the opening in the axes of the house; outward: where the door looks.</summary>
        internal static void Add(Transform house, Vector3 centre, Vector3 outward, float width, float height)
        {
            All.RemoveAll(o => o.House == null);
            // A frame around the leaf, and room for the body of whoever stands in front of it.
            All.Add(new Opening { House = house, Centre = centre, Facing = Quaternion.LookRotation(outward), Half = new Vector3(width * 0.5f + 0.24f, height * 0.5f + 0.24f, 1.15f) });
        }

        /// <summary>Whether a body of this half width, with its feet here, would hang over a doorway.</summary>
        internal static bool Bars(Vector3 feet, float width = 0.3f)
        {
            foreach (var o in All)
            {
                if (o.House == null || (o.House.position - feet).sqrMagnitude > 900f) continue;
                var p = Quaternion.Inverse(o.Facing) * (o.House.InverseTransformPoint(feet) - o.Centre);
                if (Mathf.Abs(p.x) < o.Half.x + width && Mathf.Abs(p.z) < o.Half.z && p.y + 0.15f < o.Half.y && p.y + 1.7f > -o.Half.y) return true;
            }
            return false;
        }
    }
}
