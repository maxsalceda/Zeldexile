using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// The owner's rule for the water (29 December 2026): the same button and the same three paces as on foot. The keys alone
    /// swim slowly and cost next to nothing, a tap swims a little faster for twice as much, holding is the fastest and costs four
    /// times as much. Out of stamina nobody drowns: the hero stops, floats and swims again only when the bar is full.
    /// </summary>
    public static class SwimRules
    {
        /// <summary>Stamina a second of the slow swim; a wheel of 1000 lasts 83 s.</summary>
        public const float SlowCost = 12f;
        /// <summary>At the surface (m/s).</summary>
        public const float SlowSpeed = 1.4f, BriskSpeed = 2.4f, FastSpeed = 3.8f;
        /// <summary>Underwater (m/s). The slow one still goes to the bottom of the lake (39 m) and back on one breath.</summary>
        public const float SlowDive = 2.4f, BriskDive = 3.6f, FastDive = 5.8f;
        /// <summary>A worn-out diver does not swim: the air in his chest takes him up (m/s).</summary>
        public const float DriftUp = 2.4f;
        /// <summary>Stick tilt at which the slow swim is whole, as in the walk; up to it a tap changes nothing.</summary>
        public const float SlowTilt = 0.5f;

        /// <summary>The pace he really swims at: a light tilt is never more than slow, as on foot.</summary>
        public static Pace Stroke(Pace asked, float tilt) => asked == Pace.Trot && tilt <= SlowTilt ? Pace.Walk : asked;

        public static float Cost(Pace stroke) => SlowCost * (stroke == Pace.Run ? 4f : stroke == Pace.Trot ? 2f : 1f);

        public static float Speed(Pace stroke, float tilt, bool under)
        {
            float slow = under ? SlowDive : SlowSpeed, brisk = under ? BriskDive : BriskSpeed;
            tilt = Math.Max(0f, Math.Min(1f, tilt));
            switch (stroke)
            {
                case Pace.Run: return under ? FastDive : FastSpeed;
                case Pace.Trot: return slow + (brisk - slow) * Math.Max(0f, (tilt - SlowTilt) / (1f - SlowTilt));
                default: return slow * Math.Min(1f, tilt / SlowTilt);
            }
        }
    }
}
