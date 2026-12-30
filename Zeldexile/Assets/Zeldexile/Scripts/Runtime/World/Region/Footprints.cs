using System;
using UnityEngine;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Footprints left on soft ground. One shared trail holds the most recent prints of every character as a single
    /// dynamic mesh (one quad per print, its vertex alpha fading with age), drawn with Zeldexile/Footprint. The
    /// region says where the ground is soft (dirt paths, sand) and where its surface is.
    /// </summary>
    public sealed class FootprintTrail : MonoBehaviour
    {
        /// <summary>Ground under a world point: soft enough to take a print, its height and normal.</summary>
        public delegate bool SurfaceQuery(Vector3 world, out float y, out Vector3 normal);

        public const int Capacity = 240;
        public const float Lifetime = 50f;
        private const float FadeTime = 18f;
        private const float Length = 0.27f;
        private const float Width = 0.12f;

        public static FootprintTrail Current { get; private set; }

        public SurfaceQuery Soft;

        private Material _printMaterial;
        private Mesh _mesh;
        private Vector3[] _vertices;
        private Color[] _colors;
        private float[] _born, _earth;
        private int _next;
        private float _refresh;

        public int Count { get; private set; }

        private void Awake()
        {
            Current = this;
            _vertices = new Vector3[Capacity * 4];
            _colors = new Color[Capacity * 4];
            _born = new float[Capacity];
            _earth = new float[Capacity];
            for (var i = 0; i < Capacity; i++) _born[i] = float.NegativeInfinity;
            var uvs = new Vector2[Capacity * 4];
            var triangles = new int[Capacity * 6];
            for (var i = 0; i < Capacity; i++)
            {
                uvs[i * 4] = new Vector2(0f, 0f);
                uvs[i * 4 + 1] = new Vector2(1f, 0f);
                uvs[i * 4 + 2] = new Vector2(1f, 1f);
                uvs[i * 4 + 3] = new Vector2(0f, 1f);
                var v = i * 4;
                triangles[i * 6] = v;
                triangles[i * 6 + 1] = v + 2;
                triangles[i * 6 + 2] = v + 1;
                triangles[i * 6 + 3] = v;
                triangles[i * 6 + 4] = v + 3;
                triangles[i * 6 + 5] = v + 2;
            }

            _mesh = new Mesh { name = "Pegadas" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.uv = uvs;
            _mesh.colors = _colors;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Zeldexile/Footprint");
            r.sharedMaterial = _printMaterial = shader != null ? new Material(shader) : null;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_printMaterial != null) Destroy(_printMaterial);
            if (_mesh != null) Destroy(_mesh);
        }

        /// <summary>Presses a print at a foot position, facing along the walk. False where the ground is not soft.</summary>
        public bool Press(Vector3 foot, Vector3 forward)
        {
            if (Soft == null || !Soft(foot, out var y, out var normal) || Mathf.Abs(y - foot.y) > 0.35f) return false;
            forward = Vector3.ProjectOnPlane(forward, normal);
            if (forward.sqrMagnitude < 1e-4f) return false;
            forward.Normalize();
            var side = Vector3.Cross(normal, forward).normalized;
            var center = new Vector3(foot.x, y + 0.015f, foot.z);
            var i = _next;
            _next = (_next + 1) % Capacity;
            var v = i * 4;
            var back = center - forward * Length * 0.5f;
            var front = center + forward * Length * 0.5f;
            _vertices[v] = back - side * Width * 0.5f;
            _vertices[v + 1] = back + side * Width * 0.5f;
            _vertices[v + 2] = front + side * Width * 0.5f;
            _vertices[v + 3] = front - side * Width * 0.5f;
            _born[i] = Time.time;
            // Red of the vertex: 1 earth, 0 sand of the sea, where the print is a pale hollow with a raised lip.
            var ground = Zeldexile.Gameplay.RegionWorld.At(foot);
            _earth[i] = ground != null && ground.OnSeaSand(foot) ? 0f : 1f;
            _mesh.vertices = _vertices;
            _refresh = 0f;
            return true;
        }

        private void Update()
        {
            _refresh -= Time.deltaTime;
            if (_refresh > 0f) return;
            _refresh = 0.2f;
            var now = Time.time;
            var count = 0;
            for (var i = 0; i < Capacity; i++)
            {
                var age = now - _born[i];
                var fresh = age < Lifetime ? Mathf.Clamp01((Lifetime - age) / FadeTime) : 0f;
                if (fresh > 0f) count++;
                var c = new Color(_earth[i], 1f, 1f, fresh);
                _colors[i * 4] = c;
                _colors[i * 4 + 1] = c;
                _colors[i * 4 + 2] = c;
                _colors[i * 4 + 3] = c;
            }

            Count = count;
            _mesh.colors = _colors;
        }
    }

    /// <summary>
    /// Leaves footprints on the shared trail while its character walks on the ground: one per stride, left and right
    /// in turn, the stride lengthening with speed. Works with any character that has a CharacterController; an
    /// optional grounded test (the hero's motor) can replace the controller's own.
    /// </summary>
    [DefaultExecutionOrder(1250)]
    public sealed class FootprintMaker : MonoBehaviour
    {
        /// <summary>Half the distance between the feet (m).</summary>
        public float Stance = 0.11f;
        public Func<bool> Grounded;

        private CharacterController _controller;
        private Vector3 _last;
        private float _walked;
        private bool _left;
        private PlayerMotor _motor;
        private Zeldexile.Characters.CharacterAnimator _animator;
        private bool _leftRaised, _rightRaised;
        private float _coast, _travelSpeed, _lastLeft, _lastRight;
        private int _step;
        internal int StrikeFrame { get; private set; } = -1;
        internal int StrikeSide { get; private set; }
        private float _lastStepTime;
        private ParticleSystem _particles;
        private AudioSource _steps;
        private readonly AudioClip[] _clips = new AudioClip[24];
        private bool _swimming, _dodging;
        private int _landingFrame = -1;
        internal int RainSteps { get; private set; }
        internal int WoodenSteps { get; private set; }
        private static readonly int Contact = Shader.PropertyToID("_ZxWaterContact");
        private static readonly int Trail = Shader.PropertyToID("_ZxWakeTrail");
        private static readonly int Swimmer = Shader.PropertyToID("_ZxSwimmer");
        private static readonly int Heading = Shader.PropertyToID("_ZxSwimDir");
        private readonly Vector4[] _wake = new Vector4[6];
        private int _ring;
        private float _lastScull;
        private float _leftClearance, _rightClearance;
        private float _leftDip, _rightDip;

        private void Start()
        {
            _controller = GetComponent<CharacterController>();
            _last = transform.position;
            if (!TryGetComponent(out _motor)) return;
            _motor.Landed += Land;
            gameObject.AddComponent<FoliageRustle>();
            _animator = GetComponent<Zeldexile.Characters.CharacterAnimator>();
            _steps = gameObject.AddComponent<AudioSource>();
            _steps.playOnAwake = false;
            _steps.spatialBlend = 0.55f;
            _steps.minDistance = 5f;
            for (int i = 0; i < _clips.Length; i++) _clips[i] = MakeStep(i);

            var go = new GameObject("Contato dos pés");
            go.transform.SetParent(transform, false);
            _particles = go.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            main.gravityModifier = 0.72f;
            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;
            var size = _particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _particles.Play();
        }

        private void OnDestroy()
        {
            if (_motor != null) _motor.Landed -= Land;
            foreach (var clip in _clips) if (clip != null) Destroy(clip);
            if (_steps != null)
            {
                Shader.SetGlobalVector(Contact, new Vector4(0, 0, 0, -100f));
                Shader.SetGlobalVector(Swimmer, Vector4.zero);
                Array.Clear(_wake, 0, _wake.Length);
                Shader.SetGlobalVectorArray(Trail, _wake);
            }
        }

        // Six variants per surface, with separate heel, compression and release.
        private static AudioClip MakeStep(int variant)
        {
            int index = variant % 8;
            const int rate = 22050;
            var samples = new float[rate / 4];
            var random = new System.Random(4981 + variant * 79);
            float Pick() => (float)random.NextDouble();
            float roll = 0.018f + 0.039f * Pick();
            float attack = 0.005f + Pick() * 0.008f;
            float depth = 76f + 26f * Pick();
            float texture = 0.58f + 0.52f * Pick();
            float body = 0f, grain = 0f;
            var wood = index >= 6;
            var water = index == 4 || index == 5;
            var grass = index < 2;
            var low = 0f;
            var mid = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                var t = i / (float)rate;
                var n = (float)random.NextDouble() * 2f - 1f;
                low += (n - low) * 0.05f;
                mid += (n - mid) * (grass ? 0.59f : 0.31f);
                var heel = low * Mathf.Exp(-36f * t) * (water ? 0.65f : 1.75f);
                var scuff = (mid - low) * (grass ? 0.25f : water ? 0.6f : 0.18f);
                var envelope = Mathf.Exp(-28f * t) + 0.4f * Mathf.Exp(-43f * Mathf.Abs(t - 0.061f));
                if (wood)
                {
                    // Two damped modes of a cedar plank below a short, dry heel knock.
                    var phase = t * (index == 6 ? 865f : 984f);
                    heel = 0.32f * Mathf.Sin(phase) * Mathf.Exp(-29f * t)
                        + 0.17f * Mathf.Sin(phase * 2.43f) * Mathf.Exp(-54f * t);
                    scuff = mid * 0.94f + n * 0.14f;
                    envelope = Mathf.Exp(-92f * t) + 0.18f * Mathf.Exp(-72f * Mathf.Abs(t - 0.044f));
                }
                else if (water)
                {
                    envelope += 0.22f * Mathf.Exp(-32f * Mathf.Abs(t - 0.108f));
                    // Two short, rising bubble tones under the broad splash.
                    var ripple = Mathf.Max(0f, t - (index == 4 ? 0.034f : 0.047f));
                    var bubble = Mathf.Max(0f, t - 0.087f);
                    heel += 0.11f * Mathf.Sin(ripple * (2180f + ripple * 12100f)) * Mathf.Exp(-37f * ripple)
                        + 0.063f * Mathf.Sin(bubble * (2920f + bubble * 18500f)) * Mathf.Exp(-32f * bubble);
                }
                else
                {
                    // Compress the earth in two stages, then catch the rough
                    // edge of the outsole on small patches of gravel or grass.
                    body += (low - body) * 0.052f;
                    float hit = Mathf.Exp(-31f * t);
                    float kick = Mathf.Sin(6.283185f * t * (depth + 58f * hit));
                    float toe = Mathf.Max(0f, t - roll);
                    float release = Mathf.Min(1f, toe * 27f) * Mathf.Exp(-19f * toe);
                    grain *= grass ? 0.992f : 0.984f;
                    if (Pick() < (grass ? 0.008f : 0.004f)) grain = Pick();
                    heel = (body * 2.24f + kick * 0.23f) * hit * Mathf.Clamp01(t / attack);
                    heel += body * 1.39f * release;
                    scuff = (mid - low) * (grass ? 0.24f : 0.162f) + (low - body) * 0.66f;
                    envelope = texture * (hit * 0.55f + release * (0.81f + 1.29f * grain));
                }
                samples[i] = (heel + scuff * envelope) * Mathf.Clamp01(t * 400f) * Mathf.Clamp01((0.25f - t) * 50f);
            }
            var clip = AudioClip.Create("Passo " + index, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // Alternate feet without repeating the exact same sound every two
        // strides. The sequence is local and never advances gameplay RNG.
        private AudioClip Sound(int surface) =>
            _clips[surface + (_left ? 1 : 0) + 8 * ((_step + _step / 7) % 3)];

        private void Land(float meters)
        {
            if (meters < 0.28f) return;
            _landingFrame = Time.frameCount;
            _walked = 0f;
            _lastStepTime = Time.time;
            Footfall(transform.position, Mathf.Lerp(0.55f, 1.4f, Mathf.InverseLerp(0.28f, 4f, meters)), true);
        }

        // The walking collider extends beyond A and B. Check its oriented rectangle
        // only at actual foot contacts, including the banks where soil is close below.
        private static bool OnDeck(Vector3 foot)
        {
            var world = RegionWorld.At(foot);
            if (world == null || world.Bridges == null) return false;
            foreach (var bridge in world.Bridges)
            {
                if (Mathf.Abs(foot.y - bridge.DeckY) > 0.19f) continue;
                var span = bridge.B - bridge.A;
                var length = span.magnitude;
                if (length < 0.01f) continue;
                var axis = span / length;
                var delta = foot - bridge.A;
                var along = Vector3.Dot(delta, axis);
                if (along < -BridgeBuilder.Overlap || along > length + BridgeBuilder.Overlap) continue;
                if (Mathf.Abs(delta.x * axis.z - delta.z * axis.x) <= bridge.Width * 0.5f) return true;
            }
            return false;
        }

        private void Footfall(Vector3 p, float strength, bool landing, FootprintTrail trail = null, Vector3 forward = default)
        {
            _step++;
            if (OnDeck(p))
            {
                if (_steps != null)
                {
                    _steps.pitch = (landing ? 0.86f : 1f) + 0.046f * Mathf.Sin(Time.time * 5.3f);
                    _steps.PlayOneShot(Sound(6), strength * 0.36f);
                    WoodenSteps++;
                }
                return;
            }
            if (trail != null) trail.Press(p, forward);
            if (_motor != null) Step(p, strength, landing);
        }

        private void Ripple(Vector3 p)
        {
            var ring = new Vector4(p.x, p.y, p.z, Time.timeSinceLevelLoad);
            _wake[_ring] = ring;
            _ring = (_ring + 1) % _wake.Length;
            Shader.SetGlobalVector(Contact, ring);
            Shader.SetGlobalVectorArray(Trail, _wake);
        }

        private void Step(Vector3 p, float strength, bool landing)
        {
            var world = RegionWorld.At(p);
            if (world == null)
            {
                var water = _motor.SwimWater ?? WaterVolume.At(p);
                bool wading = water != null && p.y <= water.SurfaceY + 0.08f;
                if (wading)
                {
                    p.y = water.HeightAt(p);
                    Ripple(p);
                }
                if (wading || Mathf.Abs(p.y - IslandGround.At(p.x,p.z)) < 0.42f)
                    PlayStep(p, strength, landing, wading, IslandGround.Soil(p));
                return;
            }
            if (world.Field == null) return;
            var local = p - world.Origin;
            if (!world.Field.Contains(local.x, local.z)) return;
            ref var ground = ref world.Field.Nearest(local.x, local.z);
            var wet = ground.Water != WaterKind.None && local.y <= ground.WaterSurface + 0.08f;
            var earth = ground.Path > 0.3f || ground.Beach > 0.5f || ground.Rock > 0.5f;
            if (wet)
            {
                p.y = world.Origin.y + ground.WaterSurface;
                var volume = world.Water.LakeVolume;
                if (volume != null && Mathf.Abs(p.y - volume.SurfaceY) < 0.1f) p.y = volume.HeightAt(p);
                Ripple(p);
            }
            else if (Mathf.Abs(local.y - world.Field.Height(local.x, local.z)) > 0.4f) return;
            PlayStep(p, strength, landing, wet, earth);
        }

        private void PlayStep(Vector3 p, float strength, bool landing, bool wet, bool earth)
        {
            var kind = wet ? 4 : earth ? 2 : 0;
            _steps.pitch = (landing ? 0.78f : 0.83f + 0.17f * strength) + Mathf.Sin(_step * 2.323f) * 0.065f;
            _steps.PlayOneShot(Sound(kind), strength * 0.43f);
            if (!wet && AtmosphereController.Current != null)
            {
                float damp = AtmosphereController.Current.Wetness * (1f - Mathf.Max(CampfireLook.Shelter(p, Vector2.zero), Indoors.Cover(p + Vector3.up * 0.5f)));
                if (damp > 0.15f)
                {
                    // A damp shoe peels off the soil with a short trickle,
                    // quieter and much lower than a foot entering the lake.
                    RainSteps++;
                    _steps.PlayOneShot(Sound(4), damp * strength * (earth ? 0.15f : 0.095f));
                    int n = Mathf.CeilToInt((earth ? 10 : 7) * (landing ? 1.65f : 1f) * strength * damp);
                    for (int j = 0; j < n; j++)
                    {
                        float theta = j * 2.4f + Time.time * 4.5f;
                        var direction = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                        float scale = 0.82f + 0.39f * Mathf.Sin(3.1f + j * 4.3f);
                        var push = direction * (0.94f * scale) + Vector3.up * (1.14f * scale);
                        if (!landing) push -= transform.forward * 0.52f;
                        _particles.Emit(new ParticleSystem.EmitParams
                        {
                            position = p + direction * 0.062f + Vector3.up * 0.039f,
                            velocity = push * (0.73f + 0.37f * strength),
                            startLifetime = 0.299f * scale,
                            startColor = j % 4 == 1 && earth ? new Color(0.47f,0.26f,0.12f,0.69f) :
                                new Color(0.76f,0.91f,1f,0.75f),
                            startSize = 0.046f * scale
                        }, 1);
                    }
                    return;
                }
            }
            if (!wet && strength < 0.4f) return;
            var count = Mathf.CeilToInt((wet ? 10 : earth ? 5 : 3) * strength * (landing ? 1.9f : 1f));
            var tint = wet ? new Color(0.75f, 0.95f, 1f, 0.78f) : earth
                ? new Color(0.82f, 0.66f, 0.4f, 0.27f) : new Color(0.56f, 0.73f, 0.2f, 0.8f);
            for (int i = 0; i < count; i++)
            {
                var angle = i * 2.4f + Time.time * 5f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var scatter = 0.68f + 0.32f * Mathf.Sin(angle * 3.8f);
                var velocity = radial * (0.9f * scatter) + Vector3.up * (scatter * (wet ? 2.4f : 1.35f));
                if (!landing) velocity -= (_dodging ? _motor.DodgeDirection : transform.forward) * 0.48f;
                _particles.Emit(new ParticleSystem.EmitParams
                {
                    position = p + radial * 0.065f + Vector3.up * 0.09f,
                    velocity = velocity * (0.65f + 0.4f * strength),
                    startLifetime = wet ? 0.54f : 0.38f,
                    startColor = tint,
                    startSize = (wet ? 0.064f : earth ? 0.19f : 0.048f) * scatter
                }, 1);
            }
        }

        private void HandContact(Transform wrist, WaterVolume water, ref float before, ref float last, bool left)
        {
            var hand = wrist.position;
            var surface = water.HeightAt(hand);
            var clearance = hand.y - surface;
            if (before > 0f && clearance <= 0f && Time.time - last > 0.27f)
            {
                _left = left;
                last = Time.time;
                var impulse = (before - clearance) / Mathf.Max(Time.deltaTime, 0.001f);
                hand.y = water.SurfaceY;
                Step(hand, Mathf.Lerp(0.29f, 0.86f, Mathf.InverseLerp(0.1f, 2.1f, impulse)), false);
            }
            before = clearance;
        }

        private void SwimWake(Vector3 p)
        {
            var water = _motor.SwimWater;
            var rig = _animator != null ? _animator.Rig : null;
            if (water == null || rig == null || rig.Head == null) return;
            var heading = transform.forward;
            var speed = new Vector2(_motor.Velocity.x, _motor.Velocity.z).magnitude;
            var center = Vector3.Lerp(rig.Hips.position, rig.Head.position, 0.66f);
            center.y = water.HeightAt(center);
            Shader.SetGlobalVector(Swimmer, new Vector4(center.x, center.y, center.z, 0.2f + Mathf.Min(1.2f, speed / 2.6f)));
            Shader.SetGlobalVector(Heading, new Vector4(heading.x, heading.z, speed, 0f));
            if (!_swimming)
            {
                _leftClearance = _rightClearance = 0f;
                _lastScull = Time.time;
                Step(p, 1.14f, true);
            }
            if (rig.WristL != null) HandContact(rig.WristL, water, ref _leftClearance, ref _leftDip, true);
            if (rig.WristR != null) HandContact(rig.WristR, water, ref _rightClearance, ref _rightDip, false);
            if (Time.time - _lastScull > (speed > 0.5f ? 0.43f : 1.12f))
            {
                Ripple(center - heading * Mathf.Min(0.65f, speed * 0.16f));
                _lastScull = Time.time;
            }
        }

        private void LateUpdate()
        {
            var trail = FootprintTrail.Current;
            var p = transform.position;
            var move = new Vector3(p.x - _last.x, 0f, p.z - _last.z);
            var previous = _last;
            _last = p;
            var grounded = Grounded != null ? Grounded() : _controller == null || _controller.isGrounded;
            var dodge = _motor != null && _motor.Dodging;
            if (dodge != _dodging)
            {
                _dodging = dodge;
                // The first airborne frame has already moved the capsule. Kick off
                // from its previous position, then catch the body once on touchdown.
                // Longer drops use the normal landing event. No kick on a glide exit.
                if (dodge || (grounded && _landingFrame != Time.frameCount))
                {
                    _left = !_left;
                    _lastStepTime = Time.time;
                    Footfall(dodge ? previous : p, dodge ? 0.53f : 0.69f, !dodge);
                }
            }
            // A diver leaves no wake: going under and coming back up each count as one splash.
            var swimming = _motor != null && _motor.Current == PlayerMotor.State.Swimming && !_motor.Diving;
            if (swimming) SwimWake(p);
            else if (_swimming) Shader.SetGlobalVector(Swimmer, Vector4.zero);
            _swimming = swimming;
            var dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (trail == null || !grounded || move.magnitude > 3f)
            {
                _walked = 0f;
                _leftRaised = _rightRaised = false;
                _coast = 0f;
                return;
            }

            var speed = _motor != null
                ? Vector3.ProjectOnPlane(_motor.LocomotionVelocity, Vector3.up).magnitude : move.magnitude / dt;
            var rig = _animator != null ? _animator.Rig : null;
            if (rig != null && rig.AnkleL != null && rig.AnkleR != null)
            {
                // Wait for a lifted sole to actually return to the surface.
                // Comparing the ankles played the sound in mid-air each time
                // the two legs crossed. Keep watching the last settling foot.
                if (speed > 0.23f)
                {
                    _coast = 0.32f;
                    _travelSpeed = speed;
                }
                else if ((_coast -= dt) < 0f)
                {
                    _leftRaised = _rightRaised = false;
                    return;
                }
                float Landing(Transform ankle, Transform toes, ref bool raised, out Vector3 point)
                {
                    point = default;
                    float gap = float.PositiveInfinity;
                    float surface = 0f;
                    foreach (var (joint, offset) in rig.Contacts)
                    {
                        if (joint != ankle && joint != toes) continue;
                        var sample = joint.TransformPoint(offset);
                        if (!Physics.Raycast(new Vector3(sample.x, p.y + 0.51f, sample.z), Vector3.down, out var hit,
                            1.08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.55f) continue;
                        var distance = sample.y - hit.point.y;
                        if (distance >= gap) continue;
                        gap = distance;
                        surface = hit.point.y;
                    }
                    if (float.IsInfinity(gap)) return 0f;
                    if (gap > 0.042f) raised = true;
                    if (!raised || gap > 0.012f || gap < -0.12f) return 0f;
                    raised = false;
                    // Place the print at midsole even if it was the heel or
                    // the tip that touched first.
                    point = toes != null ? Vector3.Lerp(ankle.position, toes.position, 0.48f) : ankle.position;
                    point.y = surface;
                    return 1f - gap;
                }
                float left = Landing(rig.AnkleL, rig.ToesL, ref _leftRaised, out var l);
                float rightWeight = Landing(rig.AnkleR, rig.ToesR, ref _rightRaised, out var r);
                if (left + rightWeight <= 0f || Time.time - _lastStepTime < 0.137f) return;
                _left = left > rightWeight;
                if (Time.time - (_left ? _lastLeft : _lastRight) < 0.31f) return;
                if (_left) _lastLeft = Time.time;
                else _lastRight = Time.time;
                _lastStepTime = Time.time;
                StrikeFrame = Time.frameCount;
                StrikeSide = _left ? -1 : 1;
                float pressure = Mathf.Lerp(0.26f, 0.84f, _travelSpeed / 7f);
                if (speed < 0.23f) pressure *= 0.68f;
                if (_motor != null) pressure *= Mathf.Lerp(1f, 0.46f, _motor.CrouchWeight);
                Footfall(_left ? l : r, pressure, false, trail, transform.forward);
                return;
            }
            var stride = Mathf.Clamp(0.38f + speed * 0.2f, 0.55f, 1.85f);
            _walked += move.magnitude / stride;
            if (_walked < 1f) return;
            _walked %= 1f;
            var forward = move.normalized;
            var right = new Vector3(forward.z, 0f, -forward.x);
            _left = !_left;
            var foot = p + right * (_left ? -Stance : Stance);
            Footfall(foot, Mathf.Lerp(0.18f, 0.95f, speed / 7f), false, trail, forward);
        }
    }
}
