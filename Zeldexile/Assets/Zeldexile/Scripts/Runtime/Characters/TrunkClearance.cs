using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// An arm that comes across to the other hip lies round the belly, not in it: the elbow swings forward about the line from
    /// the shoulder to the hand, which stays where it is.
    /// </summary>
    internal static class TrunkClearance
    {
        /// <summary>The shirt round the spine, in the space of the lower back, on Kaya: half its width at the belt and at the ribs,
        /// from the middle to the front, and where that middle is. Anahi's is a finger narrower.</summary>
        private const float Belt = 0.15f, Ribs = 0.137f, Deep = 0.125f, Middle = 0.015f;
        /// <summary>Half a forearm, less what the cloth gives.</summary>
        private const float Sleeve = 0.028f;
        private const float Limit = 50f, Step = 5f;

        /// <summary>Degrees the elbow has to swing now.</summary>
        internal static float Turn(CharacterRig rig, bool left)
        {
            Transform arm = left ? rig.ArmL : rig.ArmR, elbow = left ? rig.ElbowL : rig.ElbowR, wrist = left ? rig.WristL : rig.WristR;
            Vector3 a = rig.Torso.InverseTransformPoint(arm.position), b = rig.Torso.InverseTransformPoint(elbow.position), c = rig.Torso.InverseTransformPoint(wrist.position);
            var sleeve = Sleeve * rig.Body.Arm;
            var last = Gap(a, b, c, sleeve);
            if (last >= 0f) return 0f;
            var (axis, side) = Hinge(a, b, c, Vector3.forward);
            var (best, turn) = (last, 0f);
            for (var next = Step; next <= Limit; next += Step)
            {
                var gap = Gap(a, a + Quaternion.AngleAxis(next * side, axis) * (b - a), c, sleeve);
                if (gap >= 0f) return next - Step * gap / (gap - last);
                if (gap > best) (best, turn) = (gap, next);
                last = gap;
            }

            return turn;
        }

        /// <summary>Which way the elbow bends once it has swung so far.</summary>
        internal static Vector3 Pole(CharacterRig rig, bool left, float turn)
        {
            Transform arm = left ? rig.ArmL : rig.ArmR, elbow = left ? rig.ElbowL : rig.ElbowR, wrist = left ? rig.WristL : rig.WristR;
            var (axis, side) = Hinge(arm.position, elbow.position, wrist.position, rig.Torso.forward);
            return Quaternion.AngleAxis(turn * side, axis) * (elbow.position - (arm.position + wrist.position) * 0.5f);
        }

        private static (Vector3 axis, float side) Hinge(Vector3 a, Vector3 b, Vector3 c, Vector3 front)
        {
            var axis = (c - a).normalized;
            return (axis, Vector3.Dot(Vector3.Cross(axis, b - a), front) < 0f ? -1f : 1f);
        }

        /// <summary>From the shirt to the sleeve, where they are closest; less than nothing inside it.</summary>
        private static float Gap(Vector3 a, Vector3 b, Vector3 c, float sleeve)
        {
            var least = float.MaxValue;
            for (var i = 0; i <= 10; i++)
            {
                // The lower part of the upper arm, and the whole forearm.
                var p = i < 3 ? Vector3.Lerp(a, b, 0.7f + 0.1f * i) : Vector3.Lerp(b, c, (i - 3) / 7f);
                var wide = Mathf.Lerp(Belt, Ribs, (p.y + 0.05f) / 0.05f) + sleeve;
                var deep = Deep + sleeve;
                var (x, z) = (p.x, p.z - Middle);
                var ratio = Mathf.Sqrt(x * x / (wide * wide) + z * z / (deep * deep));
                least = Mathf.Min(least, (ratio - 1f) * Mathf.Min(wide, deep));
            }

            return least;
        }
    }
}
