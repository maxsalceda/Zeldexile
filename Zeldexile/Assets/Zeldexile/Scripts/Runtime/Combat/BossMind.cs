using UnityEngine;

namespace Zeldexile.Combat
{
    /// <summary>
    /// A mind of its own for a great creature. <see cref="EnemyBrain"/> stays its body for the rest of the game (life,
    /// lock-on, HUD, spoils, saved journeys, Blood Moon) and asks the mind for its steps instead of using its own senses.
    /// </summary>
    public abstract class BossMind : MonoBehaviour
    {
        /// <summary>The body it thinks for.</summary>
        public abstract EnemyBrain Brain { get; }
        /// <summary>A fight is on: the HUD shows its life across the top of the screen.</summary>
        public abstract bool Fighting { get; }
        /// <summary>The name over that life.</summary>
        internal abstract string Title { get; }
        /// <summary>It moves its body by itself in this step (swimming, leaping, under the ground); otherwise the steps it returns are walked.</summary>
        internal virtual bool Carries => false;
        /// <summary>It is where nothing reaches it nor sees it: no blow, no lock-on.</summary>
        internal virtual bool Buried => false;

        /// <summary>What it says, for as long as it takes to read. A beast says nothing.</summary>
        public string Saying { get; private set; }
        public float SayingSince { get; private set; }
        public float SayingUntil { get; private set; }

        protected void Say(string words)
        {
            words = Domain.Heroes.Fit(words);
            Saying = words;
            SayingSince = Time.time;
            SayingUntil = Time.time + 2.2f + words.Length * 0.055f;
        }

        /// <summary>One step of thought. Returns the steps wanted (m/s, on the ground).</summary>
        internal abstract Vector3 Think(float dt);

        /// <summary>Whether something that would stun a common creature brings this one down, and for how long.</summary>
        internal abstract bool Staggers(ref float seconds);
    }
}
