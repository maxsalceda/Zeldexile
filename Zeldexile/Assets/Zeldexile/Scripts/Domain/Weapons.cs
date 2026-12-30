using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    public enum WeaponClass
    {
        OneHanded,
        TwoHanded,
        Spear,
        Bow,
        Shield,
        /// <summary>A weapon of magic: it strikes no blow and is never thrown. Its powers are still to come.</summary>
        Staff
    }

    public enum WeaponMaterial
    {
        Wood,
        Metal,
        Bone,
        Stone,
        Ancient
    }

    /// <summary>Bonuses found only on weapons from the world (never on shop weapons).</summary>
    public enum WeaponModifier
    {
        None,
        AttackUp,
        DurabilityUp,
        CriticalHit,
        LongThrow,
        QuickShot,
        MultiShot,
        ShieldGuardUp
    }

    /// <summary>A weapon type: attack, durability and material. The tier is its strength, from 0 (junk) to 4.</summary>
    public sealed class WeaponDefinition
    {
        public readonly string Id;
        public readonly string Name;
        public readonly WeaponClass Class;
        public readonly int Tier;
        public readonly int Attack;
        public readonly int Durability;
        public readonly WeaponMaterial Material;
        /// <summary>Never breaks: loses energy and recharges instead. None is in the game yet.</summary>
        public readonly bool Anchor;
        /// <summary>Its shape comes from a file of its own (Resources/Models/Props), not from the code.</summary>
        public readonly bool Modelled;

        public WeaponDefinition(string id, string name, WeaponClass cls, int tier, int attack, int durability,
            WeaponMaterial material, bool anchor = false, bool modelled = false)
        {
            Id = id;
            Name = name;
            Class = cls;
            Tier = tier;
            Attack = attack;
            Durability = durability;
            Material = material;
            Anchor = anchor;
            Modelled = modelled;
        }

        public bool IsMetal => Material == WeaponMaterial.Metal || Material == WeaponMaterial.Ancient;
        public bool IsWood => Material == WeaponMaterial.Wood;
        /// <summary>It has an edge: every sword, axe and lance. Sticks and logs only knock.</summary>
        public bool Cuts => Class == WeaponClass.Spear || Tier > 0 && (Class == WeaponClass.OneHanded || Class == WeaponClass.TwoHanded);

        /// <summary>
        /// Hands it takes to wield: one for a one-handed weapon or a shield, two for the rest. The bow is drawn from the
        /// back for each shot and put back, so it takes none of the two places.
        /// </summary>
        public int Hands => Class == WeaponClass.OneHanded || Class == WeaponClass.Shield ? 1 : Class == WeaponClass.Bow ? 0 : 2;

        /// <summary>What takes both hands is carried on the back; the rest hangs from the hips.</summary>
        public bool OnBack => Class is WeaponClass.TwoHanded or WeaponClass.Spear or WeaponClass.Staff;

        /// <summary>It only channels magic: the attack buttons land no blow with it.</summary>
        public bool Channels => Class == WeaponClass.Staff;

        public GearKind Kind => Class == WeaponClass.Bow ? GearKind.Bow : Class == WeaponClass.Shield ? GearKind.Shield : GearKind.Weapon;

        public int ComboHits => Class == WeaponClass.TwoHanded ? 3 : Class == WeaponClass.Spear ? 5 : 4;
        public int FlurryHits => Class == WeaponClass.TwoHanded ? 4 : Class == WeaponClass.Spear ? 9 : 7;
    }

    public struct HitResult
    {
        public int Damage;
        public bool Broke;
        public bool Critical;
    }

    /// <summary>One weapon in the world or in the inventory: its remaining durability and modifier.</summary>
    public sealed class WeaponInstance
    {
        public const float BadlyDamagedFraction = 0.3f;
        public const float AnchorRechargeSeconds = 480f;

        public readonly WeaponDefinition Definition;
        public WeaponModifier Modifier;
        public int ModifierValue;
        /// <summary>Yellow modifiers are the stronger tier.</summary>
        public bool YellowModifier;

        public float Durability { get; private set; }
        /// <summary>Anchor weapons: seconds until usable again after running out of energy.</summary>
        public float RechargeRemaining { get; private set; }

        public WeaponInstance(WeaponDefinition definition)
        {
            Definition = definition;
            Durability = MaxDurability;
        }

        /// <summary>Attributes rolled for this item alone; null on common ones.</summary>
        public ItemTraits Traits;
        /// <summary>The anchors are the only ones of their kind; a bonus from the hardened world is a modifier, so it makes a weapon magic.</summary>
        public ItemRarity Rarity => Definition.Anchor ? ItemRarity.Unique
            : Traits?.Rarity ?? (Modifier != WeaponModifier.None ? ItemRarity.Magic : ItemRarity.Common);
        /// <summary>There is no second copy, so it never breaks: worn out, it rests like the anchors.</summary>
        public bool Unbreakable => Definition.Anchor || Traits?.Unique != null;
        private float WearFactor => Traits == null ? 1f : Math.Max(0.2f, 1f - Traits.Of(StatId.WearReduction) / 100f);
        public StatModifier Inherent => InherentTraits.Of(Definition);

        public string Name => Traits == null ? Definition.Name : Traits.Named(Definition.Name);
        public WeaponClass Class => Definition.Class;
        public GearKind Kind => Definition.Kind;

        public int Hands => Definition.Hands;

        /// <summary>Both weapon places hold something only when each of the two needs a single hand.</summary>
        public static bool Pair(WeaponInstance main, WeaponInstance second) =>
            main == null || second == null || (main.Hands == 1 && second.Hands == 1);

        public int Attack => Definition.Attack + (Modifier == WeaponModifier.AttackUp ? ModifierValue : 0);
        public int Guard => Definition.Class == WeaponClass.Shield
            ? Definition.Attack + (Modifier == WeaponModifier.ShieldGuardUp ? ModifierValue : 0)
            : 0;
        public int MaxDurability => Definition.Durability + (Modifier == WeaponModifier.DurabilityUp ? ModifierValue : 0);
        public float DurabilityNormalized => Durability / MaxDurability;
        public bool IsBroken => !Unbreakable && Durability <= 0f;
        public bool IsResting => Unbreakable && RechargeRemaining > 0f;
        public bool IsUsable => !IsBroken && !IsResting;
        public bool BadlyDamaged => !Unbreakable && Durability <= MaxDurability * BadlyDamagedFraction;
        public int Projectiles => Modifier == WeaponModifier.MultiShot ? 3 : 1;
        public float ThrowRangeMultiplier => Modifier == WeaponModifier.LongThrow ? 1.5f : 1f;

        public string ModifierText
        {
            get
            {
                switch (Modifier)
                {
                    case WeaponModifier.AttackUp: return $"Ataque +{ModifierValue}";
                    case WeaponModifier.DurabilityUp: return $"Durabilidade +{ModifierValue}";
                    case WeaponModifier.CriticalHit: return "Golpe crítico";
                    case WeaponModifier.LongThrow: return "Arremesso longo";
                    case WeaponModifier.QuickShot: return "Tiro rápido";
                    case WeaponModifier.MultiShot: return "Tiro triplo";
                    case WeaponModifier.ShieldGuardUp: return $"Guarda +{ModifierValue}";
                    default: return "";
                }
            }
        }

        /// <summary>A smith gives it back what use took away.</summary>
        public void Mend()
        {
            Durability = MaxDurability;
            RechargeRemaining = 0f;
        }

        /// <summary>
        /// One hit that connected. Consumes 1 durability; the hit that breaks the weapon deals double damage.
        /// Anchor weapons rest for 8 minutes instead of breaking.
        /// </summary>
        public HitResult Strike(float multiplier = 1f, float attackPercent = 0f, bool lastOfCombo = false)
        {
            var result = new HitResult();
            if (!IsUsable || Definition.Channels) return result;
            var m = multiplier;
            if (lastOfCombo && Modifier == WeaponModifier.CriticalHit)
            {
                m *= 2f;
                result.Critical = true;
            }

            Durability -= WearFactor;
            if (Durability <= 0f)
            {
                Durability = 0f;
                m *= DamageRules.LastHitMultiplier;
                result.Critical = true;
                if (Unbreakable) RechargeRemaining = AnchorRechargeSeconds;
                else result.Broke = true;
            }

            result.Damage = DamageRules.Dealt(Attack, m, attackPercent);
            return result;
        }

        /// <summary>Thrown at a creature: full damage (double when badly damaged) and the weapon breaks.</summary>
        public HitResult Throw(float attackPercent = 0f)
        {
            var result = new HitResult();
            if (Definition.Channels || Unbreakable || IsBroken) return result;
            var m = BadlyDamaged ? DamageRules.ThrowDamagedMultiplier : 1f;
            result.Critical = BadlyDamaged;
            result.Damage = DamageRules.Dealt(Attack, m, attackPercent);
            Durability = 0f;
            result.Broke = true;
            return result;
        }

        /// <summary>
        /// Shield block. Attacks below the guard value do no damage and cost 1 durability; stronger attacks
        /// get through by the difference and cost 2. A perfect guard costs nothing (handled by the caller).
        /// </summary>
        public int Block(int incomingAttack, out bool broke)
        {
            broke = false;
            if (!IsUsable) return incomingAttack;
            var through = Math.Max(0, incomingAttack - Guard);
            Durability -= (through > 0 ? 2f : 1f) * WearFactor;
            if (Durability <= 0f)
            {
                Durability = 0f;
                if (Unbreakable) RechargeRemaining = AnchorRechargeSeconds;
                else broke = true;
            }

            return through;
        }

        /// <summary>Shield surfing on rock: 1 durability every 3 seconds.</summary>
        public void Wear(float amount)
        {
            if (!IsUsable) return;
            Durability = Math.Max(0f, Durability - amount * WearFactor);
            if (Durability <= 0f && Unbreakable) RechargeRemaining = AnchorRechargeSeconds;
        }

        /// <summary>A saved weapon comes back as worn as it was.</summary>
        public void Worn(float durability, float recharge)
        {
            Durability = Math.Max(0f, Math.Min(MaxDurability, durability));
            RechargeRemaining = Unbreakable ? Math.Max(0f, Math.Min(AnchorRechargeSeconds, recharge)) : 0f;
        }

        public void TickRecharge(float dt)
        {
            if (RechargeRemaining <= 0f) return;
            RechargeRemaining = Math.Max(0f, RechargeRemaining - dt);
            if (RechargeRemaining <= 0f) Durability = MaxDurability;
        }
    }

    /// <summary>
    /// One weapon for each model there is: two with the same model would be the same thing under two names. What tells one sword
    /// from another is its strength, attack ≈ ×1.4 and durability ≈ ×1.25 per tier, with class multipliers; and its attributes.
    /// </summary>
    public static class WeaponCatalog
    {
        private static readonly int[] OneHandedAttack = { 4, 10, 18, 26, 36 };
        private static readonly int[] OneHandedDurability = { 8, 20, 26, 32, 40 };
        private static readonly int[] BowAttack = { 4, 8, 14, 22, 30 };
        private static readonly int[] BowDurability = { 20, 30, 40, 55, 70 };
        private static readonly int[] ShieldGuard = { 10, 20, 35, 50, 65 };
        private static readonly int[] ShieldDurability = { 10, 20, 35, 50, 70 };

        private const int Strongest = 4;

        /// <summary>The first magic weapon. No shop has it and no creature drops it.</summary>
        public static readonly WeaponDefinition MacawStaff =
            new WeaponDefinition("cajado_arara", "Cajado da Arara-azul", WeaponClass.Staff, 3, 0, 100, WeaponMaterial.Stone, modelled: true);

        /// <summary>The sword of the stone the Mapinguari guards. Only the unique item is made of it, so it is in no list of common
        /// weapons. Its numbers are those of any two-handed blade of its strength until the owner of the game chooses them.</summary>
        public static readonly WeaponDefinition SunOath =
            new WeaponDefinition("jura_de_guaraci", "Jura de Guaraci", WeaponClass.TwoHanded, 3, 39, 35, WeaponMaterial.Metal, modelled: true);

        /// <summary>Every weapon, once, at the strength the console gives it with.</summary>
        public static readonly IReadOnlyList<WeaponDefinition> All;
        /// <summary>At every strength: the ids of the saved journeys.</summary>
        private static readonly Dictionary<string, WeaponDefinition> ById = new Dictionary<string, WeaponDefinition>();

        static WeaponCatalog()
        {
            for (var tier = 0; tier <= Strongest; tier++)
            {
                var metal = tier >= 1 ? WeaponMaterial.Metal : WeaponMaterial.Wood;
                Add(new WeaponDefinition("espada_" + tier, tier == 0 ? "Galho seco" : "Espada", WeaponClass.OneHanded, tier,
                    OneHandedAttack[tier], OneHandedDurability[tier], metal));
                Add(new WeaponDefinition("montante_" + tier, tier == 0 ? "Tronco pesado" : tier == 1 ? "Machado de lenhador" : "Montante", WeaponClass.TwoHanded, tier,
                    Round(OneHandedAttack[tier] * 1.5f), Round(OneHandedDurability[tier] * 1.1f), metal));
                Add(new WeaponDefinition("lanca_" + tier, "Lança", WeaponClass.Spear, tier,
                    Round(OneHandedAttack[tier] * 0.7f), Round(OneHandedDurability[tier] * 1.3f), WeaponMaterial.Metal));
                Add(new WeaponDefinition("arco_" + tier, "Arco", WeaponClass.Bow, tier,
                    BowAttack[tier], BowDurability[tier], WeaponMaterial.Wood));
                Add(new WeaponDefinition("escudo_" + tier, "Escudo", WeaponClass.Shield, tier,
                    ShieldGuard[tier], ShieldDurability[tier], tier <= 1 ? WeaponMaterial.Wood : WeaponMaterial.Metal));
            }

            Add(MacawStaff);
            Add(SunOath);
            All = new[] { Find("espada_0"), Find("espada_1"), Find("montante_0"), Find("montante_1"), Find("montante_2"), Find("lanca_1"), Find("arco_1"), Find("escudo_1"), MacawStaff };
        }

        private static void Add(WeaponDefinition weapon) => ById[weapon.Id] = weapon;

        private static int Round(float v) => (int)Math.Round(v);

        public static WeaponDefinition Find(string id) => ById.TryGetValue(id, out var w) ? w : null;

        /// <summary>The weapon of a class at a strength (0 to 4).</summary>
        public static WeaponDefinition ForTier(WeaponClass cls, int tier)
        {
            if (cls == WeaponClass.Staff) return MacawStaff;
            tier = Math.Max(0, Math.Min(Strongest, tier));
            string prefix;
            switch (cls)
            {
                case WeaponClass.TwoHanded: prefix = "montante_"; break;
                case WeaponClass.Spear: prefix = "lanca_"; break;
                case WeaponClass.Bow: prefix = "arco_"; break;
                case WeaponClass.Shield: prefix = "escudo_"; break;
                default: prefix = "espada_"; break;
            }

            return Find(prefix + tier);
        }

        public static string ClassName(WeaponClass cls)
        {
            switch (cls)
            {
                case WeaponClass.TwoHanded: return "Duas mãos";
                case WeaponClass.Spear: return "Lança";
                case WeaponClass.Bow: return "Arco";
                case WeaponClass.Shield: return "Escudo";
                case WeaponClass.Staff: return "Cajado";
                default: return "Uma mão";
            }
        }

        /// <summary>Modifier roll for a weapon found in the world, following the reference odds.</summary>
        public static void RollModifier(WeaponInstance weapon, Random random, bool yellow)
        {
            var r = random.NextDouble();
            weapon.YellowModifier = yellow;
            switch (weapon.Class)
            {
                case WeaponClass.Shield:
                    weapon.Modifier = r < 0.5 ? WeaponModifier.DurabilityUp : WeaponModifier.ShieldGuardUp;
                    break;
                case WeaponClass.Bow:
                    weapon.Modifier = r < 0.25 ? WeaponModifier.AttackUp : r < 0.5 ? WeaponModifier.DurabilityUp
                        : r < 0.75 ? WeaponModifier.QuickShot : WeaponModifier.MultiShot;
                    break;
                default:
                    weapon.Modifier = r < 0.25 ? WeaponModifier.AttackUp : r < 0.583 ? WeaponModifier.DurabilityUp
                        : yellow ? WeaponModifier.LongThrow : WeaponModifier.CriticalHit;
                    break;
            }

            switch (weapon.Modifier)
            {
                case WeaponModifier.AttackUp: weapon.ModifierValue = yellow ? random.Next(9, 16) : random.Next(3, 9); break;
                case WeaponModifier.DurabilityUp: weapon.ModifierValue = yellow ? random.Next(11, 21) : random.Next(5, 11); break;
                case WeaponModifier.ShieldGuardUp: weapon.ModifierValue = yellow ? 20 : 10; break;
                default: weapon.ModifierValue = 0; break;
            }
        }
    }
}
