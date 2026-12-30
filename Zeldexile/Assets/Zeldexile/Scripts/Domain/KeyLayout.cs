using System;

namespace Zeldexile.Domain
{
    /// <summary>The four keys the player may change: the two blows and the two flasks. Codes are the ones of KeyBind.</summary>
    public static class KeyLayout
    {
        public const int Heavy = 0, Strike = 1, LeftFlask = 2, RightFlask = 3, Count = 4;

        // Until 28/12/2026 there were six keys for blows and runes, then the two flasks, and a list of what sat on each of the six.
        private const int OldKeys = 6;

        /// <summary>
        /// Codes written by the game, or null when they are damaged. A layout from the time of the runes keeps the keys of the
        /// two blows and of the flasks; <paramref name="skills"/> tells where the blows were.
        /// </summary>
        public static int[] Read(string keys, string skills)
        {
            var written = (keys ?? "").Split(',');
            if (written.Length != Count && written.Length != OldKeys + 2) return null;
            var codes = new int[written.Length];
            for (var i = 0; i < codes.Length; i++)
                if (!int.TryParse(written[i], out codes[i])) return null;
            if (codes.Length == Count) return codes;

            var sat = (skills ?? "").Split(',');
            int Where(string id, int usual)
            {
                var at = sat.Length == OldKeys ? Array.IndexOf(sat, id) : usual;
                return at < 0 ? usual : at;
            }

            int heavy = Where("pesado", 0), strike = Where("golpe", 1);
            // One of them had been taken off its key and the other one put there.
            if (heavy == strike)
            {
                if (Array.IndexOf(sat, "pesado") >= 0) strike = heavy == 0 ? 1 : 0;
                else heavy = strike == 0 ? 1 : 0;
            }
            return new[] { codes[heavy], codes[strike], codes[OldKeys], codes[OldKeys + 1] };
        }
    }
}
