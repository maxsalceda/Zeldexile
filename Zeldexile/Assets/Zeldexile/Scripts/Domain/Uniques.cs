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
        public readonly FlaskDefinition Flask;
        public readonly IReadOnlyList<StatModifier> Gives;
        /// <summary>It waits in one place of the world (SwordInStone): no creature ever drops it.</summary>
        public bool Placed { get; private set; }

        /// <summary>Every unique piece of clothing, and every unique flask, comes at this level.</summary>
        public const int ArmorLevel = 2;

        private UniqueDefinition(string id, string name, string tale, WeaponDefinition weapon, ArmorSetDefinition set, ArmorSlot slot, FlaskDefinition flask, StatModifier[] gives)
        {
            Id = id; Name = name; Tale = tale; Weapon = weapon; Set = set; Slot = slot; Flask = flask; Gives = gives;
        }

        /// <summary>A unique weapon needs a model of its own, not the one of a weapon of <see cref="WeaponCatalog.All"/>.</summary>
        internal static UniqueDefinition Arm(string id, string name, WeaponDefinition weapon, string tale, params StatModifier[] gives) =>
            new UniqueDefinition(id, name, tale, weapon, null, ArmorSlot.Head, null, gives);

        /// <summary>A weapon with a model of its own, kept in a place of the world.</summary>
        internal static UniqueDefinition Treasure(string id, string name, WeaponDefinition weapon, string tale, params StatModifier[] gives) =>
            new UniqueDefinition(id, name, tale, weapon, null, ArmorSlot.Head, null, gives) { Placed = true };

        internal static UniqueDefinition Cloth(string id, string name, ArmorSetDefinition set, ArmorSlot slot, string tale, params StatModifier[] gives) =>
            new UniqueDefinition(id, name, tale, null, set, slot, null, gives);

        internal static UniqueDefinition Bottle(string id, string name, FlaskDefinition flask, string tale, params StatModifier[] gives) =>
            new UniqueDefinition(id, name, tale, null, null, ArmorSlot.Head, flask, gives);

        /// <summary>The item itself.</summary>
        public DroppedItem Forge()
        {
            var traits = ItemTraits.Of(this);
            if (Flask != null) return new DroppedItem { Flask = new FlaskItem(Flask, ArmorLevel) { Traits = traits } };
            return Weapon != null
                ? new DroppedItem { Weapon = new WeaponInstance(Weapon) { Traits = traits } }
                : new DroppedItem { Armor = new ArmorPiece(Set, Slot, ArmorLevel) { Traits = traits } };
        }

        /// <summary>Where it goes, in the numbering of <see cref="ItemDropTable"/>.</summary>
        public int Place => Flask != null ? ItemDropTable.FlaskPlace : Weapon != null
            ? Weapon.Class == WeaponClass.Bow ? 4 : Weapon.Class == WeaponClass.Shield ? 5 : 3
            : Slot == ArmorSlot.Hands ? 6 : Slot == ArmorSlot.Feet ? 7 : (int)Slot;
    }

    /// <summary>
    /// The unique items of the valley. Names come from Brazilian stories (Docs/Lore.md, section 12). Four weapons wait there
    /// for a model of their own, with their ids and attributes.
    /// </summary>
    public static class Uniques
    {
        private static StatModifier S(StatId id, float value) => new StatModifier(id, value);

        public static readonly IReadOnlyList<UniqueDefinition> All = new[]
        {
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
                S(StatId.NoiseReduction, 80f), S(StatId.MoveSpeedPercent, -6f)),
            UniqueDefinition.Bottle("garrafa_do_saci", "Garrafa do Saci", FlaskCatalog.Mana,
                "Preso com uma cruz na cortiça, paga um favor por gole.",
                S(StatId.FlaskHaste, 25f), S(StatId.FlaskAmount, -60f)),
            // Its attributes are still to be chosen by the owner of the game: until then it gives only what its class gives.
            UniqueDefinition.Treasure(SwordInStone.Id, "Jura de Guaraci", WeaponCatalog.SunOath,
                "O guardião jurou ao sol que ela só sairia da pedra depois dele.")
        };

        public static UniqueDefinition Find(string id)
        {
            foreach (var one in All) if (one.Id == id) return one;
            return null;
        }
    }
}
