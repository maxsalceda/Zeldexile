using System;

namespace Zeldexile.Domain
{
    /// <summary>
    /// When a hero with steps of their own sets off, stops and turns with them, and which one it is. Angles in degrees, positive to
    /// the right; shares of a stride count from the first frame of the walk.
    /// </summary>
    public static class StepModel
    {
        /// <summary>Walking, up to here the hero goes round in an arc; past it they turn on the balls of both feet.</summary>
        public const float TurnsBack = 125f;
        /// <summary>How fast a walk bends its way (degrees/s): a quarter turn takes one step.</summary>
        public const float Bends = 240f;
        /// <summary>What a step may still turn beyond its own angle (degrees/s), and how far off it is another step.</summary>
        public const float Corrects = 120f, Another = 70f;
        /// <summary>Slower than this (m/s) there is no stride to end: the feet just step to their places.</summary>
        public const float Strides = 0.7f;
        /// <summary>The steps are one pace: this much slower or quicker they still fit.</summary>
        public const float Slowest = 0.8f, Quickest = 1.25f;
        /// <summary>The share of the stride at which each foot lands.</summary>
        public const float LeftLands = 0.29f, RightLands = 0.81f;

        /// <summary>The index of the angle nearest to <paramref name="turn"/>.</summary>
        public static int Nearest(float[] angles, float turn)
        {
            var best = 0;
            for (var i = 1; i < angles.Length; i++)
                if (Math.Abs(Between(angles[i], turn)) < Math.Abs(Between(angles[best], turn))) best = i;
            return best;
        }

        /// <summary>The short way from one bearing to another.</summary>
        public static float Between(float from, float to)
        {
            var way = (to - from) % 360f;
            return way > 180f ? way - 360f : way < -180f ? way + 360f : way;
        }

        /// <summary>The foot in the air lands next: with that one the hero stops, or plants it and turns.</summary>
        public static bool LeftIsNext(float stride)
        {
            stride -= (float)Math.Floor(stride);
            return stride < LeftLands || stride >= RightLands;
        }

        /// <summary>The walk's pace as a share of the steps' own, or 0 when they do not fit it.</summary>
        public static float Rate(float asked, float pace)
        {
            var rate = pace > 0f ? asked / pace : 0f;
            return rate >= Slowest && rate <= Quickest ? rate : 0f;
        }
    }
}
