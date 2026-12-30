using System;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The way through a cleft the jungle has closed over: no road, only a line that winds between the walls and stays free
    /// of trunks, stones and tall leaves. Null in a region without such a cleft.
    /// </summary>
    public sealed class JungleWay
    {
        private const string Cleft = "grota_do_caipora";
        /// <summary>Half the width kept free (m).</summary>
        public const float Half = 0.85f;
        /// <summary>How far from the middle line the jungle belongs to the cleft.</summary>
        public const float Breadth = 24f;

        /// <summary>The middle of the cleft and the winding way along it, both from the north mouth to the south one.</summary>
        public readonly Polyline Middle, Way;
        private readonly float _west = float.MaxValue, _east = float.MinValue, _south = float.MaxValue, _north = float.MinValue;

        public static JungleWay Of(RegionTerrain terrain)
        {
            var data = terrain.Data;
            if (data.lake == null || !data.lake.sea) return null;
            foreach (var range in data.ranges)
                foreach (var cleft in range.clefts)
                    if (cleft.id == Cleft) return new JungleWay(new Polyline(cleft.points), data.seed);
            return null;
        }

        private JungleWay(Polyline middle, int seed)
        {
            Middle = middle;
            var count = (int)(middle.Length / 3f);
            var way = new P2[count + 1];
            for (var i = 0; i <= count; i++)
            {
                var s = middle.Length * i / count;
                var p = middle.At(s, out var dir);
                // From one wall towards the other, never twice the same; straight at both mouths.
                var calm = RegionMath.SmoothStep(0f, 14f, Math.Min(s, middle.Length - s));
                way[i] = p + dir.Left * (4.2f * calm * RegionMath.Fbm(s / 17f, 4.3f, seed + 7711, 2));
            }

            Way = new Polyline(way);
            foreach (var p in middle.Points)
            {
                _west = Math.Min(_west, p.u);
                _east = Math.Max(_east, p.u);
                _south = Math.Min(_south, p.v);
                _north = Math.Max(_north, p.v);
            }
        }

        /// <summary>Close enough for the way to matter.</summary>
        public bool Around(P2 p) => p.u > _west - Breadth && p.u < _east + Breadth && p.v > _south - Breadth && p.v < _north + Breadth;

        /// <summary>Distance to the middle of the way one walks.</summary>
        public float Distance(P2 p) => Way.Nearest(p, out _);

        /// <summary>0..1: inside the cleft or on its walls.</summary>
        public float Inside(P2 p) => Around(p) ? 1f - RegionMath.SmoothStep(Breadth * 0.75f, Breadth, Middle.Nearest(p, out _)) : 0f;

        /// <summary>A wide crown that hangs low would fill the whole cleft: only what lifts its leaves grows between the walls.</summary>
        public bool Weighed(P2 p, ScatterLayer layer, float scale) => layer.LowLeaves * scale > 4f && layer.LeavesFrom * scale < 5f && Inside(p) > 0.4f;

        /// <summary>Whether something set here would stand, or hang its leaves, in the way.</summary>
        /// <param name="solid">Radius of what stops the hero.</param>
        /// <param name="leaves">How far leaves at the height of the hero or of the camera reach.</param>
        public bool Closed(P2 p, float solid, float leaves)
        {
            if (!Around(p)) return false;
            var d = Distance(p);
            return solid > 0f && d < Half + solid || leaves > 0f && d < Half + leaves * 0.6f;
        }
    }
}
