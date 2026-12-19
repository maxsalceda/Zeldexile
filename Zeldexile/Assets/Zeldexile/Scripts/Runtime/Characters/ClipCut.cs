using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// An edit of a captured clip: its opening stretch, played at a varying speed. The ground the hips cover is handed
    /// to the motor (<see cref="DirectClip.Travel"/>), so the feet stay where the clip put them down.
    /// </summary>
    internal sealed class ClipCut
    {
        /// <summary>Playback speed over the edit's own time: (seconds, speed) knots, the last one closing the edit.</summary>
        public Vector2[] Pace;

        public float Duration => Pace[Pace.Length - 1].x;

        /// <summary>
        /// The heavy attack, out of the captured sword combo: step in with the sword drawn back, a short coil, the
        /// falling diagonal cut on the lead foot and its weight; then the hips unwind into a second step and the
        /// backhand. It ends with the body square and the rear foot coming up; the last step lands in the game's own
        /// fighting stance (<see cref="DirectLayer"/>). One take, without a joint.
        /// </summary>
        public static readonly ClipCut Heavy = new ClipCut
        {
            Pace = new[]
            {
                new Vector2(0f, 1.1f), new Vector2(0.30f, 1.1f), new Vector2(0.42f, 0.72f), new Vector2(0.52f, 1.35f),
                new Vector2(0.68f, 1.35f), new Vector2(0.79f, 0.55f), new Vector2(0.88f, 0.65f), new Vector2(1f, 1.2f),
                new Vector2(1.26f, 1.2f), new Vector2(1.40f, 0.6f)
            }
        };

        /// <summary>Seconds into the clip at <paramref name="time"/> seconds of the edit.</summary>
        public float Source(float time)
        {
            var sum = 0f;
            for (var i = 0; i + 1 < Pace.Length && time > Pace[i].x; i++)
            {
                var to = Mathf.Min(time, Pace[i + 1].x);
                var end = Mathf.Lerp(Pace[i].y, Pace[i + 1].y, Mathf.InverseLerp(Pace[i].x, Pace[i + 1].x, to));
                sum += (to - Pace[i].x) * (Pace[i].y + end) * 0.5f;
            }

            return sum;
        }
    }
}
