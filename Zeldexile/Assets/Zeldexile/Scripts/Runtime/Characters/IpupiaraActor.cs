using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World.Region;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Ipupiara: the model and rig of Tools/Ipupiara (148 bones: a tail of nine, fans, gills, lips, brows,
    /// tongue, sixteen toes with their claws and forty-six spikes that bristle), its seventeen hand-keyed clips mixed in one
    /// Playables graph and, over them, what no clip can know: the slope under it, where each paw finds the sand, what it looks
    /// at, the tail that trails behind every turn, the water that runs off it and the sand it carries up.
    /// It says where its teeth and its tail are; <see cref="IpupiaraMind"/> decides what they do.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed partial class IpupiaraActor : MonoBehaviour
    {
        public enum Motion { Idle, Walk, Run, TurnLeft, TurnRight, Swim, Roar, Dive, Burst, Breach, Bite, Lunge, Tail, TailTwice, Hurt, Stun, Death }

        private static readonly string[] Files =
        {
            "parado", "andar", "correr", "virar_E", "virar_D", "nadar", "rugir", "mergulhar", "irromper", "espetaculo",
            "mordida", "bote", "rabada", "rabada_dupla", "ferido", "tonto", "morrer"
        };

        private const float WalkCycle = IpupiaraFight.WalkSpeed * IpupiaraFight.WalkSeconds, RunCycle = IpupiaraFight.RunSpeed * IpupiaraFight.RunSeconds;
        /// <summary>How long the body lies there and how long it takes to become the sand it came out of (s).</summary>
        public const float RestSeconds = 7.2f, DustSeconds = 3.8f;
        /// <summary>What it leaves is on the ground when this much of it is sand.</summary>
        private const float SpoilsAt = 0.5f;
        private const float CalmEyes = 0.8f, FuriousEyes = 2.6f;

        private static readonly int Hurt = Shader.PropertyToID("_Hurt"), Burn = Shader.PropertyToID("_Burn"), Frost = Shader.PropertyToID("_Frost"),
            Dissolve = Shader.PropertyToID("_Dissolve"), Glow = Shader.PropertyToID("_Glow"), WetId = Shader.PropertyToID("_Wet"), SandId = Shader.PropertyToID("_Sand"), FloorId = Shader.PropertyToID("_Floor");
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];

        private EnemyBrain _brain;
        private RegionWorld _world;
        private Transform _visual, _model;
        private Material _hide;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private Motion? _shot, _hold;
        private float _fade = 0.2f, _speed, _phase, _turning, _flash, _burn, _frost, _deadFor = -1f, _eyes = CalmEyes;
        private bool _fell;
        private Action<Vector3> _lay;
        private IpupiaraVoice _voice;

        /// <summary>How fast it turns on the spot (degrees a second, positive to its right): the feet follow.</summary>
        public float Turning { get; set; }
        /// <summary>Speed of its blows; fury makes it faster.</summary>
        public float Tempo { get; set; } = 1f;
        /// <summary>What it looks at, or null for straight ahead.</summary>
        public Vector3? Regard { get; set; }
        /// <summary>0 with its feet on the ground, 1 hanging in the water (or in the sand it swims through).</summary>
        public float Afloat { get; set; }
        /// <summary>Its back up and its eyes lit, 0 to 1.</summary>
        public float Fury { get; set; }
        /// <summary>How wet it is and how much sand is on it, 0 to 1. Both leave by themselves.</summary>
        public float Wet { get; set; }
        public float Sand { get; set; }
        public bool IsDust => _deadFor >= RestSeconds + DustSeconds;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;
        internal IpupiaraVoice Voice => _voice;

        /// <summary>Out of sight when it waits in the deep or is all under the ground.</summary>
        public bool Shown
        {
            get => _model != null && _model.gameObject.activeSelf;
            set
            {
                if (_model == null || _model.gameObject.activeSelf == value) return;
                _model.gameObject.SetActive(value);
                if (value) Snap();
            }
        }

        public Motion Current
        {
            get
            {
                var best = 0;
                for (var i = 1; i < _weights.Length; i++) if (_weights[i] > _weights[best]) best = i;
                return (Motion)best;
            }
        }

        public static Motion For(DeepMove move) => Motion.Bite + (int)move;

        internal static IpupiaraActor Build(EnemyBrain brain, RegionWorld world)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/ipupiara");
            if (prefab == null) return null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var model = Instantiate(prefab, visual, false).transform;
            model.name = "ipupiara";
            var actor = brain.gameObject.AddComponent<IpupiaraActor>();
            actor.Setup(brain, world, visual, model);
            return actor;
        }

        private void Setup(EnemyBrain brain, RegionWorld world, Transform visual, Transform model)
        {
            _brain = brain;
            _world = world;
            _visual = visual;
            _model = model;
            _hide = new Material(Shader.Find("Zeldexile/Ipupiara")) { name = "Couro do Ipupiara", mainTexture = Resources.Load<Texture2D>("Models/Skinned/ipupiara_cor") };
            _hide.SetTexture("_BumpMap", Resources.Load<Texture2D>("Models/Skinned/ipupiara_normal"));
            Renderer near = null, mid = null, far = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = _hide;
                r.quality = SkinQuality.Bone4;
                r.skinnedMotionVectors = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.shadowCastingMode = ShadowCastingMode.Off;
                // It leaps and dives metres away from the box of the pose it was built in.
                var box = r.localBounds;
                box.Expand(box.size.magnitude * 1.2f);
                r.localBounds = box;
                if (r.name.EndsWith("_sombra"))
                {
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    r.receiveShadows = false;
                }
                else if (r.name.EndsWith("_lod")) mid = r;
                else if (r.name.EndsWith("_longe")) far = r;
                else near = r;
            }

            if (near != null && mid != null && far != null)
            {
                // The sculpture almost whole for as long as anyone can see its scales: some 35 m away at full quality.
                var lod = visual.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.52f, new[] { near }), new LOD(0.14f, new[] { mid }), new LOD(0.004f, new[] { far }) });
                lod.localReferencePoint = new Vector3(0f, 1.8f, 0f);
                lod.size = IpupiaraFight.Length;
            }
            else Debug.LogError("Ipupiara: malha ausente no modelo.");

            foreach (var t in model.GetComponentsInChildren<Transform>(true)) _bones[t.name] = t;
            // In the clip files the armature is the root, so their paths start at "raiz": the animator sits on it.
            if (!_bones.TryGetValue("ipupiara_rig", out var rig)) { Debug.LogError("Ipupiara: armadura ausente no modelo."); rig = model; }
            FindBody();
            if (model.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("Ipupiara");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (Clips[i] == null) Clips[i] = Load(Files[i]);
                if (Clips[i] == null) { Debug.LogError("Ipupiara: clipe ausente " + Files[i]); continue; }
                _inputs[i] = AnimationClipPlayable.Create(_graph, Clips[i]);
                _inputs[i].SetApplyFootIK(false);
                _inputs[i].SetSpeed(0);
                _graph.Connect(_inputs[i], 0, _mixer, i);
            }

            AnimationPlayableOutput.Create(_graph, "Corpo", animator).SetSourcePlayable(_mixer);
            _weights[0] = 1f;
            _mixer.SetInputWeight(0, 1f);
            _graph.Play();
            _voice = new IpupiaraVoice(gameObject);
            brain.CorpseSeconds = RestSeconds + DustSeconds;
            brain.BarAt = () => Shown ? _head.position + Vector3.up * 1.25f : brain.transform.position + Vector3.up * brain.BarHeight;
            brain.Spoils = lay => _lay = lay;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.LaidToRest += OnLaidToRest;
            brain.Revived += OnRevived;
        }

        private static AnimationClip Load(string name)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Animacoes/ipupiara_" + name))
                if (!clip.name.StartsWith("__preview")) return clip;
            return null;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_hide != null) Destroy(_hide);
            _voice?.Dispose();
        }

        // ---------------------------------------------------------------- what the mind asks for

        /// <summary>Plays a motion once, from its start. With no fade it cuts to it: the body was out of sight.</summary>
        public void Play(Motion motion, float fade)
        {
            _hold = null;
            _shot = motion;
            _times[(int)motion] = 0f;
            _fade = fade;
            if (fade <= 0f) Cut(motion);
            switch (motion)
            {
                case Motion.Roar: _voice.Say(IpupiaraVoice.Line.Roar, (IpupiaraFight.RoarAt - 0.12f) / Tempo); break;
                case Motion.Breach: _voice.Say(IpupiaraVoice.Line.Roar, (IpupiaraFight.BreachRoars - 0.1f) / Tempo); break;
                case Motion.Burst: _voice.Say(IpupiaraVoice.Line.Growl, 0f); break;
                case Motion.Bite: _voice.Say(IpupiaraVoice.Line.Growl, 0.2f / Tempo); break;
                case Motion.Lunge: _voice.Say(IpupiaraVoice.Line.Growl, 0.38f / Tempo); break;
                case Motion.Tail:
                case Motion.TailTwice: _voice.Say(IpupiaraVoice.Line.Hiss, 0.1f / Tempo); break;
            }
        }

        /// <summary>Keeps a motion until <see cref="Release"/>.</summary>
        public void Hold(Motion motion, float fade)
        {
            _shot = null;
            _hold = motion;
            _times[(int)motion] = 0f;
            _fade = fade;
            if (motion == Motion.Stun) _voice.Say(IpupiaraVoice.Line.Hurt, 0f);
        }

        public void Release()
        {
            if (_hold.HasValue) _fade = 0.4f;
            _hold = null;
        }

        /// <summary>Whatever it was playing ends here; the body goes back to its feet.</summary>
        public void Stop(float fade)
        {
            _shot = _hold = null;
            _fade = fade;
        }

        private void Cut(Motion motion)
        {
            Array.Clear(_weights, 0, _weights.Length);
            _weights[(int)motion] = 1f;
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            // Only a heavy blow moves it, and never out of what it is doing.
            if (amount < health.Max * 0.025f || _shot.HasValue || _hold.HasValue || Afloat > 0.5f) return;
            Play(Motion.Hurt, 0.06f);
            _voice.Say(IpupiaraVoice.Line.Hurt, 0f);
        }

        private void OnDied(Health _)
        {
            Tempo = 1f;
            Shown = true;
            Play(Motion.Death, 0.14f);
            _deadFor = 0f;
            _fell = false;
            _voice.Say(IpupiaraVoice.Line.Death, 0.05f);
        }

        private void OnLaidToRest()
        {
            _deadFor = RestSeconds + DustSeconds;
            Shown = false;
        }

        private void OnRevived()
        {
            _deadFor = -1f;
            _shot = _hold = null;
            Cut(Motion.Idle);
            Fury = Sand = 0f;
            Shown = false;
        }

        // ---------------------------------------------------------------- every frame

        private void Update()
        {
            if (_brain == null || !_graph.IsValid()) return;
            var due = _brain.Beat(out var dt);
            // Far away or out of sight the pose is asked for step by step; near, the graph runs by itself.
            var asleep = _brain.IsFar || !Shown;
            if (asleep == _graph.IsPlaying())
            {
                if (asleep) _graph.Stop();
                else _graph.Play();
            }

            if (!due) return;
            _voice.Tick();
            if (_deadFor >= 0f) Lie(dt);
            if (!Shown) return;
            Animate(dt);
            if (asleep) _graph.Evaluate(0f);
            Paint(dt);
        }

        private void Lie(float dt)
        {
            var before = _deadFor;
            _deadFor += dt;
            if (!_fell && _deadFor >= IpupiaraFight.DeathFalls)
            {
                _fell = true;
                _voice.Noise(IpupiaraVoice.Line.Slam, transform.position, 1f);
                GameFeel.AddTrauma(0.6f * Near(30f));
                for (var i = -1; i <= 1; i++) SandBlast.Gush(transform.position + transform.forward * (i * 1.9f) + transform.right * 1.1f, transform.right * 2.4f, 1.1f, 11, 8);
            }

            var gone = (_deadFor - RestSeconds) / DustSeconds;
            if (gone > 0f) _hide.SetVector(FloorId, Bed());
            // It runs down its own flanks in threads and rolls out over the beach.
            if (gone > 0.12f && gone < 0.90f && Mathf.Floor(before / 0.05f) != Mathf.Floor(_deadFor / 0.05f))
            {
                var at = transform.position + transform.forward * UnityEngine.Random.Range(-3.8f, 3.9f) + transform.right * UnityEngine.Random.Range(-1.2f, 1.2f);
                var left = Mathf.Clamp01(1.15f - gone * 1.2f);
                SandBlast.Shed(at + Vector3.up * (UnityEngine.Random.Range(0.4f, 2.1f) * left), 0.9f);
                if (UnityEngine.Random.value < 0.22f) SandBlast.Gush(at, transform.right * UnityEngine.Random.Range(-1.2f, 1.2f), 0.34f, 2, 3);
            }

            if (_lay != null && _deadFor >= RestSeconds + DustSeconds * SpoilsAt)
            {
                _lay(transform.position);
                _lay = null;
            }

            if (IsDust) Shown = false;
        }

        /// <summary>The plane of the ground under the body, for the shader that lets it fall down as sand.</summary>
        private Vector4 Bed()
        {
            Vector3 at = transform.position, on = transform.forward * 3f, aside = transform.right * 1.4f;
            float a = Floor(at + on), b = Floor(at - on), c = Floor(at + aside), d = Floor(at - aside);
            var slope = on * ((a - b) / (2f * on.sqrMagnitude)) + aside * ((c - d) / (2f * aside.sqrMagnitude));
            return new Vector4(slope.x, slope.z, (a + b + c + d) * 0.25f - slope.x * at.x - slope.z * at.z, 0f);
        }

        private void Paint(float dt)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime / 0.16f);
            _burn = Mathf.MoveTowards(_burn, _brain.Health.IsBurning ? 1f : 0f, dt / 0.25f);
            _frost = Mathf.MoveTowards(_frost, _brain.Health.IsFrozen ? 1f : 0f, dt / 0.3f);
            // The water runs off it in half a minute, the sand a little sooner; in the sea it stays wet and clean.
            if (_soaked > 0.25f)
            {
                Wet = Mathf.MoveTowards(Wet, 1f, dt / 0.5f);
                Sand = Mathf.MoveTowards(Sand, 0f, dt / 2.5f);
            }
            else
            {
                Wet = Mathf.MoveTowards(Wet, 0f, dt / 32f);
                // Most of it slides off in the first seconds on its feet; what is left holds in the folds.
                var loose = Sand > 0.5f && Shown && Afloat < 0.5f;
                Sand = Mathf.MoveTowards(Sand, 0.16f * Mathf.Ceil(Sand), dt / (loose ? 4.5f : 17f));
                if (loose && UnityEngine.Random.value < dt * 34f) Shed();
            }

            var eyes = _deadFor >= 0f ? 0f : _hold == Motion.Stun ? 0.25f : Mathf.Lerp(CalmEyes, FuriousEyes, Fury);
            _eyes = Mathf.MoveTowards(_eyes, eyes, dt * 2.2f);
            _hide.SetFloat(Hurt, _flash * _flash * 0.26f);
            _hide.SetFloat(Burn, _burn);
            _hide.SetFloat(Frost, _frost);
            _hide.SetFloat(Glow, _eyes);
            _hide.SetFloat(WetId, Wet);
            _hide.SetFloat(SandId, Sand);
            _hide.SetFloat(Dissolve, _deadFor < 0f ? 0f : Mathf.Clamp01((_deadFor - RestSeconds) / DustSeconds));
        }

        private static bool Loops(Motion m) => m <= Motion.Swim || m == Motion.Stun;

        private void Animate(float dt)
        {
            Span<float> goal = stackalloc float[Files.Length];
            _speed = Mathf.Lerp(_speed, _brain.Stride.magnitude, 1f - Mathf.Exp(-9f * dt));
            _turning = Mathf.Lerp(_turning, Turning, 1f - Mathf.Exp(-7f * dt));
            if (_shot.HasValue)
            {
                var i = (int)_shot.Value;
                _times[i] += dt * Tempo;
                if (_shot != Motion.Death && _times[i] >= Clips[i].length - 0.2f)
                {
                    _shot = null;
                    _fade = 0.3f;
                }
            }

            if (Held.HasValue)
            {
                var i = (int)Held.Value.motion;
                goal[i] = 1f;
                _times[i] = Held.Value.at * Clips[i].length;
                _fade = 0.0001f;
            }
            else if (_shot.HasValue) goal[(int)_shot.Value] = 1f;
            else if (_hold.HasValue)
            {
                var i = (int)_hold.Value;
                goal[i] = 1f;
                _times[i] += dt * Tempo;
                if (Loops(_hold.Value)) _times[i] = Mathf.Repeat(_times[i], Clips[i].length);
            }
            else
            {
                var swim = Mathf.Clamp01(Afloat);
                var move = Mathf.Clamp01(_speed / (IpupiaraFight.WalkSpeed * 0.7f));
                var run = Mathf.InverseLerp(IpupiaraFight.WalkSpeed * 1.4f, IpupiaraFight.RunSpeed * 0.72f, _speed);
                var turn = Mathf.Clamp01(Mathf.Abs(_turning) / 26f) * (1f - move);
                goal[(int)Motion.Swim] = swim;
                goal[(int)Motion.Idle] = (1f - swim) * (1f - move) * (1f - turn);
                goal[(int)(_turning < 0f ? Motion.TurnLeft : Motion.TurnRight)] = (1f - swim) * turn;
                goal[(int)Motion.Walk] = (1f - swim) * move * (1f - run);
                goal[(int)Motion.Run] = (1f - swim) * move * run;
                _fade = Mathf.MoveTowards(_fade, 0.22f, dt);
                _phase = Mathf.Repeat(_phase + _speed * dt / Mathf.Lerp(WalkCycle, RunCycle, run), 1f);
                for (var m = Motion.TurnLeft; m <= Motion.TurnRight; m++)
                    _times[(int)m] = Mathf.Repeat(_times[(int)m] + dt * Mathf.Clamp(Mathf.Abs(_turning) / IpupiaraFight.TurnSpeed, 0.6f, 2f), Clips[(int)m].length);
            }

            if (!Held.HasValue)
            {
                _times[(int)Motion.Walk] = _phase * Clips[(int)Motion.Walk].length;
                _times[(int)Motion.Run] = _phase * Clips[(int)Motion.Run].length;
                _times[(int)Motion.Swim] = Mathf.Repeat(_times[(int)Motion.Swim] + dt * Mathf.Lerp(0.55f, 1.25f, _speed / IpupiaraFight.SwimSpeed), Clips[(int)Motion.Swim].length);
                _times[0] = Mathf.Repeat(_times[0] + dt, Clips[0].length);
            }

            var total = 0f;
            var step = Held.HasValue ? 1f : 1f - Mathf.Exp(-dt * 3.2f / Mathf.Max(0.0001f, _fade));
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

        internal float Near(float reach) => _brain.Target == null ? 0f : Mathf.Clamp01(1.15f - Vector3.Distance(_brain.Target.position, transform.position) / reach);
    }
}
