using UnityEngine;
using Zeldexile.Gameplay;

namespace Zeldexile.World
{
    /// <summary>Temporary vertical motion for loot released above a floor. The root
    /// is the contact point. The pickup keeps ownership of the child model.</summary>
    public sealed class GroundDrop : MonoBehaviour
    {
        internal const float Threshold = 0.5f;
        private const float Gravity = 19f, Sunk = 0.124f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private WeaponPickup _weapon;
        private MaterialPickup _material;
        private float _speed, _afloat;

        internal static GroundDrop Settle(Transform pickup)
        {
            if (pickup == null) return null;
            var p = pickup.position;
            // Most material spawns are authored fruit or firewood on the terrain.
            // Reject these from the baked grid before doing a scene query.
            var world = RegionWorld.At(p);
            if (world != null && world.Field != null)
            {
                var local = p - world.Origin;
                if (world.Field.Contains(local.x, local.z) &&
                    Mathf.Abs(local.y - world.Field.Height(local.x, local.z)) <= Threshold) return null;
            }

            if (pickup.TryGetComponent<GroundDrop>(out var current)) return current;
            pickup.TryGetComponent<WeaponPickup>(out var weapon);
            pickup.TryGetComponent<MaterialPickup>(out var material);
            if (weapon == null && material == null) return null;
            if (weapon != null && (weapon.Taken || !weapon.isActiveAndEnabled)) return null;
            if (material != null && (material.Taken || !material.isActiveAndEnabled)) return null;
            if (!Support(pickup, material != null, out var height, out _) || Mathf.Abs(p.y - height) <= Threshold) return null;

            var drop = pickup.gameObject.AddComponent<GroundDrop>();
            drop._weapon = weapon;
            drop._material = material;
            // The root stays within reach of a swimmer; the model of a small fruit rises until half of it is out.
            drop._afloat = material != null && FruitModels.TryFind(material.Material.Id, out var fruit) ? Mathf.Max(0f, Sunk - fruit.Middle) : 0f;
            return drop;
        }

        private static bool Support(Transform root, bool material, out float height, out bool wet)
        {
            var p = root.position;
            var origin = p + Vector3.up * 0.06f;
            var hits = Hits;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, Mathf.Infinity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            // NonAlloc does not guarantee which hits are retained when full.
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, Vector3.down, Mathf.Infinity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                count = hits.Length;
            }

            height = float.NegativeInfinity;
            wet = false;
            // Rays starting inside a trigger miss its top. This also covers a
            // weapon discarded from the inventory while the hero is swimming.
            var water = WaterVolume.At(p);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                var collider = hit.collider;
                if (collider is CharacterController || collider.transform.IsChildOf(root)) continue;
                if (collider.isTrigger)
                {
                    if (collider.TryGetComponent<WaterVolume>(out var pool) && pool.isActiveAndEnabled &&
                        (water == null || pool.SurfaceY > water.SurfaceY)) water = pool;
                    continue;
                }
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) continue;
                if (hit.normal.y > 0.01f) height = Mathf.Max(height, hit.point.y);
            }

            if (water != null)
            {
                // A swimmer's feet are 1.4 m down and the automatic radius is
                // 1.3 m. A partly submerged fruit remains visible and reachable.
                var level = water.SurfaceY - (material ? Sunk : 0.025f);
                if (level > p.y && Physics.Raycast(p, Vector3.up, out var roof, level - p.y,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    level = Mathf.Max(p.y, roof.point.y - 0.06f);
                wet = level > height;
                if (wet) height = level;
            }
            return !float.IsNegativeInfinity(height);
        }

        private void LateUpdate()
        {
            // The inventory transfer happens immediately, before the pickup
            // animation finishes. Never drag the item away from the hand.
            var active = _weapon != null ? _weapon.isActiveAndEnabled && !_weapon.Taken :
                _material != null && _material.isActiveAndEnabled && !_material.Taken;
            if (!active || !Support(transform, _material != null, out var height, out var wet))
            {
                StopMotion();
                return;
            }

            // Integrate gravity and clamp the whole displacement to the nearest
            // surface. Even thin planks cannot be skipped at low frame rates.
            var p = transform.position;
            var dt = Time.deltaTime;
            var rising = height > p.y;
            var speed = Mathf.Min(rising ? 1.8f : 32f, _speed + (rising ? 6f : Gravity) * dt);
            p.y = Mathf.MoveTowards(p.y, height, 0.5f * (_speed + speed) * dt);
            _speed = speed;
            transform.position = p;
            if (_afloat > 0f && transform.childCount != 0)
            {
                var art = transform.GetChild(0);
                var rest = art.localPosition;
                rest.y = Mathf.MoveTowards(rest.y, wet ? _afloat : 0f, 0.4f * dt);
                art.localPosition = rest;
                if (rest.y != (wet ? _afloat : 0f)) return;
            }
            if (p.y != height) return;
            if (!wet && _weapon != null && _weapon.Weapon != null && transform.childCount != 0)
                DroppedGear.Land(transform.GetChild(0), _weapon.Weapon.Class);
            StopMotion();
        }

        private void StopMotion()
        {
            enabled = false;
            Destroy(this);
        }
    }
}
