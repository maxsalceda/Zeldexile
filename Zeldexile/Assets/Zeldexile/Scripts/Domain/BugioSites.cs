namespace Zeldexile.Domain
{
    /// <summary>A band of Bugios Ruivos: where it lives in the woods and how many they are.</summary>
    public sealed class BugioTroopSite
    {
        /// <summary>Ground kept free of trees and rocks around the band's home.</summary>
        public const float Clearing = 4.5f;

        public string Id;
        public float U, V;
        /// <summary>Where the band looks, in degrees from north.</summary>
        public float Yaw;
        public int Count;
        public EnemyTier Tier;
    }

    /// <summary>
    /// The Bugio Ruivo lives in the woods, in small bands. One band keeps watch a howl away from the goblin camp of
    /// the woods: whoever is seen by it has the whole camp on their heels.
    /// </summary>
    public static class BugioSites
    {
        /// <summary>How far a howl is heard by every creature (m). The lookout band sits inside this from the camp.</summary>
        public const float Howl = 25f;

        private static readonly BugioTroopSite[] Valley =
        {
            // The lookout of the goblin camp of the woods (170, 335).
            new BugioTroopSite { Id = "vigias_do_acampamento", U = 185f, V = 347f, Yaw = 60f, Count = 2 },
            // On the trail that climbs to the western woods.
            new BugioTroopSite { Id = "bando_da_trilha", U = 150f, V = 520f, Yaw = 120f, Count = 2 },
            // By the clearing in the heart of the woods, with an older one.
            new BugioTroopSite { Id = "bando_da_clareira", U = 176f, V = 598f, Yaw = 150f, Count = 3 }
        };

        private static readonly BugioTroopSite[] None = new BugioTroopSite[0];

        public static System.Collections.Generic.IReadOnlyList<BugioTroopSite> Of(string region) => region == "vale_inicial" ? Valley : None;
    }
}
