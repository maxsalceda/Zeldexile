using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    public enum ValleySiteKind
    {
        TravellersRest, Market, Guardian, DawnCourt, FallenHead, WestRuin, KitchenGarden, Woodcutter, LostCart, Hives,
        Lookout, Pier, Capybaras, RisingHand, Jaguar, Well, NorthStones, DroverCamp, Harvest, PassShrine, Owl, Lamp, Signpost, Square, Encampment, Corral,
        // Mata da Juçara (SouthSites).
        GorgeRest, ForestKing, ShellMound, FishingRanch, BastiaoBoat, Shipwreck, IslandLookout, TideChapel, JungleShrine, HiddenHollow, GathererCamp, SwallowedWall, WaysideSeat, BeachedCanoe
    }

    /// <summary>A place people of the valley left something: where it stands, which way it faces and the ground it keeps.</summary>
    public sealed class ValleySite
    {
        public readonly ValleySiteKind Kind;
        public readonly float U, V, Yaw, Clearing;
        /// <summary>Stands at the edge of the lake on purpose.</summary>
        public bool Shore => Kind == ValleySiteKind.Pier || Kind == ValleySiteKind.Capybaras || Kind == ValleySiteKind.RisingHand;

        /// <summary>Set in a finished region after its land was shaped: it takes the ground as it is.</summary>
        internal bool AsFound;

        public ValleySite(ValleySiteKind kind, float u, float v, float yaw, float clearing)
        {
            Kind = kind;
            U = u;
            V = v;
            Yaw = yaw;
            Clearing = clearing;
        }
    }

    /// <summary>Statues, ruins, carts, tents and road furniture of the valley. Nothing grows over their clearings.</summary>
    public static class ValleySites
    {
        private static readonly ValleySite[] Valley =
        {
            new ValleySite(ValleySiteKind.Jaguar, 493f, 133.3f, 150f, 2f),
            new ValleySite(ValleySiteKind.Jaguar, 485f, 128.7f, 150f, 2f),
            new ValleySite(ValleySiteKind.TravellersRest, 562f, 175f, 135f, 11f),
            new ValleySite(ValleySiteKind.Market, 394f, 238f, 221f, 11f),
            new ValleySite(ValleySiteKind.KitchenGarden, 364f, 301f, 277f, 10f),
            new ValleySite(ValleySiteKind.Guardian, 447f, 486f, 102f, 5f),
            new ValleySite(ValleySiteKind.DawnCourt, 498f, 603f, 90f, 10f),
            new ValleySite(ValleySiteKind.FallenHead, 556f, 643f, 315f, 6f),
            new ValleySite(ValleySiteKind.WestRuin, 71f, 614f, 180f, 8f),
            new ValleySite(ValleySiteKind.Woodcutter, 241f, 669f, 327f, 7f),
            new ValleySite(ValleySiteKind.DroverCamp, 445f, 762f, 135f, 7f),
            new ValleySite(ValleySiteKind.Lookout, 515f, 794f, 180f, 5f),
            new ValleySite(ValleySiteKind.NorthStones, 839f, 817f, 225f, 6f),
            new ValleySite(ValleySiteKind.LostCart, 949f, 539f, 270f, 5f),
            new ValleySite(ValleySiteKind.Hives, 954f, 378f, 270f, 7f),
            new ValleySite(ValleySiteKind.Harvest, 787f, 268f, 225f, 9f),
            new ValleySite(ValleySiteKind.Well, 601f, 206f, 135f, 5f),
            new ValleySite(ValleySiteKind.PassShrine, 414f, 921f, 76f, 5f),
            new ValleySite(ValleySiteKind.Pier, 648f, 296f, 21f, 7f),
            new ValleySite(ValleySiteKind.Capybaras, 741f, 290f, 19f, 5f),
            new ValleySite(ValleySiteKind.RisingHand, 789f, 599f, 106f, 5f),

            // The square of the village: the well everybody meets at.
            new ValleySite(ValleySiteKind.Square, 372f, 214.5f, 262f, 7f),

            // Stone owls watch the turns of the roads.
            new ValleySite(ValleySiteKind.Owl, 328f, 280f, 207f, 1.8f),
            new ValleySite(ValleySiteKind.Owl, 132f, 546f, 37f, 1.8f),
            new ValleySite(ValleySiteKind.Owl, 530f, 652f, 112f, 1.8f),
            new ValleySite(ValleySiteKind.Owl, 422f, 388f, 311f, 1.8f),
            new ValleySite(ValleySiteKind.Owl, 690f, 237f, 331f, 1.8f),
            new ValleySite(ValleySiteKind.Owl, 934f, 610f, 90f, 1.8f),

            Lamp(502f, 108f, 332f), Lamp(471f, 161f, 225f), Lamp(420f, 206f, 215f), Lamp(375f, 242f, 221f), Lamp(348f, 285f, 90f),
            Lamp(386f, 349f, 306f), Lamp(474f, 525f, 287f), Lamp(490f, 560f, 119f), Lamp(530f, 632f, 292f), Lamp(936f, 291f, 274f),
            Lamp(848f, 249f, 183f), Lamp(650f, 226f, 151f), Lamp(588f, 171f, 321f), Lamp(540f, 143f, 143f), Lamp(430f, 417f, 123f),
            Lamp(209f, 372f, 229f), Lamp(162f, 606f, 110f),
            // On the way to the village, the ruins, the farm, the cave and the houses by the roads.
            Lamp(343f, 205f, 60f), Lamp(359.5f, 226f, 120f), Lamp(316f, 201.5f, 10f), Lamp(262f, 196.5f, 200f), Lamp(210f, 175.5f, 190f),
            Lamp(778f, 222f, 90f), Lamp(792f, 190f, 270f), Lamp(880.5f, 829.5f, 90f), Lamp(888.5f, 829f, 270f), Lamp(645f, 250f, 330f),
            Lamp(511f, 576f, 200f), Lamp(83f, 595f, 90f),

            Sign(355f, 260f, 268f), Sign(461f, 474f, 282f), Sign(536f, 660f, 220f), Sign(553f, 152f, 142f), Sign(897f, 764f, 225f),
            Sign(360.5f, 214f, 250f), Sign(317f, 214f, 180f), Sign(780f, 258.5f, 180f), Sign(861f, 795f, 315f), Sign(504f, 562f, 250f), Sign(73f, 588f, 40f),

            // The camp around the first fire.
            new ValleySite(ValleySiteKind.Encampment, Encampment.U, Encampment.V, 0f, 17f),
            // The pasture beside the tent of the hero.
            new ValleySite(ValleySiteKind.Corral, Corral.U, Corral.V, 0f, 9f),
            // Where the road leaves for the gorge and the forest beyond it.
            new ValleySite(ValleySiteKind.Signpost, 483.9f, 54.6f, 290f, 1.2f) { AsFound = true },
            new ValleySite(ValleySiteKind.Lamp, 474.2f, 21f, 283f, 1.2f) { AsFound = true }
        };

        private static readonly ValleySite[] None = new ValleySite[0];

        private static ValleySite Lamp(float u, float v, float yaw) => new ValleySite(ValleySiteKind.Lamp, u + 0.5f, v + 0.5f, yaw, 1.2f);
        private static ValleySite Sign(float u, float v, float yaw) => new ValleySite(ValleySiteKind.Signpost, u + 0.5f, v + 0.5f, yaw, 1.2f);

        public static IReadOnlyList<ValleySite> Of(string region) => region == "vale_inicial" ? Valley : region == RegionIds.South ? SouthSites.All : None;
    }
}
