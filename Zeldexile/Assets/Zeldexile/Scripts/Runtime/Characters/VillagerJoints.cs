using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The joints that a clip of twenty-two bones does not know: the half-joints that keep the volume of a bend, the twists
    /// that spread the turn of a wrist along the forearm, three bones in each finger, and the hair, skirts and cloths that
    /// follow late. It runs over the finished pose. The bones, their weights and the card with _rig in its name come from
    /// Tools/Moradores/mor_esqueleto.py; positions there are in metres, in the axes of the person at rest.
    /// </summary>
    internal sealed class VillagerJoints
    {
#pragma warning disable 0649
        [Serializable] private sealed class HalfCard { public string osso, pai, filho; }
        [Serializable] private sealed class TwistCard { public string osso, @base, tipo; public float f; }
        [Serializable] private sealed class RayCard { public string[] ossos; public float[] pontos; }
        [Serializable] private sealed class HandCard { public string lado; public float[] frente, palma, polegarPara, polegarEixo; public float grosso; public RayCard[] dedos; public RayCard polegar; }
        [Serializable] private sealed class ContactCard { public int gomo; public float ao, lado, folga; public float[] ponto, pesos; public string[] ossos; }
        [Serializable] private sealed class ChainCard { public string[] ossos; public float[] pontos, dir, largo; public string tipo; public ContactCard[] apoios; }
        [Serializable] private sealed class Card { public HalfCard[] meias; public TwistCard[] torcoes; public HandCard[] maos; public ChainCard[] cadeias; public float[] panturrilhas; }
#pragma warning restore 0649

        private sealed class Half { internal Transform Bone, Child; internal Quaternion Rest, ChildRest; internal Vector3 Axis; internal bool Swing; internal Limb Wrist; }

        /// <summary>A bone that turns around its own length, and the levels that share the turn.</summary>
        private sealed class Limb
        {
            internal Transform Bone, Hand;
            internal Quaternion Rest, HandRest;
            /// <summary>Its length in the space of the parent and in its own.</summary>
            internal Vector3 Axis, Own;
            internal readonly List<(Transform bone, Quaternion rest, float share)> Levels = new List<(Transform, Quaternion, float)>();
            internal float Mine, Whole;
        }

        /// <summary>One finger: the bones, the hinge of each in the space of its parent and how bent the sculpture already is.</summary>
        internal sealed class Finger
        {
            internal readonly Transform[] Bones = new Transform[3];
            internal readonly Quaternion[] Rest = new Quaternion[3];
            internal readonly Vector3[] Hinge = new Vector3[3];
            internal Vector3 Side;
            internal readonly float[] Bent = new float[3], Length = new float[3], Now = new float[3], Goal = new float[3];
            internal float Splay, Seed;
            /// <summary>Only a thumb: its length at rest, how far its root swings and rolls now, should, and does around what the hand holds.</summary>
            internal Vector3 Own;
            internal float Sway, Roll, SwayGoal, RollGoal, SwayHeld, RollHeld;
            /// <summary>The knuckle and the three segments in the space of the hand.</summary>
            internal Vector3 Root;
            internal readonly Vector3[] Points = new Vector3[4];
        }

        internal sealed class Palm
        {
            internal Transform Hand;
            internal readonly Finger[] Fingers = new Finger[4];
            internal Finger Thumb;
            /// <summary>Where the fingers point, where the palm looks and where the thumb is, in the space of the hand.</summary>
            internal Vector3 Front, Down, Toward;
            internal float Thick;
            /// <summary>The bend of the thumb around the thing the hand is shaped for.</summary>
            internal readonly float[] Held = new float[3];
            /// <summary>The thumb of a pinch: swing, roll and three bends.</summary>
            internal readonly float[] Nip = new float[5];
        }

        private sealed class Chain
        {
            internal string Kind;
            internal Transform Parent;
            internal Transform[] Bones;
            internal Quaternion[] Rest;
            /// <summary>Points at rest in the space of the person, the way it faces, and the root in the space of its parent.</summary>
            internal Vector3[] Points, At, Speed;
            internal Vector3 Dir, Root;
            internal float[] Long;
            internal float Seed;
            /// <summary>Of a skirt: how far from each stretch of each leg every point was sculpted.</summary>
            internal float[] Room;
            /// <summary>The next stretch of a closed skirt, how close to it the legs were sculpted, and what the last pass asked of each bone.</summary>
            internal Chain Next;
            /// <summary>Of a skirt, this frame: the way out of each stretch of each leg over this chain, and how much of it there is.</summary>
            internal readonly Vector3[] Out = new Vector3[6];
            internal readonly float[] Slant = new float[6];
            internal float[] Gap;
            internal Quaternion[] Frame;
            internal Vector3 Start;
            /// <summary>Only a cloth that lies on somebody: across it, what is under it, and how much each stretch is tipped to lie flat.</summary>
            internal Vector3 Across;
            internal Contact[] Contacts;
            internal Contact Hold;
            internal float[] Tilt;
        }

        /// <summary>
        /// A point of the skin or of the shirt under a cloth: it goes where its own bones take it, as on the graphics card, and
        /// the stretch of cloth over it stays outside.
        /// </summary>
        private sealed class Contact
        {
            internal int Part;
            internal float Share, Side, Inner;
            internal Vector3 Off;
            internal Transform[] Bones;
            internal float[] Weights;
            internal Vector3[] Local;

            internal Vector3 Now
            {
                get
                {
                    var at = Vector3.zero;
                    for (var i = 0; i < Bones.Length; i++) at += Bones[i].TransformPoint(Local[i]) * Weights[i];
                    return at;
                }
            }
        }

        internal readonly Palm Right, Left;
        /// <summary>0 lies on the bed and does not swing.</summary>
        internal float Loose = 1f;

        private readonly Transform _root, _hips, _chest, _head;
        private readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2], _toes = new Transform[2];
        /// <summary>How thick the legs are beside those of a slender body.</summary>
        internal float Girth = 1f;
        private readonly Quaternion _hipsRest, _chestRest, _headRest;
        private readonly Quaternion[] _thighRest = new Quaternion[2], _shinRest = new Quaternion[2];
        /// <summary>From the bone of the shin to the middle of its calf, at the knee and at the ankle: a calf stands out behind.</summary>
        private readonly Vector3[] _calf = new Vector3[4];
        private readonly Vector3 _chestAt;
        private readonly List<Half> _halves = new List<Half>();
        private readonly Dictionary<Transform, Limb> _limbs = new Dictionary<Transform, Limb>();
        private readonly List<Chain> _chains = new List<Chain>();
        private Vector3 _was;
        private bool _placed;

        /// <summary>Called with the body still in the pose of the model.</summary>
        internal VillagerJoints(Transform root, Animator body, string json)
        {
            _root = root;
            var card = JsonUtility.FromJson<Card>(json);
            var bones = new Dictionary<string, Transform>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            _hips = bones["Hips"];
            _chest = bones["Spine"];
            foreach (var side in new[] { "Left", "Right" }) _arms.Add((bones[side + "Arm"], bones[side + "ForeArm"], bones[side + "Hand"]));
            _head = bones["Head"];
            _hipsRest = Away(_hips);
            _chestRest = Away(_chest);
            _headRest = Away(_head);
            _chestAt = _root.InverseTransformPoint(_chest.position);
            for (var i = 0; i < 2; i++)
            {
                _thigh[i] = bones[(i == 0 ? "Left" : "Right") + "UpLeg"];
                _shin[i] = bones[(i == 0 ? "Left" : "Right") + "Leg"];
                _foot[i] = bones[(i == 0 ? "Left" : "Right") + "Foot"];
                bones.TryGetValue((i == 0 ? "Left" : "Right") + "ToeBase", out _toes[i]);
                _thighRest[i] = Away(_thigh[i]);
                _shinRest[i] = Away(_shin[i]);
                if (card.panturrilhas == null || card.panturrilhas.Length < 8) continue;
                var behind = Vector3.ProjectOnPlane(-_root.forward, (_foot[i].position - _shin[i].position).normalized).normalized;
                for (var k = 0; k < 2; k++)
                {
                    float size = _root.lossyScale.x, r = k == 0 ? 0.096f : 0.081f, back = card.panturrilhas[(i * 2 + k) * 2] * size, front = card.panturrilhas[(i * 2 + k) * 2 + 1] * size;
                    _calf[i * 2 + k] = _shin[i].InverseTransformVector(behind * Mathf.Clamp(Mathf.Min(back + 0.008f - r, r - front), 0f, 0.13f));
                }
            }

            foreach (var twist in card.torcoes)
            {
                var bone = bones[twist.@base];
                if (!_limbs.TryGetValue(bone, out var limb))
                {
                    var next = bones[twist.@base.Replace("ForeArm", "Hand").Replace("Arm", twist.@base.Contains("Fore") ? "Arm" : "ForeArm")];
                    limb = new Limb { Bone = bone, Rest = bone.localRotation };
                    var along = (next.position - bone.position).normalized;
                    limb.Axis = Quaternion.Inverse(bone.parent.rotation) * along;
                    limb.Own = Quaternion.Inverse(bone.rotation) * along;
                    if (twist.@base.Contains("Fore")) { limb.Hand = next; limb.HandRest = next.localRotation; }
                    _limbs[bone] = limb;
                }
                limb.Levels.Add((bones[twist.osso], bones[twist.osso].localRotation, twist.f));
            }

            foreach (var half in card.meias)
            {
                var child = bones[half.filho];
                var h = new Half { Bone = bones[half.osso], Child = child, Rest = bones[half.osso].localRotation, ChildRest = child.localRotation };
                if (_limbs.TryGetValue(child, out var limb)) { h.Swing = true; h.Axis = limb.Axis; }
                else if (child.name.EndsWith("Hand")) { h.Swing = true; h.Wrist = _limbs[child.parent]; h.Axis = h.Wrist.Own; }
                _halves.Add(h);
            }

            foreach (var hand in card.maos)
            {
                var palm = Fingers(hand, bones, bones[(hand.lado == "E" ? "Left" : "Right") + "Hand"]);
                if (hand.lado == "E") Left = palm;
                else Right = palm;
            }

            FeelLegs();
            foreach (var c in card.cadeias)
            {
                var n = c.ossos.Length;
                var chain = new Chain { Kind = c.tipo, Bones = new Transform[n], Rest = new Quaternion[n], Points = Points(c.pontos), At = new Vector3[n], Speed = new Vector3[n], Long = new float[n], Dir = Point(c.dir), Seed = _chains.Count * 7.3f };
                for (var i = 0; i < n; i++)
                {
                    chain.Bones[i] = bones[c.ossos[i]];
                    chain.Rest[i] = Quaternion.Inverse(_root.rotation) * chain.Bones[i].rotation;
                    chain.Long[i] = Vector3.Distance(chain.Points[i], chain.Points[i + 1]);
                }
                if (c.apoios != null && c.apoios.Length > 0)
                {
                    chain.Across = Point(c.largo);
                    chain.Tilt = new float[n];
                    var under = new List<Contact>();
                    foreach (var a in c.apoios)
                    {
                        var at = _root.TransformPoint(Point(a.ponto));
                        // The file rounds the weights: a sum of 0.9999, times where the village is on the map, puts the point 5 cm away.
                        var sum = 0f;
                        foreach (var weight in a.pesos) sum += weight;
                        for (var i = 0; i < a.pesos.Length; i++) a.pesos[i] /= sum;
                        var contact = new Contact { Part = a.gomo, Share = a.ao, Side = a.lado, Inner = a.folga, Off = chain.Points[0] - Point(a.ponto), Weights = a.pesos, Bones = new Transform[a.ossos.Length], Local = new Vector3[a.ossos.Length] };
                        for (var i = 0; i < a.ossos.Length; i++) { contact.Bones[i] = bones[a.ossos[i]]; contact.Local[i] = contact.Bones[i].InverseTransformPoint(at); }
                        if (a.gomo < 0) chain.Hold = contact;
                        else under.Add(contact);
                    }
                    chain.Contacts = under.ToArray();
                }
                chain.Parent = chain.Bones[0].parent;
                chain.Root = chain.Parent.InverseTransformPoint(_root.TransformPoint(chain.Points[0]));
                if (chain.Kind == "saia")
                {
                    chain.Room = new float[n * 2 * 3 * 2];
                    Face(chain, _root.rotation * chain.Dir);
                    for (var i = 0; i < n; i++) Past(chain, i, _root.TransformPoint(chain.Points[i]), _root.TransformPoint(chain.Points[i + 1]), true);
                }
                _chains.Add(chain);
            }

            var ring = _chains.FindAll(c => c.Kind == "saia");
            if (ring.Count < 8) return;
            _ring = ring;
            _drawn = new Vector3[ring.Count];
            _hung = new Vector3[ring.Count];
            for (var j = 0; j < ring.Count; j++) ring[j].Next = ring[(j + 1) % ring.Count];
            foreach (var chain in ring)
            {
                chain.Frame = new Quaternion[chain.Bones.Length];
                for (var i = 0; i < chain.Bones.Length; i++) chain.At[i] = _root.TransformPoint(chain.Points[i + 1]);
            }
            foreach (var chain in ring)
            {
                chain.Gap = new float[chain.Bones.Length * 2 * 3];
                for (var i = 0; i < chain.Bones.Length; i++) Between(chain, i, _root.rotation, true);
            }
        }

        /// <summary>
        /// A stretch of a leg, thigh, shin or boot. The skirt asks for them thousands of times a frame, and they stand still
        /// while it does: everything that does not change is worked out once.
        /// </summary>
        private struct Stretch
        {
            internal bool Is, Steep;
            internal Vector3 Top, Fall, Way, Ankle;
            internal float Long, Upper, Lower;
        }

        private readonly Stretch[] _legs = new Stretch[6];
        private (Vector3 upper, Vector3 lower, Vector3 hand)[] _sleeves;
        private Vector3 _ahead;

        private void FeelLegs()
        {
            for (var leg = 0; leg < 2; leg++)
            {
                Vector3 thigh = _thigh[leg].position, shin = _shin[leg].position, foot = _foot[leg].position;
                Feel(leg * 3, thigh, shin, 0.112f, 0.100f);
                Feel(leg * 3 + 1, shin + _shin[leg].TransformVector(_calf[leg * 2]), foot + _shin[leg].TransformVector(_calf[leg * 2 + 1]), 0.105f, 0.090f);
                if (_toes[leg] != null) Feel(leg * 3 + 2, foot, _toes[leg].position, 0.070f, 0.052f);
            }
            _ahead = _root.forward;
            _sleeves ??= new (Vector3, Vector3, Vector3)[_arms.Count];
            for (var i = 0; i < _sleeves.Length; i++) _sleeves[i] = (_arms[i].upper.position, _arms[i].lower.position, _arms[i].hand.position);
        }

        private void Feel(int slot, Vector3 top, Vector3 low, float upper, float lower)
        {
            var fall = low - top;
            var far = fall.magnitude;
            _legs[slot] = new Stretch
            {
                Is = true, Top = top, Fall = fall, Way = fall / far, Ankle = top - fall.normalized * 0.030f, Long = far, Upper = upper * Girth, Lower = lower * Girth,
                Steep = slot % 3 == 2 || Mathf.Abs(fall.y) >= 0.3f * far
            };
        }

        /// <summary>Where a skirt gives way to each stretch of the legs: out of it, the way the chain faces.</summary>
        private void Face(Chain chain, Vector3 facing)
        {
            for (var s = 0; s < 6; s++)
            {
                if (!_legs[s].Is) continue;
                var outward = Vector3.ProjectOnPlane(facing, _legs[s].Way);
                var slant = outward.magnitude;
                chain.Slant[s] = slant;
                chain.Out[s] = slant < 0.2f ? Vector3.zero : outward / slant;
            }
        }

        /// <summary>The point at that distance from another, on the way to a third.</summary>
        private static Vector3 Along(Vector3 from, Vector3 to, float far)
        {
            float x = to.x - from.x, y = to.y - from.y, z = to.z - from.z, size = (float)Math.Sqrt(x * x + y * y + z * z);
            if (size <= 1e-5f) return from;
            far /= size;
            from.x += x * far; from.y += y * far; from.z += z * far;
            return from;
        }

        /// <summary>From far away nobody sees whether a knee touches the cloth from inside: the ring of the skirt is not closed.</summary>
        internal bool Far;

        private List<Chain> _ring;
        private Vector3[] _drawn, _hung;
        private const float Fold = 0.020f;

        /// <summary>
        /// The stretch between two bones of a skirt is straight: a knee or a heel under the middle of it takes both along,
        /// or it would come out where no bone looks.
        /// </summary>
        private void Between(Chain chain, int i, Quaternion hips, bool learn)
        {
            var next = chain.Next;
            Vector3 a = chain.At[i], b = next.At[i], outward = default, faces = hips * (chain.Dir + next.Dir);
            float wide = 0f, flat = 0f;
            var felt = false;
            for (var slot = 0; slot < 6; slot++)
            {
                ref readonly var s = ref _legs[slot];
                if (!s.Is || !s.Steep) continue;
                var part = slot % 3;
                float middle = (a.y + b.y) * 0.5f, t = (middle - s.Top.y) / s.Fall.y, past, r;
                Vector3 here;
                if (part == 2)
                {
                    // A boot that kicks up behind: its ankle and its heel, which stands out behind the ankle.
                    here = s.Ankle;
                    past = Mathf.Abs(middle - here.y) - 0.075f;
                    if (!learn && past > 0.05f) continue;
                    r = 0.078f * Girth;
                }
                else
                {
                    past = (t < 0.5f ? -t : t - 1f) * s.Long;
                    if (!learn && past > 0.05f) continue;
                    var on = t < 0f ? 0f : t > 1f ? 1f : t;
                    here = s.Top;
                    here.x += s.Fall.x * on; here.y += s.Fall.y * on; here.z += s.Fall.z * on;
                    r = ((part == 0 ? 0.106f : 0.101f) + ((part == 0 ? 0.096f : 0.088f) - (part == 0 ? 0.106f : 0.101f)) * on) * Girth;
                    // The hem waves: the bottom of a fold lies well inside the straight line between two bones.
                    if (part == 1 && i == chain.Bones.Length - 1) r += Fold;
                }
                if (!felt)
                {
                    // Level, and across the line between the two bones.
                    felt = true;
                    float x = b.x - a.x, z = b.z - a.z;
                    flat = x * x + z * z;
                    wide = (float)Math.Sqrt(flat);
                    if (wide >= 1e-4f)
                    {
                        outward = new Vector3(z / wide, 0f, -x / wide);
                        if (outward.x * faces.x + outward.z * faces.z < 0f) outward = new Vector3(-outward.x, 0f, -outward.z);
                    }
                }
                if (wide < 1e-4f) continue;
                float now = ((a.x + b.x) * 0.5f - here.x) * outward.x + ((a.z + b.z) * 0.5f - here.z) * outward.z;
                var seam = i * 6 + slot;
                if (!learn && (now < -0.12f || now >= r || now >= chain.Gap[seam])) continue;
                var u = ((here.x - a.x) * (b.x - a.x) + (here.z - a.z) * (b.z - a.z)) / flat;
                if (learn) { chain.Gap[seam] = past < 0.1f && u > -0.3f && u < 1.3f ? now - 0.004f : r; continue; }
                var deep = (Mathf.Min(r, chain.Gap[seam]) - now) * Mathf.SmoothStep(1f, 0f, past / 0.05f) * Mathf.SmoothStep(1f, 0f, Mathf.Max(-u, u - 1f) / 0.3f) * Mathf.InverseLerp(-0.12f, -0.06f, now);
                if (deep <= 0f) continue;
                u = Mathf.Clamp01(u);
                var part1 = deep / ((1f - u) * (1f - u) + u * u);
                a = Along(i == 0 ? chain.Start : chain.At[i - 1], a + outward * (part1 * (1f - u)), chain.Long[i]);
                b = Along(i == 0 ? next.Start : next.At[i - 1], b + outward * (part1 * u), next.Long[i]);
                chain.At[i] = a;
                next.At[i] = b;
                felt = false;
            }
        }

        private void Ring(Quaternion hips)
        {
            for (var i = 0; i < _ring[0].Bones.Length; i++)
            {
                if (i > 0)
                    foreach (var chain in _ring)
                        chain.At[i] = Along(chain.At[i - 1], chain.At[i], chain.Long[i]);
                for (var j = 0; j < _ring.Count; j++) _hung[j] = _ring[j].Start + hips * (_ring[j].Points[i + 1] - _ring[j].Points[0]);
                for (var round = 0; round < 4; round++)
                {
                    // Cloth takes its neighbours along: one stretch far out beside another that hangs would fold it over itself.
                    for (var j = 0; j < _ring.Count; j++) _drawn[j] = _ring[j].At[i] - _hung[j];
                    for (var j = 0; j < _ring.Count; j++)
                    {
                        var chain = _ring[j];
                        var at = chain.At[i] + ((_drawn[(j + 1) % _ring.Count] + _drawn[(j + _ring.Count - 1) % _ring.Count]) * 0.5f - _drawn[j]) * 0.40f;
                        var from = i == 0 ? chain.Start : chain.At[i - 1];
                        chain.At[i] = Along(from, at, chain.Long[i]);
                    }
                    foreach (var chain in _ring) Between(chain, i, hips, false);
                }
                Even(i);
                // The leg has the last word.
                for (var round = 0; round < 5; round++)
                {
                    foreach (var chain in _ring)
                    {
                        var from = i == 0 ? chain.Start : chain.At[i - 1];
                        chain.At[i] = Along(from, Past(chain, i, from, chain.At[i], false), chain.Long[i]);
                    }
                    foreach (var chain in _ring) Between(chain, i, hips, false);
                }
            }
            foreach (var chain in _ring)
            {
                var from = chain.Start;
                for (var i = 0; i < chain.Bones.Length; i++)
                {
                    chain.Bones[i].rotation = Quaternion.FromToRotation(chain.Frame[i] * (chain.Points[i + 1] - chain.Points[i]), chain.At[i] - from) * chain.Frame[i] * chain.Rest[i];
                    from = chain.At[i];
                }
            }
        }

        /// <summary>
        /// Cloth bends in a curve: where a stretch hangs and the next one goes out over a thigh, the point between them goes
        /// out to meet the line, never in, or the front would break as on a hinge.
        /// </summary>
        private void Even(int i)
        {
            if (i == 0) return;
            foreach (var chain in _ring)
            {
                Vector3 a = i == 1 ? chain.Start : chain.At[i - 2], b = chain.At[i - 1], c = chain.At[i];
                var line = c - a;
                var off = a + line * Mathf.Clamp01(Vector3.Dot(b - a, line) / Mathf.Max(1e-6f, line.sqrMagnitude)) - b;
                var outward = Vector3.ProjectOnPlane(chain.Frame[i] * chain.Dir, line.normalized);
                if (outward.sqrMagnitude < 0.04f || Vector3.Dot(off, outward) <= 0f) continue;
                chain.At[i - 1] = a + (b + off * 0.55f - a).normalized * chain.Long[i - 1];
                chain.At[i] = chain.At[i - 1] + (c - chain.At[i - 1]).normalized * chain.Long[i];
            }
        }

        private Quaternion Away(Transform bone) => Quaternion.Inverse(bone.rotation) * _root.rotation;
        private static Vector3 Point(float[] p) => new Vector3(p[0], p[1], p[2]);

        private static Vector3[] Points(float[] p)
        {
            var points = new Vector3[p.Length / 3];
            for (var i = 0; i < points.Length; i++) points[i] = new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
            return points;
        }

        // ------------------------------------------------------------------------------------------------ fingers

        private Palm Fingers(HandCard card, Dictionary<string, Transform> bones, Transform hand)
        {
            var into = Quaternion.Inverse(hand.rotation) * _root.rotation;
            var palm = new Palm { Hand = hand, Front = into * Point(card.frente), Down = into * Point(card.palma), Toward = into * Point(card.polegarPara), Thick = card.grosso };
            Vector3 front = Point(card.frente), down = Point(card.palma), hinge = Vector3.Cross(front, down).normalized;
            Finger Read(RayCard ray, Vector3 axis, bool thumb)
            {
                var finger = new Finger { Seed = UnityEngine.Random.value * 50f };
                var points = Points(ray.pontos);
                var before = 0f;
                for (var i = 0; i < 4; i++) finger.Points[i] = Quaternion.Inverse(hand.rotation) * (_root.TransformPoint(points[i]) - hand.position);
                finger.Root = finger.Points[0];
                for (var i = 0; i < 3; i++)
                {
                    var bone = finger.Bones[i] = bones[ray.ossos[i]];
                    finger.Rest[i] = bone.localRotation;
                    finger.Hinge[i] = Quaternion.Inverse(bone.parent.rotation) * (_root.rotation * axis);
                    var way = points[i + 1] - points[i];
                    finger.Length[i] = way.magnitude;
                    if (thumb) continue;
                    var angle = Mathf.Atan2(Vector3.Dot(way, down), Vector3.Dot(way, front)) * Mathf.Rad2Deg;
                    finger.Bent[i] = angle - before;
                    before = angle;
                }
                finger.Side = Quaternion.Inverse(finger.Bones[0].parent.rotation) * (_root.rotation * down);
                var first = points[1] - points[0];
                if (thumb)
                {
                    finger.Own = (finger.Points[1] - finger.Points[0]).normalized;
                    finger.Side = Vector3.Cross(finger.Hinge[0], finger.Own).normalized;
                }
                else finger.Splay = Mathf.Atan2(Vector3.Dot(first, Point(card.polegarPara)), Vector3.Dot(first, front)) * Mathf.Rad2Deg;
                return finger;
            }
            for (var i = 0; i < 4; i++) palm.Fingers[i] = Read(card.dedos[i], hinge, false);
            palm.Thumb = Read(card.polegar, Point(card.polegarEixo).normalized, true);
            return palm;
        }

        /// <summary>The bend of each joint around a handle of this radius that lies across the palm: every phalanx touches it.</summary>
        internal static void Wrap(Finger finger, float radius, float[] goal)
        {
            // Never quite straight on the first joint nor folded beyond what a hand does.
            var a = Mathf.Lerp(84f, 58f, Mathf.InverseLerp(0.010f, 0.034f, radius));
            var left = finger.Length[0] - radius * Mathf.Tan(a * 0.5f * Mathf.Deg2Rad);
            var b = Mathf.Clamp(2f * Mathf.Atan2(left, radius) * Mathf.Rad2Deg, 35f, 102f);
            left = finger.Length[1] - radius * Mathf.Tan(b * 0.5f * Mathf.Deg2Rad);
            goal[0] = a;
            goal[1] = b;
            goal[2] = Mathf.Clamp(2f * Mathf.Atan2(left, radius) * Mathf.Rad2Deg, 22f, 62f);
        }

        /// <summary>The middle of a handle held by this palm, and its way, in the space of the hand.</summary>
        internal static (Vector3 at, Vector3 along) Core(Palm palm, float radius)
        {
            Vector3 At(Finger finger)
            {
                Wrap(finger, radius, Scratch);
                return finger.Root - palm.Front * (radius * Mathf.Tan(Scratch[0] * 0.5f * Mathf.Deg2Rad)) + palm.Down * (radius + 0.002f);
            }
            Vector3 low = (At(palm.Fingers[0]) + At(palm.Fingers[1])) * 0.5f, high = (At(palm.Fingers[2]) + At(palm.Fingers[3])) * 0.5f;
            var along = Vector3.Slerp((high - low).normalized, palm.Toward, 0.5f).normalized;
            return ((low + high) * 0.5f, along);
        }

        private static readonly float[] Scratch = new float[3];

        /// <summary>
        /// Lays the pad of the thumb on the far side of the handle, next to the index. A thumb comes across the palm by
        /// swinging and rolling at its root and only then bends, so all three are searched; what a hand cannot do costs.
        /// </summary>
        internal static void Oppose(Palm palm, Vector3 at, Vector3 along, float radius, Vector3? aim = null)
        {
            var thumb = palm.Thumb;
            Vector3 hinge = thumb.Hinge[0], side = thumb.Side, own = thumb.Own;
            Vector3 a = thumb.Points[1] - thumb.Points[0], b = thumb.Points[2] - thumb.Points[1], c = thumb.Points[3] - thumb.Points[2];
            var target = at + (palm.Down * 0.94f + palm.Front * 0.25f).normalized * radius + along * (Vector3.Dot(palm.Fingers[3].Root - at, along) + 1.2f * palm.Thick);
            if (aim.HasValue) target = aim.Value;
            float Deep(Vector3 p) => aim.HasValue ? 0f : Mathf.Max(0f, radius * 0.97f - Vector3.ProjectOnPlane(p - at, along).magnitude);
            float Cost(Vector4 x)
            {
                var root = Base(thumb, x.x, x.y, x.z);
                Vector3 p1 = thumb.Points[0] + root * a, p2 = p1 + root * Quaternion.AngleAxis(x.w, hinge) * b, p3 = p2 + root * Quaternion.AngleAxis(1.8f * x.w, hinge) * c, pad = Vector3.Lerp(p2, p3, 0.6f);
                return (pad - target).magnitude + 1.5f * (Deep(p1) + Deep(p2) + Deep((p1 + p2) * 0.5f) + Deep(p3) + Deep(pad))
                    + 0.00008f * (Mathf.Max(0f, Mathf.Abs(x.x) - 35f) + Mathf.Max(0f, Mathf.Abs(x.y) - 35f) + Mathf.Max(0f, Mathf.Abs(x.z) - 45f) + 10f * Mathf.Max(0f, -x.w) + 10f * Mathf.Max(0f, x.w - 60f)) + 0.00001f * (Mathf.Abs(x.x) + Mathf.Abs(x.y) + Mathf.Abs(x.z));
            }

            var least = float.MaxValue;
            var found = Vector4.zero;
            for (var k = 0; k < 24; k++)
            {
                var x = new Vector4(k % 2 == 0 ? -12f : 12f, k / 2 % 3 * -30f, k / 6 % 2 == 0 ? -36f : 36f, k / 12 == 0 ? 28f : 54f);
                var cost = Cost(x);
                for (var step = 16f; step > 0.6f;)
                {
                    var better = false;
                    for (var i = 0; i < 8; i++)
                    {
                        var y = x;
                        y[i / 2] += i % 2 == 0 ? step : -step;
                        var now = Cost(y);
                        if (now > cost - 1e-7f) continue;
                        (x, cost, better) = (y, now, true);
                    }
                    if (!better) step *= 0.5f;
                }
                if (cost < least) (least, found) = (cost, x);
            }
            (thumb.SwayHeld, thumb.RollHeld) = (found.x, found.z);
            (palm.Held[0], palm.Held[1], palm.Held[2]) = (found.y, found.w, 0.8f * found.w);
        }

        /// <summary>How the fingers bend over the edge of something flat, the thumb against them.</summary>
        internal static readonly float[] Nipping = { 24f, 18f, 8f };

        /// <summary>
        /// A brim between the pads of index and middle finger and that of the thumb: where it is held and how it lies, in the
        /// space of the hand (up: the way of the thumb; forward: where the tips point). The thumb of it stays in Nip.
        /// </summary>
        internal static (Vector3 at, Quaternion turn) Pinch(Palm palm, float thin)
        {
            Vector3 pad = Vector3.zero, tips = Vector3.zero;
            for (var k = 2; k < 4; k++)
            {
                var f = palm.Fingers[k];
                var turn = Quaternion.identity;
                var p = f.Points[0];
                for (var i = 0; i < 3; i++)
                {
                    turn *= Quaternion.AngleAxis(Nipping[i] - f.Bent[i], f.Hinge[0]);
                    var step = turn * (f.Points[i + 1] - f.Points[i]);
                    if (i == 2) { pad += (p + step * 0.55f) * 0.5f; tips += step.normalized; }
                    p += step;
                }
            }
            tips.Normalize();
            var along = Vector3.ProjectOnPlane(palm.Toward, tips).normalized;
            var face = Vector3.Cross(tips, along);
            if (Vector3.Dot(face, palm.Down - palm.Front) < 0f) face = -face;
            var held = (palm.Thumb.SwayHeld, palm.Thumb.RollHeld, palm.Held[0], palm.Held[1], palm.Held[2]);
            Oppose(palm, pad, along, thin, pad + face * (2f * palm.Thick + thin));
            (palm.Nip[0], palm.Nip[1], palm.Nip[2], palm.Nip[3], palm.Nip[4]) = (palm.Thumb.SwayHeld, palm.Thumb.RollHeld, palm.Held[0], palm.Held[1], palm.Held[2]);
            (palm.Thumb.SwayHeld, palm.Thumb.RollHeld, palm.Held[0], palm.Held[1], palm.Held[2]) = held;
            return (pad + face * (palm.Thick + thin * 0.5f), Quaternion.LookRotation(tips, along));
        }

        /// <summary>The root of a thumb: swung across the palm, bent and rolled around its own length.</summary>
        private static Quaternion Base(Finger thumb, float sway, float bend, float roll) =>
            Quaternion.AngleAxis(sway, thumb.Side) * Quaternion.AngleAxis(bend, thumb.Hinge[0]) * Quaternion.AngleAxis(roll, thumb.Own);

        private static void Curl(Palm palm, float dt, bool snap, float life)
        {
            for (var k = 0; k < 5; k++)
            {
                var finger = k < 4 ? palm.Fingers[k] : palm.Thumb;
                // The little finger closes first, as a hand does.
                var step = snap ? 1f : 1f - Mathf.Exp(-(k < 4 ? 15f - 1.6f * k : 12f) * dt);
                var stir = life * (Mathf.PerlinNoise(finger.Seed, Time.time * 0.45f) - 0.5f);
                for (var i = 0; i < 3; i++)
                {
                    finger.Now[i] = Mathf.Lerp(finger.Now[i], finger.Goal[i], step);
                    var angle = finger.Now[i] + stir * (i == 2 ? 0.5f : 1f) - finger.Bent[i];
                    var turn = Quaternion.AngleAxis(angle, finger.Hinge[i]);
                    if (i == 0 && k < 4)
                    {
                        // Fingers fan out a little when open and close side by side in a fist.
                        var fan = (k - 1.6f) * 3.4f * Mathf.InverseLerp(75f, 10f, finger.Now[0]);
                        turn *= Quaternion.AngleAxis((fan - finger.Splay) * 0.8f * palm.Handed(), finger.Side);
                    }
                    if (i == 0 && k == 4)
                    {
                        finger.Sway = Mathf.Lerp(finger.Sway, finger.SwayGoal, step);
                        finger.Roll = Mathf.Lerp(finger.Roll, finger.RollGoal, step);
                        turn = Base(finger, finger.Sway, angle, finger.Roll);
                    }
                    finger.Bones[i].localRotation = turn * finger.Rest[i];
                }
            }
        }

        // ------------------------------------------------------------------------------------------------ each frame

        private static float Twist(Quaternion turn, Vector3 axis)
        {
            var along = turn.x * axis.x + turn.y * axis.y + turn.z * axis.z;
            return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, turn.w) * Mathf.Rad2Deg);
        }

        internal void Solve(float dt, bool snap)
        {
            foreach (var limb in _limbs.Values)
            {
                limb.Mine = Twist(limb.Bone.localRotation * Quaternion.Inverse(limb.Rest), limb.Axis);
                limb.Whole = limb.Mine;
                if (limb.Hand != null) limb.Whole += Twist(limb.Hand.localRotation * Quaternion.Inverse(limb.HandRest), limb.Own);
                limb.Whole = Mathf.Clamp(limb.Whole, -165f, 165f);
                foreach (var (bone, rest, share) in limb.Levels) bone.localRotation = Quaternion.AngleAxis(limb.Whole * share - limb.Mine, limb.Own) * rest;
            }

            foreach (var half in _halves)
            {
                var turn = half.Child.localRotation * Quaternion.Inverse(half.ChildRest);
                if (half.Swing) turn *= Quaternion.Inverse(Quaternion.AngleAxis(Twist(turn, half.Axis), half.Axis));
                turn = Quaternion.Slerp(Quaternion.identity, turn, 0.5f);
                if (half.Wrist != null) turn *= Quaternion.AngleAxis(half.Wrist.Whole * 0.95f - half.Wrist.Mine, half.Axis);
                half.Bone.localRotation = turn * half.Rest;
            }

            Curl(Right, dt, snap, 7f);
            Curl(Left, dt, snap, 7f);
            Swing(dt, snap);
        }

        private void Swing(float dt, bool snap)
        {
            if (_chains.Count == 0) return;
            FeelLegs();
            var here = _root.position;
            if (!_placed || (here - _was).sqrMagnitude > 0.6f) snap = true;
            // The air goes along with whoever walks calmly: a cloth is late to a start and to a stop, not all the way.
            _pace = snap || dt <= 0f ? Vector3.zero : Vector3.Lerp(_pace, Vector3.ClampMagnitude((here - _was) / dt, 4f), 1f - Mathf.Exp(-9f * dt));
            var facing = _root.eulerAngles.y;
            _spin = snap || dt <= 0f ? 0f : Mathf.Lerp(_spin, Mathf.Clamp(Mathf.DeltaAngle(_faced, facing) / dt, -220f, 220f), 1f - Mathf.Exp(-9f * dt));
            _faced = facing;
            _was = here;
            _placed = true;
            Quaternion yaw = _root.rotation, hips = _hips.rotation * _hipsRest, chest = _chest.rotation * _chestRest, head = _head.rotation * _headRest;
            var steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 5);
            foreach (var chain in _chains)
            {
                var from = chain.Parent.TransformPoint(chain.Root);
                if (chain.Hold != null)
                {
                    from = chain.Hold.Now + chest * chain.Hold.Off;
                    // A cloth over a shoulder lies by its own weight: a raised arm moves under it and takes it along only a little.
                    if (chain.Kind == "pano")
                    {
                        from = Vector3.Lerp(_chest.position + chest * (chain.Points[0] - _chestAt), from, 0.40f);
                        from += chest * chain.Dir * Bulge(chain, from, chest, yaw);
                    }
                    chain.Bones[0].position = from;
                }
                chain.Start = from;
                if (chain.Kind == "saia") Face(chain, hips * chain.Dir);
                var air = (_pace + Vector3.Cross(Vector3.up * (_spin * Mathf.Deg2Rad), from - here)) * (chain.Kind == "cabelo" ? 0.70f : chain.Kind == "saia" ? 0.88f : 0.93f);
                for (var i = 0; i < chain.Bones.Length; i++)
                {
                    var rest = chain.Points[i + 1] - chain.Points[i];
                    var sash = chain.Kind == "faixa";
                    var frame = Guide(chain, i, rest, yaw, hips, chest, head, out var way);
                    if (sash) way = Trail(chain, i, from, way.normalized * chain.Long[i], yaw, hips);
                    var skirt = chain.Kind == "saia" && Loose > 0.5f;
                    if (skirt) way = Past(chain, i, from, from + way.normalized * chain.Long[i], false) - from;
                    if (chain.Contacts != null && !sash) way = Lay(chain, i, from, from + way.normalized * chain.Long[i], chest, out _, true) - from;
                    var goal = from + way.normalized * chain.Long[i];
                    if (snap || Loose < 0.05f)
                    {
                        chain.At[i] = goal;
                        chain.Speed[i] = Vector3.zero;
                    }
                    else
                    {
                        // A damped spring: heavy near the root, late at the tip.
                        float rate = (chain.Kind == "brinco" ? 19f : chain.Kind == "saia" || chain.Kind == "faixa" ? 15f : chain.Kind == "pano" ? 12f : 12.5f) - 1.7f * i, h = dt / steps;
                        var speed = chain.Speed[i];
                        var at = chain.At[i];
                        for (var k = 0; k < steps; k++)
                        {
                            speed += (rate * rate * (goal - at) - 2f * 0.55f * rate * (speed - air)) * h;
                            at += speed * h;
                        }
                        var to = at - from;
                        var most = chain.Kind == "cabelo" ? 9f + 5f * i : chain.Kind == "brinco" ? 34f : 16f + 5f * i;
                        var off = Vector3.Angle(way, to);
                        if (off > most) to = Vector3.Slerp(way.normalized, to.normalized, most / off);
                        at = from + to.normalized * chain.Long[i];
                        if (chain.Kind == "cabelo") { at = Clear(at, chain.Points[i + 1], chest); if (i > 0) at = Past(at); }
                        if (sash) at = from + Trail(chain, i, from, at - from, yaw, hips).normalized * chain.Long[i];
                        if (skirt) at = from + (Past(chain, i, from, at, false) - from).normalized * chain.Long[i];
                        if (chain.Contacts != null && !sash) at = Lay(chain, i, from, at, chest, out _);
                        if (skirt && Lid.HasValue) at = from + (Under(at) - from).normalized * chain.Long[i];
                        chain.Speed[i] = Vector3.ClampMagnitude(speed, 6f);
                        chain.At[i] = at;
                    }
                    var now = (chain.At[i] - from).normalized;
                    var turn = Quaternion.FromToRotation(frame * rest, now) * frame;
                    if (chain.Contacts != null)
                    {
                        var under = sash ? hips : chest;
                        Lay(chain, i, from, chain.At[i], under, out var tilt);
                        if (sash) tilt *= Upright;
                        chain.Tilt[i] = snap ? tilt : Mathf.Lerp(chain.Tilt[i], tilt, 1f - Mathf.Exp(-22f * dt));
                        turn = Quaternion.AngleAxis(chain.Tilt[i], Vector3.Cross(under * chain.Across, under * chain.Dir)) * turn;
                    }
                    chain.Bones[i].rotation = turn * chain.Rest[i];
                    if (chain.Frame != null) chain.Frame[i] = frame;
                    from += now * chain.Long[i];
                }
            }

            if (_ring != null && Loose > 0.5f && !Far) Ring(hips);
        }

        /// <summary>
        /// A chest that bends comes out before the shoulder the cloth hangs from. If only its first stretch gave way, that would
        /// stand out in the air like a board: the edge on the shoulder goes along as far as the stretch cannot hang straight.
        /// </summary>
        private float Bulge(Chain chain, Vector3 from, Quaternion chest, Quaternion yaw)
        {
            Vector3 outward = chest * chain.Dir, across = chest * chain.Across, rest = chain.Points[1] - chain.Points[0];
            var hang = Vector3.Slerp(Vector3.Slerp(chest * rest, yaw * rest, 0.75f * Loose), Vector3.down * chain.Long[0], 0.55f * Loose);
            float end = 0f, most = 0f;
            for (var pass = 0; pass < 2; pass++)
                foreach (var contact in chain.Contacts)
                {
                    if (contact.Part != 0 || contact.Side > 0f || contact.Share > 0.9f != (pass == 0)) continue;
                    var need = Vector3.Dot(contact.Now - from - hang * contact.Share - across * contact.Side, outward) + 0.005f - contact.Inner;
                    if (pass == 0) end = Mathf.Max(end, need);
                    else most = Mathf.Max(most, (need - contact.Share * end) / (1f - contact.Share));
                }
            return Mathf.Min(most, 0.075f);
        }

        /// <summary>The two edges of a cloth and its middle.</summary>
        private static readonly float[] Edges = { -0.065f, 0f, 0.065f };

        /// <summary>
        /// A cloth over a shoulder lies on the shirt, and over the thigh of whoever sits: every stretch goes out as far as what is
        /// under its middle and its two edges asks, and is tipped by what one edge asks more than the other.
        /// </summary>
        private Vector3 Lay(Chain chain, int i, Vector3 from, Vector3 at, Quaternion chest, out float tilt, bool falls = false)
        {
            Vector3 out1 = chest * chain.Dir, across = chest * chain.Across;
            // A trunk that bends gathers the shirt over the sash, more than the few points it is felt at tell.
            var room = 0.005f + (chain.Kind == "pano" && i > 0 && Vector3.Dot(out1, _ahead) < 0f ? 0.013f * Mathf.InverseLerp(13f, 26f, Vector3.Angle(chest * Vector3.up, _hips.rotation * _hipsRest * Vector3.up)) : 0f);
            tilt = 0f;
            var sash = chain.Kind == "faixa";
            for (var round = 0; round < 3; round++)
            {
                float left = 0f, right = 0f, middle = 0f, wide = 0.05f, near = -1f;
                foreach (var contact in chain.Contacts)
                {
                    if (contact.Part != i) continue;
                    var need = (Vector3.Dot(contact.Now - from - (at - from) * contact.Share - across * contact.Side, out1) + room - contact.Inner) / contact.Share;
                    // The shoulder under the outer edge only tips the cloth: near the top, a little of it would send the whole length far off the chest.
                    if (contact.Side <= 0f || sash) near = Mathf.Max(near, need);
                    else if (need > 0f) need *= contact.Share * contact.Share;
                    if (need <= 0f) continue;
                    if (contact.Side < 0f) left = Mathf.Max(left, need);
                    else if (contact.Side > 0f) right = Mathf.Max(right, need);
                    else middle = Mathf.Max(middle, need);
                    if (contact.Side != 0f) wide = Mathf.Abs(contact.Side);
                }
                if (Vector3.Dot(out1, _ahead) < 0f)
                    foreach (var side in Edges)
                    {
                        // An elbow that goes back takes the cloth behind the shoulder along.
                        var need = Mathf.Min(0.065f, Mathf.Max(Sleeve(from + (at - from) * 0.40f + across * side, out1), Sleeve(from + (at - from) * 0.70f + across * side, out1), Sleeve(at + across * side, out1)) * 1.3f);
                        if (need <= 0f) continue;
                        // An arm under the outer edge lifts that edge; the rest still lies on the back.
                        if (side <= 0f) near = Mathf.Max(near, need);
                        if (side < 0f) left = Mathf.Max(left, need);
                        else if (side > 0f) right = Mathf.Max(right, need);
                        else middle = Mathf.Max(middle, need);
                    }
                var behind = !sash && right > 0f && middle <= 0f && left <= 0f && near > -1f && near < 0f && Vector3.Dot(out1, _ahead) < 0f;
                var lifts = Mathf.Min((right - Mathf.Max(near, -0.14f)) * 0.5f, 0.53f * wide);
                if (round == 0) tilt = Mathf.Clamp(Mathf.Atan2(behind ? lifts : (right - left) * 0.5f, wide) * Mathf.Rad2Deg, -28f, 28f);
                // What only one edge still asks is given by the tilt.
                var push = Mathf.Max(middle, round == 0 ? (left + right) * 0.5f : Mathf.Min(left, right));
                // Low on the back the shirt swells over the sash of whoever bends: there the whole width goes out with its inner edge.
                if (!sash && i > 0 && left > 0f && Vector3.Dot(out1, _ahead) < 0f) push = Mathf.Max(push, left);
                // Nothing holds it off the body: it falls on it.
                if (falls && middle <= 0f && left <= 0f && near > -1f && near < 0f) push = behind ? Mathf.Max(right - lifts, 0.85f * Mathf.Max(near, -0.14f) + lifts) : right * 0.5f + 0.85f * Mathf.Max(near, -0.14f);
                var along = at - from + out1 * push;
                if (!sash && Vector3.Dot(out1, _ahead) > 0f)
                    for (var leg = 0; leg < 2; leg++)
                    {
                        Vector3 a = _thigh[leg].position, axis = _shin[leg].position - a;
                        var length = axis.magnitude;
                        axis /= length;
                        var off = from + along - a;
                        var t = Vector3.Dot(off, axis);
                        off -= axis * t;
                        // Always out of the face the thigh turns to the trunk: a push away from its middle would throw the cloth
                        // from one side of the leg to the other in one frame.
                        var face = Vector3.ProjectOnPlane(_chest.position - _hips.position, axis).normalized;
                        // Against a knee drawn up the cloth stays on the side of the belly: past the outer edge it would drop beside the leg
                        // and come back through it.
                        var out2 = Vector3.Cross(axis, face);
                        if (Vector3.Dot(out2, a - _thigh[1 - leg].position) < 0f) out2 = -out2;
                        var strays = Vector3.Dot(off, out2) - 0.015f;
                        if (strays > 0f)
                        {
                            var back = out2 * (Mathf.Min(strays, 0.16f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.60f, axis.y)));
                            along -= back;
                            off -= back;
                        }
                        var over = Vector3.Dot(off, face);
                        var aside = (off - face * over).magnitude;
                        // Only over a thigh that is raised: standing, the cloth ends above it.
                        // A knee drawn up to get into bed brings the whole width of the trousers against it.
                        var bulk = 0.092f + 0.024f * Mathf.InverseLerp(0.05f, 0.40f, axis.y);
                        if (aside >= bulk) continue;
                        // What hangs beside the leg, or under it, stays there.
                        var deep = (Mathf.Sqrt(bulk * bulk - aside * aside) - over) * Mathf.InverseLerp(0.80f, 0.45f, -axis.y) * Mathf.InverseLerp(-0.05f, 0.03f, t)
                                   * Mathf.InverseLerp(-0.09f, -0.01f, over + 0.05f * (1f - aside / bulk));
                        if (deep > 0f) along += face * Mathf.Min(deep, 0.12f);
                    }
                at = from + along.normalized * chain.Long[i];
                if (push < 0.0005f && (round > 0 || push < 0f)) break;
            }
            return !sash && Sheet.HasValue && Vector3.Dot(out1, _ahead) < 0f ? Spread(from, at, out1, chain.Long[i]) : at;
        }

        /// <summary>The height of the mattress somebody sits or lies on: the end of a cloth behind the back lies down on it.</summary>
        internal float? Sheet;

        private Vector3 Spread(Vector3 from, Vector3 at, Vector3 outward, float length)
        {
            var top = Sheet.Value;
            if (at.y >= top) return at;
            float drop = Mathf.Clamp(top - from.y, -length, length * 0.5f), wide = Mathf.Sqrt(Mathf.Max(0f, length * length - drop * drop));
            var way = at - from + outward * (length * 0.5f);
            way.y = 0f;
            return from + way.normalized * wide + Vector3.up * drop;
        }

        /// <summary>How far a point of a cloth has to go outwards to lie over a sleeve.</summary>
        private float Sleeve(Vector3 p, Vector3 outward)
        {
            var most = 0f;
            foreach (var (upper, lower, hand) in _sleeves)
            for (var part = 0; part < 2; part++)
            {
                Vector3 a = part == 0 ? Vector3.Lerp(upper, lower, 0.12f) : lower, b = part == 0 ? lower : Vector3.Lerp(lower, hand, 0.30f), along = b - a;
                var off = p - a;
                off -= along * Mathf.Clamp01(Vector3.Dot(off, along) / along.sqrMagnitude);
                var over = Vector3.Dot(off, outward);
                var aside = (off - outward * over).magnitude;
                const float round = 0.074f;
                if (aside < round && over > -0.12f) most = Mathf.Max(most, Mathf.Sqrt(round * round - aside * aside) - over);
            }
            return most;
        }

        private Vector3 _pace;
        private float _spin, _faced;

        /// <summary>A blade worn on the back: where it starts, its way down and the way out of the back. The tails of a coat stay under it.</summary>
        internal (Vector3 at, Vector3 along, Vector3 outward)? Lid;

        private Vector3 Under(Vector3 p)
        {
            var (at, along, outward) = Lid.Value;
            var off = p - at;
            float t = Vector3.Dot(off, along), over = Vector3.Dot(off, outward) + 0.030f, side = (off - along * t - outward * (over - 0.030f)).magnitude;
            if (over <= 0f || over > 0.25f || t < -0.05f || t > 1.35f) return p;
            return p - outward * (over * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.10f, 0.19f, side)));
        }

        /// <summary>
        /// A leg never comes through the skirt over it: what is under a point of the cloth takes it outwards, thigh, shin and
        /// boot. Where the sculpture already wore it closer than that, as close stays. learn: only measures the rest.
        /// </summary>
        private Vector3 Past(Chain chain, int i, Vector3 from, Vector3 at, bool learn)
        {
            for (var round = 0; round < (learn ? 1 : 2); round++)
            for (var part = 0; part < 6; part++)
            {
                ref readonly var s = ref _legs[part];
                var slant = chain.Slant[part];
                if (!s.Is || slant < 0.2f) continue;
                Vector3 outward = chain.Out[part], way = s.Way;
                for (var half = 0; half < 2; half++)
                {
                    var share = half == 0 ? 0.55f : 1f;
                    float x = from.x + (at.x - from.x) * share - s.Top.x, y = from.y + (at.y - from.y) * share - s.Top.y, z = from.z + (at.z - from.z) * share - s.Top.z;
                    // The heel is behind the ankle.
                    float t = x * way.x + y * way.y + z * way.z, over = t - s.Long, beyond = part % 3 == 2 ? -0.07f - t : -t;
                    if (over > beyond) beyond = over;
                    if (!learn && beyond > 0.05f) continue;
                    var on = t / s.Long;
                    var r = s.Upper + (s.Lower - s.Upper) * (on < 0f ? 0f : on > 1f ? 1f : on) + (part % 3 == 1 && half == 1 && i == chain.Bones.Length - 1 ? Fold * 0.6f : 0f);
                    x -= way.x * t; y -= way.y * t; z -= way.z * t;
                    var now = x * outward.x + y * outward.y + z * outward.z;
                    if (!learn && now >= r) continue;
                    x -= outward.x * now; y -= outward.y * now; z -= outward.z * now;
                    var beside = x * x + y * y + z * z;
                    var slot = (i * 6 + part) * 2 + half;
                    if (learn) { chain.Room[slot] = beside < r * r && beyond < 0.10f ? now - 0.004f : r; continue; }
                    if (beside >= r * r) continue;
                    var need = Mathf.Min(Mathf.Sqrt(r * r - beside), chain.Room[slot]);
                    if (now >= need) continue;
                    at += outward * ((need - now) / share * Mathf.SmoothStep(0f, 1f, (r - Mathf.Sqrt(beside)) / (0.3f * r)) * Mathf.SmoothStep(1f, 0f, beyond / 0.05f) * Mathf.InverseLerp(0.2f, 0.4f, slant));
                }
            }
            return at;
        }

        /// <summary>How much whoever wears the sash is on his feet: then it lies on the front of the trousers, and not over the thigh.</summary>
        private float Upright => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.78f, Vector3.Dot((_thigh[0].position - _shin[0].position).normalized, Vector3.up)));

        private Vector3 Trail(Chain chain, int i, Vector3 from, Vector3 way, Quaternion yaw, Quaternion hips)
        {
            way = Drape(from, way, yaw);
            var on = chain.Contacts != null ? Upright : 0f;
            return on <= 0f ? way : Vector3.Lerp(way, Lay(chain, i, from, from + way, hips, out _) - from, on);
        }

        /// <summary>The end of a sash falls straight down, over the thigh of whoever sits and past its outer side.</summary>
        private Vector3 Drape(Vector3 from, Vector3 way, Quaternion yaw)
        {
            Vector3 a = _thigh[0].position, along = _shin[0].position - a, axis = along.normalized;
            for (var k = 0; k < 3; k++)
            {
                var to = from + way;
                var down = Mathf.Clamp(Vector3.Dot(to - a, axis), 0f, along.magnitude);
                var off = to - (a + axis * down);
                // The trousers are fuller at the hip than over the knee.
                var round = Mathf.Lerp(0.128f, 0.098f, down / 0.17f);
                off = Vector3.ProjectOnPlane(off, axis);
                var deep = round - off.magnitude;
                if (deep <= 0f) break;
                // Outwards: never into the lap.
                var push = (off.normalized + yaw * Vector3.left * 0.6f).normalized;
                way = (way + push * (deep * 1.1f)).normalized * way.magnitude;
            }
            return way;
        }

        private readonly List<(Transform upper, Transform lower, Transform hand)> _arms = new List<(Transform, Transform, Transform)>();

        /// <summary>A lock that meets a forearm, or the elbow of a hand on the waist, lies on its side of it.</summary>
        private Vector3 Past(Vector3 at)
        {
            const float round = 0.078f;
            foreach (var (upper, lower, hand) in _sleeves)
                for (var k = 0; k < 2; k++)
                {
                    Vector3 a = k == 0 ? Vector3.Lerp(upper, lower, 0.55f) : lower, along = (k == 0 ? lower : hand) - a;
                    var off = at - a - along * Mathf.Clamp01(Vector3.Dot(at - a, along) / Mathf.Max(1e-6f, along.sqrMagnitude));
                    var far = off.magnitude;
                    if (far < round && far > 1e-4f) at += off * ((round - far) / far);
                }
            return at;
        }

        /// <summary>Hair stays outside the back and the shoulders it lay on in the sculpture.</summary>
        private Vector3 Clear(Vector3 at, Vector3 rest, Quaternion chest)
        {
            var now = Quaternion.Inverse(chest) * (at - _chest.position);
            var was = rest - _chestAt;
            float far = new Vector2(was.x, was.z).magnitude, near = new Vector2(now.x, now.z).magnitude;
            if (near >= far * 0.97f || near < 0.01f || now.y > 0.16f) return at;
            var push = far * 0.97f / near;
            return _chest.position + chest * new Vector3(now.x * push, now.y, now.z * push);
        }

        /// <summary>The frame a segment is carried by and where it would hang if it had no weight of its own.</summary>
        private Quaternion Guide(Chain chain, int i, Vector3 rest, Quaternion yaw, Quaternion hips, Quaternion chest, Quaternion head, out Vector3 way)
        {
            var air = 0.012f * new Vector3(Mathf.PerlinNoise(chain.Seed, Time.time * 0.55f) - 0.5f, 0f, Mathf.PerlinNoise(Time.time * 0.55f, chain.Seed) - 0.5f) * (i + 1) * Loose;
            if (chain.Kind == "cabelo")
            {
                var frame = Quaternion.Slerp(chest, head, i == 0 ? 0.60f : i == 1 ? 0.25f : 0.08f);
                // A lock before the chest hangs by its weight: it never stands out in the air when she bends.
                var heavy = chain.Points[chain.Points.Length - 1].z > 0.02f ? 0.55f + 0.12f * i : 0.18f + 0.08f * i;
                way = Vector3.Slerp(frame * rest, yaw * rest, Mathf.Min(0.95f, heavy) * Loose) + air * chain.Long[i] * 6f;
                return frame;
            }
            if (chain.Kind == "brinco")
            {
                way = Vector3.Slerp(head * rest, yaw * rest, 0.92f * Loose);
                return head;
            }
            if (chain.Kind == "pano")
            {
                way = Vector3.Slerp(chest * rest, yaw * rest, 0.75f * Loose) + air;
                // It falls straight down; the shirt under it does the rest.
                way = Vector3.Slerp(way, Vector3.down * chain.Long[i], 0.55f * Loose);
                return chest;
            }

            // A skirt hangs from the hips and is pushed outwards by the leg under it: by the thigh, and past the knee by the shin.
            var hang = Vector3.Slerp(hips * rest, yaw * rest, 0.5f * Loose);
            if (chain.Kind == "faixa") { way = Vector3.Slerp(hips * rest, yaw * rest, 0.9f * Loose) + air; return hips; }
            Vector3 facing = hips * chain.Dir, best = Vector3.zero;
            var most = 0f;
            for (var leg = 0; leg < 2; leg++)
            {
                var side = leg == 0 ? -chain.Dir.x : chain.Dir.x;
                var share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.75f, 0.10f, side));
                var turn = i < chain.Bones.Length / 2 ? _thigh[leg].rotation * _thighRest[leg] : _shin[leg].rotation * _shinRest[leg];
                var move = (turn * rest - hang) * share;
                var push = Vector3.Dot(move, facing);
                // Cloth is not pulled by the leg that leaves it.
                if (push < 0f) move *= 0.22f;
                if (push <= most && best != Vector3.zero) continue;
                most = push;
                best = move;
            }
            way = hang + best + air;
            return hips;
        }
    }

    internal static class PalmSide
    {
        /// <summary>+1 when a turn around the palm takes the fingers to the thumb, -1 on the other hand.</summary>
        internal static float Handed(this VillagerJoints.Palm palm) => Vector3.Dot(Vector3.Cross(palm.Down, palm.Front), palm.Toward) > 0f ? 1f : -1f;
    }
}
