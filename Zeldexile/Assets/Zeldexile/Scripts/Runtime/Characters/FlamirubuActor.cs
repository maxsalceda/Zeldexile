using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Flamirubu: the model and bird rig of Tools/Flamirubu (eight-bone neck, jaw, crest, feathered
    /// wings), its twelve hand-keyed clips mixed in one Playables graph, the neck that turns to its target, the voice,
    /// the material states (hurt, frozen, burning, dust) and the flight: at sunset it takes off with its flock and at
    /// sunrise it lands where it lives. It only reads <see cref="EnemyBrain"/>.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class FlamirubuActor : MonoBehaviour
    {
        public enum Motion { Idle, Fidget, Guard, Walk, Run, Cry, Peck, Jab, Hurt, Stun, Death, Fly }

        private static readonly string[] Files =
            { "parado", "ciscar", "guarda", "andar", "correr", "notar", "ataque_1", "ataque_2", "ferido", "atordoado", "morrer", "voar" };

        /// <summary>Speed and ground covered by one cycle of the gaits, before the model's scale; see fla_anima.py.</summary>
        private const float WalkSpeed = 1.05f, RunSpeed = 5.4f, WalkCycle = 1.05f * 0.84f, RunCycle = 5.4f * 0.46f;
        /// <summary>How long the body lies on the ground, and how long it takes to become dust.</summary>
        public const float RestSeconds = 2.6f, DustSeconds = 1.1f;
        /// <summary>The flight away from home: how long it lasts, how far and how high it ends (m).</summary>
        private const float FlightSeconds = 7.5f, FlightLength = 78f, FlightHeight = 30f, FadeSeconds = 1.2f;

        private static readonly int Hurt = Shader.PropertyToID("_Hurt"), Frost = Shader.PropertyToID("_Frost"),
            Burn = Shader.PropertyToID("_Burn"), Dissolve = Shader.PropertyToID("_Dissolve"), SkinTint = Shader.PropertyToID("_SkinTint");
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];

        private EnemyBrain _brain;
        private Transform _model, _visual, _head;
        private readonly Transform[] _neck = new Transform[4];
        private Material _skin;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private Motion? _shot;
        private float _fade = 0.14f, _speed, _phase, _flash, _frost, _burn, _look, _tilt, _nextFidget, _deadFor = -1f;
        private bool _swing;
        private CharacterController _controller;
        /// <summary>0 at home, 1 at the far end of the flight; its sign of change says whether it leaves or arrives.</summary>
        private float _flight, _wait, _heading, _delay;
        private int _going;
        private bool _away, _brainWas = true;
        private Vector3 _modelScale = Vector3.one;
        private FlamirubuVoice _voice;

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
        /// <summary>Far from the valley, for the night.</summary>
        public bool IsAway => _away;
        /// <summary>Taking off (1), landing (-1) or on its feet (0).</summary>
        public int Flying => _going;
        /// <summary>Where the body is drawn: in flight it leaves the creature's own place.</summary>
        public Transform Visual => _visual;
        public bool IsDust => _deadFor >= RestSeconds + DustSeconds;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;

        public static FlamirubuActor Build(EnemyBrain brain)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/flamirubu");
            if (prefab == null) return null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var model = Instantiate(prefab, visual, false).transform;
            model.name = "flamirubu";
            var actor = brain.gameObject.AddComponent<FlamirubuActor>();
            actor.Setup(brain, visual, model);
            return actor;
        }

        private void Setup(EnemyBrain brain, Transform visual, Transform model)
        {
            _brain = brain;
            _visual = visual;
            _controller = brain.GetComponent<CharacterController>();
            _model = model;
            _modelScale = model.localScale;
            // The creature shader of the goblin: the pink feathers are the "skin" of the mask and take the tier color.
            _skin = new Material(Shader.Find("Zeldexile/Goblin")) { name = "Flamirubu", mainTexture = Resources.Load<Texture2D>("Models/Skinned/flamirubu_cor") };
            Renderer near = null, far = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = _skin;
                // Pecking, with the wings spread or lying dead the body leaves the box of the bind pose.
                var box = r.localBounds;
                box.Expand(box.size.magnitude * 0.9f);
                r.localBounds = box;
                if (r.name.EndsWith("_lod")) far = r; else near = r;
            }

            if (near != null && far != null)
            {
                var lod = model.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.11f, new[] { near }), new LOD(0.006f, new[] { far }) });
                lod.RecalculateBounds();
            }

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "cabeca") _head = t;
                else if (t.name.StartsWith("pescoco") && t.name[^1] is >= '4' and <= '7') _neck[t.name[^1] - '4'] = t;
            }

            // In the clip files the armature is the root, so their paths start at "raiz": the animator sits on it.
            var rig = model.Find("flamirubu_rig");
            if (rig == null) { Debug.LogError("Flamirubu: armadura ausente no modelo."); rig = model; }
            if (model.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("Flamirubu");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (Clips[i] == null) Clips[i] = Load(Files[i]);
                if (Clips[i] == null) { Debug.LogError("Flamirubu: clipe ausente " + Files[i]); continue; }
                _inputs[i] = AnimationClipPlayable.Create(_graph, Clips[i]);
                _inputs[i].SetApplyFootIK(false);
                _inputs[i].SetSpeed(0);
                _graph.Connect(_inputs[i], 0, _mixer, i);
            }

            AnimationPlayableOutput.Create(_graph, "Corpo", animator).SetSourcePlayable(_mixer);
            _weights[0] = 1f;
            _mixer.SetInputWeight(0, 1f);
            _graph.Play();
            var seed = Mathf.Abs(brain.transform.position.x * 1.7f + brain.transform.position.z * 0.9f);
            _times[0] = seed % Clips[0].length;
            _nextFidget = 3f + seed % 5f;
            // A band never sets off all on the same foot.
            _phase = seed * 0.61f % 1f;
            _voice = new FlamirubuVoice(gameObject, 0.92f + seed % 1f * 0.16f);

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
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Animacoes/flamirubu_" + name))
                if (!clip.name.StartsWith("__preview")) return clip;
            return null;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_skin != null) Destroy(_skin);
            _voice?.Dispose();
        }

        /// <summary>The tier is read from the feathers: flamingo pink, river blue, soot, moon silver.</summary>
        public void Dye(EnemyTier tier)
        {
            // The shader keeps part of the pink of the texture: these colors lean to green to cancel it.
            _skin.SetColor(SkinTint, tier switch
            {
                EnemyTier.Blue => new Color(0.20f, 0.55f, 0.74f, 0.92f),
                EnemyTier.Black => new Color(0.21f, 0.25f, 0.30f, 0.96f),
                EnemyTier.Silver => new Color(0.67f, 0.96f, 0.93f, 0.97f),
                _ => new Color(1f, 1f, 1f, 0f)
            });
        }

        private void Shoot(Motion motion, float fade)
        {
            _shot = motion;
            _times[(int)motion] = 0f;
            _fade = fade;
        }

        private void OnAttack()
        {
            Shoot(_swing ? Motion.Jab : Motion.Peck, 0.08f);
            _swing = !_swing;
            _voice.Say(FlamirubuVoice.Line.Peck, 0.26f);
        }

        private void OnNotice()
        {
            Shoot(Motion.Cry, 0.10f);
            _voice.Say(FlamirubuVoice.Line.Cry, 0.30f);
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            // A committed peck is not interrupted: the player must dodge or guard it.
            if (!_brain.IsWindingUp) Shoot(Motion.Hurt, 0.04f);
            _voice.Say(FlamirubuVoice.Line.Hurt, 0f);
        }

        private void OnDied(Health _)
        {
            Shoot(Motion.Death, 0.06f);
            _deadFor = 0f;
            _voice.Say(FlamirubuVoice.Line.Death, 0f);
        }

        private void OnLaidToRest()
        {
            _deadFor = RestSeconds + DustSeconds;
            _model.gameObject.SetActive(false);
        }

        private void OnRevived()
        {
            _deadFor = -1f;
            _shot = null;
            Array.Clear(_weights, 0, _weights.Length);
            _weights[0] = 1f;
            _visual.localRotation = Quaternion.identity;
            _visual.localPosition = Vector3.zero;
            // What the Blood Moon brings back at night waits for the morning far away.
            _model.gameObject.SetActive(!_away);
            if (_away) Ground(false);
        }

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

            Daylight(Time.deltaTime);
            if (!due) return;
            var dt = health.IsFrozen && !health.IsDead ? 0f : beat;
            if (_deadFor >= 0f)
            {
                _deadFor += dt;
                if (IsDust && _model.gameObject.activeSelf) _model.gameObject.SetActive(false);
                SettleCorpse();
            }

            if (_model.gameObject.activeSelf) Animate(dt);

            if (_brain.IsFar) _graph.Evaluate(0f);
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime / 0.16f);
            _frost = Mathf.MoveTowards(_frost, health.IsFrozen && !health.IsDead ? 1f : 0f, Time.deltaTime / 0.15f);
            _burn = Mathf.MoveTowards(_burn, health.IsBurning ? 1f : 0f, Time.deltaTime / 0.25f);
            _skin.SetFloat(Hurt, _flash * _flash);
            _skin.SetFloat(Frost, _frost);
            _skin.SetFloat(Burn, _burn);
            _skin.SetFloat(Dissolve, _deadFor < 0f ? 0f : Mathf.Clamp01((_deadFor - RestSeconds) / DustSeconds));
            _voice.Tick();
        }

        /// <summary>The flock's common way out (degrees) and this bird's turn in it (s).</summary>
        internal void Schedule(float heading, float delay)
        {
            _heading = heading;
            _delay = delay;
        }

        /// <summary>By day it fishes. At sunset, once nobody troubles it, it flies off until the sun is back.</summary>
        private void Daylight(float dt)
        {
            if (Held.HasValue) return;
            var sky = AtmosphereController.Current;
            var day = sky == null || FlamirubuSites.IsOut(sky.Clock);
            if (_away)
            {
                if (!day) { _wait = _delay; return; }
                if ((_wait -= dt) > 0f) return;
                // Sunrise: it comes in from where it left to.
                _away = false;
                if (_brain.Health.IsDead) return;
                _going = -1;
                _flight = 1f;
                transform.position = _brain.Home;
                transform.rotation = Quaternion.Euler(0f, _heading + 180f, 0f);
                _model.gameObject.SetActive(true);
                Soar();
                return;
            }

            if (_brain.Health.IsDead)
            {
                if (!day && IsDust) { _away = true; _wait = _delay; }
                return;
            }

            if (_going == 0)
            {
                if (day || _brain.IsAware) { _wait = _delay; return; }
                // Night has long fallen (a journey that starts at night): it is simply not there.
                if (Time.timeSinceLevelLoad < 1f || sky.Clock.Hour > GameClock.NightStartHour + 1f || sky.Clock.Hour < GameClock.DayStartHour)
                {
                    Ground(false);
                    Leave();
                    return;
                }

                if ((_wait -= dt) > 0f) return;
                Ground(false);
                _going = 1;
                _flight = 0f;
                _shot = null;
                _voice.Say(FlamirubuVoice.Line.Cry, 0f);
            }

            _flight = Mathf.Clamp01(_flight + _going * dt / FlightSeconds);
            Soar();
            if (_going > 0 && _flight >= 1f) Leave();
            else if (_going < 0 && _flight <= 0f)
            {
                _going = 0;
                _visual.localPosition = Vector3.zero;
                _visual.localRotation = Quaternion.identity;
                _model.localScale = _modelScale;
                Ground(true);
            }
        }

        /// <summary>One curve for both ways: a run along the shore, a long climb, and the bird shrinks into the sky.</summary>
        private void Soar()
        {
            var t = _flight;
            var along = Quaternion.Euler(0f, _heading, 0f) * Vector3.forward;
            var far = FlightLength * (0.25f * t + 0.75f * t * t);
            var high = FlightHeight * Mathf.Pow(Mathf.Clamp01((t - 0.02f) / 0.98f), 1.35f);
            _visual.position = _brain.transform.position + along * far + Vector3.up * high;
            var climb = Mathf.Lerp(0f, 14f, Mathf.Clamp01(t * 8f));
            var facing = Quaternion.LookRotation(along * _going) * Quaternion.Euler(-climb * _going, 0f, 9f * Mathf.Sin(t * 9f));
            _visual.rotation = Quaternion.Slerp(transform.rotation, facing, Mathf.Clamp01(t * 12f));
            _model.localScale = _modelScale * Mathf.Clamp01((1f - t) * FlightSeconds / FadeSeconds);
        }

        private void Leave()
        {
            _away = true;
            _going = 0;
            _flight = 1f;
            _wait = _delay;
            _shot = null;
            _visual.localPosition = Vector3.zero;
            _visual.localRotation = Quaternion.identity;
            _model.localScale = _modelScale;
            _model.gameObject.SetActive(false);
        }

        /// <summary>In the air nothing touches it and it thinks of nobody.</summary>
        private void Ground(bool stands)
        {
            if (!stands) _brainWas = _brain.enabled;
            _brain.enabled = stands && _brainWas;
            _controller.enabled = stands && !_brain.Health.IsDead;
        }

        private void Animate(float dt)
        {
            Span<float> goal = stackalloc float[Files.Length];
            var scale = Mathf.Max(0.1f, _visual.localScale.y);
            _speed = Mathf.Lerp(_speed, _brain.Stride.magnitude / scale, 1f - Mathf.Exp(-12f * dt));

            if (_brain.IsStunned && _shot.HasValue && _shot != Motion.Death && _shot != Motion.Hurt) _shot = null;
            if (_shot.HasValue)
            {
                var i = (int)_shot.Value;
                _times[i] += dt;
                // The cry gives way as soon as the brain starts to move: the charge must not slide on a cry.
                var over = _shot != Motion.Death && _times[i] >= Clips[i].length - 0.10f;
                if (over || _shot == Motion.Cry && _speed > 0.6f && _times[i] > 0.9f)
                {
                    _shot = null;
                    _fade = 0.16f;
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
            else if (_brain.IsStunned) goal[(int)Motion.Stun] = 1f;
            else if (_going != 0)
            {
                // The last strides on the shore, and the first after landing, are on foot.
                goal[(int)Motion.Fly] = 1f;
                _fade = 0.22f;
            }
            else
            {
                var move = Mathf.Clamp01(_speed / (WalkSpeed * 0.6f));
                var run = Mathf.InverseLerp(WalkSpeed * 1.3f, RunSpeed * 0.8f, _speed);
                var fidget = Motion.Idle;
                if (_brain.IsAware || _speed > 0.1f) _nextFidget = Time.time + 3f;
                else if (Time.time > _nextFidget)
                {
                    if (_times[(int)Motion.Fidget] == 0f || Time.time < _nextFidget + Clips[(int)Motion.Fidget].length - 0.2f) fidget = Motion.Fidget;
                    else _nextFidget = Time.time + UnityEngine.Random.Range(4f, 9f);
                }

                goal[(int)(_brain.IsAware ? Motion.Guard : fidget)] = 1f - move;
                goal[(int)Motion.Walk] = move * (1f - run);
                goal[(int)Motion.Run] = move * run;
                _fade = Mathf.MoveTowards(_fade, 0.16f, dt);
                // Walk and run share one phase, so the feet never cross while the speed changes.
                _phase = Mathf.Repeat(_phase + _speed * dt / Mathf.Lerp(WalkCycle, RunCycle, run), 1f);
            }

            if (!Held.HasValue)
            {
                _times[(int)Motion.Walk] = _phase * Clips[(int)Motion.Walk].length;
                _times[(int)Motion.Run] = _phase * Clips[(int)Motion.Run].length;
            }

            Loop(Motion.Idle, dt);
            Loop(Motion.Stun, dt);
            Loop(Motion.Guard, dt);
            Loop(Motion.Fly, dt);
            if (goal[(int)Motion.Fidget] > 0f) _times[(int)Motion.Fidget] += Held.HasValue ? 0f : dt;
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

        private void Loop(Motion motion, float dt)
        {
            if (Held.HasValue) return;
            var i = (int)motion;
            _times[i] = Mathf.Repeat(_times[i] + dt, Clips[i].length);
        }

        /// <summary>The body lies on the slope it fell on, instead of sinking into it.</summary>
        private void SettleCorpse()
        {
            var k = Mathf.Clamp01(_deadFor / 0.6f);
            var origin = transform.position + Vector3.up * 0.8f;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            if (hit.collider.transform.IsChildOf(transform) || hit.collider is CharacterController) return;
            var lie = Quaternion.FromToRotation(Vector3.up, hit.normal) * transform.rotation;
            _visual.rotation = Quaternion.Slerp(transform.rotation, lie, k);
            _visual.position = Vector3.Lerp(transform.position, hit.point, k);
        }

        private void LateUpdate()
        {
            // The Blood Moon shows the body again: at night it is still far away.
            if ((_away || _going != 0) && _controller.enabled) _controller.enabled = false;
            // Between two steps the pose stands: turning the head again would add up.
            if (_head == null || _brain == null || _away || !_model.gameObject.activeSelf || !_brain.Beat(out var beat)) return;
            // The eyes lead: neck and head turn to the target while it walks or waits, and let go during a peck or the cry.
            float yaw = 0f, pitch = 0f;
            var free = _brain.IsAware && !_brain.Health.IsDead && !_brain.IsStunned && !_brain.IsWindingUp && !Held.HasValue && _going == 0 && !_shot.HasValue;
            if (free && _brain.Target != null)
            {
                var local = transform.InverseTransformPoint(_brain.Target.position + Vector3.up * 1.35f) - transform.InverseTransformPoint(_head.position);
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -75f, 75f);
                pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -26f, 18f);
            }

            var ease = 1f - Mathf.Exp(-9f * beat);
            _look = Mathf.Lerp(_look, yaw, ease);
            _tilt = Mathf.Lerp(_tilt, pitch, ease);
            if (Mathf.Abs(_look) + Mathf.Abs(_tilt) < 0.05f) return;
            // The turn runs up the neck, a fifth in each bone.
            foreach (var bone in _neck)
                if (bone != null) bone.rotation = Quaternion.AngleAxis(_look * 0.2f, transform.up) * bone.rotation;
            _head.rotation = Quaternion.AngleAxis(_look * 0.2f, transform.up) * Quaternion.AngleAxis(_tilt, transform.right) * _head.rotation;
        }
    }
}
