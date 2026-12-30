using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The open coat of the Arara-azul goes over whatever she has on her legs and under her hands. Its columns are as fine as a hand and feel three things
    /// the other skirts do not: the trousers as they are cut (measured on the mesh of the pair she wears, not a number for all
    /// of them), the skirt in motion under it, which it presses in and lies over, and the palms and fingers, that sink into it.
    /// Where there is no room for cloth between a hand and the hip, <see cref="BodyClearance"/> asks <see cref="Room"/> and opens the arm.
    /// </summary>
    public sealed partial class PetalSkirt
    {
        /// <summary>Air between the lining and what lies under it, and between the cloth and a hand, m.</summary>
        private const float CoatAir = 0.007f, HandAir = 0.004f;
        /// <summary>A hand dents the cloth whole this far beside it, and not at all from here on, m.</summary>
        private const float DentWhole = 0.034f, DentNone = 0.105f;
        /// <summary>Cloth further out than this over the inner side of a hand is not under it: the hand went in by the open front.</summary>
        private const float DentDeep = 0.13f;
        /// <summary>Share of its flare that a skirt under the coat loses.</summary>
        private const float Pressing = 0.8f;
        /// <summary>How much nearer to the eye the coat is drawn round the belt, m.</summary>
        private const float DrawnNearer = 0.02f;
        /// <summary>Share of a push that does not become speed, and how much a column follows its two neighbours in one pass.</summary>
        private const float CoatDull = 0.9f, Follow = 0.3f;

        private KayaRig _rig;
        private readonly List<PetalSkirt> _others = new List<PetalSkirt>();
        private int _frame = -1;

        // The cloth has a thickness: how far the mesh stands inside and outside its columns at each joint, m; less than nothing where all of it lies on the other side.
        private float[] _in, _outer;
        /// <summary>How far each joint stays off this pair of trousers: what the cloth needs, and never more than it was modelled with, or it would never come to rest.</summary>
        private float[] _off;
        private Vector3[] _free, _bent;

        // ---- what a skirt under the coat gives
        private float _pressed;
        private float[] _cover;

        /// <summary>A surface round a line, by how far along it and which way round: the thickness of a trouser leg, or of the seat about the hips.</summary>
        private sealed class Shell
        {
            internal const int Along = 9, Round = 24;
            internal Transform Bone;
            internal Vector3 At, To, Side;
            internal readonly float[] Radius = new float[Along * Round];
            internal bool Open;
            internal float Most;
            internal Vector3 A, B, U, LastA, LastB, LastU;

            internal void Read()
            {
                (LastA, LastB, LastU) = (A, B, U);
                A = Bone.TransformPoint(At);
                B = Bone.TransformPoint(To);
                U = Bone.TransformDirection(Side);
            }

            internal void Hold() => (LastA, LastB, LastU) = (A, B, U);

            internal float Of(float t, float turn)
            {
                t = Mathf.Clamp01(t) * (Along - 1);
                turn = Mathf.Repeat(turn / (2f * Mathf.PI), 1f) * Round;
                int i = Mathf.Min((int)t, Along - 2), k = (int)turn % Round, l = (k + 1) % Round;
                float f = t - i, g = turn - Mathf.Floor(turn);
                return Mathf.Lerp(Mathf.Lerp(Radius[i * Round + k], Radius[i * Round + l], g), Mathf.Lerp(Radius[(i + 1) * Round + k], Radius[(i + 1) * Round + l], g), f);
            }
        }

        private readonly List<Shell> _shells = new List<Shell>();
        private SkinnedMeshRenderer _under;

        // The skirt under the coat: how far it stands from the plumb line of the hips, by height and by bearing.
        private const int Tall = 12, Wide = 36;
        private readonly float[] _field = new float[Tall * Wide];
        private bool _skirted;
        private Vector3 _fieldAt, _fieldUp, _fieldX, _fieldY;
        private float _fieldTop, _fieldStep;

        private struct Finger
        {
            public Transform From, To;
            public float Radius;
            public Vector3 A, B, LastA, LastB;
            /// <summary>Away from the leg it hangs beside: the side of the cloth on which the hand is.</summary>
            public Vector3 Away;
        }

        private Finger[] _hands = new Finger[0];

        /// <summary>One frame, in order: a skirt under the coat moves first, and the coat lies over it.</summary>
        private void Turn()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            if (!IsCoat)
            {
                Tick(Time.deltaTime);
                return;
            }

            var began = System.Diagnostics.Stopwatch.GetTimestamp();
            var theirs = Look();
            var looked = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000f / System.Diagnostics.Stopwatch.Frequency - theirs;
            Tick(Time.deltaTime);
            Took += looked;
        }

        private void FitCoat(KayaRig rig)
        {
            _rig = rig;
            var fingers = new List<Finger>();
            foreach (var side in new[] { "Left", "Right" })
            {
                void Add(string from, string to, float radius)
                {
                    if (rig.Bones.TryGetValue(side + from, out var a) && rig.Bones.TryGetValue(side + to, out var b)) fingers.Add(new Finger { From = a, To = b, Radius = radius });
                }

                Add("Hand", "HandIndex1", 0.019f);
                Add("Hand", "HandPinky1", 0.019f);
                foreach (var name in new[] { "Index", "Middle", "Ring", "Pinky" })
                {
                    Add("Hand" + name + "1", "Hand" + name + "4", 0.012f);
                }

                Add("HandThumb1", "HandThumb3", 0.013f);
            }

            _hands = fingers.ToArray();
            Thickness();
            Nearer();
        }

        /// <summary>
        /// Round the belt the coat is sewn to her and cannot give way to a buckle or the head of a petal: there, as long hair does down
        /// the back, it is drawn a little nearer to the eye (_Lift, by the fourth UV) and only wins the depth test. A hand is thicker than that.
        /// </summary>
        private void Nearer()
        {
            var mesh = _look != null ? _look.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return;
            var bones = _look.bones;
            var seat = System.Array.IndexOf(bones, _hips);
            if (seat < 0) return;
            var arm = System.Array.ConvertAll(bones, b => b != null && (b.name.Contains("Arm") || b.name.Contains("Hand") || b.name.Contains("Shoulder")));
            var bind = mesh.bindposes[seat];
            var size = _hips.lossyScale.x;
            var belt = Vector3.Dot(_rest[At(1, 0)], _upRest);
            var points = mesh.vertices;
            var weights = mesh.boneWeights;
            var share = new Vector2[points.Length];
            for (var v = 0; v < points.Length; v++)
            {
                var w = weights[v];
                var sleeve = (arm[w.boneIndex0] ? w.weight0 : 0f) + (arm[w.boneIndex1] ? w.weight1 : 0f) + (arm[w.boneIndex2] ? w.weight2 : 0f) + (arm[w.boneIndex3] ? w.weight3 : 0f);
                var high = (Vector3.Dot(bind.MultiplyPoint3x4(points[v]), _upRest) - belt) * size;
                share[v].x = (1f - Mathf.Clamp01(sleeve * 4f)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, 0.05f, high)) * Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(-0.22f, -0.10f, high));
            }

            mesh.SetUVs(3, share);
            foreach (var material in _look.sharedMaterials)
                if (material != null && material.HasProperty("_Lift")) material.SetFloat("_Lift", DrawnNearer);
        }

        /// <summary>How far the mesh stands inside and outside the columns, as it was modelled: the coat has a lining and layers of points over it.</summary>
        private void Thickness()
        {
            var points = _rest.Length;
            _in = new float[points];
            _outer = new float[points];
            _off = new float[points];
            _free = new Vector3[points];
            _bent = new Vector3[points];
            var mesh = _look != null ? _look.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return;
            var bones = _look.bones;
            var binds = mesh.bindposes;
            var column = new int[bones.Length];
            for (var i = 0; i < bones.Length; i++) column[i] = System.Array.IndexOf(_bones, bones[i]);
            var found = new List<float>[points];
            for (var i = 0; i < points; i++) found[i] = new List<float>();
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var size = _hips.lossyScale.x;
            var ratio = _bones[0].lossyScale.x / size;
            for (var v = 0; v < vertices.Length; v++)
            {
                var w = weights[v];
                float all = 0f, off = 0f, best = 0f;
                int near = -1;
                void Take(int bone, float weight)
                {
                    if (weight <= 0f || column[bone] < 0) return;
                    int c = column[bone] / _joints, j = column[bone] % _joints;
                    int top = At(c, j);
                    // From the way the column hung when it was fitted: it may be in motion now.
                    var p = _rest[top] + _restTurn[column[bone]] * (binds[bone].MultiplyPoint3x4(vertices[v]) * ratio);
                    var line = _rest[top + 1] - _rest[top];
                    var t = Vector3.Dot(p - _rest[top], line) / Mathf.Max(1e-9f, line.sqrMagnitude);
                    off += weight * Vector3.Dot(p - (_rest[top] + line * t), _outRest[c]) * size;
                    all += weight;
                    if (weight > best) (best, near) = (weight, t > 0.5f ? top + 1 : top);
                }

                Take(w.boneIndex0, w.weight0);
                Take(w.boneIndex1, w.weight1);
                Take(w.boneIndex2, w.weight2);
                Take(w.boneIndex3, w.weight3);
                if (all > 0.6f) found[near].Add(off / all);
            }

            for (var i = 0; i < points; i++)
            {
                if (found[i].Count < 6) continue;
                found[i].Sort();
                _in[i] = Mathf.Clamp(-found[i][(int)(found[i].Count * 0.06f)], -0.045f, 0.045f);
                _outer[i] = Mathf.Clamp(found[i][(int)((found[i].Count - 1) * 0.94f)], 0.003f - _in[i], 0.045f);
            }

            foreach (var side in new[] { _in, _outer })
            {
                var raw = (float[])side.Clone();
                for (var c = 0; c < _columns; c++)
                for (var j = 0; j <= _joints; j++)
                {
                    float sum = raw[At(c, j)] * 2f, many = 2f;
                    void With(int d, int k)
                    {
                        if (d < 0 || d >= _columns || k < 0 || k > _joints) return;
                        sum += raw[At(d, k)];
                        many++;
                    }

                    With(c - 1, j);
                    With(c + 1, j);
                    With(c, j - 1);
                    With(c, j + 1);
                    side[At(c, j)] = Mathf.Max(raw[At(c, j)] - 0.005f, sum / many);
                }
            }
        }

        /// <summary>What she wears under the coat now. Returns the milliseconds the skirts under it took for themselves.</summary>
        private float Look()
        {
            var theirs = 0f;
            _skirted = false;
            var legs = _rig.LegsShown;
            if (legs != _under)
            {
                _under = legs;
                Cut(legs);
            }

            _rig.GetComponents(_others);
            foreach (var other in _others)
            {
                if (other == this) continue;
                // The sashes of the jumpsuit were made with the coat: they hang as they were modelled.
                var mine = Worn && other.Worn && PrefixOf(other._bones[0].name) != Sashes;
                other._pressed = Mathf.MoveTowards(other._pressed, mine ? 1f : 0f, Time.deltaTime / 0.25f);
                if (mine && other._cover == null) other.CoverBy(this);
                if (!mine) continue;
                other.Turn();
                theirs += other.Took;
                Spread(other);
            }

            return theirs;
        }

        private void CoverBy(PetalSkirt coat)
        {
            if (_outer == null) Thickness();
            _cover = new float[_columns];
            for (var c = 0; c < _columns; c++)
            {
                var near = -1f;
                for (var k = 1; k < coat._columns; k++) near = Mathf.Max(near, Vector3.Dot(_outRest[c], coat._outRest[k]));
                // All of it under the coat, none of it from 26 degrees past its edge.
                _cover[c] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.90f, 0.99f, near));
            }
        }

        /// <summary>A joint of a skirt under the coat, as it was modelled but pressed in: the same length, with less flare.</summary>
        private Vector3 Pressed(int c, Vector3 hangs)
        {
            if (_pressed <= 0f || _cover == null || _cover[c] <= 0f) return hangs;
            var far = hangs.magnitude;
            var flare = Vector3.Dot(hangs, _outRest[c]);
            if (flare <= 0f) return hangs;
            return (hangs - _outRest[c] * (flare * Pressing * _cover[c] * Mathf.SmoothStep(0f, 1f, _pressed))).normalized * far;
        }

        // ------------------------------------------------------------ the trousers

        /// <summary>Measures the pair of trousers on its own mesh, leg by leg and round the hips.</summary>
        private void Cut(SkinnedMeshRenderer legs)
        {
            _shells.Clear();
            var mesh = legs != null ? legs.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return;
            var bones = legs.bones;
            var binds = mesh.bindposes;
            int Bone(string name) => System.Array.FindIndex(bones, b => b != null && b.name == name);
            var seat = Bone("Hips");
            if (seat < 0) return;
            // What hangs from a skirt is not trousers, nor are the arms: with no trousers on, the mesh is her whole body.
            var arms = System.Array.FindAll(bones, b => b != null && (b.name == "LeftShoulder" || b.name == "RightShoulder"));
            var hangs = new bool[bones.Length];
            for (var i = 0; i < bones.Length; i++) hangs[i] = bones[i] != null && (PrefixOf(bones[i].name) != null || System.Array.Exists(arms, a => bones[i].IsChildOf(a)));
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var solid = new bool[vertices.Length];
            for (var v = 0; v < solid.Length; v++)
            {
                var w = weights[v];
                solid[v] = (hangs[w.boneIndex0] ? w.weight0 : 0f) + (hangs[w.boneIndex1] ? w.weight1 : 0f) + (hangs[w.boneIndex2] ? w.weight2 : 0f) + (hangs[w.boneIndex3] ? w.weight3 : 0f) < 0.4f;
            }

            Vector3 Origin(int bone, int within) => binds[within].MultiplyPoint3x4(binds[bone].inverse.MultiplyPoint3x4(Vector3.zero));
            int hipL = Bone("LeftUpLeg"), hipR = Bone("RightUpLeg");
            if (hipL < 0 || hipR < 0) return;
            Vector3 left = Origin(hipL, seat), right = Origin(hipR, seat), middle = (left + right) * 0.5f;
            // About the hips: from the crotch to the belt, where the coat already hangs.
            var size = _hips.lossyScale.x;
            Wrap(seat, middle - _upRest * (0.03f / size), middle + _upRest * (0.13f / size), _ => true, true);
            foreach (var side in new[] { "Left", "Right" })
            {
                int thigh = Bone(side + "UpLeg"), knee = Bone(side + "Leg"), ankle = Bone(side + "Foot");
                var mine = side == "Left" ? left - middle : right - middle;
                bool Mine(int v) => Vector3.Dot(binds[seat].MultiplyPoint3x4(vertices[v]) - middle, mine) > 0f;
                if (knee < 0) continue;
                Wrap(thigh, Vector3.zero, Origin(knee, thigh), Mine, false);
                if (ankle >= 0) Wrap(knee, Vector3.zero, Origin(ankle, knee), Mine, false);
            }

            for (var i = 0; i < _off.Length; i++)
            {
                var free = float.MaxValue;
                foreach (var shell in _shells)
                {
                    // Trousers and columns as they were modelled, seen from the bone of the shell.
                    var bone = System.Array.IndexOf(bones, shell.Bone);
                    var p = binds[bone].MultiplyPoint3x4(binds[seat].inverse.MultiplyPoint3x4(_rest[i])) - shell.At;
                    var line = shell.To - shell.At;
                    var t = Vector3.Dot(p, line) / line.sqrMagnitude;
                    if (shell.Open && (t < 0f || t > 1f)) continue;
                    t = Mathf.Clamp01(t);
                    p -= line * t;
                    var turn = Mathf.Atan2(Vector3.Dot(p, Vector3.Cross(line.normalized, shell.Side)), Vector3.Dot(p, shell.Side));
                    free = Mathf.Min(free, p.magnitude * shell.Bone.lossyScale.x - shell.Of(t, turn));
                }

                _off[i] = Mathf.Max(0.004f, Mathf.Min(_in[i] + CoatAir, free));
            }

            void Wrap(int bone, Vector3 from, Vector3 to, System.Func<int, bool> mine, bool open)
            {
                var shell = new Shell { Bone = bones[bone], At = from, To = to, Open = open };
                var line = to - from;
                var way = line.normalized;
                shell.Side = Vector3.ProjectOnPlane(Mathf.Abs(way.x) < 0.8f ? Vector3.right : Vector3.forward, way).normalized;
                var other = Vector3.Cross(way, shell.Side);
                var scale = bones[bone].lossyScale.x;
                var most = shell.Radius;
                for (var v = 0; v < vertices.Length; v++)
                {
                    if (!solid[v]) continue;
                    var p = binds[bone].MultiplyPoint3x4(vertices[v]) - from;
                    var t = Vector3.Dot(p, line) / line.sqrMagnitude;
                    if (t < -0.06f || t > 1.06f || !mine(v)) continue;
                    p -= line * t;
                    var a = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(Vector3.Dot(p, other), Vector3.Dot(p, shell.Side)) / (2f * Mathf.PI), 1f) * Shell.Round + 0.5f) % Shell.Round;
                    var i = Mathf.Clamp(Mathf.RoundToInt(t * (Shell.Along - 1)), 0, Shell.Along - 1) * Shell.Round + a;
                    most[i] = Mathf.Max(most[i], p.magnitude * scale);
                }

                // An empty cell takes its neighbours'.
                for (var pass = 0; pass < 12; pass++)
                {
                    var before = (float[])most.Clone();
                    for (var i = 0; i < most.Length; i++)
                    {
                        if (before[i] > 0f) continue;
                        int row = i / Shell.Round, a = i % Shell.Round;
                        float sum = 0f, many = 0f;
                        void With(int r, int k)
                        {
                            if (r < 0 || r >= Shell.Along) return;
                            var value = before[r * Shell.Round + (k + Shell.Round) % Shell.Round];
                            if (value <= 0f) return;
                            sum += value;
                            many++;
                        }

                        With(row, a - 1);
                        With(row, a + 1);
                        With(row - 1, a);
                        With(row + 1, a);
                        if (many > 0f) most[i] = sum / many;
                    }
                }

                foreach (var far in most) shell.Most = Mathf.Max(shell.Most, far);
                shell.Read();
                shell.Hold();
                _shells.Add(shell);
            }
        }

        // ------------------------------------------------------------ the skirt under it

        /// <summary>How far the skirt under the coat stands out this frame, all round.</summary>
        private void Spread(PetalSkirt skirt)
        {
            var turn = _hips.rotation;
            var hang = Hang(turn);
            var scale = transform.lossyScale.x;
            _fieldUp = hang * _upRest;
            _fieldAt = _hips.position;
            _fieldX = Vector3.ProjectOnPlane(hang * _outRest[1], _fieldUp).normalized;
            _fieldY = Vector3.Cross(_fieldUp, _fieldX);
            _fieldTop = 0.06f * scale;
            _fieldStep = 0.05f * scale;
            System.Array.Clear(_field, 0, _field.Length);
            var many = skirt._columns;
            for (var h = 0; h < Tall; h++)
            {
                var level = _fieldTop - h * _fieldStep;
                for (var c = 0; c < many; c++) (_ringTurn[c], _ringFar[c]) = skirt.At(level, c, _fieldAt, _fieldUp, _fieldX, _fieldY);
                for (var c = 0; c < many; c++)
                {
                    var d = skirt.Beside(c);
                    // The front panel hangs alone, but the cloth of the coat may still slide over its edges.
                    if (d < 0) d = c;
                    var from = _ringTurn[c];
                    var span = Mathf.DeltaAngle(from * Mathf.Rad2Deg, _ringTurn[d] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    const float cell = 2f * Mathf.PI / Wide;
                    int first = Mathf.CeilToInt((from + Mathf.Min(0f, span)) / cell - 1.5f), last = Mathf.FloorToInt((from + Mathf.Max(0f, span)) / cell + 1.5f);
                    for (var n = first; n <= last; n++)
                    {
                        var k = (n % Wide + Wide) % Wide;
                        var off = n * cell - from;
                        var t = Mathf.Abs(span) > 1e-3f ? off / span : 0f;
                        var past = Mathf.Max(0f, Mathf.Max(-t, t - 1f)) * Mathf.Abs(span);
                        if (Mathf.Abs(span) <= 1e-3f) past = Mathf.Abs(off);
                        if (past >= cell * 1.5f) continue;
                        var far = Mathf.Lerp(_ringFar[c], _ringFar[d], Mathf.Clamp01(t)) * (1f - Mathf.SmoothStep(0f, 1f, past / (cell * 1.5f)));
                        ref var held = ref _field[h * Wide + k];
                        if (far > held) held = far;
                    }
                }
            }

            _skirted = true;
        }

        private readonly float[] _ringTurn = new float[64], _ringFar = new float[64];

        /// <summary>Which way and how far out a column stands at this height, its cloth included; nothing below its tip.</summary>
        private (float turn, float far) At(float level, int c, Vector3 middle, Vector3 up, Vector3 x, Vector3 y)
        {
            var scale = transform.lossyScale.x;
            var top = At(c, 0);
            var p = _x[top] - middle;
            var thick = _outer[top];
            var high = Vector3.Dot(p, up);
            var fade = 1f;
            if (level < high)
            {
                var j = 1;
                for (; j <= _joints; j++)
                {
                    var q = _x[top + j] - middle;
                    var low = Vector3.Dot(q, up);
                    if (low <= level)
                    {
                        var t = (high - level) / Mathf.Max(1e-5f, high - low);
                        p = Vector3.Lerp(p, q, t);
                        thick = Mathf.Lerp(thick, _outer[top + j], t);
                        break;
                    }

                    (p, high, thick) = (q, low, _outer[top + j]);
                }

                if (j > _joints) fade = 1f - Mathf.SmoothStep(0f, 1f, (high - level) / (0.09f * scale));
            }

            float a = Vector3.Dot(p, x), b = Vector3.Dot(p, y);
            return (Mathf.Atan2(b, a), (Mathf.Sqrt(a * a + b * b) + thick * scale) * fade);
        }

        private float Beneath(Vector3 p, out Vector3 way, out float far)
        {
            p -= _fieldAt;
            var h = (_fieldTop - Vector3.Dot(p, _fieldUp)) / _fieldStep;
            float a = Vector3.Dot(p, _fieldX), b = Vector3.Dot(p, _fieldY);
            far = Mathf.Sqrt(a * a + b * b);
            way = far > 1e-4f ? (_fieldX * a + _fieldY * b) / far : _fieldX;
            if (h < 0f || h >= Tall - 1) return 0f;
            var turn = Mathf.Repeat(Mathf.Atan2(b, a) / (2f * Mathf.PI), 1f) * Wide;
            int i = (int)h, k = (int)turn % Wide, l = (k + 1) % Wide;
            float f = h - i, g = turn - Mathf.Floor(turn);
            return Mathf.Lerp(Mathf.Lerp(_field[i * Wide + k], _field[i * Wide + l], g), Mathf.Lerp(_field[(i + 1) * Wide + k], _field[(i + 1) * Wide + l], g), f);
        }

        // ------------------------------------------------------------ what holds the coat

        private void ReadCoat()
        {
            foreach (var shell in _shells) shell.Read();
            for (var i = 0; i < _hands.Length; i++)
            {
                (_hands[i].LastA, _hands[i].LastB) = (_hands[i].A, _hands[i].B);
                (_hands[i].A, _hands[i].B) = (_hands[i].From.position, _hands[i].To.position);
                _hands[i].Away = AwayFromLeg((_hands[i].A + _hands[i].B) * 0.5f);
            }
        }

        /// <summary>Square to the thigh nearest to this point, away from it; nothing far from both.</summary>
        private Vector3 AwayFromLeg(Vector3 p)
        {
            var best = 0.34f * transform.lossyScale.x;
            var away = Vector3.zero;
            // The seat, then thigh and shin of each side.
            for (var s = 1; s < _shells.Count; s += 2)
            {
                var line = _shells[s].B - _shells[s].A;
                var off = p - _shells[s].A;
                off -= line * Mathf.Min(1f, Vector3.Dot(off, line) / Mathf.Max(1e-6f, line.sqrMagnitude));
                var far = off.magnitude;
                if (far >= best || far < 1e-4f) continue;
                best = far;
                away = off / far;
            }

            return away;
        }

        private void HoldCoat()
        {
            foreach (var shell in _shells) shell.Hold();
            for (var i = 0; i < _hands.Length; i++) (_hands[i].LastA, _hands[i].LastB) = (_hands[i].A, _hands[i].B);
        }

        /// <summary>Hands first, then what lies under the cloth: between the two, it is the hand that has to give way.</summary>
        private void ConstrainCoat(float t, float scale)
        {
            Together();
            Dent(t, scale);
            if (_skirted)
                for (var c = 1; c < _columns; c++)
                for (var j = 1; j <= _joints; j++)
                {
                    var i = At(c, j);
                    var need = Beneath(_x[i], out var way, out var far);
                    if (need <= 0f) continue;
                    var over = need + (_in[i] + CoatAir) * scale - far;
                    if (over > 0f) _x[i] += way * Mathf.Min(over, MostPush * scale);
                }

            foreach (var shell in _shells)
            {
                Vector3 a = Vector3.Lerp(shell.LastA, shell.A, t), b = Vector3.Lerp(shell.LastB, shell.B, t), line = b - a;
                var long2 = Mathf.Max(1e-6f, line.sqrMagnitude);
                var way = line / Mathf.Sqrt(long2);
                var x = Vector3.ProjectOnPlane(Vector3.Lerp(shell.LastU, shell.U, t), way).normalized;
                var y = Vector3.Cross(way, x);
                for (var c = 1; c < _columns; c++)
                {
                    for (var j = 1; j <= _joints; j++)
                    {
                        var i = At(c, j);
                        _x[i] += OutOf(shell, _x[i], a, line, long2, x, y, _off[i] * scale, _out[c]);
                    }
                }
            }
        }

        private static Vector3 OutOf(Shell shell, Vector3 p, Vector3 a, Vector3 line, float long2, Vector3 x, Vector3 y, float air, Vector3 outward)
        {
            var t = Vector3.Dot(p - a, line) / long2;
            // The seat ends at the belt and at the crotch; a leg is round at both ends.
            if (shell.Open && (t < 0f || t > 1f)) return Vector3.zero;
            t = Mathf.Clamp01(t);
            var off = p - (a + line * t);
            var far = off.magnitude;
            if (far >= shell.Most + air || far < 1e-5f) return Vector3.zero;
            var thick = shell.Of(t, Mathf.Atan2(Vector3.Dot(off, y), Vector3.Dot(off, x))) + air;
            if (far >= thick) return Vector3.zero;
            var way = off / far;
            if (shell.Open) return way * Mathf.Min(thick - far, MostPush);
            // The way out bends toward the outer side of the coat, the more the deeper on the wrong side it is: cloth never comes out between the legs, and never jumps.
            var outer = Vector3.ProjectOnPlane(outward, line).normalized;
            var turned = (way + outer * Mathf.Max(0f, 1f - 2f * Vector3.Dot(way, outer))).normalized;
            var along = Vector3.Dot(off, turned);
            return turned * Mathf.Min(Mathf.Sqrt(Mathf.Max(0f, along * along + thick * thick - far * far)) - along, MostPush);
        }

        /// <summary>One cloth: what carries a column off its place carries those beside it a little too.</summary>
        private void Together()
        {
            var row = _joints + 1;
            for (var i = row; i < _x.Length; i++) _bent[i] = _x[i] - _goal[i];
            for (var c = 1; c < _columns; c++)
            for (var j = 1; j <= _joints; j++)
            {
                var i = At(c, j);
                var mean = c == 1 ? _bent[i + row] : c == _columns - 1 ? _bent[i - row] : (_bent[i - row] + _bent[i + row]) * 0.5f;
                _x[i] += (mean - _bent[i]) * Follow;
            }
        }

        /// <summary>The cloth gives way under a palm and the fingers, softly round them.</summary>
        private void Dent(float t, float scale)
        {
            for (var h = 0; h < _hands.Length; h++)
            {
                var away = _hands[h].Away;
                if (away == Vector3.zero) continue;
                Vector3 a = Vector3.Lerp(_hands[h].LastA, _hands[h].A, t), b = Vector3.Lerp(_hands[h].LastB, _hands[h].B, t), line = b - a;
                var long2 = Mathf.Max(1e-6f, line.sqrMagnitude);
                float thick = _hands[h].Radius * scale, none = DentNone * scale + thick;
                for (var i = _joints + 1; i < _x.Length; i++)
                {
                    if (i % (_joints + 1) == 0) continue;
                    var off = _x[i] - a;
                    off -= line * Mathf.Clamp01(Vector3.Dot(off, line) / long2);
                    var over = Vector3.Dot(off, away);
                    var beside2 = off.sqrMagnitude - over * over;
                    if (beside2 >= none * none) continue;
                    over += thick + (_outer[i] + HandAir) * scale;
                    if (over <= 0f) continue;
                    var share = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DentWhole * scale + thick, none, Mathf.Sqrt(Mathf.Max(0f, beside2))));
                    share *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DentDeep * 0.7f * scale, DentDeep * scale, over));
                    // The edge of the dent slopes: what is only a little too far out there may stay.
                    over -= (1f - share) * 0.03f * scale;
                    if (over > 0f && share > 0f) _x[i] -= away * Mathf.Min(over * share, MostPush * scale);
                }
            }
        }

        /// <summary>How far, and which way, a ball at this point has to go so that the coat fits between it and what she wears; nothing where the coat is open.</summary>
        internal Vector3 Room(Vector3 point, float radius)
        {
            if (!Worn || !_sampled || _in == null) return Vector3.zero;
            var scale = transform.lossyScale.x;
            // The columns it lies against and the joint at its height.
            var best = float.MaxValue;
            int at = -1, column = 0;
            for (var c = 1; c < _columns; c++)
            for (var j = 0; j <= _joints; j++)
            {
                var i = At(c, j);
                var off = _x[i] - point;
                off -= _out[c] * (Vector3.Dot(off, _out[c]) * 0.7f);
                var d = off.sqrMagnitude;
                if (d < best) (best, at, column) = (d, i, c);
            }

            // Past the front edge or under the hem there is no cloth to make room for.
            var share = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f * scale, 0.10f * scale, Mathf.Sqrt(best)));
            if (at < 0 || share <= 0f) return Vector3.zero;
            var cloth = (_in[at] + _outer[at] + CoatAir + HandAir + radius) * scale;
            var push = Vector3.zero;
            foreach (var shell in _shells)
            {
                var line = shell.B - shell.A;
                var way = line.normalized;
                var x = Vector3.ProjectOnPlane(shell.U, way).normalized;
                push += OutOf(shell, point + push, shell.A, line, Mathf.Max(1e-6f, line.sqrMagnitude), x, Vector3.Cross(way, x), cloth, _out[column]);
            }

            if (_skirted)
            {
                var need = Beneath(point + push, out var way, out var far);
                if (need > 0f && need + cloth > far) push += way * Mathf.Min(need + cloth - far, 0.12f * scale);
            }

            return push * share;
        }
    }
}
