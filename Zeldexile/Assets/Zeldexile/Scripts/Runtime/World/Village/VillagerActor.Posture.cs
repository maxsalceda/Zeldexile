using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// The back and the shoulders of a person. The shared clips were made on another body: seated they roll the pelvis back,
    /// round the spine and let the collarbones fall thirty degrees, which gives a hunch, no shoulders and a long neck. Here
    /// the trunk of whoever sits goes back to how the body was sculpted, and in no pose does a collarbone fall.
    /// </summary>
    public sealed partial class VillagerActor
    {
        /// <summary>From the pelvis up, how each bone stands in an upright body, in its axes.</summary>
        private Transform[] _column;
        private Quaternion[] _upright;
        /// <summary>Degrees forward of each of them seated at ease: the pelvis rolls back a little, the chest stays open.</summary>
        private static readonly float[] AtEase = { -7f, -3f, 1f, 4f, 7f, 2f };
        private readonly Quaternion[] _collar = new Quaternion[2];
        private readonly Transform[] _upperArm = new Transform[2];
        private float _sculpted;
        /// <summary>For the captures: how far the shoulders stand from where the body was sculpted (degrees, up is more).</summary>
        internal float Shrug
        {
            get
            {
                var k = _column[3] != null ? 3 : _column[2] != null ? 2 : 1;
                var up = _column[k].rotation * Quaternion.Inverse(_upright[k]) * Vector3.up;
                var worst = 0f;
                foreach (var arm in _upperArm)
                {
                    var off = 90f - Vector3.Angle(arm.position - arm.parent.position, up) - _sculpted;
                    if (Mathf.Abs(off) > Mathf.Abs(worst)) worst = off;
                }

                return worst;
            }
        }

        /// <summary>By day the shirt of the boy comes up to the chin; the collar of the pyjamas is low, and the same neck looks long in it.</summary>
        private Vector3 _nape, _nestled;
        /// <summary>The smith without the gorget: his shirt is open, and its collar goes with the neck, so it is the head that comes down to it.</summary>
        private Vector3 _crown, _settled;

        /// <summary>Called with the body still in the pose of the model.</summary>
        private void Learn()
        {
            Transform Bone(HumanBodyBones bone) => _animator.GetBoneTransform(bone);
            _column = new[] { _hips, Bone(HumanBodyBones.Spine), Bone(HumanBodyBones.Chest), Bone(HumanBodyBones.UpperChest), _neck, _head };
            _upright = new Quaternion[_column.Length];
            for (var i = 0; i < _column.Length; i++) if (_column[i] != null) _upright[i] = Quaternion.Inverse(transform.rotation) * _column[i].rotation;
            _headOver = Mathf.Max(0.1f, _head.position.y - _hips.position.y) / _body.lossyScale.y;
            _nape = _neck.localPosition;
            _nestled = _nape - _neck.parent.InverseTransformVector(transform.up * 0.016f);
            _crown = _head.localPosition;
            _settled = _crown - _head.parent.InverseTransformVector((_head.position - _neck.position).normalized * 0.028f);
            for (var i = 0; i < 2; i++)
            {
                _upperArm[i] = Bone(i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                _collar[i] = _upperArm[i].parent.localRotation;
                _sculpted = 90f - Vector3.Angle(_upperArm[i].position - _upperArm[i].parent.position, transform.up);
            }
        }

        /// <summary>
        /// The people whose arms nobody drives: the trunk rises and each hand stays where the clip had it on the lap or the table,
        /// or goes along with the chest when it is up by the mouth.
        /// </summary>
        private void Sit()
        {
            if (_joints != null || _seated <= 0f || Goal.Duty == Duty.Sleep) return;
            var chest = _column[3] != null ? _column[3] : _column[2] != null ? _column[2] : _column[1];
            Transform[] hands = { _handL, _handR };
            var was = new (Vector3 at, Quaternion turn, Vector3 carried)[2];
            for (var i = 0; i < 2; i++) was[i] = (hands[i].position, hands[i].rotation, chest.InverseTransformPoint(hands[i].position));
            Posture();
            for (var i = 0; i < 2; i++)
            {
                Transform upper = _upperArm[i], lower = hands[i].parent, hand = hands[i];
                var up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.20f, 0.42f, (was[i].at.y - _hips.position.y) / _scale));
                var goal = Vector3.Lerp(was[i].at, chest.TransformPoint(was[i].carried), up);
                Vector3 a = upper.position, b = lower.position, c = hand.position;
                float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c), reach = Mathf.Clamp(Vector3.Distance(a, goal), Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.985f);
                var hinge = Vector3.Cross(a - b, c - b);
                if (hinge.sqrMagnitude < 1e-7f) continue;
                var want = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - reach * reach) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
                lower.rotation = Quaternion.AngleAxis(want - Vector3.Angle(a - b, c - b), hinge.normalized) * lower.rotation;
                upper.rotation = Quaternion.FromToRotation(hand.position - a, goal - a) * upper.rotation;
                hand.rotation = was[i].turn;
            }
        }

        private void Posture()
        {
            if (_column == null) return;
            if (_joints != null && _scale < 0.8f) _neck.localPosition = _night ? _nestled : _nape;
            if (_joints != null && Definition.Id == "jorge") _head.localPosition = _night ? _settled : _crown;
            var seated = _joints != null ? Glided(_seated) * (1f - Rise(_abed, 0f, 0.55f)) : _seated;
            // On his feet the clip leans back from the hips; under loose clothes, without belt or bib, that shows.
            if (_night) seated = Mathf.Max(seated, 0.55f * _weights[(int)Motion.Idle] * (1f - _abed));
            if (seated > 0f)
            {
                Quaternion left = _thigh[0].rotation, right = _thigh[1].rotation;
                for (var i = 0; i < _column.Length; i++)
                {
                    if (_column[i] == null) continue;
                    // An old back is a little rounder, never a hump.
                    var forward = AtEase[i] + (Elder && i > 1 ? 3f : 0f);
                    var goal = transform.rotation * Quaternion.Euler(forward, 0f, 0f) * _upright[i];
                    _column[i].rotation = Quaternion.Slerp(_column[i].rotation, goal, seated * 0.92f);
                }
                _thigh[0].rotation = left;
                _thigh[1].rotation = right;
            }
            // Lying down the mattress carries them; waving, the arm takes its shoulder along.
            var hold = (_joints != null ? 1f - Rise(_abed, 0.3f, 0.9f) : seated) * (1f - Mathf.Clamp01(_weights[(int)Motion.Wave] * 1.5f));
            if (hold <= 0f) return;
            for (var i = 0; i < 2; i++)
            {
                var upper = _upperArm[i];
                var bone = upper.parent;
                var arm = upper.rotation;
                var off = Quaternion.Angle(_collar[i], bone.localRotation);
                // What a clip asks beyond a few degrees counts less and less.
                var kept = off < 0.01f ? 1f : 7f * (1f - Mathf.Exp(-off / 7f)) / off;
                bone.localRotation = Quaternion.Slerp(bone.localRotation, Quaternion.Slerp(_collar[i], bone.localRotation, kept), hold);
                upper.rotation = arm;
            }
        }

        /// <summary>
        /// A collarbone never hangs under the line the body was sculpted with: that is what makes shoulders droop. What asks it lower
        /// (the clip, a hand resting on a thigh) counts for a few degrees; what lifts it is left alone. The arm keeps its own turn.
        /// </summary>
        private void Square(int side)
        {
            var hold = (_joints != null ? 1f - Rise(_abed, 0.3f, 0.9f) : Mathf.Clamp01(_seated)) * (1f - Mathf.Clamp01(_weights[(int)Motion.Wave] * 1.5f));
            var k = _column[3] != null ? 3 : _column[2] != null ? 2 : 1;
            if (hold <= 0f || _column[k] == null) return;
            var upper = _upperArm[side];
            var bone = upper.parent;
            var up = _column[k].rotation * Quaternion.Inverse(_upright[k]) * Vector3.up;
            var along = upper.position - bone.position;
            var axis = Vector3.Cross(along, up);
            if (axis.sqrMagnitude < 1e-8f) return;
            var low = Shouldered - (90f - Vector3.Angle(along, up));
            if (low <= 0f) return;
            var arm = upper.rotation;
            const float give = 2.5f;
            bone.rotation = Quaternion.AngleAxis((low - give * (1f - Mathf.Exp(-low / give))) * hold, axis.normalized) * bone.rotation;
            upper.rotation = arm;
        }

        /// <summary>
        /// Degrees over the level at which each one carries the collarbones. In the bodies of one piece they lie level; those of the
        /// base bodies slope down from the neck as Anahí's do, and stay so: raised to the level they would be a shrug.
        /// </summary>
        private float Shouldered => _base != null ? _sculpted : _joints == null ? 1f : Definition.Id switch { "jorge" => _night ? 10f : 8f, "cosme" => _night ? 13f : 12f, "justino" => 6f, _ => 6f };

        /// <summary>For the captures: how high the head is over the hips, 1 as in the model.</summary>
        internal float Upright => (_head.position.y - _hips.position.y) / (_headOver * _body.lossyScale.y);
        internal string Pose => $"ereto {Upright:0.00} chão {_floor - transform.position.y:0.00} sentado {_seated:0.00} poses {string.Join(" ", System.Linq.Enumerable.Where(System.Linq.Enumerable.Select(_weights, (w, i) => w > 0.02f ? $"{(Motion)i}={w:0.00}@{_times[i]:0.0}" : ""), x => x != ""))}";
        private float _headOver;

        /// <summary>Seated, one leans from the hips; the thighs stay where they are.</summary>
        private void Hinge(float degrees)
        {
            if (Mathf.Abs(degrees) < 0.01f) return;
            Quaternion left = _thigh[0].rotation, right = _thigh[1].rotation;
            _hips.rotation = Quaternion.AngleAxis(degrees, transform.right) * _hips.rotation;
            _thigh[0].rotation = left;
            _thigh[1].rotation = right;
        }
    }
}
