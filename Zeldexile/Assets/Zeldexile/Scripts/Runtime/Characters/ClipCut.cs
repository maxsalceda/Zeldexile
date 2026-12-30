using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// An edit of a captured clip: a stretch of it, played at a varying speed. The ground the hips cover is handed
    /// to the motor (<see cref="DirectClip.Travel"/>), so the feet stay where the clip put them down.
    /// </summary>
    internal sealed class ClipCut
    {
        /// <summary>Playback speed over the edit's own time: (seconds, speed) knots, the last one closing the edit.</summary>
        public Vector2[] Pace;

        /// <summary>Seconds of the clip left out before the edit begins.</summary>
        public float From;
        /// <summary>Seconds into the clip at which its cuts land; null to find them by the speed of the hand.</summary>
        public float[] Strikes;
        /// <summary>How much of the clip's veer to one side is turned back to the front (0..1).</summary>
        public float Straighten;
        /// <summary>
        /// The sword arm turned on top of the clip: degrees in the hero's own space (x down in front, y to his right, z over to
        /// his left) at some seconds of the clip, nothing before the first and after the last.
        /// </summary>
        public ArmKnot[] Arm;

        public readonly struct ArmKnot
        {
            public readonly float At;
            public readonly Vector3 Shoulder, Wrist;
            /// <summary>How much of the clip's collarbone is let go, towards its rest (0..1).</summary>
            public readonly float Collar;

            public ArmKnot(float at, Vector3 shoulder = default, Vector3 wrist = default, float collar = 0f)
            {
                At = at;
                Shoulder = shoulder;
                Wrist = wrist;
                Collar = collar;
            }
        }

        /// <summary>
        /// Seconds of the clip between which the sword arm goes straight from one pose to the other, leaving out what the capture
        /// does with it in between; (0, 0) for none.
        /// </summary>
        public Vector2 Return;
        /// <summary>Seconds of the edit between which both feet are off the ground; (0, 0) for none.</summary>
        public Vector2 Aloft;

        /// <summary>What <see cref="Arm"/> adds at the shoulder and at the wrist, <paramref name="at"/> seconds into the clip.</summary>
        public bool ArmAt(float at, out Quaternion shoulder, out Quaternion wrist, out float collar)
        {
            collar = 0f;
            shoulder = wrist = Quaternion.identity;
            if (Arm == null || at <= Arm[0].At || at >= Arm[Arm.Length - 1].At) return false;
            var i = 0;
            while (at > Arm[i + 1].At) i++;
            var s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Arm[i].At, Arm[i + 1].At, at));
            shoulder = Quaternion.Euler(Vector3.Lerp(Arm[i].Shoulder, Arm[i + 1].Shoulder, s));
            wrist = Quaternion.Euler(Vector3.Lerp(Arm[i].Wrist, Arm[i + 1].Wrist, s));
            collar = Mathf.Lerp(Arm[i].Collar, Arm[i + 1].Collar, s);
            return true;
        }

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

        // The one-handed sword, out of a sword-and-shield pack. All but the first begin in the middle of a run: the opening
        // frames go, and the feet step in from wherever he stands (DirectLayer).

        /// <summary>
        /// First blow of the combo: a high cut on planted feet. In the capture the hand goes out and the blade stays up behind it,
        /// never coming down on anyone, and on its way back it goes through the neck: here it falls, and the arm returns by the front.
        /// </summary>
        public static readonly ClipCut HighCut = new ClipCut
        {
            Pace = new[] { new Vector2(0f, 1.1f), new Vector2(0.9f, 1.1f) }, Strikes = new[] { 0.48f },
            Arm = new[]
            {
                // Drawn back, the arm goes behind the shoulder, the blade through the hair and the collar of the shirt off the chest: all stay clear.
                new ArmKnot(0.10f), new ArmKnot(0.22f, new Vector3(0f, -25f, 0f), new Vector3(0f, 0f, -30f), 0.5f),
                new ArmKnot(0.30f, new Vector3(0f, -25f, 0f), new Vector3(0f, 0f, -30f), 0.5f), new ArmKnot(0.38f),
                new ArmKnot(0.50f, new Vector3(45f, 0f, 0f), new Vector3(58f, 0f, 0f)),
                new ArmKnot(0.58f, new Vector3(52f, 0f, 0f), new Vector3(62f, 0f, 0f)),
                new ArmKnot(0.60f, new Vector3(52f, 0f, 0f), new Vector3(62f, 0f, 0f)),
                // The guard it ends in points ahead, clear of a second sword in the left hand.
                new ArmKnot(0.97f, default, new Vector3(0f, 25f, 0f)), new ArmKnot(1.5f, default, new Vector3(0f, 25f, 0f))
            },
            Return = new Vector2(0.60f, 0.97f)
        };

        /// <summary>Second: a whole turn into a cut at chest height. The capture drifts a metre aside.</summary>
        public static readonly ClipCut Spin = new ClipCut
        {
            From = 0.08f, Pace = new[] { new Vector2(0f, 1f), new Vector2(1f, 1f) }, Strikes = new[] { 0.57f }, Straighten = 0.85f
        };

        /// <summary>Third: a turn into a low, wide cut and a long step after it.</summary>
        public static readonly ClipCut LowSpin = new ClipCut
        {
            From = 0.08f,
            Pace = new[] { new Vector2(0f, 1.05f), new Vector2(0.85f, 1.05f), new Vector2(1f, 1.3f), new Vector2(1.35f, 1.3f) },
            Strikes = new[] { 0.76f }
        };

        /// <summary>The heavy attack: a leap and a falling cut. He gets up from the knee sooner than the capture does.</summary>
        public static readonly ClipCut Leap = new ClipCut
        {
            From = 0.13f,
            Pace = new[]
            {
                new Vector2(0f, 1.25f), new Vector2(0.20f, 1.25f), new Vector2(0.32f, 1f), new Vector2(1.07f, 1f),
                new Vector2(1.20f, 1.8f), new Vector2(1.42f, 1.8f), new Vector2(1.56f, 1.2f), new Vector2(1.66f, 1.2f)
            },
            Strikes = new[] { 1.13f }, Aloft = new Vector2(0.33f, 1f)
        };

        /// <summary>Seconds into the clip at <paramref name="time"/> seconds of the edit.</summary>
        public float Source(float time)
        {
            var sum = From;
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
