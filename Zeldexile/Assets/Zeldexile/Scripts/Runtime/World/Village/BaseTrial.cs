using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// Stands a base body among the people of the valley, to try clothes and movements on it: the console's "base" and the
    /// "-zxcorpobase" capture. It is a villager like any other, on the same clips, but nobody: it has no face, no words, is
    /// not talked to and is never saved.
    /// </summary>
    internal static class BaseTrial
    {
        private static readonly List<VillagerActor> Standing = new List<VillagerActor>();
        private static int _count;

        /// <summary>Null outside the valley of the people.</summary>
        internal static VillagerActor Stand(VillagerLook look, Vector3 at, float yaw, Duty duty = Duty.Stand) =>
            Stand(look.Body, look.Body == VillagerLook.Woman ? "Corpo base feminino" : "Corpo base masculino", look, at, yaw, duty);

        /// <summary>Without a look, one of the bodies of one piece, to compare with.</summary>
        internal static VillagerActor Stand(string body, string name, VillagerLook look, Vector3 at, float yaw, Duty duty = Duty.Stand)
        {
            var life = VillageLife.Current;
            var world = RegionWorld.Current;
            if (life == null || world == null) return null;
            var post = Spot(at, yaw, duty);
            var who = new VillagerDefinition("base_" + ++_count, name, "", body, 0f, null, 1f, 1.25f,
                post, new[] { new DayStop(0f, post) }, false, null, look);
            var actor = VillagerActor.Build(who, life.Paths, life.transform);
            if (actor == null) return null;
            actor.Range = 0f;
            life.People.Add(actor);
            Standing.Add(actor);
            return actor;
        }

        private static Post Spot(Vector3 at, float yaw, Duty duty, float seat = 0f)
        {
            var from = at - RegionWorld.Current.Origin;
            return Post.Here(from.x, from.z, yaw, duty, seat);
        }

        /// <summary>Gives it something else to do, there or elsewhere: it walks when it can.</summary>
        internal static void Move(VillagerActor actor, Vector3 at, float yaw, Duty duty, float seat = 0f) =>
            actor.Definition.Day[0] = new DayStop(0f, Spot(at, yaw, duty, seat));

        internal static int Clear()
        {
            var gone = 0;
            foreach (var actor in Standing)
            {
                if (actor == null) continue;
                if (VillageLife.Current != null) VillageLife.Current.People.Remove(actor);
                Object.Destroy(actor.gameObject);
                gone++;
            }

            Standing.Clear();
            return gone;
        }

        /// <summary>The sets that have a model for the shape of this body.</summary>
        internal static IEnumerable<string> Outfits(string body)
        {
            var wardrobe = HumanBase.ModelOf(body)?.Wardrobe;
            foreach (var set in ArmorCatalog.All)
                if (wardrobe != null && Outfit(body, set.Id) != null) yield return set.Id;
        }

        /// <summary>One garment a place from a set, the basic ones filling what it lacks ("basica": only those); null when it has no model.</summary>
        internal static VillagerGarment[] Outfit(string body, string set)
        {
            var hero = HumanBase.ModelOf(body)?.Wardrobe;
            if (hero == null) return null;
            var worn = new Dictionary<string, VillagerGarment>();
            var whole = false;
            if (set != "basica")
            {
                var outfit = KayaBody.Outfit(hero, set);
                if (outfit == null) return null;
                foreach (var piece in outfit.pecas)
                {
                    // High heels are for the heroes, whose feet are pitched for them.
                    if (!string.IsNullOrEmpty(piece.versao_de) || piece.salto > 0f) continue;
                    whole |= piece.inteiro;
                    if (!worn.ContainsKey(piece.lugar)) worn[piece.lugar] = new VillagerGarment(set, piece.id);
                }
            }

            foreach (var (slot, id) in new[] { (ArmorSlot.Body, KayaBody.Shirt), (ArmorSlot.Legs, KayaBody.Trousers), (ArmorSlot.Feet, KayaBody.Sandals) })
                if (!worn.ContainsKey(KayaBody.PlaceOf(slot)) && !(whole && slot != ArmorSlot.Feet)) worn[KayaBody.PlaceOf(slot)] = new VillagerGarment(null, id);
            return new List<VillagerGarment>(worn.Values).ToArray();
        }
    }
}
