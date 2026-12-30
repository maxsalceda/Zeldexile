using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// A step made for one hero (Tools/Anahi/passos): the pose about the spot where the hero stands, and, apart from it, the way that
    /// spot takes, how it turns, where in the walk's stride it is and which feet are on the ground. The motor walks and turns the hero by it.
    /// </summary>
    internal sealed class StepClip
    {
        [System.Serializable]
        private sealed class Track
        {
            public float fps = 30f;
            public float[] x, z, yaw, phase;
            public int[] left, right;
            public float stand = -1f;
        }

        internal readonly DirectClip Clip;
        private readonly Track _track;

        internal float Duration => Clip.Duration;
        /// <summary>The second at which the first foot leaves the ground.</summary>
        internal float Leaves { get; }
        /// <summary>The degrees it turns in all.</summary>
        internal float Turns { get; }
        /// <summary>The second of the hero's own stance that its last frame is, or below zero: it ends walking.</summary>
        internal float Stand => _track.stand;

        private StepClip(DirectClip clip, Track track)
        {
            (Clip, _track) = (clip, track);
            Turns = track.yaw[track.yaw.Length - 1];
            for (var i = 0; i < track.left.Length; i++)
            {
                if (track.left[i] != 0 && track.right[i] != 0) continue;
                Leaves = i / track.fps;
                break;
            }
        }

        internal static StepClip Load(DirectLayer layer, string name)
        {
            var asset = string.IsNullOrEmpty(name) ? null : Resources.Load<TextAsset>("Models/Skinned/" + DirectClip.Folder + "/" + name + "_passos");
            var clip = asset != null ? layer.Load(name) : null;
            return clip == null ? null : new StepClip(clip, JsonUtility.FromJson<Track>(asset.text));
        }

        private float Read(float[] values, float time)
        {
            var f = Mathf.Clamp(time * _track.fps, 0f, values.Length - 1);
            var i = Mathf.FloorToInt(f);
            return Mathf.Lerp(values[i], values[Mathf.Min(values.Length - 1, i + 1)], f - i);
        }

        /// <summary>The way gone at <paramref name="time"/>, as seen from where the hero looked at the start.</summary>
        internal Vector3 At(float time) => new Vector3(Read(_track.x, time), 0f, Read(_track.z, time));
        internal float Yaw(float time) => Read(_track.yaw, time);
        internal float Phase(float time) => Read(_track.phase, time);
        internal bool Carries(bool left, float time)
        {
            var feet = left ? _track.left : _track.right;
            return feet[Mathf.Clamp(Mathf.RoundToInt(time * _track.fps), 0, feet.Length - 1)] != 0;
        }

        /// <summary>The second at which the clip is as far in the stride as <paramref name="phase"/> (0..1): from a walk it goes on, it does not begin.</summary>
        internal float Entry(float phase)
        {
            var first = _track.phase[0];
            var goal = first + Mathf.Repeat(phase - first, 1f);
            // Just short of the first frame.
            if (goal - first > 0.9f) return 0f;
            for (var i = 1; i < _track.phase.Length; i++)
                if (_track.phase[i] >= goal) return (i - Mathf.Clamp01((_track.phase[i] - goal) / Mathf.Max(1e-4f, _track.phase[i] - _track.phase[i - 1]))) / _track.fps;
            return 0f;
        }
    }

    /// <summary>The names of a hero's own steps under Resources/Models/Skinned/Animacoes.</summary>
    internal sealed class StepNames
    {
        /// <summary>Setting off from the stance, by the degrees they turn (positive to the right).</summary>
        internal (float angle, string clip)[] Starts;
        /// <summary>Stopping, and turning back, by the foot that lands last before it.</summary>
        internal string StopLeft, StopRight, BackLeft, BackRight;
    }

    internal sealed class StepSet
    {
        internal float[] Angles { get; private set; }
        internal StepClip[] Starts { get; private set; }
        internal StepClip StopLeft { get; private set; }
        internal StepClip StopRight { get; private set; }
        internal StepClip BackLeft { get; private set; }
        internal StepClip BackRight { get; private set; }

        /// <summary>All of them, or null: half a set would mix two ways of moving.</summary>
        internal static StepSet Load(DirectLayer layer, StepNames names)
        {
            if (names == null) return null;
            var angles = new List<float>();
            var starts = new List<StepClip>();
            foreach (var (angle, clip) in names.Starts)
            {
                angles.Add(angle);
                starts.Add(StepClip.Load(layer, clip));
            }

            var set = new StepSet
            {
                Angles = angles.ToArray(), Starts = starts.ToArray(),
                StopLeft = StepClip.Load(layer, names.StopLeft), StopRight = StepClip.Load(layer, names.StopRight),
                BackLeft = StepClip.Load(layer, names.BackLeft), BackRight = StepClip.Load(layer, names.BackRight),
            };
            if (!starts.Contains(null) && set.StopLeft != null && set.StopRight != null && set.BackLeft != null && set.BackRight != null) return set;
            Debug.LogError("Passos próprios: falta um dos clipes; o herói anda sem eles.");
            return null;
        }
    }
}
