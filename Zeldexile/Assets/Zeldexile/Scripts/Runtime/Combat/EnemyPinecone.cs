using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>
    /// The pine cone a Bugio Ruivo throws: an arc, slow enough to sidestep, stopped by the shield like any blow and
    /// sent back to the thrower by a perfect guard. It spares the thrower's own side unless it was sent back.
    /// </summary>
    public sealed class EnemyPinecone : MonoBehaviour
    {
        private const float Gravity = 18f, Pace = 15f, Life = 4f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        // The hero stands on the Ignore Raycast layer (the camera and the ground probes skip it): the cone must not.
        private const int Everything = ~0;
        private static Mesh _mesh;

        private EnemyBrain _owner;
        private Vector3 _velocity, _origin;
        private int _attack;
        private float _age;
        private bool _returned;

        public static EnemyPinecone Lob(EnemyBrain owner, Vector3 origin, Vector3 target, int attack)
        {
            var go = new GameObject("Pinha arremessada");
            go.transform.position = origin;
            var cone = go.AddComponent<EnemyPinecone>();
            cone._owner = owner;
            cone._origin = origin;
            cone._attack = attack;
            cone.Aim(target);
            Shape(go.transform, 1.25f);
            return cone;
        }

        /// <summary>A pine cone on a transform: the one in flight and the one in the Bugio's hand.</summary>
        public static GameObject Shape(Transform parent, float scale)
        {
            var piece = TravelGear.Piece("Pinha", parent, Vector3.zero, Quaternion.identity);
            piece.sharedMesh = _mesh != null ? _mesh : _mesh = Build();
            piece.transform.localScale = Vector3.one * scale;
            return piece.gameObject;
        }

        // A fat spindle with a ring of scales standing out: readable as a cone from the play camera.
        private static Mesh Build()
        {
            const int sides = 8;
            var rings = new[] { (-0.085f, 0.012f), (-0.06f, 0.05f), (-0.03f, 0.066f), (-0.028f, 0.05f), (0.005f, 0.06f), (0.007f, 0.044f), (0.04f, 0.048f), (0.042f, 0.03f), (0.075f, 0.028f), (0.095f, 0.004f) };
            var vertices = new Vector3[rings.Length * sides];
            var colors = new Color[vertices.Length];
            var triangles = new int[(rings.Length - 1) * sides * 6];
            Color dark = new Color(0.30f, 0.16f, 0.10f, 0.16f), light = new Color(0.56f, 0.33f, 0.19f, 0.16f);
            for (var r = 0; r < rings.Length; r++)
            for (var s = 0; s < sides; s++)
            {
                var a = (s + r % 2 * 0.5f) / sides * Mathf.PI * 2f;
                vertices[r * sides + s] = new Vector3(Mathf.Cos(a) * rings[r].Item2, Mathf.Sin(a) * rings[r].Item2, rings[r].Item1);
                colors[r * sides + s] = r % 2 == 0 ? light : dark;
            }

            var k = 0;
            for (var r = 0; r < rings.Length - 1; r++)
            for (var s = 0; s < sides; s++)
            {
                int a = r * sides + s, b = r * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                triangles[k++] = a; triangles[k++] = b; triangles[k++] = c;
                triangles[k++] = b; triangles[k++] = d; triangles[k++] = c;
            }

            var mesh = new Mesh { name = "Pinha", vertices = vertices, colors = colors, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Aim(Vector3 target)
        {
            var to = target - transform.position;
            var flat = new Vector3(to.x, 0f, to.z);
            var seconds = Mathf.Clamp(flat.magnitude / Pace, 0.4f, 1.3f);
            _velocity = flat / seconds + Vector3.up * (to.y / seconds + 0.5f * Gravity * seconds);
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            _age += dt;
            _velocity += Vector3.down * (Gravity * dt);
            var step = _velocity * dt;
            var count = Physics.SphereCastNonAlloc(transform.position, 0.11f, step.normalized, Hits, step.magnitude, Everything, QueryTriggerInteraction.Ignore);
            var best = -1;
            for (var i = 0; i < count; i++)
            {
                var other = Hits[i].collider;
                var brain = other.GetComponentInParent<EnemyBrain>();
                if (brain != null && !_returned) continue;
                var life = other.GetComponentInParent<Health>();
                if (life != null && (life.IsInvulnerable || life.IsDead)) continue;
                if (best < 0 || Hits[i].distance < Hits[best].distance) best = i;
            }

            if (best >= 0)
            {
                Land(Hits[best]);
                return;
            }

            transform.position += step;
            transform.Rotate(540f * dt, 210f * dt, 0f, Space.Self);
            if (_age > Life) Destroy(gameObject);
        }

        private void Land(RaycastHit hit)
        {
            var life = hit.collider.GetComponentInParent<Health>();
            if (life == null)
            {
                // It bounces once on the ground and lies there for a moment.
                if (hit.distance > 0f) transform.position = hit.point + hit.normal * 0.07f;
                enabled = false;
                Destroy(gameObject, 2.5f);
                return;
            }

            var attack = _attack;
            var shield = life.GetComponent<IDamageInterceptor>();
            if (shield != null && shield.TryIntercept(attack, _origin, out var through, out var perfect))
            {
                if (perfect && _owner != null)
                {
                    // Straight back to whoever threw it.
                    _returned = true;
                    _age = 0f;
                    Aim(_owner.transform.position + Vector3.up * 0.7f);
                    return;
                }

                attack = through;
            }

            if (attack > 0) life.TakeDamage(attack, Element.None, direction: new Vector3(_velocity.x, 0f, _velocity.z));
            Destroy(gameObject);
        }
    }
}
