using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The end of a stop. The boot that was held behind the body is let go where the pose has it, some 12 cm further on, and used
    /// to be there in the next frame with its knee ("-zxgait" and a stop from the run, 29 December 2026). It goes there in a small
    /// step instead. Only such a leap is touched: whatever moves a foot at its own pace is left as it is.
    /// </summary>
    public sealed partial class CharacterAnimator
    {
        /// <summary>A change of a foot's speed in one frame that no leg makes (m/s), and how quickly the foot makes up for it (1/s).</summary>
        private const float Leap = 2.4f, CatchesUp = 13f;
        private SteppedFoot _easeL, _easeR;

        private struct SteppedFoot
        {
            private Vector3 _raw, _pace, _rest;
            private float _from;
            private bool _seen;

            /// <summary>What to add to the foot that the pose wants at <paramref name="want"/>, and how high it is on its way.</summary>
            internal Vector3 Step(Vector3 want, bool stopping, float dt, out float lift)
            {
                lift = 0f;
                want.y = 0f;
                if (dt <= 0f) return _rest;
                var moved = want - _raw;
                if (!_seen || moved.sqrMagnitude > 0.36f)
                {
                    (_raw, _pace, _rest, _from, _seen) = (want, Vector3.zero, Vector3.zero, 0f, true);
                    return _rest;
                }

                _raw = want;
                var leap = moved - _pace * dt;
                if (stopping && leap.magnitude > Leap * dt)
                {
                    _rest -= leap;
                    _from = Mathf.Max(_from, _rest.magnitude);
                }
                else _pace = moved / dt;

                _rest *= Mathf.Exp(-(stopping ? CatchesUp : 2f * CatchesUp) * dt);
                var left = _rest.magnitude;
                if (left < 0.002f) (_rest, _from) = (Vector3.zero, 0f);
                else if (_from > 0.03f) lift = Mathf.Min(0.016f, 0.15f * _from) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(left / _from));
                return _rest;
            }
        }

        private void EaseFeet(bool on, ref Vector3 shiftL, ref Vector3 shiftR, ref float heightL, ref float heightR, float dt)
        {
            // A stop from a walk has a brake of its own, and a deck that moves carries the feet: this is for the end of a run alone.
            _sinceRun = _groundSpeed > 3f ? 0f : _sinceRun + dt;
            var stopping = on && _sinceRun < 1.3f && _groundSpeed < 0.35f && Source is Player.PlayerMotor motor && motor.RequestedGroundSpeed < 0.1f &&
                !Crouching && !Kneeling && !ActionPlaying && !FacingTarget && PreviewClip == null;
            var liftL = Ease(ref _easeL, Rig.AnkleL, ref shiftL, stopping, dt);
            var liftR = Ease(ref _easeR, Rig.AnkleR, ref shiftR, stopping, dt);
            heightL += liftL;
            heightR += liftR;
        }

        private float _sinceRun = 10f;

        /// <summary>Measured from the body and in its own directions, so that neither its way nor its turn is taken for the foot's.</summary>
        private float Ease(ref SteppedFoot foot, Transform ankle, ref Vector3 shift, bool stopping, float dt)
        {
            var turn = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            shift += turn * foot.Step(Quaternion.Inverse(turn) * (ankle.position + shift - transform.position), stopping, dt, out var lift);
            return lift;
        }
    }
}
