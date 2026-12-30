using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// Feet that stay where they were put, and things that stay where they were left. A foot on the ground does not slide:
    /// when the pose of the clip or the turn of the body asks for another place, it lifts and steps there, one at a time.
    /// Hammer, tongs and ladle lie by the work; the hand reaches for them, closes and only then lifts them, and puts them
    /// down again to talk or to leave. The old man goes nowhere without his stick.
    /// </summary>
    public sealed partial class VillagerActor
    {
        private sealed class Sole
        {
            internal Vector3 Put, From, Off, Now;
            internal Quaternion Turn = Quaternion.identity, FromTurn = Quaternion.identity, NowTurn = Quaternion.identity;
            internal bool Down;
            /// <summary>How much a foot that hurries to its place is held off the ground.</summary>
            internal float Hike, HikeRate, Loose;
            internal Vector3 Pace, Spin;
            internal float Ease = 0.095f;
            /// <summary>What is left of a jump between two ways of putting the feet.</summary>
            internal Vector3 Left, Was;
            /// <summary>Where the walk had it in the last frame.</summary>
            internal Vector3 Led;
            internal Quaternion BeforeTurn = Quaternion.identity, WasTurn = Quaternion.identity;
            internal float Step = -1f, Long = 0.3f, Slew, Air;
            /// <summary>How far over the ground the pose of the clip holds a foot that should carry the weight.</summary>
            internal float Low;
            internal float AirRate;
            internal Vector3 Raw, Rate, Before, WasPace, WasSpin, TurnLeft, TurnRate;
            internal bool Fresh, Swings;
        }

        private readonly Sole[] _soles = { new Sole(), new Sole() };
        private Vector3 _rootWas, _drift;
        private float _yawWas, _swivel, _turnRate;
        private bool _treading;
        /// <summary>How long the steps are beside those of the shared clip.</summary>
        private float _short = 1f;

        /// <summary>Heel and ball of each sole, seen from the ankle.</summary>
        private readonly Vector3[] _heel = new Vector3[2], _ball = new Vector3[2];

        /// <summary>Learns where the sole is while the model stands flat on its feet.</summary>
        private void Shoe(int i, Transform toes)
        {
            var foot = _foot[i];
            var fore = toes != null ? Flat(toes.position - foot.position) : transform.forward * (0.11f * _scale);
            var back = Quaternion.Inverse(foot.rotation);
            _heel[i] = back * (Vector3.down * _ankle - fore.normalized * (0.035f * _scale));
            _ball[i] = back * (Vector3.down * _ankle + fore);
            _footFrame[i] = Quaternion.Inverse(Quaternion.LookRotation(fore.normalized, Vector3.up)) * foot.rotation;
        }

        /// <summary>How high the lowest part of a sole is over the ground (m).</summary>
        private float Clear(int i, Vector3 ankle, Quaternion turn) => ankle.y + Mathf.Min((turn * _heel[i]).y, (turn * _ball[i]).y) - (_floor + _under[i] * _slope);

        /// <summary>For the captures: what is left between the sole and the ground.</summary>
        internal float Hover(int side) => Clear(side, _foot[side].position, _foot[side].rotation);

        private bool Elder => _keeps == CampCraft.Prop.Pipe;
        /// <summary>An old body takes its time to turn and to shuffle to its place.</summary>
        private float Slow => Elder ? 1.45f : 1f;

        /// <summary>The turn around the vertical that takes one pose of a foot to the heading of another (degrees).</summary>
        private static float Between(Quaternion from, Quaternion to)
        {
            var q = to * Quaternion.Inverse(from);
            return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.y, q.w) * Mathf.Rad2Deg);
        }

        /// <summary>The turn that takes one pose to another: along its axis, as long as its degrees.</summary>
        private static Vector3 Spun(Quaternion from, Quaternion to)
        {
            (to * Quaternion.Inverse(from)).ToAngleAxis(out var angle, out var axis);
            angle = Mathf.DeltaAngle(0f, angle);
            return Mathf.Abs(angle) < 0.01f || float.IsInfinity(axis.x) ? Vector3.zero : axis * angle;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Takes the legs to where the feet are, given where the pose would like them.</summary>
        private void Tread(float dt, Vector3 l, Vector3 r, Quaternion ql, Quaternion qr)
        {
            var root = transform.position;
            var yaw = transform.eulerAngles.y;
            var gone = Flat(root - _rootWas);
            var fresh = _snap || !_treading || gone.sqrMagnitude > 0.16f;
            var turned = Mathf.DeltaAngle(_yawWas, yaw);
            _rootWas = root;
            _yawWas = yaw;
            _treading = true;
            _drift = fresh || dt < 1e-4f ? Vector3.zero : Vector3.Lerp(_drift, gone / dt, 0.35f);
            _swivel = fresh || dt < 1e-4f ? 0f : Mathf.Lerp(_swivel, turned / dt, 0.35f);
            March();
            var walking = _marching;
            Stand(0, ref l, ref ql);
            Stand(1, ref r, ref qr);

            if (_seated <= 0f)
            {
                l.y -= Sit(0, l, ql, fresh, walking, dt);
                r.y -= Sit(1, r, qr, fresh, walking, dt);
            }

            float Need(Sole s, Vector3 p, Quaternion q) => (_seated > 0f && Step != Phase.Settled ? 0.3f : 1f) * (Flat(p - s.Put).magnitude / (0.060f * _scale) + Mathf.Abs(Between(s.Turn, q)) / 21f);
            _trail = fresh || walking ? 0f : Mathf.Max(_soles[0].Down ? Flat(l - _soles[0].Put).magnitude : 0f, _soles[1].Down ? Flat(r - _soles[1].Put).magnitude : 0f) / _scale;
            float needL = Need(_soles[0], l, ql), needR = Need(_soles[1], r, qr);
            for (var i = 0; i < 2; i++)
            {
                Sole s = _soles[i], other = _soles[1 - i];
                Vector3 p = i == 0 ? l : r;
                var q = i == 0 ? ql : qr;
                if (fresh)
                {
                    s.Put = s.Now = p;
                    s.Turn = s.NowTurn = q;
                    s.Down = true;
                    s.Step = -1f;
                    s.Off = Vector3.zero;
                    s.Slew = 0f;
                    continue;
                }

                if (!walking)
                {
                    float need = i == 0 ? needL : needR, others = i == 0 ? needR : needL;
                    if (s.Step < 0f && (!s.Down || need > 1f && other.Step < 0f && (need >= others || !other.Down)))
                    {
                        s.From = s.Now;
                        s.FromTurn = s.NowTurn;
                        s.Long = (_scale < 0.8f ? 0.24f : Elder ? 0.40f : 0.31f) + 0.22f * Mathf.Clamp(Flat(p - s.From).magnitude, 0f, 0.5f);
                        // A body that already goes ahead cannot wait for its feet.
                        s.Long *= Mathf.Lerp(1f, 0.72f, Mathf.InverseLerp(0.15f, 0.75f, _drift.magnitude / _scale));
                        s.Step = s.Down ? 0f : 0.35f;
                        s.Down = false;
                    }
                    if (s.Step >= 0f)
                    {
                        s.Step = Mathf.Min(1f, s.Step + dt / s.Long);
                        // It lands where the body will be, not where it was.
                        var left = (1f - s.Step) * s.Long;
                        var ahead = Quaternion.AngleAxis(Mathf.Clamp(_swivel * left, -40f, 40f), Vector3.up);
                        var aim = root + ahead * (p - root) + Vector3.ClampMagnitude(_drift * left, 0.25f);
                        var t = Glided(s.Step);
                        s.Now = Vector3.Lerp(s.From, aim, t);
                        s.Now.y += (0.5f - 0.5f * Mathf.Cos(s.Step * Mathf.PI * 2f)) * (0.030f + 0.10f * Mathf.Min(0.4f, Flat(aim - s.From).magnitude)) * _scale;
                        s.NowTurn = Quaternion.Slerp(s.FromTurn, ahead * q, t);
                        if (s.Step >= 1f)
                        {
                            s.Step = -1f;
                            s.Down = true;
                            s.Put = s.Now;
                            s.Turn = s.NowTurn;
                        }
                    }
                    else
                    {
                        // A foot at rest on the ground: only its height follows, softly.
                        s.Put.y = Mathf.Lerp(s.Put.y, p.y, 1f - Mathf.Exp(-8f * dt));
                        s.Now = s.Put;
                        s.NowTurn = s.Turn;
                    }
                    continue;
                }

                if (s.Step >= 0f)
                {
                    s.Hike = Mathf.Max(0f, s.Now.y - p.y);
                    s.Step = -1f;
                    s.Down = false;
                    s.Off = Flat(s.Now - p);
                    s.Slew = Between(q, s.NowTurn);
                    s.Loose = 0.07f;
                }
                var high = Clear(i, p, q);
                // Let go of the ground, it leaves slowly and then hurries.
                s.Loose = s.Down ? 0f : s.Loose + dt;
                var decay = Mathf.Exp(-11f * Mathf.SmoothStep(0f, 1f, s.Loose / 0.16f) * dt);
                if (!s.Down)
                {
                    // Off the ground it gathers speed: it does not have the pace of the walk at once.
                    s.Off -= Flat(p - s.Led) * (1f - Mathf.SmoothStep(0f, 1f, s.Loose / 0.085f));
                    s.Off -= Vector3.ClampMagnitude(s.Off * (1f - decay), 1.7f * _scale * dt);
                    s.Slew *= decay;
                    if (!s.Swings && high < 0.016f * _scale && s.Off.magnitude < 0.08f)
                    {
                        s.Down = true;
                        s.Put = p + s.Off;
                        s.Turn = Quaternion.AngleAxis(s.Slew, Vector3.up) * q;
                    }
                }
                if (s.Down)
                {
                    s.Off = Flat(s.Put - p);
                    s.Slew = Between(q, s.Turn);
                    s.Loose = 0f;
                    if (high > 0.034f * _scale || s.Off.magnitude > 0.135f * _scale || Mathf.Abs(s.Slew) > 32f) s.Down = false;
                }
                s.Hike = Mathf.SmoothDamp(s.Hike, s.Down ? 0f : 0.50f * s.Off.magnitude, ref s.HikeRate, 0.050f, 2f, dt);
                s.Led = p;
                s.Now = p + s.Off + Vector3.up * s.Hike;
                s.NowTurn = Quaternion.AngleAxis(s.Slew, Vector3.up) * q;
            }

            if (fresh) foreach (var s in _soles) { s.Left = s.Rate = s.WasPace = s.WasSpin = s.TurnLeft = Vector3.zero; s.Was = s.Before = s.Now; s.WasTurn = s.BeforeTurn = s.NowTurn; s.Air = 0f; s.Fresh = false; _mode = 0; }
            Blend(dt, walking ? 1 : 0);

            // A leg that would not reach lowers the hips a little instead of tearing the foot off the ground.
            var sink = 0f;
            for (var i = 0; i < 2; i++)
            {
                var whole = Vector3.Distance(_thigh[i].position, _shin[i].position) + Vector3.Distance(_shin[i].position, _foot[i].position) - 0.016f;
                sink = Mathf.Max(sink, Vector3.Distance(_thigh[i].position, _soles[i].Was) - whole);
            }
            _sunk = _snap ? 0f : Mathf.SmoothDamp(_sunk, Mathf.Clamp(sink, 0f, 0.07f), ref _sunkRate, 0.055f, 2f, Mathf.Max(dt, 1e-4f));
            _hips.position += Vector3.down * _sunk;
            Heave(dt, fresh);
            for (var i = 0; i < 2; i++) Reach(i, _soles[i].Was, _soles[i].WasTurn);
        }

        /// <summary>
        /// What to take off the height of a foot so that its sole touches. Walking, only a foot that stands still over the
        /// ground carries the weight: it comes down until it touches, and the one that swings keeps what was learnt.
        /// </summary>
        private float Sit(int i, Vector3 p, Quaternion q, bool fresh, bool walking, float dt)
        {
            var s = _soles[i];
            var high = Mathf.Clamp(Clear(i, p, q), -0.04f, 0.08f);
            var pace = dt > 1e-4f ? Flat(p - s.Raw).magnitude / dt : 0f;
            s.Swings = pace > 0.75f * _scale;
            s.Raw = p;
            if (fresh) { s.Low = high; return s.Low; }
            if (walking) s.Low = Mathf.Lerp(s.Low, pace < 0.45f * _scale || high < 0f ? high : s.Swings ? Mathf.Min(s.Low, 0.004f) : s.Low, 1f - Mathf.Exp(-(s.Swings ? 9f : 16f) * dt));
            else s.Low = Mathf.Lerp(s.Low, _weights[(int)Motion.Walk] < 0.1f ? high : Mathf.Min(high, s.Low), 1f - Mathf.Exp(-12f * dt));
            return s.Low;
        }

        private int _mode;
        /// <summary>How far behind the body the foot that still waits on the ground is (m).</summary>
        private float _trail;
        private bool _marching;
        private readonly Vector3[] _restAt = new Vector3[2];
        private readonly Quaternion[] _restTurn = { Quaternion.identity, Quaternion.identity };
        private bool _rested;

        /// <summary>The walk of the clip only when the body really goes ahead. The last half step, a turn and a sidestep are made of real steps.</summary>
        private void March()
        {
            var weight = _weights[(int)Motion.Walk] + _weights[(int)Motion.Run];
            var pace = _drift.magnitude;
            var off = pace > 0.05f ? Vector3.Angle(_drift, transform.forward) : 180f;
            _marching = Step == Phase.Walking && (_marching ? weight > 0.30f && pace > 0.20f * _scale && off < 55f : weight > 0.42f && pace > 0.34f * _scale && off < 32f);
        }

        /// <summary>Where a foot stands when nobody walks: what is left of the walk in the pose does not pull it.</summary>
        private void Stand(int i, ref Vector3 p, ref Quaternion q)
        {
            var root = transform;
            var walk = Mathf.Clamp01(_weights[(int)Motion.Walk] + _weights[(int)Motion.Run]);
            if (walk < 0.02f && _seated < 0.02f && _abed <= 0f)
            {
                var keep = _rested ? 0.08f : 1f;
                _restAt[i] = Vector3.Lerp(_restAt[i], root.InverseTransformPoint(p), keep);
                _restTurn[i] = Quaternion.Slerp(_restTurn[i], Quaternion.Inverse(root.rotation) * q, keep);
                if (i == 1) _rested = true;
                return;
            }
            if (_marching || !_rested || walk < 0.02f) return;
            p = Vector3.Lerp(p, root.TransformPoint(_restAt[i]), walk);
            q = Quaternion.Slerp(q, root.rotation * _restTurn[i], walk);
        }

        /// <summary>
        /// From standing to walking, or into bed, a foot goes on from where it was and as fast as it was going: a spring takes
        /// the difference away, and a foot that travels does it off the ground.
        /// </summary>
        private void Blend(float dt, int mode)
        {
            if (dt < 1e-4f) return;
            foreach (var s in _soles)
            {
                Vector3 pace = (s.Now - s.Before) / dt, spin = Spun(s.BeforeTurn, s.NowTurn) / dt;
                s.Before = s.Now;
                s.BeforeTurn = s.NowTurn;
                if (mode != _mode)
                {
                    s.Was += Vector3.ClampMagnitude(s.WasPace, 7f) * dt;
                    s.WasTurn = Quaternion.AngleAxis(Mathf.Min(s.WasSpin.magnitude, 900f) * dt, s.WasSpin) * s.WasTurn;
                    s.Left = s.Was - s.Now;
                    // A foot left far behind needs longer to come back under the body.
                    s.Ease = Mathf.Lerp(0.095f, 0.165f, Mathf.InverseLerp(0.12f, 0.45f, s.Left.magnitude / _scale));
                    s.TurnLeft = Spun(s.NowTurn, s.WasTurn);
                    s.TurnRate = Vector3.zero;
                    s.Fresh = true;
                    continue;
                }
                if (s.Fresh) { s.Fresh = false; s.Rate = Vector3.ClampMagnitude(s.WasPace - pace, 7f); s.TurnRate = Vector3.ClampMagnitude(s.WasSpin - spin, 900f); }
                else if (mode == 1 && !s.Down)
                {
                    // The clip lets go of the ground from one frame to the next; a foot has weight and takes a moment.
                    Vector3 leap = pace - s.Pace, twirl = spin - s.Spin;
                    s.Rate = Vector3.ClampMagnitude(s.Rate - (leap - Vector3.ClampMagnitude(leap, 0.40f)), 7f);
                    s.TurnRate = Vector3.ClampMagnitude(s.TurnRate - (twirl - Vector3.ClampMagnitude(twirl, 160f)), 900f);
                }
                s.Pace = pace;
                s.Spin = spin;
                s.Left = Fade(s.Left, ref s.Rate, s.Ease, dt);
                s.TurnLeft = Fade(s.TurnLeft, ref s.TurnRate, s.Ease, dt);
                s.Air = Mathf.SmoothDamp(s.Air, mode == 1 ? Mathf.Min(0.055f * _scale, 0.40f * Flat(s.Left).magnitude) : 0f, ref s.AirRate, 0.07f, 1f, dt);
                var was = s.Was;
                s.Was = s.Now + s.Left + Vector3.up * s.Air;
                s.WasPace = (s.Was - was) / dt;
                var turnWas = s.WasTurn;
                s.WasTurn = Quaternion.AngleAxis(s.TurnLeft.magnitude, s.TurnLeft) * s.NowTurn;
                s.WasSpin = Spun(turnWas, s.WasTurn) / dt;
            }
            _mode = mode;
        }

        /// <summary>
        /// A spring that takes a difference to nothing without a bounce. Not SmoothDamp: that one forgets the speed when the
        /// difference starts at zero, and a foot that is let go starts just so.
        /// </summary>
        private static Vector3 Fade(Vector3 left, ref Vector3 rate, float time, float dt)
        {
            float pull = 2f / time, fall = Mathf.Exp(-pull * dt);
            var push = (rate + pull * left) * dt;
            rate = (rate - pull * push) * fall;
            return (left + push) * fall;
        }

        private float _heave, _heaveRate, _highWas, _highPace;

        /// <summary>
        /// A body does not start to rise or to fall from one frame to the next: what a change of clip, of ground or of foot asks
        /// beyond the weight of the body (9 m/s2) is taken in little by little.
        /// </summary>
        private void Heave(float dt, bool fresh)
        {
            if (dt < 1e-4f) return;
            var high = _hips.position.y;
            var pace = fresh ? 0f : (high - _highWas) / dt;
            if (fresh) _heave = _heaveRate = 0f;
            else
            {
                var leap = pace - _highPace;
                _heaveRate = Mathf.Clamp(_heaveRate - (leap - Mathf.Clamp(leap, -9f * dt, 9f * dt)), -1.5f, 1.5f);
            }
            _highWas = high;
            _highPace = pace;
            Vector3 left = new Vector3(0f, _heave, 0f), rate = new Vector3(0f, _heaveRate, 0f);
            _heave = Fade(left, ref rate, 0.10f, dt).y;
            _heaveRate = rate.y;
            _hips.position += Vector3.up * _heave;
        }

        /// <summary>The feet of whoever goes to bed are where the pose has them.</summary>
        private void Settle(float dt, int mode)
        {
            for (var i = 0; i < 2; i++)
            {
                var s = _soles[i];
                s.Now = s.Put = _foot[i].position;
                s.NowTurn = s.Turn = _foot[i].rotation;
                s.Down = true;
                s.Step = -1f;
                if (_snap) { s.Was = s.Before = s.Now; s.WasTurn = s.BeforeTurn = s.NowTurn; s.Left = s.Rate = s.TurnLeft = s.WasSpin = Vector3.zero; }
            }
            if (dt > 1e-4f)
            {
                _highPace = _snap ? 0f : (_hips.position.y - _highWas) / dt;
                _highWas = _hips.position.y;
                _heave = _heaveRate = 0f;
            }
            if (_snap) _mode = mode;
            Blend(dt, mode);
            for (var i = 0; i < 2; i++)
            {
                // The knee of a leg that crosses is where Tailor put it.
                if (_cross > 0f && _spread[i] > 0f) Fold(i, _soles[i].Was, _soles[i].WasTurn, true);
                else Reach(i, _soles[i].Was, _soles[i].WasTurn);
            }
            _rootWas = transform.position;
            _yawWas = transform.eulerAngles.y;
            _treading = true;
        }

        private float _sunk, _sunkRate;

        /// <summary>For the captures: how fast the foot that carries the weight slides over the ground (m/s).</summary>
        internal bool Planted(int side) => _soles[side].Down;

        // ------------------------------------------------------------------------------------------------ up and down

        /// <summary>From where one walks to a post: before a seat or beside a bed, not behind it.</summary>
        private Vector3 DoorOf(Vector3 at, float yaw, float seat, Duty duty)
        {
            _paths.Nearest(_joints != null && seat > 0f ? PerchOf(At, duty).Stance : at, out var door);
            return door;
        }

        // ------------------------------------------------------------------------------------------------ what lies by the work

        /// <summary>The work whose tools are in use, from the first reach to the last thing put down.</summary>
        private Duty? _craft;
        private Vector3 _benchAt;
        private float _benchYaw;
        private bool _bench;
        private const float Grab = 0.46f;

        /// <summary>The hands have what they work with.</summary>
        /// <summary>How far the body goes down to where the tools lie: most while the hand closes on them or lets them go.</summary>
        private float Stoop => Span(_free, 0.02f, 0.34f, 0.56f, 0.90f);
        private bool Armed => _craft.HasValue && _free > Grab;

        private Vector3 Bench(float right, float up, float front) => _benchAt + Quaternion.Euler(0f, _benchYaw, 0f) * new Vector3(right, up, front);
        private Vector3 BenchWay(float right, float up, float front) => Quaternion.Euler(0f, _benchYaw, 0f) * new Vector3(right, up, front);

        /// <summary>The middle of the cauldron before her, and from the bowl of the ladle to the origin of its mesh (m).</summary>
        private const float Pot = 0.86f, Shaft = 0.72f;

        /// <summary>For the captures: how much air there is between the shaft of the ladle and the iron of the cauldron (m), below zero inside it.</summary>
        internal float Brim
        {
            get
            {
                if (!_bench || _right?.Tool == null || _right.Kind != CampCraft.Prop.Ladle) return 1f;
                var least = 1f;
                for (var i = 0; i <= 90; i++)
                {
                    var p = Quaternion.Euler(0f, -_benchYaw, 0f) * (_right.Tool.TransformPoint(new Vector3(0f, -Shaft + i * 0.011f, 0f)) - _benchAt);
                    float r = new Vector2(p.x, p.z - Pot).magnitude, h = p.y;
                    if (h < 0.84f) continue;
                    for (var k = 1; k < Rim1.Length; k++)
                    {
                        Vector2 a = Rim1[k - 1], b = Rim1[k], q = new Vector2(r, h);
                        var t = Mathf.Clamp01(Vector2.Dot(q - a, b - a) / (b - a).sqrMagnitude);
                        least = Mathf.Min(least, Vector2.Distance(q, a + (b - a) * t) - 0.0125f);
                    }
                }
                return least;
            }
        }

        /// <summary>The rim of the cauldron: radius and height over the carpet she stands on.</summary>
        private static readonly Vector2[] Rim1 = { new Vector2(0.350f, 0.841f), new Vector2(0.385f, 0.876f), new Vector2(0.392f, 0.908f), new Vector2(0.372f, 0.918f), new Vector2(0.342f, 0.896f), new Vector2(0.325f, 0.841f) };

        /// <summary>Where a tool waits for the hand: the hammer and the tongs aslant on the anvil with the handles to him, the ladle against the rim of the cauldron.</summary>
        private (Vector3 at, Quaternion turn) Laid(CampCraft.Prop kind)
        {
            switch (kind)
            {
                case CampCraft.Prop.Hammer:
                {
                    // On its side: the head on the face, before the hot iron, and the handle along the top of the horn.
                    var along = BenchWay(-0.370f, 0.014f, -0.058f).normalized;
                    var turn = Turned(along, BenchWay(-0.156f, 0f, 0.988f));
                    return (Bench(0.100f, 0.892f, 0.412f) - along * 0.292f, turn);
                }
                case CampCraft.Prop.Tongs:
                {
                    var along = BenchWay(0.88f, -0.02f, 0.47f).normalized;
                    return (Bench(-0.030f, 0.889f, Iron + 0.01f) - along * 0.485f, Turned(along, BenchWay(-0.42f, -0.45f, 0.79f)));
                }
                default:
                {
                    // It stands on the bottom of the cauldron and leans on the rim, on her right.
                    var bowl = Bench(0f, 0.40f, Pot);
                    var along = (Bench(0.168f, 0.985f, Pot - 0.325f) - bowl).normalized;
                    return (bowl + along * Shaft, Turned(along, BenchWay(-0.40f, 0.1f, 0.90f)));
                }
            }
        }

        private static bool Bides(CampCraft.Prop kind) => kind == CampCraft.Prop.Hammer || kind == CampCraft.Prop.Tongs || kind == CampCraft.Prop.Ladle;

        /// <summary>How a thing lies in the hand that has it.</summary>
        private Quaternion Set(CampCraft.Prop kind) => kind == CampCraft.Prop.Hammer || kind == CampCraft.Prop.Tongs ? Slant
            : kind == CampCraft.Prop.Ladle ? Quaternion.Euler(-12f, 0f, 0f)
            // The swirl shows its face, not its edge.
            : kind == CampCraft.Prop.Lollipop ? Quaternion.Euler(0f, 74f + _spin, 0f) : Quaternion.identity;

        /// <summary>How much below the middle of its handle a thing is held. The ladle is taken near its end, the only part within reach, and the hand slides down to stir.</summary>
        private float Lower(CampCraft.Prop kind) => kind == CampCraft.Prop.Ladle ? Mathf.Lerp(-0.165f, -0.090f, Rise(_free, Grab + 0.10f, 1f)) : 0f;

        /// <summary>How much higher a shaft has to go to pass over the rim of the cauldron, on the side of the hand.</summary>
        private float Over(Vector3 at, Vector3 along)
        {
            var back = Quaternion.Euler(0f, -_benchYaw, 0f);
            Vector3 p = back * (at - _benchAt), d = back * along;
            p.z -= Pot;
            const float rim = 0.375f;
            float flat = d.x * d.x + d.z * d.z, half = p.x * d.x + p.z * d.z, under = half * half - flat * (p.x * p.x + p.z * p.z - rim * rim);
            if (flat < 0.01f || under < 0f) return 0f;
            var height = p.y + d.y * (-half + Mathf.Sqrt(under)) / flat;
            var need = 0.918f + 0.0125f / Mathf.Sqrt(flat) + 0.010f - height;
            return 0.5f * (need + Mathf.Sqrt(need * need + 0.0004f));
        }

        /// <summary>The way of a hand from its side to a tool, and with the tool to the work the caller already asked for.</summary>
        private void Fetch(Arm arm, CampCraft.Prop kind)
        {
            var (at, turn) = Laid(kind);
            var k = Rise(_free, Grab + 0.04f, 1f);
            at -= turn * Vector3.up * Lower(kind);
            arm.At = Vector3.Lerp(at, arm.At, k) + Vector3.up * (0.07f * Mathf.Sin(k * Mathf.PI));
            arm.Turn = Quaternion.Slerp(turn * Quaternion.Inverse(Set(kind)), arm.Turn, k);
            if (kind == CampCraft.Prop.Ladle && k > 0f && k < 1f) arm.At += Vector3.up * (Over(arm.At, arm.Turn * Set(kind) * Vector3.up) * Mathf.Clamp01(Mathf.Sin(k * Mathf.PI) * 4f));
            var near = Glided(_free / (Grab - 0.06f));
            if (near >= 1f) return;
            // From the side of the body to the tool, over it and then down.
            var (rest, hangs, elbow) = Hanging(arm);
            arm.At = Vector3.Lerp(rest, arm.At, near) + Vector3.up * (0.06f * Mathf.Sin(near * Mathf.PI));
            arm.Turn = Quaternion.Slerp(hangs, arm.Turn, near);
            arm.Pole = Vector3.Slerp(elbow, arm.Pole, near);
        }

        // ------------------------------------------------------------------------------------------------ the stick

        private const float Crook = 0.885f;
        private Vector3 _tip, _tipFrom;
        private float _tipStep = -1f;

        /// <summary>The left hand on the crook. Walking, the stick goes with the right foot, as it should; standing or seated it stays put.</summary>
        private float _berth = 0.33f;

        private void Lean(float dt)
        {
            var root = transform.position;
            Vector3 side = transform.right, fore = transform.forward;
            var walking = _marching;
            var sit = Glided(_seated) * (1f - Rise(_abed, 0f, 0.3f));
            var lift = 0f;
            // Between two beds the foot of the stick comes nearer; the hand stays out, over the mattress, or the stick would go through the thigh.
            var wide = 0.33f;
            if (_shown && Physics.SphereCast(root + Vector3.up * (_floor - root.y + 0.45f), 0.05f, -side, out var wall, 0.50f, ~(1 << 2), QueryTriggerInteraction.Ignore)) wide = Mathf.Clamp(wall.distance - 0.03f, 0.255f, 0.33f);
            _berth = _snap ? wide : Mathf.MoveTowards(_berth, wide, 0.35f * dt);
            wide = _berth;
            Vector3 wish;
            if (walking)
            {
                var foot = _foot[1].position;
                wish = root + fore * (Vector3.Dot(foot - root, fore) + 0.16f) - side * wide;
                lift = Mathf.Max(0f, foot.y - (_floor + _under[1] * _slope) - _ankle - 0.01f) * 0.9f;
            }
            else wish = root + fore * Mathf.Lerp(0.22f, 0.37f, sit) - side * Mathf.Min(wide, Mathf.Lerp(0.32f, 0.33f, sit));
            wish.y = _floor;
            if (_shown && Physics.Raycast(new Vector3(wish.x, _floor + 0.4f, wish.z), Vector3.down, out var hit, 0.8f, ~(1 << 2), QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - _floor) < 0.25f) wish.y = hit.point.y;
            wish.y += lift;
            var gone = Caned;
            if (gone > 0f)
            {
                // Before bed, and after it, the hand takes it to its place and back.
                if (_canedWas <= 0f) _tipFrom = _snap ? wish : _tip;
                else if (_canedWas >= 1f) _tipFrom = wish;
                var k = Rise(gone, 0.05f, 0.48f);
                _tip = Vector3.Lerp(_tipFrom, Corner().tip, k) + Vector3.up * (0.06f * Mathf.Sin(k * Mathf.PI));
                _tipStep = -1f;
            }
            else if (_snap || (wish - _tip).sqrMagnitude > 1.5f) { _tip = wish; _tipStep = -1f; }
            else if (walking) { _tip = Vector3.Lerp(_tip, wish, 1f - Mathf.Exp(-(lift > 0.004f ? 13f : 26f) * dt)); _tipStep = -1f; }
            else
            {
                if (_tipStep < 0f && Flat(wish - _tip).magnitude > 0.11f) { _tipStep = 0f; _tipFrom = _tip; }
                if (_tipStep >= 0f)
                {
                    _tipStep = Mathf.Min(1f, _tipStep + dt / 0.48f);
                    _tip = Vector3.Lerp(_tipFrom, wish, Glided(_tipStep)) + Vector3.up * (0.05f * Mathf.Sin(_tipStep * Mathf.PI));
                    if (_tipStep >= 1f) _tipStep = -1f;
                }
            }

            var ahead = Vector3.Dot(_tip - root, fore);
            var hand = Vector3.Lerp(Here(-0.300f, 0.86f, 0.10f + 0.42f * ahead), Here(-0.275f, 0.80f, 0.285f), sit);
            // It weighs on the stick now more, now less.
            hand += Way(0.016f * (Mathf.PerlinNoise(3.1f, Time.time * 0.23f) - 0.5f), 0f, 0.022f * (Mathf.PerlinNoise(Time.time * 0.19f, 8.7f) - 0.5f));
            var up = (hand - _tip).normalized;
            if (gone > 0f) up = Vector3.Slerp(up, Corner().up, Rise(gone, 0.05f, 0.48f));
            // Across the thighs when seated, almost along the way on foot; the palm always from above.
            var thumb = Vector3.ProjectOnPlane(Vector3.Slerp(Way(0.86f, 0.05f, 0.50f), Way(0.96f, 0.05f, 0.10f), sit), up).normalized;
            _left.Busy = true;
            _left.At = _tip + up * Crook - thumb * 0.05f;
            _left.Turn = Turned(thumb, Vector3.Slerp(Way(-0.35f, -0.50f, 0.79f), Way(-0.05f, 0.02f, 1f), sit));
            // The elbow goes out to the side, clear of the cloth that hangs behind the shoulder.
            _left.Pole = Vector3.Slerp(Way(-1f, -0.35f, -0.10f), Way(-0.85f, -0.75f, -0.35f), sit);
            if (gone <= 0f) return;
            _bear.Lean += 7f * Rise(gone, 0.10f, 0.48f) * (1f - Rise(gone, 0.62f, 1f));
            var free = Rise(gone, 0.60f, 1f);
            if (gone > Leaned) _left.Pose = Fingers.Offer;
            if (free <= 0f) return;
            var (rest, hangs, elbow) = Hanging(_left);
            _left.At = Vector3.Lerp(_left.At, rest, free) + Way(-0.04f, 0.05f, 0.02f) * Mathf.Sin(free * Mathf.PI);
            _left.Turn = Quaternion.Slerp(_left.Turn, hangs, free);
            _left.Pole = Vector3.Slerp(_left.Pole, elbow, free);
        }

        private float _canedWas;
        /// <summary>From here on the stick leans by itself.</summary>
        private const float Leaned = 0.56f;

        /// <summary>Where the stick waits for the morning: on the floor by the pillow, against the post of the other bed.</summary>
        private (Vector3 tip, Vector3 up) Corner()
        {
            var bed = Quaternion.Euler(0f, _perch.LieYaw, 0f);
            var side = Mathf.Sign(Vector3.Dot(_perch.Stance - _perch.Lie, bed * Vector3.right));
            return (_perch.Lie + bed * new Vector3(side * 1.00f, 0f, -0.72f), bed * new Vector3(side * 0.1265f, 0.940f, -0.3165f).normalized);
        }

        /// <summary>The stick under the hand that has it, or where the hand left it.</summary>
        private void Prop(Arm arm)
        {
            var gone = Caned;
            var bed = Quaternion.Euler(0f, _perch.LieYaw, 0f);
            Vector3 tip = default;
            var lies = Quaternion.identity;
            if (gone > 0f)
            {
                var (at, way) = Corner();
                // The crook looks where the hand had it: away from the thumb of whoever stands before the pillow.
                var out1 = Vector3.ProjectOnPlane(bed * new Vector3(0.86f, -0.05f, 0.50f), way).normalized;
                (tip, lies) = (at, Quaternion.LookRotation(Vector3.Cross(out1, way), way));
                if (gone >= Leaned) { arm.Tool.SetPositionAndRotation(tip, lies); return; }
            }
            var middle = arm.Middle;
            var along = arm.Carried * Vector3.up;
            var up = (middle - _tip).normalized;
            var x = -Vector3.ProjectOnPlane(along, up).normalized;
            var turn = Quaternion.LookRotation(Vector3.Cross(x, up), up);
            var down = gone > 0f ? Rise(gone, 0.47f, Leaned) : 0f;
            var held = middle - turn * new Vector3(0.05f, Crook, 0f);
            arm.Tool.SetPositionAndRotation(down > 0f ? Vector3.Lerp(held, tip, down) : held, down > 0f ? Quaternion.Slerp(turn, lies, down) : turn);
        }
    }
}
