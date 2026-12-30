using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    // Which layers each region plants. The valley's list never changes; a region by the sea adds the thick undergrowth of
    // the rain forest and the plants of the sand, and keeps the woods off the beach.
    public static partial class ScatterCatalog
    {
        /// <summary>What grows and lies in a region.</summary>
        public static ScatterLayer[] Of(RegionData data)
        {
            if (data.lake == null || !data.lake.sea) return Default();
            var all = new List<ScatterLayer>();
            foreach (var layer in Default())
            {
                // After the trees, before what lies on the forest floor.
                if (layer.Id == Log) all.AddRange(Rainforest());
                if (layer.Id == Outcrop) all.AddRange(Coast());
                SettleByTheSea(layer);
                SettleInTheRainforest(layer);
                if (!OnSand(layer.Id))
                {
                    var density = layer.Density;
                    layer.Density = (s, normalY) => s.Sand >= 1f ? 0f : density(s, normalY) * (1f - s.Sand) * BehindTheDune(layer.Id, s);
                }

                all.Add(layer);
            }

            return all.ToArray();
        }

        /// <summary>The layers of the valley that also stand on a sea beach.</summary>
        private static bool OnSand(string layer) => layer == CoconutPalm || layer == CashewTree || layer == Pebble || layer == Outcrop || IsStone(layer);
    }
}
