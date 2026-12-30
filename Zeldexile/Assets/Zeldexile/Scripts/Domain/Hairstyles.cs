using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>One way a hero may wear the hair. The id goes into saved journeys: it is never renamed.</summary>
    public sealed class Hairstyle
    {
        public readonly string Id, Name;
        /// <summary>Whose head it was made for.</summary>
        public readonly HeroDefinition Hero;
        /// <summary>The file it is in, "(hero)_(this)", beside the body's; null for the hair the body came with.</summary>
        public readonly string File;
        /// <summary>What Chiquinha says when she has just done it.</summary>
        public readonly string Done;

        internal Hairstyle(HeroDefinition hero, string id, string name, string file, string done)
        {
            Hero = hero;
            Id = id;
            Name = name;
            File = file;
            Done = done;
        }
    }

    /// <summary>
    /// The hairstyles Chiquinha, the braider of the first camp, can do. The first one of a hero is how the hero comes. Who has only
    /// one keeps it: a new one enters here when its model exists.
    /// </summary>
    public static class Hairstyles
    {
        public static readonly Hairstyle Tail = new Hairstyle(Heroes.Anahi, "rabo", "Rabo de cavalo", null,
            "Preso no alto, firme na raiz e solto na ponta. Pode correr, que ele corre junto.");
        public static readonly Hairstyle Loose = new Hairstyle(Heroes.Anahi, "solto", "Cabelo solto", "solto",
            "Solto. Eu só abri caminho com o pente, o resto ele fez sozinho. Vire de lado e veja.");
        private static readonly Hairstyle Short = new Hairstyle(Heroes.Kaya, "curto", "Cabelo curto", null, "");

        public static readonly IReadOnlyList<Hairstyle> All = new[] { Short, Tail, Loose };

        /// <summary>Everything this hero may choose from, the one of the start first.</summary>
        public static IEnumerable<Hairstyle> Of(HeroDefinition hero)
        {
            foreach (var style in All)
                if (style.Hero == hero) yield return style;
        }

        public static bool HasChoice(HeroDefinition hero)
        {
            var count = 0;
            foreach (var _ in Of(hero)) count++;
            return count > 1;
        }

        /// <summary>The hairstyle of this id on this hero. Journeys from before there was a choice, and ids of somebody else, have the one of the start.</summary>
        public static Hairstyle Find(HeroDefinition hero, string id)
        {
            Hairstyle first = null;
            foreach (var style in Of(hero))
            {
                if (string.Equals(style.Id, id, StringComparison.OrdinalIgnoreCase)) return style;
                first ??= style;
            }

            return first;
        }
    }
}
