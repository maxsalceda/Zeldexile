using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Goblin do Mato: the skinned model of Tools/Goblin, its twelve hand-keyed clips mixed in one
    /// Playables graph, the weapon in its fist, the head that follows its target, the voice and the material states
    /// (hurt, frozen, burning, dust). It only reads <see cref="EnemyBrain"/>; all decisions stay there.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class GoblinActor : MonoBehaviour
    {
        public enum Motion { Idle, Fidget, Walk, Run, Notice, AttackHigh, AttackWide, Hurt, Stun, Sleep, Death, Bow }

        private static readonly string[] Files =
            { "parado", "fucar", "andar", "correr", "notar", "ataque_1", "ataque_2", "ferido", "atordoado", "dormir", "morrer", "arco" };

        /// <summary>Ground covered by one cycle of the clips, before the model's scale (m); see gob_anima.py.</summary>
        private const float WalkCycle = 1.6f * 0.72f, RunCycle = 3.2f * 0.50f;
        private const float WalkSpeed = 1.6f, RunSpeed = 3.2f;
        /// <summary>How long the body lies on the ground, and how long it takes to become dust.</summary>
        public const float RestSeconds = 2.6f, DustSeconds = 1.1f;

        private static readonly int Hurt = Shader.PropertyToID("_Hurt"), Frost = Shader.PropertyToID("_Frost"),
            Burn = Shader.PropertyToID("_Burn"), Dissolve = Shader.PropertyToID("_Dissolve"), SkinTint = Shader.PropertyToID("_SkinTint");
        private static readonly AnimationClip[] Clips = new AnimationClip[Files.Length];

        private EnemyBrain _brain;
        private Transform _model, _visual, _head, _fist, _offFist, _wrist;
        private Mesh _bowMesh;
        private Vector3[] _bowShape;
        private GameObject _nocked;
        private float _bowWeight;
        private Material _skin;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _inputs = new AnimationClipPlayable[Files.Length];
        private readonly float[] _weights = new float[Files.Length], _times = new float[Files.Length];
        private Motion? _shot;
        private float _fade = 0.14f, _speed, _phase, _flash, _frost, _burn, _look, _tilt, _nextFidget, _deadFor = -1f;
        private bool _swing;
        private WeaponInstance _shown;
        private GameObject _gear;
        private GoblinVoice _voice;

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
        public Transform Fist => _fist;
        public bool IsDust => _deadFor >= RestSeconds + DustSeconds;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;

        public static GoblinActor Build(EnemyBrain brain)
        {
            var prefab = Resources.Load<GameObject>("Models/Skinned/goblin");
            if (prefab == null) return null;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var model = Instantiate(prefab, visual, false).transform;
            model.name = "goblin";
            var actor = brain.gameObject.AddComponent<GoblinActor>();
            actor.Setup(brain, visual, model);
            return actor;
        }

        private void Setup(EnemyBrain brain, Transform visual, Transform model)
        {
            _brain = brain;
            _visual = visual;
            _model = model;
            _skin = new Material(Shader.Find("Zeldexile/Goblin")) { name = "Goblin", mainTexture = Resources.Load<Texture2D>("Models/Skinned/goblin_cor") };
            // The skin is drawn in cut shapes (Tools/Goblin/gob_tinta.py): the light must end in an edge as sharp as theirs.
            _skin.SetFloat("_BandSoftness", 0.035f);
            Renderer near = null, far = null;
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = _skin;
                // The fall and the jump leave the bind pose's box.
                var box = r.localBounds;
                box.Expand(box.size.magnitude * 0.8f);
                r.localBounds = box;
                if (r.name.EndsWith("_lod")) far = r; else near = r;
            }

            if (near != null && far != null)
            {
                var lod = model.gameObject.AddComponent<LODGroup>();
                // The box above is almost three times the goblin, so 0.45 of it is about 16 m away, 70 pixels of goblin.
                lod.SetLODs(new[] { new LOD(0.45f, new[] { near }), new LOD(0.006f, new[] { far }) });
                lod.RecalculateBounds();
            }

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "cabeca") _head = t;
                else if (t.name == "arma") _fist = t;
                else if (t.name == "mao_E") _wrist = t;
            }

            MirrorFist();

            // In the clip files the armature is the root, so their paths start at "raiz": the animator must sit on the
            // armature node, not on the model above it (there, the root's axis rotation would lay the body down).
            var rig = model.Find("goblin_rig");
            if (rig == null) { Debug.LogError("Goblin: armadura ausente no modelo."); rig = model; }
            if (model.TryGetComponent<Animator>(out var imported)) DestroyImmediate(imported);
            var animator = rig.gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("Goblin");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, Files.Length);
            for (var i = 0; i < Files.Length; i++)
            {
                if (Clips[i] == null) Clips[i] = Load(Files[i]);
                if (Clips[i] == null) { Debug.LogError("Goblin: clipe ausente " + Files[i]); continue; }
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
            _voice = new GoblinVoice(gameObject, 0.94f + seed % 1f * 0.16f);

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
            foreach (var clip in Resources.LoadAll<AnimationClip>("Models/Skinned/Animacoes/goblin_" + name))
                if (!clip.name.StartsWith("__preview")) return clip;
            return null;
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_skin != null) Destroy(_skin);
            if (_bowMesh != null) Destroy(_bowMesh);
            _voice?.Dispose();
        }

        /// <summary>The bow is held in the left hand: the right fist's handle, mirrored in the bind pose.</summary>
        private void MirrorFist()
        {
            if (_fist == null || _wrist == null) return;
            Vector3 Across(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            _offFist = new GameObject("arma_E").transform;
            _offFist.SetParent(_wrist, false);
            _offFist.position = _visual.TransformPoint(Across(_visual.InverseTransformPoint(_fist.position)));
            _offFist.rotation = Quaternion.LookRotation(_visual.TransformDirection(Across(_visual.InverseTransformDirection(_fist.forward))),
                _visual.TransformDirection(Across(_visual.InverseTransformDirection(_fist.up))));
        }

        /// <summary>Archers are the white ones, whatever their tier: they must be told apart from afar.</summary>
        public void Dye(EnemyTier tier, bool archer)
        {
            Dye(tier);
            if (archer) _skin.SetColor(SkinTint, new Color(0.80f, 0.79f, 0.76f, 0.94f));
        }

        /// <summary>The tier is read from the skin, as the GDD asks: olive, river blue, charred, moon silver.</summary>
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
            if (_brain.IsArcher && _brain.Weapon != null)
            {
                Shoot(Motion.Bow, 0.12f);
                return;
            }

            Shoot(_swing ? Motion.AttackWide : Motion.AttackHigh, 0.09f);
            _swing = !_swing;
            _voice.Say(GoblinVoice.Line.Attack, 0.34f);
        }

        private void OnNotice()
        {
            Shoot(Motion.Notice, 0.07f);
            _voice.Say(GoblinVoice.Line.Notice, 0.08f);
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            // A committed swing is not interrupted: the player must dodge or guard it.
            if (!_brain.IsWindingUp) Shoot(Motion.Hurt, 0.04f);
            _voice.Say(GoblinVoice.Line.Hurt, 0f);
        }

        private void OnDied(Health _)
        {
            Shoot(Motion.Death, 0.06f);
            _deadFor = 0f;
            _voice.Say(GoblinVoice.Line.Death, 0f);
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

            if (_model.gameObject.activeSelf)
            {
                Animate(dt);
                Dress();
                if (_gear != null && _gear.activeSelf == _brain.IsRemote) _gear.SetActive(!_brain.IsRemote);
            }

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
                if (_shot != Motion.Death && _times[i] >= Clips[i].length - 0.10f)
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
            else if (_brain.IsSleeping && _speed < 0.2f)
            {
                goal[(int)Motion.Sleep] = 1f;
                _fade = 0.45f;
            }
            else
            {
                var move = Mathf.Clamp01(_speed / (WalkSpeed * 0.75f));
                var run = Mathf.InverseLerp(WalkSpeed * 1.15f, RunSpeed * 0.85f, _speed);
                var fidget = Motion.Idle;
                if (_brain.IsAware || _speed > 0.1f) _nextFidget = Time.time + 3f;
                else if (Time.time > _nextFidget)
                {
                    if (_times[(int)Motion.Fidget] == 0f || Time.time < _nextFidget + Clips[(int)Motion.Fidget].length - 0.2f) fidget = Motion.Fidget;
                    else _nextFidget = Time.time + UnityEngine.Random.Range(4f, 9f);
                }

                goal[(int)fidget] = 1f - move;
                goal[(int)Motion.Walk] = move * (1f - run);
                goal[(int)Motion.Run] = move * run;
                _fade = Mathf.MoveTowards(_fade, 0.16f, dt);
                // Both gaits share one phase, so the feet never cross while the speed changes.
                _phase = Mathf.Repeat(_phase + _speed * dt / Mathf.Lerp(WalkCycle, RunCycle, run), 1f);
            }

            if (!Held.HasValue)
            {
                _times[(int)Motion.Walk] = _phase * Clips[(int)Motion.Walk].length;
                _times[(int)Motion.Run] = _phase * Clips[(int)Motion.Run].length;
            }

            Loop(Motion.Idle, dt);
            Loop(Motion.Stun, dt);
            Loop(Motion.Sleep, dt);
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

        /// <summary>What the brain carries is what the fist shows: the same mesh that drops to the ground.</summary>
        private void Dress()
        {
            // A fallen goblin lets go: its weapon is already on the ground as loot.
            var held = _brain.Health.IsDead ? null : _brain.Weapon;
            if (_fist == null || ReferenceEquals(_shown, held)) return;
            if (_gear != null) Destroy(_gear);
            _gear = null;
            _shown = held;
            if (_shown == null || _shown.Class == WeaponClass.Shield) return;
            if (_shown.Class == WeaponClass.Bow)
            {
                String(_shown);
                return;
            }

            // The bone's Y runs up the handle; gear meshes run along Z, with the display face on Y.
            var piece = TravelGear.Piece(_shown.Name, _fist, Vector3.zero, Quaternion.LookRotation(Vector3.up, Vector3.forward));
            piece.sharedMesh = TravelGear.For(_shown.Definition).hand;
            piece.transform.localScale = Vector3.one * (_visual.lossyScale.y / Mathf.Max(0.0001f, _fist.lossyScale.y)) * 0.86f;
            _gear = piece.gameObject;
        }

        private const float BowScale = 0.74f;

        private void String(WeaponInstance bow)
        {
            if (_offFist == null) return;
            var scale = Vector3.one * (BowScale * _visual.lossyScale.y / Mathf.Max(0.0001f, _offFist.lossyScale.y));
            var piece = TravelGear.Piece(bow.Name, _offFist, Vector3.zero, Quaternion.identity);
            if (_bowMesh == null)
            {
                _bowMesh = Instantiate(HeroBow.RestMesh());
                _bowMesh.MarkDynamic();
                _bowShape = new Vector3[_bowMesh.vertexCount];
            }

            piece.sharedMesh = _bowMesh;
            piece.transform.localScale = scale;
            var arrow = TravelGear.Piece("Flecha", piece.transform, Vector3.zero, Quaternion.identity);
            arrow.sharedMesh = TravelGear.Arrow();
            _nocked = arrow.gameObject;
            _nocked.SetActive(false);
            _gear = piece.gameObject;
            _bowWeight = -1f;
        }

        // Loose in the hand the bow hangs along the fist; drawn, it stands upright and points where the body faces,
        // and the string follows the right hand. Clip marks in seconds, shared with gob_anima.py.
        private const float Nock = 0.30f, Drawn = 0.62f, Release = 0.95f;

        private void BendBow()
        {
            if (_gear == null || _nocked == null || _bowMesh == null) return;
            var i = (int)Motion.Bow;
            var at = _times[i];
            var aim = _weights[i] * Mathf.SmoothStep(0f, 1f, (at - 0.08f) / 0.28f) * Mathf.SmoothStep(1f, 0f, (at - 1.12f) / 0.22f);
            var bow = _gear.transform;
            // The fist's Y runs along the handle, and the belly of the bow faces the forearm.
            var forearm = _offFist.position - _wrist.parent.position;
            var rest = Quaternion.LookRotation(Vector3.ProjectOnPlane(forearm, _offFist.up), _offFist.up);
            var target = _visual.forward;
            if (_brain.Target != null && !Held.HasValue)
            {
                var to = _brain.Target.position + Vector3.up - _offFist.position;
                if (Vector3.Dot(to.normalized, target) > 0.5f) target = to.normalized;
            }

            bow.rotation = Quaternion.Slerp(rest, Quaternion.LookRotation(target, Vector3.up), aim);
            var pull = at < Release && at > Nock ? Mathf.SmoothStep(0f, 1f, (at - Nock) / (Drawn - Nock)) * aim : 0f;
            var held = at > 0.16f && at < Release && _weights[i] > 0.3f;
            if (_nocked.activeSelf != held) _nocked.SetActive(held);
            // The nock travels from the braced string to the full draw (see HeroBow).
            if (held) _nocked.transform.localPosition = BowPose.Shelf + Vector3.back * Mathf.Lerp(0.165f, 0.72f, pull);
            if (Mathf.Abs(pull - _bowWeight) < 0.002f) return;
            _bowWeight = pull;
            var (braced, full) = HeroBow.Flex();
            for (var k = 0; k < _bowShape.Length; k++) _bowShape[k] = Vector3.LerpUnclamped(braced[k], full[k], pull);
            _bowMesh.vertices = _bowShape;
            _bowMesh.RecalculateNormals();
            _bowMesh.RecalculateBounds();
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
            BendBow();
            // The eyes lead: the head turns to the target while it walks or waits, and lets go during a swing.
            float yaw = 0f, pitch = 0f;
            var free = _brain.IsAware && !_brain.Health.IsDead && !_brain.IsStunned && !_brain.IsWindingUp && !Held.HasValue;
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
