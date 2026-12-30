using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>
    /// An arrow from a creature: slow enough to dodge, stopped by the shield like any blow, sent back to the archer
    /// by a perfect guard, harmless to the archer's own kind. A miss stays stuck where it hit for a while.
    /// </summary>
    public sealed class EnemyArrow : MonoBehaviour
    {
        public const float Speed = 21f;
        private const float Range = 30f, StuckSeconds = 6f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        // The hero stands on the Ignore Raycast layer (the camera and the ground probes skip it): the arrow must not.
        private const int Everything = ~0;

        private EnemyBrain _owner;
        private Vector3 _direction, _origin;
        private int _attack;
        private float _travelled;
        private bool _returned;

        public static EnemyArrow Loose(EnemyBrain owner, Vector3 origin, Vector3 direction, int attack)
        {
            var go = new GameObject("Flecha inimiga");
            go.transform.position = origin;
            var arrow = go.AddComponent<EnemyArrow>();
            arrow._owner = owner;
            arrow._origin = origin;
            arrow._attack = attack;
            arrow.Aim(direction);
            HeroBow.Fletch(go.transform);
            return arrow;
        }

        private void Aim(Vector3 direction)
        {
            _direction = direction.normalized;
            if (_direction.sqrMagnitude < 0.5f) _direction = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(_direction);
        }

        private void Update()
        {
            var step = Speed * Time.deltaTime;
            var count = Physics.SphereCastNonAlloc(transform.position, 0.09f, _direction, Hits, step, Everything, QueryTriggerInteraction.Ignore);
            var best = -1;
            for (var i = 0; i < count; i++)
            {
                var other = Hits[i].collider;
                var brain = other.GetComponentInParent<EnemyBrain>();
                if (brain != null && !_returned) continue;
                var life = other.GetComponentInParent<Health>();
                if (life != null && (life.IsInvulnerable || life.IsDead)) continue;
                // On its way back it is the hero's: he may walk into it.
                if (_returned && life != null && brain == null) continue;
                if (best < 0 || Hits[i].distance < Hits[best].distance) best = i;
            }

            if (best >= 0)
            {
                Land(Hits[best]);
                return;
            }

            transform.position += _direction * step;
            _travelled += step;
            if (_travelled > Range) Destroy(gameObject);
        }

        private void Land(RaycastHit hit)
        {
            var life = hit.collider.GetComponentInParent<Health>();
            if (life == null)
            {
                if (hit.distance > 0f) transform.position = hit.point + _direction * 0.10f;
                enabled = false;
                Destroy(gameObject, StuckSeconds);
                return;
            }

            var attack = _attack;
            var shield = life.GetComponent<IDamageInterceptor>();
            if (shield != null && shield.TryIntercept(attack, _origin, out var through, out var perfect))
            {
                if (perfect)
                {
                    // Straight back to whoever shot it.
                    _returned = true;
                    _travelled = 0f;
                    Aim(_owner != null ? _owner.transform.position + Vector3.up * 0.8f - transform.position : -_direction);
                    return;
                }

                attack = through;
            }

            if (attack > 0) life.TakeDamage(attack, Element.None, direction: _direction);
            Destroy(gameObject);
        }
    }
}
