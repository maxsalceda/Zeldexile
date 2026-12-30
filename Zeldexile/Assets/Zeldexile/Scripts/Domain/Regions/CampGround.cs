using System;

namespace Zeldexile.Domain.Regions
{
    public enum CampShape
    {
        /// <summary>A hollow with rock all around and one mouth.</summary>
        Bowl,
        /// <summary>The top of a rock with cliffs all around and one ramp.</summary>
        Mound
    }

    /// <summary>
    /// The rock that guards a goblin camp: a round floor, the wall or the drop around it and the only easy way in,
    /// which leaves the floor where the camp looks. The terrain is raised from it, and its goblins find their way by it.
    /// </summary>
    public sealed class CampGround
    {
        public CampShape Shape;
        /// <summary>Radius of the floor.</summary>
        public float Inner = 13f;
        /// <summary>Bowl: height of the wall over the floor. Mound: height of the floor over the field.</summary>
        public float Height = 7f;
        /// <summary>How far from the middle the rock reaches.</summary>
        public float Outer = 30f;
        /// <summary>Half the width of the way in, and how far from the middle it ends.</summary>
        public float GateHalf = 4f, GateEnd = 24f;
        /// <summary>Metres the floor of a bowl lies over the field.</summary>
        public float Raise;

        public float U, V, Yaw;
        /// <summary>Height of the floor above the lake, set by the terrain.</summary>
        public float Floor;

        /// <summary>The spot seen from the camp: x to the right of who looks out of the gate, z towards the gate.</summary>
        public void Local(float u, float v, out float x, out float z)
        {
            var a = Yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a), du = u - U, dv = v - V;
            x = c * du - s * dv;
            z = s * du + c * dv;
        }

        public P2 At(float x, float z)
        {
            var a = Yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new P2(U + c * x + s * z, V - s * x + c * z);
        }

        /// <summary>The ground of the camp over the land that was there, and how much of a wall it is (0..1).</summary>
        /// <param name="free">0..1 how free the spot is to carry rock (roads, brooks and houses keep their ground).</param>
        public float Shaped(P2 p, float land, float free, int seed, out float wall)
        {
            wall = 0f;
            Local(p.u, p.v, out var x, out var z);
            var r = (float)Math.Sqrt(x * x + z * z);
            if (r > Outer + 9f && !(z > 0f && z < GateEnd + 6f && Math.Abs(x) < GateHalf + 12f)) return land;
            var rough = RegionMath.Fbm(p.u / 11f, p.v / 11f, seed + 4001, 2);
            return Shape == CampShape.Bowl ? Bowl(p, land, free, seed, x, z, r, rough, ref wall) : Mound(land, x, z, r, rough, ref wall);
        }

        private float Bowl(P2 p, float land, float free, int seed, float x, float z, float r, float rough, ref float wall)
        {
            // The mouth widens a little outwards, so nobody has to thread a needle with the camera behind.
            var lane = z > 0f ? Math.Abs(x) - GateHalf - 0.12f * Math.Max(0f, z - Inner) : 99f;
            var d = Math.Min(r - Inner, lane) + 1.5f * rough;
            // The floor runs out through the mouth and comes down to the field.
            var floor = RegionMath.Lerp(Floor, land, RegionMath.SmoothStep(Inner, GateEnd, z > 0f && lane < 6f ? z : r < Inner + 2f ? 0f : z));
            var inner = RegionMath.SmoothStep(-0.4f, 0.3f, d);
            var tall = Height * (0.86f + 0.42f * RegionMath.Fbm(p.u / 17f, p.v / 17f, seed + 4003, 2));
            // Lower by the mouth: two shoulders one can climb on.
            tall *= 0.62f + 0.38f * RegionMath.SmoothStep(2f, 14f, z > 0f ? lane : 99f);
            var rise = 0.78f * RegionMath.SmoothStep(-0.5f, 3f, d) + 0.22f * RegionMath.SmoothStep(4.2f, 6.4f, d);
            var far = r + 2.5f * rough + 8f * RegionMath.Fbm(p.u / 27f, p.v / 27f, seed + 4005, 2);
            var fall = 1f - RegionMath.SmoothStep(Inner + 9f, Outer, far);
            fall = Step(fall * free, 3);
            var crest = Math.Max(land, Floor + tall * rise);
            var outside = RegionMath.Lerp(land, crest, fall);
            if (d > 0f && fall > 0.02f && (d < 7f || fall < 0.98f)) wall = 1f;
            return RegionMath.Lerp(floor, outside, inner);
        }

        private float Mound(float land, float x, float z, float r, float rough, ref float wall)
        {
            var edge = r + 1.4f * rough;
            var body = 1f - RegionMath.SmoothStep(Inner + 2.5f, Outer, edge);
            var top = RegionMath.Lerp(land, Floor, Step(body, 1));
            // A lip of broken rock along the edge, open at the ramp.
            var lip = RegionMath.SmoothStep(Inner - 1f, Inner + 1.2f, edge) * (1f - RegionMath.SmoothStep(Inner + 2.6f, Inner + 5f, edge));
            var gate = z > 0f ? 1f - RegionMath.SmoothStep(GateHalf - 0.5f, GateHalf + 2.5f, Math.Abs(x)) : 0f;
            top += (1.5f + 1.6f * rough) * lip * (1f - gate);
            if (body > 0.02f && edge > Inner + 1f) wall = 1f - gate;
            if (z <= Inner * 0.5f || z > GateEnd + 2f) return top;
            var ramp = RegionMath.Lerp(Floor, land, RegionMath.Clamp01((z - Inner + 1f) / (GateEnd - Inner + 1f)));
            var bank = 1f - RegionMath.SmoothStep(GateHalf, GateHalf + 4.5f, Math.Abs(x));
            // The ramp cuts through the rock where it stands higher and is heaped up where it is lower.
            return RegionMath.Lerp(top, ramp, bank * RegionMath.SmoothStep(Inner * 0.5f, Inner - 1f, z));
        }

        /// <summary>A slope 0..1 broken into steep steps with narrow treads.</summary>
        internal static float Step(float t, int ledges)
        {
            var k = ledges + 1;
            var i = (float)Math.Floor(t * k);
            return Math.Min(1f, (i + RegionMath.SmoothStep(0.2f, 0.72f, t * k - i)) / k);
        }

        // ------------------------------------------------------------------ the way in and out

        private bool Within(float x, float z) => x * x + z * z < (Inner + 0.5f) * (Inner + 0.5f);
        /// <summary>On the way in, or close enough for a big rock to block it.</summary>
        public bool OnWay(P2 p)
        {
            Local(p.u, p.v, out var x, out var z);
            return z > 0f && z < GateEnd + 8f && Math.Abs(x) < GateHalf + 4f;
        }

        private bool InLane(float x, float z) => z > Inner - 3f && z < GateEnd && Math.Abs(x) < GateHalf + 1.5f;

        /// <summary>
        /// Where to walk to next from one spot to another: the goal itself when nothing of the camp's rock is between
        /// them, else the mouth of the camp, its outer end or a point on the way round the rock.
        /// </summary>
        public P2 Next(P2 from, P2 to)
        {
            Local(from.u, from.v, out var fx, out var fz);
            Local(to.u, to.v, out var tx, out var tz);
            bool lane = InLane(fx, fz), inside = !lane && Within(fx, fz), toLane = InLane(tx, tz), toInside = !toLane && Within(tx, tz);
            if (inside) return toInside ? to : Math.Abs(fx) < 1.5f && fz > Inner - 4.5f && toLane ? to : At(0f, Inner - 2f);
            if (lane)
            {
                if (toLane) return to;
                if (toInside) return fz < Inner - 1f ? to : At(0f, Inner - 2f);
                return At(0f, GateEnd + 1.5f);
            }

            var next = Round(fx, fz, toInside || toLane ? At(0f, GateEnd - 1f) : to);
            // Just out of the way in and bound for a side of it: past its corner first, not back through it.
            Local(next.u, next.v, out var nx, out var nz);
            if (Math.Abs(fx) < GateHalf + 2.5f && fz >= GateEnd - 0.5f && nz < GateEnd - 0.5f && Math.Abs(nx) > GateHalf + 1.4f)
                return At(Math.Sign(nx) * (GateHalf + 4f), GateEnd + 1.5f);
            return next;
        }

        private P2 Round(float fx, float fz, P2 goal)
        {
            Local(goal.u, goal.v, out var gx, out var gz);
            float dx = gx - fx, dz = gz - fz, length = dx * dx + dz * dz;
            var t = length < 0.01f ? 0f : RegionMath.Clamp01(-(fx * dx + fz * dz) / length);
            float nx = fx + dx * t, nz = fz + dz * t;
            // Clear of the rock, or the goal is on it: straight on.
            if (nx * nx + nz * nz > Outer * Outer * 0.8f || t <= 0f || t >= 1f) return goal;
            // Round it, by the shorter side.
            var angle = Math.Atan2(fx, fz);
            var turn = Math.Atan2(gx, gz) - angle;
            while (turn > Math.PI) turn -= 2 * Math.PI;
            while (turn < -Math.PI) turn += 2 * Math.PI;
            angle += Math.Sign(turn) * Math.Min(Math.Abs(turn), 0.6);
            return At((float)Math.Sin(angle) * (Outer + 2f), (float)Math.Cos(angle) * (Outer + 2f));
        }
    }
}
