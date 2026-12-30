using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    // Everything a journey keeps between two sessions, as plain public fields, so Unity's JsonUtility and other tools read
    // it. Things are named by their ids and enums by their names, never by numbers: reordering a list in the code does not
    // turn one item into another. Places are written coordinates (Cds), which stay put when the map grows.

    /// <summary>One saved journey.</summary>
    [Serializable]
    public sealed class JourneyData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        /// <summary>UTC, round-trip format.</summary>
        public string savedAt = "";
        public double playedSeconds;
        public string region = "";
        /// <summary>Name of the closest known place, for the title screen.</summary>
        public string place = "";
        public SavedHero hero = new SavedHero();
        public SavedSky sky = new SavedSky();
        public SavedQuests quests = new SavedQuests();
        /// <summary>Villagers who know the hero, and those the moon made forget.</summary>
        public List<string> met = new List<string>(), forgot = new List<string>();
        /// <summary>Little bells already found, fruit and firewood already gathered.</summary>
        public List<string> bells = new List<string>(), gathered = new List<string>();
        /// <summary>Hidden pieces already found (HiddenSites); journeys from before 26/12/2026 have none, and find them all in place.</summary>
        public List<string> hidden = new List<string>();
        /// <summary>Unique items already drawn from where they waited (SwordInStone); older journeys have none, and find the sword in its stone.</summary>
        public List<string> drawn = new List<string>();
        public List<SavedPlace> chests = new List<SavedPlace>(), fallen = new List<SavedPlace>();
        public List<SavedDrop> drops = new List<SavedDrop>();
        /// <summary>Those of the fields; journeys from before they could fall have none, and find them standing.</summary>
        public List<SavedScarecrow> scarecrows = new List<SavedScarecrow>();

        /// <summary>The day after the one when Cosme last gave a fruit away; 0 when he never did.</summary>
        public int fruitDay;

        /// <summary>"Dia 3, 14:20", as the HUD writes it.</summary>
        public string Moment
        {
            get
            {
                var clock = new GameClock(sky.totalHours);
                return $"Dia {clock.Day + 1}, {clock.Display}";
            }
        }

        /// <summary>"2 h 05 min" of play.</summary>
        public string Played
        {
            get
            {
                var minutes = (int)(playedSeconds / 60.0);
                return minutes < 1 ? "menos de 1 min" : minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min";
            }
        }
    }

    [Serializable]
    public sealed class SavedHero
    {
        /// <summary>Who the player is (Heroes); journeys from before there was a choice are Kaya's.</summary>
        public string body = "kaya";
        /// <summary>How the hair is worn (Hairstyles); empty in journeys from before 30/12/2026: the way the hero comes.</summary>
        public string hair = "";
        public float x, y, z, heading;
        public int hearts, vessels;
        public float life, temporaryLife, mana, temporaryStamina;
        /// <summary>What was in the two fixed flasks of the journeys from before 23/12/2026; -1 in the others.</summary>
        public float lifeFlask = -1f, manaFlask = -1f;
        public int solares, guizos, orbs, arrows;
        /// <summary>Room in the bags of weapons, bows and shields.</summary>
        public int[] slots = new int[0];
        public List<SavedWeapon> weapons = new List<SavedWeapon>();
        /// <summary>Which of the weapons are in the hands, -1 for an empty hand.</summary>
        public int weapon = -1, bow = -1, shield = -1;
        /// <summary>A second one-handed weapon, in the left hand; journeys from before it have none.</summary>
        public int second = -1;
        public List<SavedArmor> worn = new List<SavedArmor>(), wardrobe = new List<SavedArmor>();
        /// <summary>Every flask carried, and which of them are in the left and in the right place (-1 for an empty one).</summary>
        public List<SavedFlask> flasks = new List<SavedFlask>();
        public int leftFlask = -1, rightFlask = -1;
        public List<SavedCount> materials = new List<SavedCount>();
        public List<SavedDish> food = new List<SavedDish>();
        /// <summary>
        /// The cell of the bag of each entry of the lists above, -1 for what is in use. Journeys from before 26/12/2026 have none.
        /// </summary>
        public List<int> weaponCells = new List<int>(), wardrobeCells = new List<int>(), flaskCells = new List<int>(), materialCells = new List<int>();
        /// <summary>The cell of the arrows; -1 in journeys from before they were in the bag.</summary>
        public int arrowsAt = -1;
        public string effect = "";
        public int effectLevel;
        public float effectSeconds;
        /// <summary>Unique items that already came into this journey, carried or not.</summary>
        public List<string> uniques = new List<string>();
        /// <summary>Creatures defeated by family: how hard the world has become.</summary>
        public List<SavedCount> kills = new List<SavedCount>();
    }

    [Serializable]
    public sealed class SavedSky
    {
        public double totalHours = 9.0;
        /// <summary>The weather now and the next two forecasts.</summary>
        public List<string> weather = new List<string>();
        public float wetness;
    }

    [Serializable]
    public sealed class SavedQuests
    {
        public List<string> accepted = new List<string>(), done = new List<string>(), seen = new List<string>();
        public List<SavedCount> tally = new List<SavedCount>();
    }

    [Serializable]
    public sealed class SavedCount
    {
        public string id = "";
        public int count;

        public SavedCount() { }
        public SavedCount(string id, int count) { this.id = id; this.count = count; }
    }

    /// <summary>A thing of the world known by its kind and by where it stands.</summary>
    [Serializable]
    public sealed class SavedPlace
    {
        public string kind = "";
        public float x, y, z;
    }

    [Serializable]
    public sealed class SavedStat
    {
        public string stat = "";
        public float value;
    }

    /// <summary>Attributes of one item. An empty rarity means it has none.</summary>
    [Serializable]
    public sealed class SavedTraits
    {
        public string rarity = "", epithet = "";
        /// <summary>Id of a unique item: its attributes are read from the game, not from here.</summary>
        public string unique = "";
        public List<SavedStat> rolled = new List<SavedStat>();

        public static SavedTraits Of(ItemTraits traits)
        {
            var saved = new SavedTraits();
            if (traits == null) return saved;
            saved.rarity = traits.Rarity.ToString();
            saved.epithet = traits.Epithet;
            if (traits.Unique != null)
            {
                saved.unique = traits.Unique.Id;
                return saved;
            }
            foreach (var line in traits.Rolled) saved.rolled.Add(new SavedStat { stat = line.Stat.ToString(), value = line.Value });
            return saved;
        }

        public ItemTraits Back()
        {
            var only = Uniques.Find(unique);
            if (only != null) return ItemTraits.Of(only);
            if (!Known(rarity, rolled.Count, out var kind)) return null;
            var lines = new List<StatModifier>();
            foreach (var line in rolled)
                // Until 28/12/2026 there was damage of runes: it counts as attack now, together with any the item already had.
                if (Saved.TryName(line.stat == "RuneDamagePercent" ? nameof(StatId.AttackPercent) : line.stat, out StatId id))
                {
                    var same = lines.FindIndex(m => m.Stat == id);
                    if (same < 0) lines.Add(new StatModifier(id, line.value));
                    else lines[same] = new StatModifier(id, lines[same].Value + line.value);
                }

            return new ItemTraits(kind, epithet, lines);
        }

        /// <summary>
        /// Journeys from before 22/12/2026 had other rarities, by number of attributes: Common (1), Enchanted (2), Rare (3)
        /// and Legendary (4). What they hold stays, under the rarity that now has that many.
        /// </summary>
        private static bool Known(string name, int modifiers, out ItemRarity kind)
        {
            if (name == "Enchanted") kind = ItemRarity.Magic;
            else if (name == "Legendary") kind = ItemRarity.Rare;
            else if (!Saved.TryName(name, out kind) || kind == ItemRarity.Unique) return false;
            else if (kind == ItemRarity.Common) kind = ItemRarity.Magic;
            return modifiers > 0;
        }
    }

    [Serializable]
    public sealed class SavedWeapon
    {
        public string id = "";
        public float durability, recharge;
        public string modifier = "";
        public int modifierValue;
        public bool yellow;
        public SavedTraits traits = new SavedTraits();

        public static SavedWeapon Of(WeaponInstance w) => new SavedWeapon
        {
            id = w.Definition.Id, durability = w.Durability, recharge = w.RechargeRemaining, modifier = w.Modifier.ToString(),
            modifierValue = w.ModifierValue, yellow = w.YellowModifier, traits = SavedTraits.Of(w.Traits)
        };

        /// <summary>The same weapon again, or null when this version of the game no longer has it.</summary>
        public WeaponInstance Back()
        {
            var definition = WeaponCatalog.Find(id ?? "");
            if (definition == null) return null;
            Saved.TryName(modifier, out WeaponModifier bonus);
            var weapon = new WeaponInstance(definition) { Modifier = bonus, ModifierValue = modifierValue, YellowModifier = yellow, Traits = traits.Back() };
            weapon.Worn(durability, recharge);
            return weapon;
        }
    }

    [Serializable]
    public sealed class SavedArmor
    {
        public string set = "", slot = "";
        public int level;
        public SavedTraits traits = new SavedTraits();

        public static SavedArmor Of(ArmorPiece p) => new SavedArmor { set = p.Set.Id, slot = p.Slot.ToString(), level = p.Level, traits = SavedTraits.Of(p.Traits) };

        public ArmorPiece Back()
        {
            var kind = ArmorCatalog.Find(set);
            if (kind == null || !Saved.TryName(slot, out ArmorSlot where) || !kind.Has(where)) return null;
            return new ArmorPiece(kind, where, Math.Max(0, Math.Min(ArmorPiece.MaxLevel, level))) { Traits = traits.Back() };
        }
    }

    [Serializable]
    public sealed class SavedFlask
    {
        public string id = "";
        public int level;
        public float stored;
        public SavedTraits traits = new SavedTraits();

        public static SavedFlask Of(FlaskItem f) => new SavedFlask { id = f.Definition.Id, level = f.Level, stored = f.Stored, traits = SavedTraits.Of(f.Traits) };

        public FlaskItem Back()
        {
            var kind = FlaskCatalog.Find(id);
            if (kind == null) return null;
            var flask = new FlaskItem(kind, level) { Traits = traits.Back() };
            flask.Set(stored);
            return flask;
        }
    }

    [Serializable]
    public sealed class SavedDish
    {
        public string name = "", kind = "", effect = "";
        public int heal, temporaryHearts, level, seconds;
        public float stamina, temporaryStamina;
        public bool critical;

        public static SavedDish Of(CookedDish d) => new SavedDish
        {
            name = d.Name, kind = d.Kind.ToString(), effect = d.Effect.ToString(), heal = d.HealPoints, temporaryHearts = d.TemporaryHeartPoints,
            level = d.Level, seconds = d.DurationSeconds, stamina = d.StaminaRestoreUnits, temporaryStamina = d.TemporaryStaminaUnits, critical = d.Critical
        };

        public CookedDish Back()
        {
            if (!Saved.TryName(kind, out DishKind type)) return null;
            Saved.TryName(effect, out FoodEffect bonus);
            return new CookedDish
            {
                Name = name, Kind = type, Effect = bonus, HealPoints = heal, TemporaryHeartPoints = temporaryHearts, Level = level,
                DurationSeconds = seconds, StaminaRestoreUnits = stamina, TemporaryStaminaUnits = temporaryStamina, Critical = critical
            };
        }
    }

    /// <summary>Something left on the ground: a weapon, a piece of clothing, a flask or a material (the one whose id is filled in).</summary>
    [Serializable]
    public sealed class SavedDrop
    {
        public float x, y, z;
        public SavedWeapon weapon = new SavedWeapon();
        public SavedArmor armor = new SavedArmor();
        public SavedFlask flask = new SavedFlask();
        public SavedCount material = new SavedCount();
    }

    /// <summary>The scarecrow of one field: which one stands, or since when there is none (ScarecrowState).</summary>
    [Serializable]
    public sealed class SavedScarecrow
    {
        public float x, y, z;
        public int seed;
        public double felledAt = -1.0, rustAt = -1.0;
    }

    public static class Saved
    {
        /// <summary>An enum by its name. Numbers, blanks and names this version does not know are refused.</summary>
        public static bool TryName<T>(string name, out T value) where T : struct
        {
            value = default;
            return !string.IsNullOrEmpty(name) && Enum.IsDefined(typeof(T), name) && Enum.TryParse(name, out value);
        }
    }
}
