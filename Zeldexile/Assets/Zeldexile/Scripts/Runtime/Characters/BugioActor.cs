using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Bugio Ruivo: the model and monkey rig of Tools/Bugio (tail, fingers, jaw, cape), the
    /// staff on its own bone, its hand-keyed clips mixed in one Playables graph, the pine cone it bats, the head that
    /// follows its target, the voice, the dust its staff raises and the material states (hurt, frozen, burning, dust).
    /// A form of the staff plays on the clock of the brain, so what is seen to strike is what strikes. It only reads <see cref="EnemyBrain"/>.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class BugioActor : MonoBehaviour
    {
        public enum Motion { Idle, Fidget, Walk, Run, Howl, Throw, Slam, Swipe, Hurt, Stun, Sleep, Death,
            Guard, StepLeft, StepRight, StepForward, StepBack, Thrust, Combo, Vault, Flip, Taunt, Train }

        private static readonly string[] Files =
            { "parado", "cocar", "andar", "correr", "notar", "arremesso", "ataque_1", "ataque_2", "ferido", "atordoado", "dormir", "morrer",
              "guarda", "passo_esq", "passo_dir", "passo_frente", "passo_tras", "estocada", "combo", "salto", "recuo", "provocar", "treino" };

        /// <summary>Speed and ground covered by one cycle of the gaits, before the model's scale; see bug_anima.py.</summary>
        private const float WalkSpeed = 1.25f, RunSpeed = 3.6f, StepSpeed = 1.5f, WalkCycle = 1.25f * 0.86f, RunCycle = 3.6f * 0.50f, StepCycle = 1.5f * 0.62f;
        /// <summary>How long the body lies on the ground, and how long it takes to become dust.</summary>
        public const float RestSeconds = 2.6f, DustSeconds = 1.1f;
        /// <summary>The pine cone leaves the vine, hangs in the air and is batted at the end of the wind-up (seconds of the throw clip).</summary>
        private const float Pulled = 0.22f;
        /// <summary>Half the staff (m of the model).</summary>
        private const float HalfPole = 0.775f;

        private static readonly int Hurt = Shader.PropertyToID("_Hurt"), Frost = Shader.PropertyToID("_Frost"),
            Burn = Shader.PropertyToID("_Burn"), Dissolve = Shader.PropertyToID("_Dissolve"), SkinTint = Shader.PropertyToID("_SkinTint");
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];

        private EnemyBrain _brain;
        private Transform _model, _visual, _head, _pine, _pole;
        private readonly TrailRenderer[] _streaks = new TrailRenderer[2];
        private GameObject _cone;
        private Material _skin, _wood;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private Motion? _shot;
        private float _fade = 0.14f, _speed, _phase, _flash, _frost, _burn, _look, _tilt, _nextFidget, _deadFor = -1f;
        private Vector2 _stride;
        private float _ready, _stepPhase;
        private Motion? _calm;
        private StaffForm _playing;
        private int _swished;
        private BugioVoice _voice;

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
        public bool IsDust => _deadFor >= RestSeconds + DustSeconds;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;

        public static BugioActor Build(EnemyBrain brain)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/bugio");
            if (prefab == null) return null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var model = Instantiate(prefab, visual, false).transform;
            model.name = "bugio";
            var actor = brain.gameObject.AddComponent<BugioActor>();
            actor.Setup(brain, visual, model);
            return actor;
        }

        private void Setup(EnemyBrain brain, Transform visual, Transform model)
        {
            _brain = brain;
            _visual = visual;
            _model = model;
            // The creature shader of the goblin: the fur is the "skin" of the mask and takes the tier color.
            _skin = new Material(Shader.Find("Zeldexile/Goblin")) { name = "Bugio", mainTexture = Resources.Load<Texture2D>("Models/Skinned/bugio_cor") };
            _wood = new Material(Shader.Find("Zeldexile/Goblin")) { name = "Bastão do bugio", mainTexture = Resources.Load<Texture2D>("Models/Skinned/bugio_bastao") };
            Renderer near = null, far = null, staff = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var wood = r.name == "bastao";
                r.sharedMaterial = wood ? _wood : _skin;
                // The bind pose is a T: on all fours, howling upright or lying dead the body leaves that box.
                var box = r.localBounds;
                box.Expand(wood ? 5f : box.size.magnitude * 0.9f);
                r.localBounds = box;
                if (wood) staff = r; else if (r.name.EndsWith("_lod")) far = r; else near = r;
            }

            if (near != null && far != null)
            {
                var lod = model.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.11f, staff == null ? new[] { near } : new[] { near, staff }), new LOD(0.006f, staff == null ? new[] { far } : new[] { far, staff }) });
                lod.RecalculateBounds();
            }

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "cabeca") _head = t;
                else if (t.name == "pinha") _pine = t;
                else if (t.name == "bastao" && t.GetComponent<Renderer>() == null) _pole = t;
            }

            if (_pine != null)
            {
                brain.ThrowingHand = _pine;
                _cone = EnemyPinecone.Shape(_pine, 1f);
                _cone.transform.localPosition = Vector3.zero;
                _cone.transform.localScale = Vector3.one * (1.25f * 1.2f / Mathf.Max(0.0001f, _pine.lossyScale.y));
                _cone.SetActive(false);
            }

            if (_pole != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                for (var i = 0; i < 2; i++) _streaks[i] = Streak(i == 0 ? 1f : -1f);

            // In the clip files the armature is the root, so their paths start at "raiz": the animator sits on it.
            var rig = model.Find("bugio_rig");
            if (rig == null) { Debug.LogError("Bugio: armadura ausente no modelo."); rig = model; }
            if (model.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("Bugio");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (Clips[i] == null) Clips[i] = Load(Files[i]);
                if (Clips[i] == null) { Debug.LogError("Bugio: clipe ausente " + Files[i]); continue; }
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
            _voice = new BugioVoice(gameObject, 0.92f + seed % 1f * 0.16f);

            brain.CorpseSeconds = RestSeconds + DustSeconds;
            brain.Attacked += OnAttack;
            brain.FormBegan += OnForm;
            brain.Landed += OnLanded;
            brain.Noticed += OnNotice;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.Revived += OnRevived;
            brain.LaidToRest += OnLaidToRest;
        }

        private static AnimationClip Load(string name)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Animacoes/bugio_" + name))
                if (!clip.name.StartsWith("__preview")) return clip;
            return null;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_skin != null) Destroy(_skin);
            if (_wood != null) Destroy(_wood);
            _voice?.Dispose();
        }

        /// <summary>The tier is read from the fur: rust red, river blue, charred, moon silver.</summary>
        public void Dye(EnemyTier tier)
        {
            _skin.SetColor(SkinTint, tier switch
            {
                EnemyTier.Blue => new Color(0.24f, 0.50f, 0.66f, 0.80f),
                EnemyTier.Black => new Color(0.27f, 0.22f, 0.31f, 0.88f),
                EnemyTier.Silver => new Color(0.74f, 0.80f, 0.90f, 0.86f),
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
            // Its only blow outside a form: a pine cone tossed up and batted.
            Shoot(Motion.Throw, 0.10f);
            _voice.Say(BugioVoice.Line.Attack, 0.5f);
            _swished = 0;
        }

        private static Motion Clip(StaffForm form) => form switch
        {
            StaffForm.Slam => Motion.Slam, StaffForm.Swipe => Motion.Swipe, StaffForm.Thrust => Motion.Thrust, StaffForm.Combo => Motion.Combo,
            StaffForm.Vault => Motion.Vault, StaffForm.Flip => Motion.Flip, StaffForm.Taunt => Motion.Taunt, _ => Motion.Guard
        };

        private void OnForm(StaffForm form)
        {
            _shot = null;
            _calm = null;
            _swished = 0;
            _fade = form == StaffForm.Flip ? 0.07f : 0.10f;
            _times[(int)Clip(form)] = 0f;
            var contacts = BugioStaff.Of(form).Contacts;
            if (contacts.Count > 0) _voice.Say(BugioVoice.Line.Attack, Mathf.Max(0f, contacts[contacts.Count - 1].At - 0.34f));
        }

        /// <summary>The staff on the ground raises dust where its end is, in the light of the place.</summary>
        private void OnLanded(StaffContact contact, bool hit)
        {
            if (!contact.Grounded || _pole == null) return;
            var at = End(1f);
            var other = End(-1f);
            if (Vector3.Dot(other - at, transform.forward) > 0f) at = other;
            if (Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var ground, 2.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) at = ground.point;
            var sun = RenderSettings.sun;
            var light = RenderSettings.ambientLight + (sun != null && sun.enabled ? sun.color * (sun.intensity * 0.6f) : Color.black);
            GroundBlow.Strike(at, transform.forward * 0.25f, light, contact.Force > 1f ? 0.62f : 0.46f, contact.Force > 1f ? 8 : 5);
            _voice.Noise(BugioVoice.Line.Knock, 0.9f);
        }

        /// <summary>How far above the ground beneath it the lowest end of the staff is (m): for the captures.</summary>
        internal float StaffHeight()
        {
            var a = End(1f);
            var b = End(-1f);
            var low = a.y < b.y ? a : b;
            return Physics.Raycast(low + Vector3.up * 1.2f, Vector3.down, out var ground, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? low.y - ground.point.y : 99f;
        }

        /// <summary>One end of the staff (world).</summary>
        private Vector3 End(float side) => _pole.TransformPoint(Vector3.up * (side * HalfPole / Mathf.Max(0.0001f, _pole.lossyScale.y) * _visual.lossyScale.y));

        /// <summary>A breath of air behind each end of the staff, only while it swings.</summary>
        private TrailRenderer Streak(float side)
        {
            var go = new GameObject("Rastro da vara");
            go.transform.SetParent(_pole, false);
            go.transform.localPosition = Vector3.up * (side * HalfPole * 0.94f / Mathf.Max(0.0001f, _pole.lossyScale.y));
            var t = go.AddComponent<TrailRenderer>();
            t.emitting = false;
            t.sharedMaterial = Zeldexile.World.Region.WaterSpray.SoftMaterial(Color.white);
            t.textureMode = LineTextureMode.Stretch;
            t.time = 0.13f;
            t.minVertexDistance = 0.04f;
            t.startWidth = 0.10f;
            t.endWidth = 0.01f;
            t.startColor = new Color(1f, 0.90f, 0.78f, 0.26f);
            t.endColor = new Color(1f, 0.86f, 0.70f, 0f);
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            return t;
        }

        private void OnNotice()
        {
            Shoot(Motion.Howl, 0.10f);
            _voice.Say(BugioVoice.Line.Howl, 0.12f);
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            // A committed blow or throw is not interrupted: the player must dodge or guard it.
            if (!_brain.IsWindingUp) Shoot(Motion.Hurt, 0.04f);
            _voice.Say(BugioVoice.Line.Hurt, 0f);
        }

        private void OnDied(Health _)
        {
            Shoot(Motion.Death, 0.06f);
            _deadFor = 0f;
            _voice.Say(BugioVoice.Line.Death, 0f);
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
            _calm = null;
            Array.Clear(_weights, 0, _weights.Length);
            _weights[0] = 1f;
            _visual.localRotation = Quaternion.identity;
            _visual.localPosition = Vector3.zero;
            _model.gameObject.SetActive(true);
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
            _wood.SetFloat(Hurt, _flash * _flash);
            _skin.SetFloat(Frost, _frost);
            _wood.SetFloat(Frost, _frost);
            _skin.SetFloat(Burn, _burn);
            _wood.SetFloat(Burn, _burn);
            var gone = _deadFor < 0f ? 0f : Mathf.Clamp01((_deadFor - RestSeconds) / DustSeconds);
            _skin.SetFloat(Dissolve, gone);
            _wood.SetFloat(Dissolve, gone);
            Swish();
            _voice.Tick();
        }

        private void Animate(float dt)
        {
            Span<float> goal = stackalloc float[Files.Length];
            var scale = Mathf.Max(0.1f, _visual.localScale.y);
            // In a form the feet belong to the clip.
            var stride = _brain.InForm ? Vector3.zero : _brain.Stride / scale;
            var settle = 1f - Mathf.Exp(-12f * dt);
            _speed = Mathf.Lerp(_speed, stride.magnitude, settle);
            var along = transform.InverseTransformDirection(stride);
            _stride = Vector2.Lerp(_stride, new Vector2(along.x, along.z), settle);
            _ready = Mathf.MoveTowards(_ready, _brain.IsAware ? 1f : 0f, dt / 0.35f);
            var form = _brain.Form;
            if (form == StaffForm.None && _playing != StaffForm.None) _fade = 0.16f;
            // What is left of a form that ended or was broken goes on while it fades.
            if (_playing != StaffForm.None && _playing != form && !Held.HasValue) _times[(int)Clip(_playing)] += dt;
            if (form != StaffForm.None) _playing = form;
            else if (_weights[(int)Clip(_playing)] <= 0.001f) _playing = StaffForm.None;

            if (_brain.IsStunned && _shot.HasValue && _shot != Motion.Death && _shot != Motion.Hurt) _shot = null;
            if (_shot.HasValue)
            {
                var i = (int)_shot.Value;
                _times[i] += dt;
                // The howl gives way as soon as the brain starts to move: the charge must not slide on a roar.
                var over = _shot != Motion.Death && _times[i] >= Clips[i].length - 0.10f;
                if (over || _shot == Motion.Howl && _speed > 0.6f && _times[i] > 1.2f)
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
            else if (form != StaffForm.None && _shot != Motion.Death)
            {
                goal[(int)Clip(form)] = 1f;
                _times[(int)Clip(form)] = _brain.FormClock;
            }
            else if (_shot.HasValue) goal[(int)_shot.Value] = 1f;
            else if (_brain.IsStunned) goal[(int)Motion.Stun] = 1f;
            else if (_brain.IsSleeping && _speed < 0.2f)
            {
                goal[(int)Motion.Sleep] = 1f;
                _fade = 0.45f;
            }
            else
            {
                var move = Mathf.Clamp01(_speed / (WalkSpeed * 0.6f));
                var run = Mathf.InverseLerp(StepSpeed * 1.15f, RunSpeed * 0.8f, _speed);
                Rest(dt);
                // On guard it stands and steps with the staff between it and its target; calm, it leans on it.
                var easy = 1f - _ready;
                goal[(int)(_calm ?? Motion.Idle)] = (1f - move) * easy;
                goal[(int)Motion.Walk] = move * (1f - run) * easy;
                goal[(int)Motion.Run] = move * run;
                goal[(int)Motion.Guard] = (1f - move) * _ready;
                var steps = move * (1f - run) * _ready;
                var share = Mathf.Max(0.001f, Mathf.Abs(_stride.x) + Mathf.Abs(_stride.y));
                goal[(int)(_stride.x < 0f ? Motion.StepLeft : Motion.StepRight)] = steps * Mathf.Abs(_stride.x) / share;
                goal[(int)(_stride.y < 0f ? Motion.StepBack : Motion.StepForward)] = steps * Mathf.Abs(_stride.y) / share;
                _fade = Mathf.MoveTowards(_fade, 0.16f, dt);
                // Walk and run share one phase, so the feet never cross while the speed changes; so do the four steps.
                _phase = Mathf.Repeat(_phase + _speed * dt / Mathf.Lerp(WalkCycle, RunCycle, run), 1f);
                _stepPhase = Mathf.Repeat(_stepPhase + _speed * dt / StepCycle, 1f);
            }

            if (!Held.HasValue)
            {
                _times[(int)Motion.Walk] = _phase * Clips[(int)Motion.Walk].length;
                _times[(int)Motion.Run] = _phase * Clips[(int)Motion.Run].length;
                for (var i = (int)Motion.StepLeft; i <= (int)Motion.StepBack; i++) _times[i] = _stepPhase * Clips[i].length;
            }

            Loop(Motion.Idle, dt);
            Loop(Motion.Guard, dt);
            Loop(Motion.Stun, dt);
            Loop(Motion.Sleep, dt);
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

            if (_cone != null)
            {
                var at = _times[(int)Motion.Throw];
                var held = _weights[(int)Motion.Throw] > 0.5f && at > Pulled && (Held.HasValue ? at < EnemyBrain.ThrowWindup : _brain.IsThrowing);
                if (_cone.activeSelf != held) _cone.SetActive(held);
            }
        }

        /// <summary>Calm and standing: now and then it scratches, or goes through its forms alone, as whoever trains every day.</summary>
        private void Rest(float dt)
        {
            if (!_brain.AtEase || _speed > 0.1f)
            {
                _calm = null;
                _nextFidget = Mathf.Max(_nextFidget, Time.time + 2.5f);
                return;
            }

            if (_calm.HasValue)
            {
                var i = (int)_calm.Value;
                _times[i] += dt;
                if (_times[i] < Clips[i].length - 0.12f) return;
                _calm = null;
                _nextFidget = Time.time + UnityEngine.Random.Range(3f, 8f);
            }
            else if (Time.time > _nextFidget)
            {
                _calm = UnityEngine.Random.value < 0.6f ? Motion.Train : Motion.Fidget;
                _times[(int)_calm.Value] = 0f;
                _brain.StayPut(Clips[(int)_calm.Value].length);
            }
        }

        /// <summary>The air the staff cuts: seen and heard around each contact, and nowhere else.</summary>
        private void Swish()
        {
            var swinging = false;
            if (_brain.InForm)
            {
                var contacts = BugioStaff.Of(_brain.Form).Contacts;
                for (var i = 0; i < contacts.Count; i++)
                {
                    var left = contacts[i].At - _brain.FormClock;
                    swinging |= left < 0.17f && left > -0.07f;
                    if (left >= 0.17f || i < _swished) continue;
                    _swished = i + 1;
                    _voice.Noise(BugioVoice.Line.Swing, 0.55f);
                }
            }
            else if (_brain.IsThrowing)
            {
                var left = _brain.WindupRemaining;
                swinging = left < 0.14f;
                if (left < 0.05f && _swished == 0)
                {
                    _swished = 1;
                    _voice.Noise(BugioVoice.Line.Clack, 0.8f);
                }
            }

            foreach (var streak in _streaks)
                if (streak != null && streak.emitting != swinging) streak.emitting = swinging;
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
            // Between two steps the pose stands: turning the head again would add up.
            if (_head == null || _brain == null || !_model.gameObject.activeSelf || !_brain.Beat(out var beat)) return;
            // The eyes lead: the head turns to the target while it walks or waits, and lets go during a blow or the howl.
            float yaw = 0f, pitch = 0f;
            var free = _brain.IsAware && !_brain.Health.IsDead && !_brain.IsStunned && !_brain.IsWindingUp && !_brain.InForm && !Held.HasValue && _shot != Motion.Howl;
            if (free && _brain.Target != null)
            {
                var local = transform.InverseTransformPoint(_brain.Target.position + Vector3.up * 1.35f) - transform.InverseTransformPoint(_head.position);
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -52f, 52f);
                pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -26f, 18f);
            }

            var ease = 1f - Mathf.Exp(-9f * beat);
            _look = Mathf.Lerp(_look, yaw, ease);
            _tilt = Mathf.Lerp(_tilt, pitch, ease);
            if (Mathf.Abs(_look) + Mathf.Abs(_tilt) < 0.05f) return;
            _head.rotation = Quaternion.AngleAxis(_look, transform.up) * Quaternion.AngleAxis(_tilt, transform.right) * _head.rotation;
        }
    }
}
