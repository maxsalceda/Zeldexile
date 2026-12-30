using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>One of the modelled stones (Tools/Pedras, same order as ped_lista.py): reach to its farthest side and height at scale 1, in metres.</summary>
    public readonly struct ModelledStone
    {
        public readonly string Name;
        public readonly float Reach, Height;

        public ModelledStone(string name, float reach, float height)
        {
            Name = name; Reach = reach; Height = height;
        }

        /// <summary>Slabs lie along the ground; whatever stands up stays upright and goes deeper into a slope.</summary>
        public float Follow => Height < Reach * 0.75f ? 0.85f : 0.2f;
    }

    /// <summary>
    /// Outcrops: a leading stone, companions at its feet and chips that came off it, chosen for the place (broken ground, shore,
    /// woods, roadside, field). They are set after every other solid, in the room that is left, so nothing already growing moves.
    /// </summary>
    public static class StoneGroups
    {
        public static readonly ModelledStone[] Stones =
        {
            new ModelledStone("monolito_0", 2.66f, 4.73f), new ModelledStone("monolito_1", 3.02f, 4.66f), new ModelledStone("macico_0", 5.17f, 6.47f),
            new ModelledStone("trio_0", 2.67f, 2.60f), new ModelledStone("degrau_0", 3.50f, 3.65f), new ModelledStone("degrau_1", 1.89f, 4.54f),
            new ModelledStone("degrau_2", 2.83f, 4.27f), new ModelledStone("degrau_3", 2.71f, 1.22f), new ModelledStone("degrau_4", 1.77f, 1.75f),
            new ModelledStone("degrau_5", 1.56f, 1.65f), new ModelledStone("solta_0", 2.32f, 1.64f), new ModelledStone("solta_1", 2.51f, 0.88f),
            new ModelledStone("solta_2", 2.37f, 1.35f), new ModelledStone("solta_3", 0.92f, 2.03f), new ModelledStone("solta_4", 1.45f, 0.68f),
            new ModelledStone("solta_5", 1.25f, 1.83f), new ModelledStone("solta_6", 0.86f, 0.56f), new ModelledStone("solta_7", 1.15f, 0.41f),
            new ModelledStone("solta_8", 1.13f, 0.29f), new ModelledStone("solta_9", 0.63f, 0.29f), new ModelledStone("solta_10", 0.76f, 0.42f),
            new ModelledStone("solta_11", 0.57f, 0.47f), new ModelledStone("solta_12", 0.61f, 0.58f)
        };

        public const float Cell = 23f;
        /// <summary>The same leading stone is not seen twice from one spot.</summary>
        public const float Again = 60f;

        internal readonly struct Recipe
        {
            internal readonly int[] Heads, Mates, Chips;
            internal readonly float Chance, Largest;

            internal Recipe(float chance, float largest, int[] heads, int[] mates, int[] chips)
            {
                Chance = chance; Largest = largest; Heads = heads; Mates = mates; Chips = chips;
            }
        }

        private static readonly Recipe Broken = new Recipe(0.62f, 1.35f, new[] { 2, 0, 5, 1, 4, 6 }, new[] { 10, 12, 3, 8, 9 }, new[] { 16, 19, 21, 22, 20 });
        private static readonly Recipe Shore = new Recipe(0.50f, 1.1f, new[] { 7, 3, 11, 10, 6 }, new[] { 14, 11, 8, 12 }, new[] { 17, 18, 20, 16, 19 });
        private static readonly Recipe Beach = new Recipe(0.05f, 1.1f, new[] { 10, 11, 12, 14 }, new[] { 14, 11, 8, 12 }, new[] { 17, 18, 20, 16, 19 });
        private static readonly Recipe Woods = new Recipe(0.34f, 1.15f, new[] { 0, 3, 1, 10, 12 }, new[] { 15, 12, 14, 13 }, new[] { 16, 22, 17, 21 });
        private static readonly Recipe Roadside = new Recipe(0.50f, 1.15f, new[] { 13, 9, 15, 12, 8, 14 }, new[] { 14, 16, 17 }, new[] { 19, 21, 20, 22 });
        private static readonly Recipe Field = new Recipe(0.26f, 1.25f, new[] { 4, 6, 0, 7, 5, 11, 2 }, new[] { 9, 10, 8, 12 }, new[] { 16, 18, 21, 19 });

        internal static Recipe For(TerrainSample s)
        {
            var road = s.PathDistance - Scatterer.PathHalfWidth(s.PathKind);
            if (s.PathKind != PathKind.None && road < 6.5f) return Roadside;
            // A sea beach is sand: only now and then a group breaks it.
            if (s.Sand > 0.4f) return Beach;
            if (Math.Min(s.LakeDistance, s.StreamDistance) < 11f) return Shore;
            if (Math.Max(s.Rock, Math.Max(s.Crag, s.Cliff)) > 0.35f) return Broken;
            return Math.Max(s.Forest, Math.Max(s.Jungle, s.SparseForest)) > 0.45f ? Woods : Field;
        }

        /// <summary>What lives or waits at a spot the reserves do not keep: no stone lands on it.</summary>
        internal static List<(P2 at, float room)> Shy(RegionTerrain terrain)
        {
            var id = terrain.Data.id;
            var shy = new List<(P2, float)>();
            foreach (var clump in DormideiraSites.Of(id)) shy.Add((new P2(clump.U, clump.V), 7f));
            foreach (var site in HiddenSites.Of(id)) shy.Add((new P2(site.U, site.V), 8f));
            var taken = new List<P2>();
            foreach (var pool in GelecaSites.Of(id))
                for (var k = 0; k < pool.Count && GelecaSites.TryShore(terrain, pool, taken, 3f, out var at); k++) taken.Add(at);
            foreach (var flock in FlamirubuSites.Of(id))
                for (var k = 0; k < flock.Count && FlamirubuSites.TryShore(terrain, flock, taken, out var at); k++) taken.Add(at);
            foreach (var at in taken) shy.Add((at, 3.5f));
            // Where the herons and the canaries of ValleyBirds stand.
            if (id == "vale_inicial")
                foreach (var (u, v) in new[] { (752f, 293f), (632f, 331f), (790f, 604f), (757f, 737f), (391f, 233f), (780f, 262f), (497f, 600f), (356f, 296f), (497f, 148f), (945f, 535f), (468f, 446f), (566f, 164f) })
                    shy.Add((new P2(u, v), 7f));
            else if (id == RegionIds.South)
                foreach (var spot in BirdSites.South) shy.Add((new P2(spot.u, spot.v), spot.spread + 1f));
            return shy;
        }
    }
}
