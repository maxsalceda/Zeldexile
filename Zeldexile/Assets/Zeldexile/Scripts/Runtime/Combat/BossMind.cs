using UnityEngine;

namespace Zeldexile.Combat
{
    /// <summary>
    /// A mind of its own for a great creature. <see cref="EnemyBrain"/> stays its body for the rest of the game (life,
    /// lock-on, HUD, spoils, saved journeys, Blood Moon) and asks the mind for its steps instead of using its own senses.
    /// </summary>
    public abstract class BossMind : MonoBehaviour
    {
        /// <summary>One step of thought. Returns the steps wanted (m/s, on the ground).</summary>
        internal abstract Vector3 Think(float dt);

        /// <summary>Whether something that would stun a common creature brings this one down, and for how long.</summary>
        internal abstract bool Staggers(ref float seconds);
    }
}
