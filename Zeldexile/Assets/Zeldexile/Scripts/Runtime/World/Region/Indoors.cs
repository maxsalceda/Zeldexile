using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The rooms of the region: houses with a roof over a box of walls, and the cave. One list answers for everything
    /// that changes under a roof: the light that fills the shade, the rain, the sounds, the camera and the climbing.
    /// </summary>
    internal sealed class Indoors : MonoBehaviour
    {
        internal sealed class Room
        {
            internal Vector3 Floor;
            internal float Yaw, Daylight = 0.60f, Warmth = 1f;
            /// <summary>Half width, height of the walls, half depth.</summary>
            internal Vector3 Half;
            /// <summary>How far the ridge stands over the top of the walls, and whether it runs along the width.</summary>
            internal float Rise;
            internal bool AlongWidth, Cave;

            internal float Depth(Vector3 p)
            {
                var d = p - Floor;
                float a = Yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float x = Mathf.Abs(c * d.x - s * d.z), z = Mathf.Abs(s * d.x + c * d.z);
                var top = Half.y + Rise * (1f - (AlongWidth ? z / Half.z : x / Half.x));
                var depth = Mathf.Min(Mathf.Min(Half.x - x, Half.z - z), Mathf.Min(d.y + 0.32f, top - d.y));
                if (!Cave || depth <= 0f) return depth;
                // The box of the cave also holds rock and open air: only what lies under the skin of the hill is inside.
                var world = RegionWorld.Current;
                return world == null ? depth : Mathf.Min(depth, world.GroundY(p) - p.y - 0.8f);
            }
        }

        private static readonly List<Room> Rooms = new List<Room>();
        private static readonly Vector4[] At = new Vector4[4], Axis = new Vector4[4], Half = new Vector4[4], Kind = new Vector4[4];
        private static readonly int AtId = Shader.PropertyToID("_ZxRoomAt"), AxisId = Shader.PropertyToID("_ZxRoomAxis"),
            HalfId = Shader.PropertyToID("_ZxRoomHalf"), KindId = Shader.PropertyToID("_ZxRoomKind");
        /// <summary>Farther than this nobody can tell how a room is lit.</summary>
        private const float Reach = 90f;
        private readonly Room[] _near = new Room[4];
        private Camera _eye;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Rooms.Clear();
            Stairwells.Clear();
        }

        internal static void Add(Room room) => Rooms.Add(room);

        private static readonly List<(Vector3 Foot, float Radius, float Height)> Stairwells = new List<(Vector3, float, float)>();

        /// <summary>A narrow round of steps under the open sky: the hero walks up it instead of grabbing its walls.</summary>
        internal static void Stairwell(Vector3 foot, float radius, float height) => Stairwells.Add((foot, radius, height));

        /// <summary>The room around a point, or null under the open sky.</summary>
        internal static Room Around(Vector3 p)
        {
            foreach (var room in Rooms)
                if (room.Depth(p) > 0f) return room;
            return null;
        }

        /// <summary>1 under a roof, easing to 0 within half a metre of the way out.</summary>
        internal static float Cover(Vector3 p)
        {
            var best = 0f;
            foreach (var room in Rooms) best = Mathf.Max(best, Mathf.InverseLerp(-0.05f, 0.45f, room.Depth(p)));
            return best;
        }

        /// <summary>How low the ceiling is for the camera: 1 in a house, less in the wide cave.</summary>
        internal static float Closeness(Vector3 p)
        {
            var best = 0f;
            foreach (var room in Rooms)
                best = Mathf.Max(best, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.6f, 0.4f, room.Depth(p))) * (room.Cave ? 0.30f : 0.86f));
            return best;
        }

        /// <summary>Inside a house nobody climbs the furniture or the walls.</summary>
        internal static bool House(Vector3 p)
        {
            foreach (var (foot, radius, height) in Stairwells)
                if (p.y > foot.y - 0.5f && p.y < foot.y + height && new Vector2(p.x - foot.x, p.z - foot.z).sqrMagnitude < radius * radius) return true;
            var room = Around(p + Vector3.up * 0.5f);
            return room != null && !room.Cave;
        }

        private void OnDestroy()
        {
            Rooms.Clear();
            Stairwells.Clear();
            System.Array.Clear(At, 0, 4);
            Shader.SetGlobalVectorArray(AtId, At);
        }

        private void LateUpdate()
        {
            if (_eye == null) _eye = Camera.main;
            if (_eye == null || Rooms.Count == 0) return;
            var eye = _eye.transform.position;
            for (var k = 0; k < 4; k++) _near[k] = null;
            foreach (var room in Rooms)
            {
                var candidate = room;
                for (var k = 0; k < 4 && candidate != null; k++)
                    if (_near[k] == null || Away(candidate, eye) < Away(_near[k], eye)) (_near[k], candidate) = (candidate, _near[k]);
            }

            for (var k = 0; k < 4; k++)
            {
                var room = _near[k];
                if (room == null || Away(room, eye) > Reach)
                {
                    At[k] = Vector4.zero;
                    continue;
                }

                var a = room.Yaw * Mathf.Deg2Rad;
                At[k] = new Vector4(room.Floor.x, room.Floor.y, room.Floor.z, 1f);
                Axis[k] = new Vector4(Mathf.Cos(a), Mathf.Sin(a), room.Daylight, room.Warmth);
                Half[k] = new Vector4(room.Half.x, room.Half.y, room.Half.z, room.Rise);
                Kind[k] = new Vector4(room.AlongWidth ? 1f : 0f, room.Cave ? 1f : 0f, 0f, 0f);
            }

            Shader.SetGlobalVectorArray(AtId, At);
            Shader.SetGlobalVectorArray(AxisId, Axis);
            Shader.SetGlobalVectorArray(HalfId, Half);
            Shader.SetGlobalVectorArray(KindId, Kind);
        }

        private static float Away(Room room, Vector3 eye) =>
            Mathf.Max(0f, (room.Floor - eye).magnitude - Mathf.Max(room.Half.x, room.Half.z));
    }
}
