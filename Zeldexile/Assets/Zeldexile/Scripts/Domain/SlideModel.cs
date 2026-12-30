using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// Wood that sheds whoever steps on it: the ancient tree (owner's rule, 29 December 2026). Nobody climbs it and nobody
    /// stands on it; from wherever he lands the hero slides back to the soil.
    /// </summary>
    public static class SlideModel
    {
        /// <summary>Up to this height over the soil (m) the tip of a root is still floor: ankle high, or it would trip who walks by.</summary>
        public const float Foothold = 0.2f;
        /// <summary>What is left of gravity after the bark rubs the soles (m/s²).</summary>
        public const float Pull = 15f;
        /// <summary>Push away from the trunk (m/s²): it empties the crests and the forks, where the slope alone leads nowhere.</summary>
        public const float Outward = 7f;
        /// <summary>Contact lost for longer than this (s) is a fall, not a bump of the bark.</summary>
        public const float Grip = 0.14f;
        /// <summary>Without getting lower or farther from the trunk for this long (s) he is thrown clear with a hop.</summary>
        public const float Patience = 0.5f;
        /// <summary>The hop out of a fork: speed away from the trunk and up (m/s).</summary>
        public const float HopOut = 3.4f, HopUp = 4.2f;

        /// <summary>Metres of a fall that do not count when it began as a slide: from the shoulder of a root he lands unhurt, from the crown he does not.</summary>
        public const float Eased = 10f;

        /// <summary>Degrees off the way out for each hop from the same place: straight, then to one side and the other, ever wider.</summary>
        public static float Turn(int hop) => hop <= 0 ? 0f : ((hop & 1) == 1 ? 1f : -1f) * Math.Min(110f, 35f * ((hop + 1) / 2));

        private const float Slow = 2.4f, Fast = 7f;

        /// <summary>Fastest slide (m/s) on bark this steep: 0 lying flat, 1 upright. Slow enough to land unhurt.</summary>
        public static float TopSpeed(float steepness) => Slow + (Fast - Slow) * Clamp(steepness);

        /// <summary>Share of the steps up the wood that is refused at this height over the soil: a walker stops at the ankle.</summary>
        public static float Refusal(float lift) => Clamp((lift - 0.05f) / (Foothold * 0.7f - 0.05f));

        /// <summary>Standing at this height over the soil, on the wood, he slides.</summary>
        public static bool Sheds(float lift) => lift > Foothold;

        private static float Clamp(float x) => Math.Max(0f, Math.Min(1f, x));
    }
}
