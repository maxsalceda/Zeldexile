using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// The arms of somebody who walks. Everybody walks with the same clip: what tells two people apart from behind is how the arms
    /// hang, so each has a way of their own, drawn once from the name, and no two swings are alike (<see cref="LooseLimbs"/>).
    /// </summary>
    public sealed partial class VillagerActor
    {
        private LooseLimbs _looseArms;
        private float _lastPace = float.NegativeInfinity;

        private void HangArms()
        {
            Transform Bone(HumanBodyBones bone) => _animator.GetBoneTransform(bone);
            LooseLimbs.Limb Limb(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand) => new LooseLimbs.Limb { Collar = Bone(upper).parent, Upper = Bone(upper), Lower = Bone(lower), Hand = Bone(hand) };
            var chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            var seed = Definition.Id.GetHashCode();
            var dice = new System.Random(seed);
            float Between(float low, float high) => Mathf.Lerp(low, high, (float)dice.NextDouble());
            var child = _scale < 0.8f;
            // Children throw their arms about; age keeps them near.
            var reach = child ? 1.25f : Elder ? 0.7f : Between(0.82f, 1.16f);
            var odd = Between(-0.09f, 0.09f);
            // The walk they share throws the arms 65 to 75 degrees, a march: an easy walk is nearer 45.
            var manner = new LimbManner
            {
                SwingL = reach * (1f + odd), SwingR = reach * (1f - odd), SwingWalk = _joints != null ? 0.64f : 0.85f, Open = Between(-0.5f, 2.5f), Fold = Between(-1.5f, 5f),
                Loose = child ? 1.2f : Between(0.8f, 1.15f), Hand = Between(0.7f, 1.2f), Vary = Elder ? 0.6f : 0.9f,
            };
            _looseArms = new LooseLimbs(transform, _hips, chest, _neck, Limb(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                Limb(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand), manner, seed);
            _looseArms.Wide = 0.25f * _scale;
            _looseArms.Deep = 0.21f * _scale;
            _looseArms.Fist *= _scale;
        }

        /// <summary>After the life of the body and before the hands that hold something, which take their arm whole.</summary>
        private void SwingArms(float dt)
        {
            if (_speed > 0.2f) _lastPace = Time.time;
            var free = !_snap && _shown && _seated <= 0.01f && _abed <= 0f && Time.time - _lastPace < 1.6f;
            _looseArms.Weight = free ? 1f : 0f;
            if (!_looseArms.Awake) return;
            _looseArms.Moving = Mathf.Clamp01(_speed / 0.8f);
            _looseArms.Pace = 1.5f * Mathf.Clamp01(_weights[(int)Motion.Run]);
            _looseArms.Left.Free = _left != null ? 1f - Mathf.Clamp01(_left.Weight) : 1f;
            _looseArms.Right.Free = _right != null ? 1f - Mathf.Clamp01(_right.Weight) : 1f;
            _looseArms.Apply(dt);
        }
    }
}
