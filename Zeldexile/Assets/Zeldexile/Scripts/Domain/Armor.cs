using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    public enum ArmorSlot
    {
        Head,
        Body,
        Legs,
        Hands,
        Feet
    }

    /// <summary>Each set solves one pressure of the world; its set bonus deepens the same pressure.</summary>
    public sealed class ArmorSetDefinition
    {
        public readonly string Id;
        public readonly string Name;
        public readonly int BaseDefense;
        public readonly StatModifier Effect;
        public readonly StatModifier SetBonus;
        /// <summary>
        /// As written, with the two heroes' forms in braces where they wear different things: show <see cref="NameOf"/>. Null for a
        /// piece that has no model yet: it does not exist in the game (<see cref="Has"/>).
        /// </summary>
        public readonly string[] PieceNames;
        public readonly int[] Prices;
        public readonly bool IsMetal;
        /// <summary>
        /// The piece of the set that is a jumpsuit, if it has one. This mark is all a jumpsuit needs: it is worn in the place of
        /// the chest and closes the one of the legs, whichever of the two its model and its saved name belong to.
        /// </summary>
        public readonly ArmorSlot? Jumpsuit;

        public ArmorSetDefinition(string id, string name, int baseDefense, StatModifier effect, StatModifier setBonus,
            string[] pieceNames, int[] prices, bool isMetal = false, ArmorSlot? jumpsuit = null)
        {
            Id = id;
            Name = name;
            BaseDefense = baseDefense;
            Effect = effect;
            SetBonus = setBonus;
            PieceNames = pieceNames;
            Prices = prices;
            IsMetal = isMetal;
            Jumpsuit = jumpsuit;
        }

        /// <summary>The piece as the hero being played would call it.</summary>
        public string NameOf(ArmorSlot slot) => Heroes.Fit(PieceNames[(int)slot]);

        /// <summary>The set has this piece. A set may have only gloves, or only boots.</summary>
        public bool Has(ArmorSlot slot) => PieceNames[(int)slot] != null;

        public bool HasSetBonus => SetBonus.Value != 0f;
    }

    /// <summary>One worn or stored piece and its upgrade level (0 to 4).</summary>
    public sealed class ArmorPiece
    {
        public const int MaxLevel = 4;

        public readonly ArmorSetDefinition Set;
        /// <summary>Which piece of its set it is: its name, its model and its id in a saved journey. Where it is worn is <see cref="Place"/>.</summary>
        public readonly ArmorSlot Slot;
        public int Level;

        /// <summary>One garment for the chest and the legs.</summary>
        public bool IsJumpsuit => Set.Jumpsuit == Slot;
        public ArmorSlot Place => IsJumpsuit ? ArmorSlot.Body : Slot;
        /// <summary>It takes that place of the body, or closes it.</summary>
        public bool Covers(ArmorSlot place) => place == Place || IsJumpsuit && place == ArmorSlot.Legs;
        public string KindName => IsJumpsuit ? "Macacão" : Armor.SlotName(Slot);

        public ArmorPiece(ArmorSetDefinition set, ArmorSlot slot, int level = 0)
        {
            Set = set;
            Slot = slot;
            Level = level;
        }

        /// <summary>Attributes rolled for this piece alone; null on common pieces.</summary>
        public ItemTraits Traits;
        public ItemRarity Rarity => Traits?.Rarity ?? ItemRarity.Common;
        public StatModifier Inherent => InherentTraits.Of(Set, Slot);

        public string Name => Traits == null ? Set.NameOf(Slot) : Traits.Named(Set.NameOf(Slot));
        public int Defense => Armor.DefenseFor(Armor.BaseOf(Set, Slot), Level);
        public string Stars => Level == 0 ? "" : new string('★', Level);
    }

    public static class Armor
    {
        public const int SetBonusLevel = 2;
        /// <summary>Pieces of one set, at that level or more, that wake its bonus; any of the five places counts.</summary>
        public const int SetBonusPieces = 3;

        /// <summary>From head to foot, the order they are shown in.</summary>
        public static readonly IReadOnlyList<ArmorSlot> Slots = new[] { ArmorSlot.Head, ArmorSlot.Body, ArmorSlot.Hands, ArmorSlot.Legs, ArmorSlot.Feet };

        /// <summary>Gloves and boots cover little: they protect far less than the rest of their set.</summary>
        public static int BaseOf(ArmorSetDefinition set, ArmorSlot slot) =>
            slot == ArmorSlot.Hands || slot == ArmorSlot.Feet ? Math.Max(1, set.BaseDefense / 2) : set.BaseDefense;

        /// <summary>Defense per piece and level, from the reference curve (3 → 5 → 8 → 12 → 20).</summary>
        public static int DefenseFor(int baseDefense, int level)
        {
            level = Math.Max(0, Math.Min(ArmorPiece.MaxLevel, level));
            switch (baseDefense)
            {
                case 1: return new[] { 1, 2, 3, 4, 6 }[level];
                case 2: return new[] { 2, 4, 6, 9, 14 }[level];
                case 3: return new[] { 3, 5, 8, 12, 20 }[level];
                case 4: return new[] { 4, 7, 12, 18, 28 }[level];
                default: return baseDefense + level * baseDefense;
            }
        }

        /// <summary>Materials for the next level: counts of (common, monster part) by level.</summary>
        public static string UpgradeMaterials(int nextLevel)
        {
            switch (nextLevel)
            {
                case 1: return "3 materiais comuns";
                case 2: return "5 comuns + 3 partes de monstro azul";
                case 3: return "5 raros + 5 partes de monstro negro";
                case 4: return "8 raros + 3 partes de elite";
                default: return "";
            }
        }

        /// <summary>The set whose bonus is awake: three of its pieces worn at level 2 or more. Null with none.</summary>
        public static ArmorSetDefinition ActiveSet(params ArmorPiece[] worn)
        {
            foreach (var first in worn)
            {
                if (first == null || !first.Set.HasSetBonus) continue;
                var pieces = 0;
                foreach (var piece in worn)
                    if (piece != null && piece.Set == first.Set && piece.Level >= SetBonusLevel) pieces++;
                if (pieces >= SetBonusPieces) return first.Set;
            }

            return null;
        }

        /// <summary>All the places of the body in one set, at any level: what the power of a whole outfit asks for. A jumpsuit fills two.</summary>
        public static bool Whole(ArmorSetDefinition set, params ArmorPiece[] worn)
        {
            if (worn.Length < 5) return false;
            foreach (var place in Slots)
                if (!Array.Exists(worn, piece => piece != null && piece.Set == set && piece.Covers(place))) return false;
            return true;
        }

        public static bool SetBonusActive(params ArmorPiece[] worn) => ActiveSet(worn) != null;

        public static int TotalDefense(params ArmorPiece[] worn)
        {
            var total = 0;
            foreach (var piece in worn) total += piece?.Defense ?? 0;
            return total;
        }

        /// <summary>Stats from the worn pieces: each adds its own effect and its rolled attributes, the full set its bonus.</summary>
        public static void AddStats(StatBlock block, params ArmorPiece[] worn)
        {
            foreach (var piece in worn)
            {
                if (piece == null) continue;
                block.Add(piece.Inherent);
                block.Add(piece.Traits);
            }

            // Resistances cap at level 2; three pieces of the same cold set still give level 2.
            foreach (var id in new[] { StatId.ColdResistance, StatId.HeatResistance, StatId.FlameGuard })
                if (block.Get(id) > 2f)
                    block.Add(id, 2f - block.Get(id));

            var set = ActiveSet(worn);
            if (set != null) block.Add(set.SetBonus.Stat, set.SetBonus.Value);
        }

        public static string SlotName(ArmorSlot slot)
        {
            switch (slot)
            {
                case ArmorSlot.Head: return "Elmo";
                case ArmorSlot.Body: return "Peitoral";
                case ArmorSlot.Hands: return "Luvas";
                case ArmorSlot.Feet: return "Botas";
                default: return "Calça";
            }
        }
    }

    /// <summary>Only clothes that have a model are here, piece by piece; the "-zxitens" capture fails for one without it.</summary>
    public static class ArmorCatalog
    {
        private static StatModifier S(StatId id, float v) => new StatModifier(id, v);
        private static readonly StatModifier None = new StatModifier(StatId.DefenseBonus, 0f);

        public static readonly ArmorSetDefinition OldClothes = new ArmorSetDefinition("velha", "Roupa velha", 1, None, None,
            new[] { null, "Camisa velha", "Calça surrada", null, "Botinas gastas" }, new[] { 0, 0, 0, 0, 0 });

        public static readonly ArmorSetDefinition Basic = new ArmorSetDefinition("basico", "Traje do campo", 3, None, None,
            new[] { null, null, null, "Luvas do campo", "Botas do campo" }, new[] { 0, 0, 0, 45, 55 });

        /// <summary>What creatures drop: the leather of the cowhands of the caatinga.</summary>
        public static readonly ArmorSetDefinition Cowhand = new ArmorSetDefinition("vaqueiro", "Couro de vaqueiro", 2, None, None,
            new[] { "Chapéu de couro", "Gibão de couro", "Perneira de couro", "Luvas de couro", "Botinas de couro" }, new[] { 0, 0, 0, 0, 0 });

        public static readonly ArmorSetDefinition Cold = new ArmorSetDefinition("frio", "Traje de penas", 3, None, None,
            new[] { null, null, null, "Luvas de penas", "Botas de penas" }, new[] { 0, 0, 0, 220, 240 });

        /// <summary>The first set hidden in the world: never sold and never dropped. Petals of the coral tree of the river banks.</summary>
        public static readonly ArmorSetDefinition CoralTree = new ArmorSetDefinition("corticeira", "Traje da Corticeira", 3,
            S(StatId.ManaBonus, 5f), S(StatId.ManaRegen, 25f),
            new[] { "{Testeira|Diadema} da Corticeira", "{Colete|Corpete} da Corticeira", "{Casaca|Saia} da Corticeira", "Luvas da Corticeira", "Botas da Corticeira" }, new[] { 0, 0, 0, 0, 0 });

        /// <summary>The witch's set, in the blue and purple of the jacarandas: neither sold nor dropped. Mana comes back sooner to who wears it.</summary>
        public static readonly ArmorSetDefinition Jacaranda = new ArmorSetDefinition("jacaranda", "Traje do Jacarandá", 3,
            S(StatId.ManaRegen, 10f), S(StatId.ManaBonus, 20f),
            new[] { "Chapéu do Jacarandá", "{Gibão|Corpete} do Jacarandá", "{Calça|Saia} do Jacarandá", "Luvas do Jacarandá", "{Botas|Sandálias} do Jacarandá" }, new[] { 0, 0, 0, 0, 0 });

        /// <summary>The blue macaw's set, for the staff: neither sold nor dropped. It has a jumpsuit or a coat, never both at once, and nothing for the head.</summary>
        public static readonly ArmorSetDefinition BlueMacaw = new ArmorSetDefinition("araraazul", "Traje da Arara-azul", 3,
            S(StatId.ManaBonus, 5f), S(StatId.ManaRegen, 25f),
            new[] { null, "Jaqueta da Arara-azul", "Macacão da Arara-azul", "Luvas da Arara-azul", "Botas da Arara-azul" }, new[] { 0, 0, 0, 0, 0 }, jumpsuit: ArmorSlot.Legs);

        public static readonly IReadOnlyList<ArmorSetDefinition> All = new[]
            { OldClothes, Basic, Cowhand, Cold, CoralTree, Jacaranda, BlueMacaw };

        /// <summary>The pieces a set has, from head to foot.</summary>
        public static IEnumerable<ArmorSlot> SlotsOf(ArmorSetDefinition set)
        {
            foreach (var slot in Armor.Slots)
                if (set.Has(slot)) yield return slot;
        }

        public static ArmorSetDefinition Find(string id)
        {
            foreach (var s in All) if (s.Id == id) return s;
            return null;
        }
    }
}
