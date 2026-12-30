using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>One thing hidden in the world for good: what it is and where. It is found once in a journey.</summary>
    public sealed class HiddenSite
    {
        /// <summary>The name it is saved under: never rename one, or saved journeys would find it again.</summary>
        public string Id;
        public string Set;
        public ArmorSlot Slot;
        /// <summary>Near where it lies, in the axes of the region; the world finds the exact stone.</summary>
        public float U, V;
        /// <summary>From how far (m, counted from the feet) a hand gets to it.</summary>
        public float Reach = 2f;
        /// <summary>Only there between dusk and dawn.</summary>
        public bool ByNight;
    }

    /// <summary>
    /// Where the Traje da Corticeira is hidden, as the owner approved it (Art/Corticeira/esconderijos-1.png). The only clue is
    /// the red petals around each piece: no map, sign, quest or villager may tell.
    /// </summary>
    public static class HiddenSites
    {
        public const string OnGuardian = "corticeira/cabeca", OnAltar = "corticeira/tronco", InHand = "corticeira/maos",
            UnderBridge = "corticeira/pernas", OnRock = "corticeira/pes";

        private static readonly HiddenSite[] Valley =
        {
            // Under water: a swimmer at the surface passes 1.3 m over it.
            new HiddenSite { Id = OnGuardian, Set = "corticeira", Slot = ArmorSlot.Head, U = 712f, V = 478f, Reach = 1.1f },
            new HiddenSite { Id = OnAltar, Set = "corticeira", Slot = ArmorSlot.Body, U = 71f, V = 614f, Reach = 2.2f, ByNight = true },
            // Out of reach of whoever only wades to its foot.
            new HiddenSite { Id = InHand, Set = "corticeira", Slot = ArmorSlot.Hands, U = 797f, V = 597f, Reach = 1.7f },
            new HiddenSite { Id = UnderBridge, Set = "corticeira", Slot = ArmorSlot.Legs, U = 918.8f, V = 258.9f },
            new HiddenSite { Id = OnRock, Set = "corticeira", Slot = ArmorSlot.Feet, U = 574.6f, V = 699.8f }
        };

        private static readonly HiddenSite[] None = new HiddenSite[0];

        public static IReadOnlyList<HiddenSite> Of(string region) => region == "vale_inicial" ? Valley : None;
    }
}
