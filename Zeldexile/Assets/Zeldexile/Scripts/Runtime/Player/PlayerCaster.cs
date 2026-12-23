using System;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World;

namespace Zeldexile.Player
{
    /// <summary>Casts the selected rune toward the point under the screen center. All four runes are always there.</summary>
    public sealed class PlayerCaster : MonoBehaviour
    {
        public PlayerInputReader Input;
        public PlayerCharacter Character;
        public PlayerMotor Motor;
        public Camera ViewCamera;
        public PlayerTargeting Targeting;

        private float[] _readyAt = new float[0];

        /// <summary>Raised every time a rune is cast (drives the cast animation).</summary>
        public event Action Casted;
        /// <summary>Raised with the rune that was asked for without the mana to pay it.</summary>
        public event Action<int> LackedMana;
        /// <summary>The bracelet of Maren is still in the bundle by the fire (Story): the runes do not answer.</summary>
        internal bool Sealed;

        public int Selected { get; private set; }

        public RuneDefinition SelectedRune => Character.Runes[Mathf.Clamp(Selected, 0, Character.Runes.Count - 1)];

        public float CooldownRemaining(int slot) =>
            slot < _readyAt.Length ? Mathf.Max(0f, _readyAt[slot] - Time.time) : 0f;

        public SkillStats StatsFor(int slot)
        {
            var stats = SkillBuilder.Build(Character.Runes[slot], Character.Stats);
            stats.Cooldown *= Character.Stats.CostFactor(StatId.RuneCooldownReduction);
            if (Character.CounterActive) stats.Cooldown *= 0.3f;
            return stats;
        }

        private void Update()
        {
            var runes = Character.Runes;
            if (_readyAt.Length != runes.Count) _readyAt = new float[runes.Count];
            if (runes.Count == 0) return;
            if (Character.Health != null && Character.Health.IsDead) return;

            if (Input.LifeFlaskPressed) Character.DrinkLife();
            if (Input.ManaFlaskPressed) Character.DrinkMana();
            Selected = (Mathf.Clamp(Selected, 0, runes.Count - 1) + Input.RuneCycle + runes.Count) % runes.Count;

            // A skill key casts its own rune; on a controller the trigger casts the selected one.
            var slot = Input.RuneCastPressed >= 0 && Input.RuneCastPressed < runes.Count ? Input.RuneCastPressed
                : Input.RunePressed ? Selected : -1;
            // No casting while hanging on a wall or with the shield up.
            if (slot < 0 || Motor.Current == PlayerMotor.State.Climbing || Motor.ShieldUp) return;
            Selected = slot;
            if (Sealed)
            {
                Character.Announce("O bracelete das runas ainda está no embrulho de Bastião");
                return;
            }
            if (Time.time < _readyAt[slot]) return;

            var stats = StatsFor(slot);
            if (!Character.Mana.Spend(stats.ManaCost))
            {
                LackedMana?.Invoke(slot);
                return;
            }
            _readyAt[slot] = Time.time + stats.Cooldown;
            Cast(stats);
            Casted?.Invoke();
        }

        private void Cast(SkillStats stats)
        {
            var origin = transform.position + Vector3.up * 1.3f;
            var aimPoint = AimPoint(stats.Range);
            var direction = (aimPoint - origin).normalized;

            var flat = new Vector3(direction.x, 0f, direction.z);
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
            origin += flat.normalized * 0.6f;

            if (stats.Shape == SkillShape.Cone)
            {
                ImpactResolver.ResolveCone(new ElementalImpact
                {
                    Element = stats.Element, Position = origin, Radius = stats.Radius, Damage = stats.Damage,
                    Force = stats.Force, Direction = flat.normalized, Owner = gameObject,
                    SneakMultiplier = stats.SneakMultiplier
                }, stats.Range, 35f + stats.Radius * 3f);
                return;
            }

            var count = stats.Projectiles;
            var spread = stats.SpreadDegrees;
            for (var i = 0; i < count; i++)
            {
                var offset = count == 1 ? 0f : Mathf.Lerp(-spread, spread, i / (float)(count - 1));
                var dir = Quaternion.AngleAxis(offset, Vector3.up) * direction;
                Projectile.Launch(stats, origin, dir, gameObject);
            }
        }

        /// <summary>The locked creature, or what the middle of the view touches. A bow already on the target goes by the view (<paramref name="sighted"/>).</summary>
        public Vector3 AimPoint(float range, bool sighted = false)
        {
            if (!sighted && Targeting != null && Targeting.Faced)
                return PlayerTargeting.Chest(Targeting.Target);

            var ray = ViewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            // What stands between the lens and the hero (a trunk the view looks past) is not in front of him.
            ray.origin += ray.direction * Mathf.Max(0f, Vector3.Dot(transform.position + Vector3.up * 1.4f - ray.origin, ray.direction));
            // The player is on the Ignore Raycast layer, so the aim ray never stops on the character.
            if (Physics.Raycast(ray, out var hit, range + 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                return hit.point;
            return ray.origin + ray.direction * range;
        }
    }
}
