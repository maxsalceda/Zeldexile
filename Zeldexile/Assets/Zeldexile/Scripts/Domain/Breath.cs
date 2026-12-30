using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// Air of a diver. It runs out underwater at a steady rate and comes back in a few gulps at the surface.
    /// With none left the diver chokes: a hit at once and another at every interval until he breathes again.
    /// </summary>
    public sealed class BreathModel
    {
        /// <summary>Seconds a full breath lasts underwater.</summary>
        public const float Seconds = 40f;
        /// <summary>Seconds at the surface from empty to full.</summary>
        public const float RefillSeconds = 3f;
        public const float ChokeInterval = 1.5f;
        /// <summary>One heart a hit.</summary>
        public const float ChokeDamage = 4f;
        /// <summary>Below this share of air the diver is warned.</summary>
        public const float LowShare = 0.25f;

        private float _choke;

        /// <summary>1 = full, 0 = none.</summary>
        public float Air { get; private set; } = 1f;
        public bool IsFull => Air >= 1f;
        public bool Low => Air < LowShare;
        public bool Choking => Air <= 0f;

        /// <summary>Advances the breath; returns how many choking hits fall in this step.</summary>
        /// <param name="lasting">How many times longer the same lungs last: what she wears may stretch it.</param>
        public int Tick(float dt, bool submerged, float lasting = 1f)
        {
            if (dt <= 0f) return 0;
            if (!submerged)
            {
                Air = Math.Min(1f, Air + dt / RefillSeconds);
                _choke = 0f;
                return 0;
            }

            var seconds = Seconds * Math.Max(1f, lasting);
            var left = Air * seconds;
            Air = Math.Max(0f, Air - dt / seconds);
            if (Air > 0f) return 0;
            var before = _choke;
            _choke += dt - Math.Min(dt, left);
            // The first hit lands the moment the air ends.
            var hits = (int)Math.Floor(_choke / ChokeInterval) - (int)Math.Floor(before / ChokeInterval);
            return before <= 0f && _choke > 0f ? hits + 1 : hits;
        }

        public void Refill()
        {
            Air = 1f;
            _choke = 0f;
        }
    }
}
