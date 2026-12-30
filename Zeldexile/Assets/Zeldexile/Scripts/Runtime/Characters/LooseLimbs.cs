using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// How one person's arms hang and swing, over whatever gait moves them. Angles in degrees; shares are 1 for the gait as it is.
    /// </summary>
    internal sealed class LimbManner
    {
        /// <summary>How far each arm swings. Nobody's two arms are twins.</summary>
        internal float SwingL = 1f, SwingR = 1f;
        /// <summary>The same of both at a walk alone, for a walk recorded with the arms held still.</summary>
        internal float SwingWalk = 1f;
        /// <summary>The upper arms off the body and the elbows' bend, walking and running.</summary>
        internal float Open, OpenRun, Fold, FoldRun;
        /// <summary>How far each shoulder rises as its own arm comes forward in a trot or a run, and sinks as it goes back.</summary>
        internal float RollRun;
        /// <summary>How much forearms and hands trail behind what carries them, and how closed the hands are.</summary>
        internal float Loose = 1f, Hand = 1f, Fist = 1f, FistRun = 1f;
        /// <summary>How different one swing is from the next.</summary>
        internal float Vary = 1f;
        /// <summary>The trot's arms brought nearer to the body and quieter than they were recorded, or null: as they were recorded.</summary>
        internal TrotArms Trot;
    }

    /// <summary>
    /// How a person carries the arms at a trot, laid over the recorded one, which throws the elbows out sideways (48 degrees) and
    /// opens and shuts them at each step. Each angle keeps a share of its swing about a middle of its own, in degrees.
    /// </summary>
    internal sealed class TrotArms
    {
        /// <summary>The upper arm: ahead (below zero, behind) and out from the side.</summary>
        internal float Reach = 1f, ReachAt, Out = 1f, OutAt;
        /// <summary>The elbow's bend, and how far the forearm points across the body.</summary>
        internal float Bend = 1f, BendAt, Across = 1f, AcrossAt;

        /// <summary>What the recording has in the middle of each swing.</summary>
        internal const float ReachWas = -29f, OutWas = 45f, BendWas = 87f, AcrossWas = 45f;
    }

    /// <summary>
    /// A weight on a spring that hangs from something that moves: it trails, passes and settles. The steps inside a frame are
    /// short, so it is the same swing at 30 and at 144 frames a second.
    /// </summary>
    internal struct Pendulum
    {
        private const float Longest = 1f / 240f;
        private float _at, _rate, _base;
        private bool _hangs;

        /// <summary>How far it is from where it hangs at rest.</summary>
        internal float Lag { get; private set; }

        internal void Clear() => this = default;

        /// <summary>Carried by <paramref name="held"/>.</summary>
        internal float Trail(float held, float stiff, float damp, float dt)
        {
            if (!_hangs) { (_at, _rate, _base, _hangs) = (held, 0f, held, true); return Lag = 0f; }
            if (dt <= 0f) return Lag;
            var steps = Mathf.Clamp(Mathf.CeilToInt(dt / Longest), 1, 32);
            var h = dt / steps;
            var speed = (held - _base) / dt;
            for (var i = 0; i < steps; i++)
            {
                _base += speed * h;
                _rate = (_rate + h * (stiff * stiff * (_base - _at) + 2f * damp * stiff * speed)) / (1f + 2f * damp * stiff * h + stiff * stiff * h * h);
                _at += _rate * h;
            }

            _base = held;
            return Lag = _at - held;
        }

        /// <summary>Pushed towards <paramref name="goal"/>, from a support that stands still.</summary>
        internal float Push(float goal, float stiff, float damp, float dt)
        {
            if (dt <= 0f) return Lag;
            var steps = Mathf.Clamp(Mathf.CeilToInt(dt / Longest), 1, 32);
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                _rate = (_rate + h * stiff * stiff * (goal - _at)) / (1f + 2f * damp * stiff * h + stiff * stiff * h * h);
                _at += _rate * h;
            }

            return Lag = _at;
        }
    }

    /// <summary>
    /// What one swing of an arm is unlike the one before. A new share of the reach, the bend, the opening and the turn is drawn at
    /// each end of the swing and eased in through it; neighbouring swings are alike, as a person's are. Now and then, for some
    /// strides, the whole carriage changes: an arm goes quiet, both swing wide, the hands drop. Never the same twice running.
    /// It has a dice of its own: the game's stays as it was.
    /// </summary>
    internal sealed class SwingVariety
    {
        internal enum Spell { Plain, LazyLeft, LazyRight, Wide, Calm, Dropped, High }

        internal struct Swing { internal float Reach, Fold, Open, Turn, Hand; }

        private struct Channel
        {
            internal Swing Goal;
            internal Pendulum Reach, Fold, Open, Turn, Hand;
        }

        private Channel _left, _right, _trunk;
        private uint _dice;
        private float _left4, _drift;
        private Pendulum _lazyL, _lazyR, _foldBoth;

        /// <summary>The spell on now, and how many there have been.</summary>
        internal Spell Now { get; private set; }
        internal int Spells { get; private set; }

        internal SwingVariety(int seed)
        {
            _dice = (uint)seed * 2654435761u + 0x9E3779B9u;
            if (_dice == 0u) _dice = 1u;
            _left4 = 3f + 4f * Roll();
            _drift = 100f * Roll();
        }

        private float Roll()
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return (_dice & 0xFFFFFF) / 16777216f;
        }

        /// <summary>-1..1, most often near the middle.</summary>
        private float Toss() => (Roll() + Roll() + Roll()) * (2f / 3f) - 1f;

        /// <summary>An arm has got to one end of its swing.</summary>
        internal void Turned(bool left)
        {
            if (left) Draw(ref _left);
            else Draw(ref _right);
        }

        /// <summary>A foot has landed.</summary>
        internal void Stepped() => Draw(ref _trunk);

        private void Draw(ref Channel channel)
        {
            const float memory = 0.45f, fresh = 1.3f;
            ref var g = ref channel.Goal;
            g.Reach = Mathf.Clamp(g.Reach * memory + Toss() * fresh, -1f, 1f);
            g.Fold = Mathf.Clamp(g.Fold * memory + Toss() * fresh, -1f, 1f);
            g.Open = Mathf.Clamp(g.Open * memory + Toss() * fresh, -1f, 1f);
            g.Turn = Mathf.Clamp(g.Turn * memory + Toss() * fresh, -1f, 1f);
            g.Hand = Mathf.Clamp(g.Hand * memory + Toss() * fresh, -1f, 1f);
        }

        /// <summary>Lets time pass. <paramref name="quick"/> is how fast a change comes in (1/s), <paramref name="mood"/> how much a spell does.</summary>
        internal void Tick(float quick, float mood, float dt, out Swing left, out Swing right, out Swing trunk)
        {
            _drift += dt;
            _left4 -= dt;
            if (_left4 <= 0f)
            {
                // A spell, then plain walking for a while, then another one.
                if (Now != Spell.Plain) (Now, _left4) = (Spell.Plain, 2.5f + 5f * Roll());
                else
                {
                    var next = (Spell)(1 + (int)(Roll() * 6f) % 6);
                    if (next == _last) next = (Spell)(1 + (int)next % 6);
                    (Now, _last, _left4) = (next, next, 2.8f + 3.6f * Roll());
                    Spells++;
                }
            }

            const float slow = 3.2f;
            var lazyL = _lazyL.Push(Now == Spell.LazyLeft ? -0.42f : Now == Spell.Wide ? 0.2f : Now == Spell.Calm ? -0.24f : 0f, slow, 1f, dt);
            var lazyR = _lazyR.Push(Now == Spell.LazyRight ? -0.42f : Now == Spell.Wide ? 0.2f : Now == Spell.Calm ? -0.24f : 0f, slow, 1f, dt);
            var fold = _foldBoth.Push(Now == Spell.Dropped ? -1f : Now == Spell.High ? 1f : 0f, slow, 1f, dt);
            Read(ref _left, quick, dt, lazyL * mood, fold, 0.13f, out left);
            Read(ref _right, quick, dt, lazyR * mood, fold, 7.71f, out right);
            Read(ref _trunk, quick, dt, 0f, 0f, 3.37f, out trunk);
        }

        private Spell _last;

        private void Read(ref Channel c, float quick, float dt, float lazy, float fold, float row, out Swing now)
        {
            // Under the swings, a slow change that no stride keeps time with.
            float Wander(float pace, float of) => Mathf.PerlinNoise(_drift * pace, row + of) * 2f - 1f;
            now.Reach = 0.2f * c.Reach.Push(c.Goal.Reach, quick, 1f, dt) + 0.12f * Wander(0.17f, 0f) + lazy;
            now.Fold = 0.65f * c.Fold.Push(c.Goal.Fold, quick, 1f, dt) + 0.5f * Wander(0.13f, 11f) + fold;
            now.Open = 0.7f * c.Open.Push(c.Goal.Open, quick, 1f, dt) + 0.5f * Wander(0.11f, 23f);
            now.Turn = c.Turn.Push(c.Goal.Turn, quick, 1f, dt);
            now.Hand = 0.6f * c.Hand.Push(c.Goal.Hand, quick, 1f, dt) + 0.6f * Wander(0.21f, 37f);
        }
    }

    /// <summary>
    /// Arms that hang from the shoulders instead of being placed: over the finished pose of a gait, from the ribs up. The gaits are
    /// recorded loops, the same at every stride and on every body. Here the forearm and the hand trail behind the upper arm and
    /// pass it, the arms stay behind as he sets off and swing on as he stops, go out in a turn, and the shoulders sink as a foot
    /// lands (<see cref="Pendulum"/>); each swing is a little unlike the last (<see cref="SwingVariety"/>); and each person has a
    /// way of their own (<see cref="LimbManner"/>). Hips, legs and feet are never touched: the soles stay where the gait put them.
    /// </summary>
    internal sealed class LooseLimbs
    {
        internal sealed class Limb
        {
            internal Transform Collar, Upper, Lower, Hand;
            /// <summary>The fingers, and how they were with the hand flat open.</summary>
            internal Transform[] Digits = System.Array.Empty<Transform>();
            internal Quaternion[] Flat = System.Array.Empty<Quaternion>();
            /// <summary>0..1: what is left to the arm and to the hand by what they carry.</summary>
            internal float Free = 1f, HandFree = 1f;
            /// <summary>0..1: how far it takes this person's own trot (<see cref="TrotArms"/>); not while it holds a shield up.</summary>
            internal float Trots = 1f;

            internal float Side, Middle, Edge, Way, FreeNow, HandNow, TrotNow;
            internal Pendulum Forearm, Palm, Fore, Across;
            internal bool Seen;
        }

        /// <summary>For tests and captures that compare one stride with another: the gaits as they were recorded.</summary>
        internal static bool Still;
        internal readonly LimbManner Manner;
        internal readonly SwingVariety Variety;
        private readonly Transform _root, _hips, _chest, _neck;
        private readonly Limb _left, _right;
        private Limb _step;

        /// <summary>The widths of the trunk that a fist goes round, on this body (m).</summary>
        internal float Wide = 0.222f, Deep = 0.19f, Fist = 0.07f;

        /// <summary>0..1: the arms are nobody else's now (no blow, no aim, no climb).</summary>
        internal float Weight;
        /// <summary>0..1: under way; 0 walk, 1 trot, 2 run.</summary>
        internal float Moving, Pace;
        /// <summary>0..1: how much of the pose is the recorded trot.</summary>
        internal float Jogging;
        /// <summary>How much quicker (and shorter) than the last this step is: 1 is the gait's own.</summary>
        internal float Tempo { get; private set; } = 1f;
        /// <summary>0..1: how much of this is on the arms now.</summary>
        internal float Loosened => _on * _going;
        internal Limb Left => _left;
        internal Limb Right => _right;

        private float _on, _going, _pace;
        private Vector3 _was, _speed, _pull;
        private bool _placed;
        private Pendulum _sink;

        internal LooseLimbs(Transform root, Transform hips, Transform chest, Transform neck, Limb left, Limb right, LimbManner manner, int seed)
        {
            (_root, _hips, _chest, _neck, _left, _right, Manner) = (root, hips, chest, neck, left, right, manner);
            _left.Side = -1f;
            _right.Side = 1f;
            Variety = new SwingVariety(seed);
            foreach (var limb in new[] { left, right })
            {
                limb.Flat = new Quaternion[limb.Digits.Length];
                for (var i = 0; i < limb.Flat.Length; i++) limb.Flat[i] = limb.Digits[i].localRotation;
            }
        }

        /// <summary>Values at the walk, the trot and the run.</summary>
        private float Paced(float walk, float trot, float run) => _pace < 1f ? Mathf.Lerp(walk, trot, _pace) : Mathf.Lerp(trot, run, _pace - 1f);

        /// <summary>Whether there is anything to do this frame.</summary>
        internal bool Awake => !Still && (_on > 0f || Weight > 0f);

        internal void Apply(float dt)
        {
            if (dt <= 0f || dt > 0.25f)
            {
                // A pause or a hitch: what hung in the air is not thrown about.
                _placed = false;
                if (dt <= 0f) return;
                dt = 0.25f;
            }

            _on = Mathf.MoveTowards(_on, Weight, dt * (Weight < _on ? 9f : 3.5f));
            _going = Mathf.Lerp(_going, Moving, 1f - Mathf.Exp(-5f * dt));
            _pace = Mathf.MoveTowards(_pace, Pace, dt * 4f);
            if (_on <= 0f)
            {
                Rest(_left);
                Rest(_right);
                _placed = false;
                Tempo = 1f;
                return;
            }

            Vector3 up = Vector3.up, ahead = Vector3.ProjectOnPlane(_root.forward, up).normalized, aside = Vector3.Cross(up, ahead);
            Carried(ahead, aside, dt, out var push, out var throwing, out var sink);
            Variety.Tick(Paced(7f, 11f, 13f), Paced(1f, 0.7f, 0.5f), dt, out var left, out var right, out var trunk);
            var on = Mathf.SmoothStep(0f, 1f, _on);
            var alive = on * _going;
            var vary = alive * Manner.Vary * Paced(1.1f, 0.95f, 0.8f);
            Tempo = 1f + 0.018f * trunk.Fold * vary;

            // The ribs: a little more or less turn and sway than the last step. The head does not follow them.
            if (_chest != null && _neck != null && vary > 0f)
            {
                var head = _neck.rotation;
                var turn = Quaternion.AngleAxis(1.5f * trunk.Turn * vary, up) * Quaternion.AngleAxis(0.9f * trunk.Open * vary, ahead) * Quaternion.AngleAxis(0.8f * trunk.Hand * vary, aside);
                _chest.rotation = turn * _chest.rotation;
                _neck.rotation = Quaternion.Slerp(_neck.rotation, head, 0.8f);
            }

            Swing(_left, left, ahead, aside, push, throwing, sink, on, alive, vary, Manner.SwingL * Paced(Manner.SwingWalk, 1f, 1f), dt);
            Swing(_right, right, ahead, aside, push, throwing, sink, on, alive, vary, Manner.SwingR * Paced(Manner.SwingWalk, 1f, 1f), dt);
        }

        private static void Rest(Limb limb)
        {
            limb.Forearm.Clear();
            limb.Palm.Clear();
            limb.Fore.Clear();
            limb.Across.Clear();
            limb.Seen = false;
        }

        /// <summary>What the body's own changes of speed do to a weight that hangs from it.</summary>
        private void Carried(Vector3 ahead, Vector3 aside, float dt, out float push, out float throwing, out float sink)
        {
            var at = _root.position;
            var moved = at - _was;
            _was = at;
            var chest = _chest != null ? _chest.position.y - at.y : 0f;
            if (!_placed || moved.sqrMagnitude > 1f)
            {
                _placed = true;
                _speed = Vector3.zero;
                _pull = Vector3.zero;
                _sink.Clear();
                _sink.Trail(chest, 28f, 0.5f, dt);
                (push, throwing, sink) = (0f, 0f, 0f);
                _fresh = 2;
                return;
            }

            var speed = Vector3.ProjectOnPlane(moved, Vector3.up) / dt;
            // The first speed after a jump of the camera or of the map is not a start.
            if (_fresh > 0) { _fresh--; _speed = speed; }
            var pull = Vector3.ClampMagnitude((speed - _speed) / dt, 16f);
            _speed = speed;
            _pull = Vector3.Lerp(_pull, pull, 1f - Mathf.Exp(-16f * dt));
            push = -1.35f * Mathf.Clamp(Vector3.Dot(_pull, ahead), -10f, 10f);
            throwing = -1.15f * Mathf.Clamp(Vector3.Dot(_pull, aside), -8f, 8f);
            sink = 4f * (float)System.Math.Tanh(_sink.Trail(chest, 22f, 0.6f, dt) * 40f);
        }

        private int _fresh;

        private void Swing(Limb arm, in SwingVariety.Swing unlike, Vector3 ahead, Vector3 aside, float push, float throwing, float sink,
            float on, float alive, float vary, float reach, float dt)
        {
            if (arm.Upper == null || arm.Lower == null || arm.Hand == null) return;
            arm.FreeNow = Mathf.MoveTowards(arm.FreeNow, arm.Free, dt * 5f);
            arm.HandNow = Mathf.MoveTowards(arm.HandNow, arm.HandFree, dt * 7f);
            arm.TrotNow = Mathf.MoveTowards(arm.TrotNow, arm.Trots, dt * 5f);
            if (!arm.Seen) (arm.FreeNow, arm.HandNow, arm.TrotNow) = (arm.Free, arm.HandFree, arm.Trots);
            var free = arm.FreeNow;
            var side = arm.Side;

            float Angle(Vector3 v) => Mathf.Atan2(Vector3.Dot(v, ahead), Mathf.Max(0.02f, -v.y)) * Mathf.Rad2Deg;
            var before = Missing(arm, ahead, aside, out _);
            Gather(arm, ahead, aside, on * Jogging * arm.TrotNow);
            var swing = Angle(arm.Lower.position - arm.Upper.position);
            Turns(arm, swing, dt);

            // The upper arm: its own reach about the middle of its swing, and what the body's start, stop and turn do to it.
            var fore = (swing - arm.Middle) * ((reach - 1f) * alive + unlike.Reach * vary)
                + arm.Fore.Push(push, 6.8f, 0.42f, dt) * on * Paced(1f, 0.7f, 0.5f);
            var open = Paced(Manner.Open, Manner.OpenRun, Manner.OpenRun) * alive + 2.4f * unlike.Open * vary
                + side * arm.Across.Push(throwing, 7.5f, 0.45f, dt) * on * Paced(1f, 0.8f, 0.6f);
            // An arm that comes in against the side stops there.
            open = open < 0f ? 5f * (Mathf.Exp(open / 5f) - 1f) : open;
            var collar = sink * on + 1.1f * unlike.Turn * vary + Mathf.Min(1f, _pace) * Manner.RollRun * Mathf.Clamp((swing - arm.Middle) / 30f, -1f, 1f) * alive;
            if (arm.Collar != null)
            {
                // The shoulder rises and sinks; the arm goes on hanging from it, or the hand would be thrown against the hip.
                var hangs = arm.Upper.rotation;
                arm.Collar.rotation = Quaternion.AngleAxis(side * collar * free, ahead) * arm.Collar.rotation;
                arm.Upper.rotation = hangs;
            }

            arm.Upper.rotation = Quaternion.AngleAxis(side * open * free, ahead) * Quaternion.AngleAxis(-fore * free, aside)
                * Quaternion.AngleAxis(-side * 3f * unlike.Turn * vary * free, (arm.Lower.position - arm.Upper.position).normalized) * arm.Upper.rotation;

            // The forearm hangs from the elbow and only hinges there.
            Vector3 upper = (arm.Lower.position - arm.Upper.position).normalized, lower = (arm.Hand.position - arm.Lower.position).normalized;
            var trail = arm.Forearm.Trail(Angle(upper), Paced(12.5f, 21f, 27f), 0.5f, dt) * Manner.Loose * Paced(0.9f, 0.75f, 0.7f);
            var fold = Mathf.Clamp(trail, -13f, 13f) * on + Paced(Manner.Fold, Manner.FoldRun, Manner.FoldRun) * alive + Paced(5.5f, 6.5f, 6f) * unlike.Fold * vary;
            var bend = Vector3.Angle(upper, lower);
            // A loose elbow never locks and never folds shut.
            fold = Soft(bend + fold * free, Mathf.Min(bend, 8f), 5f) - bend;
            fold = Mathf.Min(fold, Mathf.Max(0f, 122f - bend));
            var hinge = Vector3.Cross(upper, lower);
            hinge = Vector3.Lerp(-aside, hinge.normalized, Mathf.InverseLerp(4f, 14f, bend)).normalized;
            arm.Lower.rotation = Quaternion.AngleAxis(fold, hinge) * arm.Lower.rotation;

            // Never nearer to the body than the gait had the fist, unless there is room.
            var after = Missing(arm, ahead, aside, out var beside);
            var give = (Soft(after, 0f, 0.012f) - Soft(before, 0f, 0.012f)) * beside;
            if (give > 0f)
            {
                var drop = Mathf.Max(0.12f, arm.Upper.position.y - arm.Hand.position.y);
                arm.Upper.rotation = Quaternion.AngleAxis(side * Mathf.Min(18f, Mathf.Atan2(give, drop) * Mathf.Rad2Deg), ahead) * arm.Upper.rotation;
            }

            // And the hand from the wrist, last of all.
            var hold = on * free * arm.HandNow;
            lower = (arm.Hand.position - arm.Lower.position).normalized;
            var palm = arm.Palm.Trail(Mathf.Atan2(Vector3.Dot(lower, ahead), -lower.y) * Mathf.Rad2Deg, Paced(15f, 24f, 30f), 0.42f, dt) * Manner.Hand;
            palm = Mathf.Clamp(palm, -11f, 11f) + 3.5f * unlike.Hand * vary;
            arm.Hand.rotation = Quaternion.AngleAxis(-palm * hold, aside) * arm.Hand.rotation;
            var grip = Mathf.Clamp((Paced(Manner.Fist, Manner.FistRun, Manner.FistRun) - 1f) * alive + 0.16f * unlike.Hand * vary, -0.5f, 0.3f) * hold;
            if (Mathf.Abs(grip) > 0.001f)
                for (var i = 0; i < arm.Digits.Length; i++)
                    arm.Digits[i].localRotation = Quaternion.SlerpUnclamped(arm.Flat[i], arm.Digits[i].localRotation, 1f + grip);
        }

        /// <summary>The recorded trot's arm, brought to the way this person carries it (<see cref="TrotArms"/>).</summary>
        private void Gather(Limb arm, Vector3 ahead, Vector3 aside, float weight)
        {
            var trot = Manner.Trot;
            if (trot == null || weight <= 0f) return;
            var outward = aside * arm.Side;
            float To(float angle, float share, float middle, float was) => Mathf.Lerp(angle, middle + share * (angle - was), weight);

            var upper = (arm.Lower.position - arm.Upper.position).normalized;
            var reach = To(Mathf.Atan2(Vector3.Dot(upper, ahead), -upper.y) * Mathf.Rad2Deg, trot.Reach, trot.ReachAt, TrotArms.ReachWas) * Mathf.Deg2Rad;
            var open = To(Mathf.Asin(Mathf.Clamp(Vector3.Dot(upper, outward), -1f, 1f)) * Mathf.Rad2Deg, trot.Out, trot.OutAt, TrotArms.OutWas) * Mathf.Deg2Rad;
            var hangs = outward * Mathf.Sin(open) + (ahead * Mathf.Sin(reach) + Vector3.down * Mathf.Cos(reach)) * Mathf.Cos(open);
            arm.Upper.rotation = Quaternion.FromToRotation(upper, hangs) * arm.Upper.rotation;

            // The forearm comes ahead beside the ribs: with the elbow in, the recorded one would lie across the belly.
            var lower = (arm.Hand.position - arm.Lower.position).normalized;
            var straight = Vector3.ProjectOnPlane(ahead, hangs).normalized;
            var inward = Vector3.Cross(hangs, straight);
            if (Vector3.Dot(inward, outward) > 0f) inward = -inward;
            var across = Mathf.Atan2(Vector3.Dot(lower, inward), Vector3.Dot(lower, straight)) * Mathf.Rad2Deg;
            arm.Upper.rotation = Quaternion.AngleAxis(To(across, trot.Across, trot.AcrossAt, TrotArms.AcrossWas) - across, Vector3.Cross(straight, inward)) * arm.Upper.rotation;

            lower = (arm.Hand.position - arm.Lower.position).normalized;
            var bend = Vector3.Angle(hangs, lower);
            if (bend > 4f) arm.Lower.rotation = Quaternion.AngleAxis(To(bend, trot.Bend, trot.BendAt, TrotArms.BendWas) - bend, Vector3.Cross(hangs, lower)) * arm.Lower.rotation;
        }

        /// <summary>Follows the arm to each end of its swing, where the next one begins to be unlike it.</summary>
        private void Turns(Limb arm, float swing, float dt)
        {
            if (!arm.Seen)
            {
                (arm.Middle, arm.Edge, arm.Way, arm.Seen) = (swing, swing, 0f, true);
                return;
            }

            arm.Middle = Mathf.Lerp(arm.Middle, swing, 1f - Mathf.Exp(-Paced(1.6f, 2.2f, 2.6f) * dt));
            const float sure = 2.5f;
            if (arm.Way >= 0f && swing > arm.Edge || arm.Way <= 0f && swing < arm.Edge)
            {
                if (arm.Way == 0f && Mathf.Abs(swing - arm.Edge) > sure) arm.Way = Mathf.Sign(swing - arm.Edge);
                if (arm.Way != 0f) arm.Edge = swing;
            }
            else if (arm.Way != 0f && Mathf.Abs(swing - arm.Edge) > sure)
            {
                (arm.Way, arm.Edge) = (-arm.Way, swing);
                Variety.Turned(arm == _left);
                // The arms turn with the steps.
                if (_step == null || _step == arm) { _step = arm; Variety.Stepped(); }
            }
        }

        /// <summary>How far inside the shirt this fist is; less than nothing outside it (m).</summary>
        private float Missing(Limb arm, Vector3 ahead, Vector3 aside, out float beside)
        {
            beside = 0f;
            if (_hips == null || _neck == null) return -1f;
            var fist = arm.Hand.position + (arm.Hand.position - arm.Lower.position).normalized * Fist;
            Vector3 low = _hips.position, high = _neck.position;
            var off = fist - Vector3.Lerp(low, high, (fist.y - low.y) / Mathf.Max(0.1f, high.y - low.y));
            float forward = Vector3.Dot(off, ahead), outward = Vector3.Dot(off, aside) * arm.Side;
            var depth = 1f - forward * forward / (Deep * Deep);
            // Before or behind the body there is room for it: the trunk is met little by little, never from one frame to the next.
            beside = Mathf.SmoothStep(0f, 1f, depth / 0.6f);
            return Wide * Mathf.Sqrt(Mathf.Max(0f, depth)) - outward;
        }

        /// <summary>The greater of the two, without a corner.</summary>
        private static float Soft(float value, float least, float ease)
        {
            var x = (value - least) / ease;
            return x > 20f ? value : least + ease * Mathf.Log(1f + Mathf.Exp(x));
        }
    }
}
