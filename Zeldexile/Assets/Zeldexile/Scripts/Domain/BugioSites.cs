namespace Zeldexile.Domain
{
    /// <summary>A band of Bugios Ruivos: where it lives in the woods and how many they are.</summary>
    public sealed class BugioTroopSite
    {
        /// <summary>The training ground: free of trees and rocks, with the closed woods all around it.</summary>
        public const float Clearing = 6.5f;

        public string Id;
        public float U, V;
        /// <summary>Where the band looks, in degrees from north.</summary>
        public float Yaw;
        public int Count;
        public EnemyTier Tier;
        /// <summary>How far the howl of this band is heard (m).</summary>
        public float Howl = BugioSites.Howl;
    }

    /// <summary>
    /// The Bugio Ruivo lives in the thick of the woods, in small bands, each around a trodden clearing where it trains with
    /// the staff. One band keeps watch a howl away from the goblin camp of the woods, over the mouth of its canyon:
    /// whoever is seen by it has the whole camp on their heels.
    /// </summary>
    public static class BugioSites
    {
        /// <summary>How far a howl is heard by every creature (m). The lookouts howl over the canyon, and it carries further.</summary>
        public const float Howl = 25f;

        private static readonly BugioTroopSite[] Valley =
        {
            // The lookout of the goblin camp of the woods (170, 335).
            new BugioTroopSite { Id = "vigias_do_acampamento", U = 224f, V = 369f, Yaw = 215f, Count = 2, Howl = 70f },
            // In the old woods, a few steps from the trail that crosses them.
            new BugioTroopSite { Id = "bando_da_trilha", U = 177f, V = 538f, Yaw = 270f, Count = 2 },
            // In the heart of the same woods, with an older one.
            new BugioTroopSite { Id = "bando_da_clareira", U = 160f, V = 632f, Yaw = 150f, Count = 3 },
            // In the woods of the northern slope.
            new BugioTroopSite { Id = "bando_da_encosta", U = 304f, V = 862f, Yaw = 170f, Count = 2 }
        };

        // Mata da Juçara: beginners by the two ways through the range, seasoned bands in the thick of the woods.
        private static readonly BugioTroopSite[] South =
        {
            // Over the southern end of the jungle cleft: whoever comes out of it is seen.
            new BugioTroopSite { Id = "vigias_da_saida", U = 233f, V = 1250f, Yaw = 305f, Count = 2, Howl = 40f },
            new BugioTroopSite { Id = "bando_do_poco", U = 754f, V = 1182f, Yaw = 260f, Count = 2 },
            // Within earshot of the road that goes round the hill.
            new BugioTroopSite { Id = "bando_da_volta", U = 338f, V = 848f, Yaw = 60f, Count = 2, Tier = EnemyTier.Blue },
            // The heart of the woods, each with an older one.
            new BugioTroopSite { Id = "bando_do_miolo", U = 679f, V = 937f, Yaw = 100f, Count = 3, Tier = EnemyTier.Blue },
            new BugioTroopSite { Id = "bando_da_mata_funda", U = 420f, V = 714f, Yaw = 250f, Count = 3, Tier = EnemyTier.Blue },
            new BugioTroopSite { Id = "bando_do_poente", U = 282f, V = 578f, Yaw = 200f, Count = 2, Tier = EnemyTier.Blue }
        };

        private static readonly BugioTroopSite[] None = new BugioTroopSite[0];

        public static System.Collections.Generic.IReadOnlyList<BugioTroopSite> Of(string region) => region == "vale_inicial" ? Valley : region == Regions.RegionIds.South ? South : None;
    }
}
