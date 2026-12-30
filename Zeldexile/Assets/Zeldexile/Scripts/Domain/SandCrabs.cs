using System;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>What a crab is doing.</summary>
    public enum CrabMood { Buried, Peeking, Out, Fleeing }

    /// <summary>
    /// A maria-farinha, the pale crab of the dry sand. It lives by its hole: it feeds a few steps from it, runs home
    /// sideways when somebody comes near, and shows its eyes first when it thinks they are gone. It is only part of the
    /// beach: nobody can hurt it and it carries nothing.
    /// </summary>
    public struct SandCrab
    {
        /// <summary>The mouth of its hole and where it is, in region metres.</summary>
        public float HomeU, HomeV, U, V;
        /// <summary>Radians from north: where it looks. It walks to its side.</summary>
        public float Facing;
        /// <summary>0 under the sand, 1 standing on it.</summary>
        public float Risen;
        /// <summary>Metres per second now, and metres walked since the start (its legs follow them); negative to its left.</summary>
        public float Speed, Walked;
        public CrabMood Mood;
        /// <summary>0..1 how busy its claws are bringing sand to its mouth.</summary>
        public float Feeding;
        private float _goalU, _goalV, _timer;
        private uint _dice;

        /// <summary>It bolts from who is this close, and comes out again only when nobody is within Calm (m).</summary>
        public const float Shy = 5.5f, Calm = 9f;
        /// <summary>A runner is heard from farther (m for each m/s).</summary>
        public const float Alarm = 0.7f;
        public const float Stroll = 0.42f, Dash = 3.1f;
        /// <summary>How far from its hole it feeds (m).</summary>
        public const float Range = 2.4f;

        public static SandCrab At(float u, float v, uint seed)
        {
            var crab = new SandCrab { HomeU = u, HomeV = v, U = u, V = v, _goalU = u, _goalV = v, _dice = seed | 1u };
            crab.Facing = crab.Roll(0f, 6.2832f);
            // Half of them are already out when somebody first sees the beach.
            if (crab.Roll(0f, 1f) < 0.62f)
            {
                crab.Mood = CrabMood.Out;
                crab.Risen = 1f;
                crab.NextGoal();
                crab.U = crab._goalU;
                crab.V = crab._goalV;
                crab._timer = crab.Roll(0.2f, 3f);
            }
            else crab._timer = crab.Roll(1f, 9f);
            return crab;
        }

        private float Roll(float from, float to)
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return from + (to - from) * (_dice & 0xffffff) / 16777216f;
        }

        private void NextGoal()
        {
            float a = Roll(0f, 6.2832f), r = Roll(0.35f, Range);
            _goalU = HomeU + (float)Math.Sin(a) * r;
            _goalV = HomeV + (float)Math.Cos(a) * r;
        }

        /// <param name="away">Metres to whoever may frighten it, and how fast they move (m/s).</param>
        public void Step(float dt, float away, float pace)
        {
            var near = Shy + Alarm * pace;
            _timer -= dt;
            Speed = 0f;
            Feeding = RegionMath.Clamp01(Feeding + (Mood == CrabMood.Out && _timer > 0f && _still ? dt * 2.5f : -dt * 6f));
            switch (Mood)
            {
                case CrabMood.Buried:
                    Risen = Math.Max(0f, Risen - dt * 5f);
                    if (away < Calm) _timer = Math.Max(_timer, 2.5f);
                    if (_timer > 0f) break;
                    Mood = CrabMood.Peeking;
                    _timer = Roll(1.4f, 4.5f);
                    break;
                case CrabMood.Peeking:
                    Risen = Math.Min(0.42f, Risen + dt * 0.5f);
                    if (away < near)
                    {
                        Hide();
                        break;
                    }
                    if (_timer > 0f) break;
                    Mood = CrabMood.Out;
                    NextGoal();
                    _still = false;
                    break;
                case CrabMood.Out:
                    Risen = Math.Min(1f, Risen + dt * 1.6f);
                    if (away < near)
                    {
                        Mood = CrabMood.Fleeing;
                        _still = false;
                        break;
                    }
                    if (_still)
                    {
                        if (_timer > 0f) break;
                        _still = false;
                        NextGoal();
                    }
                    else if (Go(_goalU, _goalV, Stroll, 2.6f, dt))
                    {
                        _still = true;
                        _timer = Roll(1.2f, 6.5f);
                    }
                    break;
                default:
                    Risen = 1f;
                    if (Go(HomeU, HomeV, Dash, 14f, dt)) Hide();
                    break;
            }
        }

        private bool _still;

        private void Hide()
        {
            Mood = CrabMood.Buried;
            _timer = Roll(4f, 12f);
        }

        /// <summary>Sideways towards a spot, turning its nearer flank to it. True on arrival.</summary>
        private bool Go(float u, float v, float speed, float turn, float dt)
        {
            float du = u - U, dv = v - V, left = (float)Math.Sqrt(du * du + dv * dv);
            if (left < 0.03f)
            {
                U = u;
                V = v;
                return true;
            }
            // The heading of its right side is Facing + 90 degrees.
            var way = (float)Math.Atan2(du, dv);
            float right = Wrap(way - Facing - 1.5708f), port = Wrap(way - Facing + 1.5708f);
            var side = Math.Abs(right) <= Math.Abs(port) ? 1f : -1f;
            var off = side > 0f ? right : port;
            var step = turn * dt;
            Facing = Wrap(Facing + Math.Max(-step, Math.Min(step, off)));
            // It starts before it has turned all the way, but never walks nose first.
            var go = speed * RegionMath.Clamp01(1.3f - Math.Abs(off));
            var done = Math.Min(left, go * dt);
            U += du / left * done;
            V += dv / left * done;
            Speed = side * go;
            Walked += side * done;
            return false;
        }

        private static float Wrap(float a)
        {
            while (a > 3.14159265f) a -= 6.2831853f;
            while (a < -3.14159265f) a += 6.2831853f;
            return a;
        }
    }

    /// <summary>Where the holes of the crabs are: in colonies along the dry sand above the reach of the waves, each at a spot
    /// that only depends on the seed.</summary>
    public static class SandCrabs
    {
        /// <summary>One hole at most in each square of this size (m).</summary>
        public const float Cell = 6.5f;

        public static bool TryHole(HeightField field, int i, int j, out float u, out float v)
        {
            var seed = field.Data.seed;
            u = (i + RegionMath.Hash01(seed, 8101, i, j)) * Cell;
            v = (j + RegionMath.Hash01(seed, 8102, i, j)) * Cell;
            if (!field.Contains(u, v)) return false;
            ref var s = ref field.Nearest(u, v);
            if (!IsDry(s) || s.PathDistance < 3.5f) return false;
            // Colonies with bare sand between them.
            var crowd = RegionMath.Fbm(u / 34f, v / 34f, seed + 8103, 2) + 0.34f;
            if (RegionMath.Hash01(seed, 8104, i, j) > crowd * 1.5f || field.NormalY(u, v) < 0.96f) return false;
            foreach (var site in ValleySites.Of(field.Data.id))
                if ((site.U - u) * (site.U - u) + (site.V - v) * (site.V - v) < site.Clearing * site.Clearing) return false;
            foreach (var house in BuildingSites.Of(field.Data.id))
                if ((house.U - u) * (house.U - u) + (house.V - v) * (house.V - v) < house.Clearing * house.Clearing) return false;
            return true;
        }

        /// <summary>Loose sand the waves do not reach.</summary>
        public static bool IsDry(in TerrainSample s) =>
            s.Water == WaterKind.None && s.Sand > 0.8f && s.LakeDistance > 7f && s.LakeDistance < 27f && s.StreamDistance > 4f && s.H > 0.4f && s.Cliff < 0.05f;
    }
}
