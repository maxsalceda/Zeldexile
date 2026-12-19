using UnityEngine;
using Zeldexile.Characters;
using Pose = Zeldexile.Characters.CharacterAnimator.Pose;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// The body bench's leg lock ("-zxcorpo"). After the animator and before the skin driver, the thighs, knees,
    /// ankles and toes take the bench pose exactly, and the pelvis sits on the planted contacts on the real floor.
    /// With the hero seated like the game seats him, the animator's own legs land within a few degrees of the pose;
    /// the lock pins the angles the pose names (the foot adaptation and its smoothing otherwise add their own), and
    /// keeps what the animator gave so the bench can report the difference.
    /// </summary>
    [DefaultExecutionOrder(990)]
    public sealed class BodyBenchLegs : MonoBehaviour
    {
        public CharacterRig Rig;
        /// <summary>World height of the floor the planted soles stand on.</summary>
        public float FloorY;
        /// <summary>The pose whose legs are held; null leaves the animator's legs.</summary>
        public Pose? Held { get; set; }

        /// <summary>The animator's own knee bends (degrees) and pelvis height above the floor, read before the hold.</summary>
        public float AnimatorKneeL { get; private set; }
        public float AnimatorKneeR { get; private set; }
        public float AnimatorHipsY { get; private set; }

        private void LateUpdate()
        {
            if (Rig == null || Rig.Hips == null || Rig.LegL == null || Rig.LegR == null || Rig.KneeL == null ||
                Rig.KneeR == null || Rig.AnkleL == null || Rig.AnkleR == null) return;
            AnimatorKneeL = Vector3.Angle(Rig.KneeL.position - Rig.LegL.position, Rig.AnkleL.position - Rig.KneeL.position);
            AnimatorKneeR = Vector3.Angle(Rig.KneeR.position - Rig.LegR.position, Rig.AnkleR.position - Rig.KneeR.position);
            AnimatorHipsY = Rig.Hips.position.y - FloorY;
            if (!Held.HasValue) return;

            var p = Held.Value;
            var hips = Rig.Hips.localRotation;
            Place(hips, Rig.LegL, Rig.KneeL, Rig.AnkleL, Rig.ToesL, p.LegL, p.KneeL, p.AnkleL, p.ToesL, p.FootFreeL);
            Place(hips, Rig.LegR, Rig.KneeR, Rig.AnkleR, Rig.ToesR, p.LegR, p.KneeR, p.AnkleR, p.ToesR, p.FootFreeR);

            // The animator's ground rule on flat ground: the lowest planted heel, toe or knee touches the floor.
            var low = float.MaxValue;
            foreach (var (bone, local) in Rig.Contacts)
            {
                var left = bone == Rig.KneeL || bone == Rig.AnkleL || bone == Rig.ToesL;
                var right = bone == Rig.KneeR || bone == Rig.AnkleR || bone == Rig.ToesR;
                if (left ? p.FootFreeL >= 0.5f : !right || p.FootFreeR >= 0.5f) continue;
                low = Mathf.Min(low, bone.TransformPoint(local).y);
            }

            if (low < float.MaxValue) Rig.Hips.position += Vector3.up * (FloorY - low);
        }

        private static void Place(Quaternion hips, Transform leg, Transform knee, Transform ankle, Transform toes,
            Quaternion thigh, Quaternion shin, Quaternion foot, Quaternion toe, float free)
        {
            thigh = CharacterAnimator.N(thigh);
            shin = CharacterAnimator.N(shin);
            foot = CharacterAnimator.N(foot);
            leg.localRotation = thigh;
            knee.localRotation = shin;
            // Same as the animator's planted foot: undo hips, thigh and shin so the sole stays level, then add the
            // ankle; a free foot rides the shin.
            ankle.localRotation = Quaternion.Slerp(Quaternion.Inverse(hips * thigh * shin) * foot, foot, Mathf.Clamp01(free));
            if (toes != null) toes.localRotation = CharacterAnimator.N(toe);
        }
    }
}
