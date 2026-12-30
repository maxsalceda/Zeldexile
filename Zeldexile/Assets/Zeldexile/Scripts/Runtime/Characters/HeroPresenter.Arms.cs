using UnityEngine;
using Zeldexile.Player;

namespace Zeldexile.Characters
{
    /// <summary>
    /// When the arms are his own to swing (<see cref="LooseLimbs"/>), and what each hand leaves them: a blow, a guard, an aim, a
    /// climb take them whole; a sword or a shield in the hand leaves the shoulder some of its swing and the wrist none.
    /// </summary>
    public sealed partial class HeroPresenter
    {
        /// <summary>How long after the last step the arms still swing out (s): then whoever sits or lies down is left alone.</summary>
        private const float SwingsOut = 1.6f;
        private const float Laden = 0.35f;
        private float _lastStep = float.NegativeInfinity;

        private void LoosenArms(bool held)
        {
            var direct = Rig != null ? Rig.Direct : null;
            var limbs = direct != null ? direct.Limbs : null;
            if (limbs == null) return;
            var source = Animator != null ? Animator.Source : null;
            if (source == null || Combat == null)
            {
                limbs.Weight = 0f;
                return;
            }

            var motor = source as PlayerMotor;
            var velocity = motor != null ? motor.LocomotionVelocity : source.Velocity;
            var speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (speed > 0.25f) _lastStep = Time.time;
            var acting = Animator.ActionPlaying || Animator.PreviewClip != null || Animator.Gathering.Active || Animator.Impacts.Flinching ||
                Combat.ClipRunning && !Combat.ArmsOnly || direct.Weight > 0f && direct.Moving == null && !direct.AtRest;
            var free = !held && !acting && source.Locomotion == Locomotion.Grounded && !Animator.Tracking && !Animator.Crouching && !Animator.Posed &&
                direct.LowStance <= 0f && Time.time - _lastStep < SwingsOut && (motor == null || motor.RestAt == null);
            limbs.Weight = free ? 1f : 0f;
            limbs.Moving = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, speed));
            limbs.Pace = speed < 4.2f ? Mathf.InverseLerp(1.9f, 3.6f, speed) : 1f + Mathf.InverseLerp(4.2f, 6.6f, speed);

            var armed = Animator.Armed || _staffReach > 0f || Combat.ArmsOnly && Combat.ClipRunning;
            var shade = 1f - direct.Gesture;
            limbs.Right.Free = (armed ? Laden : 1f) * shade;
            limbs.Right.HandFree = armed ? 0f : shade;
            var second = Animator.TwoBlades && armed || direct.TwinArm > 0f || _bow != null && _bow.Reach > 0f;
            limbs.Left.Free = second ? Laden : Mathf.Lerp(1f, 0.25f, _reach);
            limbs.Right.Trots = shade;
            limbs.Left.Trots = second ? Laden : 1f;
            limbs.Left.HandFree = second ? 0f : 1f - Mathf.Clamp01(_reach * 3f);
        }
    }
}
