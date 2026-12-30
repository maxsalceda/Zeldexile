using System;
using System.Collections.Generic;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>A clump of Dormideiras-bravas: about where it grows and how many plants it has.</summary>
    public sealed class DormideiraClump
    {
        public string Id;
        /// <summary>A damp or shaded spot. Each plant takes the nearest free piece of ground to it.</summary>
        public float U, V;
        public int Count;
    }

    /// <summary>
    /// The Dormideira-brava, a plant that eats meat. It is nobody's enemy: it never leaves its place, hunts nothing and
    /// carries nothing. It turns to whoever comes near, and bites only who comes within reach of its neck. Struck, it
    /// folds up like the dormideira of the roadside and leaves everybody alone for a while.
    /// </summary>
    public static class DormideiraSites
    {
        /// <summary>Attack of a bite, before armor.</summary>
        public const int Bite = 4;
        /// <summary>It turns to who is this close (m from its foot), and bites who is this close, for a plant of size 1.</summary>
        public const float Notice = 3.2f, Reach = 1.35f;
        /// <summary>It draws back, jaws wide, this long before it bites (s): the time there is to step away.</summary>
        public const float CoilSeconds = 0.42f;
        public const float LungeSeconds = 0.10f, HoldSeconds = 0.30f, ChewSeconds = 1.9f, MissSeconds = 0.8f;
        /// <summary>How long it stays folded after a blow or a perfect guard (s).</summary>
        public const float FoldSeconds = 7f;
        /// <summary>Two plants never bite at the same moment (s).</summary>
        public const float Turn = 0.9f;
        /// <summary>Kept from the middle of a road (m): nobody is bitten for keeping to it.</summary>
        public const float PathRoom = 5f;
        /// <summary>Room between two plants of a clump, and how far from its spot ground is looked for (m).</summary>
        public const float Apart = 1.9f, Search = 16f;

        private static readonly DormideiraClump[] Valley =
        {
            // The south: the flowering grove east of the entrance and the small wood after it.
            new DormideiraClump { Id = "dormideiras_da_florada", U = 598f, V = 110f, Count = 2 },
            new DormideiraClump { Id = "dormideiras_do_capao", U = 694f, V = 108f, Count = 3 },
            // By the lake and the streams.
            new DormideiraClump { Id = "dormideiras_da_foz", U = 588f, V = 438f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_do_buritizal", U = 642f, V = 518f, Count = 2 },
            new DormideiraClump { Id = "dormideiras_da_peninsula", U = 768f, V = 604f, Count = 2 },
            new DormideiraClump { Id = "dormideiras_do_riacho", U = 424f, V = 624f, Count = 2 },
            new DormideiraClump { Id = "dormideiras_da_cachoeira", U = 322f, V = 757f, Count = 3 },
            // In the shade of the old woods.
            new DormideiraClump { Id = "dormideiras_da_mata_velha", U = 126f, V = 648f, Count = 4 },
            new DormideiraClump { Id = "dormideiras_das_raizes", U = 208f, V = 730f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_da_encosta", U = 332f, V = 858f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_do_sudoeste", U = 62f, V = 246f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_da_margem", U = 748f, V = 836f, Count = 4 }
        };

        // Mata da Juçara: in the shade, by the brooks and at the feet of the hills.
        private static readonly DormideiraClump[] South =
        {
            new DormideiraClump { Id = "dormideiras_da_saida", U = 218f, V = 1292f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_do_alto_rio", U = 684f, V = 1096f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_do_jucaral", U = 292f, V = 962f, Count = 4 },
            new DormideiraClump { Id = "dormideiras_do_miolo", U = 566f, V = 884f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_do_corrego", U = 382f, V = 742f, Count = 4 },
            new DormideiraClump { Id = "dormideiras_da_varzea", U = 716f, V = 626f, Count = 3 },
            new DormideiraClump { Id = "dormideiras_do_sul", U = 332f, V = 556f, Count = 3 }
        };

        private static readonly DormideiraClump[] None = new DormideiraClump[0];

        public static IReadOnlyList<DormideiraClump> Of(string region) => region == "vale_inicial" ? Valley : region == RegionIds.South ? South : None;

        /// <summary>Dry soil away from the roads, the falls and the rock.</summary>
        public static bool CanGrow(TerrainSample s) =>
            s.Water == WaterKind.None && s.Path < 0.05f && s.PathDistance >= PathRoom && s.Cliff < 0.2f && s.Falls < 0.4f && s.Beach < 0.4f &&
            Math.Min(s.LakeDistance, s.StreamDistance) >= 0.8f;

        /// <summary>
        /// The next free piece of ground of a clump, off everybody's yards (<paramref name="reserved"/>), level enough, and
        /// where <paramref name="blocked"/> finds no trunk or stone. False when there is none within reach of the spot.
        /// </summary>
        public static bool TrySpot(RegionTerrain terrain, DormideiraClump clump, IReadOnlyList<Scatterer.Reserve> reserved, IReadOnlyList<P2> taken,
            Func<float, float, bool> blocked, out P2 at)
        {
            for (var k = 0; k < 700; k++)
            {
                var r = (float)Math.Sqrt(k / 700.0) * Search;
                var a = k * 2.39996f;
                var u = clump.U + (float)Math.Sin(a) * r;
                var v = clump.V + (float)Math.Cos(a) * r;
                if (u < 8f || v < 8f || u > terrain.Data.sizeU - 8f || v > terrain.Data.sizeV - 8f) continue;
                var free = true;
                for (var i = 0; i < taken.Count && free; i++) free = Far(taken[i].u - u, taken[i].v - v, Apart);
                for (var i = 0; i < reserved.Count && free; i++) free = reserved[i].Sky || Far(reserved[i].Center.u - u, reserved[i].Center.v - v, reserved[i].Radius + 2.5f);
                if (!free || !CanGrow(terrain.Sample(u, v))) continue;
                if (Math.Abs(terrain.Sample(u + 0.7f, v).H - terrain.Sample(u - 0.7f, v).H) > 0.45f || Math.Abs(terrain.Sample(u, v + 0.7f).H - terrain.Sample(u, v - 0.7f).H) > 0.45f) continue;
                if (blocked != null && blocked(u, v)) continue;
                at = new P2(u, v);
                return true;
            }

            at = default;
            return false;
        }

        private static bool Far(float du, float dv, float room) => du * du + dv * dv >= room * room;
    }
}
