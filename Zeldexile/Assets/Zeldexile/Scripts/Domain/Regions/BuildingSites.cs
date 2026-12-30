using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    public enum BuildingKind
    {
        /// <summary>Walls of field stone, clay tiles, one long hall with a hearth and a loft.</summary>
        Tavern,
        /// <summary>Two floors of araucaria boards under a steep roof with carved eaves, a porch and an open hall.</summary>
        Manor,
        /// <summary>A tall barn: posts, boards, hay and an open front.</summary>
        Barn
    }

    /// <summary>A building one can walk into: where it stands, where its front door looks, and its size.</summary>
    public sealed class BuildingSite
    {
        public readonly string Id, Name;
        public readonly BuildingKind Kind;
        /// <summary>Middle of the floor; Yaw is where the front door looks, degrees clockwise from north.</summary>
        public readonly float U, V, Yaw;
        /// <summary>Outer walls: along the front and from front to back, in metres.</summary>
        public readonly float Width, Depth;
        /// <summary>Which of the looks of its kind it wears (colours, trim, furniture).</summary>
        public readonly int Look;
        /// <summary>Height of the ground it stands on; NaN takes the mean of the land, which knows nothing of the sea beside it.</summary>
        public float Ground = float.NaN;
        /// <summary>Steps, porch and eaves reach this far past the walls.</summary>
        public const float Apron = 3.2f;
        /// <summary>Ground kept free of trees and rocks around the middle.</summary>
        public float Clearing => 0.5f * (float)Math.Sqrt(Width * Width + Depth * Depth) + 3.5f;

        public BuildingSite(string id, string name, BuildingKind kind, float u, float v, float yaw, float width, float depth, int look)
        {
            Id = id; Name = name; Kind = kind; U = u; V = v; Yaw = yaw; Width = width; Depth = depth; Look = look;
        }

        /// <summary>A place of the building on the map: metres to its right and to its front.</summary>
        public P2 At(float right, float front)
        {
            var a = Yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new P2(U + c * right + s * front, V - s * right + c * front);
        }

        /// <summary>The same place seen from the building: x to its right, z to its front.</summary>
        public void Local(float u, float v, out float x, out float z)
        {
            var a = Yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            float du = u - U, dv = v - V;
            x = c * du - s * dv;
            z = s * du + c * dv;
        }
    }

    /// <summary>The taverns, manors and barns of a region.</summary>
    public static class BuildingSites
    {
        private static readonly BuildingSite[] Valley =
        {
            // The village of the orchard people, off the main road by the market.
            new BuildingSite("taberna_do_tacho", "Taberna do Tacho", BuildingKind.Tavern, 337f, 195f, 44f, 14f, 9.6f, 0),
            new BuildingSite("casao_da_jurema", "Casão da Vó Jurema", BuildingKind.Manor, 335f, 230f, 134f, 13f, 10f, 0),
            new BuildingSite("casao_dos_pomareiros", "Casão dos Pomareiros", BuildingKind.Manor, 372f, 194f, 314f, 12f, 9.6f, 1),
            // By the Central Bridge and on the way to the western pass.
            new BuildingSite("taberna_da_ponte", "Taberna da Ponte", BuildingKind.Tavern, 529f, 567f, 296f, 13f, 9.2f, 1),
            new BuildingSite("taberna_do_passo", "Taberna do Passo", BuildingKind.Tavern, 96f, 598f, 212f, 12f, 8.8f, 2),
            // Above the pier, and the farm of the southeast.
            new BuildingSite("casao_dos_barqueiros", "Casão dos Barqueiros", BuildingKind.Manor, 641f, 240f, 350f, 12f, 9.6f, 2),
            new BuildingSite("casao_da_fazenda", "Casão da Fazenda", BuildingKind.Manor, 786f, 160f, 0f, 14f, 10.4f, 3),
            new BuildingSite("paiol_da_fazenda", "Paiol da Fazenda", BuildingKind.Barn, 815f, 172f, 285f, 11f, 13f, 0)
        };

        // Mata da Juçara: the people of the boats, above the sand of the southern beach.
        private static readonly BuildingSite[] South =
        {
            new BuildingSite("rancho_da_amarra", "Rancho da Amarra", BuildingKind.Manor, 466f, 330f, 205f, 12f, 9.6f, 2) { Ground = 3.4f }
        };

        private static readonly BuildingSite[] None = new BuildingSite[0];

        public static IReadOnlyList<BuildingSite> Of(string region) => region == "vale_inicial" ? Valley : region == RegionIds.South ? South : None;
    }

    /// <summary>Ground levelled by hand: a floor, a yard, a court. Flat inside, blended into the land around it.</summary>
    public sealed class GroundPad
    {
        public readonly float U, V, Yaw, HalfX, HalfZ, Blend;
        /// <summary>0..1 how trodden the earth is.</summary>
        public readonly float Worn;
        /// <summary>Height above the lake; NaN takes the mean of the land under it.</summary>
        public float Height;
        /// <summary>0..1 how much of it is pale loose shell and sand instead of earth.</summary>
        public float Sand;
        /// <summary>Another pad, earlier in the list, whose level this one shares.</summary>
        public readonly GroundPad Upon;

        public GroundPad(float u, float v, float yaw, float halfX, float halfZ, float blend, float worn, float height = float.NaN, GroundPad upon = null)
        {
            Upon = upon;
            U = u; V = v; Yaw = yaw; HalfX = halfX; HalfZ = halfZ; Blend = blend; Worn = worn; Height = height;
        }

        /// <summary>1 on the pad, easing to 0 where the land is left alone.</summary>
        public float Weight(float u, float v)
        {
            float du = u - U, dv = v - V;
            var reach = HalfX + HalfZ + Blend;
            if (du > reach || dv > reach || du < -reach || dv < -reach) return 0f;
            var a = Yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            float x = Math.Max(0f, Math.Abs(c * du - s * dv) - HalfX), z = Math.Max(0f, Math.Abs(s * du + c * dv) - HalfZ);
            return 1f - RegionMath.SmoothStep(0f, Blend, (float)Math.Sqrt(x * x + z * z));
        }

        /// <summary>Every pad of a region: one under each building, the square of the village, the courts of the ruins.</summary>
        public static List<GroundPad> Of(string region)
        {
            var pads = new List<GroundPad>();
            if (region == "vale_inicial")
            {
                pads.Add(new GroundPad(354f, 212f, 44f, 12f, 12f, 9f, 0.62f));
                // The paved round of the village well (ValleySiteKind.Square).
                pads.Add(new GroundPad(372f, 214.5f, 262f, 6.6f, 6.2f, 6f, 0.75f));
                pads.AddRange(RuinSites.Courts);
                pads.AddRange(Encampment.Pads);
                // The doorstep of the cave, cut into the foot of the northeastern mesa.
                pads.Add(new GroundPad(LapaSite.MouthU, LapaSite.MouthV - 8f, 0f, 6.5f, 7.5f, 4f, 0.9f, LapaSite.Floor));
            }
            else if (region == RegionIds.South) pads.AddRange(SouthSites.Pads());

            // Three metres past the walls: the grid of the ground is 2.5 m wide and must be flat under every wall.
            foreach (var b in BuildingSites.Of(region))
                pads.Add(new GroundPad(b.U, b.V, b.Yaw, b.Width * 0.5f + 3f, b.Depth * 0.5f + 3.4f, 7f, 0.5f, b.Ground));
            return pads;
        }
    }

    /// <summary>The cave under the northeastern mesa: the ground above it, its mouth and the well of light in its roof.
    /// The rock itself is modelled by Tools/Caverna and read by CaveWorld.</summary>
    public static class LapaSite
    {
        public const string Region = "vale_inicial", Name = "Lapa da Mãe-d'Água";
        public const float MouthU = 885f, MouthV = 842f, Floor = 25f;
        public const float WellU = 874f, WellV = 902f;
    }

    /// <summary>The Ruins of the Seven Bells on the southwestern hill.</summary>
    public static class RuinSites
    {
        /// <summary>Middle of the main court, and where its great gate looks.</summary>
        public const float U = 141f, V = 168f, Yaw = 90f;
        public const string Name = "Ruínas dos Sete Sinos";
        /// <summary>Ground kept free of trees and rocks.</summary>
        public const float Clearing = 31f;

        internal static readonly GroundPad[] Courts = { new GroundPad(U, V, Yaw, 21f, 27f, 9f, 0.35f) };
    }
}
