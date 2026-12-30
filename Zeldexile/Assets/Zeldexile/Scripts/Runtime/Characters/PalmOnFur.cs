using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The hand of a caress. It reads the coat under it every frame, as the animal is posed then, lays the palm on it, bends each finger
    /// until it rests there too, and never goes in. <see cref="GatherMotion"/> has the time of the gesture and the lean of the body; this has
    /// the arm, the hand and the fingers, straight on the bones of the skin, which are written anew every frame.
    /// </summary>
    [DefaultExecutionOrder(1188)] // After the presenter has settled the arms, before the twists of the skin (KayaRig).
    internal sealed class PalmOnFur : MonoBehaviour
    {
        /// <summary>The air left over the coat (m).</summary>
        private const float Air = 0.0015f;
        /// <summary>The square of coat that is read, and its cells (m).</summary>
        private const int Cells = 76;
        private const float Cell = 0.0065f, Near = 0.36f, None = -99f;
        private static readonly string[] Digits = { "Index", "Middle", "Ring", "Pinky" };

        private sealed class Coat
        {
            public Transform[] Bones;
            public Matrix4x4[] Binds, Now;
            public bool[] Used;
            public Vector3[] Points;
            public BoneWeight[] Weights;
            public int[] Close, Faces;
            public Vector3[] Posed;
        }

        private readonly List<Coat> _coats = new List<Coat>();
        private readonly float[] _height = new float[Cells * Cells];
        private readonly Transform[,] _digits = new Transform[4, 4];
        private readonly Transform[] _thumb = new Transform[4];
        private readonly float[,] _bend = new float[4, 3];
        private readonly float[] _open = new float[3];
        private KayaRig _kaya;
        private GatherMotion _gesture;
        private Func<Vector3> _touch;
        private Transform _arm, _elbow, _hand, _animal;
        private Vector3 _ahead, _across, _corner, _wrist;
        private float _side, _reach, _drop, _pitch, _roll, _lift;
        // How far the drawn hand, glove and all, comes out of its bones towards the palm: the wrist, the palm, and every finger and thumb by joint (m).
        private float _heel, _palm;
        private HeelLift _soles;
        private float _under;
        private readonly float[,] _thick = new float[5, 3];
        private bool _begun;

        /// <summary>Lays the hand of this gesture on the animal, at the place told, until the gesture ends.</summary>
        internal static void Lay(CharacterAnimator hero, GatherMotion gesture, Transform animal, Func<Vector3> touch)
        {
            var kaya = hero.GetComponentInChildren<KayaRig>();
            if (kaya == null) return;
            if (!hero.TryGetComponent<PalmOnFur>(out var palm)) palm = hero.gameObject.AddComponent<PalmOnFur>();
            palm.Begin(kaya, gesture, animal, touch);
        }

        private void Begin(KayaRig kaya, GatherMotion gesture, Transform animal, Func<Vector3> touch)
        {
            (_kaya, _gesture, _touch) = (kaya, gesture, touch);
            _animal = animal;
            _side = gesture.Left ? -1f : 1f;
            enabled = Find(gesture.Left ? "Left" : "Right");
            _reach = _drop = 0f;
            _begun = false;
        }

        private bool Find(string side)
        {
            Transform Of(string name) => _kaya.Bones.TryGetValue(side + name, out var bone) ? bone : null;
            (_arm, _elbow, _hand) = (Of("Arm"), Of("ForeArm"), Of("Hand"));
            if (_arm == null || _elbow == null || _hand == null) return false;
            for (var k = 0; k < 4; k++)
            {
                if ((_thumb[k] = Of("HandThumb" + (k + 1))) == null) return false;
                for (var f = 0; f < 4; f++)
                    if ((_digits[f, k] = Of("Hand" + Digits[f] + (k + 1))) == null) return false;
            }
            Measure();
            return true;
        }

        private Vector3 Back() => (Vector3.Cross(_digits[0, 0].position - _digits[3, 0].position, _digits[1, 0].position - _hand.position) * _side).normalized;

        private Transform Joint(int finger, int k) => finger < 4 ? _digits[finger, k] : _thumb[k];

        private void Measure()
        {
            (_heel, _palm) = (0.010f, 0.010f);
            var part = new Dictionary<Transform, int> { [_hand] = 15 };
            for (var f = 0; f < 5; f++)
                for (var k = 0; k < 3; k++) (_thick[f, k], part[Joint(f, k)]) = (0.006f, f * 3 + k);
            Vector3 back = Back(), axis = _digits[1, 0].position - _hand.position;
            foreach (var skin in _kaya.Drawn)
            {
                var mesh = skin.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var weights = mesh.boneWeights;
                var binds = mesh.bindposes;
                var bones = skin.bones;
                var points = mesh.vertices;
                if (weights.Length != points.Length) continue;
                var parts = new int[bones.Length];
                for (var b = 0; b < bones.Length; b++)
                {
                    parts[b] = -1;
                    // The halves between two joints go with the joint above them.
                    for (var at = bones[b]; at != null && at != _elbow; at = at.parent)
                        if (part.TryGetValue(at, out var found)) { parts[b] = found; break; }
                }
                for (var v = 0; v < points.Length; v++)
                {
                    var bone = weights[v].boneIndex0;
                    if (parts[bone] < 0) continue;
                    var p = bones[bone].TransformPoint(binds[bone].MultiplyPoint3x4(points[v]));
                    if (parts[bone] == 15)
                    {
                        var from = p - _hand.position;
                        float s = Vector3.Dot(from, axis) / axis.sqrMagnitude, deep = -Vector3.Dot(from - axis * s, back);
                        if (s < -0.15f || s > 1.2f || deep > 0.05f) continue;
                        if (s < 0.4f) _heel = Mathf.Max(_heel, deep);
                        if (s > 0.3f) _palm = Mathf.Max(_palm, deep);
                        continue;
                    }
                    int f = parts[bone] / 3, k = parts[bone] % 3;
                    var start = Joint(f, k).position;
                    var way = (Joint(f, k + 1).position - start).normalized;
                    var off = Vector3.ProjectOnPlane(p - start, way);
                    // A finger lies on its palm side; the thumb on whatever side it has.
                    var thick = f < 4 ? -Vector3.Dot(off, Vector3.ProjectOnPlane(back, way).normalized) : off.magnitude;
                    if (thick < 0.03f) _thick[f, k] = Mathf.Max(_thick[f, k], thick);
                }
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zxsereno") < 0) return;
            var all = "";
            for (var f = 0; f < 5; f++) for (var k = 0; k < 3; k++) all += $" {_thick[f, k] * 1000f:F0}";
            Debug.Log($"ZXSERENO: espessura da mão (mm): pulso {_heel * 1000f:F0}, palma {_palm * 1000f:F0}, dedos{all}");
        }

        // What of the skin may come under the hand: it is looked for once, and only that is posed every frame.
        private bool Read(Transform animal, Vector3 at)
        {
            _coats.Clear();
            var any = false;
            foreach (var skin in animal.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = skin.sharedMesh;
                if (!skin.enabled || mesh == null || !mesh.isReadable || mesh.boneWeights.Length != mesh.vertexCount) continue;
                var coat = new Coat { Bones = skin.bones, Binds = mesh.bindposes, Points = mesh.vertices, Weights = mesh.boneWeights };
                (coat.Now, coat.Used) = (new Matrix4x4[coat.Bones.Length], new bool[coat.Bones.Length]);
                for (var b = 0; b < coat.Bones.Length; b++) coat.Now[b] = coat.Bones[b].localToWorldMatrix * coat.Binds[b];
                var close = new List<int>();
                for (var v = 0; v < coat.Points.Length; v++)
                {
                    if ((Posed(coat, v) - at).sqrMagnitude > Near * Near) continue;
                    close.Add(v);
                    var w = coat.Weights[v];
                    if (w.weight0 > 0f) coat.Used[w.boneIndex0] = true;
                    if (w.weight1 > 0f) coat.Used[w.boneIndex1] = true;
                    if (w.weight2 > 0f) coat.Used[w.boneIndex2] = true;
                    if (w.weight3 > 0f) coat.Used[w.boneIndex3] = true;
                }
                if (close.Count == 0) continue;
                coat.Close = close.ToArray();
                coat.Posed = new Vector3[coat.Points.Length];
                var within = new bool[coat.Points.Length];
                foreach (var v in close) within[v] = true;
                var faces = new List<int>();
                var all = mesh.triangles;
                for (var f = 0; f < all.Length; f += 3)
                    if (within[all[f]] && within[all[f + 1]] && within[all[f + 2]]) faces.AddRange(new[] { all[f], all[f + 1], all[f + 2] });
                coat.Faces = faces.ToArray();
                _coats.Add(coat);
                any = true;
            }
            return any;
        }

        private static Vector3 Posed(Coat coat, int v)
        {
            var w = coat.Weights[v];
            var p = coat.Points[v];
            var at = coat.Now[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0;
            if (w.weight1 > 0f) at += coat.Now[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1;
            if (w.weight2 > 0f) at += coat.Now[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2;
            if (w.weight3 > 0f) at += coat.Now[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;
            return at;
        }

        // How high the coat is under every point of a square round the place, along the way the hand comes.
        private void Survey(Vector3 middle)
        {
            Array.Fill(_height, None);
            // More of it on his side: that is where a hand out of reach ends.
            _corner = middle - (_ahead + _across) * (Cells * Cell * 0.5f) - _ahead * 0.05f;
            _corner.y = 0f;
            foreach (var coat in _coats)
            {
                for (var b = 0; b < coat.Bones.Length; b++)
                    if (coat.Used[b]) coat.Now[b] = coat.Bones[b].localToWorldMatrix * coat.Binds[b];
                // Every point in cells of the square, with its height.
                foreach (var v in coat.Close)
                {
                    var p = Posed(coat, v);
                    var from = p - _corner;
                    from.y = 0f;
                    coat.Posed[v] = new Vector3(Vector3.Dot(from, _across) / Cell - 0.5f, p.y - _under, Vector3.Dot(from, _ahead) / Cell - 0.5f);
                }
                for (var f = 0; f < coat.Faces.Length; f += 3) Lie(coat.Posed[coat.Faces[f]], coat.Posed[coat.Faces[f + 1]], coat.Posed[coat.Faces[f + 2]]);
            }
        }

        private void Lie(Vector3 a, Vector3 b, Vector3 c)
        {
            int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(Cells - 1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int z0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)))), z1 = Mathf.Min(Cells - 1, Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
            var area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
            if (Mathf.Abs(area) < 1e-6f) return;
            for (var k = z0; k <= z1; k++)
                for (var i = x0; i <= x1; i++)
                {
                    float u = ((i - a.x) * (c.z - a.z) - (c.x - a.x) * (k - a.z)) / area, v = ((b.x - a.x) * (k - a.z) - (i - a.x) * (b.z - a.z)) / area;
                    if (u < -0.001f || v < -0.001f || u + v > 1.001f) continue;
                    var y = a.y + u * (b.y - a.y) + v * (c.y - a.y);
                    if (_height[k * Cells + i] < y) _height[k * Cells + i] = y;
                }
        }

        // The coat under something as wide as a finger: a flank beside it counts too.
        private float Under(Vector3 at, float wide) =>
            Mathf.Max(Height(at), Mathf.Max(Mathf.Max(Height(at + _across * wide), Height(at - _across * wide)), Height(at + _ahead * wide)));

        private float Height(Vector3 at)
        {
            var from = at - _corner;
            from.y = 0f;
            float x = Vector3.Dot(from, _across) / Cell - 0.5f, z = Vector3.Dot(from, _ahead) / Cell - 0.5f;
            int i = Mathf.FloorToInt(x), k = Mathf.FloorToInt(z);
            if (i < 0 || k < 0 || i >= Cells - 1 || k >= Cells - 1) return None;
            float a = _height[k * Cells + i], b = _height[k * Cells + i + 1], c = _height[(k + 1) * Cells + i], d = _height[(k + 1) * Cells + i + 1];
            if (Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)) <= None) return Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
            return Mathf.Lerp(Mathf.Lerp(a, b, x - i), Mathf.Lerp(c, d, x - i), z - k);
        }

        // The mean height of a strip of coat, seen from the middle of the palm.
        private float Mean(Vector3 at, float x0, float x1, float z0, float z1)
        {
            float sum = 0f;
            var n = 0;
            for (var i = 0; i < 5; i++)
                for (var k = 0; k < 5; k++)
                {
                    var h = Height(at + _across * Mathf.Lerp(x0, x1, i / 4f) + _ahead * Mathf.Lerp(z0, z1, k / 4f));
                    if (h <= None) continue;
                    sum += h;
                    n++;
                }
            return n == 0 ? None : sum / n;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (_gesture.Active && _gesture.Open) (_reach, _drop) = _gesture.Laying;
            else _reach = Mathf.MoveTowards(_reach, 0f, dt / 0.18f);
            if (!(_gesture.Active && _gesture.Open) && _reach <= 0f || _arm == null) { enabled = false; return; }
            if (_reach <= 0f || dt <= 0f && !_begun) return;

            var shoulder = _arm.position;
            // The whole body still goes up on its soles after this (HeelLift): until then the coat is that much lower to it.
            if (_soles == null) _soles = _kaya.GetComponent<HeelLift>();
            _under = _soles != null ? _soles.Raises : 0f;
            var place = _touch();
            // The animal is posed by now.
            if (_animal != null && !Read(_animal, place)) { enabled = false; return; }
            _animal = null;
            place.y -= _under;
            _ahead = Vector3.ProjectOnPlane(place - shoulder, Vector3.up).normalized;
            _across = Vector3.Cross(Vector3.up, _ahead);
            Survey(place);
            // To and fro along the coat, and lighter on the way back.
            place += _ahead * (0.020f * Mathf.Sin(Time.time * 4.2f) * _drop);

            // The hand in its own axes: where the knuckles are and where the palm looks, whoever made the skeleton.
            var inside = Quaternion.Inverse(_hand.rotation);
            Vector3 Own(Transform bone) => inside * (bone.position - _hand.position);
            Vector3 knuckle = Own(_digits[1, 0]), wide = Own(_digits[0, 0]) - Own(_digits[3, 0]);
            var frame = Quaternion.LookRotation(knuckle, -_side * Vector3.Cross(knuckle, wide));

            var arm = Vector3.Distance(shoulder, _elbow.position) + Vector3.Distance(_elbow.position, _hand.position) - 0.008f;
            Quaternion turned = default;
            Vector3 wrist = default;
            for (var pass = 0; pass < 7; pass++)
            {
                float front = Mean(place, -0.025f, 0.025f, 0.02f, 0.075f), behind = Mean(place, -0.025f, 0.025f, -0.075f, -0.02f);
                float right = Mean(place, 0.015f, 0.045f, -0.03f, 0.03f), left = Mean(place, -0.045f, -0.015f, -0.03f, 0.03f);
                var pitch = front <= None || behind <= None ? 0f : Mathf.Clamp(Mathf.Atan2(front - behind, 0.095f) * Mathf.Rad2Deg, -38f, 34f);
                var roll = right <= None || left <= None ? 0f : Mathf.Clamp(Mathf.Atan2(right - left, 0.06f) * Mathf.Rad2Deg, -16f, 16f);
                var ease = !_begun ? 1f : pass > 0 ? 0f : 1f - Mathf.Exp(-12f * dt);
                (_pitch, _roll) = (Mathf.Lerp(_pitch, pitch, ease), Mathf.Lerp(_roll, roll, ease));
                turned = Quaternion.LookRotation(_ahead, Vector3.up) * Quaternion.Euler(-_pitch, 0f, _roll) * Quaternion.Inverse(frame);
                wrist = place - turned * (knuckle * 0.62f);
                wrist.y = Rest(wrist, turned);
                if (Vector3.Distance(wrist, shoulder) <= arm) break;
                // Out of reach: nearer to him, on the same coat, as far as the arm gets at this height.
                float down = wrist.y - shoulder.y, flat = Vector3.ProjectOnPlane(wrist - shoulder, Vector3.up).magnitude;
                place -= _ahead * Mathf.Clamp(flat - Mathf.Sqrt(Mathf.Max(0.0004f, arm * arm - down * down)) + 0.002f, 0.002f, 0.06f);
            }
            // The coat is made of points: their steps are not for the hand to follow.
            _lift = _begun ? Mathf.Lerp(_lift, wrist.y, 1f - Mathf.Exp(-22f * dt)) : wrist.y;
            _begun = true;
            var over = (1f - _drop) * 0.085f;
            wrist.y = Mathf.Max(_lift, wrist.y - 0.0015f) + over;

            LimbReach.Solve(_arm, _elbow, _hand, wrist, _across * (_side * 0.75f) - Vector3.up * 0.45f - _ahead * 0.35f, _reach);
            _hand.rotation = Quaternion.Slerp(_hand.rotation, turned, _reach);
            Fold(over, 1f - Mathf.Exp(-16f * dt));
            Clear();
        }

        // Whatever the reach and the joints left in the coat comes out, the whole hand together.
        private void Clear()
        {
            for (var pass = 0; pass < 2; pass++)
            {
                var need = 0f;
                void Ask(Vector3 at, float radius)
                {
                    var h = Under(at, radius * 0.7f);
                    if (h > None) need = Mathf.Max(need, h + radius + 0.0005f - at.y);
                }
                Ask(_hand.position, _heel);
                Ask(Vector3.Lerp(_hand.position, _digits[1, 0].position, 0.5f), Mathf.Max(_heel, _palm));
                for (var f = 0; f < 5; f++)
                    for (var k = 0; k < 4; k++)
                    {
                        var at = Joint(f, k).position;
                        if (f == 4 && k == 0) continue;
                        Ask(at, k == 0 ? _palm : _thick[f, k - 1]);
                        if (k > 0) Ask((at + Joint(f, k - 1).position) * 0.5f, _thick[f, k - 1]);
                    }
                if (need < 0.0005f) return;
                var turned = _hand.rotation;
                LimbReach.Solve(_arm, _elbow, _hand, _hand.position + Vector3.up * Mathf.Min(need, 0.12f), _across * (_side * 0.75f) - Vector3.up * 0.45f - _ahead * 0.35f, 1f);
                _hand.rotation = turned;
            }
        }

        /// <summary>The height of the wrist at which the hand, turned so, just touches.</summary>
        private float Rest(Vector3 wrist, Quaternion turned)
        {
            var inside = Quaternion.Inverse(_hand.rotation);
            var most = None;
            void Ask(Vector3 own, float radius)
            {
                var at = turned * own;
                var h = Height(wrist + at);
                if (h > None) most = Mathf.Max(most, h + radius + Air - at.y);
            }
            Ask(Vector3.zero, _heel);
            for (var f = 0; f < 4; f++)
            {
                var own = inside * (_digits[f, 0].position - _hand.position);
                Ask(own, _palm);
                Ask(own * 0.75f, _palm);
                Ask(own * 0.45f, Mathf.Max(_palm, _heel));
            }
            Ask(inside * (_thumb[1].position - _hand.position), _thick[4, 1]);
            Ask(inside * ((_thumb[1].position + _thumb[2].position) * 0.5f - _hand.position), _thick[4, 1]);
            return most <= None ? wrist.y : most;
        }

        // Each finger bends, joint by joint, until it rests on the coat; past an edge it only hangs a little.
        private void Fold(float over, float ease)
        {
            var back = Back();
            bool Clear(Vector3 at, float thick)
            {
                var h = Under(at, thick * 0.7f);
                return h <= None || at.y - over >= h + thick + Air;
            }
            for (var f = 0; f < 4; f++)
            {
                var along = Vector3.ProjectOnPlane(_digits[f, 3].position - _digits[f, 0].position, back).normalized;
                var last = 0f;
                for (var k = 0; k < 3; k++)
                {
                    Transform joint = _digits[f, k], next = _digits[f, k + 1];
                    var from = joint.position;
                    var length = Vector3.Distance(from, next.position);
                    Vector3 Way(float angle) => along * Mathf.Cos(angle * Mathf.Deg2Rad) - back * Mathf.Sin(angle * Mathf.Deg2Rad);
                    bool Free(float angle) { var way = Way(angle) * length; return Clear(from + way, _thick[f, k]) && Clear(from + way * 0.5f, _thick[f, k]); }
                    float least = k == 0 ? -16f : last - 6f, angle = last + (k == 0 ? 30f : 26f);
                    while (angle > least && !Free(angle)) angle -= 4f;
                    for (float step = 2f; step > 0.4f; step *= 0.5f) if (Free(angle + step)) angle += step;
                    // It gives way at once and settles at leisure.
                    _bend[f, k] = angle < _bend[f, k] ? angle : Mathf.Lerp(_bend[f, k], angle, ease);
                    last = _bend[f, k];
                    var turn = Quaternion.FromToRotation(next.position - from, Way(last)) * joint.rotation;
                    joint.rotation = Quaternion.Slerp(joint.rotation, turn, _reach);
                }
            }
            // The thumb lies as it is and only keeps out.
            for (var k = 0; k < 3; k++)
            {
                Transform joint = _thumb[k], next = _thumb[k + 1];
                var way = next.position - joint.position;
                var axis = Vector3.Cross(way, back).normalized;
                var angle = 0f;
                bool Out(float turn) { var to = Quaternion.AngleAxis(turn, axis) * way; return Clear(joint.position + to, _thick[4, k]) && Clear(joint.position + to * 0.5f, _thick[4, k]); }
                while (angle < 60f && !Out(angle)) angle += 3f;
                _open[k] = angle > _open[k] ? angle : Mathf.Lerp(_open[k], angle, ease);
                joint.rotation = Quaternion.AngleAxis(_open[k] * _reach, axis) * joint.rotation;
            }
        }
    }
}
