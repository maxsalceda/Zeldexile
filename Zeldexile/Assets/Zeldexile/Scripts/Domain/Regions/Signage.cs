using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>What the planks of a signpost say: the places around it, each in its own direction.</summary>
    public static class Signage
    {
        public struct Plank
        {
            public string Name;
            /// <summary>Degrees clockwise from north.</summary>
            public float Bearing;
            /// <summary>Metres in a straight line.</summary>
            public float Distance;

            public string Direction => Winds[(int)Math.Round(Bearing / 45f) % 8];
            public override string ToString() => $"{Direction}: {Name}, {Math.Round(Distance / 10f) * 10f:0} m";
        }

        private static readonly string[] Winds = { "Norte", "Nordeste", "Leste", "Sudeste", "Sul", "Sudoeste", "Oeste", "Noroeste" };
        /// <summary>Closer than this one already sees the place; two planks never point almost the same way.</summary>
        private const float Nearest = 24f, Apart = 42f;

        /// <summary>The nearest places of a region around a point, at most <paramref name="most"/>, spread over the horizon.</summary>
        public static List<Plank> At(RegionData region, float u, float v, int most = 4)
        {
            var all = new List<Plank>();
            void Add(string name, float pu, float pv)
            {
                float du = pu - u, dv = pv - v;
                var bearing = (float)(Math.Atan2(du, dv) * 180.0 / Math.PI);
                all.Add(new Plank { Name = name, Bearing = bearing < 0f ? bearing + 360f : bearing, Distance = (float)Math.Sqrt(du * du + dv * dv) });
            }

            foreach (var mark in region.landmarks) Add(mark.name, mark.u, mark.v);
            foreach (var poi in region.pois)
                if (Known(poi.kind)) Add(poi.name, poi.u, poi.v);
            all.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            var planks = new List<Plank>();
            foreach (var plank in all)
            {
                if (planks.Count >= most) break;
                if (plank.Distance < Nearest || planks.Exists(p => Turn(p.Bearing, plank.Bearing) < Apart)) continue;
                planks.Add(plank);
            }
            return planks;
        }

        private static float Turn(float a, float b)
        {
            var d = Math.Abs(a - b) % 360f;
            return d > 180f ? 360f - d : d;
        }

        /// <summary>Places worth a plank; nobody nails a sign to a meadow.</summary>
        private static bool Known(string kind) =>
            kind == "mirante" || kind == "arvore_ancia" || kind == "ponte" || kind == "cachoeira" || kind == "praia" || kind == "enseada" || kind == "peninsula";
    }
}
