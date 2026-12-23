using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>
    /// One item of which the world has a single copy: its base, its attributes and its price in return never change.
    /// Each is built around a rule of its own, not around bigger numbers, so a good rare item may well be better.
    /// </summary>
    public sealed class UniqueDefinition
    {
        /// <summary>Written in saved journeys: never rename it.</summary>
        public readonly string Id;
        public readonly string Name;
        /// <summary>A line about it, under the attributes.</summary>
        public readonly string Tale;
        public readonly WeaponDefinition Weapon;
        public readonly ArmorSetDefinition Set;
        public readonly ArmorSlot Slot;
        public readonly IReadOnlyList<StatModifier> Gives;

        /// <summary>Every unique piece of clothing comes at this level.</summary>
        public const int ArmorLevel = 2;

        private UniqueDefinition(string id, string name, string tale, WeaponDefinition weapon, ArmorSetDefinition set, ArmorSlot slot, StatModifier[] gives)
        {
            Id = id; Name = name; Tale = tale; Weapon = weapon; Set = set; Slot = slot; Gives = gives;
        }

        internal static UniqueDefinition Arm(string id, string name, WeaponClass cls, string tale, params StatModifier[] gives) =>
            new UniqueDefinition(id, name, tale, WeaponCatalog.ForTier(cls, 3), null, ArmorSlot.Head, gives);

        internal static UniqueDefinition Cloth(string id, string name, ArmorSetDefinition set, ArmorSlot slot, string tale, params StatModifier[] gives) =>
            new UniqueDefinition(id, name, tale, null, set, slot, gives);

        /// <summary>The item itself.</summary>
        public DroppedItem Forge()
        {
            var traits = ItemTraits.Of(this);
            return Weapon != null
                ? new DroppedItem { Weapon = new WeaponInstance(Weapon) { Traits = traits } }
                : new DroppedItem { Armor = new ArmorPiece(Set, Slot, ArmorLevel) { Traits = traits } };
        }

        /// <summary>Where it goes, in the numbering of <see cref="ItemDropTable"/>.</summary>
        public int Place => Weapon != null
            ? Weapon.Class == WeaponClass.Bow ? 4 : Weapon.Class == WeaponClass.Shield ? 5 : 3
            : Slot == ArmorSlot.Hands ? 6 : Slot == ArmorSlot.Feet ? 7 : (int)Slot;
    }

    /// <summary>The unique items of the valley. Names come from Brazilian stories (Docs/Lore.md, section 12).</summary>
    public static class Uniques
    {
        private static StatModifier S(StatId id, float value) => new StatModifier(id, value);

        public static readonly IReadOnlyList<UniqueDefinition> All = new[]
        {
            UniqueDefinition.Arm("lingua_do_boitata", "Língua do Boitatá", WeaponClass.OneHanded,
                "A cobra de fogo não corta: lambe.",
                S(StatId.BurningBlows, 1f), S(StatId.AttackPercent, -20f)),
            UniqueDefinition.Arm("fome_do_corpo_seco", "Fome do Corpo-Seco", WeaponClass.TwoHanded,
                "Nem a terra quis o dono. A lâmina ainda quer todo mundo.",
                S(StatId.LifeOnHit, 3f), S(StatId.FlaskLifePercent, -60f)),
            UniqueDefinition.Arm("tres_marias", "Três-Marias", WeaponClass.Bow,
                "Uma flecha para cada irmã do céu.",
                S(StatId.ExtraArrows, 2f), S(StatId.ArrowDamagePercent, -40f)),
            UniqueDefinition.Arm("casco_do_canastra", "Casco do Tatu-canastra", WeaponClass.Shield,
                "Quem bate nele apanha dele.",
                S(StatId.BlockReturn, 60f), S(StatId.MoveSpeedPercent, -8f)),
            UniqueDefinition.Cloth("carapuca_do_saci", "Carapuça do Saci", ArmorCatalog.Basic, ArmorSlot.Head,
                "Quem a pega manda no redemoinho, e perde o sossego.",
                S(StatId.RuneCooldownReduction, 40f), S(StatId.LifeBonus, -8f)),
            UniqueDefinition.Cloth("gibao_do_misterioso", "Gibão do Vaqueiro Misterioso", ArmorCatalog.Cowhand, ArmorSlot.Body,
                "Chega em cavalo magro, vence todos e some sem dizer o nome.",
                S(StatId.LowLifeAttack, 60f), S(StatId.DefenseBonus, -5f)),
            UniqueDefinition.Cloth("perneira_da_mula", "Perneira da Mula sem Cabeça", ArmorCatalog.Cowhand, ArmorSlot.Legs,
                "Corre a noite inteira, com o fogo no lugar do juízo.",
                S(StatId.SprintCostReduction, 60f), S(StatId.Fireproof, 1f), S(StatId.ManaRegen, -50f)),
            UniqueDefinition.Cloth("punhos_de_besouro", "Punhos de Besouro", ArmorCatalog.Cowhand, ArmorSlot.Hands,
                "Besouro nunca precisou de espada.",
                S(StatId.UnarmedAttack, 16f), S(StatId.ArmedAttackPercent, -30f)),
            UniqueDefinition.Cloth("rastro_do_curupira", "Rastro do Curupira", ArmorCatalog.Cowhand, ArmorSlot.Feet,
                "As pegadas apontam para o lado errado. O passo também demora mais.",
                S(StatId.NoiseReduction, 80f), S(StatId.MoveSpeedPercent, -6f))
        };

        public static UniqueDefinition Find(string id)
        {
            foreach (var one in All) if (one.Id == id) return one;
            return null;
        }
    }
}
