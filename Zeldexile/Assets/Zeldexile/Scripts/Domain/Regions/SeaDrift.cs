using System;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The current that ends the sea: out past the breakers the water starts to run back to land, a little at first, and no
    /// stroke, wave or wing beats it before the limit of the region.
    /// </summary>
    public static class SeaDrift
    {
        /// <summary>Metres from the sand where it begins to be felt and where it is whole.</summary>
        public const float From = 82f, Whole = 122f;
        /// <summary>The same by how far the limit of the region is: some beaches have little sea in front of them.</summary>
        public const float EdgeFrom = 42f, EdgeWhole = 13f;
        /// <summary>How fast it carries whoever floats still (m/s).</summary>
        public const float Speed = 2.1f;

        /// <summary>0 where the sea is free, 1 where the current is whole.</summary>
        /// <param name="offshore">Metres of water between here and the nearest shore.</param>
        /// <param name="edge">Metres to the limit of the region.</param>
        public static float Strength(float offshore, float edge)
        {
            if (offshore <= 0f) return 0f;
            var far = RegionMath.SmoothStep(From, Whole, offshore);
            // Never among the breakers, however near the limit is.
            var near = RegionMath.SmoothStep(EdgeFrom, EdgeWhole, edge) * RegionMath.SmoothStep(14f, 34f, offshore);
            return Math.Max(far, near);
        }

        /// <summary>
        /// Speed (m/s) towards land, given how fast one makes for the open sea: whole, it takes all of that away and more, so
        /// that even a wave runs on the spot and drifts back.
        /// </summary>
        public static float Push(float strength, float seaward) => strength * (Speed + 1.08f * Math.Max(0f, seaward));
    }
}
