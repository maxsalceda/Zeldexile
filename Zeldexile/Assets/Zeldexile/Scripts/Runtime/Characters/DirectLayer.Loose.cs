using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The arms, loose over whatever walks him, by code or by a clip (<see cref="LooseLimbs"/>). After the feet have found the
    /// ground and before the gear, which still clears its way past the arms it sees; undone before the next frame's pose.
    /// </summary>
    public sealed partial class DirectLayer
    {
        /// <summary>Null on a body without all the bones of an arm. <see cref="HeroPresenter"/> says how free it is.</summary>
        internal LooseLimbs Limbs { get; private set; }

        /// <summary>Once, with the body still at rest and the hands open.</summary>
        internal void HangArms()
        {
            if (Skeleton == null || Body == null || Driver == null || Body.Chest == null) return;
            Transform Bone(string name)
            {
                var i = Skeleton.IndexOf(name);
                return i < 0 ? null : Skeleton.Bones[i];
            }

            LooseLimbs.Limb Arm(string side)
            {
                var digits = new List<Transform>();
                for (var i = 0; i < Skeleton.Names.Count; i++)
                    if (Skeleton.Names[i].StartsWith(side + "Hand") && Skeleton.Names[i] != side + "Hand") digits.Add(Skeleton.Bones[i]);
                var arm = new LooseLimbs.Limb { Collar = Bone(side + "Shoulder"), Upper = Bone(side + "Arm"), Lower = Bone(side + "ForeArm"), Hand = Bone(side + "Hand"), Digits = digits.ToArray() };
                return arm.Upper == null || arm.Lower == null || arm.Hand == null ? null : arm;
            }

            LooseLimbs.Limb left = Arm("Left"), right = Arm("Right");
            Transform chest = Bone("Spine2"), neck = Bone("Neck"), hips = Bone("Hips");
            if (left == null || right == null || chest == null || neck == null || hips == null) return;
            // The same dice at every start, so that two captures can be compared.
            Limbs = new LooseLimbs(Body.transform, hips, chest, neck, left, right, Body.Bearing.Arms, Body.Bearing.WalkClip != null ? 7 : 3);
            Limbs.Wide *= Body.Body.Hips;
            Limbs.Deep *= Body.Body.Hips;
            Limbs.Fist *= Body.Body.Hand;
        }

        private void LoosenArms()
        {
            if (Limbs == null || !Limbs.Awake) return;
            Driver.KeepJoints();
            Limbs.Jogging = Jog != null ? Share(Jog.Clip, out _) : 0f;
            Limbs.Apply(UnityEngine.Time.deltaTime);
            Driver.FollowChest(Body.Chest);
        }
    }
}
