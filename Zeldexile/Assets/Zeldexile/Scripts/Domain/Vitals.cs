using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// Mana pays for the power of an outfit (<see cref="WaveRun"/>). It comes back by itself, slowly, and at once from the mana flask.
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
}
