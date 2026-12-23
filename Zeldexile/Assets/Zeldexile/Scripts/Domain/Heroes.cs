using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>One of the people the player may be. The id goes into saved journeys and file names: it is never renamed.</summary>
    public sealed class HeroDefinition
    {
        public readonly string Id, Name;
        /// <summary>Which side of a "{moço|moça}" in the texts is theirs.</summary>
        public readonly bool Feminine;
        /// <summary>The line under the name on the choice page.</summary>
        public readonly string About;

        public HeroDefinition(string id, string name, bool feminine, string about)
        {
            Id = id;
            Name = name;
            Feminine = feminine;
            About = about;
        }
    }

    /// <summary>
    /// The heroes to choose from and the one being played. Whoever is chosen is the child Bastião took to the island:
    /// the story is one, only the words that agree with the person change (<see cref="Fit"/>).
    /// </summary>
    public static class Heroes
    {
        public static readonly HeroDefinition Kaya = new HeroDefinition("kaya", "Kaya", false, "Calado, curioso e teimoso. Fala pouco e olha muito.");
        public static readonly HeroDefinition Anahi = new HeroDefinition("anahi", "Anahí", true, "Firme, atenta e de pavio curto. Olha nos olhos.");

        public static readonly IReadOnlyList<HeroDefinition> All = new[] { Kaya, Anahi };

        public static HeroDefinition Current { get; private set; } = Kaya;

        /// <summary>The hero of this id; journeys from before there was a choice, and unknown ids, are Kaya's.</summary>
        public static HeroDefinition Find(string id)
        {
            foreach (var hero in All)
                if (string.Equals(hero.Id, id, StringComparison.OrdinalIgnoreCase)) return hero;
            return Kaya;
        }

        public static bool Has(string id)
        {
            foreach (var hero in All)
                if (string.Equals(hero.Id, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static void Pick(string id) => Current = Find(id);

        /// <summary>Back to the first hero: a new session of the game, tests.</summary>
        public static void Reset() => Current = Kaya;

        public static string Fit(string line) => Fit(line, Current);

        /// <summary>
        /// The line as it is said to this hero: "{moço|moça}" takes the side that agrees, "{nome}" the name. A line
        /// without braces comes back as it is.
        /// </summary>
        public static string Fit(string line, HeroDefinition hero)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('{') < 0) return line;
            var said = new System.Text.StringBuilder(line.Length);
            for (var at = 0; at < line.Length;)
            {
                var open = line.IndexOf('{', at);
                var close = open < 0 ? -1 : line.IndexOf('}', open);
                if (close < 0)
                {
                    said.Append(line, at, line.Length - at);
                    break;
                }

                said.Append(line, at, open - at);
                var inside = line.Substring(open + 1, close - open - 1);
                var bar = inside.IndexOf('|');
                if (inside == "nome") said.Append(hero.Name);
                else if (bar >= 0) said.Append(hero.Feminine ? inside.Substring(bar + 1) : inside.Substring(0, bar));
                else said.Append(line, open, close - open + 1);
                at = close + 1;
            }

            return said.ToString();
        }
    }
}
