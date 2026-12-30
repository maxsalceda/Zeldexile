namespace Zeldexile.Domain
{
    /// <summary>How the hero goes over the ground and through the water.</summary>
    public enum Pace
    {
        Walk,
        Trot,
        Run
    }

    /// <summary>
    /// The owner's rule for one button (28 December 2026): without it the hero walks, a tap makes him trot and another tap
    /// walks again, and holding it runs. Letting go of a run goes back to the pace before it. Standing still ends the trot.
    /// Out of stamina he only walks until it is full again. While the button is down and may still turn out to be a tap he
    /// already trots, so neither the trot nor the run waits for the hand to decide. Swimming follows the same rule (SwimRules).
    /// </summary>
    public sealed class PaceModel
    {
        /// <summary>A press shorter than this is a tap; from here on it is a run (s).</summary>
        public const float TapSeconds = 0.2f;
        /// <summary>How long he may stand, to turn from one key to another, and still trot (s).</summary>
        public const float RestSeconds = 0.35f;

        /// <summary>The tap that keeps him trotting without the button.</summary>
        public bool Trotting { get; private set; }

        private float _held = -1f, _still;
        private bool _tap, _stale;

        /// <param name="button">The run button is down.</param>
        /// <param name="moving">The player asks him to go somewhere.</param>
        /// <param name="able">He has stamina: not exhausted.</param>
        /// <param name="paced">On his feet, in a jump or in the water. On a wall or under the glider the button means other things.</param>
        /// <param name="dt">Seconds of the player's hand, not of a slowed world.</param>
        public Pace Tick(bool button, bool moving, bool able, bool paced, float dt)
        {
            var free = able && paced;
            _still = moving ? 0f : _still + dt;
            if (!free || _still >= RestSeconds) Trotting = false;
            if (button)
            {
                if (_held < 0f)
                {
                    _held = 0f;
                    _tap = !_stale;
                }
                else _held += dt;
                _tap &= free;
            }
            else
            {
                if (_held >= 0f && _tap && _held < TapSeconds)
                {
                    Trotting = !Trotting;
                    // Tapped an instant before the first step.
                    _still = 0f;
                }
                _held = -1f;
                _stale = false;
            }

            if (!free) return Pace.Walk;
            if (button && _held >= TapSeconds) return Pace.Run;
            return button || Trotting ? Pace.Trot : Pace.Walk;
        }

        /// <summary>Crouching ends the trot.</summary>
        public void Settle() => Trotting = false;

        /// <summary>A screen took the keys: he walks, and a button still down when it closes is no tap.</summary>
        public void Drop()
        {
            Trotting = false;
            _held = -1f;
            _stale = true;
        }
    }
}
