using System;
using System.Collections.Generic;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>What the dog of the camp walks on. In the game it is the navigation mesh; in the tests, an open field.</summary>
    public interface IDogGround
    {
        /// <summary>The corners of the way from one place to another, the last one included; empty when there is none.</summary>
        IReadOnlyList<P2> Way(P2 from, P2 to);
        /// <summary>How far a step from one place to another may go without leaving the ground.</summary>
        P2 Slide(P2 from, P2 to);
    }

    /// <summary>What Sereno, the dog of the camp, does with his day: wanders from one friend to another, noses about, naps, sleeps by the fire at night,
    /// runs to whoever comes back, asks to play, takes a caress and brings back a stick. Places are metres to the east and to the north of the fire;
    /// yaw is clockwise from north. It says which clip is on and at which second; nothing here is drawn.</summary>
    public sealed class DogMind
    {
        /// <summary>One clip each, in the order of the files (CampDog).</summary>
        public enum Doing { Stand, Walk, Trot, Run, Chase, SitDown, Sit, SitUp, LieDown, Lie, LieUp, Sleep, Wake, Bow, Leap, Roll, Bark, Scratch, Shake, Sniff, Grab, Release, Caress, Paw }

        private enum Posture { Up, Seated, Lying, Asleep }

        /// <summary>From the middle of the body to the chest (m) and the room left between him and whoever he meets.</summary>
        public const float Half = 0.62f, Room = 0.62f;
        /// <summary>Ground covered by one turn of each gait (m), as in Tools/Cachorro/cao_gestos.py, and how fast he goes (m/s).</summary>
        public const float WalkCycle = 0.95f, TrotCycle = 1.42f, RunCycle = 1.95f, WalkPace = 0.95f, TrotPace = 2.5f, RunPace = 4.6f;
        /// <summary>Seconds into cachorro_pegar and cachorro_largar at which the teeth close on the stick and open.</summary>
        public const float GrabAt = 0.54f, ReleaseAt = 0.46f;
        /// <summary>Seconds of cachorro_latir at which he barks.</summary>
        public static readonly float[] Barks = { 0.26f, 0.78f };
        /// <summary>Half a turn takes 0.72 s when he goes after his own tail (degrees/s).</summary>
        public const float ChaseTurn = 250f;
        /// <summary>From how near he knows the hero, how long without him makes a welcome, and how far the hero may go before he gives up on him.</summary>
        public const float Knows = 11f, Missed = 60f, TooFar = 24f;
        /// <summary>How near the hero he sits for a caress (m, from the middle of the body).</summary>
        public const float Arm = 0.86f;
        /// <summary>Between two invitations to play (s), and how long he waits for the stick to be thrown.</summary>
        public const float InviteRest = 75f, Patience = 16f;

        private readonly struct Task
        {
            internal readonly Doing Act;
            internal readonly P2? At;
            internal readonly float? Yaw;
            internal readonly float Pace, Seconds, Near;
            /// <summary>Goes to the hero, wherever he has moved to, or to the stick.</summary>
            internal readonly bool ToHero, ToStick;

            internal Task(Doing act, float seconds = 0f, P2? at = null, float? yaw = null, float pace = WalkPace, float near = 0.12f, bool toHero = false, bool toStick = false)
            {
                Act = act;
                Seconds = seconds;
                At = at;
                Yaw = yaw;
                Pace = pace;
                Near = near;
                ToHero = toHero;
                ToStick = toStick;
            }
        }

        private readonly float[] _lengths;
        private readonly IDogGround _ground;
        private readonly Random _dice;
        private readonly Queue<Task> _tasks = new Queue<Task>();
        private readonly List<P2> _way = new List<P2>();
        private Task _task;
        private bool _acting, _arrived, _near, _waits;
        private float _left, _blocked, _crowded, _replan, _lastHour = -1f, _away = 999f, _company, _sincePlay = 40f, _spin, _goalYaw;
        private P2 _goal;
        private int _last = -1, _before = -1;
        private float _interest, _bored;

        public P2 At { get; private set; }
        public float Yaw { get; private set; }
        public Doing Now { get; private set; }
        /// <summary>Second of the clip that is on. The gaits have <see cref="Stride"/> instead.</summary>
        public float Time { get; private set; }
        /// <summary>0..1 round the steps, the same for the three gaits so that no foot jumps between them.</summary>
        public float Stride { get; private set; }
        public float Speed { get; private set; }
        /// <summary>The hour jumped: what he does now is to be shown at once.</summary>
        public bool Jumped { get; private set; }
        /// <summary>0..1: how happy the tail is, and how much he pants.</summary>
        public float Joy { get; private set; }
        public float Pant { get; private set; }
        /// <summary>The head goes after the hero.</summary>
        public bool Watches { get; private set; }
        public bool Carrying { get; private set; }
        /// <summary>Where the stick lies; empty while it flies or is in his mouth.</summary>
        public P2? Stick { get; private set; }
        /// <summary>Where the hero is trying to go (m/s), even when the dog is what stops him.</summary>
        public P2 HeroWish;
        /// <summary>The stick is at the feet of the hero and he waits for it to be thrown.</summary>
        public bool Expects => _waits && !Carrying && Stick.HasValue;
        public bool Asleep => Now == Doing.Sleep;
        public bool Moves => Now == Doing.Walk || Now == Doing.Trot || Now == Doing.Run;
        public bool Petted => _task.Act == Doing.Caress && (Now == Doing.Caress || _acting && PostureOf(Now) != Posture.Up);

        /// <summary>lengths: of each clip (s), in the order of <see cref="Doing"/>.</summary>
        public DogMind(float[] lengths, IDogGround ground, P2 stick, int seed)
        {
            if (lengths.Length != Enum.GetValues(typeof(Doing)).Length) throw new ArgumentException("one length for each clip");
            _lengths = lengths;
            _ground = ground;
            _dice = new Random(seed);
            Stick = stick;
            At = Den.At;
            Yaw = Den.Yaw;
            _task = new Task(Doing.Lie, 6f);
            _arrived = true;
        }

        // ------------------------------------------------------------------------------------------------ places

        private readonly struct Place
        {
            internal readonly P2 At;
            internal readonly float Yaw;

            internal Place(Encampment.Piece piece, float right, float front, float yaw)
            {
                var (east, north) = piece.Out(right, front);
                At = new P2(east, north);
                Yaw = piece.Yaw + yaw;
            }
        }

        private static readonly Place Den = new Place(Encampment.Den, 0f, -0.12f, 0f);
        /// <summary>By the feet of the old man; before the fruit, hoping; and where he watches the smith.</summary>
        private static readonly Place Elder = new Place(Encampment.Stump, -1.45f, 0.75f, 60f), Stall = new Place(Encampment.Fruit, 0.95f, 2.10f, 190f), Smith = new Place(Encampment.Forge, -1.15f, 3.55f, 160f);
        private static readonly Place[] Smells =
        {
            new Place(Encampment.Fruit, -1.75f, 1.35f, 150f), new Place(Encampment.Wagon, 2.55f, 2.35f, 200f), new Place(Encampment.Witch, 1.55f, 4.55f, 150f),
            new Place(Encampment.Hero, 0.95f, 4.15f, 170f), new Place(Encampment.Solo, 0.2f, 2.5f, 175f), new Place(Encampment.Forge, 2.45f, 3.75f, 175f)
        };
        /// <summary>The sunny grass before the fruit, clear of where a journey begins.</summary>
        private static readonly Place Grass = new Place(Encampment.Fruit, -0.34f, 2.73f, 250f);

        // Before the tent of Chiquinha, where the view goes round whoever has the hair done: he keeps out, whoever calls him.
        private static readonly Place Show = new Place(Encampment.Braider, Encampment.BraidShow.right, Encampment.BraidShow.front, 0f);
        /// <summary>How far from there the middle of his body stays (m): the whole of him is then more than 2.5 m away.</summary>
        public const float Apart = 3.4f;

        /// <summary>The nearest place to this one that is not before the mirror.</summary>
        public static P2 Outside(P2 p, float room = Apart)
        {
            var gap = Distance(p, Show.At);
            if (gap >= room) return p;
            if (gap < 0.01f) return new P2(Show.At.u, Show.At.v + room);
            return new P2(Show.At.u + (p.u - Show.At.u) * room / gap, Show.At.v + (p.v - Show.At.v) * room / gap);
        }

        /// <summary>A stick may land here: he gets to it, and past it, without going before the mirror.</summary>
        public static bool Clear(P2 p) => Distance(p, Show.At) > Apart + 1f;

        private P2 Tread(P2 from, P2 to) => _ground.Slide(from, Outside(to));

        // The way from the ground, led round that place where it would cross it.
        private void Plan(P2 goal)
        {
            _way.Clear();
            var from = At;
            foreach (var corner in _ground.Way(At, goal))
            {
                float du = corner.u - from.u, dv = corner.v - from.v, all = du * du + dv * dv;
                var t = all < 0.01f ? 0f : ((Show.At.u - from.u) * du + (Show.At.v - from.v) * dv) / all;
                if (t > 0f && t < 1f)
                {
                    var near = new P2(from.u + du * t, from.v + dv * t);
                    if (Distance(near, Show.At) < Apart) _way.Add(Outside(near, Apart + 0.5f));
                }
                _way.Add(Outside(corner));
                from = corner;
            }
        }

        /// <summary>Every place he goes by himself, for the tests: he has to be able to get there.</summary>
        public static IEnumerable<P2> Places
        {
            get
            {
                yield return Den.At;
                yield return Elder.At;
                yield return Stall.At;
                yield return Smith.At;
                yield return Grass.At;
                foreach (var smell in Smells) yield return smell.At;
            }
        }

        public static bool Night(float hour) => hour >= 21.5f || hour < 5.6f;

        // ------------------------------------------------------------------------------------------------ asked by the hero

        /// <summary>A hand on his head. Lying or asleep he takes it as he is; standing, he sits for it.</summary>
        public void Pet(P2 hero)
        {
            _sincePlay = Math.Min(_sincePlay, InviteRest * 0.5f);
            _company = 0f;
            Joy = 1f;
            if (Carrying || Now == Doing.Grab) return;
            _tasks.Clear();
            var posture = PostureOf(Now);
            if (posture == Posture.Asleep) { _tasks.Enqueue(new Task(Doing.Sleep, 30f)); Joy = 0.5f; Next(); return; }
            if (posture == Posture.Lying) { _tasks.Enqueue(new Task(Doing.Lie, 14f)); Next(); return; }
            var there = posture == Posture.Seated && Math.Abs(Off(BearingTo(hero))) < 50f && Distance(At, hero) < Arm + 0.08f;
            // Within reach of the hand, and turned to whoever it belongs to.
            _tasks.Enqueue(there ? new Task(Doing.Caress, 4.6f) : new Task(Doing.Caress, 4.6f, near: Arm, toHero: true));
            if (Roll() < 0.5f) _tasks.Enqueue(new Task(Doing.Paw));
            _tasks.Enqueue(new Task(Doing.Sit, 4f + 5f * Roll()));
            Next();
        }

        /// <summary>The stick left the hand of the hero: off he goes, before it lands.</summary>
        public void Thrown(P2 landing)
        {
            Stick = null;
            _waits = false;
            // Whoever throws it is here already: no welcome in the middle of the chase.
            _near = true;
            _away = 0f;
            Joy = 1f;
            _company = 0f;
            _tasks.Clear();
            _tasks.Enqueue(new Task(Doing.Grab, at: landing, pace: RunPace, near: 0.72f, toStick: true));
            BringBack();
            Next();
        }

        /// <summary>The stick came to rest here.</summary>
        public void Landed(P2 where) => Stick = where;

        // ------------------------------------------------------------------------------------------------ the day

        /// <summary>One step of the day. hero: where he stands, if he is within <see cref="TooFar"/>; others: whoever else is about.</summary>
        public void Step(float dt, float hour, P2? hero, IReadOnlyList<P2> others, bool rain = false)
        {
            Jumped = false;
            var gap = _lastHour < 0f ? 24f : Math.Abs(hour - _lastHour);
            if (Math.Min(gap, 24f - gap) > 0.25f) Settle(hour);
            _lastHour = hour;
            Notice(dt, hour, hero);
            for (var rest = Math.Min(dt, 0.5f); rest > 0f; rest -= 0.05f)
            {
                Live(Math.Min(rest, 0.05f), hour, hero, others, rain);
                if (Moves) Shun(Math.Min(rest, 0.05f), hero, others);
            }
            Feel(dt, hero);
        }

        /// <summary>For the captures: this and nothing else, over and over, where he stands.</summary>
        public void Force(Doing what, float dt)
        {
            Jumped = false;
            Watches = false;
            Speed = what == Doing.Walk ? WalkPace : what == Doing.Trot ? TrotPace : what == Doing.Run ? RunPace : 0f;
            _tasks.Clear();
            _task = new Task(what, 1f);
            _acting = true;
            _left = 1f;
            if (Now != what) { Now = what; Time = 0f; return; }
            Time = (Time + dt) % _lengths[(int)what];
            if (Speed > 0f) Stride = (Stride + Speed * dt / CycleOf(what)) % 1f;
        }

        /// <summary>For the captures: put here, standing.</summary>
        public void Put(P2 at, float yaw)
        {
            At = at;
            Yaw = yaw;
            Speed = 0f;
            _tasks.Clear();
            Begin(Doing.Stand);
            _task = new Task(Doing.Stand, 3f);
            _acting = true;
            _left = 3f;
        }

        private void Settle(float hour)
        {
            Jumped = true;
            Drop();
            Speed = 0f;
            _tasks.Clear();
            At = Den.At;
            Yaw = Den.Yaw;
            var asleep = Night(hour);
            Begin(asleep ? Doing.Sleep : Doing.Lie);
            Time = _lengths[(int)Now] * Roll();
            _task = new Task(Now, asleep ? 0f : 4f + 8f * Roll());
            _acting = true;
            _left = _task.Seconds;
        }

        // Whoever comes back after a while is met half way; whoever stays is asked to play.
        private void Notice(float dt, float hour, P2? hero)
        {
            _sincePlay += dt;
            var gap = hero.HasValue ? Distance(At, hero.Value) : 999f;
            if (gap > TooFar) { _away += dt; _company = 0f; _near = false; return; }
            if (gap > Knows) { if (!_near) _away += dt; return; }
            if (Night(hour)) { _near = true; _away = 0f; return; }
            if (!_near && _away > Missed && !Carrying && !Petted)
            {
                Joy = 1f;
                _sincePlay = Math.Min(_sincePlay, InviteRest - 25f);
                _tasks.Clear();
                _tasks.Enqueue(new Task(Doing.Leap, 3.6f, pace: gap > 5f ? RunPace : TrotPace, near: 1.25f, toHero: true));
                _tasks.Enqueue(new Task(Doing.Bark));
                _tasks.Enqueue(new Task(Doing.Chase, 1.8f));
                _tasks.Enqueue(new Task(Doing.Sit, 6f + 6f * Roll()));
                Next();
            }
            _near = true;
            _away = 0f;
            _company = gap < 5.5f ? _company + dt : Math.Max(0f, _company - dt);
        }

        private void Live(float dt, float hour, P2? hero, IReadOnlyList<P2> others, bool rain)
        {
            Time += dt;
            if (!Loops(Now))
            {
                if (Now == Doing.Grab && Time >= GrabAt && !Carrying && Stick.HasValue && Distance(At, Stick.Value) < 1.5f) { Carrying = true; Stick = null; }
                if (Now == Doing.Release && Time >= ReleaseAt) Drop();
                if (Time < _lengths[(int)Now]) return;
                var ended = Now;
                Rest(PostureAfter(ended));
                if (_acting && ended == _task.Act) { Done(hour, hero, rain); return; }
            }
            else if (!Moves) Time %= _lengths[(int)Now];

            if (Carrying && !hero.HasValue && _task.ToHero)
            {
                // Nobody to take it to: it goes to his corner.
                _tasks.Clear();
                _tasks.Enqueue(new Task(Doing.Release, at: Grass.At, pace: TrotPace));
                Next();
            }

            if (_acting)
            {
                if (Now == Doing.Chase) Yaw = Wrap(Yaw - ChaseTurn * dt);
                if (Now == Doing.Sleep && !Night(hour) && _left <= 0f) { Done(hour, hero, rain); return; }
                if (Now == Doing.Sleep && Night(hour)) return;
                _left -= dt;
                if (Yields(dt, hero)) return;
                if (_left <= 0f) Done(hour, hero, rain);
                return;
            }

            // To the place of the task, then to the turn it asks for, then to the posture, then the thing itself.
            if (!_arrived)
            {
                if (!Raise(Posture.Up)) return;
                if (Travel(dt, hero, others)) { _arrived = true; _goalYaw = _task.Yaw ?? Yaw; if (_task.ToHero && hero.HasValue) _goalYaw = BearingTo(hero.Value); else if (_task.ToStick && Stick.HasValue) _goalYaw = BearingTo(Stick.Value); }
                return;
            }
            // The stick is still in the air, or rolled on: he waits over it, or goes a little further.
            if (_task.ToStick)
            {
                if (!Stick.HasValue) { Halt(dt); return; }
                var off = Distance(At, Stick.Value);
                if (off > 0.86f || off < 0.52f) { _arrived = false; _way.Clear(); _replan = 0f; if (off < 0.52f) At = Tread(At, Ahead(-dt * 0.8f)); return; }
            }
            var turned = Math.Abs(Off(_goalYaw));
            if (Speed > 0.05f && turned <= 7f) { Halt(dt); return; }
            if (turned > 7f && PostureOf(_task.Act) != PostureOf(Now) || turned > 12f)
            {
                if (!Raise(Posture.Up)) return;
                Halt(dt);
                Turn(dt, _goalYaw, Speed > 0.4f ? 45f : 130f);
                Pace(dt, Math.Max(Speed, Math.Abs(_spin) * 0.0061f));
                return;
            }
            Speed = 0f;
            _spin = 0f;
            if (!Raise(PostureOf(_task.Act))) return;
            Begin(_task.Act);
            _acting = true;
            _left = _task.Seconds;
        }

        // Somebody walks against him: he gets out of the way.
        private bool Yields(float dt, P2? hero)
        {
            if (!hero.HasValue) { _crowded = 0f; return false; }
            var towards = P2.Dot(HeroWish, At - hero.Value) / Math.Max(0.1f, Distance(At, hero.Value));
            var pushes = towards > 0.5f && Reach(hero.Value) < 0.70f && PostureOf(Now) != Posture.Asleep && Now != Doing.Caress;
            _crowded = pushes ? _crowded + dt : Math.Max(0f, _crowded - dt * 0.5f);
            if (_crowded < 0.55f || !Loops(Now)) return false;
            _crowded = 0f;
            var a = BearingTo(hero.Value) * Math.PI / 180.0;
            foreach (var side in new[] { 115.0, -115.0, 180.0, 70.0, -70.0 })
            {
                var b = a + side * Math.PI / 180.0;
                var spot = new P2(At.u + 1.7f * (float)Math.Sin(b), At.v + 1.7f * (float)Math.Cos(b));
                var end = Tread(At, spot);
                if (Distance(end, spot) > 0.3f) continue;
                _tasks.Clear();
                _tasks.Enqueue(new Task(Doing.Stand, 2.5f + 3f * Roll(), spot, pace: TrotPace));
                Next();
                return true;
            }
            return false;
        }

        private void Done(float hour, P2? hero, bool rain)
        {
            if (_task.Act == Doing.Release)
            {
                _waits = hero.HasValue && Distance(At, hero.Value) < 3f;
                if (_waits) _sincePlay = 0f;
            }
            else if (_waits && _tasks.Count == 0) _waits = false;
            if (_tasks.Count == 0) Choose(hour, hero, rain);
            Next();
        }

        private void BringBack()
        {
            _tasks.Enqueue(new Task(Doing.Release, pace: TrotPace, near: 1.30f, toHero: true));
            if (Roll() < 0.6f) _tasks.Enqueue(new Task(Doing.Bark));
            else _tasks.Enqueue(new Task(Doing.Bow));
            _tasks.Enqueue(new Task(Roll() < 0.5f ? Doing.Sit : Doing.Stand, Patience));
        }

        private void Choose(float hour, P2? hero, bool rain)
        {
            var company = hero.HasValue && _company > 7f;
            if (Night(hour) || rain)
            {
                if (rain && Distance(At, Den.At) > 1.2f) { _tasks.Enqueue(new Task(Doing.Shake, at: Den.At, yaw: Den.Yaw, pace: TrotPace)); }
                _tasks.Enqueue(Night(hour) ? new Task(Doing.Sleep, 0f, Den.At, Den.Yaw) : new Task(Doing.Lie, 20f + 30f * Roll(), Den.At, Den.Yaw));
                return;
            }
            if (company && _sincePlay > InviteRest)
            {
                // Come and play: the bow, and then the stick if there is one about.
                _sincePlay = 0f;
                _company = 0f;
                _tasks.Enqueue(new Task(Doing.Bow, pace: TrotPace, near: 1.7f, toHero: true));
                _tasks.Enqueue(new Task(Doing.Bark));
                if (Stick.HasValue)
                {
                    _tasks.Enqueue(new Task(Doing.Grab, at: Stick, pace: TrotPace, near: 0.72f, toStick: true));
                    BringBack();
                }
                else _tasks.Enqueue(new Task(Doing.Chase, 2.4f));
                return;
            }

            var evening = hour >= 17.5f;
            // Den, elder, stall, smith, a smell, the grass, his tail, an itch, a look around.
            var fondness = new[] { evening ? 5f : hour > 11.5f && hour < 14f ? 3.5f : 1.3f, hour < 17.3f ? 2.2f : 0f, hour < 17.3f ? 1.8f : 0f, evening ? 0.6f : 1.4f, 3.4f, evening ? 0.2f : 0.9f, 0.7f, 0.9f, 1.4f };
            var sum = 0f;
            for (var i = 0; i < fondness.Length; i++) sum += fondness[i] = i == _last || i == _before && i != 4 ? 0f : fondness[i];
            var pick = sum * Roll();
            var what = 0;
            while (what < fondness.Length - 1 && (fondness[what] <= 0f || (pick -= fondness[what]) > 0f)) what++;
            _before = _last;
            _last = what;
            var pace = Roll() < 0.3f ? TrotPace : WalkPace;
            switch (what)
            {
                case 0: _tasks.Enqueue(new Task(Doing.Lie, 25f + 45f * Roll(), Den.At, Den.Yaw, pace)); break;
                case 1: _tasks.Enqueue(new Task(Doing.Lie, 25f + 40f * Roll(), Elder.At, Elder.Yaw, pace)); break;
                case 2: _tasks.Enqueue(new Task(Doing.Sit, 10f + 14f * Roll(), Stall.At, Stall.Yaw, pace)); if (Roll() < 0.4f) _tasks.Enqueue(new Task(Doing.Paw)); break;
                case 3: _tasks.Enqueue(new Task(Doing.Sit, 9f + 12f * Roll(), Smith.At, Smith.Yaw, pace)); break;
                case 4:
                    var smell = Smells[_dice.Next(Smells.Length)];
                    _tasks.Enqueue(new Task(Doing.Sniff, 4f + 6f * Roll(), smell.At, smell.Yaw, pace));
                    if (Roll() < 0.4f) _tasks.Enqueue(new Task(Doing.Stand, 3f + 5f * Roll()));
                    break;
                case 5: _tasks.Enqueue(new Task(Doing.Roll, at: Grass.At, yaw: Grass.Yaw, pace: pace)); _tasks.Enqueue(new Task(Doing.Shake)); break;
                case 6: _tasks.Enqueue(new Task(Doing.Chase, 1.8f + 1.5f * Roll())); _tasks.Enqueue(new Task(Doing.Stand, 4f + 4f * Roll())); break;
                case 7: _tasks.Enqueue(new Task(Doing.Scratch)); if (Roll() < 0.5f) _tasks.Enqueue(new Task(Doing.Shake)); break;
                default: _tasks.Enqueue(new Task(Doing.Stand, 6f + 9f * Roll())); break;
            }
        }

        private void Next()
        {
            _task = _tasks.Dequeue();
            _acting = false;
            _arrived = !_task.At.HasValue && !_task.ToHero;
            _goalYaw = _task.Yaw ?? Yaw;
            _way.Clear();
            _replan = 0f;
            _blocked = 0f;
        }

        // ------------------------------------------------------------------------------------------------ getting there

        /// <summary>One step of the way; true when he is there, or as near as he can get.</summary>
        private bool Travel(float dt, P2? hero, IReadOnlyList<P2> others)
        {
            if (_task.ToHero && !hero.HasValue) return true;
            var goal = _task.ToHero ? hero.Value : _task.ToStick && Stick.HasValue ? Stick.Value : _task.At.Value;
            goal = Outside(goal);
            _replan -= dt;
            if (_way.Count == 0 || _replan <= 0f && Distance(goal, _goal) > 0.5f)
            {
                _goal = goal;
                _replan = 0.6f;
                Plan(goal);
                if (_way.Count == 0) return true;
            }
            while (_way.Count > 1 && Distance(At, _way[0]) < 0.22f) _way.RemoveAt(0);
            var left = Distance(At, _way[0]);
            for (var i = 1; i < _way.Count; i++) left += Distance(_way[i - 1], _way[i]);
            left -= _task.Near;
            if (left <= 0.02f) { Halt(dt); return Speed <= 0.6f; }

            float du = _way[0].u - At.u, dv = _way[0].v - At.v, len = Math.Max(0.001f, (float)Math.Sqrt(du * du + dv * dv));
            du /= len;
            dv /= len;
            // Around whoever stands on the way, on the side he already leans to; and never through them.
            var free = 9f;
            void Avoid(P2 p, bool goalItself)
            {
                float pu = p.u - At.u, pv = p.v - At.v, ahead = pu * du + pv * dv, side = pu * dv - pv * du;
                if (ahead < -0.2f || ahead > 2.4f || Math.Abs(side) > 0.95f) return;
                if (goalItself) return;
                free = Math.Min(free, Math.Abs(side) < 0.42f ? ahead - Half - 0.38f : 9f);
                var push = (1f - Math.Max(0f, ahead) / 2.4f) * (0.95f - Math.Abs(side)) * 1.5f * (side >= 0f ? -1f : 1f);
                (du, dv) = (du + dv * push, dv - du * push);
            }
            if (hero.HasValue) Avoid(hero.Value, _task.ToHero);
            if (others != null) foreach (var p in others) Avoid(p, false);

            var bearing = Wrap((float)(Math.Atan2(du, dv) * 180.0 / Math.PI));
            var off = Math.Abs(Off(bearing));
            // On the spot he turns quickly. Whoever walks goes round in an arc: the foot that stands does not sweep the ground.
            Turn(dt, bearing, Speed < 1.3f ? 150f - 95f * Math.Min(1f, Speed / WalkPace) : 150f + 40f * Speed);
            var want = Math.Min(_task.Pace, (float)Math.Sqrt(2f * 3.2f * Math.Max(0.01f, left)));
            if (left < 1.2f) want = Math.Min(want, Math.Max(WalkPace, TrotPace * left));
            want *= Math.Max(0f, 1f - off / 75f);
            if (free < 0.9f) want = Math.Min(want, Math.Max(0f, free * 1.6f));
            // He goes where he looks, or little beside it, and not into whoever is there; beside somebody he may have to step aside, slowly.
            var aside = Math.Max(free < 9f ? -75f : -22f, Math.Min(free < 9f ? 75f : 22f, Off(bearing)));
            if (Speed < 1.6f) want = Math.Min(want, 0.32f / Math.Max(0.05f, (float)Math.Sin(Math.Abs(aside) * Math.PI / 180.0)));
            Speed = Approach(Speed, want, dt * (want > Speed ? 3.4f : 6.5f));
            var way = (Yaw + aside) * Math.PI / 180.0;
            var to = new P2(At.u + (float)Math.Sin(way) * Speed * dt, At.v + (float)Math.Cos(way) * Speed * dt);
            var went = Tread(At, to);
            var moved = Distance(At, went);
            At = went;
            // Held by an edge: the legs go with the ground he covers, he looks for another way, and in the end gives up.
            if (moved < 0.5f * Speed * dt) Speed = Approach(Speed, moved / dt, dt * 14f);
            var before = _blocked;
            _blocked = moved < 0.12f * dt && off < 40f && free > 0.9f ? _blocked + dt : Math.Max(0f, _blocked - dt * 0.5f);
            if (before < 0.4f && _blocked >= 0.4f) _way.Clear();
            Pace(dt, Math.Max(Speed, Math.Abs(_spin) * 0.0061f));
            if (_blocked <= 1.6f) return false;
            _blocked = 0f;
            return true;
        }

        // A turn beside somebody would sweep them with the nose or the tail: he steps away as he turns.
        private void Shun(float dt, P2? hero, IReadOnlyList<P2> others)
        {
            void From(P2 p)
            {
                var near = Reach(p);
                if (near >= 0.38f || near < 0.001f) return;
                var a = Yaw * Math.PI / 180.0;
                float fu = (float)Math.Sin(a), fv = (float)Math.Cos(a), along = Math.Max(-Half, Math.Min(Half, (p.u - At.u) * fu + (p.v - At.v) * fv));
                var step = Math.Min(0.38f - near, dt * (Speed > 0.4f ? 0.32f : 0.9f)) / near;
                At = Tread(At, new P2(At.u + (At.u + fu * along - p.u) * step, At.v + (At.v + fv * along - p.v) * step));
            }
            // He goes up to the hero on purpose.
            if (hero.HasValue && !_task.ToHero) From(hero.Value);
            if (others != null) foreach (var p in others) From(p);
        }

        private void Halt(float dt)
        {
            Speed = Approach(Speed, 0f, dt * 7f);
            if (Speed > 0.02f) At = Tread(At, Ahead(Speed * dt));
            Pace(dt, Speed);
        }

        // The gait that suits this much ground, and the feet that go with it.
        private void Pace(float dt, float step)
        {
            // Each gait is left a little below the speed at which it is taken up.
            var gait = step < 0.10f ? Doing.Stand
                : step > (Now == Doing.Run ? 2.9f : 3.4f) ? Doing.Run
                : step > (Now == Doing.Trot || Now == Doing.Run ? 1.35f : 1.65f) ? Doing.Trot : Doing.Walk;
            if (gait != Now) Begin(gait);
            if (gait != Doing.Stand) Stride = (Stride + step * dt / CycleOf(gait)) % 1f;
        }

        public static float CycleOf(Doing gait) => gait == Doing.Run ? RunCycle : gait == Doing.Trot ? TrotCycle : WalkCycle;

        private void Turn(float dt, float bearing, float most)
        {
            var off = Off(bearing);
            // Sets off and arrives gently.
            var want = Math.Max(-most, Math.Min(most, off * 5.5f));
            _spin = Approach(_spin, want, dt * 900f);
            var turn = _spin * dt;
            if (Math.Abs(turn) > Math.Abs(off)) turn = off;
            Yaw = Wrap(Yaw + turn);
        }

        // ------------------------------------------------------------------------------------------------ postures

        private static Posture PostureOf(Doing what) => what switch
        {
            Doing.Sit or Doing.Caress or Doing.Paw or Doing.SitDown or Doing.SitUp => Posture.Seated,
            Doing.Lie or Doing.LieDown or Doing.LieUp => Posture.Lying,
            Doing.Sleep or Doing.Wake => Posture.Asleep,
            _ => Posture.Up
        };

        private static Posture PostureAfter(Doing what) => what == Doing.SitUp || what == Doing.LieUp || what == Doing.Wake ? Posture.Up : PostureOf(what);

        // The still pose of a posture: what a gesture ends in.
        private void Rest(Posture posture) => Begin(posture == Posture.Seated ? Doing.Sit : posture == Posture.Lying ? Doing.Lie : posture == Posture.Asleep ? Doing.Sleep : Doing.Stand);

        /// <summary>One more change of posture towards this one; true when he is in it.</summary>
        private bool Raise(Posture want)
        {
            var now = PostureOf(Now);
            if (now == want) return true;
            Speed = 0f;
            if (now == Posture.Up) Begin(want == Posture.Seated ? Doing.SitDown : Doing.LieDown);
            else if (now == Posture.Seated) Begin(Doing.SitUp);
            else if (now == Posture.Asleep) Begin(Doing.Wake);
            else if (want == Posture.Asleep) return true;
            else Begin(Doing.LieUp);
            return false;
        }

        public static bool Loops(Doing what) => what switch
        {
            Doing.Stand or Doing.Walk or Doing.Trot or Doing.Run or Doing.Chase or Doing.Sit or Doing.Lie or Doing.Sleep or Doing.Leap or Doing.Sniff or Doing.Caress => true,
            _ => false
        };

        private void Begin(Doing what)
        {
            if (Now == what && Loops(what)) return;
            Now = what;
            Time = 0f;
        }

        private void Drop()
        {
            if (!Carrying) return;
            Carrying = false;
            Stick = Ahead(0.78f);
        }

        // ------------------------------------------------------------------------------------------------ feelings

        private void Feel(float dt, P2? hero)
        {
            var close = hero.HasValue && Distance(At, hero.Value) < 6f;
            var mood = Now switch
            {
                Doing.Sleep or Doing.Wake or Doing.Scratch or Doing.Shake or Doing.Roll => 0f,
                Doing.Leap or Doing.Bow or Doing.Bark => 1f,
                Doing.Caress or Doing.Paw => 0.75f,
                Doing.Chase => 0.5f,
                Doing.Lie => close ? 0.30f : 0f,
                _ => Carrying || _waits || _task.ToHero ? 1f : close ? 0.5f : 0.14f
            };
            Joy = Approach(Joy, mood, dt * (mood > Joy ? 1.6f : 0.16f));
            Pant = Approach(Pant, Now == Doing.Run || Now == Doing.Chase ? 1f : Now == Doing.Trot || Now == Doing.Leap ? 0.6f : 0f, dt * (Now == Doing.Run || Now == Doing.Leap || Now == Doing.Chase ? 0.4f : Now == Doing.Trot ? 0.12f : 0.05f));

            // He looks at whoever is near, tires of it, and looks again.
            var may = close && (Now == Doing.Stand || Now == Doing.Sit || Now == Doing.Lie || Now == Doing.Walk || Now == Doing.Trot) && Math.Abs(Off(BearingTo(hero.Value))) < 115f;
            if (!may) { Watches = false; _interest = 5f + 5f * Roll(); return; }
            if (_waits) { Watches = true; return; }
            if (_interest > 0f) { Watches = true; _interest -= dt; if (_interest <= 0f) _bored = 3f + 6f * Roll(); return; }
            Watches = false;
            _bored -= dt;
            if (_bored <= 0f) _interest = 5f + 7f * Roll();
        }

        /// <summary>From a point to the line of his body (m).</summary>
        public float Reach(P2 p)
        {
            var a = Yaw * Math.PI / 180.0;
            float fu = (float)Math.Sin(a), fv = (float)Math.Cos(a), along = Math.Max(-Half, Math.Min(Half, (p.u - At.u) * fu + (p.v - At.v) * fv));
            return Distance(p, new P2(At.u + fu * along, At.v + fv * along));
        }

        private P2 Ahead(float metres)
        {
            var a = Yaw * Math.PI / 180.0;
            return new P2(At.u + metres * (float)Math.Sin(a), At.v + metres * (float)Math.Cos(a));
        }

        private float BearingTo(P2 p) => (float)(Math.Atan2(p.u - At.u, p.v - At.v) * 180.0 / Math.PI);
        private float Off(float bearing) => Wrap(bearing - Yaw);
        private static float Wrap(float a) => a - 360f * (float)Math.Round(a / 360f);
        private static float Approach(float from, float to, float most) => Math.Abs(to - from) <= most ? to : from + Math.Sign(to - from) * most;
        private static float Distance(P2 a, P2 b) => P2.Distance(a, b);
        private float Roll() => (float)_dice.NextDouble();
    }
}
