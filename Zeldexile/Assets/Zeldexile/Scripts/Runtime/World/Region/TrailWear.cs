using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The real edges of the rendered roads, queried only when a grass cell is generated.
    /// A 2.5 m terrain sample can be outside a narrow path even with its nearest grass
    /// root in the middle. Keep the two widths of every ribbon row instead.
    /// </summary>
    public sealed class TrailWear : MonoBehaviour
    {
        private const float Cell = 4f;
        private const float Fringe = 0.73f;

        internal readonly struct Row
        {
            public readonly P2 Center, Left;
            public readonly float RightWidth, LeftWidth;

            public Row(P2 center, P2 left, P2 right)
            {
                Center = center;
                Left = (left - center).Normalized;
                LeftWidth = P2.Distance(left, center);
                RightWidth = P2.Distance(right, center);
            }
        }

        /// <summary>What the roads tell about their edges, before there is a scene to hold it.</summary>
        internal sealed class Ledger
        {
            private readonly Dictionary<(int, int), List<Row>> _rows = new();
            /// <summary>Tufts that hold the crown and the banks of the roads: region position and size (0.5..1).</summary>
            internal readonly List<Vector3> Sprigs = new List<Vector3>();

            internal bool Near(float u, float v, out List<Row> rows) => _rows.TryGetValue((Bucket(u), Bucket(v)), out rows);

            internal void Add(P2 center, P2 left, P2 right)
            {
                var row = new Row(center, left, right);
                var reach = Mathf.Max(row.LeftWidth, row.RightWidth) + Fringe;
                for (var v = Bucket(center.v - reach); v <= Bucket(center.v + reach); v++)
                for (var u = Bucket(center.u - reach); u <= Bucket(center.u + reach); u++)
                {
                    if (!_rows.TryGetValue((u, v), out var rows)) _rows.Add((u, v), rows = new List<Row>());
                    rows.Add(row);
                }
            }
        }

        internal Ledger Edges = new Ledger();
        /// <summary>The joined earth of all the paths: the rows alone do not know the corners where two of them meet.</summary>
        internal RoadMap Map;
        internal List<Vector3> Sprigs => Edges.Sprigs;

        private static int Bucket(float x) => Mathf.FloorToInt(x / Cell);

        internal float Coverage(HeightField field, float u, float v)
        {
            var p = new P2(u, v);
            var edge = CampEdge(field, p);
            if (Edges.Near(u, v, out var rows))
            {
                foreach (var row in rows)
                {
                    var delta = p - row.Center;
                    var radius = P2.Dot(delta, row.Left) > 0f ? row.LeftWidth : row.RightWidth;
                    var sq = P2.Dot(delta, delta);
                    if (sq < (radius - 0.10f) * (radius - 0.10f)) return 1f;
                    if (sq < (radius + Fringe) * (radius + Fringe))
                        edge = Mathf.Min(edge, Mathf.Sqrt(sq) - radius);
                }
            }

            if (Map != null)
            {
                var across = Map.At(u, v, out var meet);
                if (across < 1.6f && meet > 0.02f) edge = Mathf.Min(edge, (across - 1f) * 1.35f);
            }

            if (edge >= Fringe) return 0f;
            // Short tufts in the compact verge, taller stands as the meadow recovers.
            edge += RegionMath.Noise(u * 1.1f, v * 1.1f, field.Data.seed + 1021) * 0.24f;
            return 1f - RegionMath.SmoothStep(-0.14f, Fringe, edge);
        }

        internal static P2 Hearth(HeightField field) =>
            new P2(field.Data.spawn.u + 7f, field.Data.spawn.v + 6f);

        // Signed distance in metres. Include the shelter, the log seats, the traffic
        // from the road and the place where the cook walks around the pot.
        internal static float CampEdge(HeightField field, P2 p)
        {
            // Only the valley has the camp of the entrance and the corral beside it.
            if (field.Data.id != "vale_inicial") return 4f;
            var d = p - Hearth(field);
            var corral = Corral.GroundEdge(p);
            if (d.u < CampWest || d.u > CampEast || d.v < CampSouth || d.v > CampNorth) return corral;
            var hearth = new P2(d.u * 0.90f, d.v).Length - 3.22f;
            var shelter = ShelterEdge(d) - 0.26f;
            var entry = RegionMath.SegmentDistance(d, new P2(-5.72f, -5.15f), new P2(-1.8f, -0.8f), out _) - 1.25f;
            var stores = RegionMath.SegmentDistance(d, new P2(-1.22f, 2.95f), new P2(2.15f, 2.55f), out _) - 1.07f;
            var edge = Mathf.Min(Mathf.Min(hearth, shelter), Mathf.Min(entry, stores));
            return Mathf.Min(corral, Mathf.Min(edge, YardEdge(d)));
        }

        /// <summary>The reach of the camp around its fire (m).</summary>
        internal const float CampWest = -13.4f, CampEast = 13.1f, CampSouth = -15.4f, CampNorth = 18.4f;

        // The paths between the pieces of the camp and the ground worn around each.
        private static float YardEdge(P2 d)
        {
            var edge = 4f;
            foreach (var (e0, n0, e1, n1, half) in Encampment.Trodden)
                edge = Mathf.Min(edge, RegionMath.SegmentDistance(d, new P2(e0, n0), new P2(e1, n1), out _) - half);
            foreach (var (piece, right, front, halfX, halfZ) in Encampment.Yards)
            {
                var (east, north) = piece.Out(right, front);
                var a = piece.Yaw * Mathf.Deg2Rad;
                float x = d.u - east, z = d.v - north, c = Mathf.Cos(a), s = Mathf.Sin(a);
                // Rounded: nothing trodden by feet has corners.
                float along = Mathf.Abs(c * x - s * z) - halfX * 0.45f, deep = Mathf.Abs(s * x + c * z) - halfZ * 0.45f;
                float out1 = Mathf.Sqrt(Mathf.Max(0f, along) * Mathf.Max(0f, along) + Mathf.Max(0f, deep) * Mathf.Max(0f, deep)) + Mathf.Min(0f, Mathf.Max(along, deep));
                edge = Mathf.Min(edge, out1 - Mathf.Min(halfX, halfZ) * 0.55f);
            }
            return edge;
        }

        private static float ShelterEdge(P2 d)
        {
            var tent = d - new P2(2.65f, 3.84f);
            var across = Mathf.Abs(tent.u - tent.v) * 0.7071f - 1.76f;
            var along = Mathf.Abs(tent.u + tent.v) * 0.7071f - 1.21f;
            return Mathf.Max(across, along);
        }

        internal static float CampShade(P2 local)
        {
            var shade = Mathf.Lerp(0.80f, 1f, RegionMath.SmoothStep(-0.64f, 0.48f, ShelterEdge(local)));
            foreach (var (du, dv, yaw) in CampfireLook.Seats)
            {
                var half = new P2(Mathf.Cos(yaw * Mathf.Deg2Rad), -Mathf.Sin(yaw * Mathf.Deg2Rad)) * 1.08f;
                var seat = new P2(du, dv);
                var distance = RegionMath.SegmentDistance(local, seat - half, seat + half, out _);
                shade *= Mathf.Lerp(0.54f, 1f, RegionMath.SmoothStep(0.10f, 0.69f, distance));
            }
            return shade;
        }
    }
}
