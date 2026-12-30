using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>A clip as a mirror shows it: what the right hand does in it, the left one does, and the trunk leans to the other hip.</summary>
    internal sealed class ClipMirror
    {
        private readonly HeroSkeleton _hero;
        private readonly int[] _twin;
        private readonly Quaternion[] _own, _rest, _pose, _whole, _seen;
        private readonly Vector3 _across;

        internal ClipMirror(HeroSkeleton hero)
        {
            _hero = hero;
            var n = hero.Names.Count;
            _twin = new int[n];
            (_own, _rest, _pose, _whole, _seen) = (new Quaternion[n], new Quaternion[n], new Quaternion[n], new Quaternion[n], new Quaternion[n]);
            var rest = hero.Rest.Absolute();
            for (var i = 0; i < n; i++)
            {
                var name = hero.Names[i];
                var other = name.StartsWith("Left") ? "Right" + name.Substring(4) : name.StartsWith("Right") ? "Left" + name.Substring(5) : name;
                var twin = hero.IndexOf(other);
                _twin[i] = twin < 0 ? i : twin;
                _own[i] = hero.Rest.Rotation(name);
                _rest[i] = rest[name];
            }

            // From one hip to the other, in the space the clips are in: one of its axes.
            var line = rest["Hips"] * (hero.Rest.Offset("RightUpLeg") - hero.Rest.Offset("LeftUpLeg"));
            Vector3 size = new Vector3(Mathf.Abs(line.x), Mathf.Abs(line.y), Mathf.Abs(line.z));
            _across = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
        }

        /// <summary>Each bone's own rotation in the mirrored pose at that second of the clip. Valid until the next call.</summary>
        internal Quaternion[] Sample(DirectClip clip, float time)
        {
            System.Array.Copy(_own, _pose, _pose.Length);
            clip.Sample(time, false, _pose, out _);
            for (var i = 0; i < _pose.Length; i++)
            {
                var parent = _hero.Parents[i];
                _whole[i] = parent < 0 ? _pose[i] : _whole[parent] * _pose[i];
            }

            // What turned the twin away from its rest, in the mirror, on this bone's rest.
            for (var i = 0; i < _pose.Length; i++)
            {
                var turn = _whole[_twin[i]] * Quaternion.Inverse(_rest[_twin[i]]);
                var axis = new Vector3(turn.x, turn.y, turn.z);
                axis = _across * (2f * Vector3.Dot(axis, _across)) - axis;
                _seen[i] = new Quaternion(axis.x, axis.y, axis.z, turn.w) * _rest[i];
            }

            for (var i = 0; i < _pose.Length; i++)
            {
                var parent = _hero.Parents[i];
                _pose[i] = parent < 0 ? _seen[i] : Quaternion.Inverse(_seen[parent]) * _seen[i];
            }

            return _pose;
        }
    }
}
