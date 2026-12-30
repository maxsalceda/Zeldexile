using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>
    /// Effects that armor and food give the character. Every one answers a pressure of the world
    /// (cold, heat, fire, shock, noise, water, walls) or shapes the way the hero fights.
    /// Percent stats are whole numbers (20 = +20%). Resistance stats are levels (1 or 2).
    /// </summary>
    public enum StatId
    {
        ColdResistance,
        HeatResistance,
        FlameGuard,
        ShockResistance,
        /// <summary>Percent less noise while moving.</summary>
        NoiseReduction,
        MoveSpeedPercent,
        ClimbSpeedPercent,
        ClimbCostReduction,
        SwimSpeedPercent,
        SwimCostReduction,
        AttackPercent,
        DefenseBonus,
        SentinelDamageReduction,
        NightSpeedPercent,
        Unfreezable,
        Fireproof,
        AncientProficiency,
        /// <summary>Points of energy shield over life.</summary>
        EnergyShield,
        /// <summary>Points of mana over the base pool.</summary>
        ManaBonus,
        /// <summary>Points of maximum life.</summary>
        LifeBonus,
        /// <summary>Points of life back for each creature defeated.</summary>
        LifeOnKill,
        /// <summary>Percent faster mana recovery.</summary>
        ManaRegen,
        /// <summary>Percent chance of a blow or an arrow dealing half as much again.</summary>
        CriticalChance,
        ArrowDamagePercent,
        /// <summary>Percent less wear on the weapon, bow or shield that carries it, and only on it.</summary>
        WearReduction,

        // Rules that only unique items bring.
        /// <summary>Blows with a weapon set creatures on fire.</summary>
        BurningBlows,
        /// <summary>Points of life back for each blow that finds a creature.</summary>
        LifeOnHit,
        /// <summary>Percent more (or less) life from the flask.</summary>
        FlaskLifePercent,
        /// <summary>Arrows beside the one the bow already shoots, for the price of one.</summary>
        ExtraArrows,
        /// <summary>Percent of a blocked blow that goes back to who gave it.</summary>
        BlockReturn,
        /// <summary>Percent of attack gained as life runs out: nothing at full life, all of it at the last point.</summary>
        LowLifeAttack,
        SprintCostReduction,
        /// <summary>Points of attack with bare hands.</summary>
        UnarmedAttack,
        /// <summary>Percent of attack with a weapon or a bow in hand.</summary>
        ArmedAttackPercent,

        // About one flask alone: they never add to the hero.
        /// <summary>Percent more (or less) given back by each sip.</summary>
        FlaskAmount,
        /// <summary>Percent faster sip.</summary>
        FlaskSpeed,
        /// <summary>Sips over the ones its kind holds.</summary>
        FlaskSips,
        /// <summary>Percent more charge from each creature defeated.</summary>
        FlaskKillCharge,
        /// <summary>Percent of a sip that comes back by itself each minute.</summary>
        FlaskSpring,
        /// <summary>Percent of speed for a moment after a sip.</summary>
        FlaskHaste,
        /// <summary>Points of defense for a moment after a sip.</summary>
        FlaskGuard
    }

    public sealed class StatBlock
    {
        private readonly Dictionary<StatId, float> _values = new Dictionary<StatId, float>();

        public float Get(StatId id) => _values.TryGetValue(id, out var v) ? v : 0f;

        public void Add(StatId id, float value) => _values[id] = Get(id) + value;

        public void Add(StatBlock other)
        {
            foreach (var pair in other._values) Add(pair.Key, pair.Value);
        }

        public void Add(StatModifier modifier)
        {
            if (modifier.Value != 0f) Add(modifier.Stat, modifier.Value);
        }

        public void Add(ItemTraits traits)
        {
            if (traits == null) return;
            foreach (var modifier in traits.Rolled)
                if (modifier.Stat != StatId.WearReduction) Add(modifier);
        }

        /// <summary>A weapon, bow or shield in use: what its type gives and what it rolled.</summary>
        public void Add(WeaponInstance weapon)
        {
            if (weapon == null) return;
            Add(weapon.Inherent);
            Add(weapon.Traits);
        }

        public void Clear() => _values.Clear();

        /// <summary>Multiplier from a percent stat: 25 → 1.25. Never below 0.1.</summary>
        public float Multiplier(StatId id) => Math.Max(0.1f, 1f + Get(id) / 100f);

        /// <summary>Cost factor from a reduction stat: 30 → 0.7. Never below 0.2.</summary>
        public float CostFactor(StatId id) => Math.Max(0.2f, 1f - Get(id) / 100f);

        public int Level(StatId id) => (int)Math.Round(Get(id));

        /// <summary>Attack percent of a blow: what always counts, what depends on the hand and what grows as life (0 to 1) runs out.</summary>
        public float AttackPercent(bool armed, float life) =>
            Get(StatId.AttackPercent) + (armed ? Get(StatId.ArmedAttackPercent) : 0f) + Get(StatId.LowLifeAttack) * (1f - Math.Max(0f, Math.Min(1f, life)));

        private static string Signed(float value) => (value < 0f ? "−" : "+") + Math.Abs(value).ToString("0");

        public static string Describe(StatId id, float value)
        {
            switch (id)
            {
                case StatId.ColdResistance: return $"Resistência ao frio nível {value:0}";
                case StatId.HeatResistance: return $"Resistência ao calor nível {value:0}";
                case StatId.FlameGuard: return $"Proteção contra chamas nível {value:0}";
                case StatId.ShockResistance: return $"Resistência a choque nível {value:0}";
                case StatId.NoiseReduction: return $"{value:0}% menos ruído";
                case StatId.MoveSpeedPercent: return $"{Signed(value)}% de velocidade";
                case StatId.ClimbSpeedPercent: return $"{Signed(value)}% de escalada";
                case StatId.ClimbCostReduction: return $"{value:0}% menos stamina ao escalar";
                case StatId.SwimSpeedPercent: return $"{Signed(value)}% de nado";
                case StatId.SwimCostReduction: return $"{value:0}% menos stamina ao nadar";
                case StatId.AttackPercent: return $"{Signed(value)}% de ataque";
                case StatId.DefenseBonus: return $"{Signed(value)} de defesa";
                case StatId.SentinelDamageReduction: return $"{value:0}% menos dano de sentinelas";
                case StatId.NightSpeedPercent: return $"{Signed(value)}% de velocidade à noite";
                case StatId.Unfreezable: return "Não congela";
                case StatId.Fireproof: return "Imune a pegar fogo";
                case StatId.AncientProficiency: return "Armas ancestrais +50% de dano e durabilidade";
                case StatId.EnergyShield: return $"{Signed(value)} de escudo de energia";
                case StatId.ManaBonus: return $"{Signed(value)} de mana";
                case StatId.LifeBonus: return $"{Signed(value)} de vida máxima";
                case StatId.LifeOnKill: return $"{Signed(value)} de vida por inimigo derrotado";
                case StatId.ManaRegen: return $"{Signed(value)}% de recuperação de mana";
                case StatId.CriticalChance: return $"{Signed(value)}% de chance de crítico";
                case StatId.ArrowDamagePercent: return $"{Signed(value)}% de dano de flecha";
                case StatId.WearReduction: return $"Desgasta {value:0}% mais devagar";
                case StatId.BurningBlows: return "Golpes com arma põem fogo";
                case StatId.LifeOnHit: return $"{Signed(value)} de vida por golpe que acerta";
                case StatId.FlaskLifePercent: return $"{Signed(value)}% de vida do frasco";
                case StatId.ExtraArrows: return $"{Signed(value)} flechas por tiro, sem gastar mais";
                case StatId.BlockReturn: return $"Devolve {value:0}% do golpe que o escudo segura";
                case StatId.LowLifeAttack: return $"Até {Signed(value)}% de ataque, quanto menos vida tiver";
                case StatId.SprintCostReduction: return $"{value:0}% menos stamina ao correr";
                case StatId.UnarmedAttack: return $"{Signed(value)} de ataque de mãos vazias";
                case StatId.ArmedAttackPercent: return $"{Signed(value)}% de ataque com arma na mão";
                case StatId.FlaskAmount: return $"Recupera {Math.Abs(value):0}% a {(value < 0f ? "menos" : "mais")}";
                case StatId.FlaskSpeed: return $"Age {value:0}% mais rápido";
                case StatId.FlaskSips: return value == 1f ? "+1 gole" : $"+{value:0} goles";
                case StatId.FlaskKillCharge: return $"{value:0}% mais carga por inimigo derrotado";
                case StatId.FlaskSpring: return $"Enche sozinho {value:0}% de um gole por minuto";
                case StatId.FlaskHaste: return $"{Signed(value)}% de velocidade por {FlaskItem.LingerSeconds:0} s após o gole";
                case StatId.FlaskGuard: return $"{Signed(value)} de defesa por {FlaskItem.LingerSeconds:0} s após o gole";
                default: return id + " " + value;
            }
        }
    }

    [Serializable]
    public struct StatModifier
    {
        public StatId Stat;
        public float Value;

        public StatModifier(StatId stat, float value)
        {
            Stat = stat;
            Value = value;
        }
    }
}
