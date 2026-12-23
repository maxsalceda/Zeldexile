using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The ground where roads meet. Carts come from every side and leave by every other: some cut the corner, some swing
    /// wide, some stop and turn back. What stays is a tangle of rims over a trodden floor, with islands of grass between
    /// the courses nobody takes. Each course is drawn as two marks a cart's width apart; it leaves the beds of one road,
    /// bends and falls into the beds of the other. All of it depends only on the place, so every mesh that shows it agrees.
    /// </summary>
    public sealed class RoadJunction
    {
        /// <summary>Metres between two samples.</summary>
        public const float Step = 0.1f;
        private const float Halo = 0.30f;

        public readonly P2 Node;
        /// <summary>The tangle is whole up to Inner metres from the node and has given way to the roads at Outer.</summary>
        public readonly float Inner, Outer;
        /// <summary>How much wheels wear it: 1 on the main road, 0 where only feet meet.</summary>
        public readonly float Traffic;
        /// <summary>The middle of every course that leaves the roads: the earth opens along them.</summary>
        public readonly List<P2[]> Courses = new List<P2[]>();

        private readonly struct Arm
        {
            public readonly int Path;
            public readonly float S, Sign, Reach;
            public readonly RoadProfile Profile;

            public Arm(int path, float s, float sign, float reach, RoadProfile profile)
            {
                Path = path;
                S = s;
                Sign = sign;
                Reach = reach;
                Profile = profile;
            }
        }

        private struct Print
        {
            public P2 At;
            /// <summary>Half of the floor, the depth, how pale and polished, and how wide the wall.</summary>
            public float Half, Deep, Worn, Run;
        }

        private readonly RegionTerrain _terrain;
        private readonly int _seed, _count;
        private readonly float _u, _v;
        private readonly List<Arm> _arms;
        private readonly float[] _cut, _lip, _worn, _near, _feet;
        // The mark being drawn, before it joins the others.
        private readonly float[] _newCut, _newLip, _newWorn, _newNear;
        private readonly bool[] _seen;
        private readonly List<int> _touched = new List<int>();

        /// <summary>Every place of the region where two roads meet.</summary>
        public static List<RoadJunction> Find(RegionTerrain terrain)
        {
            var nodes = new List<P2>();
            for (var i = 0; i < terrain.PathCount; i++)
            {
                var line = terrain.PathLineOf(i);
                if (line.Closed) continue;
                foreach (var end in new[] { line.Points[0], line.Points[line.Points.Length - 1] })
                {
                    var met = false;
                    for (var other = 0; other < terrain.PathCount && !met; other++)
                        met = other != i && terrain.PathLineOf(other).Nearest(end, out _) < 1.6f;
                    if (met && !nodes.Exists(n => P2.Distance(n, end) < 3f)) nodes.Add(end);
                }
            }

            var found = new RoadJunction[nodes.Count];
            System.Threading.Tasks.Parallel.For(0, nodes.Count, i => found[i] = new RoadJunction(terrain, nodes[i], i));
            return new List<RoadJunction>(found);
        }

        private RoadJunction(RegionTerrain terrain, P2 node, int index)
        {
            _terrain = terrain;
            _seed = terrain.Data.seed + 9001 + index * 131;
            Node = node;
            _arms = new List<Arm>();
            var wheels = new List<Arm>();
            for (var path = 0; path < terrain.PathCount; path++)
            {
                var line = terrain.PathLineOf(path);
                if (line.Nearest(node, out var s) > 1.6f) continue;
                var profile = RoadProfile.Of(terrain, path);
                Traffic = Math.Max(Traffic, profile.Use == RoadUse.Cart ? 1f : profile.Use == RoadUse.Farm ? 0.72f : 0f);
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    var reach = line.Closed ? 60f : sign > 0 ? line.Length - s : s;
                    if (reach < 4f) continue;
                    var arm = new Arm(path, s, sign, reach, profile);
                    _arms.Add(arm);
                    if (profile.Use != RoadUse.Foot) wheels.Add(arm);
                }
            }

            var roads = 0;
            for (var i = 0; i < wheels.Count; i++)
                if (wheels.FindIndex(a => a.Path == wheels[i].Path) == i) roads++;
            var end = wheels.Count == 1;
            (Inner, Outer) = roads > 1 ? Traffic >= 1f ? (9.5f, 13f) : (8.5f, 11.5f) : end ? (5.5f, 8.5f) : wheels.Count > 1 ? (2.8f, 5f) : (2f, 4f);

            var extent = Outer + 3f;
            _count = (int)Math.Ceiling(extent * 2f / Step) + 1;
            _u = (float)Math.Floor((node.u - extent) / Step) * Step;
            _v = (float)Math.Floor((node.v - extent) / Step) * Step;
            var size = _count * _count;
            _cut = new float[size];
            _lip = new float[size];
            _worn = new float[size];
            _near = new float[size];
            _feet = new float[size];
            _newCut = new float[size];
            _newLip = new float[size];
            _newWorn = new float[size];
            _newNear = new float[size];
            _seen = new bool[size];

            var key = 0;
            // Carts that turn from one road into another: the older the marks, the fainter.
            for (var i = 0; i < wheels.Count; i++)
            for (var j = i + 1; j < wheels.Count; j++)
            {
                if (wheels[i].Path == wheels[j].Path) continue;
                var main = wheels[i].Profile.Use == RoadUse.Cart || wheels[j].Profile.Use == RoadUse.Cart;
                P2 a = Heading(wheels[i]), b = Heading(wheels[j]);
                var hairpin = P2.Dot(a, b) > 0.55f;
                for (var n = hairpin ? 1 : main ? 3 : 2; n > 0; n--) Turn(wheels[i], wheels[j], key++, hairpin);
            }

            if (roads > 1)
            {
                // On the road itself they leave the beds to let another pass or to line up for the turn.
                for (var i = 0; i < wheels.Count; i++)
                for (var j = i + 1; j < wheels.Count; j++)
                    if (wheels[i].Path == wheels[j].Path)
                        for (var n = 0; n < 1; n++) Sidestep(wheels[i], key++);
                Back(wheels[Pick(wheels.Count, 1)], key++);
            }
            else if (end)
                for (var n = 0; n < 3; n++) Back(wheels[0], key++);

            foreach (var arm in _arms)
                if (arm.Profile.Use == RoadUse.Foot) Feet(arm, wheels.Count > 0);
            foreach (var arm in _arms) Beds(arm, wheels.Count > 0, HasOther(arm));
            // Earth crumbles: no edge is sharper than two samples, whichever way a mark runs across the net.
            foreach (var layer in new[] { _cut, _lip, _worn }) Crumble(layer);
            _newCut = _newLip = _newWorn = _newNear = null;
            _seen = null;
            _touched = null;
        }

        private float Chance(int key, int what) => RegionMath.Hash01(_seed, key, what);
        private int Pick(int count, int what) => Math.Min(count - 1, (int)(Chance(977, what) * count));
        private bool HasOther(in Arm arm)
        {
            foreach (var a in _arms)
                if (a.Path == arm.Path && a.Sign != arm.Sign) return true;
            return false;
        }

        /// <summary>The middle of the wheels on one arm, d metres from the node.</summary>
        private P2 Course(in Arm arm, float d, out P2 left, out RoadProfile.Section section, out float half)
        {
            var line = _terrain.PathLineOf(arm.Path);
            var s = arm.S + arm.Sign * d;
            if (line.Closed) s = (s % line.Length + line.Length) % line.Length;
            s = RegionMath.Clamp(s, 0f, line.Length);
            var p = line.At(s, out var dir);
            line.Round(s, ref p, ref dir, out _);
            left = dir.Left;
            half = _terrain.PathHalfWidth(arm.Path, s);
            var grade = (_terrain.PathHeight(arm.Path, s + 2f) - _terrain.PathHeight(arm.Path, s - 2f)) * 0.25f;
            section = arm.Profile.At(s, half, grade);
            return p + left * ((section.Plus + section.Minus) * 0.5f);
        }

        private P2 Heading(in Arm arm) => (Course(arm, 6f, out _, out _, out _) - Course(arm, 1f, out _, out _, out _)).Normalized;

        private P2 Outward(in Arm arm, float d) =>
            (Course(arm, d + 0.4f, out _, out _, out _) - Course(arm, Math.Max(0f, d - 0.4f), out _, out _, out _)).Normalized;

        private float Aside(in Arm arm, float d, float chance)
        {
            Course(arm, d, out _, out _, out var half);
            return (chance * 2f - 1f) * Math.Max(0.12f, half * 1.05f - RoadProfile.Gauge * 0.5f - 0.22f);
        }

        private void Turn(in Arm a, in Arm b, int key, bool hairpin)
        {
            // Early or late, and rarely as much on one road as on the other.
            var tight = Chance(key, 0);
            float da = RegionMath.Lerp(4.4f, Inner + 0.4f, RegionMath.Clamp01(tight * 0.75f + Chance(key, 1) * 0.35f));
            float db = RegionMath.Lerp(4.4f, Inner + 0.4f, RegionMath.Clamp01(tight * 0.75f + Chance(key, 2) * 0.35f));
            if (hairpin) da = db = Inner;
            float oa = Aside(a, da, Chance(key, 3)), ob = Aside(b, db, Chance(key, 4));
            var course = new List<P2>();
            Approach(a, da, oa, course);
            P2 from = At(a, da, oa), to = At(b, db, ob);
            // The long handle is the carter who goes past the corner before pulling the ox around.
            var first = from - Outward(a, da) * (da * RegionMath.Lerp(0.34f, 0.95f, Chance(key, 5)));
            var last = to - Outward(b, db) * (db * RegionMath.Lerp(0.34f, 0.95f, Chance(key, 6)));
            Bend(from, first, last, to, course);
            var tail = new List<P2>();
            Approach(b, db, ob, tail);
            tail.Reverse();
            course.AddRange(tail);
            Cart(course, key, RegionMath.Lerp(0.45f, 1.1f, Chance(key, 7)));
        }

        // A cart that turned around: in along the road, around in a loop and out again.
        private void Back(in Arm arm, int key)
        {
            var d = RegionMath.Lerp(4.6f, 6.4f, Chance(key, 0));
            float open = Chance(key, 1) < 0.5f ? 1f : -1f;
            P2 from = At(arm, d, 0.25f * open), to = At(arm, d + 0.8f * (Chance(key, 2) - 0.5f), -0.25f * open);
            var outward = Outward(arm, d);
            var side = (from - to).Normalized;
            float run = d * RegionMath.Lerp(1.15f, 1.55f, Chance(key, 3)), swing = RegionMath.Lerp(3.6f, 5.2f, Chance(key, 4));
            var course = new List<P2>();
            Approach(arm, d, 0.25f * open, course);
            Bend(from, from - outward * run + side * swing, to - outward * run - side * swing * RegionMath.Lerp(0.7f, 1.1f, Chance(key, 5)), to, course);
            Cart(course, key, RegionMath.Lerp(0.45f, 0.85f, Chance(key, 7)));
        }

        private void Sidestep(in Arm arm, int key)
        {
            var course = new List<P2>();
            for (var d = -Outer; d <= Outer; d += 0.5f)
            {
                var sway = RegionMath.Noise(d / 6.5f, key * 3.7f, _seed + 5) * 1.5f + (Chance(key, 0) - 0.5f) * 0.9f;
                var there = d >= 0f ? arm : new Arm(arm.Path, arm.S, -arm.Sign, arm.Reach, arm.Profile);
                course.Add(At(there, Math.Abs(d), RegionMath.Clamp(sway, -0.75f, 0.75f) * (1f - RegionMath.SmoothStep(Outer - 4f, Outer, Math.Abs(d)))));
            }

            Cart(course, key, RegionMath.Lerp(0.40f, 0.8f, Chance(key, 7)), false);
        }

        // Both are measured along the left of the road, whichever way the arm runs.
        private P2 At(in Arm arm, float d, float aside)
        {
            var p = Course(arm, d, out var left, out _, out _);
            return p + left * aside;
        }

        // From the outer end of the tangle, inside the beds, to where the course leaves the road.
        private void Approach(in Arm arm, float to, float aside, List<P2> course)
        {
            for (var d = Outer; d > to + 0.2f; d -= 0.4f)
                course.Add(At(arm, d, aside * RegionMath.SmoothStep(Outer, to, d)));
        }

        private static void Bend(P2 a, P2 b, P2 c, P2 d, List<P2> course)
        {
            var steps = Math.Max(8, (int)((P2.Distance(a, b) + P2.Distance(b, c) + P2.Distance(c, d)) / 0.35f));
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var r = 1f - t;
                course.Add(a * (r * r * r) + b * (3f * r * r * t) + c * (3f * r * t * t) + d * (t * t * t));
            }
        }

        // The two rims of one cart along a course.
        private void Cart(List<P2> course, int key, float weight, bool opens = true)
        {
            if (opens) Courses.Add(course.ToArray());
            var along = 0f;
            // A light trap or a loaded wagon with rims a hand wide.
            var broad = RegionMath.Lerp(0.030f, 0.095f, Chance(key, 8) * Chance(key, 9));
            var marks = new[] { new List<Print>(), new List<Print>() };
            for (var i = 0; i < course.Count; i++)
            {
                P2 before = course[Math.Max(0, i - 1)], after = course[Math.Min(course.Count - 1, i + 1)];
                if (i > 0) along += P2.Distance(course[i - 1], course[i]);
                var dir = (after - before).Normalized;
                // Where the cart turns hard its wheels scrape sideways and open the mark.
                var turn = 0f;
                if (i > 1 && i < course.Count - 2)
                    turn = Math.Abs(P2.Cross((course[i] - course[i - 2]).Normalized, (course[i + 2] - course[i]).Normalized));
                for (var side = 0; side < 2; side++)
                {
                    float N(float wave, int what) => RegionMath.Noise(along / wave, key * 5.3f + side * 2.9f, _seed + what);
                    var firm = RegionMath.SmoothStep(-0.75f, 0.05f, N(3.7f, 11));
                    var ends = Math.Min(i, course.Count - 1 - i) / 6f;
                    var deep = 0.082f * weight * (0.30f + 0.70f * firm) * (1f + 0.35f * N(1.9f, 15)) * RegionMath.Clamp01(ends);
                    marks[side].Add(new Print
                    {
                        At = course[i] + dir.Left * ((side == 0 ? 0.5f : -0.5f) * RoadProfile.Gauge + 0.05f * N(2.6f, 12)),
                        Half = Math.Max(0.028f, broad * (1f + 0.55f * N(4.3f, 13) + 0.30f * N(1.2f, 14)) + 0.12f * turn),
                        Deep = deep, Run = RoadProfile.Run(deep),
                        Worn = RegionMath.Lerp(0.55f, 1.05f, weight) * (0.45f + 0.55f * firm) * (1f + 0.22f * N(2.4f, 16)) * RegionMath.Clamp01(ends)
                    });
                }
            }

            foreach (var mark in marks) Press(mark);
        }

        // What the road itself brings: its beds go through, or lose themselves where the road ends.
        private void Beds(in Arm arm, bool wheels, bool through)
        {
            var foot = arm.Profile.Use == RoadUse.Foot;
            var far = Math.Min(arm.Reach, Outer + 4f);
            for (var side = 0; side < (foot ? 1 : 2); side++)
            {
                var mark = new List<Print>();
                for (var d = 0f; d <= far; d += 0.3f)
                {
                    var middle = Course(arm, d, out var left, out var c, out _);
                    arm.Profile.Wheel(c, side == 0, out var at, out var half, out var deep, out var worn);
                    var stay = through ? RegionMath.Lerp(0.80f, 1f, RegionMath.SmoothStep(1f, 6f, d)) : RegionMath.SmoothStep(foot ? wheels ? 0.6f : -1f : 0.4f, foot ? 1.8f : 4.2f, d);
                    mark.Add(new Print { At = middle + left * (at - (c.Plus + c.Minus) * 0.5f), Half = half, Deep = deep * stay, Worn = worn * stay, Run = foot ? 0.40f * c.Trough : RoadProfile.Run(deep * stay) });
                }

                Press(mark);
            }
        }

        private void Press(List<Print> mark)
        {
            for (var i = 1; i < mark.Count; i++) Stroke(mark[i - 1], mark[i]);
            foreach (var k in _touched)
            {
                float cut = _newCut[k], old = _cut[k];
                _cut[k] = Math.Max(cut, old) + 0.28f * Math.Min(cut, old);
                _lip[k] = Math.Max(_lip[k], _newLip[k]);
                _worn[k] = Math.Max(_worn[k], _newWorn[k]) + 0.12f * Math.Min(_worn[k], _newWorn[k]);
                _near[k] = Math.Max(_near[k], _newNear[k]);
                _newCut[k] = _newLip[k] = _newWorn[k] = _newNear[k] = 0f;
                _seen[k] = false;
            }

            _touched.Clear();
        }

        // Where only boots pass there are no beds to see: the whole width of the path is trodden alike.
        private void Feet(in Arm arm, bool wheels)
        {
            var from = Course(arm, 0f, out _, out _, out _);
            for (var d = 0.4f; d <= Math.Min(arm.Reach, Outer + 4f); d += 0.4f)
            {
                var to = Course(arm, d, out _, out _, out var half);
                var share = wheels ? RegionMath.SmoothStep(1.4f, 3.0f, d) : 1f;
                var span = half * 1.5f;
                int fromX = Math.Max(0, (int)((Math.Min(from.u, to.u) - span - _u) / Step)), toX = Math.Min(_count - 1, (int)((Math.Max(from.u, to.u) + span - _u) / Step) + 1);
                int fromY = Math.Max(0, (int)((Math.Min(from.v, to.v) - span - _v) / Step)), toY = Math.Min(_count - 1, (int)((Math.Max(from.v, to.v) + span - _v) / Step) + 1);
                for (var y = fromY; y <= toY; y++)
                for (var x = fromX; x <= toX; x++)
                {
                    var away = RegionMath.SegmentDistance(new P2(_u + x * Step, _v + y * Step), from, to, out _);
                    var k = y * _count + x;
                    _feet[k] = Math.Max(_feet[k], share * (1f - RegionMath.SmoothStep(half * 0.8f, span, away)));
                }

                from = to;
            }
        }

        private void Crumble(float[] layer)
        {
            for (var pass = 0; pass < 2; pass++)
            {
                Array.Copy(layer, _newCut, layer.Length);
                var step = pass == 0 ? 1 : _count;
                for (var i = step; i < layer.Length - step; i++) layer[i] = _newCut[i] * 0.5f + (_newCut[i - step] + _newCut[i + step]) * 0.25f;
            }
        }

        private void Stroke(in Print a, in Print b)
        {
            var span = Math.Max(a.Half, b.Half) + Math.Max(a.Run, b.Run) + Halo;
            int fromX = Math.Max(0, (int)((Math.Min(a.At.u, b.At.u) - span - _u) / Step)), toX = Math.Min(_count - 1, (int)((Math.Max(a.At.u, b.At.u) + span - _u) / Step) + 1);
            int fromY = Math.Max(0, (int)((Math.Min(a.At.v, b.At.v) - span - _v) / Step)), toY = Math.Min(_count - 1, (int)((Math.Max(a.At.v, b.At.v) + span - _v) / Step) + 1);
            for (var y = fromY; y <= toY; y++)
            for (var x = fromX; x <= toX; x++)
            {
                var d = RegionMath.SegmentDistance(new P2(_u + x * Step, _v + y * Step), a.At, b.At, out var t);
                if (d > span) continue;
                float half = RegionMath.Lerp(a.Half, b.Half, t), deep = RegionMath.Lerp(a.Deep, b.Deep, t), worn = RegionMath.Lerp(a.Worn, b.Worn, t);
                var run = RegionMath.Lerp(a.Run, b.Run, t);
                var gap = d - half - run;
                var here = RegionMath.Clamp01(worn * 2f);
                var k = y * _count + x;
                if (!_seen[k])
                {
                    _seen[k] = true;
                    _touched.Add(k);
                }

                _newCut[k] = Math.Max(_newCut[k], deep * (1f - RegionMath.SmoothStep(-run, 0f, gap)));
                _newLip[k] = Math.Max(_newLip[k], RoadProfile.Swell * RegionMath.Clamp01(deep / 0.055f) * RegionMath.SmoothStep(-0.08f, 0.02f, gap) * (1f - RegionMath.SmoothStep(0.02f, RoadProfile.Lip, gap)));
                _newWorn[k] = Math.Max(_newWorn[k], worn * (1f - RegionMath.SmoothStep(-run * 1.10f, -run * 0.30f, gap)));
                _newNear[k] = Math.Max(_newNear[k], here * (1f - RegionMath.SmoothStep(0f, Halo, gap)));
            }
        }

        /// <summary>0..1: how much of the ground there belongs to the tangle.</summary>
        public float Share(float u, float v)
        {
            float du = u - Node.u, dv = v - Node.v, sq = du * du + dv * dv;
            return sq >= Outer * Outer ? 0f : 1f - RegionMath.SmoothStep(Inner, Outer, (float)Math.Sqrt(sq));
        }

        public bool Holds(float u, float v) => u >= _u && v >= _v && u <= _u + (_count - 1) * Step && v <= _v + (_count - 1) * Step;

        /// <summary>
        /// The tangle at a place: height over the ground (m) before the edge of the earth takes it down, wheel bed, turf, and
        /// how much of the wear is that of wheels.
        /// </summary>
        public void At(float u, float v, out float height, out float bed, out float turf, out float traffic)
        {
            float x = RegionMath.Clamp((u - _u) / Step, 0f, _count - 1.001f), y = RegionMath.Clamp((v - _v) / Step, 0f, _count - 1.001f);
            int i = (int)x, j = (int)y, k = j * _count + i;
            float fx = x - i, fy = y - j;
            float Read(float[] from) => RegionMath.Lerp(RegionMath.Lerp(from[k], from[k + 1], fx), RegionMath.Lerp(from[k + _count], from[k + _count + 1], fx), fy);
            float cut = Read(_cut), worn = Read(_worn), near = Read(_near), lip = Read(_lip), feet = Read(_feet);
            var away = P2.Distance(new P2(u, v), Node) / Inner;
            var floor = Traffic >= 1f ? 0.094f : Traffic > 0f ? 0.072f : 0.050f;
            floor *= RegionMath.Lerp(0.74f, 1f, RegionMath.SmoothStep(0f, 0.8f, away));
            floor += 0.019f * RegionMath.Noise(u / 1.9f, v / 1.9f, _seed + 401) + 0.010f * RegionMath.Noise(u / 0.7f, v / 0.7f, _seed + 402);
            height = RegionMath.SmoothMax(floor + lip * (1f - RegionMath.Clamp01(cut / 0.02f)) - cut, 0f, 0.022f);
            // Hooves and boots tread what the wheels leave.
            var trodden = RegionMath.Lerp(0.30f, 0.10f, RegionMath.SmoothStep(0.1f, 0.95f, away)) + 0.16f * RegionMath.Noise(u / 2.3f, v / 2.3f, _seed + 403);
            bed = Math.Max(worn, trodden);
            turf = (1f - near) * RegionMath.SmoothStep(0.15f, 0.62f, away + 0.38f * RegionMath.Noise(u / 2.7f, v / 2.7f, _seed + 404)) * (1f - feet);
            traffic = Traffic * (1f - feet);
        }
    }
}
