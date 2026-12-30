using System;
using System.Collections.Generic;

namespace Zeldexile.Domain
{
    public enum FlaskShape
    {
        Round,
        Tall,
        Gourd
    }

    /// <summary>A kind of flask: what one sip gives back, how fast, and how many sips it holds.</summary>
    public sealed class FlaskDefinition
    {
        /// <summary>Written in saved journeys: never rename it.</summary>
        public readonly string Id;
        public readonly string Name;
        /// <summary>A line about what is inside.</summary>
        public readonly string Note;
        public readonly FlaskShape Shape;
        /// <summary>Share of the whole life or mana that one sip gives back; 0 when it does not touch it.</summary>
        public readonly float Life, Mana;
        public readonly float Seconds;
        public readonly int Sips;

        public FlaskDefinition(string id, string name, FlaskShape shape, float life, float mana, float seconds, int sips, string note)
        {
            Id = id; Name = name; Shape = shape; Life = life; Mana = mana; Seconds = seconds; Sips = sips; Note = note;
        }
    }

    public static class FlaskCatalog
    {
        public static readonly FlaskDefinition Life = new FlaskDefinition("frasco_vida", "Frasco de vida", FlaskShape.Round, 0.60f, 0f, 1.5f, 3,
            "O que todo viajante leva.");
        public static readonly FlaskDefinition Mana = new FlaskDefinition("frasco_mana", "Frasco de mana", FlaskShape.Round, 0f, 0.70f, 1.5f, 3,
            "Água que passou a noite na janela.");

        // Three ways of drinking: at once and little, the plain flask, or slowly and a lot.
        public static readonly IReadOnlyList<FlaskDefinition> All = new[]
        {
            Life,
            Mana,
            new FlaskDefinition("cabaca_mel", "Cabaça de mel", FlaskShape.Gourd, 0.32f, 0f, 0.4f, 5, "Mel de jataí: pouco por vez, mas na hora."),
            new FlaskDefinition("cabaca_jenipapo", "Cabaça de jenipapo", FlaskShape.Gourd, 0f, 0.38f, 0.4f, 5, "Tinge a língua de azul e desperta quem bebe."),
            new FlaskDefinition("garrafada_raizes", "Garrafada de raízes", FlaskShape.Tall, 0.95f, 0f, 6f, 2, "Amarga e forte. Cura devagar, cura quase tudo."),
            new FlaskDefinition("garrafada_luar", "Garrafada de luar", FlaskShape.Tall, 0f, 1f, 6f, 2, "Curtida três luas no sereno."),
            new FlaskDefinition("frasco_guarana", "Frasco de guaraná", FlaskShape.Round, 0.32f, 0.38f, 1.5f, 3, "Vida e mana no mesmo gole, meio de cada.")
        };

        public static FlaskDefinition Find(string id)
        {
            foreach (var one in All) if (one.Id == id) return one;
            return null;
        }
    }

    /// <summary>
    /// One flask, in use or in the bag. It fills only while in use: from defeated creatures and whole at a statue or a
    /// cooking fire, never from a shop. Its modifiers are about itself and do not add to the hero.
    /// </summary>
    public sealed class FlaskItem
    {
        public const int MaxLevel = 3;
        /// <summary>What each level adds to the amount of one sip.</summary>
        public const float LevelGrowth = 0.08f;
        /// <summary>Part of a plain flask that one defeated creature fills, whatever its number of sips.</summary>
        public const float KillPart = 1f / 6f;
        /// <summary>How long haste and guard last after a sip.</summary>
        public const float LingerSeconds = 5f;

        public readonly FlaskDefinition Definition;
        public readonly int Level;
        /// <summary>Modifiers of this flask alone; null on common ones.</summary>
        public ItemTraits Traits;

        public FlaskItem(FlaskDefinition definition, int level = 0)
        {
            Definition = definition;
            Level = Math.Max(0, Math.Min(MaxLevel, level));
            Stored = definition.Sips;
        }

        public ItemRarity Rarity => Traits?.Rarity ?? ItemRarity.Common;
        public string Name => Traits == null ? Definition.Name : Traits.Named(Definition.Name);
        private float Of(StatId stat) => Traits?.Of(stat) ?? 0f;

        public float LifeShare => Amount(Definition.Life);
        public float ManaShare => Amount(Definition.Mana);
        private float Amount(float share) => share * (1f + LevelGrowth * Level) * Math.Max(0.1f, 1f + Of(StatId.FlaskAmount) / 100f);
        public float Seconds => Definition.Seconds / (1f + Math.Max(0f, Of(StatId.FlaskSpeed)) / 100f);
        public int Sips => Definition.Sips + (int)Of(StatId.FlaskSips);
        /// <summary>Sips that one defeated creature gives back.</summary>
        public float KillGain => Definition.Sips * KillPart * (1f + Of(StatId.FlaskKillCharge) / 100f);
        public float Haste => Of(StatId.FlaskHaste);
        public float Guard => Of(StatId.FlaskGuard);
        /// <summary>The rush of the unique bottle is worth a sip by itself, even with nothing to give back.</summary>
        public bool WorthAnytime => Traits?.Unique != null && Haste > 0f;

        /// <summary>Sips inside, with the part of the next one already earned.</summary>
        public float Stored { get; private set; }
        public int Charges => (int)Math.Floor(Stored + 0.0001f);
        public bool Full => Stored >= Sips;
        public bool Active => _left > 0f;
        /// <summary>1 right after a sip, 0 when it ends.</summary>
        public float ActiveNormalized => _whole > 0f ? Math.Max(0f, _left) / _whole : 0f;
        /// <summary>The haste or the guard of the last sip still counts.</summary>
        public bool Lingers => _linger > 0f && (Haste > 0f || Guard > 0f);

        private float _left, _whole, _linger;

        public bool CanUse => Charges >= 1 && !Active;

        public bool Use()
        {
            if (!CanUse) return false;
            Stored -= 1f;
            _left = _whole = Math.Max(0.01f, Seconds);
            _linger = LingerSeconds;
            return true;
        }

        /// <summary>Advances the sip and returns the part of it to give now: all the parts of one sip add up to 1.</summary>
        public float Tick(float dt)
        {
            if (dt <= 0f) return 0f;
            _linger = Math.Max(0f, _linger - dt);
            Gain(Of(StatId.FlaskSpring) / 100f / 60f * dt);
            if (_left <= 0f) return 0f;
            var step = Math.Min(dt, _left);
            _left -= step;
            return step / _whole;
        }

        public void Gain(float sips)
        {
            if (sips > 0f && Stored < Sips) Stored = Math.Min(Sips, Stored + sips);
        }

        public void Refill() => Stored = Math.Max(Stored, Sips);

        /// <summary>Put away: whatever the last sip was still doing ends.</summary>
        public void Stop() => _left = _linger = 0f;

        /// <summary>A saved flask, with what was left in it.</summary>
        public void Set(float stored)
        {
            Stored = Math.Max(0f, Math.Min(Sips, stored));
            Stop();
        }
    }
}
