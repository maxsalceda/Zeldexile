using System;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>
    /// Life in quarter-heart points, plus the elemental statuses: burning (damage over time), frozen
    /// (cannot act, next hit ×3) and shocked (drops the guard). Temporary (yellow) points are lost first.
    /// Defense reduces every hit to at least one point, for creatures and the player alike.
    /// </summary>
    public sealed class Health : MonoBehaviour
    {
        [SerializeField] private float max = 12f;

        public float Max => max;
        public float Current { get; private set; }
        public float Temporary { get; private set; }
        /// <summary>Energy shield: takes the hit after the temporary points and before life. Creatures have none.</summary>
        public EnergyShieldModel Ward { get; } = new EnergyShieldModel();
        public bool IsDead { get; private set; }
        public bool IsFrozen => Time.time < _frozenUntil;
        public bool IsBurning => Time.time < _burningUntil;
        public bool IsShocked => Time.time < _shockedUntil;
        public bool IsInvulnerable => Untouchable || Time.time < _invulnerableUntil;
        /// <summary>Hidden by the developer free camera: nothing harms it and creatures do not see it.</summary>
        public bool Untouchable { get; set; }

        /// <summary>Armor points subtracted from every hit that is not fixed damage.</summary>
        public int Defense { get; set; }
        /// <summary>Fireproof armor or elixir: never catches fire.</summary>
        public bool Fireproof { get; set; }
        /// <summary>How far its steps are heard: 1 as anybody, less with quiet clothes.</summary>
        public float Loudness { get; set; } = 1f;
        /// <summary>Unfreezable set bonus.</summary>
        public bool Unfreezable { get; set; }

        public event Action<Health, float, Element> Damaged;
        /// <summary>Travel of the last accepted hit in world space. Zero for ambient damage.</summary>
        public Vector3 LastHitDirection { get; private set; }
        public event Action<Health> Died;

        private float _frozenUntil;
        private float _burningUntil;
        private float _shockedUntil;
        private float _invulnerableUntil;
        private float _burnTick;

        /// <summary>Ignore all damage for a moment (dodge frames).</summary>
        public void MakeInvulnerable(float seconds) => _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);

        private void Awake() => Current = max;

        public void SetMax(float value, bool refill)
        {
            var ratio = max > 0f ? Current / max : 1f;
            max = Mathf.Max(1f, value);
            Current = refill ? max : Mathf.Min(max, Mathf.Round(max * ratio));
        }

        public void Heal(float points)
        {
            if (IsDead || points <= 0f) return;
            Current = Mathf.Min(max, Current + points);
        }

        public void HealFully() => Current = max;

        public void AddTemporary(float points)
        {
            if (points <= 0f) return;
            Temporary = Mathf.Min(LifeModel.MaxTemporaryHearts * LifeModel.PointsPerHeart, Temporary + points);
        }

        public void Revive()
        {
            IsDead = false;
            Current = max;
            Temporary = 0f;
            Ward.Refill();
            _frozenUntil = _burningUntil = _shockedUntil = 0f;
        }

        /// <summary>Life as it was in a saved journey, never empty.</summary>
        internal void Restore(float current, float temporary)
        {
            Revive();
            Current = Mathf.Clamp(current, 1f, max);
            AddTemporary(temporary);
        }

        /// <summary>Already defeated when the journey was saved: nobody hears about it again.</summary>
        internal void StayDead()
        {
            IsDead = true;
            Current = Temporary = 0f;
        }

        /// <summary>
        /// Applies a hit. Defense is subtracted unless <paramref name="fixedDamage"/> (fire, falls, cold,
        /// lasers). Elements add their status: ice freezes, fire burns, lightning shocks.
        /// </summary>
        public void TakeDamage(float amount, Element element, bool fixedDamage = false, Vector3 direction = default)
        {
            if (IsDead || amount <= 0f || IsInvulnerable) return;
            if (!fixedDamage && Defense > 0) amount = DamageRules.Taken(Mathf.RoundToInt(amount), Defense);
            amount = Mathf.Max(DamageRules.MinimumDamage, Mathf.Round(amount));

            var fromTemporary = Mathf.Min(Temporary, amount);
            Temporary -= fromTemporary;
            Current = Mathf.Max(0f, Current - Ward.Absorb(amount - fromTemporary));
            LastHitDirection = direction.normalized;
            Damaged?.Invoke(this, amount, element);

            if (element == Element.Ice && !Unfreezable) _frozenUntil = Time.time + 1.2f;
            if (element == Element.Lightning) _shockedUntil = Time.time + 2f;
            if (element == Element.Fire && !Fireproof) _burningUntil = Mathf.Max(_burningUntil, Time.time + 3f);
            if (element == Element.Fire) _frozenUntil = 0f;

            if (Current <= 0f && Temporary <= 0f)
            {
                IsDead = true;
                Died?.Invoke(this);
            }
        }

        /// <summary>
        /// Life drunk by a creature that clings: no armor, no flinch and no status, only the loss (temporary points
        /// first, then the energy shield, then life). Returns what was taken.
        /// </summary>
        public float Drain(float amount)
        {
            if (IsDead || amount <= 0f || IsInvulnerable) return 0f;
            var before = Temporary + Ward.Current + Current;
            var fromTemporary = Mathf.Min(Temporary, amount);
            Temporary -= fromTemporary;
            Current = Mathf.Max(0f, Current - Ward.Absorb(amount - fromTemporary));
            if (Current <= 0f && Temporary <= 0f)
            {
                IsDead = true;
                Died?.Invoke(this);
            }

            return before - (Temporary + Ward.Current + Current);
        }

        /// <summary>Ends it at once, whatever it wears, drinks, guards or dodges. Only the free camera is out of reach.</summary>
        public bool Slay(Vector3 direction)
        {
            if (IsDead || Untouchable) return false;
            Current = Temporary = 0f;
            LastHitDirection = direction.normalized;
            IsDead = true;
            Died?.Invoke(this);
            return true;
        }

        private void Update()
        {
            if (IsDead || Untouchable) return;
            Ward.Tick(Time.deltaTime);
            if (!IsBurning) return;
            // Burning: one quarter heart every half second, ignoring armor.
            _burnTick += Time.deltaTime;
            if (_burnTick < 0.5f) return;
            _burnTick = 0f;
            var fromTemporary = Mathf.Min(Temporary, 1f);
            Temporary -= fromTemporary;
            Current = Mathf.Max(0f, Current - Ward.Absorb(1f - fromTemporary));
            if (Current <= 0f && Temporary <= 0f)
            {
                IsDead = true;
                Died?.Invoke(this);
            }
        }
    }
}
