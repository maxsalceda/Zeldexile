using System;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The body of the Geleca do Aguapé: a round drop of see-through gel with two eyes and an aguapé seed at its heart.
    /// It has no bones. Everything it does is squash and stretch: it gathers itself, hops (and only covers ground
    /// while in the air), throws its whole body at the target, trembles when hit and bursts into drops. It shows
    /// itself only by day: at sunset it runs back into the ground, at sunrise it wells up at home again.
    /// It only reads <see cref="EnemyBrain"/>, and tells it when the hop is in the air.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public sealed class GelecaActor : MonoBehaviour
    {
        public enum Motion { Rest, Hop, Notice, Gather, Lunge, Cling, Recoil, Stun, Splat, Melt }

        /// <summary>One hop, from gathering to settling; the part of it spent in the air.</summary>
        public const float HopSeconds = 0.72f, AirFrom = 0.28f, AirTo = 0.80f;
        /// <summary>The burst, then the puddle that fades; and how long it takes to run into the ground or well up.</summary>
        public const float SplatSeconds = 0.30f, FadeSeconds = 0.85f, MeltSeconds = 1.5f;
        /// <summary>How high on the target it clings (m), and how long the jump back takes.</summary>
        private const float ClingHeight = 0.66f, RecoilSeconds = 0.5f;
        private const float RestSeconds = 1.7f, NoticeSeconds = 0.5f, LungeSeconds = 0.46f, LungeLead = 0.12f;
        private const float Radius = 0.42f;

        private static readonly int ColorId = Shader.PropertyToID("_Color"), DeepId = Shader.PropertyToID("_Deep"),
            OpacityId = Shader.PropertyToID("_Opacity"), WobbleId = Shader.PropertyToID("_Wobble"), PhaseId = Shader.PropertyToID("_Phase"),
            HurtId = Shader.PropertyToID("_Hurt"), FrostId = Shader.PropertyToID("_Frost"), BurnId = Shader.PropertyToID("_Burn"),
            FadeId = Shader.PropertyToID("_Fade");

        private static Mesh _blob, _ball;
        private static Material _ink, _glint, _seedTint;

        /// <summary>What the gel is doing to its shape at one instant.</summary>
        private struct Shape
        {
            /// <summary>Height against the resting height; the width answers so the volume stays.</summary>
            public float Squash;
            /// <summary>Extra width, for a body that spreads on the ground.</summary>
            public float Spread;
            public float Lift, Reach, Lean, Roll;
        }

        private struct Drop
        {
            public Transform Body;
            public Vector3 Speed;
            public float Life, Size;
        }

        private EnemyBrain _brain;
        private CharacterController _controller;
        private Transform _visual, _body, _seed;
        private readonly Transform[] _eyes = new Transform[2];
        private Renderer[] _renderers;
        private Material _gel;
        private GelecaVoice _voice;
        private readonly Drop[] _drops = new Drop[8];
        private Motion _current;
        private float _squash = 1f, _squashSpeed, _rest, _hop = -1f, _hopHeight, _notice = -1f, _windup = 0.7f, _lunge = -1f, _reach;
        private float _deadFor = -1f, _presence = 1f, _flash, _frost, _burn, _blink, _nextBlink, _stun, _seedTime;
        private bool _away, _hidden;
        private float _cling, _recoil = -1f;
        private Color _light = new Color(0.42f, 0.93f, 0.80f);

        /// <summary>What the body is doing now.</summary>
        public Motion Current => _current;
        /// <summary>The burst is over and nothing is left to see.</summary>
        public bool IsGone => _deadFor >= SplatSeconds + FadeSeconds;
        /// <summary>In the ground, waiting for the sun.</summary>
        public bool IsAway => _away;
        /// <summary>A capture can hold one motion at a chosen instant (normalized time).</summary>
        [NonSerialized] public (Motion motion, float at)? Held;

        public static GelecaActor Build(EnemyBrain brain)
        {
            var shader = Shader.Find("Zeldexile/Slime");
            var core = Shader.Find("Zeldexile/SlimeCore");
            if (shader == null || core == null)
            {
                Debug.LogError("Geleca: shader ausente.");
                return null;
            }

            if (_blob == null)
            {
                _blob = Blob("Geleca", 0.24f, 26, 16);
                _ball = Blob("Geleca gota", 1f, 12, 8);
                _ink = new Material(core) { name = "Geleca olho", color = new Color(0.07f, 0.09f, 0.16f) };
                _glint = new Material(core) { name = "Geleca brilho", color = new Color(1.5f, 1.5f, 1.5f) };
                _seedTint = new Material(core) { name = "Geleca semente", color = new Color(0.66f, 0.52f, 0.92f) };
            }

            var visual = new GameObject("Visual").transform;
            visual.SetParent(brain.transform, false);
            var actor = brain.gameObject.AddComponent<GelecaActor>();
            actor.Setup(brain, visual, shader);
            return actor;
        }

        private void Setup(EnemyBrain brain, Transform visual, Shader shader)
        {
            _brain = brain;
            _visual = visual;
            _controller = brain.GetComponent<CharacterController>();
            var seed = Mathf.Abs(brain.transform.position.x * 1.7f + brain.transform.position.z * 0.9f);
            _gel = new Material(shader) { name = "Geleca" };
            _gel.SetFloat(PhaseId, seed % 6.28f);
            _body = Part("corpo", visual, _blob, _gel, Vector3.zero, Vector3.one * Radius, true);

            // Inside the gel, in the body's own measures (1 = the radius): the seed low in the middle, the eyes
            // just behind the front wall.
            _seed = Part("semente", _body, _ball, _seedTint, new Vector3(0f, 0.36f, -0.34f), new Vector3(0.17f, 0.22f, 0.17f), false);
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                _eyes[i] = Part("olho", _body, _ball, _ink, new Vector3(side * 0.30f, 0.74f, 0.70f), new Vector3(0.13f, 0.21f, 0.08f), false);
                _eyes[i].localRotation = Quaternion.Euler(-8f, side * 22f, 0f);
                Part("brilho", _eyes[i], _ball, _glint, new Vector3(-0.30f, 0.42f, 0.75f), new Vector3(0.34f, 0.26f, 0.30f), false);
            }

            for (var i = 0; i < _drops.Length; i++)
            {
                _drops[i].Body = Part("gota", transform, _ball, _gel, Vector3.zero, Vector3.one * 0.05f, false);
                _drops[i].Body.gameObject.SetActive(false);
            }

            _renderers = GetComponentsInChildren<Renderer>(true);
            // What is inside the gel goes first, then the eyes, and the body when it is only a few pixels tall.
            var gel = _body.GetComponent<Renderer>();
            var lod = visual.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]
            {
                new LOD(0.016f, visual.GetComponentsInChildren<Renderer>(true)),
                new LOD(0.008f, new[] { gel, _eyes[0].GetComponent<Renderer>(), _eyes[1].GetComponent<Renderer>() }),
                new LOD(0.003f, new[] { gel })
            });
            lod.RecalculateBounds();
            _rest = seed % RestSeconds;
            _nextBlink = 1.5f + seed % 3f;
            _voice = new GelecaVoice(gameObject, 0.9f + seed % 1f * 0.25f);

            brain.CorpseSeconds = SplatSeconds + FadeSeconds;
            brain.Attacked += OnAttack;
            brain.Noticed += OnNotice;
            brain.Health.Damaged += OnHurt;
            brain.Health.Died += OnDied;
            brain.Revived += OnRevived;
            brain.LaidToRest += OnLaidToRest;
            brain.Released += OnReleased;
        }

        private static Transform Part(string name, Transform parent, Mesh mesh, Material material, Vector3 at, Vector3 scale, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>
        /// A ball of radius 1 whose lower half is pressed to <paramref name="under"/> of its height and which sits on
        /// y = 0 (1 leaves it a plain ball around the origin). UV.y is the height, 0 at the base and 1 at the top.
        /// </summary>
        private static Mesh Blob(string name, float under, int around, int rings)
        {
            var whole = under >= 1f;
            var vertices = new Vector3[around * (rings - 1) + 2];
            var uv = new Vector2[vertices.Length];
            var height = 1f + under;
            Vector3 At(float y, float r, float turn)
            {
                // The pressed half bulges a little, like a drop resting on a table.
                var wide = y < 0f && !whole ? r * (1f + 0.06f * (1f - r)) : r;
                return new Vector3(Mathf.Cos(turn) * wide, whole ? y : (y < 0f ? y * under : y) + under, Mathf.Sin(turn) * wide);
            }

            vertices[0] = At(-1f, 0f, 0f);
            for (var ring = 1; ring < rings; ring++)
            {
                var lat = Mathf.PI * (ring / (float)rings - 0.5f);
                for (var k = 0; k < around; k++)
                    vertices[1 + (ring - 1) * around + k] = At(Mathf.Sin(lat), Mathf.Cos(lat), k * Mathf.PI * 2f / around);
            }

            vertices[vertices.Length - 1] = At(1f, 0f, 0f);
            for (var i = 0; i < vertices.Length; i++) uv[i] = new Vector2(0.5f, whole ? vertices[i].y * 0.5f + 0.5f : vertices[i].y / height);

            var triangles = new int[around * (rings - 1) * 6];
            var t = 0;
            for (var k = 0; k < around; k++)
            {
                var next = (k + 1) % around;
                triangles[t++] = 0;
                triangles[t++] = 1 + k;
                triangles[t++] = 1 + next;
                var top = 1 + (rings - 2) * around;
                triangles[t++] = vertices.Length - 1;
                triangles[t++] = top + next;
                triangles[t++] = top + k;
                for (var ring = 0; ring < rings - 2; ring++)
                {
                    var a = 1 + ring * around + k;
                    var b = 1 + ring * around + next;
                    triangles[t++] = a;
                    triangles[t++] = a + around;
                    triangles[t++] = b;
                    triangles[t++] = b;
                    triangles[t++] = a + around;
                    triangles[t++] = b + around;
                }
            }

            var mesh = new Mesh { name = name, vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // The gel trembles and the shell of the ink line is larger than the body.
            var box = mesh.bounds;
            box.Expand(0.3f);
            mesh.bounds = box;
            return mesh;
        }

        private void OnDestroy()
        {
            if (_gel != null) Destroy(_gel);
            _voice?.Dispose();
        }

        /// <summary>The tier is read from the water: lake green, deep blue, night ink, moon silver.</summary>
        public void Dye(EnemyTier tier)
        {
            var (light, deep, opacity) = tier switch
            {
                EnemyTier.Blue => (new Color(0.45f, 0.76f, 0.99f), new Color(0.08f, 0.25f, 0.68f), 0.50f),
                EnemyTier.Black => (new Color(0.34f, 0.54f, 0.62f), new Color(0.04f, 0.11f, 0.19f), 0.64f),
                EnemyTier.Silver => (new Color(0.88f, 0.97f, 0.97f), new Color(0.44f, 0.64f, 0.72f), 0.50f),
                _ => (new Color(0.42f, 0.93f, 0.80f), new Color(0.05f, 0.44f, 0.56f), 0.46f)
            };
            _light = light;
            _gel.SetColor(ColorId, light);
            _gel.SetColor(DeepId, deep);
            _gel.SetFloat(OpacityId, opacity);
        }

        private void OnAttack()
        {
            _windup = Mathf.Max(0.2f, _brain.WindupRemaining);
            _hop = -1f;
            _lunge = -1f;
            _voice.Say(GelecaVoice.Line.Attack, _windup - 0.22f);
        }

        private void OnReleased()
        {
            _recoil = 0f;
            _lunge = _hop = -1f;
            _voice.Say(GelecaVoice.Line.Hop, RecoilSeconds * 0.8f);
        }

        private void OnNotice()
        {
            _notice = 0f;
            _hop = -1f;
        }

        private void OnHurt(Health health, float amount, Element element)
        {
            _flash = 1f;
            if (health.IsDead || health.Current <= 0f) return;
            // The blow goes through the gel as a wave; a gathered leap is not interrupted.
            _squashSpeed -= 5.5f;
            Spray(3, 1.6f);
            _voice.Say(GelecaVoice.Line.Hurt, 0f);
        }

        private void OnDied(Health _)
        {
            _deadFor = 0f;
            _hop = _lunge = _notice = _recoil = -1f;
            _brain.Gait = 1f;
            Spray(_drops.Length, 3.2f);
            _voice.Say(GelecaVoice.Line.Death, 0f);
        }

        private void OnLaidToRest()
        {
            _deadFor = SplatSeconds + FadeSeconds;
            _brain.Gait = 1f;
            Show(false);
        }

        private void OnRevived()
        {
            _deadFor = -1f;
            _squash = 1f;
            _squashSpeed = 0f;
            _presence = 0f;
            _away = false;
            _brain.enabled = true;
        }

        /// <summary>Drops thrown off the body, in the body's own gel.</summary>
        private void Spray(int count, float force)
        {
            var size = _visual.localScale.y;
            for (var i = 0; i < _drops.Length && count > 0; i++)
            {
                if (_drops[i].Life > 0f) continue;
                count--;
                var turn = UnityEngine.Random.value * Mathf.PI * 2f;
                var flat = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                _drops[i].Life = UnityEngine.Random.Range(0.45f, 0.75f);
                _drops[i].Size = UnityEngine.Random.Range(0.035f, 0.075f) * size;
                _drops[i].Speed = flat * (force * UnityEngine.Random.Range(0.45f, 1f)) + Vector3.up * (force * UnityEngine.Random.Range(0.7f, 1.2f));
                _drops[i].Body.position = transform.position + (Vector3.up * 0.3f + flat * 0.25f) * size;
                _drops[i].Body.gameObject.SetActive(!_hidden);
            }
        }

        private static float Ease(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        /// <summary>The shape of one motion at a moment of it (0..1).</summary>
        private static Shape ShapeOf(Motion motion, float t, float hopHeight, float reach)
        {
            var s = new Shape { Squash = 1f, Spread = 1f };
            switch (motion)
            {
                case Motion.Rest: // breathing
                    s.Squash = 1f + 0.045f * Mathf.Sin(t * Mathf.PI * 2f);
                    break;
                case Motion.Hop:
                    if (t < AirFrom) s.Squash = Mathf.Lerp(1f, 0.68f, Ease(t / AirFrom));
                    else if (t < AirTo)
                    {
                        var p = (t - AirFrom) / (AirTo - AirFrom);
                        s.Lift = hopHeight * 4f * p * (1f - p);
                        // Long as it leaves the ground, round at the top, gathering again as it comes down.
                        s.Squash = Mathf.Lerp(1.30f, 0.96f, Ease(p));
                        s.Lean = 9f * Mathf.Sin(p * Mathf.PI * 2f);
                    }
                    else s.Squash = Mathf.Lerp(0.66f, 1f, Ease((t - AirTo) / (1f - AirTo)));
                    break;
                case Motion.Notice: // a start: up and round-eyed
                    s.Squash = 1f + 0.34f * Mathf.Sin(Mathf.Min(1f, t * 1.6f) * Mathf.PI);
                    s.Lift = 0.14f * Mathf.Sin(Mathf.Min(1f, t * 1.6f) * Mathf.PI);
                    break;
                case Motion.Gather: // pressed flat and leaning back, shaking harder as the leap comes
                    s.Squash = Mathf.Lerp(1f, 0.56f, Ease(t * 1.25f)) + 0.022f * t * Mathf.Sin(t * 58f);
                    s.Lean = -11f * Ease(t * 1.4f);
                    break;
                case Motion.Lunge: // out in an arc, the slap, and back
                    {
                        var go = Mathf.Clamp01(t / 0.36f);
                        var back = Mathf.Clamp01((t - 0.36f) / 0.64f);
                        s.Reach = reach * (t < 0.36f ? 1f - (1f - go) * (1f - go) : 1f - Ease(back));
                        s.Lift = 0.30f * Mathf.Sin(go * Mathf.PI) + 0.12f * Mathf.Sin(back * Mathf.PI);
                        s.Squash = t < 0.36f ? Mathf.Lerp(1.36f, 0.72f, go * go) : Mathf.Lerp(0.72f, 1f, Ease(back * 1.6f));
                        s.Lean = t < 0.36f ? Mathf.Lerp(24f, 6f, go) : 6f * (1f - back);
                    }
                    break;
                case Motion.Cling: // pressed onto the target, squeezing once a second as it drinks
                    {
                        var gulp = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f)), 2f);
                        s.Lift = ClingHeight;
                        s.Squash = 1.06f - 0.22f * gulp;
                        s.Lean = 26f;
                        s.Reach = 0.10f;
                    }
                    break;
                case Motion.Recoil: // lets go: off the target in an arc, long in the air, flat on the ground
                    s.Lift = ClingHeight * (1f - Ease(t * 1.15f)) + 0.30f * Mathf.Sin(t * Mathf.PI);
                    s.Squash = t < 0.8f ? Mathf.Lerp(1.30f, 1.0f, t / 0.8f) : Mathf.Lerp(0.66f, 1f, Ease((t - 0.8f) / 0.2f));
                    s.Lean = -18f * (1f - t);
                    break;
                case Motion.Stun: // slumped, rocking
                    s.Squash = 0.76f + 0.04f * Mathf.Sin(t * Mathf.PI * 2f);
                    s.Roll = 9f * Mathf.Sin(t * Mathf.PI * 2f);
                    break;
                case Motion.Splat: // bursts flat
                    s.Squash = Mathf.Lerp(1f, 0.13f, 1f - (1f - t) * (1f - t));
                    s.Spread = Mathf.Lerp(1f, 1.25f, t);
                    break;
                case Motion.Melt: // runs into the ground
                    s.Squash = Mathf.Lerp(1f, 0.10f, Ease(t));
                    s.Spread = Mathf.Lerp(1f, 1.15f, t);
                    break;
            }

            return s;
        }

        private void Update()
        {
            if (_brain == null || !_brain.Beat(out var beat)) return;
            var health = _brain.Health;
            var frozen = health.IsFrozen && !health.IsDead;
            var dt = frozen ? 0f : beat;
            Daylight(dt);
            Scatter(Time.deltaTime);
            if (_away) return;

            Shape shape;
            var spring = true;
            _brain.Gait = 0f;
            if (Held.HasValue)
            {
                _current = Held.Value.motion;
                shape = ShapeOf(_current, Held.Value.at, 0.32f, 0.9f);
                spring = false;
            }
            else if (_deadFor >= 0f)
            {
                _deadFor += dt;
                _current = Motion.Splat;
                shape = ShapeOf(Motion.Splat, Mathf.Clamp01(_deadFor / SplatSeconds), 0f, 0f);
                spring = false;
            }
            else if (_brain.IsLatched)
            {
                _hop = _lunge = _notice = _recoil = -1f;
                var before = _cling;
                _cling += dt;
                // One squeeze for each point it drinks.
                if (Mathf.Floor(before + 0.75f) != Mathf.Floor(_cling + 0.75f)) _voice.Say(GelecaVoice.Line.Hop, 0f);
                _current = Motion.Cling;
                shape = ShapeOf(Motion.Cling, Mathf.Repeat(_cling, 1f), 0f, 0f);
            }
            else if (_recoil >= 0f)
            {
                _recoil += dt / RecoilSeconds;
                _current = Motion.Recoil;
                shape = ShapeOf(Motion.Recoil, Mathf.Min(1f, _recoil), 0f, 0f);
                spring = _recoil >= 0.8f;
                if (_recoil >= 1f) _recoil = -1f;
            }
            else if (_brain.IsStunned)
            {
                _hop = _lunge = _notice = -1f;
                _stun = Mathf.Repeat(_stun + dt / 1.1f, 1f);
                _current = Motion.Stun;
                shape = ShapeOf(Motion.Stun, _stun, 0f, 0f);
            }
            else if (_lunge >= 0f || _brain.IsWindingUp)
            {
                if (_lunge < 0f && _brain.WindupRemaining <= LungeLead)
                {
                    // The leap starts a moment before the blow counts, so the body arrives with it.
                    _lunge = 0f;
                    var gap = _brain.Target != null ? Vector3.Distance(_brain.Target.position, transform.position) : 1.2f;
                    _reach = Mathf.Clamp(gap - 0.55f, 0.3f, 1.3f) / Mathf.Max(0.1f, _visual.localScale.y);
                }

                if (_lunge >= 0f)
                {
                    _lunge += dt / LungeSeconds;
                    _current = Motion.Lunge;
                    shape = ShapeOf(Motion.Lunge, Mathf.Min(1f, _lunge), 0f, _reach);
                    spring = false;
                    if (_lunge >= 1f) _lunge = -1f;
                }
                else
                {
                    _current = Motion.Gather;
                    shape = ShapeOf(Motion.Gather, 1f - Mathf.Clamp01(_brain.WindupRemaining / _windup), 0f, 0f);
                }
            }
            else if (_notice >= 0f)
            {
                _notice += dt / NoticeSeconds;
                _current = Motion.Notice;
                shape = ShapeOf(Motion.Notice, Mathf.Min(1f, _notice), 0f, 0f);
                if (_notice >= 1f) _notice = -1f;
            }
            else
            {
                var wish = _brain.Intent.magnitude;
                if (_hop < 0f && wish > 0.2f && _presence >= 1f)
                {
                    _hop = 0f;
                    _hopHeight = Mathf.Lerp(0.15f, 0.36f, Mathf.InverseLerp(0.8f, 2.5f, wish));
                }

                if (_hop >= 0f)
                {
                    var before = _hop;
                    _hop += dt / HopSeconds;
                    // The ground is covered in the air, at the pace the brain asked for over the whole hop.
                    if (_hop >= AirFrom && _hop < AirTo) _brain.Gait = 1f / (AirTo - AirFrom);
                    if (before < AirTo && _hop >= AirTo) _voice.Say(GelecaVoice.Line.Hop, 0f);
                    _current = Motion.Hop;
                    shape = ShapeOf(Motion.Hop, Mathf.Min(1f, _hop), _hopHeight, 0f);
                    spring = _hop < AirFrom || _hop >= AirTo;
                    if (_hop >= 1f) _hop = -1f;
                }
                else
                {
                    _rest = Mathf.Repeat(_rest + dt / RestSeconds, 1f);
                    _current = Motion.Rest;
                    shape = ShapeOf(Motion.Rest, _rest, 0f, 0f);
                }
            }

            // Coming out of the ground or going back into it shapes whatever else it is doing.
            var fade = 1f;
            if (_presence < 1f && !Held.HasValue)
            {
                var melt = ShapeOf(Motion.Melt, 1f - _presence, 0f, 0f);
                shape.Squash *= melt.Squash;
                shape.Spread *= melt.Spread;
                fade = Mathf.SmoothStep(0f, 1f, _presence / 0.4f);
                if (_deadFor < 0f) _current = Motion.Melt;
            }

            if (_deadFor >= 0f) fade = 1f - Mathf.Clamp01((_deadFor - SplatSeconds) / FadeSeconds);

            // The gel overshoots and settles: every change of shape ends in a tremble.
            if (spring && dt > 0f)
            {
                var step = Mathf.Min(dt, 0.033f);
                _squashSpeed += ((shape.Squash - _squash) * 260f - _squashSpeed * 13f) * step;
                _squash = Mathf.Clamp(_squash + _squashSpeed * step, 0.08f, 1.7f);
            }
            else if (!spring)
            {
                _squash = shape.Squash;
                _squashSpeed = 0f;
            }

            var wide = shape.Spread * Mathf.Min(1f / Mathf.Sqrt(Mathf.Max(0.05f, _squash)), 1.5f);
            _body.localScale = new Vector3(wide, _squash, wide) * Radius;
            _body.localPosition = new Vector3(0f, shape.Lift, shape.Reach);
            _body.localRotation = Quaternion.Euler(shape.Lean, 0f, shape.Roll);

            Face(dt);
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime / 0.16f);
            _frost = Mathf.MoveTowards(_frost, frozen ? 1f : 0f, Time.deltaTime / 0.15f);
            _burn = Mathf.MoveTowards(_burn, health.IsBurning ? 1f : 0f, Time.deltaTime / 0.25f);
            // What it drinks shows: the gel turns the red of life with each squeeze.
            var drinking = _current == Motion.Cling && !Held.HasValue ? 0.22f + 0.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_cling * Mathf.PI * 2f)), 2f) : _current == Motion.Cling ? 0.5f : 0f;
            _gel.SetColor(ColorId, Color.Lerp(_light, new Color(1.0f, 0.42f, 0.50f), drinking));
            if (!_brain.IsLatched) _cling = 0f;
            _gel.SetFloat(HurtId, _flash * _flash);
            _gel.SetFloat(FrostId, _frost);
            _gel.SetFloat(BurnId, _burn);
            _gel.SetFloat(FadeId, fade);
            _gel.SetFloat(WobbleId, Held.HasValue ? 0f : 1f - _frost);
            Show(!IsGone);
            _voice.Tick();
        }

        /// <summary>By day it is out. At sunset, once nobody troubles it, it runs into the ground until the sun is back.</summary>
        private void Daylight(float dt)
        {
            if (Held.HasValue) return;
            var sky = AtmosphereController.Current;
            var day = sky == null || GelecaSites.IsOut(sky.Clock);
            if (_away)
            {
                if (!day) return;
                // Sunrise: it wells up where it lives.
                transform.position = _brain.Home;
                _away = false;
                _presence = 0f;
                _squash = 0.1f;
                _squashSpeed = 0f;
                _controller.enabled = !_brain.Health.IsDead;
                _brain.enabled = true;
                return;
            }

            if (_brain.Health.IsDead && _deadFor >= 0f)
            {
                // What the Blood Moon brings back at night stays in the ground until morning.
                if (!day && IsGone) Leave();
                return;
            }

            var stay = day || _brain.IsAware;
            _presence = Mathf.MoveTowards(_presence, stay ? 1f : 0f, dt / MeltSeconds);
            if (_presence <= 0f && !stay) Leave();
        }

        private void Leave()
        {
            _away = true;
            _brain.Gait = 1f;
            _brain.enabled = false;
            _controller.enabled = false;
            Show(false);
        }

        private void Show(bool visible)
        {
            if (_hidden == !visible) return;
            _hidden = !visible;
            foreach (var r in _renderers) r.enabled = visible;
        }

        private void LateUpdate()
        {
            // The brain shows the body again on the Blood Moon; at night that body is still in the ground.
            if (_away && _controller.enabled) _controller.enabled = false;
        }

        /// <summary>The eyes blink, narrow before the leap and go round with a start; the seed drifts in the gel.</summary>
        private void Face(float dt)
        {
            _nextBlink -= dt;
            if (_nextBlink <= 0f)
            {
                _blink = 0.13f;
                _nextBlink = UnityEngine.Random.Range(2.2f, 5.5f);
            }

            _blink -= dt;
            var open = Held.HasValue || _blink <= 0f ? 1f : 0.12f;
            if (_current == Motion.Gather || _current == Motion.Lunge) open = Mathf.Min(open, 0.55f);
            else if (_current == Motion.Notice) open = 1.25f;
            else if (_current == Motion.Stun) open = 0.3f;
            else if (_current == Motion.Cling) open = Mathf.Min(open, 0.45f);
            var eyes = _deadFor < 0f || _deadFor < SplatSeconds * 0.5f;
            for (var i = 0; i < 2; i++)
            {
                _eyes[i].localScale = new Vector3(0.13f, 0.21f * open, 0.08f);
                if (_eyes[i].gameObject.activeSelf != eyes) _eyes[i].gameObject.SetActive(eyes);
            }

            if (_seed.gameObject.activeSelf != eyes) _seed.gameObject.SetActive(eyes);
            if (Held.HasValue) return;
            _seedTime += dt;
            _seed.localPosition = new Vector3(0.06f * Mathf.Sin(_seedTime * 0.9f), 0.36f + 0.05f * Mathf.Sin(_seedTime * 1.3f), -0.34f);
            _seed.localRotation = Quaternion.Euler(12f * Mathf.Sin(_seedTime * 0.7f), _seedTime * 20f, 0f);
        }

        /// <summary>The drops fly, fall and are gone.</summary>
        private void Scatter(float dt)
        {
            for (var i = 0; i < _drops.Length; i++)
            {
                if (_drops[i].Life <= 0f) continue;
                _drops[i].Life -= dt;
                var body = _drops[i].Body;
                if (_drops[i].Life <= 0f)
                {
                    body.gameObject.SetActive(false);
                    continue;
                }

                _drops[i].Speed += Vector3.down * (12f * dt);
                var at = body.position + _drops[i].Speed * dt;
                if (at.y < transform.position.y + 0.02f)
                {
                    at.y = transform.position.y + 0.02f;
                    _drops[i].Speed = Vector3.zero;
                }

                body.position = at;
                body.localScale = Vector3.one * (_drops[i].Size * Mathf.Clamp01(_drops[i].Life / 0.2f));
            }
        }
    }
}
