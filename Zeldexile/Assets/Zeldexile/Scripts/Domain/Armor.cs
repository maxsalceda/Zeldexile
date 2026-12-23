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
        public readonly string[] PieceNames;
        public readonly int[] Prices;
        public readonly bool IsMetal;

        public ArmorSetDefinition(string id, string name, int baseDefense, StatModifier effect, StatModifier setBonus,
            string[] pieceNames, int[] prices, bool isMetal = false)
        {
            Id = id;
            Name = name;
            BaseDefense = baseDefense;
            Effect = effect;
            SetBonus = setBonus;
            PieceNames = pieceNames;
            Prices = prices;
            IsMetal = isMetal;
        }

        public bool HasSetBonus => SetBonus.Value != 0f;
    }

    /// <summary>One worn or stored piece and its upgrade level (0 to 4).</summary>
    public sealed class ArmorPiece
    {
        public const int MaxLevel = 4;

        public readonly ArmorSetDefinition Set;
        public readonly ArmorSlot Slot;
        public int Level;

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

        public string Name => Traits == null ? Set.PieceNames[(int)Slot] : Traits.Named(Set.PieceNames[(int)Slot]);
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

    public static class ArmorCatalog
    {
        private static StatModifier S(StatId id, float v) => new StatModifier(id, v);
        private static readonly StatModifier None = new StatModifier(StatId.DefenseBonus, 0f);

        public static readonly ArmorSetDefinition OldClothes = new ArmorSetDefinition("velha", "Roupa velha", 1, None, None,
            new[] { "Gorro velho", "Camisa velha", "Calça surrada", "Luvas remendadas", "Botinas gastas" }, new[] { 0, 0, 0, 0, 0 });

        public static readonly ArmorSetDefinition Basic = new ArmorSetDefinition("basico", "Traje do campo", 3, None, None,
            new[] { "Capuz do campo", "Túnica do campo", "Calça do campo", "Luvas do campo", "Botas do campo" }, new[] { 60, 120, 90, 45, 55 });

        /// <summary>What creatures drop: the leather of the cowhands of the caatinga.</summary>
        public static readonly ArmorSetDefinition Cowhand = new ArmorSetDefinition("vaqueiro", "Couro de vaqueiro", 2, None, None,
            new[] { "Chapéu de couro", "Gibão de couro", "Perneira de couro", "Luvas de couro", "Botinas de couro" }, new[] { 0, 0, 0, 0, 0 });

        public static readonly ArmorSetDefinition Stealth = new ArmorSetDefinition("furtivo", "Traje furtivo", 2,
            S(StatId.NoiseReduction, 30f), S(StatId.NightSpeedPercent, 20f),
            new[] { "Máscara furtiva", "Peitoral furtivo", "Calça furtiva", "Luvas furtivas", "Meias furtivas" }, new[] { 300, 400, 300, 200, 220 });

        public static readonly ArmorSetDefinition Cold = new ArmorSetDefinition("frio", "Traje de penas", 3,
            S(StatId.ColdResistance, 1f), S(StatId.Unfreezable, 1f),
            new[] { "Cocar de penas", "Túnica de penas", "Calça de penas", "Luvas de penas", "Botas de penas" }, new[] { 400, 420, 330, 220, 240 });

        public static readonly ArmorSetDefinition Desert = new ArmorSetDefinition("deserto", "Traje do deserto", 3,
            S(StatId.HeatResistance, 1f), S(StatId.ShockResistance, 1f),
            new[] { "Faixa do deserto", "Ombreira do deserto", "Calça do deserto", "Luvas do deserto", "Botas do deserto" }, new[] { 400, 800, 600, 300, 350 });

        public static readonly ArmorSetDefinition Fire = new ArmorSetDefinition("fogo", "Traje ígneo", 3,
            S(StatId.FlameGuard, 1f), S(StatId.Fireproof, 1f),
            new[] { "Elmo ígneo", "Couraça ígnea", "Grevas ígneas", "Manoplas ígneas", "Botas ígneas" }, new[] { 400, 360, 500, 280, 300 }, isMetal: true);

        public static readonly ArmorSetDefinition Swim = new ArmorSetDefinition("nado", "Traje das águas", 3,
            S(StatId.SwimSpeedPercent, 30f), S(StatId.SwimCostReduction, 50f),
            new[] { "Elmo das águas", "Couraça das águas", "Grevas das águas", "Manoplas das águas", "Botas das águas" }, new[] { 0, 0, 0, 0, 0 }, isMetal: true);

        public static readonly ArmorSetDefinition Climb = new ArmorSetDefinition("escalada", "Traje do escalador", 3,
            S(StatId.ClimbSpeedPercent, 20f), S(StatId.ClimbCostReduction, 30f),
            new[] { "Bandana do escalador", "Colete do escalador", "Calça do escalador", "Luvas do escalador", "Botas do escalador" }, new[] { 0, 0, 0, 0, 0 });

        public static readonly ArmorSetDefinition Ancient = new ArmorSetDefinition("ancestral", "Traje ancestral", 4,
            S(StatId.SentinelDamageReduction, 20f), S(StatId.AncientProficiency, 1f),
            new[] { "Elmo ancestral", "Couraça ancestral", "Grevas ancestrais", "Manoplas ancestrais", "Botas ancestrais" }, new[] { 1000, 1200, 1000, 700, 800 }, isMetal: true);

        public static readonly IReadOnlyList<ArmorSetDefinition> All = new[]
            { OldClothes, Basic, Cowhand, Stealth, Cold, Desert, Fire, Swim, Climb, Ancient };

        public static ArmorSetDefinition Find(string id)
        {
            foreach (var s in All) if (s.Id == id) return s;
            return null;
        }
    }
}
