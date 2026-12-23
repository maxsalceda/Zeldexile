using System;

namespace Zeldexile.Domain.Regions
{
    /// <summary>What wears a road down.</summary>
    public enum RoadUse : byte
    {
        /// <summary>Boots and hooves only: one shallow trough, worn in the middle.</summary>
        Foot,
        /// <summary>A cart now and then: two beds with a green crown between them.</summary>
        Farm,
        /// <summary>The main road: carts every day, deep beds, pits that hold the rain.</summary>
        Cart
    }

    /// <summary>
    /// The relief of a dirt road, in metres over the ground it was opened on, measured on real unpaved roads. Wheels run
    /// 1.46 m apart (old carts and rock ruts: 1.38 to 1.52 m) and press two beds 7 to 13 cm deep, polished and pale. The
    /// earth they push aside swells into a lip on both sides of each bed; between the beds, where no wheel passes, the
    /// crown stays high, dark and loose, and grass takes it. Rain runs along the beds, so they dig deeper on a slope and
    /// open into pits. Outside, a low bank of thrown earth falls to the meadow. The outlets, the crossings and what two
    /// roads share are up to who lays the road (PathRibbonBuilder).
    ///
    /// No two carts keep to the same line. Where they nearly do, a bed is one rim wide and deep; where they spread out it
    /// opens to two or three wheels side by side, shallower, sometimes with a keel left between them; on hard ground it
    /// almost vanishes. Now and then a cart strays: a thin pair of marks leaves the beds, crosses the crown and comes back.
    /// </summary>
    public sealed class RoadProfile
    {
        /// <summary>Between the middles of the two wheel beds.</summary>
        public const float Gauge = 1.46f;
        /// <summary>The most a bed takes on either side of its middle, floor and wall.</summary>
        public const float Wall = 0.32f;
        /// <summary>How far past the top of its wall the lip of a bed dies out, and the wall of a single mark.</summary>
        public const float Lip = 0.16f, Rim = 0.12f;
        internal const float Swell = 0.019f;
        private const float StrayA = 0.056f, StrayB = 0.044f;

        public readonly RoadUse Use;
        private readonly int _seed;
        private readonly float _length;
        private readonly bool _loop;
        private readonly float _deep, _crown, _bank;

        /// <summary>Everything about the road at one distance along it. Plus is the left side of who walks it.</summary>
        public struct Section
        {
            /// <summary>Middles of the beds, in metres from the centreline. A footpath keeps its one trough in both.</summary>
            public float Plus, Minus;
            public float DeepPlus, DeepMinus;
            /// <summary>From the middle of a bed to the edges of its floor: towards the crown and towards the bank (m).</summary>
            public float InPlus, OutPlus, InMinus, OutMinus;
            /// <summary>Height of the keel the wheels left along the floor (m).</summary>
            public float KeelPlus, KeelMinus;
            /// <summary>Two carts that left the beds: how far to the side (m), how deep (m), and half the width of a rim's mark.</summary>
            public float ShiftA, ShiftB, StrayA, StrayB, Rim;
            /// <summary>On a footpath: how wide the trough is, 1 as usual.</summary>
            public float Trough;
            public float Crown, BankPlus, BankMinus;
            /// <summary>0..1: how much grass holds the crown, and how much holds the banks.</summary>
            public float Turf, Verge;
            public float S;

            public static Section Lerp(in Section a, in Section b, float t)
            {
                float L(float x, float y) => x + (y - x) * t;
                return new Section
                {
                    Plus = L(a.Plus, b.Plus), Minus = L(a.Minus, b.Minus),
                    DeepPlus = L(a.DeepPlus, b.DeepPlus), DeepMinus = L(a.DeepMinus, b.DeepMinus),
                    InPlus = L(a.InPlus, b.InPlus), OutPlus = L(a.OutPlus, b.OutPlus),
                    InMinus = L(a.InMinus, b.InMinus), OutMinus = L(a.OutMinus, b.OutMinus),
                    KeelPlus = L(a.KeelPlus, b.KeelPlus), KeelMinus = L(a.KeelMinus, b.KeelMinus),
                    ShiftA = L(a.ShiftA, b.ShiftA), ShiftB = L(a.ShiftB, b.ShiftB),
                    StrayA = L(a.StrayA, b.StrayA), StrayB = L(a.StrayB, b.StrayB), Rim = L(a.Rim, b.Rim), Trough = L(a.Trough, b.Trough),
                    Crown = L(a.Crown, b.Crown), BankPlus = L(a.BankPlus, b.BankPlus), BankMinus = L(a.BankMinus, b.BankMinus),
                    Turf = L(a.Turf, b.Turf), Verge = L(a.Verge, b.Verge), S = L(a.S, b.S)
                };
            }
        }

        public RoadProfile(PathData path, float length, int seed)
        {
            Use = UseOf(path);
            _length = length;
            _loop = path.loop;
            _seed = seed;
            switch (Use)
            {
                case RoadUse.Cart:
                    (_deep, _crown, _bank) = (0.104f, 0.128f, 0.110f);
                    break;
                case RoadUse.Farm:
                    (_deep, _crown, _bank) = (0.070f, 0.094f, 0.076f);
                    break;
                default:
                    (_deep, _crown, _bank) = (0f, 0f, 0.062f);
                    break;
            }
        }

        /// <summary>The profile of one road of a region, the same for everyone who asks.</summary>
        public static RoadProfile Of(RegionTerrain terrain, int path) =>
            new RoadProfile(terrain.PathDataOf(path), terrain.PathLineOf(path).Length, terrain.Data.seed + path * 57);

        /// <summary>The climbs to the peak and to the bells are for feet: no cart goes up there.</summary>
        public static RoadUse UseOf(PathData path)
        {
            if (path.kind == "principal") return RoadUse.Cart;
            return path.kind == "secundaria" && !path.footOnly ? RoadUse.Farm : RoadUse.Foot;
        }

        /// <param name="half">Half the trodden width there (m).</param>
        /// <param name="grade">Rise per metre along the road, any sign.</param>
        public Section At(float s, float half, float grade)
        {
            var section = Raw(s, half, grade);
            // A closed road meets its own beginning.
            var seam = _loop ? RegionMath.SmoothStep(_length - 9f, _length, s) : 0f;
            return seam > 0f ? Section.Lerp(section, Raw(0f, half, grade), seam) : section;
        }

        private Section Raw(float s, float half, float grade)
        {
            float N(float wave, int key) => RegionMath.Noise(s / wave, key * 7.31f, _seed + key);
            var r = new Section { S = s };
            var bare = half * 1.05f;
            if (Use == RoadUse.Foot)
            {
                r.Plus = r.Minus = (N(9f, 1) * 0.18f + N(3.4f, 2) * 0.09f) * Math.Min(1f, bare);
                r.Trough = 1f + 0.34f * N(5.7f, 6) + 0.20f * N(1.9f, 7);
                var worn = 1f + 2f * Math.Min(0.2f, Math.Abs(grade));
                r.BankPlus = _bank * worn * (1f + 0.45f * N(4.1f, 3));
                r.BankMinus = _bank * worn * (1f + 0.45f * N(4.1f, 4));
                r.Verge = RegionMath.SmoothStep(-0.2f, 0.6f, N(5.2f, 5));
                return r;
            }

            // One cart presses both beds, so they wander together; the axle play is all that parts them.
            var room = Math.Max(0f, bare - Gauge * 0.5f - Wall);
            var sway = RegionMath.Clamp(N(11f, 1) * 0.34f + N(41f, 2) * 0.20f + N(4.6f, 18) * 0.17f, -room, room);
            r.Plus = sway + Gauge * 0.5f + N(3.7f, 3) * 0.085f + N(1.4f, 20) * 0.028f;
            r.Minus = sway - Gauge * 0.5f + N(3.7f, 4) * 0.085f + N(1.4f, 21) * 0.028f;
            var run = 1f + 1.7f * Math.Min(0.2f, Math.Abs(grade));
            // How far apart the carts pass here: what both beds share. The rest is up to the ground under each.
            var loose = 0.75f * N(12f, 22) + 0.40f * N(4.6f, 23);
            Bed(5, out r.DeepPlus, out r.InPlus, out r.OutPlus, out r.KeelPlus);
            Bed(6, out r.DeepMinus, out r.InMinus, out r.OutMinus, out r.KeelMinus);
            var busy = Use == RoadUse.Cart ? 1f : 0.62f;
            var aside = Math.Min(0.82f, Math.Max(0f, bare - Gauge * 0.5f - 0.16f));
            r.ShiftA = Drift(N(8.7f, 30)) * aside;
            r.ShiftB = Drift(N(6.6f, 32)) * aside;
            r.StrayA = StrayA * busy * RegionMath.SmoothStep(-0.34f, 0.10f, N(12.5f, 31)) * (0.75f + 0.45f * N(1.7f, 34));
            r.StrayB = StrayB * busy * RegionMath.SmoothStep(-0.20f, 0.20f, N(10f, 33)) * (0.75f + 0.45f * N(2.1f, 35));
            r.Rim = 0.042f + 0.040f * N(2.9f, 36);
            r.Crown = _crown * (1f + 0.16f * N(8.3f, 9) + 0.09f * N(2.6f, 10));
            r.BankPlus = _bank * (1f + 0.30f * N(6.7f, 11) + 0.12f * N(2.3f, 12));
            r.BankMinus = _bank * (1f + 0.30f * N(6.7f, 13) + 0.12f * N(2.3f, 14));
            var hold = N(12f, 15) + 0.55f * N(3.1f, 16);
            r.Turf = Use == RoadUse.Cart ? RegionMath.SmoothStep(-0.10f, 0.55f, hold) : RegionMath.SmoothStep(-0.55f, 0.25f, hold);
            r.Verge = RegionMath.SmoothStep(-0.25f, 0.6f, N(6f, 17));
            return r;

            void Bed(int key, out float deep, out float inner, out float outer, out float keel)
            {
                // Where water once stood each wheel splashes the earth out: a longer, wider pit.
                var pit = RegionMath.SmoothStep(0.34f, 0.72f, N(5.3f, key + 40));
                var hard = RegionMath.SmoothStep(0.26f, 0.66f, N(9.7f, key + 45));
                var open = RegionMath.SmoothStep(-0.42f, 0.56f, loose + 0.70f * N(5.3f, key + 50) + 0.34f * N(1.9f, key + 55));
                var half = RegionMath.Lerp(0.026f, 0.265f, open);
                inner = half * (1f + 0.75f * N(2.4f, key + 60)) + 0.030f * N(0.85f, key + 65);
                outer = half * (1f + 0.85f * N(2.7f, key + 70)) + 0.038f * N(0.95f, key + 75) + 0.06f * pit;
                inner = RegionMath.Clamp(inner, 0.018f, 0.33f);
                outer = RegionMath.Clamp(outer, 0.018f, 0.40f);
                deep = _deep * run * (1.12f - 0.30f * open + 0.20f * N(7.9f, key + 80) + 0.13f * N(2.2f, key + 85) + 0.30f * pit) * (1f - 0.52f * hard);
                // Below the crown there is only the ground the road was opened on.
                deep = Math.Min(deep, _crown * 1.05f);
                keel = Math.Min(deep * 0.45f, RegionMath.SmoothStep(0.26f, 0.44f, inner + outer) * (0.026f + 0.016f * N(3.3f, key + 90)));
            }
        }

        /// <summary>The beds drawn in to the middle of the road: a cart lines up before it takes a bridge. 0 there, 1 back in its own course.</summary>
        public Section Straighten(Section c, float free)
        {
            var half = Use == RoadUse.Foot ? 0f : Gauge * 0.5f;
            c.Plus = RegionMath.Lerp(half, c.Plus, free);
            c.Minus = RegionMath.Lerp(-half, c.Minus, free);
            c.ShiftA *= free;
            c.ShiftB *= free;
            return c;
        }

        /// <summary>Height of the earth over the ground (m, never below it).</summary>
        /// <param name="x">Metres from the centreline, positive to the left.</param>
        /// <param name="a">The same place as a share of the ragged edge: 1 is where the earth ends.</param>
        public float Height(in Section c, float x, float a)
        {
            Cut(c, x, a, out var height, out _, out _);
            return height;
        }

        /// <summary>0 on loose earth, 1 where the wheels run, a little more in a pit.</summary>
        public float Bed(in Section c, float x)
        {
            Cut(c, x, 0f, out _, out var bed, out _);
            return bed;
        }

        /// <summary>0..1: how much grass grows there, on the crown and on the banks.</summary>
        public float Turf(in Section c, float x, float a)
        {
            Cut(c, x, a, out _, out _, out var turf);
            return turf;
        }

        /// <summary>All three at once.</summary>
        public void Cut(in Section c, float x, float a, out float height, out float bed, out float turf)
        {
            var edge = 1f - RegionMath.SmoothStep(0.90f, 1.50f, Math.Abs(a));
            var bank = c.Verge * RegionMath.SmoothStep(0.62f, 0.95f, Math.Abs(a));
            if (Use == RoadUse.Foot)
            {
                var d = x - c.Plus;
                height = (d > 0f ? c.BankPlus : c.BankMinus) * RegionMath.SmoothStep(0.10f, 0.60f, Math.Abs(d) / c.Trough);
                height += 0.007f * RegionMath.Noise(x / 0.8f, c.S / 1.1f, _seed + 91);
                bed = 1f - RegionMath.SmoothStep(0.06f, 0.46f, Math.Abs(d) / c.Trough);
                turf = bank * 0.8f;
            }
            else
            {
                float plus = x - c.Plus, minus = c.Minus - x, middle = Middle(c);
                var side = RegionMath.SmoothStep(-0.2f, 0.2f, x > middle ? plus : minus);
                var dome = RegionMath.Clamp((x - middle) / (Gauge * 0.5f - 0.2f), -1f, 1f);
                height = RegionMath.Lerp(c.Crown * (1f - 0.17f * dome * dome), x > middle ? c.BankPlus : c.BankMinus, side);
                height += 0.011f * RegionMath.Noise(x / 0.75f, c.S / 1.3f, _seed + 91);
                height -= Dug(plus, c.DeepPlus, c.InPlus, c.OutPlus, c.KeelPlus) + Dug(minus, c.DeepMinus, c.InMinus, c.OutMinus, c.KeelMinus);
                var strays = Strays(c, x, out var stray);
                height -= strays * (1f - Math.Max(Hole(plus, c.DeepPlus, c.InPlus, c.OutPlus), Hole(minus, c.DeepMinus, c.InMinus, c.OutMinus)));
                bed = Math.Max(stray, Math.Max(Worn(plus, c.DeepPlus, c.InPlus, c.OutPlus, c.KeelPlus), Worn(minus, c.DeepMinus, c.InMinus, c.OutMinus, c.KeelMinus)));
                // From the top of the nearest wall.
                var free = Math.Min(Gap(plus, c.DeepPlus, c.InPlus, c.OutPlus), Gap(minus, c.DeepMinus, c.InMinus, c.OutMinus));
                turf = (x > c.Minus && x < c.Plus ? c.Turf : bank) * RegionMath.SmoothStep(0f, 0.22f, free) * (1f - RegionMath.Clamp01(stray * 1.6f));
            }

            // The bottom of a pit is flat: silt settles there after every rain.
            height = edge <= 0f ? 0f : RegionMath.SmoothMax(height * edge, 0f, 0.022f);
        }

        /// <summary>How far to one side the wheels of the beds reach, walls included: metres from the centreline.</summary>
        public float Reach(in Section c, bool plus) => Use == RoadUse.Foot
            ? 0.52f + Math.Abs(c.Plus)
            : plus ? c.Plus + c.OutPlus + Run(c.DeepPlus) : -c.Minus + c.OutMinus + Run(c.DeepMinus);

        /// <summary>One bed as a plain mark: its middle from the centreline (m), half its floor (m), how deep (m) and how worn. A footpath has one, twice.</summary>
        public void Wheel(in Section c, bool plus, out float at, out float half, out float deep, out float worn)
        {
            if (Use == RoadUse.Foot)
            {
                (at, half, deep, worn) = (c.Plus, 0.06f * c.Trough, 0.040f, 1f);
                return;
            }

            float inner = plus ? c.InPlus : c.InMinus, outer = plus ? c.OutPlus : c.OutMinus;
            deep = plus ? c.DeepPlus : c.DeepMinus;
            half = (inner + outer) * 0.5f;
            at = plus ? c.Plus + outer - half : c.Minus - outer + half;
            worn = RegionMath.Clamp(deep / _deep, 0.62f, 1.4f);
        }

        /// <summary>Where the shape of the wheel marks turns, in metres from the centreline and in no order. Always as many for the same road.</summary>
        public int Turns(in Section c, float[] x)
        {
            var n = 0;
            Bed(c.Plus, 1f, c.DeepPlus, c.InPlus, c.OutPlus);
            Bed(c.Minus, -1f, c.DeepMinus, c.InMinus, c.OutMinus);
            for (var k = 0; k < 4; k++)
            {
                var at = (k < 2 ? c.Plus : c.Minus) + ((k & 1) == 0 ? c.ShiftA : c.ShiftB);
                x[n++] = at - c.Rim - Rim;
                x[n++] = at;
                x[n++] = at + c.Rim + Rim;
            }

            return n;

            void Bed(float at, float side, float deep, float inner, float outer)
            {
                var run = Run(deep);
                x[n++] = at - side * (inner + run + 0.05f);
                x[n++] = at - side * (inner + run * 0.86f);
                x[n++] = at - side * inner;
                x[n++] = at + side * (outer - inner) * 0.5f;
                x[n++] = at + side * outer;
                x[n++] = at + side * (outer + run * 0.86f);
                x[n++] = at + side * (outer + run + 0.05f);
            }
        }

        // Most of the time well to one side, and never past 1.
        private static float Drift(float x) => x * 2.6f / (float)Math.Sqrt(1f + x * x * 6.8f);

        private static float Middle(in Section c) => (c.Plus + c.Minus) * 0.5f;

        /// <summary>Earth does not stand steeper than this: the deeper the bed, the longer its wall.</summary>
        internal static float Run(float deep) => Math.Max(0.095f, deep * 2f);

        /// <param name="d">Metres from the middle of the bed, positive towards the bank.</param>
        private static float Gap(float d, float deep, float inner, float outer) => Math.Abs(d) - (d > 0f ? outer : inner) - Run(deep);

        private static float Hole(float d, float deep, float inner, float outer) => 1f - RegionMath.SmoothStep(-Run(deep), 0f, Gap(d, deep, inner, outer));

        private static float Dug(float d, float deep, float inner, float outer, float keel)
        {
            var gap = Gap(d, deep, inner, outer);
            if (gap >= Lip) return 0f;
            var lip = RegionMath.SmoothStep(-0.09f, 0.04f, gap) * (1f - RegionMath.SmoothStep(0.04f, Lip, gap));
            return deep * Hole(d, deep, inner, outer) - Keel(d, inner, outer) * keel - Swell * RegionMath.Clamp01(deep / 0.07f) * lip;
        }

        private static float Keel(float d, float inner, float outer) =>
            1f - RegionMath.SmoothStep(0f, 0.46f * (inner + outer), Math.Abs(d - (outer - inner) * 0.5f));

        private float Worn(float d, float deep, float inner, float outer, float keel)
        {
            var gap = Gap(d, deep, inner, outer);
            var run = Run(deep);
            return (1f - RegionMath.SmoothStep(-run * 1.05f, -run * 0.12f, gap)) * RegionMath.Clamp(deep / _deep, 0.62f, 1.4f) *
                   (1f - Keel(d, inner, outer) * Math.Min(0.5f, keel * 14f));
        }

        // The marks of single carts: how deep they are here (m) and how worn (0..1).
        private float Strays(in Section c, float x, out float worn)
        {
            var a = Math.Max(Mark(x - c.Plus - c.ShiftA, c.Rim), Mark(x - c.Minus - c.ShiftA, c.Rim));
            var b = Math.Max(Mark(x - c.Plus - c.ShiftB, c.Rim), Mark(x - c.Minus - c.ShiftB, c.Rim));
            worn = Math.Max(a * RegionMath.Clamp01(c.StrayA / 0.030f) * 0.86f, b * RegionMath.Clamp01(c.StrayB / 0.030f) * 0.74f);
            return Math.Max(a * c.StrayA, b * c.StrayB);
        }

        private static float Mark(float d, float half) => 1f - RegionMath.SmoothStep(half, half + Rim, Math.Abs(d));
    }
}
