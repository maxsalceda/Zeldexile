using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>What people left in Mata da Juçara: along the road of the drovers, the trails of the west and the beaches.
    /// The order is the seed of each place (see Wayside): add new ones only at the end.</summary>
    public static class SouthSites
    {
        /// <summary>The hill of shells: its middle, half its flat top north-south and east-west, its height and its flanks.</summary>
        public const float MoundU = 169f, MoundV = 900f, MoundTop = 13.4f, MoundHalfV = 5f, MoundHalfU = 2.5f, MoundFlank = 15f;

        /// <summary>The open stretch of the eastern beach and the lane of clear water that leads to it from the sea.</summary>
        internal static readonly P2 OpenBeach = new P2(893f, 747f), LaneFrom = new P2(985f, 748f), LaneTo = new P2(905f, 745f);

        /// <summary>In that lane no stone lies under the water.</summary>
        public static bool InTheLane(float u, float v, float reach) => RegionMath.SegmentDistance(new P2(u, v), LaneFrom, LaneTo, out _) < 4f + reach;

        internal static readonly ValleySite[] All =
        {
            // The jaguars keep both mouths of the gorge.
            new ValleySite(ValleySiteKind.Jaguar, 463.2f, 1491f, 12f, 2f),
            new ValleySite(ValleySiteKind.Jaguar, 472.8f, 1489f, 12f, 2f),
            new ValleySite(ValleySiteKind.Jaguar, 475.7f, 1271.2f, 171f, 2f),
            new ValleySite(ValleySiteKind.Jaguar, 485f, 1272.5f, 171f, 2f),

            new ValleySite(ValleySiteKind.GorgeRest, 489.5f, 1246f, 268f, 9.5f),
            new ValleySite(ValleySiteKind.ForestKing, 251f, 867f, 0f, 8f),
            new ValleySite(ValleySiteKind.ShellMound, MoundU, MoundV, 270f, 11f),
            new ValleySite(ValleySiteKind.FishingRanch, 444f, 314f, 200f, 13f),
            new ValleySite(ValleySiteKind.BastiaoBoat, 340f, 357f, 190f, 5f),
            new ValleySite(ValleySiteKind.Shipwreck, 870f, 708f, 325f, 9f),
            new ValleySite(ValleySiteKind.IslandLookout, 558f, 244f, 180f, 6f),
            new ValleySite(ValleySiteKind.TideChapel, 797f, 412f, 170f, 14f),
            new ValleySite(ValleySiteKind.JungleShrine, 689f, 855f, 180f, 9f),
            // In a pocket of the jungle under the range: no road, no sign, no lamp.
            new ValleySite(ValleySiteKind.HiddenHollow, 150f, 1296f, 96f, 9f),
            new ValleySite(ValleySiteKind.GathererCamp, 132f, 648f, 80f, 7f),
            new ValleySite(ValleySiteKind.SwallowedWall, 161f, 574f, 78f, 7f),
            new ValleySite(ValleySiteKind.WaysideSeat, 565f, 1268.5f, 160f, 3.5f),
            new ValleySite(ValleySiteKind.BeachedCanoe, 144f, 822f, 262f, 4.5f),
            new ValleySite(ValleySiteKind.BeachedCanoe, 652f, 338f, 185f, 4.5f),

            new ValleySite(ValleySiteKind.Woodcutter, 348f, 1086f, 112f, 7f),
            new ValleySite(ValleySiteKind.PassShrine, 330.5f, 963f, 90f, 5f),
            new ValleySite(ValleySiteKind.LostCart, 547f, 579f, 288f, 5f),

            Owl(265f, 965.8f, 309f), Owl(640.9f, 804.6f, 347f), Owl(763f, 697.5f, 10f), Owl(499.6f, 456.4f, 295f), Owl(628f, 356f, 190f),

            Lamp(461.3f, 1477.3f, 101f), Lamp(485.5f, 1423.5f, 259f), Lamp(464.9f, 1372.6f, 122f), Lamp(469.1f, 1318.2f, 240f),
            Lamp(407.7f, 1175.1f, 129f), Lamp(381.4f, 1123.9f, 292f), Lamp(334.5f, 971.4f, 76f), Lamp(342.6f, 940f, 77f), Lamp(512f, 826f, 205f),
            Lamp(577.2f, 736.8f, 80f), Lamp(587.4f, 679.5f, 287f), Lamp(558.7f, 629.2f, 120f), Lamp(516.2f, 505f, 101f), Lamp(472.3f, 411.1f, 100f),
            Lamp(468.1f, 355.7f, 284f), Lamp(627.5f, 686.9f, 4f), Lamp(695.8f, 708.1f, 177f), Lamp(835.6f, 716.5f, 142f), Lamp(201.3f, 933.7f, 165f),
            Lamp(504.1f, 1229.5f, 342f),

            Sign(454.9f, 1219.7f, 139f), Sign(333.9f, 1026f, 97f), Sign(358f, 897.5f, 58f), Sign(550.2f, 796.8f, 218f), Sign(591.1f, 702.5f, 261f),
            Sign(474f, 421.9f, 115f), Sign(160.2f, 931.7f, 183f), Sign(533.5f, 344.5f, 60f)
        };

        private static ValleySite Owl(float u, float v, float yaw) => new ValleySite(ValleySiteKind.Owl, u, v, yaw, 1.8f);
        private static ValleySite Lamp(float u, float v, float yaw) => new ValleySite(ValleySiteKind.Lamp, u, v, yaw, 1.2f);
        private static ValleySite Sign(float u, float v, float yaw) => new ValleySite(ValleySiteKind.Signpost, u, v, yaw, 1.2f);

        internal static IEnumerable<GroundPad> Pads()
        {
            yield return new GroundPad(MoundU, MoundV, 90f, MoundHalfV, MoundHalfU, MoundFlank, 0f, MoundTop) { Sand = 0.96f };
            // The top of the southern point.
            yield return new GroundPad(558f, 245f, 0f, 4f, 3f, 7f, 0.4f, 30.4f);
            // The floor of the chapel, before the sand takes it.
            yield return new GroundPad(797f, 413f, 170f, 9f, 6f, 8f, 0.25f, 2.95f);
        }
    }
}
