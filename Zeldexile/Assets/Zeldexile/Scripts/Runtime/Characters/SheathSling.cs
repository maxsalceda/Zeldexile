using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The two straps a scabbard hangs from. Their upper ends stay in the waistband wherever the scabbard swings: each point
    /// of them belongs partly to the hips and partly to the scabbard, as TravelGear.Sling wrote in its second set of UVs,
    /// and they lie over the thigh they pass, not in it.
    /// </summary>
    internal sealed class SheathSling
    {
        /// <summary>The trousers round the thigh seen from its outer side, at the joint of the hip and at the knee.</summary>
        private const float Hip = 0.088f, Knee = 0.08f;

        private readonly Transform _hips, _scabbard;
        private readonly Mesh _mesh;
        private readonly Vector3[] _rest, _now;
        private readonly Vector2[] _holds;
        private readonly float[] _made;
        private readonly Matrix4x4 _place;
        private Vector3 _top, _run;

        /// <summary>Call it while he stands at rest and the scabbard hangs from him. The mesh given is copied.</summary>
        /// <param name="aside">Straight out from this hip.</param>
        /// <param name="fuller">How much wider than the arm is long these hips are.</param>
        internal SheathSling(MeshFilter piece, Mesh straps, Transform hips, Transform scabbard, Transform leg, Transform knee, Vector3 aside, float fuller)
        {
            (_hips, _scabbard) = (hips, scabbard);
            _mesh = Object.Instantiate(straps);
            _mesh.name = straps.name;
            _mesh.MarkDynamic();
            _rest = straps.vertices;
            _now = new Vector3[_rest.Length];
            _holds = straps.uv2;
            _place = hips.worldToLocalMatrix * scabbard.localToWorldMatrix;
            piece.sharedMesh = _mesh;
            // They were cut to lie right over the leg of someone standing: what this thigh, a plain cone, would still ask of them there.
            _made = new float[_rest.Length];
            if (leg == null || knee == null) return;
            var thigh = new Thigh(scabbard, leg, knee, aside, fuller);
            for (var i = 0; i < _rest.Length; i++)
                if (_holds[i].x > 0f) _made[i] = thigh.Push(_rest[i], _holds[i].y);
        }

        /// <summary>The trousers round a thigh, in the space of the scabbard.</summary>
        private readonly struct Thigh
        {
            internal readonly Vector3 Top, Run;
            private readonly Vector3 _way;
            private readonly float _scale, _wide, _length;

            internal Thigh(Transform scabbard, Transform leg, Transform knee, Vector3 aside, float fuller)
            {
                Top = scabbard.InverseTransformPoint(leg.position);
                Run = scabbard.InverseTransformPoint(knee.position) - Top;
                _way = scabbard.InverseTransformDirection(aside);
                _scale = 1f / Mathf.Max(1e-4f, scabbard.lossyScale.x);
                (_wide, _length) = (0.3f * fuller, Mathf.Max(1e-8f, Run.sqrMagnitude));
            }

            internal Vector3 Way => _way;

            /// <summary>How far aside a point of the strap has to go to lie on the cloth.</summary>
            /// <param name="height">How far out of the middle of the strap it is.</param>
            internal float Push(Vector3 point, float height)
            {
                var along = Mathf.Clamp01(Vector3.Dot(point - Top, Run) / _length);
                var off = point - Top - Run * along;
                var room = (Mathf.Lerp(Hip, Knee, along) + _wide + height) * _scale;
                var inside = room * room - off.sqrMagnitude;
                if (inside <= 0f) return 0f;
                var side = Vector3.Dot(off, _way);
                return Mathf.Sqrt(side * side + inside) - side;
            }
        }

        internal void Follow(Transform leg, Transform knee, Vector3 aside, float fuller)
        {
            if (leg == null || knee == null) return;
            // Where the waistband is now, seen from the scabbard, and how far that is from where it was made.
            var belt = _scabbard.worldToLocalMatrix * _hips.localToWorldMatrix * _place;
            var away = 0f;
            for (var i = 0; i < 12; i++) away = Mathf.Max(away, Mathf.Abs(belt[i / 4 + i % 4 * 4] - (i / 4 == i % 4 ? 1f : 0f)));
            var thigh = new Thigh(_scabbard, leg, knee, aside, fuller);
            // Neither the scabbard nor the leg has moved since the last time.
            if (away < 2e-4f && (thigh.Top - _top).sqrMagnitude + (thigh.Run - _run).sqrMagnitude < 1e-7f) return;
            (_top, _run) = (thigh.Top, thigh.Run);
            // With the scabbard in its place they ask for no more than what the leg has moved.
            var asMade = 1f - Mathf.Clamp01(away / 0.04f);
            for (var i = 0; i < _rest.Length; i++)
            {
                var hold = _holds[i].x;
                if (hold <= 0f)
                {
                    _now[i] = _rest[i];
                    continue;
                }

                var point = Vector3.LerpUnclamped(_rest[i], belt.MultiplyPoint3x4(_rest[i]), hold);
                _now[i] = point + thigh.Way * Mathf.Max(0f, thigh.Push(point, _holds[i].y) - _made[i] * asMade);
            }

            _mesh.vertices = _now;
            _mesh.RecalculateBounds();
        }

        internal void Drop() => Object.Destroy(_mesh);
    }
}
