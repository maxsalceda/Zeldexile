using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>
    /// What an item may carry besides what its type gives. Common: nothing, a clean base. Magic: up to two modifiers, one
    /// prefix and one suffix. Rare: up to six, three and three. Unique: fixed ones, made around a rule of its own.
    /// </summary>
    public enum ItemRarity
    {
        Common,
        Magic,
        Rare,
        Unique
    }

    public enum AffixSide
    {
        Prefix,
        Suffix
    }

    /// <summary>The modifiers that belong to one item, not to its type: two equal swords differ here. A common item has none (null).</summary>
    public sealed class ItemTraits
    {
        private readonly List<StatModifier> _rolled = new List<StatModifier>();

        public ItemRarity Rarity { get; }
        /// <summary>Follows the name of a rare item: "da Onça". A magic item is named by its modifiers.</summary>
        public string Epithet { get; }
        /// <summary>Prefixes first.</summary>
        public IReadOnlyList<StatModifier> Rolled => _rolled;
        /// <summary>The only item of its kind, or null.</summary>
        public UniqueDefinition Unique { get; }

        public ItemTraits(ItemRarity rarity, string epithet, IEnumerable<StatModifier> rolled) : this(rarity, epithet, rolled, null) { }

        private ItemTraits(ItemRarity rarity, string epithet, IEnumerable<StatModifier> rolled, UniqueDefinition unique)
        {
            Rarity = rarity;
            Epithet = epithet ?? "";
            Unique = unique;
            _rolled.AddRange(rolled);
            if (unique != null) return;
            var suffixes = _rolled.FindAll(m => ItemForge.SideOf(m.Stat) == AffixSide.Suffix);
            _rolled.RemoveAll(m => ItemForge.SideOf(m.Stat) == AffixSide.Suffix);
            _rolled.AddRange(suffixes);
        }

        public static ItemTraits Of(UniqueDefinition unique) => new ItemTraits(ItemRarity.Unique, "", unique.Gives, unique);

        public int Count(AffixSide side)
        {
            var count = 0;
            foreach (var m in _rolled) if (ItemForge.SideOf(m.Stat) == side) count++;
            return count;
        }

        public float Of(StatId stat)
        {
            var sum = 0f;
            foreach (var m in _rolled) if (m.Stat == stat) sum += m.Value;
            return sum;
        }

        /// <summary>The item's name over the name of its type: "Espada feroz da Sucuri".</summary>
        public string Named(string type)
        {
            if (Unique != null) return Unique.Name;
            if (Epithet.Length > 0) return type + " " + Epithet;
            if (Rarity != ItemRarity.Magic) return type;
            string before = "", after = "";
            foreach (var m in _rolled)
                if (ItemForge.SideOf(m.Stat) == AffixSide.Suffix) after = after.Length > 0 ? after : " " + ItemForge.EpithetOf(m.Stat);
                else before = before.Length > 0 ? before : " " + ItemForge.QualityOf(m.Stat, type);
            return type + before + after;
        }

        public static string RarityName(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return "Mágico";
                case ItemRarity.Rare: return "Raro";
                case ItemRarity.Unique: return "Único";
                default: return "Comum";
            }
        }
    }

    /// <summary>
    /// What every item of a type gives on top of attack or defense, even a plain one. Energy shield is left out on
    /// purpose: for now nothing in the world grants it.
    /// </summary>
    public static class InherentTraits
    {
        public static StatModifier Of(WeaponDefinition weapon)
        {
            var t = weapon.Tier;
            // Branches and pot lids: a little life from each kill, and nothing that changes a blow.
            if (t == 0) return new StatModifier(StatId.LifeOnKill, weapon.Class == WeaponClass.TwoHanded ? 2f : 1f);
            switch (weapon.Class)
            {
                case WeaponClass.TwoHanded: return new StatModifier(StatId.AttackPercent, 4f + 2f * t);
                case WeaponClass.Spear: return new StatModifier(StatId.MoveSpeedPercent, 2f + t);
                case WeaponClass.Bow: return new StatModifier(StatId.ArrowDamagePercent, 4f + 2f * t);
                case WeaponClass.Shield: return new StatModifier(StatId.LifeBonus, 2f * t);
                case WeaponClass.Staff: return new StatModifier(StatId.ManaBonus, 5f + 5f * t);
                default: return new StatModifier(StatId.CriticalChance, 3f + t);
            }
        }

        /// <summary>
        /// The set's own effect, or one by slot for the plain sets that have none. Gloves and boots always give their
        /// own: the pressure a set solves is balanced for its three large pieces.
        /// </summary>
        public static StatModifier Of(ArmorSetDefinition set, ArmorSlot slot)
        {
            var old = set == ArmorCatalog.OldClothes;
            if (slot == ArmorSlot.Hands) return new StatModifier(StatId.CriticalChance, old ? 1f : 2f);
            if (slot == ArmorSlot.Feet) return new StatModifier(StatId.MoveSpeedPercent, old ? 1f : 2f);
            if (set.Effect.Value != 0f) return set.Effect;
            switch (slot)
            {
                case ArmorSlot.Head: return new StatModifier(StatId.ManaBonus, old ? 2f : 4f);
                case ArmorSlot.Body: return old ? new StatModifier(StatId.SwimSpeedPercent, 3f) : new StatModifier(StatId.LifeBonus, 4f);
                default: return old ? new StatModifier(StatId.ClimbSpeedPercent, 3f) : new StatModifier(StatId.MoveSpeedPercent, 2f);
            }
        }
    }

    /// <summary>Rolls the modifiers of magic and rare items, and raises an item from one rarity to the next.</summary>
    public static class ItemForge
    {
        /// <summary>Modifiers of each side: one in a magic item, three in a rare one.</summary>
        public static int SideLimit(ItemRarity rarity) => rarity == ItemRarity.Magic ? 1 : rarity == ItemRarity.Rare ? 3 : 0;
        /// <summary>A rare item always shows more than a magic one.</summary>
        public const int FewestInRare = 4;

        private const int W = 1, B = 2, S = 4, H = 8, C = 16, L = 32, G = 64, F = 128, V = 256;

        private readonly struct Line
        {
            public readonly StatId Stat;
            public readonly AffixSide Side;
            public readonly float Min, Max, Growth;
            /// <summary>Item kinds that can roll it: weapon 1, bow 2, shield 4, head 8, body 16, legs 32, gloves 64, boots 128, flask 256.</summary>
            public readonly int Kinds;
            public readonly string Epithet;
            /// <summary>Prefixes only: the quality in the masculine, feminine and feminine plural.</summary>
            public readonly string[] Quality;

            public Line(StatId stat, float min, float max, float growth, int kinds, string epithet, params string[] quality)
            {
                Stat = stat; Min = min; Max = max; Growth = growth; Kinds = kinds; Epithet = epithet; Quality = quality;
                Side = quality.Length > 0 ? AffixSide.Prefix : AffixSide.Suffix;
            }
        }

        // Value = between Min and Max, plus Growth for each step of power (0 red … 3 silver).
        // Every kind of item needs at least three lines of each side.
        private static readonly Line[] Lines =
        {
            new Line(StatId.AttackPercent, 4, 9, 4, W | B | H | G, "da Onça", "feroz", "feroz", "ferozes"),
            new Line(StatId.LifeBonus, 3, 7, 4, W | S | H | C | L | F, "do Jatobá", "robusto", "robusta", "robustas"),
            new Line(StatId.DefenseBonus, 1, 2, 1, S | C | L | F, "do Tatu", "reforçado", "reforçada", "reforçadas"),
            new Line(StatId.ManaBonus, 4, 9, 4, H | C | S | W | G | B | L | F, "do Vaga-lume", "enluarado", "enluarada", "enluaradas"),
            new Line(StatId.ArrowDamagePercent, 5, 11, 4, B | H | C | G, "do Beija-flor", "certeiro", "certeira", "certeiras"),
            new Line(StatId.CriticalChance, 2, 5, 2, W | B | H | G, "do Gavião"),
            new Line(StatId.LifeOnKill, 1, 2, 1, W | B | S | C | G, "da Sucuri"),
            new Line(StatId.ManaRegen, 5, 12, 5, W | S | H | C | L | F, "da Mãe-d'água"),
            new Line(StatId.WearReduction, 8, 14, 5, W | B | S, "do Ipê"),
            new Line(StatId.MoveSpeedPercent, 2, 4, 1, L | B | F, "da Ema"),
            new Line(StatId.ClimbSpeedPercent, 4, 9, 3, L | H | G | F, "do Calango"),
            new Line(StatId.SwimSpeedPercent, 4, 9, 3, L | C | F, "da Ariranha"),
            // Flasks have their own: each one is about the flask that carries it.
            new Line(StatId.FlaskAmount, 10, 18, 6, V, "do Buriti", "farto", "farta", "fartas"),
            new Line(StatId.FlaskSpeed, 15, 25, 8, V, "da Corredeira", "ligeiro", "ligeira", "ligeiras"),
            new Line(StatId.FlaskSips, 1, 1, 0.34f, V, "do Açude", "bojudo", "bojuda", "bojudas"),
            new Line(StatId.FlaskKillCharge, 20, 35, 10, V, "da Benzedeira"),
            new Line(StatId.FlaskSpring, 30, 50, 15, V, "da Nascente"),
            new Line(StatId.FlaskHaste, 6, 10, 3, V, "do Guará"),
            new Line(StatId.FlaskGuard, 2, 4, 2, V, "do Jabuti")
        };

        private static Line? Find(StatId stat)
        {
            foreach (var line in Lines) if (line.Stat == stat) return line;
            return null;
        }

        public static AffixSide SideOf(StatId stat) => Find(stat)?.Side ?? AffixSide.Prefix;
        internal static string EpithetOf(StatId stat) => Find(stat)?.Epithet ?? "";

        /// <summary>The quality of a prefix agreeing with the item: "Arco certeiro", "Lança certeira", "Luvas certeiras".</summary>
        internal static string QualityOf(StatId stat, string type)
        {
            var forms = Find(stat)?.Quality;
            if (forms == null || forms.Length == 0) return "";
            var space = type.IndexOf(' ');
            var noun = space < 0 ? type : type.Substring(0, space);
            return forms[noun.EndsWith("s") ? 2 : noun.EndsWith("a") ? 1 : 0];
        }

        public static ItemRarity RollRarity(Random random, int power)
        {
            power = Clamp(power);
            var r = random.NextDouble();
            var unique = 0.02 + 0.01 * power;
            var rare = unique + 0.12 + 0.03 * power;
            var magic = rare + 0.33;
            return r < unique ? ItemRarity.Unique : r < rare ? ItemRarity.Rare : r < magic ? ItemRarity.Magic : ItemRarity.Common;
        }

        private static int KindOf(WeaponInstance weapon) => weapon.Kind == GearKind.Bow ? B : weapon.Kind == GearKind.Shield ? S : W;

        private static int KindOf(ArmorSlot slot) =>
            slot == ArmorSlot.Head ? H : slot == ArmorSlot.Body ? C : slot == ArmorSlot.Hands ? G : slot == ArmorSlot.Feet ? F : L;

        /// <summary>
        /// Gives an item this rarity, keeping what it already has. It never goes down, and a unique item neither changes
        /// nor is ever made here.
        /// </summary>
        public static bool Raise(WeaponInstance weapon, ItemRarity to, Random random, int power)
        {
            if (!May(weapon.Rarity, to)) return false;
            // A weapon that came out of the hardened world with a bonus already has one prefix.
            var taken = weapon.Modifier == WeaponModifier.None ? 0 : 1;
            weapon.Traits = Roll(KindOf(weapon), random, power, to, weapon.Traits, taken);
            return true;
        }

        public static bool Raise(ArmorPiece piece, ItemRarity to, Random random, int power)
        {
            if (!May(piece.Rarity, to)) return false;
            piece.Traits = Roll(KindOf(piece.Slot), random, power, to, piece.Traits, 0);
            return true;
        }

        public static bool Raise(FlaskItem flask, ItemRarity to, Random random, int power)
        {
            if (!May(flask.Rarity, to)) return false;
            var full = flask.Full;
            flask.Traits = Roll(V, random, power, to, flask.Traits, 0);
            // A full flask that grew stays full.
            if (full) flask.Refill();
            return true;
        }

        private static bool May(ItemRarity from, ItemRarity to) => to > from && to < ItemRarity.Unique;

        private static ItemTraits Roll(int kind, Random random, int power, ItemRarity rarity, ItemTraits had, int taken)
        {
            power = Clamp(power);
            var rolled = new List<StatModifier>();
            if (had != null) rolled.AddRange(had.Rolled);
            var limit = SideLimit(rarity);
            var free = new[] { limit - taken - (had?.Count(AffixSide.Prefix) ?? 0), limit - (had?.Count(AffixSide.Suffix) ?? 0) };
            var dice = random.NextDouble();
            var wanted = rarity == ItemRarity.Magic ? dice < 0.5 ? 1 : 2
                : dice < 0.5 ? FewestInRare : dice < 0.83 ? FewestInRare + 1 : FewestInRare + 2;
            while (rolled.Count + taken < wanted)
            {
                var open = new List<Line>();
                foreach (var line in Lines)
                    if ((line.Kinds & kind) != 0 && free[(int)line.Side] > 0 && !rolled.Exists(m => m.Stat == line.Stat)) open.Add(line);
                if (open.Count == 0) break;
                var pick = open[random.Next(open.Count)];
                free[(int)pick.Side]--;
                var value = pick.Min + (pick.Max - pick.Min) * random.NextDouble() + pick.Growth * power;
                rolled.Add(new StatModifier(pick.Stat, (float)Math.Round(value)));
            }

            // The first modifier of a rare item names it; a magic one is named by all it has.
            return new ItemTraits(rarity, rarity == ItemRarity.Rare && rolled.Count > 0 ? EpithetOf(rolled[0].Stat) : "", rolled);
        }

        internal static int Clamp(int power) => Math.Max(0, Math.Min(3, power));
    }

    /// <summary>
    /// The hero raises items by hand: common to magic, magic to rare, one step at a time. The rust the moon leaves on the
    /// creatures is what an item drinks; amber holds it. Unique items are not made nor changed.
    /// </summary>
    public static class ItemCraft
    {
        public const string Rust = "lasca_ferrugem", Amber = "ambar";

        /// <summary>The rarity one step up, or null at the end of the road.</summary>
        public static ItemRarity? Next(ItemRarity rarity) =>
            rarity == ItemRarity.Common ? ItemRarity.Magic : rarity == ItemRarity.Magic ? ItemRarity.Rare : (ItemRarity?)null;

        /// <summary>How strong its modifiers come: the same scale as the creatures that drop it.</summary>
        public static int PowerOf(WeaponInstance weapon) => ItemForge.Clamp(weapon.Definition.Tier - 1);
        public static int PowerOf(ArmorPiece piece) => ItemForge.Clamp(piece.Level);
        public static int PowerOf(FlaskItem flask) => ItemForge.Clamp(flask.Level);

        /// <summary>Materials for a step: better items ask for more.</summary>
        public static IReadOnlyList<(string id, int count)> Cost(ItemRarity to, int power) => to == ItemRarity.Magic
            ? new[] { (Rust, 2 + power) }
            : new[] { (Rust, 4 + 2 * power), (Amber, 1 + power) };
    }

    /// <summary>One item on the ground or on its way there: a weapon, bow or shield, a piece of clothing or a flask.</summary>
    public sealed class DroppedItem
    {
        public WeaponInstance Weapon;
        public ArmorPiece Armor;
        public FlaskItem Flask;

        public string Name => Weapon != null ? Weapon.Name : Armor != null ? Armor.Name : Flask.Name;
        public ItemTraits Traits => Weapon != null ? Weapon.Traits : Armor != null ? Armor.Traits : Flask.Traits;
        public ItemRarity Rarity => Weapon != null ? Weapon.Rarity : Armor != null ? Armor.Rarity : Flask.Rarity;
    }

    /// <summary>
    /// Any creature may leave one item behind. The chance is low and grows a little with each kill that gave
    /// nothing, so a dry spell always ends.
    /// </summary>
    public sealed class ItemDropTable
    {
        /// <summary>Extra chance for each kill in a row without an item.</summary>
        public const double DryStep = 0.01;

        private readonly Random _random;
        public int DryKills { get; private set; }
        /// <summary>Ids of the unique items that already came into this journey: there is no second copy of any.</summary>
        public ICollection<string> Found { get; set; } = new HashSet<string>();

        public ItemDropTable(Random random) => _random = random;

        /// <summary>Chance before the dry spell: 8 % for small creatures, up to 17 % silver; more for the great ones.</summary>
        public static double BaseChance(EnemyFamily family, EnemyTier tier)
        {
            var chance = 0.08 + 0.03 * (int)tier;
            switch (family)
            {
                case EnemyFamily.Elite:
                case EnemyFamily.Giant:
                case EnemyFamily.Golem:
                case EnemyFamily.Sentinel:
                case EnemyFamily.Ipupiara:
                case EnemyFamily.Mapinguari: return chance + 0.17;
                default: return chance;
            }
        }

        public double ChanceFor(EnemyFamily family, EnemyTier tier) => Math.Min(1.0, BaseChance(family, tier) + DryKills * DryStep);

        /// <summary>The item this kill gives, or null.</summary>
        public DroppedItem Roll(EnemyFamily family, EnemyTier tier)
        {
            if (_random.NextDouble() >= ChanceFor(family, tier))
            {
                DryKills++;
                return null;
            }

            DryKills = 0;
            return Create((int)tier);
        }

        /// <summary>Head, body, legs, blade, bow, shield, gloves, boots and flask.</summary>
        public const int Places = 9;
        public const int FlaskPlace = 8;

        /// <summary>An item for a power from 0 (red) to 3 (silver): each of the nine places is equally likely.</summary>
        public DroppedItem Create(int power, int place = -1, ItemRarity? rarity = null)
        {
            var kind = rarity ?? ItemForge.RollRarity(_random, power);
            if (kind == ItemRarity.Unique)
            {
                var only = NextUnique(place);
                if (only != null) return only;
                // Every one of them was found: a rare item in its place.
                kind = ItemRarity.Rare;
            }

            if (place < 0) place = _random.Next(Places);
            if (place == FlaskPlace)
            {
                var flask = new FlaskItem(FlaskCatalog.All[_random.Next(FlaskCatalog.All.Count)], ItemForge.Clamp(power));
                ItemForge.Raise(flask, kind, _random, power);
                return new DroppedItem { Flask = flask };
            }

            if (place < 3 || place > 5)
            {
                var slot = place == 6 ? ArmorSlot.Hands : place == 7 ? ArmorSlot.Feet : (ArmorSlot)place;
                var set = power <= 0 ? ArmorCatalog.Cowhand : _random.Next(2) == 0 || !ArmorCatalog.Basic.Has(slot) ? ArmorCatalog.Cowhand : ArmorCatalog.Basic;
                var piece = new ArmorPiece(set, slot, ItemForge.Clamp(power));
                ItemForge.Raise(piece, kind, _random, power);
                return new DroppedItem { Armor = piece };
            }

            var cls = place == 4 ? WeaponClass.Bow : place == 5 ? WeaponClass.Shield
                : new[] { WeaponClass.OneHanded, WeaponClass.TwoHanded, WeaponClass.Spear }[_random.Next(3)];
            var weapon = new WeaponInstance(WeaponCatalog.ForTier(cls, 1 + ItemForge.Clamp(power)));
            ItemForge.Raise(weapon, kind, _random, power);
            return new DroppedItem { Weapon = weapon };
        }

        /// <summary>One of the unique items still out there, or null when none is left for that place.</summary>
        private DroppedItem NextUnique(int place)
        {
            var left = new List<UniqueDefinition>();
            foreach (var one in Uniques.All)
                if (!one.Placed && (place < 0 || one.Place == place) && !Found.Contains(one.Id)) left.Add(one);
            if (left.Count == 0) return null;
            var pick = left[_random.Next(left.Count)];
            Found.Add(pick.Id);
            return pick.Forge();
        }
    }
}
