using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Region;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Mapinguari: the model and rig of Tools/Mapinguari (69 bones: twist bones, fingers, jaw, shoulder
    /// plates, loincloth, blade and shield), its nineteen hand-keyed clips mixed in one Playables graph, the head that
    /// follows what it looks at, steps that weigh, the voice and the material states.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class MapinguariActor : MonoBehaviour
    {
        public enum Motion
        {
            Idle, Mock, Notice, Walk, Charge, Turn, Cut, CutBack, Spin, Overhead, Thrust, Bash, Stomp, Gather, Ray, Guard, Hurt, Stun, Death
        }

        private static readonly string[] Files =
        {
            "parado", "ignorar", "notar", "andar", "investida", "virar", "corte", "corte_volta", "giro", "vertical", "estocada",
            "escudada", "pisao", "raio_carga", "raio", "defender", "ferido", "atordoado", "morrer"
        };

        /// <summary>Speed and ground covered by one cycle of the gaits, before the model's scale; see map_anima.py.</summary>
        private const float WalkSpeed = 0.62f, RunSpeed = 1.70f, WalkCycle = 0.62f * 1.5f, RunCycle = 1.70f * 0.84f;
        public const float RestSeconds = 5.5f, DustSeconds = 2.2f;
        private const float BaseGlow = 0.7f;

        private static readonly int Hurt = Shader.PropertyToID("_Hurt"), Burn = Shader.PropertyToID("_Burn"),
            Dissolve = Shader.PropertyToID("_Dissolve"), Glow = Shader.PropertyToID("_Glow");
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];

        private EnemyBrain _brain;
        private Transform _model, _visual, _head, _blade, _footE, _footD;
        private Vector3 _tip;
        private Material _skin, _stone;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private Motion? _shot, _hold;
        private float _fade = 0.2f, _speed, _phase, _flash, _burn, _look, _tilt, _glow = BaseGlow, _deadFor = -1f, _turning;
        private bool _fell;
        private MapinguariVoice _voice;

        /// <summary>How fast it turns on the spot (degrees per second): the feet follow.</summary>
        public float Turning { get; set; }
        /// <summary>Speed of its blows; fury makes it faster.</summary>
        public float Tempo { get; set; } = 1f;
        /// <summary>What the eye looks at, or null for straight ahead.</summary>
        public Vector3? Regard { get; set; }

        public Transform Eye { get; private set; }
        public Transform Shield { get; private set; }
        public Vector3 LeftFoot => _footE.position + transform.forward * 0.3f;
        public Vector3 BladeFoot => _blade.position;
        public Vector3 BladeTip => _blade.TransformPoint(_tip);
        public bool IsDust => _deadFor >= RestSeconds + DustSeconds;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;

        public Motion Current
        {
            get
            {
                var best = 0;
                for (var i = 1; i < _weights.Length; i++) if (_weights[i] > _weights[best]) best = i;
                return (Motion)best;
            }
        }

        public static Motion For(GiantMove move) => move switch
        {
            GiantMove.Cut => Motion.Cut,
            GiantMove.CutBack => Motion.CutBack,
            GiantMove.Spin => Motion.Spin,
            GiantMove.Overhead => Motion.Overhead,
            GiantMove.Thrust => Motion.Thrust,
            GiantMove.Bash => Motion.Bash,
            _ => Motion.Stomp
        };

        public static MapinguariActor Build(EnemyBrain brain)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/mapinguari");
            if (prefab == null) return null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var model = Instantiate(prefab, visual, false).transform;
            model.name = "mapinguari";
            var actor = brain.gameObject.AddComponent<MapinguariActor>();
            actor.Setup(brain, visual, model);
            return actor;
        }

        private void Setup(EnemyBrain brain, Transform visual, Transform model)
        {
            _brain = brain;
            _visual = visual;
            _model = model;
            var shader = Shader.Find("Zeldexile/Goblin");
            _skin = new Material(shader) { name = "Mapinguari", mainTexture = Resources.Load<Texture2D>("Models/Skinned/mapinguari_cor") };
            _stone = new Material(shader) { name = "Pedra do Mapinguari", mainTexture = Resources.Load<Texture2D>("Models/Skinned/mapinguari_pedra") };
            Renderer near = null, far = null, sword = null, shield = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var arm = r.name.EndsWith("_espada") || r.name.EndsWith("_escudo");
                r.sharedMaterial = arm ? _stone : _skin;
                // The blade sweeps far beyond the box of the bind pose.
                var box = r.localBounds;
                box.Expand(box.size.magnitude * 1.4f);
                r.localBounds = box;
                if (r.name.EndsWith("_lod")) far = r;
                else if (r.name.EndsWith("_espada")) { sword = r; FindTip(r); }
                else if (r.name.EndsWith("_escudo")) shield = r;
                else near = r;
            }

            if (near != null && far != null && sword != null && shield != null)
            {
                var lod = model.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.14f, new[] { near, sword, shield }), new LOD(0.004f, new[] { far, sword, shield }) });
                lod.RecalculateBounds();
            }
            else Debug.LogError("Mapinguari: malha ausente no modelo.");

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "cabeca": _head = t; break;
                    case "olho": Eye = t; break;
                    case "escudo": Shield = t; break;
                    case "arma": _blade = t; break;
                    case "pe_E": _footE = t; break;
                    case "pe_D": _footD = t; break;
                }

            // In the clip files the armature is the root, so their paths start at "raiz": the animator sits on it.
            var rig = model.Find("mapinguari_rig");
            if (rig == null) { Debug.LogError("Mapinguari: armadura ausente no modelo."); rig = model; }
            if (model.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("Mapinguari");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (Clips[i] == null) Clips[i] = Load(Files[i]);
                if (Clips[i] == null) { Debug.LogError("Mapinguari: clipe ausente " + Files[i]); continue; }
                _inputs[i] = AnimationClipPlayable.Create(_graph, Clips[i]);
                _inputs[i].SetApplyFootIK(false);
                _inputs[i].SetSpeed(0);
                _graph.Connect(_inputs[i], 0, _mixer, i);
            }

            AnimationPlayableOutput.Create(_graph, "Corpo", animator).SetSourcePlayable(_mixer);
            _weights[0] = 1f;
            _mixer.SetInputWeight(0, 1f);
            _graph.Play();
            _voice = new MapinguariVoice(gameObject);
            brain.CorpseSeconds = RestSeconds + DustSeconds;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.Revived += OnRevived;
            brain.LaidToRest += OnLaidToRest;
        }

        /// <summary>The point of the blade in its bone's own space: the farthest vertex of the sword.</summary>
        private void FindTip(SkinnedMeshRenderer sword)
        {
            var bone = Array.FindIndex(sword.bones, b => b != null && b.name == "arma");
            if (bone < 0 || !sword.sharedMesh.isReadable) { Debug.LogError("Mapinguari: ponta da lâmina não encontrada."); return; }
            var bind = sword.sharedMesh.bindposes[bone];
            foreach (var v in sword.sharedMesh.vertices)
            {
                var p = bind.MultiplyPoint3x4(v);
                if (p.sqrMagnitude > _tip.sqrMagnitude) _tip = p;
            }
        }

        private static AnimationClip Load(string name)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Animacoes/mapinguari_" + name))
                if (!clip.name.StartsWith("__preview")) return clip;
            return null;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_skin != null) Destroy(_skin);
            if (_stone != null) Destroy(_stone);
            _voice?.Dispose();
        }

        // ---------------------------------------------------------------- what the mind asks for

        /// <summary>Plays a motion once, from its start.</summary>
        public void Play(Motion motion, float fade)
        {
            _hold = null;
            _shot = motion;
            _times[(int)motion] = 0f;
            _fade = fade;
            if (motion == Motion.Notice) _voice.Say(MapinguariVoice.Line.Roar, 0.62f / Tempo);
            else if (motion == Motion.Mock) _voice.Say(MapinguariVoice.Line.Laugh, 1.0f);
            else if (motion >= Motion.Cut && motion <= Motion.Stomp) _voice.Say(MapinguariVoice.Line.Grunt, Mathf.Max(0f, MapinguariFight.Blow((GiantMove)(motion - Motion.Cut)).From - 0.28f) / Tempo);
        }

        /// <summary>Keeps a motion until <see cref="Release"/>.</summary>
        public void Hold(Motion motion, float fade)
        {
            _shot = null;
            _hold = motion;
            _times[(int)motion] = 0f;
            _fade = fade;
            if (motion == Motion.Stun) _voice.Say(MapinguariVoice.Line.Hurt, 0f);
        }

        public void Release()
        {
            if (_hold.HasValue) _fade = 0.34f;
            _hold = null;
        }

        public void Whoosh() => _voice.Noise(MapinguariVoice.Line.Swing, _blade.position, 0.8f);
        public void Slam() => _voice.Noise(MapinguariVoice.Line.Slam, _footE.position, 1f);

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            // Only a heavy blow moves it, and never out of an attack.
            if (amount >= health.Max * 0.03f && !_shot.HasValue && !_hold.HasValue)
            {
                Play(Motion.Hurt, 0.06f);
                _voice.Say(MapinguariVoice.Line.Hurt, 0f);
            }
        }

        private void OnDied(Health _)
        {
            Tempo = 1f;
            Play(Motion.Death, 0.12f);
            _deadFor = 0f;
            _fell = false;
            _voice.Say(MapinguariVoice.Line.Death, 0.1f);
        }

        private void OnLaidToRest()
        {
            _deadFor = RestSeconds + DustSeconds;
            _model.gameObject.SetActive(false);
        }

        private void OnRevived()
        {
            _deadFor = -1f;
            _shot = _hold = null;
            Array.Clear(_weights, 0, _weights.Length);
            _weights[0] = 1f;
            _visual.localRotation = Quaternion.identity;
            _visual.localPosition = Vector3.zero;
            _model.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- every frame

        private void Update()
        {
            if (_brain == null || !_graph.IsValid()) return;
            var due = _brain.Beat(out var dt);
            // Far away the pose is asked for step by step; near, the graph runs by itself.
            if (_brain.IsFar == _graph.IsPlaying())
            {
                if (_brain.IsFar) _graph.Stop();
                else _graph.Play();
            }

            if (!due) return;
            if (_deadFor >= 0f)
            {
                _deadFor += dt;
                if (IsDust && _model.gameObject.activeSelf) _model.gameObject.SetActive(false);
                if (!_fell && _deadFor >= 2.75f)
                {
                    _fell = true;
                    Slam();
                    GameFeel.AddTrauma(0.5f);
                    for (var i = 0; i < 8; i++)
                        LooseProps.Dust(transform.position + transform.forward * (i * 0.7f - 0.5f) + transform.right * (i % 2 * 2.4f - 1.2f) + Vector3.up * 0.2f, new Color(0.60f, 0.54f, 0.43f, 0.7f), 1.6f);
                }
            }

            if (_model.gameObject.activeSelf) Animate(dt);
            if (_brain.IsFar) _graph.Evaluate(0f);
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime / 0.16f);
            _burn = Mathf.MoveTowards(_burn, _brain.Health.IsBurning ? 1f : 0f, Time.deltaTime / 0.25f);
            // The eye and the veins of the stone fill with light before the ray.
            var glow = _deadFor >= 0f ? 0f : _hold == Motion.Ray ? 3.2f : _hold == Motion.Gather ? 2.6f : _hold == Motion.Stun ? 0.15f : BaseGlow;
            _glow = Mathf.MoveTowards(_glow, glow, Time.deltaTime * 2.4f);
            var dust = _deadFor < 0f ? 0f : Mathf.Clamp01((_deadFor - RestSeconds) / DustSeconds);
            Paint(_skin, dust);
            Paint(_stone, dust);
            _voice.Hum(_hold == Motion.Ray ? 1f : _hold == Motion.Gather ? 0.35f : 0f);
            _voice.Tick();
        }

        private void Paint(Material material, float dust)
        {
            material.SetFloat(Hurt, _flash * _flash * 0.7f);
            material.SetFloat(Burn, _burn);
            material.SetFloat(Glow, _glow);
            material.SetFloat(Dissolve, dust);
        }

        private static bool Loops(Motion m) => m == Motion.Idle || m == Motion.Walk || m == Motion.Charge || m == Motion.Turn || m == Motion.Ray || m == Motion.Guard || m == Motion.Stun;

        private void Animate(float dt)
        {
            Span<float> goal = stackalloc float[Files.Length];
            var scale = Mathf.Max(0.1f, _visual.localScale.y);
            _speed = Mathf.Lerp(_speed, _brain.Stride.magnitude / scale, 1f - Mathf.Exp(-7f * dt));
            _turning = Mathf.Lerp(_turning, Turning, 1f - Mathf.Exp(-6f * dt));
            if (_shot.HasValue)
            {
                var i = (int)_shot.Value;
                _times[i] += dt * Tempo;
                if (_shot != Motion.Death && _times[i] >= Clips[i].length - 0.16f)
                {
                    _shot = null;
                    _fade = 0.26f;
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
                var move = Mathf.Clamp01(_speed / (WalkSpeed * 0.7f));
                var run = Mathf.InverseLerp(WalkSpeed * 1.35f, RunSpeed * 0.8f, _speed);
                var turn = Mathf.Clamp01(_turning / 30f) * (1f - move);
                goal[(int)Motion.Idle] = (1f - move) * (1f - turn);
                goal[(int)Motion.Turn] = turn;
                goal[(int)Motion.Walk] = move * (1f - run);
                goal[(int)Motion.Charge] = move * run;
                _fade = Mathf.MoveTowards(_fade, 0.24f, dt);
                var was = _phase;
                _phase = Mathf.Repeat(_phase + _speed * dt / Mathf.Lerp(WalkCycle, RunCycle, run), 1f);
                // The left foot lands at the start of the cycle and the right one half a cycle later.
                if (move > 0.4f)
                {
                    if (_phase < was) Step(_footE, run);
                    else if (was < 0.5f && _phase >= 0.5f) Step(_footD, run);
                }

                _times[(int)Motion.Turn] = Mathf.Repeat(_times[(int)Motion.Turn] + dt * Mathf.Clamp(_turning / 55f, 0.6f, 1.3f), Clips[(int)Motion.Turn].length);
            }

            if (!Held.HasValue)
            {
                _times[(int)Motion.Walk] = _phase * Clips[(int)Motion.Walk].length;
                _times[(int)Motion.Charge] = _phase * Clips[(int)Motion.Charge].length;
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

        private void Step(Transform foot, float run)
        {
            var at = foot.position;
            at.y = transform.position.y + 0.1f;
            LooseProps.Dust(at, new Color(0.60f, 0.54f, 0.43f, 0.5f), 0.9f);
            _voice.Noise(MapinguariVoice.Line.Step, at, 0.55f + 0.3f * run);
            if (_brain.Target != null)
                GameFeel.AddTrauma((0.10f + 0.10f * run) * Mathf.Clamp01(1f - Vector3.Distance(_brain.Target.position, at) / 22f));
        }

        private void LateUpdate()
        {
            if (_head == null || _brain == null || !_model.gameObject.activeSelf || !_brain.Beat(out var beat)) return;
            // The head follows; during a blow it only leans toward the target, so the body leads.
            float yaw = 0f, pitch = 0f;
            var free = Regard.HasValue && !_brain.Health.IsDead && !Held.HasValue && _hold != Motion.Stun && _shot != Motion.Notice && _shot != Motion.Spin;
            if (free)
            {
                var local = transform.InverseTransformPoint(Regard.Value) - transform.InverseTransformPoint(Eye.position);
                var k = _shot.HasValue && _shot != Motion.Mock ? 0.35f : 1f;
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -55f, 55f) * k;
                pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -50f, 26f) * k;
            }

            var ease = 1f - Mathf.Exp(-5f * beat);
            _look = Mathf.Lerp(_look, yaw, ease);
            _tilt = Mathf.Lerp(_tilt, pitch, ease);
            if (Mathf.Abs(_look) + Mathf.Abs(_tilt) < 0.05f) return;
            _head.rotation = Quaternion.AngleAxis(_look, transform.up) * Quaternion.AngleAxis(_tilt, transform.right) * _head.rotation;
        }
    }
}
