using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Player
{
    /// <summary>The cells of the bag: everything carried and not in use, each thing where the player left it.</summary>
    public sealed partial class PlayerCharacter
    {
        private readonly BagLayout _bag = new BagLayout();
        private readonly List<object> _carried = new List<object>();
        /// <summary>The cell of the thing being equipped, for the one it sends back to the bag.</summary>
        private int _vacated = -1;

        /// <summary>
        /// Weapons, clothes, flasks, materials and the arrows by cell, null for an empty one. Always up to date, even after a change
        /// that raised no event.
        /// </summary>
        public IReadOnlyList<object> BagCells
        {
            get
            {
                SettleBag();
                return _bag.Cells;
            }
        }

        /// <summary>Moves a thing of the bag to a cell; what was there takes its old one.</summary>
        public bool MoveInBag(object item, int cell)
        {
            SettleBag();
            return _bag.Move(item, cell);
        }

        /// <summary>Captures that lay out every item of the game: the bag has no end.</summary>
        internal static bool Bottomless;

        /// <summary>Whether so many more things have a cell. One of a kind already carried needs none.</summary>
        public bool HasRoom(int more = 1) => Bottomless || more <= 0 || Carried() + more <= BagLayout.Size;

        public bool HasRoom(MaterialDefinition material) => Count(material) > 0 || HasRoom();

        private bool Room(int more, bool silent = false)
        {
            if (HasRoom(more)) return true;
            if (!silent) AddLog("Mochila cheia.");
            return false;
        }

        /// <summary>Lays something at the hero's feet: a gift, or what was in a chest, with no room for it in the bag.</summary>
        public void LeaveAhead(object thing, int amount = 1, float aside = 0f)
        {
            var at = transform.position + transform.forward * 1.2f + transform.right * aside;
            switch (thing)
            {
                case WeaponInstance weapon: Zeldexile.World.WeaponPickup.Spawn(weapon, at); break;
                case ArmorPiece piece: Zeldexile.World.ArmorPickup.Spawn(piece, at); break;
                case FlaskItem flask: Zeldexile.World.FlaskPickup.Spawn(flask, at); break;
                case MaterialDefinition material: Zeldexile.World.MaterialPickup.Spawn(material, at, amount); break;
            }
        }

        private void SettleBag()
        {
            Carried();
            _bag.Sync(_carried, _vacated);
            _vacated = -1;
        }

        private int Carried()
        {
            _carried.Clear();
            foreach (var kind in Pouches)
                foreach (var weapon in Gear.Items(kind))
                    if (weapon != Weapon && weapon != OffHand && weapon != Bow) _carried.Add(weapon);
            foreach (var piece in Wardrobe) _carried.Add(piece);
            foreach (var flask in Flasks) _carried.Add(flask);
            foreach (var pair in Materials) if (pair.Value > 0) _carried.Add(pair.Key);
            if (Arrows > 0) _carried.Add(ArrowPile.One);
            return _carried.Count;
        }
    }
}
