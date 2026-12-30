using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// The power of the whole Traje do Jacarandá on Anahí: while the run button is held she runs as a wave, over water too,
    /// and the wave breaks on everything around her when the button is let go. It is paid with mana, not with stamina.
    /// </summary>
    public static class WaveRun
    {
        public const float Radius = 3f, Force = 7f;
        /// <summary>The whole outfit makes one breath last this many times longer underwater.</summary>
        public const float BreathFactor = 10f;
        /// <summary>Mana to raise a wave, and mana a second to keep it.</summary>
        public const float ManaToRise = 6f, ManaPerSecond = 4f;
        /// <summary>Faster than her plain sprint.</summary>
        public const float SpeedFactor = 1.2f;
        /// <summary>A tap of the button raises no wave worth breaking.</summary>
        public const float ShortestToBreak = 0.35f;
        private const float Weakest = 10f, Strongest = 20f, SecondsToSwell = 2f;

        /// <summary>The longer she ran, the more water she brought.</summary>
        public static float Damage(float seconds) => Weakest + (Strongest - Weakest) * Math.Max(0f, Math.Min(1f, seconds / SecondsToSwell));

        public static bool Breaks(float seconds) => seconds >= ShortestToBreak;
    }
}
