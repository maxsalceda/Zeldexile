using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Zeldexile.Domain
{
    /// <summary>What a line of the directory hands over: a thing of the bag, a material, or something only counted.</summary>
    public enum ItemKind
    {
        Gear,
        Goods,
        Arrows,
        Bells
    }

    /// <summary>One item of the game under the name the console gives it by ("item camisa_velha 1").</summary>
    public sealed class ItemEntry
    {
        /// <summary>The name typed in the console: the name in the game, plain, and the hero's at the end when only one wears it.</summary>
        public string Drop { get; internal set; }
        /// <summary>The same item as the other hero calls it ("saia_corticeira" for "casaca_corticeira"), or null. Both work.</summary>
        public string OtherDrop { get; internal set; }
        /// <summary>The section of the catalogue it is listed in.</summary>
        public string Shelf { get; internal set; }
        /// <summary>The only hero it was made for, or null.</summary>
        public HeroDefinition Only { get; internal set; }
        public ItemKind Kind { get; internal set; }
        /// <summary>The material, for <see cref="ItemKind.Goods"/>.</summary>
        public MaterialDefinition Goods { get; internal set; }

        internal string Raw;
        internal bool Clothing;
        internal Func<DroppedItem> Maker;

        /// <summary>The name in the game, as this hero reads it.</summary>
        public string NameFor(HeroDefinition hero) => Heroes.Fit(Raw, hero);
        public string Name => NameFor(Heroes.Current);

        /// <summary>A new one, plain unless it is a unique item; null for what is not gear.</summary>
        public DroppedItem Make() => Maker?.Invoke();
    }

    /// <summary>
    /// Every item there is, by the name the console gives it by. It is read from the catalogues: a new weapon, set, flask,
    /// unique item or material is here by itself, and in the
    /// illustrated list, Docs/Itens-do-jogo.html and .pdf, at the next build (Editor/ItemCatalogue.cs).
    /// </summary>
    public static class ItemDirectory
    {
        public static readonly IReadOnlyList<ItemEntry> All;
        private static readonly Dictionary<string, ItemEntry> ByName = new Dictionary<string, ItemEntry>();

        static ItemDirectory()
        {
            var list = new List<ItemEntry>();
            // The names inside the code and in the saved journeys work too, where they are not the name of something else.
            var inside = new List<(string id, ItemEntry entry)>();

            foreach (var cls in new[] { WeaponClass.OneHanded, WeaponClass.TwoHanded, WeaponClass.Spear, WeaponClass.Bow, WeaponClass.Shield, WeaponClass.Staff })
                foreach (var weapon in WeaponCatalog.All)
                    if (weapon.Class == cls)
                        inside.Add((weapon.Id, Add(list, weapon.Name, ShelfOf(cls), null, () => new DroppedItem { Weapon = new WeaponInstance(weapon) })));

            foreach (var set in ArmorCatalog.All)
                foreach (var slot in ArmorCatalog.SlotsOf(set))
                    Add(list, set.PieceNames[(int)slot], set.Name, OnlyFor(set), () => new DroppedItem { Armor = new ArmorPiece(set, slot) }).Clothing = true;

            foreach (var unique in Uniques.All)
                inside.Add((unique.Id, Add(list, unique.Name, "Itens únicos", null, unique.Forge)));

            foreach (var flask in FlaskCatalog.All)
                inside.Add((flask.Id, Add(list, flask.Name, "Frascos", null, () => new DroppedItem { Flask = new FlaskItem(flask) })));

            foreach (var goods in MaterialCatalog.All)
            {
                var entry = Add(list, goods.Name, MaterialCatalog.CategoryName(goods.Category), null, null);
                entry.Kind = ItemKind.Goods;
                entry.Goods = goods;
                inside.Add((goods.Id, entry));
            }

            Add(list, "Flechas", "Flechas e guizos", null, null).Kind = ItemKind.Arrows;
            Add(list, "Guizos", "Flechas e guizos", null, null).Kind = ItemKind.Bells;

            All = list;
            foreach (var entry in list) ByName[entry.Drop] = entry;
            foreach (var entry in list)
            {
                if (entry.OtherDrop != null) Also(entry.OtherDrop, entry);
                // An item of one hero answers without the hero's name as well.
                if (entry.Only != null) Also(entry.Drop.Substring(0, entry.Drop.Length - entry.Only.Id.Length - 1), entry);
            }

            // Clothes also answer with a hero's name at the end, whoever they are for: a set that gets the other hero's
            // version loses it in the catalogue, not in the console.
            foreach (var entry in list)
                if (entry.Clothing)
                    foreach (var hero in Heroes.All) Also(Plain(entry.NameFor(hero)) + "_" + hero.Id, entry);

            foreach (var (id, entry) in inside) Also(Plain(id), entry);
            Also("flecha", Find("flechas"));
            Also("guizo", Find("guizos"));
        }

        private static void Also(string name, ItemEntry entry)
        {
            if (!ByName.ContainsKey(name)) ByName[name] = entry;
        }

        private static ItemEntry Add(List<ItemEntry> list, string raw, string shelf, HeroDefinition only, Func<DroppedItem> make)
        {
            var entry = new ItemEntry { Raw = raw, Shelf = shelf, Only = only, Maker = make };
            if (only != null) entry.Drop = Plain(Heroes.Fit(raw, only)) + "_" + only.Id;
            else
            {
                entry.Drop = Plain(Heroes.Fit(raw, Heroes.Kaya));
                var other = Plain(Heroes.Fit(raw, Heroes.Anahi));
                if (other != entry.Drop) entry.OtherDrop = other;
            }

            list.Add(entry);
            return entry;
        }

        /// <summary>
        /// The hero a set was made for, or null when both wear it. A set that gets the other hero's version leaves this list;
        /// the "-zxitens" capture fails when it does not agree with the models there are.
        /// </summary>
        public static HeroDefinition OnlyFor(ArmorSetDefinition set) =>
            set == ArmorCatalog.BlueMacaw ? Heroes.Anahi : null;

        private static string ShelfOf(WeaponClass cls)
        {
            switch (cls)
            {
                case WeaponClass.TwoHanded: return "Armas de duas mãos";
                case WeaponClass.Spear: return "Lanças";
                case WeaponClass.Bow: return "Arcos";
                case WeaponClass.Shield: return "Escudos";
                case WeaponClass.Staff: return "Cajados";
                default: return "Armas de uma mão";
            }
        }

        /// <summary>
        /// A name as it is typed: small letters without accents, "_" between the words, and no "de, da, do, das, dos".
        /// "Machado de lenhador" is "machado_lenhador", and so it answers to its own name in the game.
        /// </summary>
        public static string Plain(string name)
        {
            var bare = new StringBuilder();
            foreach (var letter in (name ?? "").Normalize(NormalizationForm.FormD).ToLowerInvariant())
            {
                if (CharUnicodeInfo.GetUnicodeCategory(letter) == UnicodeCategory.NonSpacingMark || letter == '\'' || letter == '’') continue;
                bare.Append(letter >= 'a' && letter <= 'z' || letter >= '0' && letter <= '9' ? letter : ' ');
            }

            var words = new List<string>();
            foreach (var word in bare.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (word != "de" && word != "da" && word != "do" && word != "das" && word != "dos") words.Add(word);
            return string.Join("_", words);
        }

        /// <summary>
        /// Changes when an item comes, goes, or gets another name, section or owner. The catalogue in Docs carries the one it
        /// was made from: the build compares the two and makes it again when they differ.
        /// </summary>
        public static string Signature
        {
            get
            {
                var sum = 14695981039346656037UL;
                foreach (var entry in All)
                    foreach (var letter in $"{entry.Shelf}|{entry.Drop}|{entry.OtherDrop}|{entry.Raw}|{entry.Only?.Id}\n")
                        sum = unchecked((sum ^ letter) * 1099511628211UL);
                return sum.ToString("x16");
            }
        }

        /// <summary>The item of this name, with or without accents, spaces and small words. Null when there is none.</summary>
        public static ItemEntry Find(string name) => ByName.TryGetValue(Plain(name), out var entry) ? entry : null;

        /// <summary>What someone who typed this may have meant, the nearest first.</summary>
        public static IReadOnlyList<ItemEntry> Near(string name, int most = 6)
        {
            var typed = Plain(name);
            var words = typed.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            var found = new List<(int score, int order, ItemEntry entry)>();
            if (words.Length > 0)
                foreach (var entry in All)
                {
                    var best = int.MaxValue;
                    foreach (var drop in new[] { entry.Drop, entry.OtherDrop })
                    {
                        if (drop == null) continue;
                        var missing = 0;
                        foreach (var word in words) if (drop.IndexOf(word, StringComparison.Ordinal) < 0) missing++;
                        if (missing < words.Length) best = Math.Min(best, missing * 10);
                        var slips = Distance(typed, drop);
                        if (slips <= Math.Max(1, typed.Length / 4)) best = Math.Min(best, slips);
                    }

                    if (best < int.MaxValue) found.Add((best, found.Count, entry));
                }

            found.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : a.order.CompareTo(b.order));
            var near = new List<ItemEntry>();
            for (var i = 0; i < found.Count && i < most; i++) near.Add(found[i].entry);
            return near;
        }

        /// <summary>Letters to add, drop or change to go from one word to the other.</summary>
        private static int Distance(string a, string b)
        {
            var row = new int[b.Length + 1];
            for (var j = 0; j <= b.Length; j++) row[j] = j;
            for (var i = 1; i <= a.Length; i++)
            {
                var corner = row[0];
                row[0] = i;
                for (var j = 1; j <= b.Length; j++)
                {
                    var above = row[j];
                    row[j] = Math.Min(Math.Min(above, row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                    corner = above;
                }
            }

            return row[b.Length];
        }
    }
}
