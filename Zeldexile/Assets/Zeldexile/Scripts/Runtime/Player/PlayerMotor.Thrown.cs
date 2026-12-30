using UnityEngine;

namespace Zeldexile.Player
{
    public sealed partial class PlayerMotor
    {
        /// <summary>A throw takes this much of the fall that ends it (m): the blow already hurt.</summary>
        private const float ThrownEases = 5f;

        /// <summary>
        /// Something throws him up in the air: whatever he was doing ends and he flies the way he was thrown (m/s). He steers
        /// what he can and may open the glider, as in any fall. Nobody throws him while the free camera holds him.
        /// </summary>
        internal void Throw(Vector3 speed)
        {
            if (!enabled || !_controller.enabled || Character != null && Character.Health.Untouchable) return;
            if (Waving) EndWave(false);
            EndDive();
            OwnSteps?.Cancel();
            _dodgeTime = -1f;
            _ledgeGrace = 0f;
            _sidestep = false;
            Sliding = false;
            _external = Vector3.zero;
            _velocity = speed;
            _fallTracked = false;
            BeginFall();
            _easedFall = Mathf.Max(_easedFall, ThrownEases);
            _airTime = 0f;
            Current = State.Airborne;
        }
    }
}
