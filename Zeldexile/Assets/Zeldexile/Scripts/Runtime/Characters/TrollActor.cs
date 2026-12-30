using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Troll da Lapa: the model and rig of Tools/Troll (the body and, apart from it, the club, tusks,
    /// teeth and tongue, each with its own painted texture), its fourteen hand-keyed clips mixed in one Playables graph,
    /// the head that follows its target, the club that raises earth where it lands, the voice and the material states
    /// (hurt, frozen, burning, dust). It reads <see cref="EnemyBrain"/> and tells it only what a body knows: where its
    /// head is, where it fell, when what it leaves is on the ground.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class TrollActor : MonoBehaviour
    {
        public enum Motion { Idle, Fidget, Walk, Run, Notice, Wake, Smash, Sweep, Hurt, Stun, Sleep, Death, Stoke, Taunt }

        private static readonly string[] Files =
            { "parado", "cocar", "andar", "correr", "notar", "despertar", "ataque_1", "ataque_2", "ferido", "atordoado", "dormir", "morrer", "aticar", "provocar" };

        /// <summary>Speed and ground covered by one cycle of the gaits (walk: 1.8 s at 1.0 m/s; trot: 1.0 s at 2.8 m/s); see Tools/Troll.</summary>
        private const float WalkSpeed = 1.0f, RunSpeed = 2.8f, WalkCycle = 1.0f * 1.8f, RunCycle = 2.8f * 1.0f;
        /// <summary>
        /// Turning on the spot it lifts its feet: from this many degrees a second the walk comes in, up to this much of
        /// it, a whole cycle (two steps) for every half turn. A jump of the body in one frame is no turn at all.
        /// </summary>
        private const float ShuffleFrom = 25f, ShuffleFull = 80f, ShuffleMost = 0.6f, ShuffleTurn = 95f, NoTurn = 400f;
        /// <summary>How long the body lies on the ground (the fall itself takes 3.2 s of it), and how long it takes to become dust.</summary>
        public const float RestSeconds = 4.4f, DustSeconds = 1.5f;
        /// <summary>
        /// Seconds into either blow when the club arrives (the brain's wind-up), into the roar when the mouth opens,
        /// and into the fall when the body meets the ground.
        /// </summary>
        public const float Contact = 1.05f, RoarAt = 0.55f, FallAt = 2.2f;
        /// <summary>The sleeping loop breathes in from its start and out from here (seconds).</summary>
        private const float BreathOut = 2.6f;
        /// <summary>The air of the sweep is heard a little before the club passes in front.</summary>
        private const float SwingLead = 0.30f;
        /// <summary>Stirring the fire: when the point of the club goes into the embers, and when it blows on it (seconds into the clip).</summary>
        internal static readonly float[] Pokes = { 1.15f, 1.70f, 2.25f };
        private const float PuffsAt = 3.55f;
        /// <summary>Defying the hero while it waits for its turn: when the club beats the floor, and when it growls with bare teeth (seconds into the clip).</summary>
        internal static readonly float[] Knocks = { 0.46f, 0.88f };
        private const float SnarlsAt = 1.15f;
        /// <summary>It defies whoever is between these two distances of it (m): nearer there is no time for that.</summary>
        private const float DefiesFrom = 2.0f, DefiesTo = 8f;
        /// <summary>
        /// How far the neck and the head of the second one hang, in its sleep, from the pose the two share: over the arm
        /// of the club instead of over the knee (seen by the body, as it faces). And how long they take to sink there.
        /// </summary>
        private static readonly Quaternion LollNeck = new Quaternion(0.0100f, -0.0687f, 0.0748f, 0.9948f).normalized,
            LollHead = new Quaternion(0.0370f, -0.1643f, 0.1881f, 0.9676f).normalized;
        private const float LollSeconds = 2.2f, LollLeaves = 0.35f;
        /// <summary>
        /// How far to either side of straight ahead each blow reaches (degrees): the club comes down on a strip of ground
        /// in front of it, and goes across almost the whole of its front.
        /// </summary>
        public const float SmashArc = 25f, SweepArc = 85f;
        /// <summary>Sitting down for the night is the getting up played backwards, this much slower (2 s become 2.5 s).</summary>
        private const float SitRate = 0.8f;
        /// <summary>
        /// One born, or brought back, at night is found already seated: nobody saw it sit down. That holds for its first
        /// steps (the brain may only know the hour on its second one) and for this long (seconds).
        /// </summary>
        private const float BornSeated = 0.5f;
        private const int BornSeatedBeats = 3;
        /// <summary>Getting up, the body is still on the ground until here (seconds into the clip).</summary>
        private const float SeatedUntil = 0.7f;
        /// <summary>
        /// Killed where it sat, it does not stand up to fall: the fall is taken from where the body, already down, goes
        /// over backwards (seconds into the clip).
        /// </summary>
        private const float SeatedFall = 1.75f;
        /// <summary>Killed in its sleep, the hand opens and the handle of the club drops the last of the way to the floor in this long (s).</summary>
        private const float ClubDrop = 0.16f;
        /// <summary>Light of the eyes and crystals: what the material asks under the sky, and what it must show under the rock.</summary>
        private const float GlowOutside = 0.6f, GlowInside = 0.95f;
        /// <summary>
        /// What tints the shade of the hide. Under the sky and by the fire it is the violet every creature has, the cool
        /// answer to a warm light. Under the cold light of the crystals and of the mouths that violet piles blue on a
        /// blue-grey hide and the common troll passes for the blue one: there the shade turns to the tint that leaves the
        /// hide grey, so it takes the color of the light and nothing more.
        /// </summary>
        private static readonly Color OpenShade = new Color(0.66f, 0.60f, 0.72f, 1f), ColdShade = new Color(0.78f, 0.64f, 0.57f, 1f);
        /// <summary>How much redder than blue the light of the cave has to be for the violet shade to stay whole.</summary>
        private const float WarmEnough = 0.35f;
        /// <summary>
        /// The hide of each tier: what replaces the painted blue-grey, and how much of it. The charred one is dark slate,
        /// not soot: dark enough to be told from the common hide beside it, light enough for the light to model the body
        /// and for the drawing of the face to show.
        /// </summary>
        private static readonly Color BlueHide = new Color(0.16f, 0.40f, 0.80f, 0.85f), CharredHide = new Color(0.37f, 0.365f, 0.42f, 0.92f),
            SilverHide = new Color(0.80f, 0.84f, 0.90f, 0.88f);
        /// <summary>
        /// The light of the crystals is blue-green and the common hide is blue-grey: one multiplies the other and the
        /// common troll passes for the blue one, next to rock and a hero that barely change. Under that light the hide
        /// takes this much of this dusty mauve, which the same light brings back to slate grey. The charred and the
        /// silver ones give up some blue and gain some red for the same reason; the blue one stays as blue as it is.
        /// </summary>
        private static readonly Color ColdHide = new Color(0.86f, 0.62f, 0.68f, 0.70f);
        private const float ColdRed = 1.35f, ColdBlue = 0.85f;
        /// <summary>How many times bluer than red the light of the place has to be for none, and for all, of that.</summary>
        private const float ColdFrom = 1.15f, ColdFull = 1.70f;
        /// <summary>The charred hide has a paler shade and a stronger edge of light than the others, or its dark side would be one black shape.</summary>
        private const float CharredShade = 0.30f, CharredRim = 0.40f, HideRim = 0.20f;
        /// <summary>
        /// Lying dead, its upper side faces away from a fire that burns a hand above the floor, and all of it would fall
        /// in shade: the line between light and shade moves over, as it goes down, until the light reaches round it.
        /// </summary>
        private const float BandStanding = -0.06f, BandLying = -0.46f;
        /// <summary>
        /// That is for the fire of the den and nothing else: away from it the same wide band would hand the whole body
        /// to the cold light of the crystals and to the night. All of it within the first distance, none past the second (m).
        /// </summary>
        private const float FireNear = 4.5f, FireFar = 7.5f;
        /// <summary>
        /// The line drawn round the body is its inside, seen through the holes of what is already dust: there it turns
        /// from ink to ember while the body burns away, instead of showing black.
        /// </summary>
        private static readonly Color Ink = new Color(0.075f, 0.045f, 0.05f, 1f), EmberInk = new Color(0.72f, 0.23f, 0.09f, 1f);
        /// <summary>Turning to dust it raises this many puffs of ash, from one end of the body to the other.</summary>
        private const int AshPuffs = 10;
        /// <summary>What it leaves is on the ground when this much of the body is dust.</summary>
        private const float SpoilsAt = 0.55f;
        /// <summary>The life bar and the warnings hang this far above the bone of the head (m), and follow it this eagerly.</summary>
        private const float BarAbove = 0.62f, BarEager = 9f;
        /// <summary>
        /// It falls on its back: this far behind its feet the head comes down, and this is half the width the back needs
        /// (m). With rock there it turns as it sinks, no faster than this (degrees a second), and falls where the floor is free.
        /// </summary>
        private const float FallLength = 2.3f, FallWidth = 0.45f, FallTurn = 110f;
        private static readonly float[] FallTurns = { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 100f, -100f, 130f, -130f, 160f, -160f };
        /// <summary>The most the body leans to lie on the floor it fell on (degrees), and the most it is raised over a stone under it (m).</summary>
        private const float MostLean = 24f, MostRaise = 0.35f;
        /// <summary>The second of a den is the same body in a mirror, this much of the size of the first.</summary>
        private const float SmallerSize = 0.94f;

        private static readonly int HurtId = Shader.PropertyToID("_Hurt"), FrostId = Shader.PropertyToID("_Frost"),
            BurnId = Shader.PropertyToID("_Burn"), DissolveId = Shader.PropertyToID("_Dissolve"), SkinTintId = Shader.PropertyToID("_SkinTint"),
            GlowId = Shader.PropertyToID("_Glow"), SunDirId = Shader.PropertyToID("_ZxSunDir"), ShadeId = Shader.PropertyToID("_ShadowTint"),
            RimId = Shader.PropertyToID("_RimStrength"), BandId = Shader.PropertyToID("_BandOffset"), OutlineId = Shader.PropertyToID("_OutlineColor"),
            FiresId = Shader.PropertyToID("_CaveWarm"), RestId = Shader.PropertyToID("_CaveCold"), GreyId = Shader.PropertyToID("_KeepGrey"),
            HipsId = Shader.PropertyToID("_Hips"), SeatId = Shader.PropertyToID("_Seat");
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];
        private static readonly RaycastHit[] Swept = new RaycastHit[16];
        private static readonly Vector4[] Lie = new Vector4[7];
        private static readonly bool[] Heavy = new bool[7];
        /// <summary>Bodies still on the ground that have not laid what they leave.</summary>
        private static readonly List<TrollActor> Owing = new List<TrollActor>();
        private static bool _quitHooked;

        private EnemyBrain _brain;
        private Transform _model, _visual, _head, _neck, _tip, _club, _rig;
        private Material _skin, _gear;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private Motion? _shot;
        /// <summary>The gesture was asked for by a capture: nothing breaks it off.</summary>
        private bool _staged;
        private float _fade = 0.2f, _speed, _phase, _flash, _frost, _burn, _look, _tilt, _turn, _rate, _glow, _cover, _nextCover, _nextFidget, _nextGrowl, _nextStoke, _nextTaunt, _loll, _deadFor = -1f;
        private Color _shade = OpenShade, _shadeWanted = OpenShade;
        private Vector3 _fires, _firesWanted, _rest, _restWanted;
        private bool _swing, _rising, _roars, _sitting, _sat;
        private float _born, _fallAt = FallAt, _yaw, _spin;
        private int _beats, _ashes;
        private Vector3 _last;
        private TrollVoice _voice;
        private EnemyTier _tier;
        private float _cold, _coldWanted, _byFire, _tempo = 1f, _satAt = -1f, _way = 1f, _lying, _fallYaw, _fallTurn, _lieRaise;
        private readonly float[] _began = new float[Files.Length];
        private Vector3 _barAt, _lieNormal = Vector3.up;
        private Pose _clubHeld, _clubLaid;
        private bool _clubStays;
        private Transform _jaw, _chest, _hips;
        private FootHold _feet;
        private CaveBody _shadow;
        private readonly Transform[] _limbs = new Transform[4];
        private Action<Vector3> _spoils;

        /// <summary>Whoever keeps the den it shares: two trolls there never do the same thing in the same breath.</summary>
        internal Gameplay.TrollWatch Den { get; set; }
        /// <summary>The second of a den: the club in its left hand.</summary>
        public bool LeftHanded { get; private set; }
        /// <summary>It saw someone and has not roared yet: the roar comes once it is on its feet and facing them.</summary>
        internal bool WillRoar => _roars;
        /// <summary>When it last began a motion (Time.time); long ago if it never did.</summary>
        internal float BeganAt(Motion motion) => _began[(int)motion];
        /// <summary>When it began to sit down for the night; negative while it is on its feet.</summary>
        internal float SatAt => _satAt;
        /// <summary>How cold the light on it is, from 0 (the fire, the sky) to 1 (the crystals), and the hide it wears for it.</summary>
        internal float Cold => _cold;
        internal Color Hide => HideNow();
        /// <summary>How far round it turned to fall where the floor was free (degrees), and how much of that was asked.</summary>
        internal float FallTurned => _fallTurn;
        internal float FallAsked => _fallYaw;
        /// <summary>Where the life bar and the warnings hang now.</summary>
        internal Vector3 BarAt => _barAt;
        internal Transform Jaw => _jaw;
        /// <summary>What the fallen body lies on: the chest and the hips (with the head), then the feet and the hands.</summary>
        internal Transform Chest => _chest;
        internal Transform Hips => _hips;
        internal IReadOnlyList<Transform> Limbs => _limbs;
        /// <summary>What carries the body over the feet: it is leaned and raised to lie on the floor it fell on.</summary>
        internal Transform Visual => _visual;
        /// <summary>How far the head is turned after its target now, to the right (degrees).</summary>
        internal float Look => _look;
        /// <summary>How far behind a troll set down like this the floor is free of rock for it to fall on its back (m).</summary>
        internal float RoomBehind(Vector3 feet, Quaternion facing) => FallRoom(feet, facing, 0f);
        /// <summary>What it leaves is still to be laid on the ground.</summary>
        internal bool Owes => _spoils != null;

        /// <summary>The motion that currently carries the most weight.</summary>
        public Motion Current
        {
            get
            {
                var best = 0;
                for (var i = 1; i < _weights.Length; i++) if (_weights[i] > _weights[best]) best = i;
                return (Motion)best;
            }
        }

        public Transform Head => _head;
        /// <summary>The middle of the head of the club.</summary>
        public Transform ClubHead => _tip;
        /// <summary>The club, by the place where the hand holds it.</summary>
        internal Transform Club => _club;
        public bool IsDust => _deadFor >= RestSeconds + DustSeconds;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;

        /// <summary>The clip of a motion, loaded on first use; null while its file is missing from Resources.</summary>
        internal static AnimationClip ClipOf(Motion motion)
        {
            var i = (int)motion;
            if (Clips[i] == null) Clips[i] = Load(Files[i]);
            return Clips[i];
        }

        /// <summary>The name of a motion's clip file (troll_&lt;name&gt;): captures and logs call each clip what its maker calls it.</summary>
        internal static string FileOf(Motion motion) => Files[(int)motion];

        private static float Length(Motion motion) => Clips[(int)motion] != null ? Clips[(int)motion].length : 1f;

        public static TrollActor Build(EnemyBrain brain)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/troll");
            if (prefab == null) return null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var model = Instantiate(prefab, visual, false).transform;
            model.name = "troll";
            var actor = brain.gameObject.AddComponent<TrollActor>();
            actor.Setup(brain, visual, model);
            return actor;
        }

        private void Setup(EnemyBrain brain, Transform visual, Transform model)
        {
            _brain = brain;
            _visual = visual;
            _model = model;
            // The creature look, lit as things are under the rock (Troll.shader), once for the body and once for the pieces. In the body's mask the hide
            // is the "skin" that takes the tier color; eyes and shoulder crystals glow, and so do the crystals of the club.
            var shader = Shader.Find("Zeldexile/Troll");
            _skin = new Material(shader) { name = "Troll", mainTexture = Resources.Load<Texture2D>("Models/Skinned/troll_cor") };
            _gear = new Material(shader) { name = "Porrete e presas do troll", mainTexture = Resources.Load<Texture2D>("Models/Skinned/troll_pecas") };
            if (_skin.mainTexture == null || _gear.mainTexture == null) Debug.LogError("Troll: textura ausente (troll_cor ou troll_pecas).");
            // Painted in cut shapes, like the goblin: the light must end in an edge as sharp as theirs.
            _skin.SetFloat("_BandSoftness", 0.035f);
            _skin.SetFloat("_Straw", 1f);
            _gear.SetFloat("_BandSoftness", 0.035f);

            // The bind pose stands with the club at its side: with the club over its head, sitting asleep or lying dead
            // the body, and above all the club, leave that box. Every mesh gets the room the largest of them needs.
            var meshes = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var reach = 0f;
            foreach (var r in meshes) reach = Mathf.Max(reach, r.localBounds.size.magnitude);
            Renderer near = null, far = null, nearGear = null, farGear = null;
            foreach (var r in meshes)
            {
                var gear = r.name.Contains("pecas");
                r.sharedMaterial = gear ? _gear : _skin;
                var box = r.localBounds;
                box.Expand(reach);
                r.localBounds = box;
                if (r.name.EndsWith("_lod"))
                {
                    if (gear) farGear = r; else far = r;
                }
                else if (gear) nearGear = r;
                else near = r;
            }

            if (near != null && far != null && nearGear != null && farGear != null)
            {
                var lod = model.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.12f, new[] { near, nearGear }), new LOD(0.005f, new[] { far, farGear }) });
                lod.RecalculateBounds();
            }
            else Debug.LogError("Troll: malha ausente no modelo (troll, troll_lod, troll_pecas, troll_pecas_lod).");

            Transform[] thighs = new Transform[2], shins = new Transform[2], balls = new Transform[2];
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "coxa_E": thighs[0] = t; break;
                    case "coxa_D": thighs[1] = t; break;
                    case "canela_E": shins[0] = t; break;
                    case "canela_D": shins[1] = t; break;
                    case "dedosp_E": balls[0] = t; break;
                    case "dedosp_D": balls[1] = t; break;
                    case "cabeca": _head = t; break;
                    case "pescoco": _neck = t; break;
                    case "ponta": _tip = t; break;
                    case "arma": _club = t; break;
                    case "mandibula": _jaw = t; break;
                    case "torax": _chest = t; break;
                    case "quadril": _hips = t; break;
                    case "pe_E": _limbs[0] = t; break;
                    case "pe_D": _limbs[1] = t; break;
                    case "mao_E": _limbs[2] = t; break;
                    case "mao_D": _limbs[3] = t; break;
                }
            }

            // Read here, before any clip is on the bones: it was modelled standing on both feet.
            if (_hips != null && thighs[0] != null && thighs[1] != null && shins[0] != null && shins[1] != null && _limbs[0] != null && _limbs[1] != null && balls[0] != null && balls[1] != null)
                _feet = new FootHold(transform, visual, _hips, thighs, shins, new[] { _limbs[0], _limbs[1] }, balls, Ground);
            else Debug.LogError("Troll: faltam ossos das pernas no modelo.");
            _shadow = Shadowed(model);
            // In the clip files the armature is the root, so their paths start at "raiz": the animator sits on it.
            var rig = model.Find("troll_rig");
            if (rig == null) { Debug.LogError("Troll: armadura ausente no modelo."); rig = model; }
            _rig = rig;
            if (model.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("Troll");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (ClipOf((Motion)i) == null) { Debug.LogError("Troll: clipe ausente " + Files[i]); continue; }
                _inputs[i] = AnimationClipPlayable.Create(_graph, Clips[i]);
                _inputs[i].SetApplyFootIK(false);
                _inputs[i].SetSpeed(0);
                _graph.Connect(_inputs[i], 0, _mixer, i);
            }

            AnimationPlayableOutput.Create(_graph, "Corpo", animator).SetSourcePlayable(_mixer);
            _weights[0] = 1f;
            _mixer.SetInputWeight(0, 1f);
            _graph.Play();
            // Two of them share a fire: each breathes, scratches, growls and snores in its own time and its own pitch.
            var at = brain.transform.position;
            var seed = Mathf.Abs(at.x * 1.7f + at.z * 0.9f);
            _times[(int)Motion.Idle] = seed % Length(Motion.Idle);
            _times[(int)Motion.Sleep] = seed * 1.3f % Length(Motion.Sleep);
            _nextFidget = Time.time + 5f + seed % 7f;
            _nextStoke = Time.time + 3f + seed % 4f;
            _nextGrowl = Time.time + 6f + seed % 9f;
            _voice = new TrollVoice(gameObject, 0.93f + seed % 1f * 0.13f);
            _last = at;
            _yaw = transform.eulerAngles.y;
            _born = Time.time;
            _cover = Indoors.Cover(at + Vector3.up * 1.4f);
            _shade = _shadeWanted = ShadeWanted(at + Vector3.up * 1.4f);
            _cold = _coldWanted = ColdWanted(at + Vector3.up * 1.4f);
            FeelLight(at + Vector3.up * 1.4f);
            _fires = _firesWanted;
            _rest = _restWanted;
            _glow = GlowWanted();
            Paint(_skin, 0f);
            Paint(_gear, 0f);
            _skin.SetColor(SkinTintId, HideNow());
            for (var i = 0; i < _began.Length; i++) _began[i] = -100f;
            _barAt = BarWanted();

            // What only the body knows: where its head is, and when what it leaves is on the ground.
            brain.BarAt = () => _barAt;
            brain.Spoils = Owe;
            brain.CorpseSeconds = RestSeconds + DustSeconds;
            brain.Attacked += OnAttack;
            brain.Noticed += OnNotice;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.Revived += OnRevived;
            brain.LaidToRest += OnLaidToRest;
        }

        private static AnimationClip Load(string name)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Animacoes/troll_" + name))
                if (!clip.name.StartsWith("__preview")) return clip;
            return null;
        }

        private void OnDestroy()
        {
            Owing.Remove(this);
            if (_graph.IsValid()) _graph.Destroy();
            if (_skin != null) Destroy(_skin);
            if (_gear != null) Destroy(_gear);
            _voice?.Dispose();
        }

        /// <summary>The tier is read from the hide: the blue-grey it was painted in, river blue, charred, moon silver.</summary>
        public void Dye(EnemyTier tier)
        {
            _tier = tier;
            _skin.SetFloat(RimId, tier == EnemyTier.Black ? CharredRim : HideRim);
            _skin.SetFloat(GreyId, tier == EnemyTier.Blue ? 0f : 1f);
            _skin.SetColor(SkinTintId, HideNow());
        }

        /// <summary>The hide of its tier for the light it stands in.</summary>
        private Color HideNow()
        {
            switch (_tier)
            {
                case EnemyTier.Blue: return BlueHide;
                case EnemyTier.Black: return Warmed(CharredHide);
                case EnemyTier.Silver: return Warmed(SilverHide);
                default: return new Color(ColdHide.r, ColdHide.g, ColdHide.b, ColdHide.a * _cold);
            }
        }

        private Color Warmed(Color hide) =>
            new Color(hide.r * Mathf.Lerp(1f, ColdRed, _cold), hide.g, hide.b * Mathf.Lerp(1f, ColdBlue, _cold), hide.a);

        /// <summary>
        /// The two of a den are not one troll twice. The second is the same body in a mirror, the club in its left hand
        /// and the crystals on the other shoulder, a little smaller and a little quicker in everything that is not a
        /// step or a blow; the first is a little slower. Each breathes, sleeps and walks out of step with the other.
        /// </summary>
        internal void Become(int which)
        {
            LeftHanded = which == 1;
            var size = _model.localScale;
            size.x = Mathf.Abs(size.x) * (LeftHanded ? -1f : 1f);
            _model.localScale = size;
            _visual.localScale = Vector3.one * (LeftHanded ? SmallerSize : 1f);
            if (_model.TryGetComponent<LODGroup>(out var lod)) lod.RecalculateBounds();
            _tempo = LeftHanded ? 1.05f : 0.97f;
            // Half a breath apart standing and asleep, and a third of a step apart walking.
            _times[(int)Motion.Idle] = (LeftHanded ? 0.5f : 0f) * Length(Motion.Idle);
            _times[(int)Motion.Sleep] = (LeftHanded ? 0.45f : 0f) * Length(Motion.Sleep);
            _phase = LeftHanded ? 0.37f : 0f;
            _nextFidget = Time.time + (LeftHanded ? 13f : 6f);
            _nextStoke = Time.time + (LeftHanded ? 9f : 3f);
            _nextGrowl = Time.time + (LeftHanded ? 11f : 7f);
            _barAt = BarWanted();
        }

        private Vector3 BarWanted() =>
            _head != null ? _head.position + Vector3.up * (BarAbove * _visual.localScale.y) : transform.position + Vector3.up * _brain.BarHeight;

        // ---------------------------------------------------------------- what the brain tells it

        /// <summary>A capture asks for a motion as if it had come by itself, with all that it does to the floor and to the fire.</summary>
        internal void Show(Motion motion)
        {
            Shoot(motion, 0.15f);
            _staged = true;
        }

        private void Shoot(Motion motion, float fade)
        {
            _shot = motion;
            _staged = false;
            _times[(int)motion] = 0f;
            _began[(int)motion] = Time.time;
            _fade = fade;
            _sitting = _sat = false;
            _satAt = -1f;
        }

        private void OnAttack()
        {
            // Down from above, then across: one blow after the other, each with its grunt of effort.
            _brain.BlowArc = _swing ? SweepArc : SmashArc;
            Shoot(_swing ? Motion.Sweep : Motion.Smash, 0.12f);
            _swing = !_swing;
            _voice.Say(TrollVoice.Line.Grunt, 0.12f);
        }

        private void OnNotice()
        {
            // Caught asleep it has to get up first, and seen from beside or behind it has to come round: the roar comes
            // when it stands facing whoever it saw. The fire can wait.
            BreakOff();
            if (_brain.IsWaking) Rise(true);
            else _roars = true;
        }

        /// <summary>
        /// Wakes with a start; the snore stops in the middle. Only one that was really sitting has to get up: caught on
        /// its feet, walking home with its eyes shut, it just stands startled for as long. Caught half way down, it
        /// comes up again from where it is.
        /// </summary>
        private void Rise(bool roar)
        {
            _rising = true;
            _roars = roar;
            if (_sitting)
            {
                _shot = Motion.Wake;
                _began[(int)Motion.Wake] = Time.time;
                _fade = 0.18f;
            }
            else if (_weights[(int)Motion.Sleep] > 0.3f) Shoot(Motion.Wake, 0.18f);
            _sitting = _sat = false;
            _satAt = -1f;
            _voice.Hush();
        }

        /// <summary>Stirring the fire or defying the hero, something else calls: it lets go of that where it is.</summary>
        private void BreakOff()
        {
            if (_shot != Motion.Stoke && _shot != Motion.Taunt) return;
            _shot = null;
            _fade = 0.22f;
            _brain.LetGo();
        }

        /// <summary>
        /// What it does with nothing to do: it stirs the fire it keeps, and in a fight, until its turn comes, it beats
        /// the floor with the club and calls the hero with its free hand.
        /// </summary>
        private void Pastime()
        {
            var still = _speed < 0.1f && _spin < ShuffleFrom && _brain.Stride.sqrMagnitude < 0.01f && _deadFor < 0f && !_roars && !_rising &&
                        !_brain.IsStunned && !_brain.IsFar && !_brain.IsWindingUp;
            if (!still || _brain.IsAware || Den == null || !Den.Tends(this)) _nextStoke = Mathf.Max(_nextStoke, Time.time + 2.5f);
            else if (Time.time >= _nextStoke && _weights[(int)Motion.Fidget] < 0.01f && Den.MayBegin(this, Motion.Stoke, Gameplay.TrollWatch.StokeApart))
            {
                Busy(Motion.Stoke, 0.3f);
                _nextStoke = Time.time + Length(Motion.Stoke) + UnityEngine.Random.Range(9f, 17f);
                _nextFidget = Mathf.Max(_nextFidget, Time.time + Length(Motion.Stoke) + 4f);
                return;
            }

            if (!still || Time.time < _nextTaunt || !_brain.AwaitsTurn || !Defies(DefiesFrom + 0.4f)) return;
            if (Den != null && !Den.MayBegin(this, Motion.Taunt, Gameplay.TrollWatch.TauntApart)) return;
            Busy(Motion.Taunt, 0.15f);
            _nextTaunt = Time.time + UnityEngine.Random.Range(3.2f, 5.5f);
        }

        /// <summary>A gesture of its own, to the end of which it stays where it is.</summary>
        private void Busy(Motion motion, float fade)
        {
            Shoot(motion, fade);
            _brain.Hold(Length(motion) - 0.1f);
        }

        /// <summary>The hero is in front of it, not so near that there is no time for gestures nor so far that it should walk.</summary>
        private bool Defies(float from)
        {
            if (_brain.Target == null) return false;
            var to = _brain.Target.position - transform.position;
            to.y = 0f;
            return to.magnitude >= from && to.magnitude <= DefiesTo && Vector3.Angle(transform.forward, to) < 40f;
        }

        private void Roar(float fade)
        {
            Shoot(Motion.Notice, fade);
            _nextTaunt = Time.time + Length(Motion.Notice) + 1f;
            _voice.Say(TrollVoice.Line.Roar, RoarAt);
            // However long it waited for its turn to roar, it roars to the end where it stands; and the other of the
            // den, if it still sleeps, hears it.
            _brain.Hold(Length(Motion.Notice));
            if (Den != null) Den.Roared(this);
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            BreakOff();
            if (_brain.IsWaking)
            {
                // Struck in its sleep: the blow is what wakes it, and getting up is all it can do for now.
                if (!_rising) Rise(false);
            }
            // A committed blow is not interrupted (the player must dodge or guard it), and nothing breaks its stride:
            // on the move it only groans.
            else if (!_brain.IsWindingUp && _speed < 0.6f) Shoot(Motion.Hurt, 0.05f);
            _voice.Say(TrollVoice.Line.Hurt, 0f);
        }

        /// <summary>On the ground: asleep, sitting down the last of the way, or only beginning to get up.</summary>
        private bool Seated =>
            _weights[(int)Motion.Sleep] + (_times[(int)Motion.Wake] < SeatedUntil ? _weights[(int)Motion.Wake] : 0f) > 0.5f;

        /// <summary>Saw the other go down: as soon as no blow is on its way, it roars.</summary>
        internal void Rage()
        {
            if (_deadFor < 0f && !_rising && !Seated && _brain.IsAware && !_brain.IsSleeping) _roars = true;
        }

        private void OnDied(Health _)
        {
            var down = Seated;
            _rising = _roars = false;
            if (down) LeaveClub();
            Shoot(Motion.Death, down ? 0.25f : 0.10f);
            if (down) _times[(int)Motion.Death] = SeatedFall;
            _fallAt = down ? FallAt - SeatedFall : FallAt;
            _deadFor = 0f;
            _fallYaw = FreeFall();
            _fallSlide = Downhill();
            if (Den != null) Den.Fell(this);
            _fallTurn = _lieRaise = 0f;
            _lieNormal = Vector3.up;
            _ashes = 0;
            _voice.Hush();
            _voice.Say(TrollVoice.Line.Death, 0.05f);
        }

        /// <summary>
        /// Killed where it sat, the club stays where it lay. The fall is taken from half way, when the club is already on
        /// the floor half a metre off, held by no hand: mixing the two poses would throw it out there and through the
        /// ground on the way. It keeps its place and its heading; from the fall come only the height and the tilt of a
        /// club that lies by itself.
        /// </summary>
        private void LeaveClub()
        {
            if (_club == null || _tip == null) return;
            var up = (_rig.InverseTransformPoint(_visual.position + _visual.up) - _rig.InverseTransformPoint(_visual.position)).normalized;
            Vector3 Level(Vector3 v) => v - up * Vector3.Dot(v, up);
            _clubHeld = new Pose(_rig.InverseTransformPoint(_club.position), TurnOnRig(_club));
            var head = _rig.InverseTransformPoint(_tip.position);

            for (var i = 0; i < _weights.Length; i++) _mixer.SetInputWeight(i, i == (int)Motion.Death ? 1f : 0f);
            _inputs[(int)Motion.Death].SetTime(SeatedFall);
            _graph.Evaluate(0f);
            var lies = _rig.InverseTransformPoint(_club.position);
            var along = _rig.InverseTransformPoint(_tip.position) - lies;
            var turn = Quaternion.AngleAxis(Vector3.SignedAngle(Level(along), Level(head - _clubHeld.position), up), up);
            _clubLaid = new Pose(Level(head - turn * along) + up * Vector3.Dot(lies, up), turn * TurnOnRig(_club));
            _clubStays = true;

            // Back to the pose it was in: this one was only asked, never shown.
            var total = 0f;
            foreach (var weight in _weights) total += weight;
            for (var i = 0; i < _weights.Length; i++) _mixer.SetInputWeight(i, _weights[i] / Mathf.Max(0.0001f, total));
            _graph.Evaluate(0f);
        }

        /// <summary>After the pose of the frame, which moves the hand it is no longer in.</summary>
        private void KeepClub()
        {
            var k = Mathf.Clamp01(_deadFor / ClubDrop);
            k *= k;
            _club.position = _rig.TransformPoint(Vector3.Lerp(_clubHeld.position, _clubLaid.position, k));
            // Turned bone by bone from the root: one of the two lives in a mirror, where a turn in the world says nothing.
            _club.localRotation = Quaternion.Inverse(TurnOnRig(_club.parent)) * Quaternion.Slerp(_clubHeld.rotation, _clubLaid.rotation, k);
        }

        /// <summary>How a bone is turned from the root of the skeleton.</summary>
        private Quaternion TurnOnRig(Transform bone)
        {
            var turn = Quaternion.identity;
            for (var t = bone; t != null && t != _rig; t = t.parent) turn = t.localRotation * turn;
            return turn;
        }

        private void OnLaidToRest()
        {
            _deadFor = RestSeconds + DustSeconds;
            _model.gameObject.SetActive(false);
            _brain.LiesOver = 0f;
            // Fallen before the journey was saved: it leaves nothing again.
            _spoils = null;
            Owing.Remove(this);
        }

        /// <summary>
        /// What it leaves waits for the body to be gone: a tusk does not lie at the feet of a troll that is still falling.
        /// </summary>
        private void Owe(Action<Vector3> lay)
        {
            _spoils = lay;
            if (!Owing.Contains(this)) Owing.Add(this);
            if (_quitHooked) return;
            _quitHooked = true;
            // Leaving the game with a body still on the ground: what it owes is laid at once, in time to be saved.
            Application.wantsToQuit += () =>
            {
                foreach (var one in Owing.ToArray())
                    if (one != null) one.Pay();
                return true;
            };
        }

        /// <summary>
        /// Whoever leaves for another window may not come back, and the journey is saved as they go: what it owes is
        /// laid before that.
        /// </summary>
        private void OnApplicationFocus(bool here)
        {
            if (!here && Gameplay.JourneyKeeper.Keeping) Pay();
        }

        /// <summary>Lays what it leaves on the floor under the middle of the body, once.</summary>
        private void Pay()
        {
            var lay = _spoils;
            _spoils = null;
            Owing.Remove(this);
            if (lay == null) return;
            var at = _hips != null && _model.gameObject.activeSelf ? _hips.position : transform.position;
            at.y = Ground(at, transform.position.y, out var ground) ? ground + 0.05f : transform.position.y;
            lay(at);
        }

        private void OnRevived()
        {
            Pay();
            _brain.LiesOver = 0f;
            _deadFor = -1f;
            _shot = null;
            _rising = _roars = _swing = _sitting = _sat = _clubStays = false;
            _satAt = -1f;
            _fallYaw = _fallTurn = _lieRaise = 0f;
            _lieNormal = Vector3.up;
            _sitLean = Quaternion.identity;
            _sitRaise = _sitFloor = _seat = 0f;
            _fallSlide = Vector3.zero;
            _ashes = 0;
            _born = Time.time;
            _beats = 0;
            _fallAt = FallAt;
            Array.Clear(_weights, 0, _weights.Length);
            _weights[0] = 1f;
            _visual.localRotation = Quaternion.identity;
            _visual.localPosition = Vector3.zero;
            _last = transform.position;
            _yaw = transform.eulerAngles.y;
            _spin = 0f;
            _model.gameObject.SetActive(true);
        }

        /// <summary>Its limbs, for the shade it throws on the rock: measured in the flesh of the model, club and all.</summary>
        private CaveBody Shadowed(Transform model)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            Transform Bone(string name) => bones.TryGetValue(name, out var t) ? t : null;
            // The rest pose is on: a point ahead of a joint is kept in the joint's own terms and goes with it.
            Vector3 Ahead(string name, Vector3 way) => Bone(name) is var t && t != null ? t.InverseTransformPoint(t.position + way * _visual.lossyScale.y) : Vector3.zero;
            CaveBody.Limb Limb(string from, string to, float thick, float thin, Vector3 past = default) => new CaveBody.Limb(Bone(from), Bone(to), thick, thin, past);
            var forward = _visual.forward;
            return CaveBody.Attach(model.gameObject, _visual, new[]
            {
                Limb("quadril", "torax", 0.37f, 0.40f), Limb("cabeca", "sobrancelha_E", 0.21f, 0.18f), Limb("braco_E", "braco_D", 0.22f, 0.22f),
                Limb("braco_E", "antebraco_E", 0.17f, 0.14f), Limb("antebraco_E", "mao_E", 0.15f, 0.14f),
                Limb("braco_D", "antebraco_D", 0.17f, 0.14f), Limb("antebraco_D", "mao_D", 0.15f, 0.14f),
                Limb("coxa_E", "canela_E", 0.23f, 0.17f), Limb("canela_E", "pe_E", 0.16f, 0.12f), Limb("pe_E", "dedosp_E", 0.13f, 0.08f, Ahead("dedosp_E", forward * 0.20f)),
                Limb("coxa_D", "canela_D", 0.23f, 0.17f), Limb("canela_D", "pe_D", 0.16f, 0.12f), Limb("pe_D", "dedosp_D", 0.13f, 0.08f, Ahead("dedosp_D", forward * 0.20f)),
                Limb("arma", "ponta", 0.09f, 0.19f)
            }, 1f);
        }

        // ---------------------------------------------------------------- every frame

        private void Update()
        {
            if (_brain == null || !_graph.IsValid()) return;
            var health = _brain.Health;
            var due = _brain.Beat(out var beat);
            // Far away the pose is asked for step by step; near, the graph runs by itself.
            if (_brain.IsFar == _graph.IsPlaying())
            {
                if (_brain.IsFar) _graph.Stop();
                else _graph.Play();
            }

            if (!due) return;
            var dt = health.IsFrozen && !health.IsDead ? 0f : beat;
            if (_deadFor >= 0f)
            {
                var was = _deadFor;
                _deadFor += dt;
                if (was < _fallAt && _deadFor >= _fallAt) Fall();
                if (_deadFor < RestSeconds) SettleCorpse(dt);
                else if (_model.gameObject.activeSelf) Crumble();
                if (IsDust && _model.gameObject.activeSelf)
                {
                    Pay();
                    _model.gameObject.SetActive(false);
                    _brain.LiesOver = 0f;
                }
            }

            if (_model.gameObject.activeSelf) Animate(dt);

            if (_brain.IsFar) _graph.Evaluate(0f);
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime / 0.16f);
            _frost = Mathf.MoveTowards(_frost, health.IsFrozen && !health.IsDead ? 1f : 0f, Time.deltaTime / 0.15f);
            _burn = Mathf.MoveTowards(_burn, health.IsBurning ? 1f : 0f, Time.deltaTime / 0.25f);
            if (Time.time >= _nextCover)
            {
                _nextCover = Time.time + 0.4f;
                var chest = transform.position + Vector3.up * 1.4f;
                _cover = Indoors.Cover(chest);
                _shadeWanted = ShadeWanted(chest);
                _coldWanted = ColdWanted(chest);
                FeelLight(chest);
                _byFire = ByFire();
            }

            // Walking from the fire to the crystals the hide changes with the light, never in one frame.
            var ease = 1f - Mathf.Exp(-3f * Time.deltaTime);
            _shade = Color.Lerp(_shade, _shadeWanted, ease);
            _cold = Mathf.Lerp(_cold, _coldWanted, ease);
            _fires = Vector3.Lerp(_fires, _firesWanted, ease);
            _rest = Vector3.Lerp(_rest, _restWanted, ease);
            _glow = Mathf.MoveTowards(_glow, GlowWanted(), Time.deltaTime * 1.6f);
            var dust = _deadFor < 0f ? 0f : Mathf.Clamp01((_deadFor - RestSeconds) / DustSeconds);
            _lying = _deadFor < 0f ? 0f : Mathf.SmoothStep(0f, 1f, _deadFor / Mathf.Max(0.3f, _fallAt));
            _seat = Mathf.MoveTowards(_seat, Seated ? 1f : 0f, Time.deltaTime * 2.2f);
            _skin.SetVector(SeatId, -transform.forward * Mathf.SmoothStep(0f, 1f, _seat));
            if (_hips != null) _skin.SetVector(HipsId, new Vector4(_hips.position.x, _hips.position.y, _hips.position.z, transform.position.y + _sitFloor));
            Paint(_skin, dust);
            Paint(_gear, dust);
            _shadow.Solid = 1f - dust;
            _skin.SetColor(SkinTintId, HideNow());
            _voice.Tick();
        }

        /// <summary>How much of the fire of the den reaches it where it is: all of it beside the fire, none down the passage.</summary>
        private float ByFire()
        {
            var cave = CaveWorld.Current;
            if (cave == null) return 0f;
            var to = cave.DenFire - transform.position;
            to.y = 0f;
            return Mathf.InverseLerp(FireFar, FireNear, to.magnitude);
        }

        /// <summary>How much of the dusty mauve the light of the place asks of the hide: none by the fire, all under the crystals.</summary>
        private float ColdWanted(Vector3 chest)
        {
            var cave = CaveWorld.Current;
            if (cave == null || _cover <= 0f) return 0f;
            var inside = cave.Shelter(chest) * _cover;
            if (inside <= 0f) return 0f;
            var light = cave.Glow(chest);
            return Mathf.InverseLerp(ColdFrom, ColdFull, light.b / Mathf.Max(light.r, 0.001f)) * inside;
        }

        /// <summary>
        /// How bright the eyes and the crystals burn. The shader gives glowing paint a hint of light by day and a lantern's
        /// at night; under the rock it is dark at any hour, so there the same light is asked for whatever the sun does.
        /// They dim while it is dazed or asleep and go out when it falls.
        /// </summary>
        private float GlowWanted()
        {
            if (_deadFor >= 0f) return 0f;
            var night = 1f - Shader.GetGlobalVector(SunDirId).w;
            var glow = Mathf.Lerp(GlowOutside, GlowInside / (0.35f + 1.25f * night), _cover);
            return _brain.IsStunned ? glow * 0.5f : _brain.IsSleeping ? glow * 0.75f : glow;
        }

        /// <summary>Finds where the fires and the rest of the light of the cave fall on it from.</summary>
        private void FeelLight(Vector3 chest)
        {
            var cave = CaveWorld.Current;
            if (cave == null || _cover <= 0f) _firesWanted = _restWanted = Vector3.zero;
            else cave.Lean(chest, out _firesWanted, out _restWanted);
        }

        /// <summary>The tint of the shade for the light of the place where the chest is.</summary>
        private Color ShadeWanted(Vector3 chest)
        {
            var cave = CaveWorld.Current;
            if (cave == null || _cover <= 0f) return OpenShade;
            var inside = cave.Shelter(chest) * _cover;
            if (inside <= 0f) return OpenShade;
            var light = cave.Glow(chest);
            var warmth = (light.r - light.b) / Mathf.Max(light.r, 0.001f);
            return Color.Lerp(OpenShade, ColdShade, (1f - Mathf.Clamp01(warmth / WarmEnough)) * inside);
        }

        /// <summary>The shade tint in use (the capture reads it).</summary>
        internal Color Shade => _shade;

        private void Paint(Material material, float dust)
        {
            var shade = _tier == EnemyTier.Black && material == _skin ? Color.Lerp(_shade, Color.white, CharredShade) : _shade;
            material.SetColor(ShadeId, shade);
            material.SetVector(FiresId, _fires);
            material.SetVector(RestId, _rest);
            material.SetFloat(HurtId, _flash * _flash);
            material.SetFloat(FrostId, _frost);
            material.SetFloat(BurnId, _burn);
            material.SetFloat(GlowId, _glow);
            material.SetFloat(DissolveId, dust);
            // Down, the light reaches round the body; turning to dust, its line is ember.
            material.SetFloat(BandId, Mathf.Lerp(BandStanding, BandLying, _lying * _byFire));
            material.SetColor(OutlineId, Color.Lerp(Ink, EmberInk, Mathf.Clamp01(dust * 2.2f)));
        }

        private void Animate(float dt)
        {
            _beats++;
            Span<float> goal = stackalloc float[Files.Length];
            // The ground really covered, never more than its own steps: a push does not walk it, and a wall stops the feet.
            var scale = Mathf.Max(0.1f, _visual.localScale.y);
            var moved = transform.position - _last;
            _last = transform.position;
            moved.y = 0f;
            var stride = _brain.Stride.magnitude / scale;
            var covered = dt > 0.0001f ? Mathf.Min(stride, moved.magnitude / dt / scale) : stride;
            _speed = Mathf.Lerp(_speed, covered, 1f - Mathf.Exp(-10f * dt));
            // Making room for a blow it steps straight back: the same walk, the other way round.
            if (_brain.Stride.sqrMagnitude > 0.01f) _way = Vector3.Dot(_brain.Stride, transform.forward) < 0f ? -1f : 1f;
            // How fast the body comes round. Set down somewhere else facing another way, it did not turn.
            var yaw = transform.eulerAngles.y;
            var turned = dt > 0.0001f ? Mathf.DeltaAngle(_yaw, yaw) / dt : 0f;
            var spun = Mathf.Abs(turned);
            _yaw = yaw;
            _spin = spun > NoTurn ? 0f : Mathf.Lerp(_spin, spun, 1f - Mathf.Exp(-10f * dt));
            _turn = spun > NoTurn ? 0f : Mathf.Lerp(_turn, turned, 1f - Mathf.Exp(-10f * dt));
            if (spun > NoTurn || moved.sqrMagnitude > 0.25f) _feet?.Forget();

            if (_brain.IsStunned && _shot.HasValue && _shot != Motion.Death && _shot != Motion.Hurt)
            {
                _shot = null;
                _roars = false;
            }

            // Up with the morning, or struck before the brain knew it: it is waking and nothing told the body so.
            if (_brain.IsWaking && !_rising && _deadFor < 0f) Rise(false);

            // On its feet at last, and facing whoever it saw: now it roars, if it was the sight of the hero that woke it.
            if (_rising && !_brain.IsWaking) _rising = false;
            if (_roars && !_rising && !_brain.IsSquaring && !_brain.IsWindingUp && _shot != Motion.Smash && _shot != Motion.Sweep)
            {
                if (_deadFor >= 0f || _brain.IsStunned || !_brain.IsAware) _roars = false;
                // Two roars never begin as one: with the other's only just begun, this one holds its breath a moment.
                else if (Den == null || Den.MayBegin(this, Motion.Notice, Gameplay.TrollWatch.RoarApart))
                {
                    _roars = false;
                    Roar(0.2f);
                }
                else _brain.Hold(0.2f);
            }

            if (!_shot.HasValue && !Held.HasValue) Pastime();
            if (_shot.HasValue)
            {
                var i = (int)_shot.Value;
                var was = _times[i];
                var now = _times[i] = was + dt;
                if (!Held.HasValue)
                {
                    if (_shot == Motion.Smash && was < Contact && now >= Contact) Land();
                    else if (_shot == Motion.Sweep && was < Contact - SwingLead && now >= Contact - SwingLead) Swish();
                    else if (_shot == Motion.Stoke)
                    {
                        foreach (var at in Pokes) if (was < at && now >= at) Poke();
                        if (was < PuffsAt && now >= PuffsAt) Puff();
                    }
                    else if (_shot == Motion.Taunt)
                    {
                        foreach (var at in Knocks) if (was < at && now >= at) Knock();
                        if (was < SnarlsAt && now >= SnarlsAt) _voice.Say(TrollVoice.Line.Growl, 0f);
                    }
                }

                var over = _shot != Motion.Death && now >= Length(_shot.Value) - 0.10f;
                // Called to something else, moved from there, or with the hero upon it, a gesture is left where it is.
                if (!over && !_staged && (_shot == Motion.Stoke && (_brain.IsAware || _brain.IsSleeping) || _shot == Motion.Taunt && !Defies(DefiesFrom) ||
                              (_shot == Motion.Stoke || _shot == Motion.Taunt) && _speed > 0.3f))
                {
                    over = true;
                    _brain.LetGo();
                }

                // Nothing slides on a held pose: once the brain steps or comes round again, the tail of a blow and the end
                // of the roar give way.
                if (!over && (_speed > 0.5f || _spin > ShuffleFrom))
                    over = _shot == Motion.Notice ? now > 1.9f : (_shot == Motion.Smash || _shot == Motion.Sweep) && now > Contact + 0.9f;
                if (over)
                {
                    _shot = null;
                    _fade = 0.2f;
                }
            }

            var asleep = false;
            if (Held.HasValue)
            {
                var i = (int)Held.Value.motion;
                goal[i] = 1f;
                _times[i] = Held.Value.at * Length(Held.Value.motion);
                _fade = 0.0001f;
            }
            else if (_shot.HasValue) goal[(int)_shot.Value] = 1f;
            else if (_brain.IsStunned)
            {
                goal[(int)Motion.Stun] = 1f;
                _sitting = _sat = false;
                _satAt = -1f;
            }
            else if (_brain.IsSleeping && !_brain.IsSettling && _speed < 0.2f && _brain.Stride.sqrMagnitude < 0.01f && MaySit())
            {
                // Sits down by its fire: the getting up played backwards and a little slower, then the sleeping loop.
                var wake = (int)Motion.Wake;
                var fresh = _beats <= BornSeatedBeats || Time.time - _born < BornSeated;
                if (!_sat && !_sitting)
                {
                    if (fresh)
                    {
                        _sat = true;
                        // Long ago, and never negative: that would read as still on its feet.
                        _satAt = Mathf.Max(0f, Time.time - 100f);
                    }
                    else
                    {
                        _sitting = true;
                        _satAt = Time.time;
                        _times[wake] = Length(Motion.Wake);
                    }
                }

                if (_sitting)
                {
                    _times[wake] = Mathf.Max(0f, _times[wake] - dt * SitRate * _tempo);
                    goal[wake] = 1f;
                    _fade = 0.2f;
                    if (_times[wake] <= 0f)
                    {
                        _sitting = false;
                        _sat = true;
                    }
                }
                else
                {
                    goal[(int)Motion.Sleep] = 1f;
                    _fade = fresh ? 0.0001f : 0.3f;
                    asleep = true;
                }
            }
            else
            {
                _sitting = _sat = false;
                _satAt = -1f;
                var walked = Mathf.Clamp01(_speed / (WalkSpeed * 0.6f));
                var run = Mathf.InverseLerp(WalkSpeed * 1.3f, RunSpeed * 0.8f, _speed);
                // The feet step for the ground it covers and also to come round, in place or on the way: whichever asks
                // for quicker steps. Quicker for the turn than for the ground, they are shorter.
                var shuffle = Mathf.InverseLerp(ShuffleFrom, ShuffleFull, _spin);
                var covers = _speed / Mathf.Lerp(WalkCycle, RunCycle, run);
                _rate = Mathf.Max(covers, shuffle * _spin / ShuffleTurn);
                var move = Mathf.Max(walked * Mathf.Lerp(1f, covers / Mathf.Max(_rate, 0.01f), 0.8f), shuffle * ShuffleMost);
                // Now and then, standing with nothing to do, it scratches its belly and yawns.
                var fidget = Motion.Idle;
                if (_brain.IsAware || _brain.IsSleeping || _speed > 0.1f || _spin > ShuffleFrom) _nextFidget = Mathf.Max(_nextFidget, Time.time + 4f);
                else if (Time.time > _nextFidget)
                {
                    if (_times[(int)Motion.Fidget] == 0f)
                    {
                        // Never the scratch of the other of the den, begun in the same moment.
                        if (Den != null && !Den.MayBegin(this, Motion.Fidget, Gameplay.TrollWatch.FidgetApart))
                            _nextFidget = Time.time + UnityEngine.Random.Range(1.5f, 4f);
                        else
                        {
                            fidget = Motion.Fidget;
                            _nextFidget = Time.time;
                            _began[(int)Motion.Fidget] = Time.time;
                        }
                    }
                    else if (Time.time < _nextFidget + Length(Motion.Fidget) / _tempo - 0.25f) fidget = Motion.Fidget;
                    else _nextFidget = Time.time + UnityEngine.Random.Range(9f, 20f);
                }

                // A low growl from time to time, oftener with someone to growl at; never over another sound of its throat.
                if (Time.time >= _nextGrowl)
                {
                    if (!_brain.IsFar && _voice.Quiet) _voice.Say(TrollVoice.Line.Growl, 0f);
                    _nextGrowl = Time.time + (_brain.IsAware ? UnityEngine.Random.Range(5f, 9f) : UnityEngine.Random.Range(11f, 24f));
                }

                goal[(int)fidget] = 1f - move;
                goal[(int)Motion.Walk] = move * (1f - run);
                goal[(int)Motion.Run] = move * run;
                _fade = Mathf.MoveTowards(_fade, 0.2f, dt);
                // Walk and trot share one phase, so the feet never cross while the speed changes.
                var was = _phase;
                _phase = Mathf.Repeat(_phase + _way * _rate * dt, 1f);
                // The left foot lands at the start of the cycle and the right one half a cycle later.
                var landed = _way > 0f ? _phase < was || was < 0.5f && _phase >= 0.5f : _phase > was || was >= 0.5f && _phase < 0.5f;
                if (move > 0.5f && landed)
                {
                    _voice.Noise(TrollVoice.Line.Step, transform.position, 0.26f + 0.16f * run);
                    // At a run each foot that lands throws a little earth.
                    var foot = _limbs[_phase < 0.5f ? 0 : 1];
                    if (run > 0.5f && foot != null) Raise(foot.position, Vector3.zero, 0.42f, 2);
                }
            }

            if (!Held.HasValue)
            {
                _times[(int)Motion.Walk] = _phase * Length(Motion.Walk);
                _times[(int)Motion.Run] = _phase * Length(Motion.Run);
            }

            var breath = _times[(int)Motion.Sleep];
            // Each of the two breathes at its own pace; steps and blows keep the time the brain counts on.
            Loop(Motion.Idle, dt * _tempo);
            Loop(Motion.Stun, dt * _tempo);
            Loop(Motion.Sleep, dt * _tempo);
            // It snores in the rhythm of the clip: the air goes in as the loop starts and comes out from BreathOut on.
            if (asleep && _weights[(int)Motion.Sleep] > 0.6f)
            {
                var now = _times[(int)Motion.Sleep];
                if (now < breath) _voice.Breathe(true);
                else if (breath < BreathOut && now >= BreathOut) _voice.Breathe(false);
            }

            if (goal[(int)Motion.Fidget] > 0f) _times[(int)Motion.Fidget] += Held.HasValue ? 0f : dt * _tempo;
            else if (_weights[(int)Motion.Fidget] <= 0.001f) _times[(int)Motion.Fidget] = 0f;

            var total = 0f;
            var step = 1f - Mathf.Exp(-dt * 3.2f / Mathf.Max(0.0001f, _fade));
            if (Held.HasValue) step = 1f;
            for (var i = 0; i < _weights.Length; i++)
            {
                _weights[i] = Mathf.Lerp(_weights[i], goal[i], step);
                if (_weights[i] < 0.002f && goal[i] <= 0f) _weights[i] = 0f;
                total += _weights[i];
            }

            for (var i = 0; i < _weights.Length; i++)
            {
                if (!_inputs[i].IsValid()) continue;
                _mixer.SetInputWeight(i, _weights[i] / Mathf.Max(0.0001f, total));
                _inputs[i].SetTime(Mathf.Min(_times[i], Clips[i].length - 0.0005f));
            }
        }

        /// <summary>Already down, born asleep, or the other of the den is not just beginning to sit: the two never sit down as one.</summary>
        private bool MaySit() =>
            _sat || _sitting || Den == null || _beats <= BornSeatedBeats || Time.time - _born < BornSeated || Den.MaySit(this);

        private void Loop(Motion motion, float dt)
        {
            if (Held.HasValue) return;
            var i = (int)motion;
            _times[i] = Mathf.Repeat(_times[i] + dt, Length(motion));
        }

        // ---------------------------------------------------------------- weight

        /// <summary>The club meets the floor: a dull thud, earth in the air and a shake for whoever stands near.</summary>
        private void Land()
        {
            var at = _tip != null ? _tip.position : transform.position + transform.forward * 2.3f;
            at.y = transform.position.y + 0.12f;
            _voice.Noise(TrollVoice.Line.Thud, at, 0.8f);
            Shake(0.30f, at);
            // The head of the club is as long as a forearm: the dust runs out from under all of it.
            var along = _club != null && _tip != null ? Vector3.ProjectOnPlane(_tip.position - _club.position, Vector3.up).normalized * 0.32f : Vector3.zero;
            Raise(at, along, 1f, 13);
        }

        /// <summary>The point of the club goes into the embers: the knock of charred wood, and what flies from there.</summary>
        private void Poke()
        {
            if (_tip == null || _brain.IsFar) return;
            _voice.Noise(TrollVoice.Line.Poke, _tip.position, 0.42f);
            if (Den != null) Den.Stir(_tip.position, 24);
        }

        /// <summary>It blows on the point of the club: the last sparks leave it.</summary>
        private void Puff()
        {
            if (_tip == null || _brain.IsFar) return;
            _voice.Breathe(false);
            if (_jaw != null)
            {
                var way = (_tip.position - _jaw.position).normalized;
                var mouth = _jaw.position + way * (0.27f * _visual.localScale.y);
                GroundBlow.Breathe(mouth, way, CaveWorld.Current != null ? CaveWorld.Current.Glow(mouth) : Color.white);
            }

            if (Den != null) Den.Stir(_tip.position, 14, transform.forward * 1.1f + Vector3.down * 0.7f);
        }

        /// <summary>Impatient, it beats the floor with the head of the club: enough to be heard and to jump a pebble.</summary>
        private void Knock()
        {
            var at = _tip != null ? _tip.position : transform.position + transform.forward;
            at.y = transform.position.y + 0.05f;
            _voice.Noise(TrollVoice.Line.Thud, at, 0.34f);
            Raise(at, Vector3.zero, 0.42f, 3);
        }

        /// <summary>The club crosses in front of it: only the air it moves.</summary>
        private void Swish() =>
            _voice.Noise(TrollVoice.Line.Swing, _tip != null ? _tip.position : transform.position + transform.forward + Vector3.up * 1.4f, 0.5f);

        /// <summary>The body meets the floor: a softer, heavier thud, a little earth and a light shake.</summary>
        private void Fall()
        {
            var feet = transform.position + Vector3.up * 0.12f;
            var at = _head != null ? _head.position : feet;
            at.y = feet.y;
            var middle = Vector3.Lerp(feet, at, 0.5f);
            _voice.Noise(TrollVoice.Line.Fall, middle, 0.7f);
            Shake(0.18f, middle);
            Raise(middle, Vector3.ProjectOnPlane(at - middle, Vector3.up) * 0.9f, 0.85f, 6);
            // The other of the den walks round it while it lies there.
            _brain.LiesAt = middle;
            _brain.LiesOver = 1.3f * _visual.localScale.y;
        }

        /// <summary>
        /// Turning to dust: ash rises from one end of the body to the other while it burns away, and what it leaves is
        /// on the ground before the last of it is gone.
        /// </summary>
        private void Crumble()
        {
            var dust = Mathf.Clamp01((_deadFor - RestSeconds) / DustSeconds);
            var due = Mathf.Min(AshPuffs, Mathf.FloorToInt(dust / 0.85f * AshPuffs) + 1);
            for (; _ashes < due; _ashes++)
            {
                // Chest, head, hips, a hand, a foot, and round again by the other side.
                var part = _ashes % 5;
                var bone = part == 0 ? _chest : part == 1 ? _head : part == 2 ? _hips : _limbs[(part == 3 ? 2 : 0) + _ashes / 5 % 2];
                if (bone == null) continue;
                Dust(bone.position + Vector3.up * 0.1f, 1.2f, 9, true);
            }

            if (dust >= SpoilsAt) Pay();
        }

        /// <summary>The camera feels it less with every metre between the hero and the blow.</summary>
        private void Shake(float amount, Vector3 at)
        {
            if (_brain.Target != null) GameFeel.AddTrauma(amount * Mathf.Clamp01(1f - Vector3.Distance(_brain.Target.position, at) / 14f));
        }

        /// <summary>Dust and pebbles thrown up from the floor under a point, in the light that floor has.</summary>
        private void Raise(Vector3 at, Vector3 along, float force, int stones)
        {
            if (_brain.IsFar) return;
            if (Ground(at, transform.position.y, out var floor)) at.y = floor;
            var day = Mathf.Lerp(0.18f, 1f, Mathf.Clamp01(Shader.GetGlobalVector(SunDirId).y * 4f));
            Color light = new Color(day, day, day), cave = CaveWorld.Current != null ? CaveWorld.Current.Glow(at + Vector3.up * 0.4f) : light;
            GroundBlow.Strike(at, along, Color.Lerp(light, cave, Indoors.Cover(at + Vector3.up * 0.5f)), force, stones);
        }

        /// <summary>
        /// Earth raised from the floor. The particles are unlit and follow the sun, which is right under the sky; under
        /// the rock they keep the dim tone of the cave at any hour instead of shining at noon.
        /// </summary>
        private static void Dust(Vector3 at, float size, int count, bool ash = false)
        {
            var day = Mathf.Lerp(0.18f, 1f, Mathf.Clamp01(Shader.GetGlobalVector(SunDirId).y * 4f));
            var k = Mathf.Lerp(1f, 0.32f / day, Indoors.Cover(at + Vector3.up * 0.5f));
            // Ash is darker and warmer than the earth of the floor.
            var tint = ash ? new Color(0.50f, 0.37f, 0.31f, 0.6f) : new Color(0.56f, 0.52f, 0.46f, 0.6f);
            LooseProps.Puff(at, new Color(tint.r * k, tint.g * k, tint.b * k, tint.a), size, count);
        }

        /// <summary>Not the body itself, nor another creature or the hero: rock, floor, the stones of a fire.</summary>
        private bool Solid(Collider hit) =>
            !(hit is CharacterController) && !hit.transform.IsChildOf(transform) && hit.GetComponentInParent<EnemyBrain>() == null;

        /// <summary>The height of the floor under a point, looked for from a little above <paramref name="level"/>.</summary>
        private bool Ground(Vector3 at, float level, out float ground)
        {
            ground = level;
            var count = Physics.RaycastNonAlloc(new Vector3(at.x, level + 1.5f, at.z), Vector3.down, Swept, 3.5f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            var found = false;
            for (var i = 0; i < count; i++)
            {
                if (!Solid(Swept[i].collider) || found && Swept[i].point.y <= ground) continue;
                ground = Swept[i].point.y;
                found = true;
            }

            return found;
        }

        /// <summary>
        /// It falls on its back. With rock where the back would come down it turns as it sinks and falls to the side
        /// that is free: the least turn that finds room, none where straight back is clear (degrees).
        /// </summary>
        private float FreeFall()
        {
            float best = 0f, room = -1f;
            foreach (var turn in FallTurns)
            {
                var free = FallRoom(transform.position, transform.rotation, turn);
                if (free >= FallLength) return turn;
                if (free <= room + 0.25f) continue;
                room = free;
                best = turn;
            }

            return best;
        }

        /// <summary>At the foot of a wall, where the floor climbs, the last steps take it down to where a body can lie flat.</summary>
        private Vector3 Downhill()
        {
            const float round = 0.6f, gentle = 0.22f, most = 0.75f;
            var at = transform.position;
            var climb = Vector3.zero;
            for (var i = 0; i < 8; i++)
            {
                var way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (Ground(at + way * round, at.y, out var there)) climb += way * (Mathf.Clamp(there - at.y, -0.6f, 0.6f) / (4f * round));
            }

            var steep = climb.magnitude;
            if (steep <= gentle) return Vector3.zero;
            var down = -climb / steep;
            var far = Mathf.Min(most, (steep - gentle) * 2f);
            var size = _visual.localScale.y;
            var count = Physics.SphereCastNonAlloc(at + Vector3.up * (0.85f * size), FallWidth * size, down, Swept, far, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (Solid(Swept[i].collider)) far = Mathf.Min(far, Swept[i].distance);
            return down * far;
        }

        /// <summary>How far behind it the floor is free of rock for a body lying on its back, were it turned this much (m).</summary>
        private float FallRoom(Vector3 feet, Quaternion facing, float turn)
        {
            var size = _visual.localScale.y;
            var back = Quaternion.Euler(0f, turn, 0f) * (facing * Vector3.back);
            var count = Physics.SphereCastNonAlloc(feet + Vector3.up * (0.85f * size), FallWidth * size, back, Swept, FallLength * size,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var free = FallLength * size;
            for (var i = 0; i < count; i++)
                if (Solid(Swept[i].collider)) free = Mathf.Min(free, Swept[i].distance);
            // Nor over the other, if it already lies there.
            foreach (var ally in EnemyBrain.Active)
            {
                if (ally == _brain || ally == null || ally.LiesOver <= 0f) continue;
                var to = Level(ally.LiesAt - feet);
                var along = Mathf.Clamp(Vector3.Dot(to, back), 0f, FallLength * size);
                if ((to - back * along).magnitude < ally.LiesOver + 0.35f * size) free = Mathf.Min(free, Mathf.Max(0f, along - ally.LiesOver));
            }

            return free / size;
        }

        /// <summary>
        /// The body lies on the floor it fell on instead of sinking into it or hanging over it. Turned to the side that
        /// was free, it leans with the ground under its head, chest, hips, hands and feet, and is raised until none of
        /// its heavy parts is under the floor.
        /// </summary>
        private void SettleCorpse(float dt)
        {
            // Sinking, it comes round to where there is room to fall; once down it turns no more.
            if (_deadFor < _fallAt) _fallTurn = Mathf.MoveTowards(_fallTurn, _fallYaw, FallTurn * dt);
            var upright = transform.rotation * Quaternion.Euler(0f, _fallTurn, 0f);
            var feet = transform.position + _fallSlide * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, _fallAt, _deadFor));
            var size = _visual.localScale.y;
            // Where each part would be over level ground at its feet, the ground really under it there, and the room
            // the part keeps over the floor in the pose of this frame.
            float sw = 0f, sx = 0f, sz = 0f, sy = 0f, sxx = 0f, szz = 0f, sxz = 0f, sxy = 0f, szy = 0f;
            var parts = 0;
            for (var i = 0; i < 7; i++)
            {
                var bone = i == 0 ? _head : i == 1 ? _chest : i == 2 ? _hips : _limbs[i - 3];
                if (bone == null) continue;
                var offset = upright * (_visual.InverseTransformPoint(bone.position) * size);
                if (!Ground(feet + offset, feet.y, out var ground)) continue;
                float x = offset.x, z = offset.z, y = ground - feet.y, weight = i < 3 ? 2f : 1f;
                Lie[parts] = new Vector4(x, y, z, offset.y);
                Heavy[parts++] = i < 3;
                sw += weight;
                sx += weight * x;
                sz += weight * z;
                sy += weight * y;
                sxx += weight * x * x;
                szz += weight * z * z;
                sxz += weight * x * z;
                sxy += weight * x * y;
                szy += weight * z * y;
            }

            // The plane that passes nearest the ground under all of them. Standing, the parts are one above the other
            // and say nothing of the slope: a little stiffness keeps it level until they spread out.
            var wanted = Vector3.up;
            if (parts >= 3)
            {
                const float stiff = 0.6f;
                float a11 = sxx + stiff, a12 = sxz, a13 = sx, a22 = szz + stiff, a23 = sz, a33 = sw;
                var det = a11 * (a22 * a33 - a23 * a23) - a12 * (a12 * a33 - a23 * a13) + a13 * (a12 * a23 - a22 * a13);
                if (Mathf.Abs(det) > 0.00001f)
                {
                    var a = (sxy * (a22 * a33 - a23 * a23) - a12 * (szy * a33 - a23 * sy) + a13 * (szy * a23 - a22 * sy)) / det;
                    var b = (a11 * (szy * a33 - a23 * sy) - sxy * (a12 * a33 - a23 * a13) + a13 * (a12 * sy - szy * a13)) / det;
                    var slope = new Vector2(a, b);
                    var most = Mathf.Tan(MostLean * Mathf.Deg2Rad);
                    if (slope.magnitude > most) slope = slope.normalized * most;
                    wanted = new Vector3(-slope.x, 1f, -slope.y).normalized;
                }
            }

            var ease = 1f - Mathf.Exp(-6f * dt);
            _lieNormal = Vector3.Slerp(_lieNormal, wanted, ease).normalized;
            var lean = Quaternion.FromToRotation(Vector3.up, _lieNormal);
            // Leaning like that, how much each part still has to come up for the floor not to be inside it. The head,
            // the chest and the hips decide; a hand or a foot over a stone lifts the body only a little.
            float raise = -0.4f, light = -0.4f;
            for (var i = 0; i < parts; i++)
            {
                var need = Lie[i].y + Lie[i].w - (lean * new Vector3(Lie[i].x, Lie[i].w, Lie[i].z)).y;
                if (Heavy[i]) raise = Mathf.Max(raise, need);
                else light = Mathf.Max(light, need);
            }

            if (parts > 0) _lieRaise = Mathf.Lerp(_lieRaise, Mathf.Clamp(Mathf.Max(raise, Mathf.Min(light, 0.15f)), -0.4f, MostRaise), ease);
            var k = Mathf.SmoothStep(0f, 1f, _deadFor / 0.6f);
            _visual.rotation = Quaternion.Slerp(_sitLean * upright, lean * upright, k);
            _visual.position = feet + Vector3.up * Mathf.Lerp(_sitRaise, _lieRaise, k);
        }

        private void LateUpdate()
        {
            if (_brain == null) return;
            // The life bar and the warnings hang over the head wherever the body takes it: sitting, bent under a blow,
            // leaning back to roar. They follow it without jumping; set down somewhere else, they are simply there.
            var bar = BarWanted();
            _barAt = (bar - _barAt).sqrMagnitude > 9f ? bar : Vector3.Lerp(_barAt, bar, 1f - Mathf.Exp(-BarEager * Time.deltaTime));
            if (_clubStays && _model.gameObject.activeSelf) KeepClub();
            // Between two steps the pose stands: turning the head again would add up.
            if (_head == null || !_model.gameObject.activeSelf || !_brain.Beat(out var beat)) return;
            Sit(beat);
            Stand(beat);
            SetClub(beat);
            Loll(beat);
            // The eyes lead: the head turns to the target while it walks, waits or catches its breath after a blow, and
            // lets go while the club is coming, while it gets up and during the roar.
            float yaw = 0f, pitch = 0f;
            var free = _brain.IsAware && !_brain.Health.IsDead && !_brain.IsStunned && !_brain.IsWindingUp && !_brain.IsWaking && !Held.HasValue &&
                       _shot != Motion.Notice && _shot != Motion.Wake;
            if (free && _brain.Target != null)
            {
                var local = transform.InverseTransformPoint(_brain.Target.position + Vector3.up * 1.35f) - transform.InverseTransformPoint(_head.position);
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -50f, 50f);
                // It is tall: the hero is below its eyes, and it looks down at him.
                pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -20f, 30f);
            }

            var ease = 1f - Mathf.Exp(-7f * beat);
            _look = Mathf.Lerp(_look, yaw, ease);
            _tilt = Mathf.Lerp(_tilt, pitch, ease);
            if (Mathf.Abs(_look) + Mathf.Abs(_tilt) < 0.05f) return;
            _head.rotation = Quaternion.AngleAxis(_look, transform.up) * Quaternion.AngleAxis(_tilt, transform.right) * _head.rotation;
        }

        /// <summary>How thick the head of the club is around its point, and from how high over the floor it is drawn to it (m).</summary>
        private const float ClubThick = 0.17f, ClubNear = 0.34f, ClubFar = 0.62f;
        private static readonly float[] ClubTurns = { 0f, 20f, -20f, 40f, -40f, 65f, -65f, 90f, -90f, 125f, -125f };
        private float _clubTurn, _clubWants, _seat;
        private Quaternion _sitLean = Quaternion.identity;
        private float _sitRaise, _sitFloor;
        private Vector3 _fallSlide;

        /// <summary>
        /// Sitting, it leans with the ground it sits on: seat, thighs and crossed feet all rest on it, instead of the feet
        /// hanging where the floor falls away. Back to upright as it gets on its feet.
        /// </summary>
        private void Sit(float beat)
        {
            if (_deadFor >= 0f || Held.HasValue) return;
            var share = Mathf.SmoothStep(0f, 1f, _seat);
            if (share <= 0f)
            {
                if (_sitFloor == 0f && _sitRaise == 0f && _sitLean == Quaternion.identity) return;
                _sitLean = Quaternion.identity;
                _sitRaise = _sitFloor = 0f;
                _visual.localRotation = Quaternion.identity;
                _visual.localPosition = Vector3.zero;
                return;
            }

            var size = _visual.localScale.y;
            var at = transform.position;
            Vector3 ahead = transform.forward, side = transform.right;
            Vector3 seat = at - ahead * (0.58f * size), feet = at + ahead * (0.24f * size), middle = at - ahead * (0.10f * size);
            if (!Ground(seat, at.y, out var back) || !Ground(feet, at.y, out var front) ||
                !Ground(middle + side * (0.42f * size), at.y, out var right) || !Ground(middle - side * (0.42f * size), at.y, out var left)) return;
            var most = Mathf.Tan(15f * Mathf.Deg2Rad);
            float along = Mathf.Clamp((front - back) / (0.82f * size), -most, most), across = Mathf.Clamp((right - left) / (0.84f * size), -most, most);
            var lean = Quaternion.FromToRotation(Vector3.up, (Vector3.up - ahead * along - side * across).normalized);
            _sitLean = Quaternion.Slerp(Quaternion.identity, lean, share);
            _sitFloor = (back - at.y) * share;
            _sitRaise = (back - at.y + along * 0.58f * size) * share;
            _visual.rotation = _sitLean * transform.rotation;
            _visual.position = at + Vector3.up * _sitRaise;
        }

        /// <summary>
        /// What the clips cannot know of the club: where the floor is when the blow from above lands, and what is beside
        /// the dead when it falls from the hand. It turns about the grip.
        /// </summary>
        private void SetClub(float beat)
        {
            if (_club == null || _tip == null || _brain.IsFar) return;
            var grip = _club.position;
            var way = _tip.position - grip;
            var size = _visual.localScale.y;
            if (_deadFor < 0f)
            {
                _clubTurn = _clubWants = 0f;
                var smash = _shot == Motion.Smash || Held.HasValue && Held.Value.motion == Motion.Smash ? _weights[(int)Motion.Smash] : 0f;
                var now = _times[(int)Motion.Smash];
                if (smash <= 0f || now < Contact - 0.10f || now > Contact + 0.9f || !Ground(_tip.position, transform.position.y, out var floor)) return;
                var over = _tip.position.y - floor;
                var drawn = smash * Mathf.InverseLerp(Contact - 0.10f, Contact, now) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ClubFar * size, ClubNear * size, over));
                var flat = new Vector3(way.x, 0f, way.z);
                if (drawn <= 0f || flat.sqrMagnitude < 0.04f) return;
                var angle = Mathf.Clamp((over - ClubThick * size) / way.magnitude * Mathf.Rad2Deg, -14f, 14f) * drawn;
                _club.rotation = Quaternion.AngleAxis(angle, Vector3.Cross(flat, Vector3.down)) * _club.rotation;
                return;
            }

            if (_clubStays) return;
            if (!FreeClub(grip, way, _clubWants, size))
                foreach (var turn in ClubTurns)
                    if (FreeClub(grip, way, turn, size))
                    {
                        _clubWants = turn;
                        break;
                    }

            // It swings aside while it falls. On the floor it no longer moves.
            if (_deadFor < _fallAt + 0.5f) _clubTurn = Mathf.MoveTowards(_clubTurn, _clubWants, 260f * beat);
            if (Mathf.Abs(_clubTurn) > 0.1f) _club.rotation = Quaternion.AngleAxis(_clubTurn, Vector3.up) * _club.rotation;
        }

        /// <summary>Turned so much about the grip, the club meets no rock and none of its own that lies there.</summary>
        private bool FreeClub(Vector3 grip, Vector3 way, float turn, float size)
        {
            way = Quaternion.AngleAxis(turn, Vector3.up) * Level(way);
            var length = way.magnitude;
            if (length < 0.1f) return true;
            way /= length;
            var from = grip + Vector3.up * (0.30f * size);
            var count = Physics.SphereCastNonAlloc(from, 0.10f * size, way, Swept, length + 0.25f * size, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
                if (Swept[i].distance > 0f && Swept[i].normal.y < 0.6f && Solid(Swept[i].collider)) return false;
            foreach (var ally in EnemyBrain.Active)
            {
                if (ally == _brain || ally == null || ally.LiesOver <= 0f) continue;
                var to = Level(ally.LiesAt - grip);
                if ((to - way * Mathf.Clamp(Vector3.Dot(to, way), 0f, length)).magnitude < ally.LiesOver * 0.75f) return false;
            }

            return true;
        }

        private static Vector3 Level(Vector3 way) => new Vector3(way.x, 0f, way.z);

        /// <summary>How far above the floor of the body the ground under a foot is (m): the captures measure the feet from there.</summary>
        internal float FootRise(int foot) => _feet?.Rise(foot) ?? 0f;

        /// <summary>The feet stay where they take the ground while the body goes and turns over them, on its feet and seen from near.</summary>
        private void Stand(float beat)
        {
            if (_feet == null) return;
            var seated = _weights[(int)Motion.Sleep] + _weights[(int)Motion.Wake] + _weights[(int)Motion.Death];
            if (Held.HasValue || _brain.IsFar)
            {
                _feet.Forget();
                // Shown in a pose, it stands at once on the ground that is there.
                if (Held.HasValue && seated < 0.4f) _feet.Hold(10f, 0f, 0f, true, false);
                return;
            }

            var free = !_shot.HasValue && _speed < 0.12f && _spin < 10f && _weights[(int)Motion.Walk] + _weights[(int)Motion.Run] < 0.12f;
            _feet.Hold(beat, _turn, 0.6f / Mathf.Max(_rate, 0.5f), _deadFor < 0f && seated < 0.4f, free);
            if (_feet.Landed < 0) return;
            _voice.Noise(TrollVoice.Line.Step, transform.position, 0.16f);
        }

        /// <summary>
        /// Two that sleep by one fire do not hang their heads alike: once the second is down, its head sinks to the other
        /// side, and comes up with the first jolt of waking, or of a blow.
        /// </summary>
        private void Loll(float beat)
        {
            if (!LeftHanded || _neck == null) return;
            var sunk = _weights[(int)Motion.Sleep] > 0.7f && _shot != Motion.Wake && !_brain.Health.IsDead;
            _loll = Mathf.MoveTowards(_loll, sunk ? 1f : 0f, beat / (sunk ? LollSeconds : LollLeaves));
            if (_loll <= 0f) return;
            var share = Mathf.SmoothStep(0f, 1f, _loll);
            Quaternion facing = transform.rotation, back = Quaternion.Inverse(facing), head = _head.rotation;
            _neck.rotation = facing * Quaternion.Slerp(Quaternion.identity, LollNeck, share) * back * _neck.rotation;
            // The head hangs from the neck: where it ends up is told apart from what the neck just did to it.
            _head.rotation = facing * Quaternion.Slerp(Quaternion.identity, LollHead, share) * back * head;
        }
    }
}
