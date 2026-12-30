using System;

namespace Zeldexile.Domain
{
    /// <summary>What the horse tied by its hay does with its day: eats, stands, rests one hind leg and then the other, chases a fly, listens to something
    /// far away, sleeps on its feet. It says which clip is on and at which second; nothing here is drawn. Gestures are rare, never the same twice
    /// in a row, and a loop is only left at an instant when its pose is the one the next clip starts from: no hoof is ever dragged.</summary>
    public sealed class HorseMind
    {
        /// <summary>One clip each, in the order of the files (CorralHerd).</summary>
        public enum Doing { Stand, Eat, Shake, Paw, Sleep, Lower, Raise, Look, RestLeft, RestRight, Fly, Doze, Wake }

        /// <summary>Seconds of cavalo_parado and cavalo_comer at which the pose is that of their first frame (CALMO, in Tools/Curral/cur_cavalo.py).</summary>
        public static readonly float[] StandCalm = { 0f, 8.8f, 17.2f }, EatCalm = { 0f, 16.4f };

        /// <summary>From how near it minds the hero (m), and how far the head goes to its left, where the halter rope is short, and to its right (degrees).</summary>
        public const float Notices = 5f, MostLeft = 28f, MostRight = 38f;

        private static readonly Doing[] Gestures = { Doing.Look, Doing.RestLeft, Doing.RestRight, Doing.Fly, Doing.Shake, Doing.Paw };
        private static readonly float[] Fondness = { 2.4f, 3f, 3f, 2f, 0.9f, 0.9f };
        /// <summary>The loud ones are not seen again before this (s).</summary>
        private const float Rare = 100f;

        private readonly float[] _lengths;
        private readonly Random _dice;
        private readonly float[] _since = new float[Gestures.Length];
        private Doing _last = Doing.Eat, _before = Doing.Eat;
        private float _left, _stand, _lastHour = -1f;
        private bool _ate = true;
        private float _interest, _noticed, _seen;

        public Doing Now { get; private set; }
        /// <summary>Second of the clip that is on.</summary>
        public float Time { get; private set; }
        /// <summary>The clip runs a little slower or faster each time.</summary>
        public float Pace { get; private set; } = 1f;
        /// <summary>The hour jumped: what it does now is to be shown at once.</summary>
        public bool Jumped { get; private set; }
        /// <summary>Where it looks, in degrees to its right, and whether the head goes there. The ears go first, and also while it eats.</summary>
        public float Gaze { get; private set; }
        public bool Watches { get; private set; }
        public bool Listens { get; private set; }

        /// <summary>lengths: of each clip (s), in the order of <see cref="Doing"/>.</summary>
        public HorseMind(float[] lengths, int seed)
        {
            if (lengths.Length != Enum.GetValues(typeof(Doing)).Length) throw new ArgumentException("one length for each clip");
            _lengths = lengths;
            _dice = new Random(seed);
            for (var i = 0; i < _since.Length; i++) _since[i] = Rare;
        }

        public static bool Loops(Doing what) => what == Doing.Stand || what == Doing.Eat || what == Doing.Sleep;
        public static bool Night(float hour) => hour >= 21.5f || hour < 5f;

        /// <summary>One step of the day. hero: degrees to its right at which he stands, if he is within <see cref="Notices"/>.</summary>
        public void Step(float dt, float hour, float? hero)
        {
            Jumped = false;
            var gap = _lastHour < 0f ? 24f : Math.Abs(hour - _lastHour);
            if (Math.Min(gap, 24f - gap) > 0.25f) Settle(hour);
            _lastHour = hour;
            for (var rest = Math.Min(dt, 1f); rest > 0f; rest -= 0.05f) Live(Math.Min(rest, 0.05f), Night(hour), hero.HasValue);
            Mind(dt, hero);
        }

        /// <summary>For the captures: this and nothing else, over and over.</summary>
        public void Force(Doing what, float dt)
        {
            Jumped = false;
            Watches = Listens = false;
            _lastHour = -1f;
            if (Now != what) { Now = what; Time = 0f; Pace = 1f; return; }
            Time = (Time + dt) % _lengths[(int)what];
        }

        private void Settle(float hour)
        {
            Jumped = true;
            _stand = 0f;
            if (Night(hour)) { Begin(Doing.Sleep, _lengths[(int)Doing.Sleep] * Roll()); return; }
            if (Roll() < 0.6f) Begin(Doing.Eat, EatCalm[_dice.Next(EatCalm.Length)]);
            else Begin(Doing.Stand, 0f);
        }

        private void Live(float dt, bool night, bool company)
        {
            for (var i = 0; i < _since.Length; i++) _since[i] += dt;
            _left -= dt;
            var from = Time;
            var length = _lengths[(int)Now];
            Time += dt * Pace;
            if (!Loops(Now))
            {
                if (Time < length) return;
                if (Now == Doing.Lower) Begin(Doing.Eat, EatCalm[_dice.Next(EatCalm.Length)]);
                else if (Now == Doing.Doze) Begin(Doing.Sleep, 0f);
                else Begin(Doing.Stand, _stand);
                return;
            }
            if (Now == Doing.Sleep)
            {
                if (Time >= length) Time -= length;
                if (!night) { _stand = 0f; Begin(Doing.Wake, 0f); }
                return;
            }
            var calm = Calm(Now == Doing.Stand ? StandCalm : EatCalm, from, Time, length);
            if (Time >= length) Time -= length;
            if (calm < 0f || _left > 0f && !night) return;
            if (Now == Doing.Eat) { Begin(Doing.Raise, 0f); return; }
            _stand = calm;
            if (night) { Begin(Doing.Doze, 0f); return; }
            Choose(company);
        }

        // Out of the standing: to the hay, to a gesture, or nothing yet.
        private void Choose(bool company)
        {
            if (Roll() < (_ate ? 0.16f : 0.52f)) { _ate = true; Begin(Doing.Lower, 0f); return; }
            _ate = false;
            if (Roll() < 0.18f) { _left = 4f + 8f * Roll(); return; }
            var sum = 0f;
            for (var i = 0; i < Gestures.Length; i++) sum += Weight(i, company);
            if (sum <= 0f) { _left = 4f + 8f * Roll(); return; }
            var pick = sum * Roll();
            for (var i = 0; i < Gestures.Length; i++)
            {
                var w = Weight(i, company);
                if (w <= 0f || (pick -= w) > 0f) continue;
                _before = _last;
                _last = Gestures[i];
                _since[i] = 0f;
                Begin(Gestures[i], 0f);
                return;
            }
            _left = 4f;
        }

        private float Weight(int i, bool company)
        {
            var what = Gestures[i];
            if (what == _last || what == _before) return 0f;
            if ((what == Doing.Shake || what == Doing.Paw) && _since[i] < Rare) return 0f;
            // Both legs rest alike: not one right after the other. And with someone beside it, it is him it looks at.
            if (what == Doing.RestLeft && _last == Doing.RestRight || what == Doing.RestRight && _last == Doing.RestLeft) return 0f;
            return company && what == Doing.Look ? 0f : Fondness[i];
        }

        private void Begin(Doing what, float at)
        {
            Now = what;
            Time = at;
            Pace = Loops(what) ? 0.94f + 0.12f * Roll() : 0.97f + 0.06f * Roll();
            _left = what == Doing.Stand ? 3f + 13f * Roll() : what == Doing.Eat ? 12f + 38f * Roll() : 0f;
        }

        // The calm instant gone through between two seconds of a loop, or -1.
        private static float Calm(float[] instants, float from, float to, float length)
        {
            foreach (var c in instants)
                if (from < c && to >= c || to >= length && to - length >= c) return c;
            return -1f;
        }

        // An ear at once, the head after a moment; it stays where it looked until he has moved, tires of him, and goes back to him if he moves on.
        private void Mind(float dt, float? hero)
        {
            Listens = hero.HasValue && Now != Doing.Sleep && Now != Doing.Doze;
            if (!hero.HasValue)
            {
                Watches = false;
                _noticed = 0f;
                _interest = 4f + 5f * Roll();
                return;
            }
            var side = Math.Max(-MostLeft, Math.Min(MostRight, hero.Value));
            if (Math.Abs(hero.Value) > 140f) { Watches = false; return; }
            _noticed += dt;
            if (_noticed < 0.3f) return;
            var moved = Math.Abs(hero.Value - _seen);
            if (_interest > 0f)
            {
                _interest -= dt;
                if (!Watches || moved > 11f) { Gaze = side; _seen = hero.Value; }
                Watches = Now == Doing.Stand;
                if (_interest <= 0f) _interest = -5f - 8f * Roll();
                return;
            }
            Watches = false;
            _interest += dt;
            if (moved > 30f || _interest >= 0f) { _interest = 4f + 6f * Roll(); _seen = hero.Value; Gaze = side; }
        }

        private float Roll() => (float)_dice.NextDouble();
    }
}
