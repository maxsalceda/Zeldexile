using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    public enum SkillKind
    {
        /// <summary>Basic swing; held with a bow in the pouch it draws the bow instead.</summary>
        Strike,
        Heavy,
        Rune
    }

    /// <summary>Something that can sit in one of the six skill keys.</summary>
    public sealed class SkillDefinition
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Description;
        public readonly SkillKind Kind;
        /// <summary>Index in <see cref="RuneCatalog.Actives"/> for runes, -1 otherwise.</summary>
        public readonly int Rune;

        public SkillDefinition(string id, string name, string description, SkillKind kind, int rune = -1)
        {
            Id = id;
            Name = name;
            Description = description;
            Kind = kind;
            Rune = rune;
        }

        public float ManaCost => Rune >= 0 ? RuneCatalog.Actives[Rune].Base.ManaCost : 0f;
    }

    public static class SkillCatalog
    {
        public static readonly SkillDefinition Strike = new SkillDefinition("golpe", "Golpe",
            "Golpe rápido com a arma, em sequência. Com um arco na bolsa, segurar a tecla puxa a corda e mira.",
            SkillKind.Strike);

        public static readonly SkillDefinition Heavy = new SkillDefinition("pesado", "Golpe pesado",
            "Avança com passos reais e fecha a sequência com um golpe forte que derruba a guarda.",
            SkillKind.Heavy);

        public static readonly IReadOnlyList<SkillDefinition> All = Build();

        private static SkillDefinition[] Build()
        {
            var runes = RuneCatalog.Actives;
            var all = new SkillDefinition[2 + runes.Count];
            all[0] = Strike;
            all[1] = Heavy;
            for (var i = 0; i < runes.Count; i++)
                all[2 + i] = new SkillDefinition(runes[i].Id, runes[i].Name, runes[i].Description, SkillKind.Rune, i);
            return all;
        }

        public static SkillDefinition Find(string id)
        {
            foreach (var skill in All) if (skill.Id == id) return skill;
            return null;
        }
    }

    /// <summary>
    /// The six skill keys. A skill sits in one key at a time: putting it in another key swaps the two.
    /// </summary>
    public sealed class SkillBar
    {
        public const int Slots = 6;

        private readonly SkillDefinition[] _slots = new SkillDefinition[Slots];

        public SkillBar() => Reset();

        public SkillDefinition this[int slot] => slot >= 0 && slot < Slots ? _slots[slot] : null;

        /// <summary>Heavy and basic swing on the first two keys, then the four runes.</summary>
        public void Reset()
        {
            _slots[0] = SkillCatalog.Heavy;
            _slots[1] = SkillCatalog.Strike;
            for (var i = 2; i < Slots; i++)
                _slots[i] = i < SkillCatalog.All.Count ? SkillCatalog.All[i] : null;
        }

        public int SlotOf(SkillDefinition skill)
        {
            if (skill == null) return -1;
            return Array.IndexOf(_slots, skill);
        }

        public void Assign(int slot, SkillDefinition skill)
        {
            if (slot < 0 || slot >= Slots) return;
            var from = SlotOf(skill);
            if (from == slot) return;
            if (from >= 0) _slots[from] = _slots[slot];
            _slots[slot] = skill;
        }

        /// <summary>Ids separated by commas; an empty key is an empty entry.</summary>
        public string Save()
        {
            var ids = new string[Slots];
            for (var i = 0; i < Slots; i++) ids[i] = _slots[i]?.Id ?? "";
            return string.Join(",", ids);
        }

        /// <summary>Unknown or repeated ids leave their key empty; a damaged save keeps the defaults.</summary>
        public void Load(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return;
            var ids = saved.Split(',');
            if (ids.Length != Slots) return;
            var loaded = new SkillDefinition[Slots];
            for (var i = 0; i < Slots; i++)
            {
                var skill = SkillCatalog.Find(ids[i]);
                if (skill != null && Array.IndexOf(loaded, skill) < 0) loaded[i] = skill;
            }
            Array.Copy(loaded, _slots, Slots);
        }
    }
}
