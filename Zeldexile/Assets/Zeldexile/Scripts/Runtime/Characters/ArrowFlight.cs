using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The arrow the player sees between the string and the target. The projectile flies from the hero's axis and alone
    /// decides the hit; this shaft starts nocked on the bow, as it was drawn on the frame of the shot, and closes in on
    /// the projectile's line before the first thing in its way.
    /// </summary>
    [DefaultExecutionOrder(1190)] // After HeroBow placed the bow of this frame.
    internal sealed class ArrowFlight : MonoBehaviour
    {
        private const float Longest = 8f;
        private Transform _projectile, _bow;
        private Vector3 _start, _nock, _aside, _behind;
        private Quaternion _nocked;
        private float _join;

        internal static void Follow(Transform arrow, Transform projectile, Transform bow, Vector3 nock)
        {
            var flight = arrow.gameObject.AddComponent<ArrowFlight>();
            flight._projectile = projectile;
            flight._bow = bow;
            flight._nock = nock;
            flight._start = projectile.position;
            flight._behind = projectile.InverseTransformPoint(arrow.position);
            flight._join = Physics.Raycast(projectile.position, projectile.forward, out var hit, Longest, Physics.AllLayers,
                QueryTriggerInteraction.Ignore) ? Mathf.Max(1.2f, hit.distance * 0.85f) : Longest;
            arrow.GetComponent<TrailRenderer>().emitting = false;
        }

        private void LateUpdate()
        {
            var forward = _projectile.forward;
            var line = _projectile.TransformPoint(_behind);
            var flown = Vector3.Dot(_projectile.position - _start, forward);
            if (_bow != null)
            {
                // First frame: exactly where the string let it go.
                var place = _bow.TransformPoint(_nock);
                _aside = place - (_start + forward * _behind.z);
                _nocked = _bow.rotation;
                _bow = null;
                transform.SetPositionAndRotation(place, _nocked);
                var streak = GetComponent<TrailRenderer>();
                streak.Clear();
                streak.emitting = true;
                if (flown <= 0f) return;
            }

            var t = Mathf.Clamp01(flown / _join);
            var left = 1f - t * t * (3f - 2f * t);
            // Its slope against the projectile's line, from the same curve, points the shaft along its own path.
            var heading = forward - _aside * (6f * t * (1f - t) / _join);
            transform.SetPositionAndRotation(line + _aside * left,
                Quaternion.Slerp(_nocked, Quaternion.LookRotation(heading, Vector3.up), Mathf.Clamp01(flown / 0.7f)));
            if (t >= 1f) enabled = false;
        }
    }
}
