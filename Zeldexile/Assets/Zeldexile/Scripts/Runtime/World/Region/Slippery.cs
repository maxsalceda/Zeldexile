using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Marks wood or rock that nobody climbs or stands on: whoever lands there slides to the soil (SlideModel, PlayerMotor.Slide).
    /// Its place is the axis he is pushed away from; the closed rock of a range pushes along its own ways down instead
    /// (ShedField). It goes together with NoHolds, which keeps the hands off.
    /// </summary>
    internal sealed class Slippery : MonoBehaviour
    {
        private static readonly List<Slippery> All = new List<Slippery>();

        /// <summary>Distance from the axis within which its wood reaches the ground (m).</summary>
        internal float Reach;
        private ShedField _rock;
        private bool _ground;
        private Vector3 _corner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => All.Clear();

        private void OnEnable()
        {
            if (Reach > 0f) All.Add(this);
        }

        private void OnDisable()
        {
            if (Reach > 0f) All.Remove(this);
        }

        /// <summary>The marks of a solid and of all the solids under it.</summary>
        internal static Slippery Mark(GameObject solid, float reach)
        {
            var mark = solid.AddComponent<Slippery>();
            mark.Reach = reach;
            mark.OnEnable();
            solid.AddComponent<NoHolds>();
            return mark;
        }

        /// <summary>A piece of the closed rock of a range, or something that stands on it.</summary>
        /// <param name="corner">World place of the corner of the region the rock belongs to.</param>
        /// <param name="ground">The rock itself: it has no axis of its own.</param>
        internal static void Mark(GameObject solid, ShedField rock, Vector3 corner, bool ground = false)
        {
            var mark = Mark(solid, 0f);
            mark._rock = rock;
            mark._corner = corner;
            mark._ground = ground;
        }

        /// <summary>On a range two hollows may hold him: each hop out of the same place tries another way.</summary>
        internal bool Searches => _rock != null;

        /// <summary>The level way the slide pushes from here, and how far out he already is (it only has to grow).</summary>
        internal Vector3 Outward(Vector3 from, Vector3 facing, out float gone)
        {
            if (_rock != null && _rock.Way(from.x - _corner.x, from.z - _corner.z, out var way, out var left))
            {
                gone = -left;
                return new Vector3(way.u, 0f, way.v);
            }

            if (_ground)
            {
                gone = 0f;
                return facing;
            }

            var away = from - transform.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : facing;
            gone = Vector3.Dot(from - transform.position, away) - from.y;
            return away;
        }

        /// <summary>A point is among the roots of such a thing.</summary>
        internal static bool Around(Vector3 point)
        {
            foreach (var one in All)
            {
                var to = point - one.transform.position;
                if (to.x * to.x + to.z * to.z < one.Reach * one.Reach) return true;
            }
            return false;
        }
    }
}
