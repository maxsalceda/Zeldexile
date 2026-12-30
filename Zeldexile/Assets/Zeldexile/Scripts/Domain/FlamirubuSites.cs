using System.Collections.Generic;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>A flock of Flamirubus: about where on the shore it fishes and how many birds it has.</summary>
    public sealed class FlamirubuFlockSite
    {
        public string Id;
        /// <summary>A spot near the water. Each bird takes the nearest piece of free shore to it.</summary>
        public float U, V;
        public int Count;
        public EnemyTier Tier;
    }

    /// <summary>
    /// The Flamirubu: a flamingo with the face and the temper of a vulture. It fishes in flocks beside the lake and the
    /// streams while the sun is up; at sunset the whole flock flies off, and it lands again at sunrise.
    /// </summary>
    public static class FlamirubuSites
    {
        /// <summary>Room between two birds of a flock (m).</summary>
        public const float Apart = 2.8f;
        /// <summary>It wades, but does not swim: deeper water than this (m) stops it.</summary>
        public const float Wades = 0.5f;
        /// <summary>The flocks call each other by these numbers (see EnemyBrain.Group); camps use the lower ones.</summary>
        public const int FirstGroup = 60;

        private static readonly FlamirubuFlockSite[] Valley =
        {
            // Lago Espelho: the northern bay, the western meadow, the eastern shore and the mouth of the north stream.
            new FlamirubuFlockSite { Id = "flamirubus_da_baia", U = 716f, V = 716f, Count = 4 },
            new FlamirubuFlockSite { Id = "flamirubus_do_prado", U = 684f, V = 556f, Count = 3 },
            new FlamirubuFlockSite { Id = "flamirubus_do_leste", U = 916f, V = 444f, Count = 4 },
            new FlamirubuFlockSite { Id = "flamirubus_da_ponta", U = 860f, V = 724f, Count = 3 },
            // The streams: just east of the central bridge, the bend above the backwater and the far headwaters.
            new FlamirubuFlockSite { Id = "flamirubus_da_ponte", U = 532f, V = 508f, Count = 3 },
            new FlamirubuFlockSite { Id = "flamirubus_da_curva", U = 404f, V = 660f, Count = 3 },
            new FlamirubuFlockSite { Id = "flamirubus_da_nascente", U = 292f, V = 812f, Count = 3 }
        };

        // Mata da Juçara: where fresh water meets the sea, and along the quiet beaches.
        private static readonly FlamirubuFlockSite[] South =
        {
            new FlamirubuFlockSite { Id = "flamirubus_da_barra", U = 866f, V = 640f, Count = 5, Tier = EnemyTier.Blue },
            new FlamirubuFlockSite { Id = "flamirubus_do_sambaqui", U = 84f, V = 1016f, Count = 4 },
            new FlamirubuFlockSite { Id = "flamirubus_do_corrego", U = 276f, V = 372f, Count = 4 },
            new FlamirubuFlockSite { Id = "flamirubus_do_nascente", U = 886f, V = 930f, Count = 3 }
        };

        private static readonly FlamirubuFlockSite[] None = new FlamirubuFlockSite[0];

        public static IReadOnlyList<FlamirubuFlockSite> Of(string region) => region == "vale_inicial" ? Valley : region == RegionIds.South ? South : None;

        /// <summary>The number of the first flock of a region: no two regions share one.</summary>
        public static int FirstGroupOf(string region) => region == RegionIds.South ? 80 : FirstGroup;

        /// <summary>By day only.</summary>
        public static bool IsOut(GameClock clock) => clock.IsDay;

        /// <summary>The next free piece of shore of a flock; the strip beside the water is the Geleca's.</summary>
        public static bool TryShore(RegionTerrain terrain, FlamirubuFlockSite flock, IList<P2> taken, out P2 at) =>
            GelecaSites.TryShore(terrain, new GelecaPool { Id = flock.Id, U = flock.U, V = flock.V }, taken, Apart, out at);

        /// <summary>Whether the bird can stand there: dry land or shallow water.</summary>
        public static bool CanStand(TerrainSample s) => s.Water == WaterKind.None || s.WaterSurface - s.H <= Wades;
    }
}
