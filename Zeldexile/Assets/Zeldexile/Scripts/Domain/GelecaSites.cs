using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>A puddle of Gelecas do Aguapé: about where on the shore it is and how many they are.</summary>
    public sealed class GelecaPool
    {
        public string Id;
        /// <summary>A spot near the water. Each Geleca takes the nearest piece of shore to it.</summary>
        public float U, V;
        public int Count;
        public EnemyTier Tier;
    }

    /// <summary>
    /// The Geleca do Aguapé is water held together by daylight. It lives on the wet strip beside the lake and the
    /// streams, comes out of the ground at sunrise and seeps back into it at sunset.
    /// </summary>
    public static class GelecaSites
    {
        /// <summary>The strip beside the water where a Geleca lives (m from the water's edge).</summary>
        public const float ShoreNear = 1.2f, ShoreFar = 4.5f;
        /// <summary>A Geleca that lands its leap clings and drinks this much life a second, up to DrainTotal.</summary>
        public const float DrainPerSecond = 1f, DrainTotal = 5f;
        /// <summary>How many may cling to the same target at once. The leap of one more hurts and bounces off.</summary>
        public const int MaxClinging = 2;
        /// <summary>How far from a pool's spot its shore is looked for (m).</summary>
        public const float Search = 40f;

        private static readonly GelecaPool[] Valley =
        {
            // Lago Espelho: the cove, the western shore, the southern beach and the peninsula.
            new GelecaPool { Id = "gelecas_da_enseada", U = 628f, V = 340f, Count = 3 },
            new GelecaPool { Id = "gelecas_do_prado", U = 624f, V = 470f, Count = 2 },
            new GelecaPool { Id = "gelecas_da_praia", U = 765f, V = 274f, Count = 3 },
            new GelecaPool { Id = "gelecas_da_peninsula", U = 782f, V = 610f, Count = 2 },
            // The main stream: by the central bridge and in the backwater below the falls.
            new GelecaPool { Id = "gelecas_da_ponte", U = 470f, V = 552f, Count = 2 },
            new GelecaPool { Id = "gelecas_do_remanso", U = 350f, V = 700f, Count = 3 },
            // The stream of the woods and the river that leaves the lake.
            new GelecaPool { Id = "gelecas_das_raizes", U = 215f, V = 712f, Count = 2 },
            new GelecaPool { Id = "gelecas_da_foz", U = 900f, V = 290f, Count = 2 }
        };

        private static readonly GelecaPool[] None = new GelecaPool[0];

        public static System.Collections.Generic.IReadOnlyList<GelecaPool> Of(string region) => region == "vale_inicial" ? Valley : None;

        /// <summary>The Geleca shows itself only while the sun is up.</summary>
        public static bool IsOut(GameClock clock) => clock.IsDay;

        /// <summary>Dry, level ground on the strip beside the lake or a stream, away from falls.</summary>
        public static bool IsShore(TerrainSample s)
        {
            if (s.Water != WaterKind.None || s.Cliff > 0.25f || s.Falls > 0.2f) return false;
            var d = System.Math.Min(s.LakeDistance, s.StreamDistance);
            return d >= ShoreNear && d <= ShoreFar;
        }

        /// <summary>
        /// The <paramref name="index"/>-th free piece of shore around a pool's spot, at least <paramref name="apart"/>
        /// metres from the ones in <paramref name="taken"/>. False when the spot has no shore within reach.
        /// </summary>
        public static bool TryShore(RegionTerrain terrain, GelecaPool pool, System.Collections.Generic.IList<P2> taken, float apart, out P2 at)
        {
            // An even spiral outward: the first hits are the closest shore.
            for (var k = 0; k < 900; k++)
            {
                var r = (float)System.Math.Sqrt(k / 900.0) * Search;
                var a = k * 2.39996f;
                var u = pool.U + (float)System.Math.Sin(a) * r;
                var v = pool.V + (float)System.Math.Cos(a) * r;
                if (u < 8f || v < 8f || u > terrain.Data.sizeU - 8f || v > terrain.Data.sizeV - 8f) continue;
                if (!IsShore(terrain.Sample(u, v))) continue;
                var free = true;
                for (var i = 0; i < taken.Count && free; i++)
                {
                    var du = taken[i].u - u;
                    var dv = taken[i].v - v;
                    free = du * du + dv * dv >= apart * apart;
                }

                if (!free) continue;
                at = new P2(u, v);
                return true;
            }

            at = default;
            return false;
        }
    }
}
