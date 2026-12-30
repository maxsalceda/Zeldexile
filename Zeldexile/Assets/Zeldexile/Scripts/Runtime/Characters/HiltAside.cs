using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Crouched, each thigh comes up where the hilt on its hip hangs. It pushes the hilt out, and the scabbard turns on the
    /// straps that hold it: the hilt goes out the most, the point a little in behind him.
    /// </summary>
    internal sealed class HiltAside
    {
        /// <summary>The place of the straps on the scabbard, that hardly moves, in metres from the middle of the fist.</summary>
        private const float Pivot = 0.35f;
        private const float Limit = 15f;
        /// <summary>In a run it stays this many degrees out, clear of the thigh at the top of the step: following each step, it would flap.</summary>
        private const float Run = 2.8f;
        /// <summary>Pommel, grip and guard: where along the weapon, and how thick.</summary>
        private static readonly Vector2[] Hilt = { new Vector2(-0.11f, 0.026f), new Vector2(-0.04f, 0.02f), new Vector2(0.03f, 0.02f), new Vector2(0.09f, 0.024f) };

        private float _turn, _speed;

        /// <summary>Whether the scabbard is off its rest now.</summary>
        internal bool Active => _turn > 0f;

        /// <summary>Turns the holder of the scabbard by what the thigh asks now.</summary>
        internal void Apply(Transform holder, Transform scabbard, Vector3 hip, Vector3 knee, (float hip, float knee, float ankle) round, Vector3 outward, Vector3 up, float weight, float run, float dt)
        {
            if (weight <= 0f && run <= 0f && _turn <= 0f) return;
            var axis = scabbard.forward;
            var bone = knee - hip;
            var length = Mathf.Max(bone.sqrMagnitude, 1e-6f);
            // Out, and a little over: at right angles to the thigh and to the weapon.
            var way = Vector3.ProjectOnPlane(outward + up * 0.35f, axis).normalized;
            var wanted = 0f;
            if (weight > 0f)
            {
                var across = way - bone * (Vector3.Dot(way, bone) / length);
                var steep = across.sqrMagnitude;
                foreach (var part in Hilt)
                {
                    var point = scabbard.position + axis * part.x;
                    var t = Mathf.Clamp01(Vector3.Dot(point - hip, bone) / length);
                    var off = point - hip - bone * t;
                    var room = Mathf.Lerp(round.hip, round.knee, t) + part.y;
                    if (off.sqrMagnitude >= room * room || steep < 0.05f) continue;
                    // How far along that way the point leaves the thigh.
                    var half = Vector3.Dot(off, across);
                    var need = (Mathf.Sqrt(Mathf.Max(0f, half * half + steep * (room * room - off.sqrMagnitude))) - half) / steep;
                    wanted = Mathf.Max(wanted, Mathf.Atan2(need, Pivot - part.x) * Mathf.Rad2Deg);
                }
            }

            wanted = Mathf.Max(Mathf.Min(wanted, Limit) * weight, Run * run);
            if (dt > 0f) _turn = Mathf.SmoothDamp(_turn, wanted, ref _speed, wanted > _turn ? 0.03f : 0.12f, float.PositiveInfinity, dt);
            if (_turn < 0.05f && wanted <= 0f)
            {
                _turn = _speed = 0f;
                return;
            }

            var pivot = scabbard.position + axis * Pivot;
            var turn = Quaternion.AngleAxis(_turn, Vector3.Cross(way, axis));
            holder.SetPositionAndRotation(pivot + turn * (holder.position - pivot), turn * holder.rotation);
        }
    }
}
