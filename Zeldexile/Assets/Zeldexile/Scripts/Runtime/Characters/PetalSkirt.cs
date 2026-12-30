using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// A skirt of long petals in motion (the Traje da Corticeira: Anahí's skirt and the two tails of Kaya's coat). Its columns of bones ("Saia00_0": column,
    /// joint) stand round the hips; every petal is weighted to the two columns beside it, so the layers move as one and never cross.
    /// <para>
    /// Each joint is a point with weight that springs back to the shape the skirt was modelled in, hung from the belt and upright
    /// even when the hips lean. It lags behind a run, swings on in a stop, takes the wind, lies over the thighs and the shins without
    /// letting them through and stays off the ground. Runs after <see cref="KayaRig"/> has finished the skeleton.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(1203)]
    public sealed partial class PetalSkirt : MonoBehaviour
    {
        /// <summary>
        /// Names of the columns: long petals open on both sides of a front panel (the Corticeira), and a short pleated skirt that goes
        /// all round from one edge of its slit to the other (the Jacarandá). Each kind has bones of its own: both may hang on one hero.
        /// </summary>
        private const string Petals = "Saia", Pleats = "Pregas";

        /// <summary>The Arara-azul has two of the long kind, one over the other: the sashes of the jumpsuit and the tails of the coat.</summary>
        private const string Sashes = "Abas", Tails = "Capa";

        /// <summary>The mage's long coat (Kaya's Jacarandá): open in front, whole from one edge round the back to the other.</summary>
        private const string Coat = "Casaco";
        private static readonly string[] Kinds = { Petals, Pleats, Sashes, Tails, Coat };

        internal static string PrefixOf(string bone) =>
            System.Array.Find(Kinds, kind => bone.StartsWith(kind, System.StringComparison.Ordinal));

        /// <summary>A short skirt is light and stiff: as soft as the petals it would fly over the belt at every jump.</summary>
        private const float ShortStiff = 21f, ShortSoft = 14f, ShortDrag = 0.35f;
        private bool _short;
        /// <summary>One cloth from the first column to the last, with none hanging alone.</summary>
        private bool _whole;
        private bool _coat;

        /// <summary>It covers the hips on both sides: a sheath hangs over it.</summary>
        internal bool GoesRound => _whole;
        internal bool Worn => _look != null && _look.enabled;
        /// <summary>These are the tails of the open coat (Arara-azul), that go over every other cloth.</summary>
        internal bool IsCoat { get; private set; }

        /// <summary>A frame longer than this is a hitch: the skirt is carried with the hips instead of being thrown.</summary>
        private const float LongFrame = 0.1f;
        private const float StepTime = 1f / 120f;
        private const int MostSteps = 4, Passes = 2;
        /// <summary>How fast a joint swings back, in radians a second: a stiff petal at the belt, a soft tip.</summary>
        private const float Stiff = 17f, Soft = 7.5f;
        /// <summary>Share of a sudden change of speed the cloth is given at once: all of it would throw the petals over the belt.</summary>
        private const float Shared = 0.5f;
        private const float AirDrag = 0.6f;
        /// <summary>The most a petal is pushed out in one step, m: a leg that comes through is left behind over a few steps, with no snap.</summary>
        private const float MostPush = 0.03f;
        private const float Clear = 0.008f, Ground = 0.025f;
        /// <summary>How near and how far two neighbouring columns may be, as a share of how they were modelled.</summary>
        private const float Closest = 0.55f, Farthest = 1.22f;

        private struct Limb
        {
            public Transform From, To;
            /// <summary>Where the ends are in the space of their bones.</summary>
            public Vector3 AtFrom, AtTo;
            public float FromRadius, ToRadius;
            public Vector3 A, B, LastA, LastB;
        }

        private Transform _hips;
        private SkinnedMeshRenderer _look;
        private int _columns, _joints;
        private Transform[] _bones;
        private Vector3[] _rest;
        private Quaternion[] _restTurn;
        private Vector3[] _outRest;
        private float[] _length, _beside;
        private Vector3 _upRest;
        private Limb[] _limbs;
        private int _right;

        private Vector3[] _x, _before, _goal, _out;
        private Vector3 _lastPlace, _speed;
        private Quaternion _lastTurn;
        private bool _sampled;

        /// <summary>Milliseconds of the last frame, the deepest a joint was left inside a leg (m) and the farthest from its shape (m): for the captures.</summary>
        internal float Took { get; private set; }
        internal float Deepest { get; private set; }
        internal float Farthermost { get; private set; }
        internal int Resets { get; private set; }

        /// <summary>Reads the columns just hung on the hips, still as they were modelled. Null when the rig has none.</summary>
        internal static PetalSkirt Fit(KayaRig rig, SkinnedMeshRenderer look, string prefix)
        {
            var bones = rig.Bones;
            if (!bones.TryGetValue("Hips", out var hips) || !bones.ContainsKey(prefix + "00_0")) return null;
            var columns = 0;
            while (bones.ContainsKey(Name(prefix, columns, 0))) columns++;
            var joints = 0;
            while (bones.ContainsKey(Name(prefix, 0, joints))) joints++;
            if (joints < 2) return null;

            var skirt = rig.gameObject.AddComponent<PetalSkirt>();
            skirt._hips = hips;
            skirt._look = look;
            skirt._short = prefix == Pleats;
            skirt._coat = prefix == Coat;
            skirt._whole = skirt._short || skirt._coat;
            skirt.IsCoat = prefix == Tails;
            skirt._columns = columns;
            skirt._joints = joints;
            var points = columns * (joints + 1);
            skirt._bones = new Transform[columns * joints];
            skirt._restTurn = new Quaternion[columns * joints];
            skirt._rest = new Vector3[points];
            skirt._length = new float[points];
            skirt._beside = new float[points];
            skirt._outRest = new Vector3[columns];
            skirt._x = new Vector3[points];
            skirt._before = new Vector3[points];
            skirt._goal = new Vector3[points];
            skirt._out = new Vector3[columns];
            var back = Quaternion.Inverse(hips.rotation);
            for (var c = 0; c < columns; c++)
            {
                for (var j = 0; j < joints; j++)
                {
                    if (!bones.TryGetValue(Name(prefix, c, j), out var bone))
                    {
                        Debug.LogError("Saia: falta o osso " + Name(prefix, c, j) + ".");
                        Destroy(skirt);
                        return null;
                    }

                    skirt._bones[c * joints + j] = bone;
                    skirt._restTurn[c * joints + j] = back * bone.rotation;
                    skirt._rest[skirt.At(c, j)] = hips.InverseTransformPoint(bone.position);
                }

                // The last joint goes on as far as the one before it.
                var last = skirt.At(c, joints);
                skirt._rest[last] = 2f * skirt._rest[last - 1] - skirt._rest[last - 2];
            }

            // Upright and away from the body, seen from the hips. The skirt hangs straight in the pose it was modelled in.
            // The tops of the columns lie level all round the belt, whether the petals go round (Anahí) or only fall behind (the two tails
            // of Kaya's): their plane gives the up. The petals themselves would not: tails that fall behind lean back.
            var middle = Vector3.zero;
            var down = Vector3.zero;
            for (var c = 0; c < columns; c++)
            {
                middle += skirt._rest[skirt.At(c, 0)] / columns;
                down += skirt._rest[skirt.At(c, joints)] - skirt._rest[skirt.At(c, 0)];
            }

            var up = Vector3.zero;
            for (var c = 0; c < columns; c++) up += Vector3.Cross(skirt._rest[skirt.At(c, 0)] - middle, skirt._rest[skirt.At((c + 1) % columns, 0)] - middle);
            up = (Vector3.Dot(up, down) > 0f ? -up : up).normalized;
            rig.Bones.TryGetValue("LeftUpLeg", out var hipL);
            rig.Bones.TryGetValue("RightUpLeg", out var hipR);
            if (hipL != null && hipR != null) middle = (hipL.localPosition + hipR.localPosition) * 0.5f;
            skirt._upRest = up;
            for (var c = 0; c < columns; c++) skirt._outRest[c] = Vector3.ProjectOnPlane(skirt._rest[skirt.At(c, 0)] - middle, up).normalized;

            var limbs = new List<Limb>();
            foreach (var side in new[] { "Left", "Right" })
            {
                if (!bones.TryGetValue(side + "UpLeg", out var thigh) || !bones.TryGetValue(side + "Leg", out var knee) || !bones.TryGetValue(side + "Foot", out var ankle)) continue;
                // Thigh and shin as they were measured with the trousers and the boots of the set on.
                var kaya = rig.Hero == HeroModel.Kaya;
                float hip = kaya ? 0.098f : 0.099f, bend = kaya ? 0.078f : 0.063f, heel = kaya ? 0.058f : 0.046f;
                limbs.Add(new Limb { From = thigh, To = knee, FromRadius = hip, ToRadius = bend });
                limbs.Add(new Limb { From = knee, To = ankle, FromRadius = bend, ToRadius = heel });
                // His tails reach the shins: in the last step of a heavy blow the boot of the leg behind came through them.
                if (kaya && bones.TryGetValue(side + "ToeBase", out var toe)) limbs.Add(new Limb { From = ankle, To = toe, FromRadius = heel, ToRadius = 0.045f });
            }

            // The seat, across the back of the hips: running, it came out between the petals of the back.
            if (hipL != null && hipR != null)
            {
                var ahead = Vector3.Cross(hipR.localPosition - hipL.localPosition, up).normalized;
                // Petals start at the front; pleats start at the slit, on her left, and come round by the back: the front is three quarters on.
                if (Vector3.Dot(ahead, skirt._outRest[skirt._short ? columns * 3 / 4 : 0]) < 0f) ahead = -ahead;
                var behind = ahead * (-0.034f * rig.transform.lossyScale.x / hips.lossyScale.x);
                limbs.Add(new Limb { From = hips, To = hips, AtFrom = hipL.localPosition * 0.7f + hipR.localPosition * 0.3f + behind, AtTo = hipR.localPosition * 0.7f + hipL.localPosition * 0.3f + behind, FromRadius = 0.090f, ToRadius = 0.090f });
            }

            // The coat is held off her legs by the trousers she has on, not by a number for all of them.
            skirt._limbs = skirt.IsCoat ? new Limb[0] : limbs.ToArray();
            if (skirt.IsCoat) skirt.FitCoat(rig);
            skirt._right = limbs.FindLastIndex(l => l.From.name == "RightUpLeg");
            return skirt;
        }

        private static string Name(string prefix, int column, int joint) => prefix + column.ToString("00") + "_" + joint;

        private int At(int column, int joint) => column * (_joints + 1) + joint;

        /// <summary>The column to the left of this one, or -1: column 0 (her front panel, the ends of his sash) hangs alone and the skirt is open on both sides of it. Pleats and a coat go round from the first column to the last.</summary>
        private int Beside(int column) => (_whole || column >= 1) && column + 1 < _columns ? column + 1 : -1;

        /// <summary>How far round a sheath the cloth lies under it, and how far in from its middle, m.</summary>
        private const float PressWide = 0.085f, PressIn = 0.024f;
        private readonly List<(Vector3 From, Vector3 Run, Vector3 Aside)> _presses = new List<(Vector3, Vector3, Vector3)>();

        /// <summary>A sheath hangs over the skirt this frame: the cloth stays on her side of it. Call it before the skirt moves.</summary>
        internal void Press(Transform scabbard, Vector3 aside)
        {
            if (_presses.Count < 2) _presses.Add((_hips.InverseTransformPoint(scabbard.position), _hips.InverseTransformDirection(scabbard.forward), _hips.InverseTransformDirection(aside)));
        }

        private void UnderSheaths(float scale)
        {
            foreach (var press in _presses)
            {
                Vector3 from = _hips.TransformPoint(press.From), run = _hips.TransformDirection(press.Run), aside = _hips.TransformDirection(press.Aside);
                for (var c = 0; c < _columns; c++)
                for (var j = 1; j <= _joints; j++)
                {
                    var off = _x[At(c, j)] - from;
                    off -= run * Vector3.Dot(off, run);
                    var out_ = Vector3.Dot(off, aside);
                    var over = out_ + PressIn * scale;
                    // Only the cloth on this hip: the other half of the skirt is far on the inner side.
                    if (over <= 0f) continue;
                    var near = 1f - Mathf.Clamp01((off - aside * out_).magnitude / (PressWide * scale));
                    if (near > 0f) _x[At(c, j)] -= aside * (over * Mathf.SmoothStep(0f, 1f, near * 1.6f));
                }
            }
        }

        private void OnDisable() => _sampled = false;

        private void LateUpdate() => Turn();

        internal void Tick(float dt)
        {
            if (_look == null || !_look.enabled || _look.forceRenderingOff)
            {
                _sampled = false;
                return;
            }

            if (dt < 1e-5f) return;
            var began = System.Diagnostics.Stopwatch.GetTimestamp();
            var place = _hips.position;
            var turn = _hips.rotation;
            if (!(place.sqrMagnitude < 1e12f))
            {
                _sampled = false;
                return;
            }

            var scale = transform.lossyScale.x;
            var travel = place - _lastPlace;
            // A door, a bed, a loaded journey: whatever moves the hips this far in one frame is not a movement.
            if (!_sampled || !(travel.magnitude < 0.6f + 30f * dt)) Settle(place, turn, scale);
            else
            {
                for (var i = 0; i < _limbs.Length; i++) (_limbs[i].LastA, _limbs[i].LastB) = (_limbs[i].A, _limbs[i].B);
                ReadLimbs();
                if (IsCoat) ReadCoat();
                if (dt > LongFrame) Carry(travel, turn);
                else Advance(dt, place, turn, travel, scale);
                if (!Sound())
                {
                    Resets++;
                    Settle(place, turn, scale);
                }
            }

            _lastPlace = place;
            _lastTurn = turn;
            Pose(turn);
            Took = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            _presses.Clear();
            if (Watched) Measure(scale);
        }

        private void ReadLimbs()
        {
            for (var i = 0; i < _limbs.Length; i++) (_limbs[i].A, _limbs[i].B) = (_limbs[i].From.TransformPoint(_limbs[i].AtFrom), _limbs[i].To.TransformPoint(_limbs[i].AtTo));
        }

        private void Settle(Vector3 place, Quaternion turn, float scale)
        {
            Aim(place, turn);
            for (var i = 0; i < _x.Length; i++) _before[i] = _x[i] = _goal[i];
            ReadLimbs();
            for (var i = 0; i < _limbs.Length; i++) (_limbs[i].LastA, _limbs[i].LastB) = (_limbs[i].A, _limbs[i].B);
            if (IsCoat)
            {
                ReadCoat();
                HoldCoat();
            }

            for (var i = 0; i < 12; i++) Constrain(1f, scale);
            System.Array.Copy(_x, _before, _x.Length);
            _speed = Vector3.zero;
            _sampled = true;
        }

        private void Carry(Vector3 travel, Quaternion turn)
        {
            var spin = turn * Quaternion.Inverse(_lastTurn);
            for (var i = 0; i < _x.Length; i++) _before[i] = _x[i] = _lastPlace + travel + spin * (_x[i] - _lastPlace);
            _speed = Vector3.zero;
        }

        /// <summary>The way the skirt hangs: from the belt, wherever the hips lean, but upright.</summary>
        private Quaternion Hang(Quaternion turn)
        {
            var up = turn * _upRest;
            var lean = Vector3.Angle(up, Vector3.up);
            // Lying down or swimming there is no "upright" that suits the belt: it goes half the way.
            // The long coat streams along the legs instead: half way down, it fell between them and they swam through it.
            var share = Mathf.Lerp(0.8f, _coat ? 0.05f : 0.45f, Mathf.InverseLerp(35f, 80f, lean));
            return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(up, Vector3.up), share) * turn;
        }

        private void Aim(Vector3 place, Quaternion turn)
        {
            var hang = Hang(turn);
            var size = _hips.lossyScale.x;
            for (var c = 0; c < _columns; c++)
            {
                var top = At(c, 0);
                var seat = place + turn * (_rest[top] * size);
                _goal[top] = seat;
                _out[c] = Vector3.ProjectOnPlane(hang * _outRest[c], _coat ? hang * _upRest : Vector3.up).normalized;
                var swing = _short ? WithThighs(c, hang, size) : Quaternion.identity;
                if (_short) _out[c] = (swing * _out[c]).normalized;
                for (var j = 1; j <= _joints; j++) _goal[top + j] = seat + swing * hang * (Pressed(c, _rest[top + j] - _rest[top]) * size);
                for (var j = 1; j <= _joints; j++) _length[top + j] = (_rest[top + j] - _rest[top + j - 1]).magnitude * size;
                var beside = Beside(c);
                if (beside < 0) continue;
                for (var j = 1; j <= _joints; j++) _beside[top + j] = (_rest[At(beside, j)] - _rest[top + j]).magnitude * size;
            }
        }

        /// <summary>
        /// A short skirt lies on the thighs: where one comes up, the pleats over it come up with it, and those behind stay. Hanging
        /// straight down they were only shoved aside by the knee, and bunched up at the belt.
        /// </summary>
        private Quaternion WithThighs(int c, Quaternion hang, float size)
        {
            if (_right <= 0) return Quaternion.identity;
            var down = -(hang * _upRest);
            var across = _limbs[0].From.position - _limbs[_right].From.position;
            var width = across.magnitude;
            if (width < 1e-4f) return Quaternion.identity;
            across /= width;
            var side = Vector3.Dot(hang * (_rest[At(c, 0)] * size) + _hips.position - (_limbs[0].From.position + _limbs[_right].From.position) * 0.5f, across) / (0.16f * transform.lossyScale.x);
            var left = Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * side);
            return Quaternion.Slerp(Quaternion.identity, Lift(0, c, down), left) * Quaternion.Slerp(Quaternion.identity, Lift(_right, c, down), 1f - left);
        }

        private Quaternion Lift(int limb, int c, Vector3 down)
        {
            var thigh = (_limbs[limb].To.position - _limbs[limb].From.position).normalized;
            var flat = Vector3.ProjectOnPlane(thigh, down);
            var far = flat.magnitude;
            if (far < 0.05f) return Quaternion.identity;
            var faces = Mathf.SmoothStep(0f, 1f, (Vector3.Dot(_out[c], flat / far) + 0.15f) / 0.75f);
            var turn = Quaternion.FromToRotation(down, thigh);
            turn.ToAngleAxis(out var angle, out var axis);
            return Quaternion.AngleAxis(Mathf.Min(angle * 0.9f, 82f) * faces, axis);
        }

        private void Advance(float dt, Vector3 place, Quaternion turn, Vector3 travel, float scale)
        {
            var steps = Mathf.Clamp(Mathf.CeilToInt(dt / StepTime), 1, MostSteps);
            var h = dt / steps;
            var speed = travel / dt;
            var gust = (speed - _speed) * Shared;
            _speed = speed;
            var wind = World.Atmosphere.WindField.At(place);
            var air = new Vector3(wind.x, 0f, wind.y) * (wind.z * (2.1f + wind.w));
            // The points were left with the speed of a step of another length: _before holds speeds times the last step.
            var stretch = _lastStep > 0f ? h / _lastStep : 1f;
            for (var i = 0; i < _x.Length; i++) _before[i] = _x[i] - ((_x[i] - _before[i]) * stretch + gust * h);
            _lastStep = h;

            for (var s = 1; s <= steps; s++)
            {
                var t = (float)s / steps;
                Aim(_lastPlace + travel * t, Quaternion.Slerp(_lastTurn, turn, t));
                for (var c = 0; c < _columns; c++)
                {
                    var top = At(c, 0);
                    _before[top] = _x[top];
                    _x[top] = _goal[top];
                    for (var j = 1; j <= _joints; j++)
                    {
                        var i = top + j;
                        var pull = Mathf.Lerp(_short ? ShortStiff : Stiff, _short ? ShortSoft : Soft, (j - 1f) / (_joints - 1f));
                        var now = (_x[i] - _before[i]) / h;
                        var own = (now - speed) * Mathf.Exp(-0.85f * pull * h);
                        var force = (_goal[i] - _x[i]) * (pull * pull) + (air - now) * ((_short ? ShortDrag : AirDrag) * j / _joints);
                        now = speed + Vector3.ClampMagnitude(own + force * h, 7f);
                        _before[i] = _x[i];
                        _x[i] += now * h;
                    }
                }

                if (IsCoat) System.Array.Copy(_x, _free, _x.Length);
                for (var pass = 0; pass < Passes; pass++)
                {
                    if (_presses.Count > 0) UnderSheaths(scale);
                    Constrain(t, scale);
                }

                // Heavy cloth does not bounce off a leg or a hand: what moved it out leaves it little speed.
                if (IsCoat)
                    for (var i = 0; i < _x.Length; i++) _before[i] += (_x[i] - _free[i]) * CoatDull;
            }
        }

        private float _lastStep;

        private void Constrain(float t, float scale)
        {
            for (var c = 0; c < _columns; c++)
            {
                var beside = Beside(c);
                if (beside < 0) continue;
                for (var j = 1; j <= _joints; j++)
                {
                    int a = At(c, j), b = At(beside, j);
                    var apart = _x[b] - _x[a];
                    var far = apart.magnitude;
                    if (far < 1e-5f) continue;
                    var wanted = Mathf.Clamp(far, _beside[a] * Closest, _beside[a] * Farthest);
                    var give = apart * (0.5f * (far - wanted) / far);
                    _x[a] += give;
                    _x[b] -= give;
                }
            }

            foreach (var limb in _limbs)
            {
                var a = Vector3.Lerp(limb.LastA, limb.A, t);
                var b = Vector3.Lerp(limb.LastB, limb.B, t);
                float thickA = (limb.FromRadius + Clear) * scale, thickB = (limb.ToRadius + Clear) * scale;
                for (var c = 0; c < _columns; c++)
                {
                    var beside = Beside(c);
                    for (var j = 1; j <= _joints; j++)
                    {
                        var i = At(c, j);
                        _x[i] += Out(_x[i], a, b, thickA, thickB, _out[c], out _);
                        // Half way up the petal and half way to the next column: a knee would come through between the points.
                        if (j > 1)
                        {
                            var push = Out((_x[i] + _x[i - 1]) * 0.5f, a, b, thickA, thickB, _out[c], out _);
                            _x[i] += push;
                            _x[i - 1] += push;
                        }

                        if (beside < 0) continue;
                        var next = At(beside, j);
                        var both = Out((_x[i] + _x[next]) * 0.5f, a, b, thickA, thickB, (_out[c] + _out[beside]).normalized, out _);
                        _x[i] += both;
                        _x[next] += both;
                    }
                }
            }

            if (IsCoat) ConstrainCoat(t, scale);
            var floor = transform.position.y + Ground * scale;
            for (var c = 0; c < _columns; c++)
            for (var j = 1; j <= _joints; j++)
            {
                var i = At(c, j);
                // From the belt down, so the petal never stretches.
                var along = _x[i] - _x[i - 1];
                var far = along.magnitude;
                if (far > 1e-5f) _x[i] = _x[i - 1] + along * (_length[i] / far);
                if (_x[i].y < floor && _x[i - 1].y > floor - 0.5f) _x[i].y = floor;
            }
        }

        /// <summary>The way out of a limb for a point inside it: away from its middle, and always to the outer side of the skirt.</summary>
        private static Vector3 Out(Vector3 p, Vector3 a, Vector3 b, float thickA, float thickB, Vector3 outward, out float depth)
        {
            var line = b - a;
            var t = Mathf.Clamp01(Vector3.Dot(p - a, line) / Mathf.Max(1e-6f, line.sqrMagnitude));
            var off = p - (a + line * t);
            var thick = Mathf.Lerp(thickA, thickB, t);
            depth = thick * thick - off.sqrMagnitude;
            if (depth <= 0f) return Vector3.zero;
            var far = off.magnitude;
            depth = thick - far;
            var way = far > 1e-4f ? off / far : outward;
            var inner = Vector3.Dot(way, outward);
            if (inner < 0f)
            {
                way = Vector3.ProjectOnPlane(way - 2f * inner * outward, line).normalized;
                depth = thick + far;
            }

            return way * Mathf.Min(depth, MostPush);
        }

        private bool Sound()
        {
            foreach (var p in _x)
                if (!((p - _hips.position).sqrMagnitude < 9f)) return false;
            return true;
        }

        /// <summary>Turns the bones to the points: a bone only swings, it never turns about its own length.</summary>
        private void Pose(Quaternion turn)
        {
            var hang = Hang(turn);
            for (var c = 0; c < _columns; c++)
            for (var j = 0; j < _joints; j++)
            {
                var i = At(c, j);
                var swing = Quaternion.FromToRotation(hang * (_rest[i + 1] - _rest[i]), _x[i + 1] - _x[i]);
                _bones[c * _joints + j].SetPositionAndRotation(_x[i], swing * hang * _restTurn[c * _joints + j]);
            }
        }

        private void Measure(float scale)
        {
            Deepest = 0f;
            Farthermost = 0f;
            for (var c = 0; c < _columns; c++)
            for (var j = 1; j <= _joints; j++)
            {
                var p = _x[At(c, j)];
                Farthermost = Mathf.Max(Farthermost, Vector3.Distance(p, _goal[At(c, j)]));
                foreach (var limb in _limbs)
                {
                    Out(p, limb.A, limb.B, limb.FromRadius * scale, limb.ToRadius * scale, _out[c], out var depth);
                    Deepest = Mathf.Max(Deepest, depth);
                }
            }

            _frames++;
            _cost += Took;
            if (Deepest > _worst) _worst = Deepest;
            if (Farthermost > _widest) _widest = Farthermost;
            if (Deepest > 0.015f) _inside++;
        }

        /// <summary>Only a capture asks for the measures.</summary>
        private static readonly bool Watched = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zxroupa") >= 0;
        private float _worst, _widest;
        private double _cost;
        private int _frames, _inside;

        /// <summary>One line for the log of a capture.</summary>
        internal string Report() => System.FormattableString.Invariant(
            $"[saia] {(_bones.Length > 0 ? PrefixOf(_bones[0].name) : null)}: {_frames} quadros, {_cost / Mathf.Max(1, _frames):F3} ms cada; uma junta a mais de 15 mm dentro da perna em {_inside} quadros, no máximo {_worst * 1000f:F0} mm; até {_widest * 100f:F0} cm da forma; {Resets} recomeços");

        private void OnDestroy()
        {
            if (_frames > 0) Debug.Log(Report());
        }
    }
}
