using System.Collections.Generic;

namespace Zeldexile.Domain
{
    /// <summary>A swarm of Andirás-lume: where it haunts and how many they are.</summary>
    public sealed class AndiraHaunt
    {
        public string Id;
        public float U, V;
        /// <summary>Height above the lake where a cave is searched for its ceiling; ignored in the open.</summary>
        public float Y;
        public int Count;
        /// <summary>Lives in the cave, where it is always dark: hangs from the ceiling at any hour.</summary>
        public bool Cave;
    }

    /// <summary>
    /// The Andirá-lume, a small bat of the dark. One alone is nothing: it falls to any blow. The swarm comes in waves,
    /// all from the same side, so a raised shield stops a whole wave; the stopped ones flutter dazed in front of the
    /// shield, and one swing takes several.
    /// </summary>
    public static class AndiraSites
    {
        public const int Life = 1;
        /// <summary>Attack of each bite, before armor.</summary>
        public const int Bite = 2;
        public const int WaveSize = 6;
        /// <summary>How long the swarm gathers in front of its prey, eyes lit, before a wave (s).</summary>
        public const float GatherSeconds = 1.15f;
        public const float DazeSeconds = 2.4f, PerfectDazeSeconds = 3.6f;
        /// <summary>A bat struck down takes the ones this close with it (m).</summary>
        public const float Cleave = 0.45f;
        /// <summary>So few left give up and fly away.</summary>
        public const int Coward = 2;
        public const float Notice = 12f, Leash = 34f;

        private static readonly AndiraHaunt[] Valley =
        {
            // The Lapa da Mãe-d'Água: over the lake of the hall and over the stair.
            new AndiraHaunt { Id = "andiras_do_salao", U = 872f, V = 890f, Y = 16f, Count = 14, Cave = true },
            new AndiraHaunt { Id = "andiras_da_galeria", U = 884f, V = 862f, Y = 24f, Count = 10, Cave = true },
            // At night: outside the cave, over the ruins, in the woods, on the old trail and by the lake.
            new AndiraHaunt { Id = "andiras_da_boca", U = 872f, V = 806f, Count = 12 },
            new AndiraHaunt { Id = "andiras_dos_sinos", U = 158f, V = 168f, Count = 14 },
            new AndiraHaunt { Id = "andiras_da_mata", U = 232f, V = 455f, Count = 12 },
            new AndiraHaunt { Id = "andiras_da_trilha", U = 560f, V = 700f, Count = 12 },
            new AndiraHaunt { Id = "andiras_do_pomar", U = 545f, V = 150f, Count = 10 }
        };

        // Mata da Juçara, at night, under the closed canopy: in the jungle cleft and in the three deepest stretches.
        private static readonly AndiraHaunt[] South =
        {
            new AndiraHaunt { Id = "andiras_da_fenda", U = 194f, V = 1366f, Count = 14 },
            new AndiraHaunt { Id = "andiras_do_morro", U = 600f, V = 1064f, Count = 12 },
            new AndiraHaunt { Id = "andiras_da_mata_funda", U = 398f, V = 648f, Count = 14 },
            new AndiraHaunt { Id = "andiras_da_varzea", U = 690f, V = 640f, Count = 12 }
        };

        private static readonly AndiraHaunt[] None = new AndiraHaunt[0];

        public static IReadOnlyList<AndiraHaunt> Of(string region) => region == "vale_inicial" ? Valley : region == Regions.RegionIds.South ? South : None;

        /// <summary>In the cave it is always night; in the valley they come at sunset and leave at sunrise.</summary>
        public static bool IsOut(AndiraHaunt haunt, GameClock clock) => haunt.Cave || !clock.IsDay;

        /// <summary>Which night this is: a swarm that was destroyed is whole again on the next one.</summary>
        public static int NightOf(GameClock clock) => (int)((clock.TotalHours + 24.0 - GameClock.NightStartHour) / 24.0);
    }
}
