using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    public enum LakeSiteKind
    {
        BellTower, Nave, Wall, Well, Altar, Column, Drum, Guardian, Head, Hand,
        RockArch, Needle, Wreck, Canoe, Quartz, Amethyst, Topaz, Spring
    }

    /// <summary>Something that stands on the bed of the lake: where, which way it faces, its size and how far it leans.</summary>
    public sealed class LakeSite
    {
        public readonly LakeSiteKind Kind;
        public readonly float U, V, Yaw, Scale, Tilt;

        public LakeSite(LakeSiteKind kind, float u, float v, float yaw, float scale = 1f, float tilt = 0f)
        {
            Kind = kind;
            U = u;
            V = v;
            Yaw = yaw;
            Scale = scale;
            Tilt = tilt;
        }

        /// <summary>Reach (m) of the ground it covers: nothing grows inside.</summary>
        public float Footprint
        {
            get
            {
                switch (Kind)
                {
                    case LakeSiteKind.BellTower: return 3.6f * Scale;
                    case LakeSiteKind.Nave: return 5.4f * Scale;
                    case LakeSiteKind.Wreck: return 4.6f * Scale;
                    case LakeSiteKind.Wall: return 2.6f * Scale;
                    case LakeSiteKind.Head: return 1.6f * Scale;
                    case LakeSiteKind.RockArch: return 3f * Scale;
                    case LakeSiteKind.Needle: return 2.2f * Scale;
                    default: return 1.2f * Scale;
                }
            }
        }
    }

    /// <summary>
    /// The bed of the Lago Espelho, place by place: the village the lake covered on the eastern plain, with its bell
    /// tower; the giant of the Ancients in the narrows; the wreck of the bargemen below the pier; needles of rock and
    /// lights of quartz down in the pit; the spring that feeds it all in the north.
    /// </summary>
    public static class LakeSites
    {
        private static readonly LakeSite[] Espelho =
        {
            // The drowned village: tower, what is left of the nave behind it, a square with its well, low walls of houses.
            new LakeSite(LakeSiteKind.BellTower, 858f, 446f, 180f, 1f, 5f),
            new LakeSite(LakeSiteKind.Nave, 853.6f, 455.5f, 90f), new LakeSite(LakeSiteKind.Nave, 862.4f, 456.5f, 270f),
            new LakeSite(LakeSiteKind.Nave, 853.6f, 465.8f, 270f, 0.96f, 4f), new LakeSite(LakeSiteKind.Altar, 858f, 471f, 180f, 1.2f),
            new LakeSite(LakeSiteKind.Well, 856f, 432f, 0f, 1.15f), new LakeSite(LakeSiteKind.Guardian, 864f, 431f, 235f, 1.05f, 7f),
            new LakeSite(LakeSiteKind.Wall, 844f, 440f, 0f, 1.25f), new LakeSite(LakeSiteKind.Wall, 840.6f, 436.6f, 90f, 1.25f),
            new LakeSite(LakeSiteKind.Wall, 872f, 440f, 14f, 1.2f), new LakeSite(LakeSiteKind.Wall, 868f, 422f, 184f, 1.3f),
            new LakeSite(LakeSiteKind.Wall, 871.6f, 418.6f, 94f, 1.3f), new LakeSite(LakeSiteKind.Wall, 848f, 420f, 172f, 1.2f),
            new LakeSite(LakeSiteKind.Wall, 844.4f, 416.6f, 82f, 1.2f), new LakeSite(LakeSiteKind.Wall, 860f, 404f, 6f, 1.15f),
            new LakeSite(LakeSiteKind.Drum, 851f, 408f, 40f, 1.2f), new LakeSite(LakeSiteKind.Drum, 866f, 452f, 210f, 1.1f),
            // The old road comes down from the southern beach between columns.
            new LakeSite(LakeSiteKind.Column, 789f, 327f, 0f, 1.1f), new LakeSite(LakeSiteKind.Column, 797f, 324f, 60f, 1.1f, 9f),
            new LakeSite(LakeSiteKind.Column, 801f, 337f, 20f, 1.15f), new LakeSite(LakeSiteKind.Drum, 809f, 334f, 120f, 1.1f),
            new LakeSite(LakeSiteKind.Column, 822f, 362f, 10f, 1.2f, 6f), new LakeSite(LakeSiteKind.Column, 829f, 357f, 40f, 1.2f),
            new LakeSite(LakeSiteKind.Column, 838f, 384f, 70f, 1.2f), new LakeSite(LakeSiteKind.Column, 845f, 380f, 0f, 1.2f, 12f),

            // The giant in the narrows: the hand that rises from the lake is not the only one.
            new LakeSite(LakeSiteKind.RockArch, 843f, 556f, 4f, 1.45f),
            new LakeSite(LakeSiteKind.Head, 847f, 603f, 165f, 3.4f), new LakeSite(LakeSiteKind.Hand, 832f, 588f, 140f, 3.0f, 10f),
            new LakeSite(LakeSiteKind.Hand, 856f, 622f, 235f, 2.4f, 16f),
            new LakeSite(LakeSiteKind.Amethyst, 836f, 602f, 0f, 1.5f), new LakeSite(LakeSiteKind.Amethyst, 858f, 607f, 80f, 1.3f),
            new LakeSite(LakeSiteKind.Quartz, 862f, 650f, 30f, 1.5f), new LakeSite(LakeSiteKind.Needle, 838f, 652f, 200f, 0.9f),

            // Below the pier.
            new LakeSite(LakeSiteKind.Wreck, 726f, 371f, 38f, 1.15f), new LakeSite(LakeSiteKind.Canoe, 676f, 324f, 70f, 1f, 24f),
            new LakeSite(LakeSiteKind.Canoe, 739f, 356f, 160f, 1f, 160f),

            // A guardian stands on the hill of the lake, her head almost at the surface.
            new LakeSite(LakeSiteKind.Guardian, 712f, 478f, 100f, 1f),

            // The pit: rock around its rim and up from its floor, and the only lights down there.
            new LakeSite(LakeSiteKind.RockArch, 751f, 424f, 96f, 0.95f), new LakeSite(LakeSiteKind.Needle, 757f, 471f, 20f, 1.25f),
            new LakeSite(LakeSiteKind.Needle, 750f, 462f, 140f, 0.85f), new LakeSite(LakeSiteKind.Needle, 834f, 456f, 80f, 1.1f),
            new LakeSite(LakeSiteKind.Needle, 838f, 415f, 250f, 1.35f), new LakeSite(LakeSiteKind.Needle, 829f, 405f, 10f, 0.8f),
            new LakeSite(LakeSiteKind.Needle, 771f, 388f, 300f, 1.15f), new LakeSite(LakeSiteKind.Needle, 790f, 494f, 170f, 1.3f),
            new LakeSite(LakeSiteKind.Needle, 803f, 452f, 60f, 1.9f), new LakeSite(LakeSiteKind.Needle, 786f, 421f, 200f, 1.6f),
            new LakeSite(LakeSiteKind.Needle, 813f, 409f, 330f, 1.45f), new LakeSite(LakeSiteKind.Needle, 794f, 414f, 110f, 0.9f),
            new LakeSite(LakeSiteKind.Quartz, 799f, 446f, 0f, 2.3f), new LakeSite(LakeSiteKind.Quartz, 790f, 426f, 70f, 1.7f),
            new LakeSite(LakeSiteKind.Quartz, 809f, 415f, 130f, 2.0f), new LakeSite(LakeSiteKind.Quartz, 782f, 446f, 200f, 1.5f),
            new LakeSite(LakeSiteKind.Quartz, 814f, 436f, 250f, 1.6f), new LakeSite(LakeSiteKind.Amethyst, 800f, 396f, 20f, 1.9f),
            new LakeSite(LakeSiteKind.Amethyst, 794f, 466f, 300f, 1.7f), new LakeSite(LakeSiteKind.Quartz, 773f, 431f, 330f, 1.3f),

            // The spring in the north, with imperial topaz around its mouths.
            new LakeSite(LakeSiteKind.Spring, 801f, 684f, 0f), new LakeSite(LakeSiteKind.Spring, 797f, 681f, 0f, 0.7f),
            new LakeSite(LakeSiteKind.Spring, 803f, 689f, 0f, 0.6f), new LakeSite(LakeSiteKind.Topaz, 806f, 681f, 40f, 1.7f),
            new LakeSite(LakeSiteKind.Topaz, 795f, 688f, 150f, 1.4f), new LakeSite(LakeSiteKind.Spring, 848f, 703f, 0f, 0.5f),
            new LakeSite(LakeSiteKind.Needle, 789f, 676f, 90f, 0.8f), new LakeSite(LakeSiteKind.Topaz, 846f, 700f, 70f, 1.1f)
        };

        private static readonly LakeSite[] None = new LakeSite[0];

        public static IReadOnlyList<LakeSite> For(string regionId) => regionId == "vale_inicial" ? Espelho : None;
    }
}
