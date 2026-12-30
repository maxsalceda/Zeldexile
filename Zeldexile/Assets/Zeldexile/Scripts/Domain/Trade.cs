using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>Something on a counter: arrows or a piece of armour. Weapons are never sold (GDD).</summary>
    public sealed class Ware
    {
        public readonly string Name, Note;
        public readonly int Price, Arrows;
        public readonly ArmorSetDefinition Set;
        public readonly ArmorSlot Slot;

        private Ware(string name, string note, int price, int arrows, ArmorSetDefinition set, ArmorSlot slot)
        {
            Name = name; Note = note; Price = price; Arrows = arrows; Set = set; Slot = slot;
        }

        public static Ware Quiver(int arrows, int price) => new Ware($"{arrows} flechas", "Pinho do bosque, pena de maritaca", price, arrows, null, ArmorSlot.Head);
        public static Ware Piece(ArmorSetDefinition set, ArmorSlot slot) =>
            new Ware(set.NameOf(slot), $"{new ArmorPiece(set, slot).KindName} · defesa {Armor.BaseOf(set, slot)}", set.Prices[(int)slot], 0, set, slot);
        public bool IsArmor => Set != null;
    }

    /// <summary>What a villager sells, whether they buy, and what a bed costs.</summary>
    public sealed class ShopDefinition
    {
        public readonly string Villager, Title;
        public readonly Ware[] Wares;
        public readonly bool Buys;
        /// <summary>How much more than anybody else this one pays for what creatures and the earth leave.</summary>
        public float Valuables { get; private set; } = 1f;
        /// <summary>House whose guest beds this villager rents, or null.</summary>
        public readonly string Lodging;

        public ShopDefinition(string villager, string title, bool buys, string lodging, params Ware[] wares)
        {
            Villager = villager; Title = title; Buys = buys; Lodging = lodging; Wares = wares;
        }

        internal ShopDefinition Paying(float valuables)
        {
            Valuables = valuables;
            return this;
        }

        /// <summary>Solares this counter gives for one of a material.</summary>
        public int PriceOf(MaterialDefinition material) =>
            material.IsMonsterPart || material.Category == MaterialCategory.Ore ? (int)System.Math.Ceiling(material.SellPrice * Valuables - 1e-4) : material.SellPrice;
    }

    /// <summary>
    /// Trade in solares. They buy only armour, arrows and a bed, never weapons and never healing; what the hero gathers is
    /// what earns them (GDD, "Economia").
    /// </summary>
    public static class Trade
    {
        public static readonly IReadOnlyList<ShopDefinition> Shops = new[]
        {
            new ShopDefinition("hideo", "Banca do Seu Hideo", true, null, Ware.Quiver(5, 15), Ware.Quiver(10, 28), Ware.Quiver(30, 78)),
            new ShopDefinition("bento", "Baú do tropeiro", true, "taberna_do_passo",
                Ware.Piece(ArmorCatalog.Basic, ArmorSlot.Hands), Ware.Piece(ArmorCatalog.Basic, ArmorSlot.Feet),
                Ware.Piece(ArmorCatalog.Cold, ArmorSlot.Hands), Ware.Piece(ArmorCatalog.Cold, ArmorSlot.Feet),
                Ware.Quiver(10, 32)),
            new ShopDefinition("zefa", "Taberna do Tacho", true, "taberna_do_tacho"),
            new ShopDefinition("damiao", "Taberna da Ponte", true, "taberna_da_ponte", Ware.Quiver(10, 30)),
            new ShopDefinition("halina", "Fazenda", true, null),
            new ShopDefinition("jurema", "Casão da Vó Jurema", false, "casao_da_jurema"),
            new ShopDefinition("carmem", "Carroça da Carmem", true, null).Paying(1.25f),
            new ShopDefinition("jorge", "Ferraria do Jorge", false, null, Ware.Quiver(10, 32), Ware.Quiver(25, 75))
        };

        public static ShopDefinition Of(string villager)
        {
            foreach (var s in Shops) if (s.Villager == villager) return s;
            return null;
        }

        /// <summary>What the smith asks to give a worn weapon its edge back: more for better steel and for deeper wear; 0 when there is nothing to do.</summary>
        public static int MendPrice(WeaponInstance weapon) =>
            weapon == null || weapon.Unbreakable || weapon.DurabilityNormalized > 0.98f ? 0
                : System.Math.Max(2, (int)System.Math.Ceiling((1f - weapon.DurabilityNormalized) * (6f + 9f * weapon.Definition.Tier)));

        /// <summary>A ladle of the cauldron of Matinta: solares, effect and how long it lasts. It never heals (GDD).</summary>
        public const int PotionPrice = 18;
        public static readonly IReadOnlyList<(string name, string note, FoodEffect effect, int seconds)> Potions = new[]
        {
            ("Caldo de onça", "ataque mais forte", FoodEffect.Mighty, 240),
            ("Caldo de casca-grossa", "defesa mais dura", FoodEffect.Tough, 240),
            ("Caldo de pé-de-vento", "pernas mais rápidas", FoodEffect.Hasty, 240),
            ("Caldo de coruja", "passos sem barulho", FoodEffect.Sneaky, 300)
        };

        /// <summary>Solares for a night in a house: the taverns and the manor of Vó Jurema charge, the other houses lend the bed.</summary>
        public static int BedPrice(string house)
        {
            switch (house)
            {
                case "taberna_do_tacho": case "taberna_da_ponte": case "taberna_do_passo": return 12;
                case "casao_da_jurema": return 8;
                default: return 0;
            }
        }
    }
}
