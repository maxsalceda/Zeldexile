using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// Mana pays for the runes. It comes back by itself, slowly, and at once from the mana flask.
    /// </summary>
    public sealed class ManaModel
    {
        public const float BaseMax = 40f;
        /// <summary>Points back per second with no gear.</summary>
        public const float BaseRegen = 2f;

        public float Max { get; private set; } = BaseMax;
        public float Current { get; private set; } = BaseMax;
        public float RegenPerSecond { get; set; } = BaseRegen;
        public float Normalized => Max > 0f ? Current / Max : 0f;
        public bool IsFull => Current >= Max;

        public void SetMax(float value, bool refill)
        {
            Max = Math.Max(1f, value);
            Current = refill ? Max : Math.Min(Current, Max);
        }

        public bool CanSpend(float cost) => Current >= cost;

        /// <summary>Pays the whole cost or nothing.</summary>
        public bool Spend(float cost)
        {
            if (cost <= 0f) return true;
            if (Current < cost) return false;
            Current -= cost;
            return true;
        }

        public void Restore(float amount)
        {
            if (amount > 0f) Current = Math.Min(Max, Current + amount);
        }

        public void Tick(float dt) => Restore(RegenPerSecond * dt);

        public void Refill() => Current = Max;
    }

    /// <summary>
    /// A layer over life that takes the hit first. It never needs healing: after a few seconds without
    /// being hit it comes back whole. Any hit, absorbed or not, restarts the wait.
    /// </summary>
    public sealed class EnergyShieldModel
    {
        public const float RechargeDelay = 4f;
        /// <summary>Seconds from empty to full once the recharge starts.</summary>
        public const float RechargeSeconds = 2.5f;

        public float Max { get; private set; }
        public float Current { get; private set; }
        public bool Recharging => Max > 0f && Current < Max && _sinceHit >= RechargeDelay;

        private float _sinceHit = RechargeDelay;

        public void SetMax(float value, bool refill)
        {
            Max = Math.Max(0f, value);
            Current = refill ? Max : Math.Min(Current, Max);
        }

        /// <summary>Takes what it can of a hit and returns what passes through to life.</summary>
        public float Absorb(float amount)
        {
            if (amount <= 0f) return 0f;
            _sinceHit = 0f;
            var taken = Math.Min(Current, amount);
            Current -= taken;
            return amount - taken;
        }

        public void Tick(float dt)
        {
            _sinceHit += dt;
            if (Recharging) Current = Math.Min(Max, Current + Max / RechargeSeconds * dt);
        }

        public void Refill()
        {
            Current = Max;
            _sinceHit = RechargeDelay;
        }
    }

    /// <summary>
    /// A flask with a few charges. A sip gives back a share of the pool over a short time. Charges come
    /// back from defeated creatures and whole at a statue or a cooking fire, never from a shop.
    /// </summary>
    public sealed class FlaskModel
    {
        public const int MaxCharges = 3;
        /// <summary>Charge returned by one defeated creature.</summary>
        public const float KillCharge = 0.5f;

        /// <summary>Share of the pool one sip gives back.</summary>
        public readonly float RestoreFraction;
        public readonly float Duration;

        /// <summary>Charges including the part of the next one already earned.</summary>
        public float Stored { get; private set; } = MaxCharges;
        public int Charges => (int)Math.Floor(Stored + 0.0001f);
        public bool Active => _remaining > 0f;
        /// <summary>1 right after a sip, 0 when its effect ends.</summary>
        public float ActiveNormalized => Duration > 0f ? Math.Max(0f, _remaining) / Duration : 0f;

        private float _remaining;

        public FlaskModel(float restoreFraction, float duration)
        {
            RestoreFraction = restoreFraction;
            Duration = Math.Max(0.01f, duration);
        }

        public bool CanUse => Charges >= 1 && !Active;

        public bool Use()
        {
            if (!CanUse) return false;
            Stored -= 1f;
            _remaining = Duration;
            return true;
        }

        /// <summary>Advances the sip and returns the share of the pool to give back now.</summary>
        public float Tick(float dt)
        {
            if (_remaining <= 0f || dt <= 0f) return 0f;
            var step = Math.Min(dt, _remaining);
            _remaining -= step;
            return RestoreFraction * step / Duration;
        }

        public void Gain(float charges)
        {
            if (charges > 0f) Stored = Math.Min(MaxCharges, Stored + charges);
        }

        public void Refill() => Stored = MaxCharges;

        /// <summary>A saved flask, with what was left in it.</summary>
        public void Set(float stored)
        {
            Stored = Math.Max(0f, Math.Min(MaxCharges, stored));
            _remaining = 0f;
        }
    }
}
