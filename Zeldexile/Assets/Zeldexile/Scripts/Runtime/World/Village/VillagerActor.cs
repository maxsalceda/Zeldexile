using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>A post in the world: the floor under it, where to look and the height of the seat (0 on foot).</summary>
    internal readonly struct Spot
    {
        internal readonly Vector3 At;
        internal readonly float Yaw, Seat;
        internal readonly House House;
        internal readonly Color Quilt;
        internal readonly float Half;

        internal Spot(Vector3 at, float yaw, float seat, House house, Color quilt = default, float half = 0f)
        {
            Quilt = quilt;
            Half = half;
            At = at;
            Yaw = yaw;
            Seat = seat;
            House = house;
        }
    }

    /// <summary>
    /// The body of a villager. <see cref="VillageLife"/> says which post is wanted; the actor gets up, walks there on the
    /// navigation mesh, sits or lies down and does the duty. One Playables graph mixes the fifteen shared clips on the
    /// humanoid skeleton; hips follow the real height of each seat and the feet stay on the floor.
    /// </summary>
    [DefaultExecutionOrder(45)]
    public sealed partial class VillagerActor : Interactable
    {
        internal enum Motion { Wave, Walk, Weed, Drink, Pick, Nod, Run, Sleep, Listen, Explain, Stir, Idle, Talk, Sit, Sweep }
        internal enum Phase { Settled, Rising, Walking, Settling }

        private static readonly string[] Files =
            { "acena", "andar", "arranca", "bebe", "colher", "concorda", "correr", "dorme", "escuta", "explica", "mexer", "parado", "prosa", "sentado", "varrer" };
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];

        /// <summary>Ground covered by one cycle of the clips on the body they were made for, whose hips are 0.962 m high.</summary>
        /// <summary>The quilt over it, while it sleeps.</summary>
        internal Transform Cover => _tool != null && _toolKind == CampCraft.Prop.Quilt ? _tool.transform : null;
        private const float WalkCycle = 1.42f, RunCycle = 2.62f, ClipHips = 0.962f;

        private static readonly int Dye = Shader.PropertyToID("_Dye");

        internal VillagerDefinition Definition { get; private set; }
        internal Phase Step { get; private set; }
        internal Post Goal { get; private set; }
        internal Spot At { get; private set; }
        /// <summary>Knows the hero by sight; a blood moon takes it away from the counted.</summary>
        internal bool Met, Forgot;
        /// <summary>Too far from the hero to be simulated: stands at the post of the hour, unseen.</summary>
        internal bool Dormant { get; private set; }
        internal bool IsSleeping => Goal != null && Goal.Duty == Duty.Sleep && Step == Phase.Settled;
        internal bool IsTalking => _listener != null;
        /// <summary>0..1 how much the mouth works: a line is being said.</summary>
        internal float Speech { get; set; }
        /// <summary>The neighbour this one is chatting with, and whose turn it is.</summary>
        internal VillagerActor Partner;
        internal bool Speaker;
        internal Transform Head => _head;
        /// <summary>Where the face points.</summary>
        internal Quaternion Facing => _head.rotation * _front;
        internal bool Shown => _shown;
        internal NavMeshAgent Walker => _agent;
        /// <summary>Metres per second: children run about, rain hurries everybody, danger makes them run.</summary>
        internal float Pace => Haste >= 2 ? Mathf.Max(1.9f, Definition.Pace * 2.1f) : Goal != null && Goal.Duty == Duty.Play ? 2.35f : Haste == 1 ? Mathf.Max(1.45f, Definition.Pace * 1.4f) : Definition.Pace;
        /// <summary>0 at ease, 1 out of the rain, 2 away from danger.</summary>
        internal int Haste;
        /// <summary>Trips given up because no way was found; the tests expect none.</summary>
        internal int Lost { get; private set; }

        private VillagePaths _paths;
        private NavMeshAgent _agent;
        private Transform _body, _hips, _neck, _head, _handL, _handR, _armR;
        private readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        private Animator _animator;
        private SkinnedMeshRenderer _near;
        private readonly List<Renderer> _skins = new List<Renderer>();
        private Material _paint;
        /// <summary>Whoever stands on a base body: its pieces, and the muscles under them. Null on the ones sculpted in one piece.</summary>
        private HumanBase _base;
        internal HumanBase Base => _base;
        /// <summary>Thickness of the soles worn: the body stands that much above the ground.</summary>
        private float _sole;
        private static readonly int PortraitRight = Shader.PropertyToID("_PortraitRight");
        private static readonly int PortraitFront = Shader.PropertyToID("_PortraitFront");
        private static readonly int CutLight = Shader.PropertyToID("_CutLight");
        private bool _drawnLight;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private VillagerVoice _voice;
        private VillagerFace _face;
        private Quaternion _front;
        private readonly float[] _weightRates = new float[Files.Length];
        private float _chat, _spoke = -9f;
        private bool _noticed;
        private Transform _listener;
        private float _scale, _ankle, _stride, _speed, _phase, _fade = 0.25f, _seated, _lift, _floor, _look;
        private Quaternion _gaze = Quaternion.identity;
        private Vector3 _from, _to;
        private float _fromYaw, _toYaw, _travel, _travelTime, _stuck, _waveUntil, _waveDay = -99f;
        private bool _shown = true, _snap = true;
        /// <summary>Unseen, the pose stands still while the post may change; seen again it jumps, and the height of the body must go with it.</summary>
        private int _regained;
        /// <summary>The seat under the body: the old one until it stands up.</summary>
        private float _seatTop, _cushion;
        private RestSpot _bed;
        private Transform _tool;
        private CampCraft.Prop _toolKind;
        private float _toolSize;
        /// <summary>The quilt in its place, and the copy of it that is on its way.</summary>
        private Mesh _lain, _drawn;
        private (Vector3 at, Quaternion turn) _covered;
        private Vector3 _toolAxis = Vector3.up;
        internal Transform Hero;

        public override string Prompt => Veiled ? $"{Definition.Name} está trocando de roupa" : IsSleeping ? $"{Definition.Name} está dormindo" : $"Conversar com {Definition.Name}";
        public override void Interact(PlayerCharacter player) => VillageLife.Current?.Meet(this, player);

        internal override bool ByAim => true;

        /// <summary>The body as it is posed now, on foot, seated or lying down: from the feet to the hips and to the top of the head.</summary>
        internal override float Miss(Ray sight, out float depth)
        {
            const float girth = 0.28f;
            var feet = (_foot[0].position + _foot[1].position) * 0.5f;
            var hips = _hips.position;
            var legs = SightGap(sight, feet, hips, out var low);
            var trunk = SightGap(sight, hips, _head.position + (_head.position - _neck.position).normalized * 0.12f, out var high);
            depth = trunk <= legs ? high : low;
            return Mathf.Max(0f, Mathf.Min(legs, trunk) - girth);
        }

        /// <summary>Shortest distance between the line of sight and the segment a-b.</summary>
        private static float SightGap(Ray sight, Vector3 a, Vector3 b, out float depth)
        {
            Vector3 along = b - a, from = a - sight.origin;
            float length = Mathf.Max(along.sqrMagnitude, 0.0001f), lean = Vector3.Dot(sight.direction, along);
            float ahead = Vector3.Dot(sight.direction, from), side = Vector3.Dot(along, from);
            var spread = length - lean * lean;
            var k = spread > 0.0001f ? Mathf.Clamp01((lean * ahead - side) / spread) : 0f;
            var point = a + along * k;
            depth = Mathf.Max(0f, Vector3.Dot(point - sight.origin, sight.direction));
            return Vector3.Distance(point, sight.GetPoint(depth));
        }

        // ------------------------------------------------------------------------------------------------ building

        internal static VillagerActor Build(VillagerDefinition who, VillagePaths paths, Transform root)
        {
            const string folder = "Models/Skinned/Moradores/";
            var prefab = Resources.Load<GameObject>(folder + who.Body);
            if (prefab == null) { Debug.LogError("Morador sem corpo: " + who.Body); return null; }
            // On a base body the face is another file, and the rig's json is the one of the heroes: that of the fingers has a name of its own.
            var face = who.Look != null ? who.Look.Face ?? who.Body : who.Body;
            var go = new GameObject(who.Name) { layer = 2 };
            go.SetActive(false);
            go.transform.SetParent(root, false);
            // The muscles and the half joints are read at the origin, facing +Z.
            if (who.Look != null) go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var actor = go.AddComponent<VillagerActor>();
            actor.Setup(who, paths, Instantiate(prefab, go.transform, false), Resources.Load<Texture2D>(folder + face + "_cor"), Resources.Load<TextAsset>(folder + face + "_rosto"), Resources.Load<TextAsset>(folder + who.Body + "_mao"), Resources.Load<TextAsset>(folder + who.Body + (who.Look != null ? "_juntas" : "_rig")));
            go.SetActive(true);
            return actor;
        }

        private void Setup(VillagerDefinition who, VillagePaths paths, GameObject body, Texture2D colours, TextAsset face, TextAsset hands, TextAsset rig)
        {
            Definition = who;
            _paths = paths;
            Range = 2.5f;
            _body = body.transform;
            body.name = "Corpo";
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            _paint = new Material(Shader.Find("Zeldexile/Villager")) { name = who.Name, mainTexture = colours };
            if (who.Dye != null) _paint.SetColor(Dye, new Color(who.Dye[0], who.Dye[1], who.Dye[2], 1f));

            // The shapes of light and shade drawn for the face, for whoever has them.
            var drawn = Resources.Load<Texture2D>("Models/Skinned/Moradores/" + (who.Look != null ? who.Look.Face ?? who.Body : who.Body) + "_luz");
            _drawnLight = drawn != null;
            if (_drawnLight) _paint.SetTexture(CutLight, drawn);

            if (who.Look != null)
            {
                _base = new HumanBase(body, who.Look, who.Name, _paint);
                if (_base.Rig == null) return;
                _near = _base.Head;
                _levels = _base.Distances;
                _skins.AddRange(_base.Skins);
                // What was worked out on the spot is written by hand from here on: the soles are added wherever the body is placed.
                _sole = _base.Rig.Sole;
                _body.localPosition = Vector3.zero;
            }

            var lods = new Renderer[3];
            foreach (var skin in _base != null ? new SkinnedMeshRenderer[0] : body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.sharedMaterial = _paint;
                var box = skin.localBounds;
                box.Expand(box.size.magnitude * 0.7f);
                skin.localBounds = box;
                var level = skin.name.EndsWith("_lod2") ? 2 : skin.name.EndsWith("_lod1") ? 1 : 0;
                lods[level] = skin;
                if (level == 0) _near = skin;
                _skins.Add(skin);
            }
            if (lods[0] != null && lods[1] != null && lods[2] != null)
            {
                var group = body.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(0.105f, new[] { lods[0] }), new LOD(0.040f, new[] { lods[1] }), new LOD(0.004f, new[] { lods[2] }) });
                group.localReferencePoint = new Vector3(0f, 0.85f, 0f);
                group.size = 1.75f;
                _levels = group;
            }

            _animator = body.GetComponent<Animator>();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform Bone(HumanBodyBones bone) => _animator.GetBoneTransform(bone);
            _hips = Bone(HumanBodyBones.Hips);
            _neck = Bone(HumanBodyBones.Neck);
            _head = Bone(HumanBodyBones.Head);
            _handL = Bone(HumanBodyBones.LeftHand);
            _handR = Bone(HumanBodyBones.RightHand);
            _armR = Bone(HumanBodyBones.RightLowerArm);
            _thigh[0] = Bone(HumanBodyBones.LeftUpperLeg);
            _thigh[1] = Bone(HumanBodyBones.RightUpperLeg);
            _shin[0] = Bone(HumanBodyBones.LeftLowerLeg);
            _shin[1] = Bone(HumanBodyBones.RightLowerLeg);
            _foot[0] = Bone(HumanBodyBones.LeftFoot);
            _foot[1] = Bone(HumanBodyBones.RightFoot);
            _scale = (_hips.position.y - _body.position.y) / ClipHips;
            _ankle = _foot[0].position.y - _body.position.y + _sole;
            _stride = _scale;
            Shoe(0, Bone(HumanBodyBones.LeftToes));
            Shoe(1, Bone(HumanBodyBones.RightToes));

            _graph = PlayableGraph.Create(who.Name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (Clips[i] == null) LoadClips();
                if (Clips[i] == null) { Debug.LogError("Morador: clipe ausente " + Files[i]); continue; }
                _inputs[i] = AnimationClipPlayable.Create(_graph, Clips[i]);
                _inputs[i].SetApplyFootIK(true);
                _inputs[i].SetSpeed(0);
                _graph.Connect(_inputs[i], 0, _mixer, i);
            }
            AnimationPlayableOutput.Create(_graph, "Corpo", _animator).SetSourcePlayable(_mixer);
            _graph.Play();

            var dice = new System.Random(who.Id.GetHashCode() & 0xffff);
            for (var i = 0; i < _times.Length; i++) _times[i] = (float)dice.NextDouble() * (Clips[i] != null ? Clips[i].length : 1f);
            // Still in the pose of the model, which looks straight ahead.
            _front = Quaternion.Inverse(_head.rotation) * transform.rotation;
            _face = new VillagerFace(_near, _paint, face != null ? face.text : null, who.Cheer, who.Voice);
            // The bare base has none on purpose: it is what a person is made on, not a person.
            if (!_face.Ready && (who.Look == null || who.Look.Face != null)) Debug.LogError("Morador sem rosto: " + (who.Look?.Face ?? who.Body));
            Learn();
            SetHands(hands, rig);
            HangArms();
            _weights[(int)Motion.Idle] = 1f;
            _voice = new VillagerVoice(gameObject, who.Voice);
            Wardrobe(colours);

            var solid = gameObject.AddComponent<CapsuleCollider>();
            solid.radius = 0.25f;
            solid.height = 1.66f * _scale;
            solid.center = Vector3.up * solid.height * 0.5f;
            var still = gameObject.AddComponent<Rigidbody>();
            still.isKinematic = true;
            still.useGravity = false;
            _solid = solid;

            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.enabled = false;
            _agent.agentTypeID = paths.Agent;
            _agent.radius = VillagePaths.Radius;
            _agent.height = VillagePaths.Tall;
            _agent.speed = who.Pace;
            _agent.acceleration = 5f;
            _agent.angularSpeed = 0f;
            _agent.updateRotation = false;
            _agent.autoBraking = true;
            _agent.stoppingDistance = 0.04f;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            _agent.avoidancePriority = 30 + dice.Next(40);
            _agent.autoTraverseOffMeshLink = false;
        }

        private CapsuleCollider _solid;

        private static void LoadClips()
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Moradores/clipes_moradores"))
            {
                var i = Array.IndexOf(Files, clip.name);
                if (i >= 0) Clips[i] = clip;
            }
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_paint != null) Destroy(_paint);
            _base?.Drop();
            if (_rackPaint != null) Destroy(_rackPaint);
        }

        // ------------------------------------------------------------------------------------------------ orders

        /// <summary>Sends the villager to a post on foot. Nothing happens when that is already the goal.</summary>
        internal void Send(Post post, Spot spot, int haste)
        {
            Haste = haste;
            if (ReferenceEquals(post, Goal)) return;
            Resettle();
            // Already on the bed: from there to sleep there is nothing to walk.
            if (post.Duty == Duty.Sleep && Abiding && _perch.Any && _perch.Bed && _seated > 0f && Goal.U == post.U && Goal.V == post.V && (Step == Phase.Settled || Step == Phase.Settling))
            {
                Goal = post;
                At = spot;
                if (Step == Phase.Settled) { Step = Phase.Settling; _travel = 1f; }
                return;
            }
            if (!_paths.ReadyAt(transform.position) || !_paths.SameGround(transform.position, spot.At))
            {
                // Nothing to walk on yet: the change waits, unless nobody is looking.
                if (Unseen) Put(post, spot);
                return;
            }

            Goal = post;
            At = spot;
            FreeBed();
            if (Step == Phase.Walking)
            {
                Depart();
                return;
            }

            if (Step == Phase.Rising) return;
            // Up from the chair, the bed or the corner behind the counter, to the nearest place one can walk from.
            _paths.Nearest(transform.position, out var door);
            if (_joints != null && _perch.Any) _paths.Nearest(_perch.Stance, out door);
            Glide(door, Heading(door - transform.position, transform.eulerAngles.y), Phase.Rising);
        }

        /// <summary>Stands the villager at a post at once.</summary>
        internal void Put(Post post, Spot spot)
        {
            Goal = post;
            At = spot;
            FreeBed();
            _agent.enabled = false;
            transform.SetPositionAndRotation(spot.At, Quaternion.Euler(0f, spot.Yaw, 0f));
            _coast = _coastRate = Vector3.zero;
            _floor = spot.At.y;
            _speed = 0f;
            _snap = true;
            _seated = spot.Seat > 0f ? 1f : 0f;
            _abed = _joints != null && spot.Seat > 0f && post.Duty == Duty.Sleep ? 1f : 0f;
            _cross = _joints != null && post.Duty == Duty.Cross ? 1f : 0f;
            _stow = _abed;
            _shelved = false;
            if (_tool != null) DropTool();
            TakeSeat();
            if (Abiding && _perch.Bed) Rest();
            Settle();
        }

        /// <summary>Asleep far from the hero, awake again when he comes near.</summary>
        internal void Rest(bool dormant)
        {
            if (Dormant == dormant) return;
            Dormant = dormant;
            _agent.enabled = false;
            _solid.enabled = !dormant;
            _animator.enabled = !dormant;
            Unwatched = _held = false;
            if (dormant) _graph.Stop();
            else _graph.Play();
            Show(!dormant);
            if (_tool != null) _tool.gameObject.SetActive(!dormant);
            RestHands(dormant);
        }

        /// <summary>At the post and out of sight: the pose stands still, and goes on from there when somebody looks again.</summary>
        internal bool Unwatched { get; private set; }
        /// <summary>The ring of the anvil is heard from behind; it stops when nobody could hear it.</summary>
        internal float Earshot => _ring != null ? _ring.maxDistance : 9f;
        internal bool MayStandStill => Step == Phase.Settled && !_snap && _regained == 0 && _listener == null && !Changing && Haste == 0;

        internal void StandStill(bool on, bool far)
        {
            if (_joints != null) _joints.Far = far;
            if (Unwatched == on || Dormant) return;
            Unwatched = on;
            _held = false;
            _animator.enabled = !on;
            if (on && _breath != null) { var puff = _breath.emission; puff.rateOverTime = 0f; }
        }

        /// <summary>
        /// Somebody at work far away is a few pixels tall: the pose is made that many times a second, and holds in between.
        /// The ones close by, and whoever walks, move on every frame.
        /// </summary>
        internal void KeepPace(float away) => _beat = away < 28f ? 0f : away < 55f ? 1f / 60f : away < 110f ? 1f / 30f : 1f / 15f;

        private float _beat, _late;
        private bool _held;
        /// <summary>The time since the pose was last made: that of the frame, or of the few it held for.</summary>
        private float _dt = 1f / 60f;

        private bool Holds()
        {
            _late += Time.deltaTime;
            var holds = _beat > 0f && _late + Time.deltaTime * 0.5f < _beat && MayStandStill;
            if (_held != holds) _animator.enabled = !(_held = holds);
            if (holds) return true;
            _dt = Mathf.Max(Time.deltaTime, Mathf.Min(_late, 0.1f));
            _late = 0f;
            return false;
        }

        /// <summary>Turns to the hero and listens, or goes back to work.</summary>
        internal void Attend(Transform hero)
        {
            _listener = hero;
            _stays = hero != null && _joints != null && Step == Phase.Settled && _craft == Duty.Brew && _free >= 1f && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, Heading(hero.position - transform.position, 0f))) < 78f;
            Speech = 0f;
            _waveUntil = 0f;
            if (hero != null && _agent.enabled) _agent.isStopped = true;
            else if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = false;
        }

        internal void Murmur() => _voice.Murmur();

        private Vector3 _coast, _coastRate;

        private void Glide(Vector3 to, float yaw, Phase phase)
        {
            _coast = Vector3.zero;
            _coastRate = _joints != null && Step == Phase.Walking && phase == Phase.Settling ? Flat(_agent.velocity) : Vector3.zero;
            Step = phase;
            _from = transform.position;
            _to = to;
            _fromYaw = transform.eulerAngles.y;
            _toYaw = yaw;
            _travel = 0f;
            var distance = Vector3.Distance(_from, _to);
            _travelTime = 0.12f + distance / Mathf.Max(0.7f, Mathf.Min(Pace, 1.3f)) + (_seated > 0.4f || At.Seat > 0f && phase == Phase.Settling ? 0.45f : 0f);
            // A body does not turn like a top.
            if (_joints != null) _travelTime = Mathf.Max(_travelTime, Mathf.Abs(Mathf.DeltaAngle(_fromYaw, _toYaw)) / 105f + 0.20f, distance / Mathf.Max(0.35f, 0.65f * Pace)) * Slow;
            _agent.enabled = false;
        }

        private void TakeSeat()
        {
            _perch = _joints != null ? PerchOf(At, Goal.Duty) : default;
            if (At.Seat <= 0f) return;
            _seatTop = At.Seat;
            // The hip joint of somebody seated is a hand above the seat; of somebody lying down, above the mattress.
            _cushion = (Goal.Duty == Duty.Sleep ? 0.105f : 0.088f) * _scale;
        }

        private static float Heading(Vector3 along, float otherwise)
        {
            along.y = 0f;
            return along.sqrMagnitude < 0.02f ? otherwise : Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
        }

        private void Depart()
        {
            Step = Phase.Walking;
            _stuck = 0f;
            _course = Vector3.zero;
            _agent.enabled = true;
            _agent.speed = Pace;
            var door = DoorOf(At.At, At.Yaw, At.Seat, Goal.Duty);
            if (!_agent.isOnNavMesh || !_agent.SetDestination(door)) GiveUp("fora do chão");
            else _agent.isStopped = _listener != null;
        }

        private void GiveUp(string why)
        {
            Lost++;
            Debug.LogWarning($"Morador {Definition.Name} não achou caminho até {Goal.Key} ({why}).");
            Put(Goal, At);
        }

        private void Settle()
        {
            Step = Phase.Settled;
            if (Goal.Duty != Duty.Sleep || At.House == null) return;
            foreach (var bed in At.House.Beds)
                if ((bed.transform.position - At.At).sqrMagnitude < 1.2f) _bed = bed;
            if (_bed != null) _bed.Sleeper = Definition.Name;
        }

        private void FreeBed()
        {
            if (_bed != null) _bed.Sleeper = null;
            _bed = null;
        }

        /// <summary>The hero cannot see it happen.</summary>
        private bool Unseen
        {
            get
            {
                var cam = Camera.main;
                if (cam == null) return true;
                var to = transform.position + Vector3.up - cam.transform.position;
                return to.sqrMagnitude > 60f * 60f || Vector3.Dot(to, cam.transform.forward) < 0f;
            }
        }

        // ------------------------------------------------------------------------------------------------ each frame

        private void Update()
        {
            if (Dormant || Unwatched || Goal == null || !_graph.IsValid() || Holds()) return;
            var dt = _dt;
            if (_coastRate == Vector3.zero) Move(dt);
            else
            {
                // Who arrives does not stop dead: the pace of the walk runs out while the last steps begin.
                transform.position -= _coast;
                Move(dt);
                _coast = Fade(_coast, ref _coastRate, 0.32f, Mathf.Max(dt, 1e-4f));
                if (Step == Phase.Walking || _coastRate.sqrMagnitude < 1e-6f && _coast.sqrMagnitude < 1e-8f) _coast = _coastRate = Vector3.zero;
                transform.position += _coast;
            }
            Animate(dt);
            Greet();
            Change(dt);
        }

        private void Move(float dt)
        {
            Resettle();
            switch (Step)
            {
                case Phase.Rising:
                case Phase.Settling:
                {
                    if (_listener != null && Step == Phase.Rising && _seated < 0.1f) break;
                    // First the tools go down.
                    if (_craft.HasValue && Step == Phase.Rising) { _speed = 0f; break; }
                    if (_joints != null && _perch.Any)
                    {
                        var there = Shift(dt);
                        _floor = transform.position.y;
                        if (!there) break;
                        if (Step == Phase.Rising) { _perch = default; Depart(); }
                        else Settle();
                        break;
                    }
                    _travel += dt / _travelTime;
                    var t = Mathf.SmoothStep(0f, 1f, _travel);
                    var about = Mathf.SmoothStep(0f, 1f, _travel * 1.5f);
                    if (_joints != null) t = about = Rise(_travel, 0f, 1f);
                    transform.SetPositionAndRotation(Vector3.Lerp(_from, _to, t), Quaternion.Euler(0f, Mathf.LerpAngle(_fromYaw, _toYaw, about), 0f));
                    _floor = transform.position.y;
                    _speed = Mathf.Lerp(_speed, _seated > 0.3f ? 0f : Vector3.Distance(_from, _to) / _travelTime * Mathf.Sin(Mathf.Clamp01(_travel) * Mathf.PI), 1f - Mathf.Exp(-10f * dt));
                    if (_travel < 1f) break;
                    if (Step == Phase.Rising) Depart();
                    else Settle();
                    break;
                }
                case Phase.Walking: Walk(dt); break;
                default:
                    _speed = Mathf.MoveTowards(_speed, 0f, dt * 6f);
                    // On foot, turns to whoever talks; from a chair only the head turns.
                    var wanted = !Abiding || !_perch.Bed ? At.Yaw : Goal.Duty == Duty.Cross ? _perch.NestYaw : _perch.Yaw;
                    if (_listener != null && !Rooted) wanted = Heading(_listener.position - transform.position, wanted);
                    else if (Partner != null) wanted = Heading(Partner.transform.position - transform.position, wanted);
                    Turn(wanted, dt, 200f);
                    break;
            }
        }

        private void Walk(float dt)
        {
            if (!_agent.enabled || !_agent.isOnNavMesh) { GiveUp("saiu do chão"); return; }
            var going = _agent.velocity;
            going.y = 0f;
            _speed = Mathf.Lerp(_speed, going.magnitude, 1f - Mathf.Exp(-12f * dt));
            if (_listener != null)
            {
                _agent.isStopped = true;
                Turn(Heading(_listener.position - transform.position, transform.eulerAngles.y), dt, 260f);
                return;
            }

            if (_agent.pathPending) return;
            if (_agent.pathStatus != NavMeshPathStatus.PathComplete && _agent.remainingDistance < 0.4f) { GiveUp("caminho cortado"); return; }
            // Turning on the spot the agent hardly moves and its course comes and goes: the last one good stays.
            var course = _agent.desiredVelocity;
            if (course.sqrMagnitude < 0.0009f) course = _agent.steeringTarget - transform.position;
            course.y = 0f;
            if (course.sqrMagnitude > 0.0009f) _course = course.normalized;
            var yaw = Heading(_course, transform.eulerAngles.y);
            var off = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw));
            // Nobody turns or goes faster than the feet can follow.
            var lag = Mathf.InverseLerp(0.15f, 0.32f, _trail);
            Turn(yaw, dt, Mathf.Lerp(150f, 420f, off / 90f), Mathf.Lerp(190f, 70f, lag));
            // Nobody walks sideways: the feet wait for the body to turn.
            _agent.speed = Pace * (_joints != null ? Mathf.Lerp(1f, 0.08f, Mathf.InverseLerp(18f, 75f, off)) * Mathf.Lerp(1f, 0.25f, lag) : Mathf.Lerp(1f, 0.12f, Mathf.InverseLerp(35f, 110f, off)));
            _stuck = _speed < 0.08f ? _stuck + dt : 0f;
            var left = _agent.remainingDistance;
            if (left <= 0.12f || left < 0.9f && _stuck > 1.5f)
            {
                Glide(At.At, At.Yaw, Phase.Settling);
                TakeSeat();
                if (_joints != null && _perch.Any) { _seated = _abed = _cross = _wait = _stow = 0f; _travelTime = Stows ? Gait(Shelf, ShelfYaw) : Gait(_perch.Stance, _perch.Yaw); }
                return;
            }
            if (_stuck > 4f && _stuck - dt <= 4f) _agent.SetDestination(_agent.destination);
            if (_stuck > 15f) GiveUp("parado no caminho");
        }

        private Vector3 _course;

        private void Turn(float yaw, float dt, float rate, float most = 190f)
        {
            var now = transform.eulerAngles.y;
            if (_joints != null)
            {
                transform.rotation = Quaternion.Euler(0f, Mathf.SmoothDampAngle(now, yaw, ref _turnRate, Step == Phase.Walking ? 0.16f : 0.30f, Mathf.Min(rate, Step == Phase.Walking ? most : 115f), Mathf.Max(dt, 1e-4f)), 0f);
                return;
            }
            var next = Mathf.MoveTowardsAngle(now, Mathf.LerpAngle(now, yaw, 1f - Mathf.Exp(-7f * dt)), rate * dt);
            transform.rotation = Quaternion.Euler(0f, next, 0f);
        }

        private Motion Wanted(out float fade)
        {
            fade = 0.24f;
            if (Step != Phase.Settled || Goal == null)
            {
                fade = _seated > 0.35f || Step == Phase.Settling && At.Seat > 0f ? 0.42f : 0.24f;
                if (Step == Phase.Settling && At.Seat > 0f && _joints == null && _travel > 0.30f) return Goal.Duty == Duty.Sleep ? Motion.Sleep : Goal.Duty == Duty.Drink ? Motion.Drink : Motion.Sit;
                return Motion.Idle;
            }

            if (Goal.Duty == Duty.Sleep) return Motion.Sleep;
            if (_listener != null)
            {
                fade = 0.32f;
                if (At.Seat > 0f) return Motion.Sit;
                // Between two sentences the hands do not fall.
                if (Speech > 0f) _spoke = Time.time;
                return Speech > 0f || _joints != null && Time.time - _spoke < 1.1f ? Motion.Explain : Motion.Listen;
            }

            if (Time.time < _waveUntil) return Motion.Wave;
            switch (Goal.Duty)
            {
                case Duty.Chat: return Partner == null ? Motion.Idle : Speaker ? Motion.Talk : Motion.Nod;
                case Duty.Sit: case Duty.Muse: case Duty.Cross: return Motion.Sit;
                case Duty.Smoke: case Duty.Lick: case Duty.Fan: return At.Seat > 0f ? Motion.Sit : Motion.Idle;
                case Duty.Drink: return At.Seat > 0f ? Motion.Drink : Motion.Idle;
                case Duty.Stir: return Motion.Stir;
                case Duty.Sweep: return Motion.Sweep;
                case Duty.Pick: return Motion.Pick;
                case Duty.Weed: return Motion.Weed;
                default: return Motion.Idle;
            }
        }

        private void Animate(float dt)
        {
            Span<float> goal = stackalloc float[Files.Length];
            var wanted = Wanted(out var fade);
            var walk = WalkCycle * _stride / Clips[(int)Motion.Walk].length;
            var move = wanted == Motion.Idle && (_joints == null || Step == Phase.Walking) ? Mathf.Clamp01(_speed / (walk * 0.55f)) : 0f;
            var run = Mathf.InverseLerp(walk * 1.25f, walk * 1.75f, _speed);
            goal[(int)wanted] = 1f - move;
            // They hold things while they talk: half the gesture is enough.
            if (_joints != null && wanted == Motion.Explain) { goal[(int)Motion.Explain] = 0.60f; goal[(int)Motion.Listen] = 0.40f; }
            goal[(int)Motion.Walk] += move * (1f - run);
            goal[(int)Motion.Run] += move * run;
            _phase = Mathf.Repeat(_phase + _speed * dt / (Mathf.Lerp(WalkCycle, RunCycle, run) * _stride), 1f);
            _fade = Mathf.MoveTowards(_fade, fade, dt);
            var step = _snap ? 1f : 1f - Mathf.Exp(-dt * 2.6f / _fade);
            var total = 0f;
            var folding = Folding;
            if (folding) { Fold(dt); foreach (var w in _weights) total += w; }
            else
            for (var i = 0; i < _weights.Length; i++)
            {
                // A change of pose starts from rest and ends at rest.
                if (_joints != null && !_snap) _weights[i] = Mathf.Max(0f, Mathf.SmoothDamp(_weights[i], goal[i], ref _weightRates[i], (i == (int)Motion.Walk ? 0.45f : 0.62f) * _fade + 0.06f, 20f, Mathf.Max(dt, 1e-4f)));
                else _weights[i] = Mathf.Lerp(_weights[i], goal[i], step);
                if (_weights[i] < 0.003f && goal[i] <= 0f) _weights[i] = _weightRates[i] = 0f;
                total += _weights[i];
            }

            for (var i = 0; i < _weights.Length; i++)
            {
                if (!_inputs[i].IsValid()) continue;
                _mixer.SetInputWeight(i, _weights[i] / Mathf.Max(0.0001f, total));
                if (_weights[i] <= 0f) continue;
                var length = Clips[i].length;
                _times[i] = i == (int)Motion.Walk || i == (int)Motion.Run ? _phase * length : Still((Motion)i, length, Mathf.Repeat(_times[i] + dt * Tempo((Motion)i), length));
                _inputs[i].SetTime(_times[i]);
            }

            if (_joints != null)
            {
                if (_snap) _seated = At.Seat > 0f ? 1f : 0f;
                return;
            }
            var sitting = At.Seat > 0f && (Step == Phase.Settled || Step == Phase.Settling && _travel > 0.30f) ? 1f : 0f;
            _seated = _snap ? sitting : Mathf.MoveTowards(_seated, sitting, dt * 1.9f);
        }

        // Older people move a little slower; nobody sweeps in a hurry.
        private float Tempo(Motion motion) => motion == Motion.Sleep ? 0.55f : motion == Motion.Sweep || motion == Motion.Weed ? 0.86f : 0.94f;

        internal VillagerFace Face => _face;

        /// <summary>A mood that passes over the face.</summary>
        internal void Feel(Mood mood, float seconds) => _face.Feel(mood, seconds);

        /// <summary>A look for whoever comes near and, once in a while, a wave.</summary>
        private void Greet()
        {
            if (Hero != null && _listener == null && !IsSleeping)
            {
                var away = (Hero.position - transform.position).sqrMagnitude;
                if (away > 64f) _noticed = false;
                else if (away < 18f && !_noticed && Haste < 2 && Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, Heading(Hero.position - transform.position, 0f))) < 80f)
                {
                    _noticed = true;
                    Feel(Definition.Cheer > 0.45f ? Mood.Joy : Definition.Cheer < -0.2f ? Mood.Stern : Mood.Warm, 1.9f);
                }
            }

            if (Hero == null || _listener != null || Step != Phase.Settled || At.Seat > 0f || Goal.Duty != Duty.Stand && Goal.Duty != Duty.Chat) return;
            var clock = Atmosphere.AtmosphereController.Current;
            if (clock == null || clock.Clock.TotalHours - _waveDay < 6f) return;
            var to = Hero.position - transform.position;
            var distance = to.magnitude;
            if (distance > 8f || distance < 3f || Vector3.Dot(to / distance, transform.forward) < 0.35f) return;
            _waveDay = (float)clock.Clock.TotalHours;
            _times[(int)Motion.Wave] = 0f;
            _waveUntil = Time.time + Clips[(int)Motion.Wave].length * 0.9f;
            Feel(Mood.Joy, 2.4f);
        }

        /// <summary>The face over the finished pose: work, danger, a chat, and eyes that go where the head cannot.</summary>
        private void Express(float dt)
        {
            var settled = Step == Phase.Settled;
            var duty = settled ? Goal.Duty : Duty.Stand;
            if (Haste >= 2) _face.Work(Mood.Fear, 0.9f);
            else if (Haste == 1 && At.House == null) _face.Work(Mood.Strain, 0.8f);
            // A stern man listens and answers sternly.
            else if (_listener != null && _joints != null && Definition.Cheer < -0.2f) _face.Work(Mood.Stern, 0.35f);
            else if (_listener != null) _face.Work(Mood.Warm, 0.35f + 0.25f * Mathf.Clamp01(Definition.Cheer));
            else if (duty == Duty.Sweep || duty == Duty.Pick || duty == Duty.Weed || duty == Duty.Stir) _face.Work(Mood.Strain, 0.6f);
            else if (duty == Duty.Smith) _face.Work(Mood.Strain, 0.55f);
            else if (duty == Duty.Brew) _face.Work(Mood.Think, 0.35f);
            else if (duty == Duty.Smoke || duty == Duty.Fan || duty == Duty.Braid) _face.Work(Mood.Warm, 0.55f);
            else if (duty == Duty.Play || duty == Duty.Lick) _face.Work(Mood.Joy, 0.55f);
            else if (duty == Duty.Drink) _face.Work(Mood.Warm, 0.6f);
            else if (duty == Duty.Muse) _face.Work(Mood.Think, 0.45f);
            else if (duty == Duty.Cross) _face.Work(Mood.Joy, 0.30f);
            else _face.Work(Mood.Calm, 0f);

            var chatting = _listener == null && Partner != null && settled;
            if (chatting && (_chat -= dt) < 0f)
            {
                _chat = UnityEngine.Random.Range(2.2f, 4.6f);
                var dice = UnityEngine.Random.value;
                if (Speaker) Feel(dice < 0.35f ? Mood.Joy : dice < 0.55f ? Mood.Think : dice < 0.7f ? Mood.Worry : dice < 0.8f ? Mood.Surprise : Mood.Warm, UnityEngine.Random.Range(1.2f, 2.4f));
                else Feel(dice < 0.22f ? Mood.Laugh : dice < 0.55f ? Mood.Warm : dice < 0.7f ? Mood.Surprise : dice < 0.82f ? Mood.Think : Mood.Joy, UnityEngine.Random.Range(1.0f, 2.0f));
            }

            var talk = Mathf.Max(Speech, chatting && Speaker ? 0.8f : _murmur);
            _murmur = 0f;
            _face.Act(_mouth.Open, _mouth.Pout, _mouth.Suck, _mouth.CheekL, _mouth.CheekR, _mouth.Squint, _mouth.Smile, _mouth.Stem, _mouth.Effort, _mouth.Sweet, _mouth.Wide);
            _face.Tick(dt, IsSleeping, _mouth.Full > 0.1f ? 0f : talk, _watched.HasValue ? Sight(_watched.Value) : null, _look > 0.3f || _work.HasValue);
        }

        internal void UpdatePortraitLight()
        {
            if (!_drawnLight) return;
            var facing = Facing;
            var right = facing * Vector3.right;
            _paint.SetVector(PortraitFront, facing * Vector3.forward);
            _paint.SetVector(PortraitRight, new Vector4(right.x, right.y, right.z, 1f));
        }

        /// <summary>The eyes of whoever is looked at.</summary>
        private Vector3? _watched;

        // ------------------------------------------------------------------------------------------------ after the pose

        private void LateUpdate()
        {
            if (Dormant || Unwatched || _held || Goal == null) return;
            var dt = _dt;
            var root = transform.position;
            if (Step == Phase.Walking && _shown)
            {
                // The boards of a step, the threshold and the earth, not the mesh of the paths.
                if (Physics.Raycast(root + Vector3.up * 0.75f, Vector3.down, out var hit, 1.7f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    _floor = Mathf.Lerp(_floor, hit.point.y, Mathf.Abs(_floor - hit.point.y) > 0.8f ? 1f : 1f - Mathf.Exp(-14f * dt));
            }

            var drop = _floor - root.y;
            var hips = _hips.position.y - _body.position.y + _sole;
            if (_regained > 0) _regained--;
            var lift = (_seatTop + (_joints != null ? Mathf.Lerp(0.088f, 0.105f, _abed) * _scale : _cushion) - hips) * (_joints != null ? Glided(_seated) : _seated);
            _lift = _snap || _joints != null || _regained > 0 ? lift : Mathf.Lerp(_lift, lift, 1f - Mathf.Exp(-9f * dt));
            _body.localPosition = new Vector3(0f, drop + _lift + _sole, _joints != null ? BedShift(_scale) * Rise(_abed, 0.10f, 1f) : Goal.Duty == Duty.Sleep ? BedShift(_scale) * _seated : 0f);
            if ((_seated > 0.05f || _lift < -0.015f) && (_joints != null || Goal.Duty != Duty.Sleep))
                for (var i = 0; i < 2; i++) Plant(i, root.y + drop);
            else if (_seated <= 0.05f) Slope(dt);
            Straighten();
            Sit();
            Life(dt);
            SwingArms(dt);
            Gaze(dt);
            Hands(dt);
            Express(dt);
            if (_joints != null) _joints.Sheet = _perch.Any && _perch.Bed && (_seated > 0.05f || _abed > 0f) ? _floor + _seatTop + 0.014f : (float?)null;
            _joints?.Solve(dt, _snap);
            UpdatePortraitLight();
            Hat();
            Carry(dt);
            Stature = (_hips.position.y - _floor, Mathf.Min(_foot[0].position.y - _under[0] * _slope, _foot[1].position.y - _under[1] * _slope) - _floor);
            _snap = false;
        }

        /// <summary>How far from the middle of the bed the hips lie: the head on the pillow, the feet inside the board.</summary>
        internal static float BedShift(float scale) => Mathf.Min(0.90f - 0.98f * scale, 0.66f * scale - 0.75f);

        /// <summary>Seen from close by, each foot follows the ground under it: slopes, steps and roots.</summary>
        private void Slope(float dt)
        {
            var cam = Camera.main;
            var want = _shown && !(Goal.Duty == Duty.Weed && Step == Phase.Settled) && cam != null && (cam.transform.position - transform.position).sqrMagnitude < 17f * 17f;
            _slope = _snap ? (want ? 1f : 0f) : Mathf.MoveTowards(_slope, want ? 1f : 0f, dt * 3f);
            if (_slope <= 0f) { _under[0] = _under[1] = 0f; return; }
            for (var i = 0; i < 2; i++)
            {
                var p = _foot[i].position;
                var rise = 0f;
                if (Physics.Raycast(new Vector3(p.x, _floor + 0.5f, p.z), Vector3.down, out var hit, 1f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    rise = Mathf.Clamp(hit.point.y - _floor, -0.30f, 0.30f);
                    _tread[i] = Vector3.Slerp(_tread[i], hit.normal.y > 0.6f ? hit.normal : Vector3.up, _snap ? 1f : 1f - Mathf.Exp(-12f * dt));
                }
                _under[i] = _snap ? rise : Mathf.Lerp(_under[i], rise, 1f - Mathf.Exp(-16f * dt));
            }

            // The hips go down with the lower foot; the other knee bends.
            var sink = Mathf.Min(0f, Mathf.Min(_under[0], _under[1])) * _slope;
            _body.localPosition += Vector3.up * sink;
            for (var i = 0; i < 2; i++)
            {
                var goal = _foot[i].position;
                goal.y += _under[i] * _slope - sink;
                Reach(i, goal, Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, _tread[i]), 0.75f * _slope) * _foot[i].rotation);
            }
        }

        private readonly float[] _under = new float[2];
        private readonly Vector3[] _tread = { Vector3.up, Vector3.up };
        private float _slope;

        /// <summary>Bends the leg so the foot of somebody seated rests on the floor instead of going through it.</summary>
        private void Plant(int side, float floor)
        {
            var goal = _foot[side].position;
            var turn = _foot[side].rotation;
            var lying = 0.055f * _scale;
            if (_joints != null && _perch.Any && _perch.Bed && _abed > 0f)
            {
                // Getting in and out, the whole sole goes over the quilt, not only the ankle: toes that hang come up as the foot nears the edge.
                var on = Rise(_abed, 0f, 0.12f) * (1f - Rise(_abed, 0.80f, 0.99f));
                Vector3 heel = turn * _heel[side], ball = turn * _ball[side], fore = ball - heel;
                var hangs = Mathf.Asin(Mathf.Clamp(-fore.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (hangs > 0f)
                {
                    turn = Quaternion.AngleAxis(-hangs * on * Aboard(goal), Vector3.Cross(Vector3.up, fore).normalized) * turn;
                    heel = turn * _heel[side];
                    ball = turn * _ball[side];
                }
                var tip = ball + (ball - heel).normalized * (0.045f * _scale);
                lying = Mathf.Lerp(lying, Mathf.Max(lying, 0.014f - Mathf.Min(heel.y, Mathf.Min(ball.y, tip.y))), on);
            }
            var least = Under(goal, floor, lying);
            // The soles of whoever sits are on the ground, if the leg is long enough.
            if (goal.y >= least)
            {
                if (_joints == null) return;
                var leg = Vector3.Distance(_thigh[side].position, _shin[side].position) + Vector3.Distance(_shin[side].position, goal);
                goal.y = Mathf.Lerp(goal.y, least, Mathf.InverseLerp(1.02f, 0.92f, (_thigh[side].position.y - least) / leg) * (1f - Rise(_abed, 0f, 0.25f)) * (1f - Rise(_cross, 0f, 0.25f)) * Mathf.Clamp01(_seated * 8f));
            }
            // Asleep the legs lie as the pose has them: the mattress takes over little by little, or they would jump at the first move.
            else goal.y = Mathf.Lerp(least, goal.y, _joints != null ? Rise(_abed, 0.80f, 1f) : 0f);
            Reach(side, goal, turn);
        }

        /// <summary>How far a point is inside the mattress (m), and nothing for what hangs beside it.</summary>
        private float Sunk(Vector3 p)
        {
            var depth = _floor + _seatTop + 0.014f - p.y;
            if (depth <= 0f) return 0f;
            var at = Quaternion.Inverse(Quaternion.Euler(0f, _perch.LieYaw, 0f)) * (p - _perch.Lie);
            return depth * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_perch.Half + 0.10f, _perch.Half + 0.02f, Mathf.Abs(at.x))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.14f, depth));
        }

        /// <summary>Takes a foot to a place and a turn with the knee and the hip.</summary>
        private void Reach(int side, Vector3 goal, Quaternion turn)
        {
            Transform thigh = _thigh[side], shin = _shin[side], foot = _foot[side];
            Vector3 a = thigh.position, b = shin.position, c = foot.position;
            float upper = (b - a).magnitude, lower = (c - b).magnitude, reach = Mathf.Clamp((goal - a).magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.004f);
            // A knee never locks: the last centimetres come slower and slower.
            const float soft = 0.014f;
            var whole = upper + lower - 0.003f;
            if (_joints != null && reach > whole - soft) reach = whole - soft * Mathf.Exp(-((goal - a).magnitude - whole + soft) / soft);
            // Opens or closes the knee to the new length, then swings the whole leg to the goal.
            var swivel = 0f;
            var hinge = Vector3.Cross(a - b, c - b);
            if (hinge.sqrMagnitude < 1e-7f) hinge = transform.right;
            var now = Vector3.Angle(a - b, c - b);
            if (_joints != null)
            {
                // The clip may bring the leg straight, or a hair past it: the knee still bends forwards, or up on a bed.
                var line = (c - a).normalized;
                var bend = Vector3.ProjectOnPlane(b - a, line);
                var pole = Vector3.ProjectOnPlane(Vector3.Lerp(transform.forward, transform.up, Mathf.Max(0.35f * _seated, _abed)), line).normalized;
                var ahead = Vector3.Dot(bend, pole);
                var own = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.010f, 0.045f, ahead / _scale));
                var knee = Vector3.Slerp(pole, ahead > 0f ? bend.normalized : pole, own);
                // The clip may throw the knee aside from one frame to the next; a hip takes its time.
                var out1 = Vector3.SignedAngle(pole, knee, line);
                _kneeOut[side] = _snap ? out1 : Mathf.SmoothDampAngle(_kneeOut[side], out1, ref _kneeRate[side], 0.055f, 260f, Mathf.Max(_dt, 1e-4f));
                swivel = Mathf.DeltaAngle(out1, _kneeOut[side]);
                hinge = Vector3.Cross(line, knee);
                now = Vector3.SignedAngle(a - b, c - b, hinge);
                if (now < 0f) now += 360f;
            }
            var want = Mathf.Acos(Mathf.Clamp((upper * upper + lower * lower - reach * reach) / (2f * upper * lower), -1f, 1f)) * Mathf.Rad2Deg;
            shin.rotation = Quaternion.AngleAxis(want - now, hinge.normalized) * shin.rotation;
            thigh.rotation = Quaternion.AngleAxis(swivel, goal - a) * Quaternion.FromToRotation(foot.position - a, goal - a) * thigh.rotation;
            if (_joints != null) { Unroll(side, Quaternion.AngleAxis(swivel, goal - a) * hinge); Untwist(side); }
            foot.rotation = turn;
        }

        private readonly float[] _kneeOut = new float[2], _kneeRate = new float[2];
        private readonly Vector3[] _thighSide = new Vector3[2];
        private readonly float[] _thighRoll = new float[2], _rollRate = new float[2];
        private readonly Quaternion[] _shinOwn = new Quaternion[2];
        private readonly float[] _shinTwist = new float[2], _twistRate = new float[2];

        /// <summary>
        /// The thigh turns around itself with the axis of its knee, as it must in a leg; what a clip adds to that comes slowly,
        /// never from one frame to the next. The shin stays where it is.
        /// </summary>
        private void Unroll(int side, Vector3 hinge)
        {
            Transform thigh = _thigh[side], shin = _shin[side];
            var along = (shin.position - thigh.position).normalized;
            Vector3 has = Vector3.ProjectOnPlane(thigh.rotation * _thighSide[side], along), wants = Vector3.ProjectOnPlane(hinge, along);
            if (has.sqrMagnitude < 1e-6f || wants.sqrMagnitude < 1e-6f) return;
            var roll = Vector3.SignedAngle(wants, has, along);
            if (_crossing)
            {
                // The second time round in a frame: the first has its own memory, which this must not touch, or the leg spins.
                var kept = shin.rotation;
                thigh.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(roll, _thighRoll[side] * (1f - _spread[side])), along) * thigh.rotation;
                shin.rotation = kept;
                return;
            }
            _thighRoll[side] = _snap ? roll : Mathf.SmoothDampAngle(_thighRoll[side], roll, ref _rollRate[side], 0.12f, 90f, Mathf.Max(_dt, 1e-4f));
            var lies = shin.rotation;
            thigh.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(roll, _thighRoll[side]), along) * thigh.rotation;
            shin.rotation = lies;
        }

        /// <summary>A clip may turn a shin around itself from one frame to the next; no knee does: it follows in its own time.</summary>
        private void Untwist(int side)
        {
            Transform shin = _shin[side], foot = _foot[side];
            var own = Quaternion.Inverse(_shinOwn[side]) * shin.localRotation;
            var axis = foot.localPosition.normalized;
            var now = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(own.x * axis.x + own.y * axis.y + own.z * axis.z, own.w) * Mathf.Rad2Deg);
            if (_crossing) { shin.rotation *= Quaternion.AngleAxis(_shinTwist[side] * (1f - _spread[side]) - now, axis); return; }
            if (_snap) _twistRate[side] = 0f;
            _shinTwist[side] = _snap ? now : Mathf.SmoothDampAngle(_shinTwist[side], now, ref _twistRate[side], 0.14f, 60f, Mathf.Max(_dt, 1e-4f));
            shin.rotation *= Quaternion.AngleAxis(_shinTwist[side] - now, axis);
        }

        /// <summary>The head follows the hero, or the neighbour, within what a neck can do.</summary>
        private void Gaze(float dt)
        {
            Transform target = null;
            var height = 1.45f;
            if (_listener != null && !IsSleeping) target = _listener;
            else if (Partner != null && Step == Phase.Settled) { target = Partner._head; height = 0f; }
            else if (Hero != null && !IsSleeping)
            {
                var busy = Goal.Duty == Duty.Sweep || Goal.Duty == Duty.Pick || Goal.Duty == Duty.Weed || Goal.Duty == Duty.Stir || Goal.Duty == Duty.Smith || Goal.Duty == Duty.Brew || Goal.Duty == Duty.Braid;
                if ((Hero.position - transform.position).sqrMagnitude < (busy ? 7f : 27f)) target = Hero;
            }

            // In a talk seen from close by the eyes meet the hero's halfway to the lens, as actors do, or the face goes in profile.
            var point = target != null ? target.position + Vector3.up * height : Vector3.zero;
            float raise = 0f, unturn = 0f;
            var clip = transform.InverseTransformDirection(Facing * Vector3.forward);
            if (target != null && target == _listener && PortraitShot.Sees(this, out var lens, out var near))
            {
                // Somebody behind the chair is out of reach of the neck: then the lens has it all.
                var hero = transform.InverseTransformDirection(point - _head.position);
                point = Vector3.Lerp(point, lens, near * Mathf.Lerp(0.55f, 0.9f, Mathf.InverseLerp(45f, 100f, Mathf.Abs(Mathf.Atan2(hero.x, hero.z) * Mathf.Rad2Deg))));
                // Whoever bends over a table or a drink lifts the face to answer.
                raise = near * 0.75f * Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(transform.InverseTransformDirection(Facing * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg, 0f, 45f);
                // And a clip that already looks aside must not add up with the turn, or the lens gets an ear.
                var aside = transform.InverseTransformDirection(Facing * Vector3.forward);
                var turned = Mathf.Atan2(aside.x, aside.z) * Mathf.Rad2Deg;
                unturn = -near * 1.15f * Mathf.Sign(turned) * Mathf.Clamp(Mathf.Abs(turned) - 8f, 0f, 60f);
            }

            // Whoever passes farther away gets a glance, not a turn of the head.
            var pull = 0f;
            var own = target == null && Attention(dt, out point, out pull);
            if (own) _watched = point;
            else _watched = target != null ? point + Vector3.up * (height > 0f ? 0.08f : 0.10f)
                : Hero != null && (Hero.position - transform.position).sqrMagnitude < 110f ? Hero.position + Vector3.up * 1.5f : (Vector3?)null;
            var gaze = Quaternion.identity;
            var weight = 0f;
            if (target != null || own)
            {
                var to = transform.InverseTransformDirection(point - (_joints != null ? _head.position + _head.rotation * _between : _head.position));
                var yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                var pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(yaw) < 105f)
                {
                    gaze = Quaternion.Euler(Mathf.Clamp(pitch, -22f, 24f) - raise, Mathf.Clamp(yaw, -62f, 62f) + unturn, 0f);
                    // The eyes do the rest: nobody turns the whole face to everything.
                    weight = own ? pull : _mouth.Full > 0.3f ? 0.30f : 0.85f;
                    if (_joints != null)
                    {
                        // The eyes never go to the corner and stay there: what is far aside takes the head along.
                        if (own && _mouth.Full <= 0.3f) weight = Mathf.Clamp(1f - 15f / Mathf.Max(15f, Mathf.Abs(yaw)), weight, 0.85f);
                        // Whoever is bent forward in a collar of iron gets the back up first, then the chin.
                        var bent = Plated ? -Mathf.Asin(Mathf.Clamp((Bib * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg - 24f : -90f;
                        gaze = Quaternion.Euler(Mathf.Max(Mathf.Clamp(pitch, -24f, 28f), bent), Mathf.Clamp(yaw, -64f, 64f), 0f);
                    }
                }
            }

            _look = Mathf.MoveTowards(_look, weight, dt * (_joints != null ? 1.1f : 2.2f));
            if (weight > 0f && _joints != null)
            {
                // A head has mass: it starts late, passes through a top speed and arrives softly.
                var goal = gaze.eulerAngles;
                var span = own ? 0.30f : 0.22f;
                _pitch = _snap ? Mathf.DeltaAngle(0f, goal.x) : Mathf.SmoothDampAngle(_pitch, Mathf.DeltaAngle(0f, goal.x), ref _pitchRate, span, 260f, Mathf.Max(dt, 1e-4f));
                _yaw = _snap ? Mathf.DeltaAngle(0f, goal.y) : Mathf.SmoothDampAngle(_yaw, Mathf.DeltaAngle(0f, goal.y), ref _yawRate, span, 260f, Mathf.Max(dt, 1e-4f));
            }
            else if (weight > 0f) _gaze = Quaternion.Slerp(_gaze, gaze, 1f - Mathf.Exp(-5f * dt));
            if (_look <= 0.001f) { _gaze = Quaternion.identity; return; }
            // What the clip already turned counts: the face goes to the place, not that much further. Looking aside tips it a little, too.
            if (_joints != null) _gaze = Quaternion.Euler(_pitch + Mathf.Asin(Mathf.Clamp(clip.y, -1f, 1f)) * Mathf.Rad2Deg, Mathf.DeltaAngle(Mathf.Atan2(clip.x, clip.z) * Mathf.Rad2Deg, _yaw), -0.08f * _yaw);
            // A turn over the pose of the clip, shared by neck and head.
            var turn = transform.rotation * Quaternion.Slerp(Quaternion.identity, _gaze, _look * 0.5f) * Quaternion.Inverse(transform.rotation);
            _neck.rotation = turn * _neck.rotation;
            _head.rotation = turn * _head.rotation;
        }

        // ------------------------------------------------------------------------------------------------ hands

        private void DropTool()
        {
            Destroy(_tool.gameObject);
            if (_drawn != null) Destroy(_drawn);
            (_tool, _lain, _drawn) = (null, null, null);
        }

        private void Carry(float dt)
        {
            CampCraft.Prop? wanted = null;
            if (Step == Phase.Settled && _listener == null)
                wanted = Goal.Duty switch { Duty.Sweep => CampCraft.Prop.Broom, Duty.Stir => CampCraft.Prop.Spoon, Duty.Drink => CampCraft.Prop.Mug, Duty.Sleep => CampCraft.Prop.Quilt, _ => (CampCraft.Prop?)null };
            if (_tool != null && (wanted == null || wanted != _toolKind))
            {
                _toolSize = Mathf.MoveTowards(_toolSize, 0f, dt * (_toolKind == CampCraft.Prop.Quilt ? 1.25f : 5f));
                if (_toolSize <= 0f) DropTool();
            }
            else if (wanted != null)
            {
                if (_tool == null)
                {
                    _toolKind = wanted.Value;
                    _tool = new GameObject(_toolKind.ToString()) { layer = 2 }.transform;
                    _tool.SetParent(transform, false);
                    _tool.gameObject.AddComponent<MeshFilter>().sharedMesh = _toolKind == CampCraft.Prop.Quilt ? CampCraft.SleepingQuilt(At.Quilt, At.Half, _scale, _joints == null ? 0 : _fan ? 2 : Definition.Id == "matinta" ? 1 : Definition.Id == "chiquinha" ? 3 : 0, _joints != null) : CampCraft.PropMesh(_toolKind);
                    var renderer = _tool.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = VillageLife.PropPaint;
                    renderer.forceRenderingOff = !_shown;
                    _toolSize = _snap ? 1f : 0f;
                    _toolAxis = Vector3.up;
                }
                _toolSize = Mathf.MoveTowards(_toolSize, 1f, dt * (_toolKind == CampCraft.Prop.Quilt ? 0.85f : 4f));
            }

            if (_tool == null) return;
            var palm = _handR.position + (_handR.position - _armR.position).normalized * (0.075f * _scale);
            switch (_toolKind)
            {
                case CampCraft.Prop.Broom:
                {
                    // The handle runs through both fists and the straw reaches the floor.
                    var left = _handL.position + (_handL.position - palm).normalized * 0.02f;
                    var (low, high) = left.y < palm.y ? (left, palm) : (palm, left);
                    var axis = (high - low).normalized;
                    axis = Vector3.Slerp(axis, Vector3.up, Mathf.InverseLerp(0.80f, 0.45f, axis.y));
                    _toolAxis = Vector3.Slerp(_toolAxis, axis, 1f - Mathf.Exp(-16f * dt)).normalized;
                    var reach = Mathf.Min((low.y - _floor) / Mathf.Max(0.35f, _toolAxis.y), 1.12f);
                    _tool.SetPositionAndRotation(low - _toolAxis * reach, Quaternion.FromToRotation(Vector3.up, _toolAxis));
                    break;
                }
                case CampCraft.Prop.Spoon:
                {
                    var axis = (transform.up * 0.86f - transform.forward * 0.50f).normalized;
                    _tool.SetPositionAndRotation(palm - axis * 0.46f, Quaternion.FromToRotation(Vector3.up, axis));
                    break;
                }
                case CampCraft.Prop.Quilt:
                    // Pulled up over the sleeper from the flat bed.
                    // It stays on its bed: in the morning his place is already the next one.
                    if (Goal.Duty == Duty.Sleep) _covered = (new Vector3(At.At.x, At.At.y + At.Seat, At.At.z), Quaternion.Euler(0f, At.Yaw, 0f));
                    _tool.SetPositionAndRotation(_covered.at, _covered.turn);
                    var cloth = _tool.GetComponent<MeshFilter>();
                    if (_lain == null) _lain = cloth.sharedMesh;
                    if (_toolSize >= 1f)
                    {
                        if (cloth.sharedMesh != _lain) cloth.sharedMesh = _lain;
                        return;
                    }
                    if (_drawn == null)
                    {
                        _drawn = Instantiate(_lain);
                        _drawn.MarkDynamic();
                    }
                    CampCraft.DrawQuilt(_lain, _drawn, 1f - Mathf.SmoothStep(0f, 1f, _toolSize));
                    cloth.sharedMesh = _drawn;
                    return;
                case CampCraft.Prop.Mug when _joints != null:
                    // Inside the closed hand, with its ear away from the palm.
                    _tool.SetPositionAndRotation(_right.Hand.position + _right.Hand.rotation * _right.Fist - _mug * Vector3.up * (0.056f * _toolSize), _mug * Quaternion.Euler(0f, 150f, 0f));
                    break;
                default:
                {
                    // Level on the way up, tipped at the mouth.
                    var sip = Mathf.InverseLerp(0.30f, 0.17f, Vector3.Distance(palm, _head.position + transform.forward * 0.09f + Vector3.up * 0.02f));
                    var turn = transform.rotation * Quaternion.Euler(-52f * sip, 0f, 0f);
                    _tool.SetPositionAndRotation(palm + transform.forward * 0.035f - turn * Vector3.up * 0.05f, turn);
                    break;
                }
            }
            _tool.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, _toolSize);
        }

        /// <summary>Behind walls nobody is drawn.</summary>
        internal void Show(bool visible)
        {
            if (_shown == visible) return;
            _shown = visible;
            _regained = visible ? 4 : 0;
            foreach (var skin in _skins) skin.forceRenderingOff = !visible;
            if (_tool != null) _tool.GetComponent<Renderer>().forceRenderingOff = !visible;
            ShowHands(visible);
            if (_base != null) _base.Rig.enabled = visible;
            _animator.cullingMode = visible ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullCompletely;
        }

        internal Motion Current
        {
            get
            {
                var best = 0;
                for (var i = 1; i < _weights.Length; i++) if (_weights[i] > _weights[best]) best = i;
                return (Motion)best;
            }
        }

        /// <summary>Height of the hips over the floor and of the lowest foot, for the captures and the tests.</summary>
        internal (float hips, float foot) Stature { get; private set; }
    }
}
