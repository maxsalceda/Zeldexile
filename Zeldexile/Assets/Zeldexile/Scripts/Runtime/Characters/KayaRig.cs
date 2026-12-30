using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The parts of Kaya's skeleton that nothing else animates, and his wardrobe.
    /// <para>
    /// The 65 core bones carry Mixamo's names and are posed by <see cref="SkinnedRigDriver"/> and
    /// <see cref="DirectLayer"/>. The others are side branches that follow them: twist levels along the arm, forearm,
    /// thigh and shin (so a turned wrist or a turned leg does not wring the skin like a sweet wrapper), half joints
    /// at the shoulder, elbow, wrist, hip, knee, ankle and every knuckle (which hold the volume of a folded joint),
    /// toes, face and the sockets gear is hung on. This runs after both layers and solves the followers from the pose they left;
    /// it is the same calculation Tools/Kaya/kaya_rig.py does in Blender, where the skin weights were tested.
    /// </para>
    /// <para>
    /// Wardrobe: every vertex of the body carries the number of its zone in the second UV. A piece of clothing lists
    /// the zones it covers for certain (kaya_rig.json, measured by Tools/Kaya/k53_exporta.py); while it is worn the
    /// body's triangles there are not drawn, so skin never shows through cloth. Near the hems the skin is still drawn;
    /// there it draws in by the amount measured over fifteen extreme poses (third UV, Tools/Kaya/k52b_recuo.py).
    /// </para>
    /// <para>
    /// Armour with a model of its own (<see cref="KayaBody.OutfitData"/>) is one more file on the same skeleton: its meshes are
    /// hung on these bones the first time a piece is worn, follow the corrective shapes of the garment they replace and are
    /// then pieces like any other. One garment a place: putting one on takes the other off.
    /// </para>
    /// <para>
    /// Anahí stands on the same skeleton and wears by the same rules, with her own files (<see cref="Hero"/>). Her face and
    /// her eyes are pieces too, but they are her body: never taken off, never covered, and they cover nothing.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public sealed class KayaRig : MonoBehaviour
    {
        private enum TwistMode { Own, Child }
        private enum HalfMode { Half, Swing, SwingAndTwist }

        private sealed class TwistGroup
        {
            public TwistMode Mode;
            /// <summary>The bone whose turn is shared out (Own: the bone itself; Child: its child, the hand or foot).</summary>
            public Transform Source;
            public Quaternion SourceRest;
            public Vector3 Axis;
            public Transform[] Levels;
            public Quaternion[] LevelRest;
            public float[] Share;
        }

        private sealed class HalfJoint
        {
            public HalfMode Mode;
            public Transform Bone, Follows;
            public Quaternion Rest;
            public Vector3 Axis;
        }

        private readonly List<TwistGroup> _twists = new List<TwistGroup>();
        private readonly List<HalfJoint> _halves = new List<HalfJoint>();
        private readonly Dictionary<string, Transform> _sockets = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();

        /// <summary>Every bone of the skeleton by name, the extra ones included (toes, face, twist, sockets).</summary>
        public IReadOnlyDictionary<string, Transform> Bones => _bones;

        /// <summary>The sockets by name ("Encaixe_MaoD", "Encaixe_Costas"...), each a bone that follows the body.</summary>
        public IReadOnlyDictionary<string, Transform> Sockets => _sockets;

        /// <summary>A socket to hang gear on, or null: see kaya_rig.json for the list and what each is for.</summary>
        public Transform Socket(string name) => _sockets.TryGetValue(name, out var t) ? t : null;

        /// <summary>Only the skeleton, from the hips down: <see cref="Bones"/> also has the nodes of the meshes.</summary>
        public int SkeletonBones { get; private set; }
        public int TwistBones { get; private set; }
        public int HalfJoints => _halves.Count;

        /// <summary>Whose body this is: the clothes and the armour come from this hero's files, whoever is being played.</summary>
        public HeroModel Hero { get; private set; } = HeroModel.Kaya;

        /// <summary>Reads the followers at the bind pose. Call before anything turns a bone.</summary>
        internal void Bind(HeroModel hero, Transform model, KayaBody.RigData data)
        {
            Hero = hero;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (!_bones.ContainsKey(t.name)) _bones[t.name] = t;
            // Parents first, as they were modelled: a head of hair hung later is measured on this pose.
            if (_bones.TryGetValue("Hips", out var first))
                foreach (var t in first.GetComponentsInChildren<Transform>(true)) _bind.Add((t, t.localPosition, t.localRotation, t.localScale));
            _data = data;
            SkeletonBones = 0;
            if (_bones.TryGetValue("Hips", out var hips))
                foreach (var t in hips.GetComponentsInChildren<Transform>(true))
                    if (_bones.TryGetValue(t.name, out var own) && own == t) SkeletonBones++;

            foreach (var twist in data.torcoes)
            {
                if (!_bones.TryGetValue(twist.osso, out var bone) || !_bones.TryGetValue(twist.filho, out var child)) continue;
                var own = twist.modo == "proprio";
                var levels = new List<Transform>();
                var shares = new List<float>();
                foreach (var level in twist.niveis)
                    if (_bones.TryGetValue(level.osso, out var t))
                    {
                        levels.Add(t);
                        shares.Add(level.f);
                    }

                if (levels.Count == 0) continue;
                var group = new TwistGroup
                {
                    Mode = own ? TwistMode.Own : TwistMode.Child,
                    Source = own ? bone : child,
                    SourceRest = own ? bone.localRotation : child.localRotation,
                    // Along the limb, in the bone's own space: the child's rest offset.
                    Axis = child.localPosition.normalized,
                    Levels = levels.ToArray(),
                    LevelRest = new Quaternion[levels.Count],
                    Share = shares.ToArray(),
                };
                for (var i = 0; i < levels.Count; i++) group.LevelRest[i] = levels[i].localRotation;
                _twists.Add(group);
                TwistBones += levels.Count;
            }

            foreach (var half in data.meias)
            {
                if (!_bones.TryGetValue(half.osso, out var bone) || !_bones.TryGetValue(half.filho, out var follows)) continue;
                var mode = half.modo == "meio" ? HalfMode.Half : half.modo == "balanco" ? HalfMode.Swing : HalfMode.SwingAndTwist;
                var axis = follows.localPosition.normalized;
                if (mode == HalfMode.Swing)
                {
                    // The limb's own axis: toward the next joint (elbow, knee).
                    var next = Next(follows);
                    if (next == null) continue;
                    axis = next.localPosition.normalized;
                }

                _halves.Add(new HalfJoint { Mode = mode, Bone = bone, Follows = follows, Rest = follows.localRotation, Axis = axis });
            }

            _muscles = BodyMuscles.Bind(Hero?.Name, _bones, data.musculos, transform.lossyScale.x);

            foreach (var socket in data.encaixes)
                if (_bones.TryGetValue(socket.nome, out var t)) _sockets[socket.nome] = t;

            _reach = data.largura_corretivos > 0f ? data.largura_corretivos : 60f;
            foreach (var c in data.corretivos ?? new KayaBody.Corrective[0])
            {
                if (!_bones.TryGetValue(c.@base, out var seat) || !_bones.TryGetValue(c.osso, out var from) || !_bones.TryGetValue(c.filho, out var to)) continue;
                var dirs = new Vector3[c.dirs.Length / 3];
                for (var i = 0; i < dirs.Length; i++) dirs[i] = new Vector3(c.dirs[3 * i], c.dirs[3 * i + 1], c.dirs[3 * i + 2]).normalized;
                if (c.mat.Length != dirs.Length * dirs.Length)
                {
                    Debug.LogError(Hero.Name + ": a tabela das formas corretivas de " + c.osso + " não bate com as direções dela.");
                    continue;
                }

                _correctives.Add(new Corrective
                {
                    Data = c, Base = seat, From = from, To = to, Dirs = dirs, Near = new float[dirs.Length], Raw = new float[dirs.Length], Weights = new float[c.formas.Length],
                    // The visual stands at the origin facing +Z here: world axes are the file's.
                    Seat = seat.rotation,
                    // The middle of the trousers belongs to both thighs: the right one's entry follows the left one's.
                    Pair = c.meio != null && c.meio.Length > 0 ? _correctives.Find(o => o.Data.malhas[0] == c.malhas[0]) : null,
                    Middle = new float[c.meio?.Length ?? 0],
                    Right = c.osso.StartsWith("Right"),
                });
            }
        }

        private sealed class Corrective
        {
            public KayaBody.Corrective Data;
            public Transform Base, From, To;
            public Quaternion Seat;
            public Vector3[] Dirs;
            public float[] Near, Raw, Weights;
            public SkinnedMeshRenderer[] Skins;
            /// <summary>One index a skin and shape; -1 where a skin does not carry it.</summary>
            public int[] Shapes, MiddleShapes;
            /// <summary>The other limb, where the two share a piece of cloth, and how much of the shared shapes is in.</summary>
            public Corrective Pair;
            public float[] Middle;
            public bool Right;
            /// <summary>How folded the outline was last told this side is.</summary>
            public float Folded;
        }

        private readonly List<Corrective> _correctives = new List<Corrective>();
        private float _reach = 60f;

        /// <summary>
        /// Cloth over a shoulder or a hip cannot be right by turning bones alone. Tools/Kaya/k52d_corretivos.py lays it as
        /// real cloth in nine poses of each side; here each shape comes in as the limb nears its pose: full there,
        /// nothing in every other pose and in the neutral ones.
        /// </summary>
        private void Correct()
        {
            foreach (var c in _correctives)
            {
                if (c.Skins == null) continue;
                var limb = (c.To.position - c.From.position).normalized;
                var seen = c.Seat * (Quaternion.Inverse(c.Base.rotation) * limb);
                for (var i = 0; i < c.Dirs.Length; i++)
                {
                    var angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(seen, c.Dirs[i]), -1f, 1f)) * Mathf.Rad2Deg / _reach;
                    c.Near[i] = Mathf.Exp(-angle * angle);
                }

                // Every pose, the neutral ones too, has its share, and the shares make one whole: with more than that the
                // cloth of two neighbouring poses would add up and swell.
                var whole = 1e-6f;
                for (var s = 0; s < c.Raw.Length; s++)
                {
                    var w = 0f;
                    for (var i = 0; i < c.Near.Length; i++) w += c.Data.mat[s * c.Near.Length + i] * c.Near[i];
                    c.Raw[s] = Mathf.Max(0f, w);
                    whole += c.Raw[s];
                }

                for (var s = 0; s < c.Weights.Length; s++)
                {
                    var w = c.Raw[s] / whole;
                    // Half a percent of a fold cannot be seen, and an unchanged weight costs nothing.
                    if (Mathf.Abs(w - c.Weights[s]) < 0.005f && (w > 0f || c.Weights[s] == 0f)) continue;
                    c.Weights[s] = w;
                    for (var k = 0; k < c.Skins.Length; k++)
                    {
                        var shape = c.Shapes[k * c.Weights.Length + s];
                        if (shape >= 0) c.Skins[k].SetBlendShapeWeight(shape, w * 100f);
                    }
                }

                Fold(c);

                // The gusset was laid with both thighs up. With one forward and the other back it would be pulled along,
                // so it goes only as far as the thigh that is raised the least.
                if (c.Pair == null) continue;
                for (var s = 0; s < c.Middle.Length; s++)
                {
                    var w = Mathf.Min(c.Weights[s], c.Pair.Weights[s]);
                    if (w == c.Middle[s]) continue;
                    c.Middle[s] = w;
                    for (var k = 0; k < c.Skins.Length; k++)
                    {
                        var shape = c.MiddleShapes[k * c.Middle.Length + s];
                        if (shape >= 0) c.Skins[k].SetBlendShapeWeight(shape, w * 100f);
                    }
                }
            }
        }

        /// <summary>
        /// Tells the outline how folded the cloth of this side is: there its hull goes further back, or it shows between the
        /// folds as black dots (ToonOutlineTextured.shader, marked by Tools/Kaya/k53_exporta.py). A thigh out to the side
        /// opens the pocket instead of closing it, and keeps the plain line.
        /// </summary>
        private void Fold(Corrective c)
        {
            var amount = 0f;
            for (var s = 0; s < c.Weights.Length; s++)
                if (!c.Data.formas[s].StartsWith("CoxaLado", System.StringComparison.Ordinal)) amount += c.Weights[s];
            amount = Mathf.Clamp01((amount - 0.25f) / 0.35f);
            if (Mathf.Abs(amount - c.Folded) < 0.01f && (amount > 0f && amount < 1f || amount == c.Folded)) return;
            c.Folded = amount;
            _paint ??= new MaterialPropertyBlock();
            foreach (var skin in c.Skins)
            {
                skin.GetPropertyBlock(_paint);
                var folds = _paint.GetVector(OutlineFold);
                folds[c.Right ? 1 : 0] = amount;
                _paint.SetVector(OutlineFold, folds);
                skin.SetPropertyBlock(_paint);
            }
        }

        private static readonly int OutlineFold = Shader.PropertyToID("_OutlineFold");
        private MaterialPropertyBlock _paint;

        /// <summary>How much of a corrective shape is in now, 0 to 1 ("BracoAltoE", "CoxaPeitoD"...).</summary>
        public float ShapeOf(string shape)
        {
            foreach (var c in _correctives)
            {
                var i = System.Array.IndexOf(c.Data.formas, shape);
                if (i >= 0) return c.Weights[i];
            }

            return 0f;
        }

        private void FindShapes()
        {
            foreach (var c in _correctives)
            {
                var skins = new List<SkinnedMeshRenderer>();
                foreach (var name in c.Data.malhas)
                foreach (var piece in _pieces.Values)
                    if ((piece.Data.malha == name || piece.Data.formas_de == name) && piece.Skin.sharedMesh != null) skins.Add(piece.Skin);
                c.Skins = skins.ToArray();
                c.Shapes = Indices(c.Data.formas);
                c.MiddleShapes = Indices(c.Data.meio ?? new string[0]);
                // What was hung on him in the middle of a gesture starts where that gesture is; Correct only writes what changes.
                for (var k = 0; k < c.Skins.Length; k++)
                {
                    for (var s = 0; s < c.Weights.Length; s++) Set(k, c.Shapes[k * c.Weights.Length + s], c.Weights[s]);
                    for (var s = 0; s < c.Middle.Length; s++) Set(k, c.MiddleShapes[k * c.Middle.Length + s], c.Middle[s]);
                }

                c.Folded = -1f;

                void Set(int skin, int shape, float weight)
                {
                    if (shape >= 0) c.Skins[skin].SetBlendShapeWeight(shape, weight * 100f);
                }

                int[] Indices(string[] names)
                {
                    var shapes = new int[skins.Count * names.Length];
                    for (var k = 0; k < skins.Count; k++)
                    for (var s = 0; s < names.Length; s++)
                    {
                        var at = skins[k].sharedMesh.GetBlendShapeIndex(names[s]);
                        if (at < 0) Debug.LogError(Hero.Name + ": a malha " + skins[k].name + " veio sem a forma " + names[s] + ".");
                        shapes[k * names.Length + s] = at;
                    }

                    return shapes;
                }
            }
        }

        private Transform Next(Transform bone)
        {
            var name = bone.name;
            string child = name.EndsWith("UpLeg") ? name.Substring(0, name.Length - 5) + "Leg"
                : name.EndsWith("ForeArm") ? name.Substring(0, name.Length - 7) + "Hand"
                : name.EndsWith("Arm") ? name.Substring(0, name.Length - 3) + "ForeArm"
                : name.EndsWith("Leg") ? name.Substring(0, name.Length - 3) + "Foot" : null;
            return child != null && _bones.TryGetValue(child, out var t) ? t : null;
        }

        /// <summary>The part of <paramref name="q"/> that turns about <paramref name="axis"/> (swing-twist split).</summary>
        internal static Quaternion TwistAbout(Quaternion q, Vector3 axis)
        {
            var d = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            var t = new Quaternion(axis.x * d, axis.y * d, axis.z * d, q.w);
            var m = Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z + t.w * t.w);
            return m < 1e-9f ? Quaternion.identity : new Quaternion(t.x / m, t.y / m, t.z / m, t.w / m);
        }

        /// <summary>A share of a turn, the short way round.</summary>
        internal static Quaternion Part(Quaternion q, float share)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            return Quaternion.SlerpUnclamped(Quaternion.identity, q, share);
        }

        private void LateUpdate() => Solve();

        /// <summary>Places every follower for the pose the core bones are in now.</summary>
        public void Solve()
        {
            foreach (var g in _twists)
            {
                if (g.Mode == TwistMode.Own)
                {
                    // The bone's turn about its own length is taken back along it: none of it at the root, all at the end.
                    var twist = TwistAbout(Quaternion.Inverse(g.SourceRest) * g.Source.localRotation, g.Axis);
                    var back = Quaternion.Inverse(twist);
                    for (var i = 0; i < g.Levels.Length; i++)
                        g.Levels[i].localRotation = g.LevelRest[i] * Part(back, 1f - g.Share[i]);
                }
                else
                {
                    // The hand's (or foot's) turn about the forearm reaches back along it, a share at each level.
                    var twist = TwistAbout(g.Source.localRotation * Quaternion.Inverse(g.SourceRest), g.Axis);
                    for (var i = 0; i < g.Levels.Length; i++)
                        g.Levels[i].localRotation = Part(twist, g.Share[i]) * g.LevelRest[i];
                }
            }

            foreach (var h in _halves)
            {
                var now = h.Follows.localRotation;
                Quaternion q;
                switch (h.Mode)
                {
                    case HalfMode.Half:
                        q = Quaternion.Slerp(h.Rest, now, 0.5f);
                        break;
                    case HalfMode.Swing:
                    {
                        var turn = Quaternion.Inverse(h.Rest) * now;
                        q = h.Rest * Part(turn * Quaternion.Inverse(TwistAbout(turn, h.Axis)), 0.5f);
                        break;
                    }
                    default:
                    {
                        var turn = now * Quaternion.Inverse(h.Rest);
                        var twist = TwistAbout(turn, h.Axis);
                        q = Part(turn * Quaternion.Inverse(twist), 0.5f) * twist * h.Rest;
                        break;
                    }
                }

                h.Bone.localRotation = q;
                h.Bone.localPosition = h.Follows.localPosition;
            }

            Correct();
            _muscles?.Solve();
        }

        private BodyMuscles _muscles;

        /// <summary>The flesh that swells and stretches with the pose; null for a body made without it (Kaya).</summary>
        internal BodyMuscles Muscles => _muscles;

        // ---------------------------------------------------------------- wardrobe

        private sealed class Worn
        {
            public KayaBody.Piece Data;
            public SkinnedMeshRenderer Skin;
            /// <summary>The same piece with fewer triangles, nearest first, for a body seen from afar; empty on the heroes and on their clothes.</summary>
            public SkinnedMeshRenderer[] Far = new SkinnedMeshRenderer[0];
            public bool On = true;
            public string[] Garments;
        }

        private readonly Dictionary<string, Worn> _pieces = new Dictionary<string, Worn>();
        private string[] _zones = new string[0];
        private SkinnedMeshRenderer _body;
        /// <summary>The body's skin at each level of distance: one for the heroes.</summary>
        private readonly List<Hide> _hides = new List<Hide>();
        private Vector2 _sunk = new Vector2(-1f, -1f);
        private string _covered;
        private Transform _lift;

        /// <summary>Thickness of the sole worn now: the body stands that much above the ground.</summary>
        public float Sole { get; private set; }

        /// <summary>Degrees the feet are pitched onto the toes by the heels worn now; 0 in flat soles.</summary>
        public float Heel { get; private set; }

        /// <summary>The pieces by id, in the order of the hero's rig.json ("corpo", "cabelo", "rosto" and "olhos" are no clothes), then the armour hung on it.</summary>
        public IEnumerable<string> Pieces => _pieces.Keys;

        /// <summary>The piece drawn on the feet now; null with bare feet.</summary>
        public string OnFeet
        {
            get
            {
                foreach (var pair in _pieces)
                    if (pair.Value.Data.lugar == "pes" && pair.Value.Skin != null && pair.Value.Skin.enabled) return pair.Key;
                return null;
            }
        }

        public bool IsWorn(string id) => _pieces.TryGetValue(id, out var p) && p.On;

        public SkinnedMeshRenderer Renderer(string id) => _pieces.TryGetValue(id, out var p) ? p.Skin : null;

        /// <summary>How many of the body's triangles are hidden under clothes now.</summary>
        public int HiddenTriangles { get; private set; }

        /// <summary>Metres the garment stands out over the forearm, how much further out the strap lies on the back, and who makes room for it.</summary>
        internal float SleeveBulk { get; private set; }
        internal float BackBulk { get; private set; }
        /// <summary>Metres the coat stands out over the shirt; 0 without one.</summary>
        internal float CoatBulk { get; private set; }
        /// <summary>The share of a horse tail that the hat worn now holds still, from the band; 0 without one.</summary>
        internal float TailHeld { get; private set; }
        internal System.Action Fitted;

        private readonly ArmorPiece[] _items = new ArmorPiece[5];
        private bool _matched;

        /// <summary>Shows on the body what is equipped. Cheap to call every frame: it acts only when an item changed.</summary>
        public void Match(ArmorPiece head, ArmorPiece body, ArmorPiece legs, ArmorPiece hands = null, ArmorPiece feet = null)
        {
            if (_matched && _items[0] == head && _items[1] == body && _items[2] == legs && _items[3] == hands && _items[4] == feet) return;
            _matched = true;
            _items[0] = head;
            _items[1] = body;
            _items[2] = legs;
            _items[3] = hands;
            _items[4] = feet;
            // A jumpsuit is worn on the chest, and hangs from the bones where its model was made for.
            // On a hero it was not made for, it shows as the basic shirt and trousers, like any set without a model.
            if (body != null && body.IsJumpsuit)
            {
                if (KayaBody.Outfit(Hero, body.Set.Id) == null) legs = body;
                else if (body.Slot == ArmorSlot.Legs) (body, legs) = (null, body);
            }
            var shown = new[] { head, body, legs, hands, feet };
            var changed = false;
            for (var i = 0; i < _items.Length; i++)
            {
                var garment = KayaBody.Garment(Hero, (ArmorSlot)i, shown[i]);
                if (garment != null && shown[i] != null && !_pieces.ContainsKey(garment)) Hang(shown[i].Set.Id);
                // What is on him, not what was last matched: Wear changes it too.
                var place = KayaBody.PlaceOf((ArmorSlot)i);
                foreach (var piece in _pieces.Values)
                {
                    if (piece.Data.lugar != place || IsVersion(piece)) continue;
                    var on = piece.Data.id == garment;
                    if (piece.On == on) continue;
                    piece.On = on;
                    changed = true;
                }
            }

            if (changed) Refresh();
        }

        /// <summary>Hangs the meshes of a set of armour on his bones, none of them worn yet.</summary>
        internal bool Hang(string set)
        {
            // A base wears what was made for it and, besides, what was made for the hero of its shape.
            var owner = Hero;
            var outfit = KayaBody.Outfit(owner, set);
            if (outfit == null && Hero.Wardrobe != null) outfit = KayaBody.Outfit(owner = Hero.Wardrobe, set);
            if (outfit == null || _body == null)
            {
                Debug.LogError(Hero.Name + ": falta " + Hero.Id + "_" + set + ".json; a armadura não aparece no corpo.");
                return false;
            }

            return Hang(owner, outfit.pecas);
        }

        /// <summary>The basic clothes come inside the hero's own file: a base borrows them from there.</summary>
        internal bool HangBasic(string id)
        {
            var piece = Hero.Wardrobe == null ? null : System.Array.Find(KayaBody.Data(Hero.Wardrobe)?.pecas ?? new KayaBody.Piece[0], p => p.id == id && !IsBody(p) && p.lugar != KayaBody.Hair);
            if (piece != null && _body != null) return Hang(Hero.Wardrobe, new[] { piece });
            Debug.LogError(Hero.Name + ": a roupa básica " + id + " não existe no guarda-roupa que ele usa.");
            return false;
        }

        private bool Hang(HeroModel owner, KayaBody.Piece[] pieces)
        {
            var whole = true;
            foreach (var piece in pieces)
            {
                if (_pieces.ContainsKey(piece.id)) continue;
                var model = piece.Source != null ? KayaBody.OutfitModel(owner, piece.Source) : ModelLibrary.Load("Skinned/" + owner.Id);
                if (model == null)
                {
                    Debug.LogError(Hero.Name + ": falta " + owner.Id + "_" + piece.Source + ".fbx; " + piece.id + " não aparece no corpo.");
                    whole = false;
                    continue;
                }

                SkinnedMeshRenderer source = null;
                foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.name == piece.malha) source = s;
                if (source == null)
                {
                    Debug.LogError(Hero.Name + ": o " + owner.Id + "_" + piece.Source + ".fbx veio sem a malha " + piece.malha + ".");
                    whole = false;
                    continue;
                }

                var bones = source.bones;
                for (var i = 0; i < bones.Length; i++)
                    if (!_bones.TryGetValue(bones[i].name, out var own) && (own = Graft(bones[i]) ?? Lent(owner, bones[i])) == null) Debug.LogError(Hero.Name + ": " + piece.malha + " pede o osso " + (bones[i] != null ? bones[i].name : "nulo") + ", que o esqueleto não tem.");
                    else bones[i] = own;
                var go = new GameObject(piece.malha) { layer = _body.gameObject.layer };
                go.transform.SetParent(_body.transform.parent, false);
                go.transform.localPosition = _body.transform.localPosition;
                go.transform.localRotation = _body.transform.localRotation;
                go.transform.localScale = _body.transform.localScale;
                var skin = go.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = source.sharedMesh;
                skin.bones = bones;
                skin.rootBone = source.rootBone != null && _bones.TryGetValue(source.rootBone.name, out var root) ? root : _body.rootBone;
                skin.localBounds = source.localBounds;
                skin.enabled = false;
                KayaBody.Paint(owner, skin, piece);
                _pieces[piece.id] = new Worn { Data = piece, Skin = skin, On = false };
                var column = System.Array.Find(bones, b => b != null && PetalSkirt.PrefixOf(b.name) != null);
                var hangs = !string.IsNullOrEmpty(piece.saia) ? piece.saia : column != null ? PetalSkirt.PrefixOf(column.name) : null;
                if (hangs == null || _skirts.ContainsKey(hangs)) continue;
                // Some files list every bone in every mesh: the skirt goes with the piece that has the cloth, not with the first of the set.
                if (string.IsNullOrEmpty(piece.saia) && !Carries(skin, hangs)) continue;
                // A column no point leans on (a coat is open in front) is not among the mesh's bones, and the skirt wants them all.
                foreach (var other in model.GetComponentsInChildren<Transform>(true))
                    if (PetalSkirt.PrefixOf(other.name) == hangs) Graft(other);
                var skirt = PetalSkirt.Fit(this, skin, hangs);
                if (skirt != null) _skirts[hangs] = skirt;
            }

            FindShapes();
            return whole;
        }

        /// <summary>Does this mesh hang from the columns of this kind of skirt, or does it only list them?</summary>
        private static bool Carries(SkinnedMeshRenderer skin, string hangs)
        {
            var mesh = skin.sharedMesh;
            if (!mesh.isReadable) return true;
            var mine = System.Array.ConvertAll(skin.bones, b => b != null && PetalSkirt.PrefixOf(b.name) == hangs);
            var many = 0;
            foreach (var w in mesh.boneWeights)
                if (mine[w.boneIndex0] && w.weight0 > 0.3f && ++many >= 40) return true;
            return false;
        }

        // ---------------------------------------------------------------- hair

        /// <summary>How the names of the bones of every hairstyle but the first begin: both have a fringe, and each hangs from its own place.</summary>
        private const string OtherHair = "Solto";

        private readonly List<(Transform bone, Vector3 at, Quaternion turn, Vector3 size)> _bind = new List<(Transform, Vector3, Quaternion, Vector3)>();
        private KayaBody.RigData _data;
        private Dictionary<string, HairChains> _styles;

        /// <summary>The long hair in motion that is worn now; null on a hero whose hair is short. The others stand still, unseen.</summary>
        internal HairChains Hair { get; set; }

        /// <summary>The head of hair that is drawn, pressed under a hat or not.</summary>
        internal SkinnedMeshRenderer HairShown
        {
            get
            {
                foreach (var piece in _pieces.Values)
                    if (piece.Data.lugar == KayaBody.Hair && piece.Skin.enabled) return piece.Skin;
                return null;
            }
        }

        /// <summary>Which hairstyle is worn, by the id of <see cref="Hairstyles"/>; null while nobody chose: the one the body came with.</summary>
        internal string HairStyle { get; private set; }

        /// <summary>
        /// Shows a hairstyle on the head. Cheap to call every frame, like <see cref="Match"/>. One with a file of its own is hung on
        /// the skeleton the first time it is worn, and stays there: going back and forth costs nothing.
        /// </summary>
        internal void WearHair(Hairstyle style)
        {
            if (style == null || HairStyle == style.Id || style.Hero.Id != Hero.Id) return;
            _styles ??= new Dictionary<string, HairChains> { [KayaBody.Hair] = Hair };
            var id = style.File == null ? KayaBody.Hair : KayaBody.Hair + "_" + style.File;
            HairStyle = style.Id;
            if (!_styles.ContainsKey(id)) _styles[id] = HangHair(style.File, id);
            var next = _styles[id];
            // A file that is missing was told in the log: the head keeps the hair it has.
            if (next == null || next == Hair) return;
            if (Hair != null)
            {
                (next.Calm, next.Blow) = (Hair.Calm, Hair.Blow);
                Hair.enabled = false;
            }

            Hair = next;
            Hair.enabled = true;
            Hair.Restart();
            Wear(id, true);
        }

        /// <summary>
        /// Hangs a head of hair and its versions on the skeleton, in the middle of whatever the hero is doing: for that the bones go
        /// back to the pose they were modelled in, with the visual at the origin, and then return to where they were.
        /// </summary>
        private HairChains HangHair(string file, string id)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var data = KayaBody.HairOf(Hero, file);
            if (data?.cadeias == null || data.cadeias.Length == 0 || !Hang(file)) return null;
            foreach (var bone in KayaBody.OutfitModel(Hero, file).GetComponentsInChildren<Transform>(true))
                if (bone.name.StartsWith(OtherHair, System.StringComparison.Ordinal)) Graft(bone);

            var held = (transform.position, transform.rotation, lift: _lift.localPosition);
            var pose = new (Vector3 at, Quaternion turn, Vector3 size)[_bind.Count];
            for (var i = 0; i < pose.Length; i++) pose[i] = (_bind[i].bone.localPosition, _bind[i].bone.localRotation, _bind[i].bone.localScale);
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // The file has the bare soles on the ground.
            _lift.localPosition = Vector3.zero;
            foreach (var (bone, at, turn, size) in _bind)
            {
                bone.SetLocalPositionAndRotation(at, turn);
                bone.localScale = size;
            }

            var hair = HairChains.Fit(gameObject, this, data.cadeias, data.colisores, HairCloth.Sew(Renderer(HairCloth.Shirt), _data.panos), id);
            for (var i = 0; i < pose.Length; i++)
            {
                _bind[i].bone.SetLocalPositionAndRotation(pose[i].at, pose[i].turn);
                _bind[i].bone.localScale = pose[i].size;
            }

            _lift.localPosition = held.lift;
            transform.SetPositionAndRotation(held.position, held.rotation);
            if (hair != null) hair.Weighs();
            Debug.Log($"{Hero.Name}: cabelo \"{file}\" pendurado em {watch.ElapsedMilliseconds} ms");
            return hair;
        }

        /// <summary>The clothes of a hero list the bones of the hero's hair, with no weight on them (HumanBaseTests looks). A body that borrows them has other hair: they fall to the bone under it.</summary>
        private Transform Lent(HeroModel owner, Transform source)
        {
            if (owner == Hero || source == null || !source.name.StartsWith(HeroHair, System.StringComparison.Ordinal)) return null;
            for (var up = source.parent; up != null; up = up.parent)
                if (_bones.TryGetValue(up.name, out var own)) return own;
            return null;
        }

        private const string HeroHair = "Cabelo";

        /// <summary>A bone only this garment has (the columns of a skirt), hung on the skeleton as it hangs in the garment's file.</summary>
        private Transform Graft(Transform source)
        {
            if (source == null) return null;
            if (_bones.TryGetValue(source.name, out var own)) return own;
            if (PetalSkirt.PrefixOf(source.name) == null && !source.name.StartsWith(OtherHair, System.StringComparison.Ordinal)) return null;
            var parent = Graft(source.parent);
            if (parent == null) return null;
            var bone = new GameObject(source.name) { layer = _body.gameObject.layer }.transform;
            bone.SetParent(parent, false);
            bone.localPosition = source.localPosition;
            bone.localRotation = source.localRotation;
            bone.localScale = source.localScale;
            return _bones[source.name] = bone;
        }

        private readonly Dictionary<string, PetalSkirt> _skirts = new Dictionary<string, PetalSkirt>();

        /// <summary>The skirt in motion that is worn now, or the last one hung; null before any with columns of its own.</summary>
        internal PetalSkirt Skirt
        {
            get
            {
                PetalSkirt last = null;
                foreach (var skirt in _skirts.Values)
                {
                    if (skirt.Worn) return skirt;
                    last = skirt;
                }

                return last;
            }
        }

        /// <summary>The open coat in motion while it is worn, or null.</summary>
        internal PetalSkirt OpenCoat
        {
            get
            {
                foreach (var skirt in _skirts.Values)
                    if (skirt.IsCoat && skirt.Worn) return skirt;
                return null;
            }
        }

        /// <summary>What is drawn on the legs now; the bare body without trousers.</summary>
        internal SkinnedMeshRenderer LegsShown
        {
            get
            {
                foreach (var piece in _pieces.Values)
                    if (piece.Data.lugar == KayaBody.PlaceOf(ArmorSlot.Legs) && piece.Skin.enabled) return piece.Skin;
                return _body;
            }
        }

        internal void Dress(Transform model, KayaBody.RigData data)
        {
            _lift = model;
            _zones = data.zonas ?? new string[0];
            foreach (var piece in data.pecas)
            {
                SkinnedMeshRenderer skin = null;
                foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.name == piece.malha) skin = s;
                if (skin == null) continue;
                var far = new List<SkinnedMeshRenderer>();
                foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.name.StartsWith(piece.malha + Level, System.StringComparison.Ordinal)) far.Add(s);
                far.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                _pieces[piece.id] = new Worn { Data = piece, Skin = skin, Far = far.ToArray(), On = !piece.guardada || IsBody(piece) };
                if (piece.lugar == "corpo") _body = skin;
            }

            if (_body != null)
                foreach (var piece in _pieces.Values)
                    if (piece.Skin == _body)
                    {
                        Cut(_body);
                        foreach (var skin in piece.Far) Cut(skin);
                    }

            FindShapes();
            Refresh();

            void Cut(SkinnedMeshRenderer skin)
            {
                if (skin.sharedMesh == null || !skin.sharedMesh.isReadable) return;
                var hide = new Hide(skin, data.recuo_max);
                if (!hide.Sinks) Debug.LogError(Hero.Name + ": o corpo veio sem o recuo da pele (terceiro UV); ela pode atravessar a roupa.");
                _hides.Add(hide);
            }
        }

        /// <summary>What the name of a mesh ends with at each level of distance: "_lod1" is the first after the whole one.</summary>
        internal const string Level = "_lod";

        /// <summary>The skin of the body, of which only what the clothes leave bare is drawn.</summary>
        private sealed class Hide
        {
            private readonly Mesh _mesh;
            private readonly int[][] _triangles;
            private readonly byte[][] _zones;
            private readonly Vector2[] _uv, _sink;
            private readonly Vector3[] _skin, _out;
            private readonly float _scale;
            private readonly List<int> _kept = new List<int>();
            private Vector3[] _drawn;

            internal bool Sinks => _sink != null;

            internal Hide(SkinnedMeshRenderer skin, float most)
            {
                // Its own copy: the triangles drawn change with what he wears.
                var source = skin.sharedMesh;
                _mesh = Instantiate(source);
                _mesh.name = source.name + " (vestido)";
                skin.sharedMesh = _mesh;
                var zone = source.uv2;
                _uv = source.uv;
                var sink = new List<Vector2>();
                source.GetUVs(2, sink);
                if (sink.Count == source.vertexCount && most > 0f)
                {
                    _sink = sink.ToArray();
                    _skin = source.vertices;
                    _out = source.normals;
                    var size = source.bounds.size;
                    // The importer may keep the file's centimetres in the mesh and a scale on the bones.
                    _scale = most * (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 20f ? 100f : 1f);
                }

                _triangles = new int[source.subMeshCount][];
                _zones = new byte[source.subMeshCount][];
                for (var s = 0; s < source.subMeshCount; s++)
                {
                    var tris = source.GetTriangles(s);
                    _triangles[s] = tris;
                    // Three zones a triangle: it goes only when all its corners are covered.
                    var zones = new byte[tris.Length];
                    for (var i = 0; i < tris.Length; i++)
                        zones[i] = zone != null && zone.Length > tris[i] ? (byte)Mathf.Clamp((int)(zone[tris[i]].x * 256f), 0, 255) : (byte)255;
                    _zones[s] = zones;
                }
            }

            /// <summary>Leaves out what is under these zones and these masks. Returns how many triangles that is.</summary>
            internal int Cover(bool[] hidden, List<KayaBody.Piece> masks)
            {
                var under = new bool[_uv.Length];
                foreach (var piece in masks) UnderMask(piece, under);
                var gone = 0;
                for (var s = 0; s < _triangles.Length; s++)
                {
                    var tris = _triangles[s];
                    var zones = _zones[s];
                    _kept.Clear();
                    for (var i = 0; i + 2 < tris.Length; i += 3)
                    {
                        if ((hidden[zones[i]] || under[tris[i]]) && (hidden[zones[i + 1]] || under[tris[i + 1]]) && (hidden[zones[i + 2]] || under[tris[i + 2]]))
                        {
                            gone++;
                            continue;
                        }

                        _kept.Add(tris[i]);
                        _kept.Add(tris[i + 1]);
                        _kept.Add(tris[i + 2]);
                    }

                    _mesh.SetTriangles(_kept, s, false);
                }

                return gone;
            }

            /// <summary>Marks the vertices of the body that lie in a lit cell of the piece's mask.</summary>
            private void UnderMask(KayaBody.Piece piece, bool[] under)
            {
                if (string.IsNullOrEmpty(piece.mascara)) return;
                var bits = piece.Mask();
                var side = piece.mascara_lado;
                for (var v = 0; v < under.Length; v++)
                {
                    var x = Mathf.Clamp((int)(_uv[v].x * side), 0, side - 1);
                    var y = Mathf.Clamp((int)(_uv[v].y * side), 0, side - 1);
                    var cell = y * side + x;
                    if ((bits[cell >> 3] >> (cell & 7) & 1) != 0) under[v] = true;
                }
            }

            /// <summary>Draws the skin in under the pieces he wears, each vertex by the most any of them asks.</summary>
            internal void Sink(float x, float y)
            {
                if (_sink == null) return;
                if (_drawn == null) _drawn = new Vector3[_skin.Length];
                for (var i = 0; i < _drawn.Length; i++)
                    _drawn[i] = _skin[i] - _out[i] * (Mathf.Max(_sink[i].x * x, _sink[i].y * y) * _scale);
                _mesh.SetVertices(_drawn);
            }

            internal void Drop() => Destroy(_mesh);
        }

        /// <summary>The meshes of a piece at each level of distance, the whole one first. What was made for a hero has only that one.</summary>
        internal IEnumerable<SkinnedMeshRenderer> Levels(string id)
        {
            if (!_pieces.TryGetValue(id, out var piece)) yield break;
            yield return piece.Skin;
            foreach (var skin in piece.Far) yield return skin;
        }

        /// <summary>Other meshes take the place of a piece from now on, on the same bones: a person's own head instead of the bare one.</summary>
        internal void Lend(string id, SkinnedMeshRenderer[] levels)
        {
            if (!_pieces.TryGetValue(id, out var piece) || levels.Length == 0) return;
            piece.Skin = levels[0];
            piece.Far = new SkinnedMeshRenderer[levels.Length - 1];
            System.Array.Copy(levels, 1, piece.Far, 0, piece.Far.Length);
            Refresh();
        }

        /// <summary>Which place a piece takes ("tronco", "cabelo"...), or null.</summary>
        internal string PlaceOf(string id) => _pieces.TryGetValue(id, out var piece) ? piece.Data.lugar : null;

        /// <summary>Degrees a piece pitches the foot: 0 in a flat sole.</summary>
        internal float HeelOf(string id) => _pieces.TryGetValue(id, out var piece) ? piece.Data.salto : 0f;

        /// <summary>The underclothes of a base are pieces of their own, and give way to what is worn over them.</summary>
        internal const string UnderTop = "baixo_cima", UnderBottom = "baixo_baixo";

        private bool IsUnder(Worn piece)
        {
            var top = piece.Data.lugar == UnderTop;
            if (!top && piece.Data.lugar != UnderBottom) return false;
            foreach (var other in _pieces.Values)
            {
                if (!other.On) continue;
                if (other.Data.fecha == "tudo" || other.Data.inteiro) return true;
                // An open coat closes nothing; Kaya's clothes do not say what they close, and all of them do.
                if (top && other.Data.lugar == KayaBody.PlaceOf(ArmorSlot.Body) && (other.Data.fecha == "cima" || other.Data.casaco == 0f)) return true;
                if (!top && other.Data.lugar == KayaBody.PlaceOf(ArmorSlot.Legs)) return true;
            }

            return false;
        }

        /// <summary>Puts a piece on, in the place of what is there, or takes it off. The body, the face and the eyes cannot be taken off.</summary>
        public void Wear(string id, bool on)
        {
            if (!_pieces.TryGetValue(id, out var piece) || IsBody(piece.Data) || piece.On == on || IsVersion(piece)) return;
            if (on)
                foreach (var other in _pieces.Values)
                    if (other.Data.lugar == piece.Data.lugar) other.On = false;
            piece.On = on;
            Refresh();
        }

        private static bool IsBody(KayaBody.Piece piece) => piece.lugar == "corpo" || IsFace(piece);

        private static bool IsFace(KayaBody.Piece piece) => piece.lugar == KayaBody.Face || piece.lugar == KayaBody.Eyes;

        private static bool IsVersion(Worn piece) => !string.IsNullOrEmpty(piece.Data.versao_de);

        /// <summary>How many garments a version asks for ("a+b" is two), or none while one of them is not worn.</summary>
        private int Calls(Worn version)
        {
            var with = version.Garments ??= (version.Data.com ?? string.Empty).Split('+');
            foreach (var id in with)
                if (!IsWorn(id)) return 0;
            return with.Length;
        }

        /// <summary>Whether a piece is drawn: it is worn and nothing worn asks for another version of it, or it is that version.</summary>
        private bool IsShown(Worn piece)
        {
            if (IsVersion(piece))
            {
                if (!IsWorn(piece.Data.versao_de) || Calls(piece) == 0) return false;
                // Two worn garments may each have a version of it (the strap over a jumpsuit and over its coat): the last one is
                // the outer, unless one was made for both together (the hair under a hat and inside a collar).
                Worn outer = null;
                var most = 1;
                foreach (var other in _pieces.Values)
                {
                    if (!IsVersion(other) || other.Data.versao_de != piece.Data.versao_de) continue;
                    var calls = Calls(other);
                    if (calls < most) continue;
                    most = calls;
                    outer = other;
                }

                return outer == piece;
            }

            if (!piece.On || UnderSuit(piece) || IsUnder(piece)) return false;
            foreach (var other in _pieces.Values)
                if (IsVersion(other) && other.Data.versao_de == piece.Data.id && Calls(other) > 0) return false;
            return true;
        }

        /// <summary>A jumpsuit has a chest of its own: only the coat made to go over it is drawn there with it.</summary>
        private bool UnderSuit(Worn piece)
        {
            if (piece.Data.lugar != KayaBody.PlaceOf(ArmorSlot.Body)) return false;
            foreach (var other in _pieces.Values)
                if (other.On && other.Data.inteiro) return other.Data.Source != piece.Data.Source;
            return false;
        }

        /// <summary>Goes up each time what is drawn on the body changes.</summary>
        internal int Dressing { get; private set; }

        /// <summary>The meshes drawn now that give the body its girth: the skin and the clothes, not the face nor the hair.</summary>
        internal IEnumerable<SkinnedMeshRenderer> Drawn
        {
            get
            {
                foreach (var piece in _pieces.Values)
                    if (piece.Skin != null && piece.Skin.enabled && piece.Data.lugar is "corpo" or "tronco" or "pernas" or "maos" or "pes") yield return piece.Skin;
            }
        }

        private void Refresh()
        {
            Dressing++;
            var hidden = new bool[256];
            var cover = string.Empty;
            float sole = 0f, heel = 0f;
            bool chest = false, hips = false;
            float shirt = 0f, trousers = 0f, sleeve = 0f, back = 0f, coat = 0f, held = 0f;
            foreach (var piece in _pieces.Values)
            {
                var shown = IsShown(piece);
                piece.Skin.enabled = shown;
                foreach (var skin in piece.Far) skin.enabled = shown;
                if (shown) held = Mathf.Max(held, piece.Data.prende);
                // The zones, the mask and the measures of how far skin draws in speak of clothes over the body's skin.
                if (!shown || IsFace(piece.Data)) continue;
                chest |= piece.Data.fecha == "cima" || piece.Data.fecha == "tudo";
                hips |= piece.Data.fecha == "baixo" || piece.Data.fecha == "tudo";
                sleeve = Mathf.Max(sleeve, piece.Data.braco);
                if (piece.Data.costas != 0f) back = piece.Data.costas;
                coat = Mathf.Max(coat, piece.Data.casaco);
                sole = Mathf.Max(sole, piece.Data.sola);
                heel = Mathf.Max(heel, piece.Data.salto);
                if (piece.Data.recuo == 1) shirt = 1f;
                if (piece.Data.recuo == 2) trousers = 1f;
                if (piece.Data.cobre == null || piece.Data.cobre.Length == 0 && string.IsNullOrEmpty(piece.Data.mascara)) continue;
                cover += piece.Data.id + " ";
                foreach (var name in piece.Data.cobre)
                {
                    var index = System.Array.IndexOf(_zones, name);
                    if (index >= 0 && index < 255) hidden[index] = true;
                }
            }

            // Sandals, a hat or a strap change nothing under them: the body is only written again when its cover changed.
            if (_sunk.x != shirt || _sunk.y != trousers)
            {
                _sunk = new Vector2(shirt, trousers);
                foreach (var hide in _hides) hide.Sink(shirt, trousers);
            }

            if (_hides.Count > 0 && cover != _covered)
            {
                _covered = cover;
                var masks = new List<KayaBody.Piece>();
                foreach (var piece in _pieces.Values)
                    if (piece.Skin.enabled && !IsFace(piece.Data)) masks.Add(piece.Data);
                HiddenTriangles = 0;
                foreach (var hide in _hides) HiddenTriangles += hide.Cover(hidden, masks);
            }

            // The underclothes of a base are not painted on its skin.
            if (Hero.Wardrobe == null) Bare(!chest && !hips ? null : Hero.Id + (chest && hips ? "_corpo_lisa_cor" : chest ? "_corpo_semcima_cor" : "_corpo_sembaixo_cor"));
            Sole = sole;
            Heel = heel;
            BackBulk = back;
            CoatBulk = coat;
            TailHeld = held;
            if (sleeve != SleeveBulk)
            {
                SleeveBulk = sleeve;
                Fitted?.Invoke();
            }

            if (_lift != null)
            {
                var p = _lift.localPosition;
                _lift.localPosition = new Vector3(p.x, sole, p.z);
            }
        }

        private string _bare;

        /// <summary>Paints the body without the underclothes that the clothes cover, or with all of them again (null).</summary>
        private void Bare(string texture)
        {
            if (_body == null || texture == _bare) return;
            var materials = _body.sharedMaterials;
            var worn = KayaBody.SkinOf(Hero, _bare ?? Hero.Id + "_corpo_cor");
            var wanted = KayaBody.SkinOf(Hero, texture ?? Hero.Id + "_corpo_cor");
            for (var i = 0; i < materials.Length; i++)
                if (materials[i] == worn) materials[i] = wanted;
            _body.sharedMaterials = materials;
            _bare = texture;
        }

        private void OnDestroy()
        {
            foreach (var hide in _hides) hide.Drop();
        }
    }
}
