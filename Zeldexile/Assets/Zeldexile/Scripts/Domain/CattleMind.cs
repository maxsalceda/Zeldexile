using System;
using System.Collections.Generic;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>What a cow of the corral does with its day: grazes, chews, drinks, walks a little further, and lies down at dusk to sleep
    /// until dawn. Places are metres to the east and to the north of the middle of the pasture; yaw is clockwise from north.</summary>
    public sealed class CattleMind
    {
        public enum Doing { Stand, Graze, Drink, Walk, LieDown, Lie, Sleep, Rise }

        /// <summary>From the middle of a grown cow to its muzzle (m), its pace (m/s), how fast it turns (degrees/s) and how much room it keeps.</summary>
        public const float Half = 1.35f, Pace = 0.66f, Turn = 34f, Room = 2.5f;
        /// <summary>As long as the clips: vaca_deitar and vaca_levantar.</summary>
        public const float LieDownSeconds = 3.5f, RiseSeconds = 3f;

        private readonly Random _dice;
        private readonly float _lag;
        private P2 _goal;
        private float _left, _goalYaw, _lastHour = -1f, _stuck;
        private bool _thirsty;

        public P2 At { get; private set; }
        public float Yaw { get; private set; }
        public Doing Now { get; private set; }
        /// <summary>Metres per second over the ground, and degrees per second it turns.</summary>
        public float Speed { get; private set; }
        public float Spin { get; private set; }
        /// <summary>Size beside a grown cow.</summary>
        public float Size { get; }
        public bool IsDown => Now == Doing.LieDown || Now == Doing.Lie || Now == Doing.Sleep || Now == Doing.Rise;

        public CattleMind(P2 at, float yaw, float size, int seed)
        {
            _dice = new Random(seed);
            At = at;
            Yaw = yaw;
            Size = size;
            // No two lie down or get up at once.
            _lag = 0.05f + 0.32f * (float)_dice.NextDouble();
            _left = 2f + 8f * (float)_dice.NextDouble();
            Now = Doing.Graze;
        }

        /// <summary>Whether a cow lies down at this hour.</summary>
        public bool Rests(float hour) => hour >= 19.3f + _lag || hour < 5.2f + _lag;

        /// <summary>One step of the day. hero: where he stands, if he is near; others: the herd, itself included.</summary>
        public void Step(float dt, float hour, P2? hero, IReadOnlyList<CattleMind> others)
        {
            var gap = _lastHour < 0f ? 24f : Math.Abs(hour - _lastHour);
            // The clock was moved: it is found as that hour finds it. Midnight is no jump.
            if (Math.Min(gap, 24f - gap) > 0.25f || _lastHour < 0f) Settle(hour);
            _lastHour = hour;
            Speed = 0f;
            Spin = 0f;
            _left -= dt;
            var rests = Rests(hour);
            switch (Now)
            {
                case Doing.LieDown:
                    if (_left <= 0f) Do(Doing.Lie, 40f + 60f * Roll());
                    return;
                case Doing.Lie:
                    if (!rests) { if (_left <= 0f || hour < 12f) Do(Doing.Rise, RiseSeconds); }
                    else if (_left <= 0f) Do(Doing.Sleep, 0f);
                    return;
                case Doing.Sleep:
                    if (!rests) Do(Doing.Rise, RiseSeconds);
                    return;
                case Doing.Rise:
                    if (_left <= 0f) Do(Doing.Stand, 4f + 5f * Roll());
                    return;
            }

            var close = hero.HasValue && Reach(hero.Value) < 0.95f;
            if (Now == Doing.Walk)
            {
                // It lets people by, and a step that would push another one is not taken.
                P2 at = At;
                float yaw = Yaw, gapWas = Gap(others);
                if (!close) Walk(dt);
                var gapNow = close ? gapWas : Gap(others);
                if (Now != Doing.Walk) return;
                if (!close && (gapNow > 0.8f || gapNow >= gapWas)) { _stuck = 0f; return; }
                At = at;
                Yaw = yaw;
                Speed = 0f;
                Spin = 0f;
                if (!close) Aside(dt, others, gapWas);
                if ((_stuck += dt) > 4f) Do(Doing.Stand, 2f + 4f * Roll());
                return;
            }

            if (_left > 0f) return;
            if (rests)
            {
                Do(Doing.LieDown, LieDownSeconds);
                return;
            }
            if (Now == Doing.Stand && Roll() < 0.62f) { Do(Doing.Graze, 12f + 16f * Roll()); return; }
            if (!close && Choose(others)) { Do(Doing.Walk, 60f); return; }
            Do(Now == Doing.Stand ? Doing.Graze : Doing.Stand, 6f + 8f * Roll());
        }

        /// <summary>From a point to the body, a line from the rump to the muzzle (m).</summary>
        public float Reach(P2 p)
        {
            var f = Facing(Yaw) * (Half * Size);
            return RegionMath.SegmentDistance(p, At - f, At + f, out _);
        }

        public static P2 Facing(float yaw) => new P2((float)Math.Sin(yaw * Math.PI / 180.0), (float)Math.Cos(yaw * Math.PI / 180.0));

        private float Roll() => (float)_dice.NextDouble();

        private void Do(Doing what, float seconds)
        {
            Now = what;
            _left = seconds;
            _stuck = 0f;
        }

        private void Settle(float hour)
        {
            if (Rests(hour)) Do(hour > 21f || hour < 5f ? Doing.Sleep : Doing.Lie, 40f);
            else Do(Roll() < 0.6f ? Doing.Graze : Doing.Stand, 3f + 12f * Roll());
        }

        // Crowded: a few steps sideways, away from whoever is nearest, until there is room to turn.
        private void Aside(float dt, IReadOnlyList<CattleMind> others, float gap)
        {
            CattleMind near = null;
            foreach (var other in others) if (other != this && (near == null || other.Reach(At) < near.Reach(At))) near = other;
            if (near == null) return;
            var away = At - near.At;
            var f = Facing(Yaw);
            var side = new P2(f.v, -f.u) * (away.u * f.v - away.v * f.u >= 0f ? 1f : -1f);
            foreach (var way in new[] { side, away * (1f / Math.Max(0.1f, away.Length)), f * -1f })
            {
                var from = At;
                At += way * (0.24f * dt);
                var nose = At + f * (Half * Size);
                var tail = At - f * (Half * Size);
                if (Math.Min(Corral.Within(nose.u, nose.v), Corral.Within(tail.u, tail.v)) > 0.4f && Gap(others) > gap) { Speed = 0.24f; return; }
                At = from;
            }
        }

        // Whether the straight way there passes clear of the others.
        private bool Clear(P2 spot, IReadOnlyList<CattleMind> others)
        {
            foreach (var other in others)
            {
                if (other == this) continue;
                var here = other.Reach(At);
                for (var k = 1; k <= 8; k++)
                    if (other.Reach(At + (spot - At) * (k / 8f)) < Math.Min(1.25f, here)) return false;
            }
            return true;
        }

        // From the muzzle, the middle and the rump to the nearest of the others.
        private float Gap(IReadOnlyList<CattleMind> others)
        {
            var f = Facing(Yaw) * (Half * Size);
            var gap = float.MaxValue;
            foreach (var other in others)
                if (other != this) gap = Math.Min(gap, Math.Min(other.Reach(At + f), Math.Min(other.Reach(At), other.Reach(At - f))));
            return gap;
        }

        // A new place: not far, away from the fence, from the others, from the gate and from the wood of the trough.
        private bool Choose(IReadOnlyList<CattleMind> others)
        {
            var drank = Now == Doing.Drink;
            _thirsty = false;
            if (!drank && Roll() < 0.38f)
            {
                var side = Roll() < 0.5f ? -0.42f : 0.42f;
                var (x, z) = Corral.Trough.Out(side, -(0.34f + 1.12f * Size));
                var spot = new P2(x, z);
                if (Free(spot, others, 1.5f) && Clear(spot, others)) { Aim(spot, Corral.Trough.Yaw); _thirsty = true; return true; }
            }
            for (var i = 0; i < 24; i++)
            {
                var spot = At + Facing(360f * Roll()) * (2.2f + 5.5f * Roll());
                if (Corral.Within(spot.u, spot.v) < Half + 0.35f || !Free(spot, others, Room) || !Clear(spot, others)) continue;
                if (P2.Distance(spot, new P2(0f, 5.4f)) < 2.6f || P2.Distance(spot, new P2(Corral.Trough.East, Corral.Trough.North)) < 2.7f) continue;
                Aim(spot, float.NaN);
                return true;
            }
            return false;
        }

        private void Aim(P2 spot, float yaw)
        {
            _goal = spot;
            _goalYaw = yaw;
        }

        private bool Free(P2 spot, IReadOnlyList<CattleMind> others, float room)
        {
            foreach (var other in others)
                if (other != this && (P2.Distance(spot, other.At) < room || other.Now == Doing.Walk && P2.Distance(spot, other._goal) < room)) return false;
            return true;
        }

        private void Walk(float dt)
        {
            var way = _goal - At;
            var far = way.Length;
            var arrived = far < 0.12f || _left <= 0f;
            var heading = arrived ? _goalYaw : (float)(Math.Atan2(way.u, way.v) * 180.0 / Math.PI);
            if (arrived && (float.IsNaN(_goalYaw) || _left <= 0f)) { Arrive(); return; }
            var off = Wrap(heading - Yaw);
            var most = Turn * dt;
            var turn = Math.Max(-most, Math.Min(most, off));
            Yaw = Wrap(Yaw + turn);
            Spin = turn / dt;
            if (arrived) { if (Math.Abs(off) < 1f) Arrive(); return; }
            // It turns first and then sets off; the last steps are slower.
            Speed = Pace * Size * Math.Max(0f, 1f - Math.Abs(off) / 38f) * Math.Min(1f, 0.35f + far * 0.9f);
            At += Facing(Yaw) * Math.Min(Speed * dt, far);
        }

        private void Arrive()
        {
            if (_thirsty) Do(Doing.Drink, 9f + 9f * Roll());
            else Do(Roll() < 0.75f ? Doing.Graze : Doing.Stand, 10f + 16f * Roll());
        }

        private static float Wrap(float a)
        {
            while (a > 180f) a -= 360f;
            while (a < -180f) a += 360f;
            return a;
        }
    }
}
