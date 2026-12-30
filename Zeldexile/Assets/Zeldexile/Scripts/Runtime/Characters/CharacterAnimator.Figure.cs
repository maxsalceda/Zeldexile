namespace Zeldexile.Characters
{
    public sealed partial class CharacterAnimator
    {
        /// <summary>
        /// Somebody who poses for a picture (the figure of the inventory): the hero's own stance and breath, and nothing else.
        /// No glance to the side, no change of leg, no weather.
        /// </summary>
        internal bool Posed { get; private set; }

        /// <summary>Poses from the beginning of the breath, already settled in the hero's stance.</summary>
        internal void Rewind()
        {
            Posed = true;
            _idleTime = _bearTime = 0f;
            _bearing = _bearStill = _easyStance = 1f;
            _freeHands = _stillTime = 10f;
        }
    }
}
