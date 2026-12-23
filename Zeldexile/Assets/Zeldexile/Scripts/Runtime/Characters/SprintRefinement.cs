using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// What the hero's body asks of the recorded sprint. The take keeps the chin on the chest of the forward lean, which
    /// under a fringe leaves no eyes to see, and its fists brush hips narrower than a loose linen shirt. Here the
    /// neck lifts the gaze to the horizon and the upper arm opens by the few degrees the fist needs to pass beside the
    /// cloth. Both follow from the pose alone, so the loop stays a loop, and nothing else of the clip changes.
    /// </summary>
    internal sealed class SprintRefinement
    {
        /// <summary>Half the shirt's width and depth round the spine, with the fist beside it, and the wrist to the middle of
        /// the fist, in metres, measured on Kaya.</summary>
        private const float Side = 0.222f, Front = 0.19f, Fist = 0.07f;
        /// <summary>How softly the arm begins to open, in metres.</summary>
        private const float Ease = 0.014f;
        private const float MostOpen = 20f;

        private readonly HeroSkeleton _skeleton;
        private readonly int[] _spine, _left, _right;
        /// <summary>Forward, in the space of the hips, the chest and the head.</summary>
        private readonly Vector3 _hipsAhead, _chestAhead, _face;
        private readonly float _metre;
        private readonly float _side, _depth, _fist;

        internal SprintRefinement(HeroSkeleton skeleton, Proportions body)
        {
            _skeleton = skeleton;
            // It is the hips the fists go past, and they are not as wide as the shoulders on every body.
            _side = Side * body.Hips;
            _depth = Front * Front * (body.Hips * body.Hips);
            _fist = Fist * body.Hand;
            _spine = Chain("Hips", "Spine", "Spine1", "Spine2", "Neck", "Head");
            _left = Chain("LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand");
            _right = Chain("RightShoulder", "RightArm", "RightForeArm", "RightHand");
            var rest = skeleton.Rest.Absolute();
            if (_spine != null)
            {
                _hipsAhead = Quaternion.Inverse(rest["Hips"]) * Vector3.forward;
                _chestAhead = Quaternion.Inverse(rest["Spine2"]) * Vector3.forward;
                _face = Quaternion.Inverse(rest["Head"]) * Vector3.forward;
            }

            _metre = 1f / Mathf.Max(1e-6f, skeleton.Bones[skeleton.Hips].parent.lossyScale.y);
        }

        private int[] Chain(params string[] names)
        {
            var chain = new int[names.Length];
            for (var i = 0; i < names.Length; i++)
                if ((chain[i] = _skeleton.IndexOf(names[i])) < 0) return null;
            return chain;
        }

        private Vector3 Offset(int bone) => _skeleton.Bones[bone].localPosition;

        /// <summary>Corrects the clip's local rotations in place.</summary>
        internal void Apply(Quaternion[] pose)
        {
            if (_spine == null) return;
            // From the hips, which are the origin here.
            var chest = pose[_spine[0]];
            var ahead = chest * _hipsAhead;
            var at = Vector3.zero;
            for (var i = 1; i < 4; i++)
            {
                at += chest * Offset(_spine[i]);
                chest *= pose[_spine[i]];
            }

            var breast = chest * _chestAhead;
            ahead = Vector3.ProjectOnPlane(ahead + breast, Vector3.up).normalized;
            var nape = at + chest * Offset(_spine[4]);
            Open(pose, _left, chest, at, nape, ahead, -1f);
            Open(pose, _right, chest, at, nape, ahead, 1f);

            var neck = chest * pose[_spine[4]];
            var head = neck * pose[_spine[5]];
            var raise = Gaze.Raise(head * _face, breast, out var axis);
            if (raise <= 0f) return;
            var lifted = Quaternion.AngleAxis(raise * 0.5f, axis) * neck;
            pose[_spine[4]] = Quaternion.Inverse(chest) * lifted;
            pose[_spine[5]] = Quaternion.Inverse(lifted) * Quaternion.AngleAxis(raise, axis) * head;
        }

        /// <summary>Swings an arm away from the side until its fist is outside the shirt.</summary>
        private void Open(Quaternion[] pose, int[] arm, Quaternion chest, Vector3 chestAt, Vector3 nape, Vector3 ahead, float side)
        {
            if (arm == null) return;
            var collar = chest * pose[arm[0]];
            var shoulder = chestAt + chest * Offset(arm[0]) + collar * Offset(arm[1]);
            var upper = collar * pose[arm[1]];
            var elbow = shoulder + upper * Offset(arm[2]);
            var wrist = elbow + upper * pose[arm[2]] * Offset(arm[3]);
            var fist = wrist + (wrist - elbow).normalized * (_fist * _metre);

            // The fist from the spine at its own height, along the body's right and forward.
            var off = (fist - nape * Mathf.Clamp01(fist.y / Mathf.Max(1e-4f, nape.y))) / _metre;
            var forward = Vector3.Dot(off, ahead);
            var outward = Vector3.Dot(off, Vector3.Cross(Vector3.up, ahead)) * side;
            var depth = 1f - forward * forward / _depth;
            if (depth <= 0f) return;
            var missing = _side * Mathf.Sqrt(depth) - outward;
            missing = Ease * Mathf.Log(1f + Mathf.Exp(Mathf.Clamp(missing / Ease, -20f, 20f)));
            var drop = Mathf.Max(0.12f, (shoulder.y - fist.y) / _metre);
            var open = Mathf.Min(MostOpen, Mathf.Atan2(missing, drop) * Mathf.Rad2Deg);
            pose[arm[1]] = Quaternion.Inverse(collar) * Quaternion.AngleAxis(open * side, ahead) * upper;
        }
    }

    /// <summary>Where a traveller looks: ahead, a little under the horizon.</summary>
    internal static class Gaze
    {
        private const float Pitch = -2.5f;
        /// <summary>How much of a lowered chin is lifted. The rest is the nod of the stride.</summary>
        private const float Share = 0.8f;
        /// <summary>The furthest a neck tips back from the chest it stands on.</summary>
        private const float Extension = 32f;

        /// <summary>Degrees to lift a head that faces <paramref name="face"/>, about <paramref name="axis"/>.</summary>
        internal static float Raise(Vector3 face, Vector3 chest, out Vector3 axis)
        {
            axis = Vector3.Cross(face, Vector3.up).normalized;
            var pitch = Mathf.Asin(Mathf.Clamp(face.y, -1f, 1f)) * Mathf.Rad2Deg;
            var limit = Mathf.Asin(Mathf.Clamp(chest.y, -1f, 1f)) * Mathf.Rad2Deg + Extension;
            return Mathf.Max(0f, Mathf.Min((Pitch - pitch) * Share, limit - pitch));
        }
    }
}
