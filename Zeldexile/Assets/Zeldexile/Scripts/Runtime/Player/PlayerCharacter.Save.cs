using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Player
{
    /// <summary>The hero of a saved journey: everything carried, worn, learned and still in the body.</summary>
    public sealed partial class PlayerCharacter
    {
        private static readonly GearKind[] Pouches = { GearKind.Weapon, GearKind.Bow, GearKind.Shield };

        internal void Save(SavedHero hero)
        {
            hero.body = Heroes.Current.Id;
            hero.hearts = Life.Containers;
            hero.vessels = Stamina.Vessels;
            hero.life = Health.Current;
            hero.temporaryLife = Health.Temporary;
            hero.mana = Mana.Current;
            hero.temporaryStamina = Stamina.Temporary;
            hero.lifeFlask = LifeFlask.Stored;
            hero.manaFlask = ManaFlask.Stored;
            hero.solares = Solares;
            hero.guizos = Guizos;
            hero.orbs = SpiritOrbs;
            hero.arrows = Arrows;

            hero.slots = new int[Pouches.Length];
            for (var i = 0; i < Pouches.Length; i++)
            {
                hero.slots[i] = Gear.Slots(Pouches[i]);
                foreach (var weapon in Gear.Items(Pouches[i]))
                {
                    if (weapon == Weapon) hero.weapon = hero.weapons.Count;
                    if (weapon == Bow) hero.bow = hero.weapons.Count;
                    if (weapon == Shield) hero.shield = hero.weapons.Count;
                    if (weapon == SecondWeapon) hero.second = hero.weapons.Count;
                    hero.weapons.Add(SavedWeapon.Of(weapon));
                }
            }

            foreach (var piece in new[] { Head, Body, Legs, Hands, Feet }) if (piece != null) hero.worn.Add(SavedArmor.Of(piece));
            foreach (var piece in Wardrobe) hero.wardrobe.Add(SavedArmor.Of(piece));
            foreach (var pair in Materials) if (pair.Value > 0) hero.materials.Add(new SavedCount(pair.Key.Id, pair.Value));
            foreach (var dish in Food) hero.food.Add(SavedDish.Of(dish));
            if (ActiveEffect != FoodEffect.None && EffectRemaining > 0f)
            {
                hero.effect = ActiveEffect.ToString();
                hero.effectLevel = ActiveEffectLevel;
                hero.effectSeconds = EffectRemaining;
            }
            hero.uniques.AddRange(UniquesFound);
            hero.kills = World.Save();
        }

        /// <summary>Replaces whatever the hero has. Things this version of the game does not know are left out.</summary>
        internal void Restore(SavedHero hero)
        {
            World.Restore(hero.kills);
            UniquesFound.Clear();
            UniquesFound.UnionWith(hero.uniques);
            while (Life.Containers < hero.hearts && Life.AddContainer()) { }
            while (Life.Containers > hero.hearts && Life.RemoveContainer()) { }
            while (Stamina.Vessels < hero.vessels && Stamina.AddVessel()) { }
            while (Stamina.Vessels > hero.vessels && Stamina.RemoveVessel()) { }
            Solares = Math.Max(0, hero.solares);
            Guizos = Math.Max(0, hero.guizos);
            SpiritOrbs = Math.Max(0, hero.orbs);
            Arrows = Math.Max(0, hero.arrows);

            for (var i = 0; i < Pouches.Length; i++) Gear.Reset(Pouches[i], i < hero.slots.Length ? hero.slots[i] : 0);
            Weapon = Bow = OffHand = null;
            for (var i = 0; i < hero.weapons.Count; i++)
            {
                var weapon = hero.weapons[i].Back();
                if (weapon == null || !Gear.TryAdd(weapon)) continue;
                if (i == hero.weapon && weapon.Kind == GearKind.Weapon) Weapon = weapon;
                if (i == hero.bow && weapon.Kind == GearKind.Bow) Bow = weapon;
                if (i == hero.shield && weapon.Kind == GearKind.Shield) OffHand = weapon;
                if (i == hero.second && i != hero.weapon && weapon.Kind == GearKind.Weapon) OffHand = weapon;
            }
            // Older journeys could hold a shield beside a two-handed weapon: it stays in the bag.
            if (!WeaponInstance.Pair(Weapon, OffHand)) OffHand = null;
            Promote();

            Head = Body = Legs = Hands = Feet = null;
            Wardrobe.Clear();
            foreach (var saved in hero.worn)
            {
                var piece = saved.Back();
                if (piece != null) Put(piece.Slot, piece);
            }
            Pack(hero.wardrobe, Wardrobe);

            Materials.Clear();
            foreach (var saved in hero.materials)
            {
                var material = MaterialCatalog.Find(saved.id);
                if (material != null && saved.count > 0) Materials[material] = Count(material) + saved.count;
            }

            Food.Clear();
            foreach (var saved in hero.food)
            {
                var dish = saved.Back();
                if (dish != null) Food.Add(dish);
            }

            var lasting = Saved.TryName(hero.effect, out FoodEffect effect) && effect != FoodEffect.None && hero.effectSeconds > 0f;
            ActiveEffect = lasting ? effect : FoodEffect.None;
            ActiveEffectLevel = lasting ? hero.effectLevel : 0;
            _effectUntil = lasting ? Time.time + hero.effectSeconds : 0f;

            // Full first, so the maximums of worn items count, and then back to what the body had.
            Recalculate(refill: true);
            Health.Restore(hero.life, hero.temporaryLife);
            Mana.Spend(Mathf.Clamp(Mana.Max - hero.mana, 0f, Mana.Max));
            if (hero.temporaryStamina > 0f) Stamina.AddTemporary(hero.temporaryStamina);
            LifeFlask.Set(hero.lifeFlask);
            ManaFlask.Set(hero.manaFlask);
            Log.Clear();
            Changed?.Invoke();
        }

        private static void Pack(List<SavedArmor> saved, List<ArmorPiece> into)
        {
            foreach (var item in saved)
            {
                var piece = item.Back();
                if (piece != null) into.Add(piece);
            }
        }
    }
}
