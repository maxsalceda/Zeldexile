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
            hero.hair = Hairstyles.Find(Heroes.Current, _hair).Id;
            hero.hearts = Life.Containers;
            hero.vessels = Stamina.Vessels;
            hero.life = Health.Current;
            hero.temporaryLife = Health.Temporary;
            hero.mana = Mana.Current;
            hero.temporaryStamina = Stamina.Temporary;
            hero.solares = Solares;
            hero.guizos = Guizos;
            hero.orbs = SpiritOrbs;
            hero.arrows = Arrows;

            SettleBag();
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
                    hero.weaponCells.Add(_bag.IndexOf(weapon));
                }
            }

            foreach (var piece in new[] { Head, Body, Legs, Hands, Feet }) if (piece != null) hero.worn.Add(SavedArmor.Of(piece));
            foreach (var piece in Wardrobe)
            {
                hero.wardrobe.Add(SavedArmor.Of(piece));
                hero.wardrobeCells.Add(_bag.IndexOf(piece));
            }

            for (var i = 0; i < BeltPlaces; i++)
            {
                if (_belt[i] == null) continue;
                if (i == 0) hero.leftFlask = hero.flasks.Count;
                else hero.rightFlask = hero.flasks.Count;
                hero.flasks.Add(SavedFlask.Of(_belt[i]));
                hero.flaskCells.Add(-1);
            }

            foreach (var flask in Flasks)
            {
                hero.flasks.Add(SavedFlask.Of(flask));
                hero.flaskCells.Add(_bag.IndexOf(flask));
            }

            foreach (var pair in Materials)
            {
                if (pair.Value <= 0) continue;
                hero.materials.Add(new SavedCount(pair.Key.Id, pair.Value));
                hero.materialCells.Add(_bag.IndexOf(pair.Key));
            }

            hero.arrowsAt = _bag.IndexOf(ArrowPile.One);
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
            Comb(Hairstyles.Find(Heroes.Current, hero.hair));
            UniquesFound.Clear();
            // One that left the game is forgotten, so it can be found when it comes back.
            foreach (var id in hero.uniques) if (Uniques.Find(id) != null) UniquesFound.Add(id);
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
            _bag.Clear();
            _vacated = -1;
            for (var i = 0; i < hero.weapons.Count; i++)
            {
                var weapon = hero.weapons[i].Back();
                if (weapon == null || !Gear.TryAdd(weapon)) continue;
                _bag.Place(weapon, CellOf(hero.weaponCells, i));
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
            var worn = new List<ArmorPiece>();
            foreach (var saved in hero.worn) if (saved.Back() is ArmorPiece piece) worn.Add(piece);
            // Journeys from before 28/12/2026 could hold a jumpsuit in the place of the trousers, with a shirt or a coat above it:
            // the jumpsuit stays on, and whatever has no place beside it waits for the bag.
            var beside = new List<ArmorPiece>();
            foreach (var first in new[] { true, false })
                foreach (var piece in worn)
                {
                    if (piece.IsJumpsuit != first) continue;
                    if (HasPlaceFor(piece)) Put(piece.Place, piece);
                    else beside.Add(piece);
                }
            for (var i = 0; i < hero.wardrobe.Count; i++)
            {
                var piece = hero.wardrobe[i].Back();
                if (piece == null) continue;
                Wardrobe.Add(piece);
                _bag.Place(piece, CellOf(hero.wardrobeCells, i));
            }
            Wardrobe.AddRange(beside);

            RestoreFlasks(hero);

            Materials.Clear();
            for (var i = 0; i < hero.materials.Count; i++)
            {
                var saved = hero.materials[i];
                var material = MaterialCatalog.Find(saved.id);
                if (material == null || saved.count <= 0) continue;
                Materials[material] = Count(material) + saved.count;
                _bag.Place(material, CellOf(hero.materialCells, i));
            }

            if (Arrows > 0) _bag.Place(ArrowPile.One, hero.arrowsAt);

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
            Log.Clear();
            Changed?.Invoke();
        }

        private void RestoreFlasks(SavedHero hero)
        {
            Flasks.Clear();
            for (var i = 0; i < BeltPlaces; i++) _belt[i] = null;
            for (var i = 0; i < hero.flasks.Count; i++)
            {
                var flask = hero.flasks[i].Back();
                if (flask == null) continue;
                if (i == hero.leftFlask) _belt[0] = flask;
                else if (i == hero.rightFlask) _belt[1] = flask;
                else
                {
                    Flasks.Add(flask);
                    _bag.Place(flask, CellOf(hero.flaskCells, i));
                }
            }

            // Journeys from when every hero had the same two flasks.
            FlaskItem Old(FlaskDefinition kind, float stored)
            {
                var flask = new FlaskItem(kind);
                flask.Set(stored);
                return flask;
            }

            if (hero.lifeFlask >= 0f) _belt[0] = Old(FlaskCatalog.Life, hero.lifeFlask);
            if (hero.manaFlask >= 0f) _belt[1] = Old(FlaskCatalog.Mana, hero.manaFlask);
        }

        /// <summary>Journeys from before the cells were kept have none: their things line up from the first one.</summary>
        private static int CellOf(List<int> cells, int index) => cells != null && index < cells.Count ? cells[index] : -1;
    }
}
