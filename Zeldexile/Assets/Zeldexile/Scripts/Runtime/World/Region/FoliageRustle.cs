using System;
using System.Collections;
using UnityEngine;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The hero (and the creatures and villagers around, WalkersInGrass) wading through bushes. Every bush touched is a pair of damped springs: the body pushes its branches
    /// the way it goes, they follow late, and swing back and forth once let go (bent in the shader, ZxFoliageYield).
    /// Leaves tremble where the body brushes them, a few come loose, and the foliage rustles with every stride,
    /// louder the faster the hero goes. Standing still in a bush is silent.
    /// </summary>
    [DefaultExecutionOrder(1260)]
    public sealed class FoliageRustle : MonoBehaviour
    {
        private const int Brushes = 5;
        private const float Stride = 0.48f;
        private const int Slots = 4;
        private static readonly int RustleId = Shader.PropertyToID("_ZxRustle");
        private static readonly int BrushId = Shader.PropertyToID("_ZxBrush");
        private static readonly int RootId = Shader.PropertyToID("_ZxBushRoot");
        private static readonly int BendId = Shader.PropertyToID("_ZxBushBend");

        /// <summary>A bush in motion: lean and speed of its thick and of its light branches.</summary>
        private struct Sway
        {
            public Vector2 Foot, Slow, SlowSpeed, Quick, QuickSpeed;
            public bool Used;
            public float Idle;
        }

        private readonly Sway[] _sways = new Sway[Slots];
        private readonly Vector4[] _roots = new Vector4[Slots], _bends = new Vector4[Slots];
        private Vector2 _brush, _brushSpeed;
        private int _latest = -1;

        /// <summary>Somebody inside a bush: where, how fast (of a run) and which bush.</summary>
        private struct Wader
        {
            public Vector2 At, Travel;
            public InstancedNature.Thicket Bush;
        }
        private readonly Wader[] _held = new Wader[Slots];
        private readonly bool[] _holds = new bool[Slots];

        private readonly AudioClip[] _clips = new AudioClip[Brushes + 2];
        private AudioSource _sound;
        private ParticleSystem _leaves;
        private Mesh _leaf;
        private Vector3 _last, _centre;
        private float _walked, _energy, _quiet;
        private int _turn;

        /// <summary>The hero is inside a bush, and how many times the leaves have sounded (for the tests).</summary>
        public bool Inside { get; private set; }
        public int Sounds { get; private set; }
        /// <summary>Lean of the bush touched last (m).</summary>
        public Vector2 Lean { get; private set; }

        private void Start()
        {
            _last = transform.position;
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.playOnAwake = false;
            _sound.spatialBlend = 0.5f;
            _sound.minDistance = 5f;
            for (var i = 0; i < _clips.Length; i++) _clips[i] = Rustle(i);

            var go = new GameObject("Folhas soltas");
            go.transform.SetParent(transform, false);
            _leaves = go.AddComponent<ParticleSystem>();
            _leaves.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _leaves.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            main.gravityModifier = 0.16f;
            main.startRotation3D = true;
            var emission = _leaves.emission;
            emission.enabled = false;
            var shape = _leaves.shape;
            shape.enabled = false;
            var drag = _leaves.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.5f;
            drag.dampen = 0.12f;
            var spin = _leaves.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var size = _leaves.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            // A folded leaf. Its UVs stay at the centre of the soft disc, so the whole of it is solid.
            _leaf = new Mesh
            {
                name = "Folha solta",
                vertices = new[] { new Vector3(0f, 0f, -1f), new Vector3(-0.42f, 0.14f, -0.1f), new Vector3(0f, 0f, 1f), new Vector3(0.42f, 0.14f, -0.1f) },
                uv = new[] { Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = _leaf;
            renderer.sharedMaterial = WaterSpray.SoftMaterial(Color.white);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _leaves.Play();
        }

        private void OnDestroy()
        {
            foreach (var clip in _clips) if (clip != null) Destroy(clip);
            if (_leaf != null) Destroy(_leaf);
            Shader.SetGlobalVector(RustleId, Vector4.zero);
            Shader.SetGlobalVector(BrushId, Vector4.zero);
            Shader.SetGlobalVectorArray(RootId, new Vector4[Slots]);
        }

        private static void Spring(ref Vector2 at, ref Vector2 speed, Vector2 goal, float hertz, float damping, float dt)
        {
            var w = hertz * 2f * Mathf.PI;
            speed += ((goal - at) * (w * w) - speed * (2f * damping * w)) * dt;
            at += speed * dt;
        }

        /// <summary>Pushes the bush around the hero and lets the others swing to rest.</summary>
        private void Swing(bool inside, InstancedNature.Thicket bush, Vector3 velocity, float dt)
        {
            for (var i = 0; i < Slots; i++) _holds[i] = false;
            var travel = Vector2.ClampMagnitude(new Vector2(velocity.x, velocity.z) / 6f, 1f);
            // The hero has the first word; the others take the bushes left over.
            var slot = inside ? Hold(transform.position, travel, bush) : -1;
            foreach (var other in WalkersInGrass.Near)
                if (InstancedNature.ThicketAt(other.Feet, out var theirs))
                    Hold(other.Feet, Vector2.ClampMagnitude(new Vector2(other.Velocity.x, other.Velocity.z) / 6f, 1f), theirs);

            for (var i = 0; i < Slots; i++)
            {
                ref var s = ref _sways[i];
                if (!s.Used) continue;
                var goal = Vector2.zero;
                // Held by the body the branches are muffled; free, they swing a few times.
                var damping = 0.17f;
                if (_holds[i])
                {
                    s.Idle = 0f;
                    var off = s.Foot - _held[i].At;
                    var reach = Mathf.Max(0.3f, _held[i].Bush.Radius);
                    var depth = 1f - Mathf.Clamp01(off.magnitude / reach);
                    var pace = _held[i].Travel.magnitude;
                    var way = pace > 0.02f ? _held[i].Travel / pace : Vector2.zero;
                    // The body leans on the near side from outside. Once past the middle it no longer pushes the
                    // branches back: they cling to it, carried along until they slip free.
                    var ahead = pace > 0.02f ? Mathf.Clamp01(Vector2.Dot(off / reach, way) * 2f + 0.5f) : 0.6f;
                    goal = off / reach * (0.12f * ahead * Mathf.SmoothStep(0f, 1f, depth * 3f))
                        + way * (Mathf.SmoothStep(0f, 1f, pace * 5f) * (0.16f + 0.19f * pace) * Mathf.Clamp01(0.35f + depth * 1.6f));
                    damping = 0.34f;
                }
                else s.Idle += dt;
                // Small steps keep the springs stable on slow frames.
                var parts = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 12);
                var h = Mathf.Min(dt, 0.1f) / parts;
                for (var k = 0; k < parts; k++)
                {
                    Spring(ref s.Slow, ref s.SlowSpeed, goal, 1.35f, damping, h);
                    Spring(ref s.Quick, ref s.QuickSpeed, goal * 1.15f, 2.3f, damping * 0.8f, h);
                }
                if (s.Idle > 6f) s.Used = false;
                if (i == slot) _latest = i;
                if (i == _latest) Lean = s.Slow;
            }

            var pull = inside ? travel * 0.16f : Vector2.zero;
            Spring(ref _brush, ref _brushSpeed, pull, 2.6f, 0.45f, Mathf.Min(dt, 0.03f));
            for (var i = 0; i < Slots; i++)
            {
                ref var s = ref _sways[i];
                _roots[i] = new Vector4(s.Foot.x, 0f, s.Foot.y, s.Used ? 1f : 0f);
                _bends[i] = new Vector4(s.Slow.x, s.Slow.y, s.Quick.x, s.Quick.y);
            }
            Shader.SetGlobalVectorArray(RootId, _roots);
            Shader.SetGlobalVectorArray(BendId, _bends);
            Shader.SetGlobalVector(BrushId, new Vector4(_brush.x, 0f, _brush.y, 0f));
        }

        /// <summary>Gives a bush to whoever is in it; -1 when every spring is taken.</summary>
        private int Hold(Vector3 at, Vector2 travel, InstancedNature.Thicket bush)
        {
            var foot = new Vector2(bush.Foot.x, bush.Foot.z);
            int slot = -1, rest = -1;
            for (var i = 0; i < Slots; i++)
            {
                if (_sways[i].Used && (_sways[i].Foot - foot).sqrMagnitude < 0.01f) slot = i;
                if (_holds[i]) continue;
                if (rest < 0 || !_sways[i].Used || _sways[rest].Used && _sways[i].Idle > _sways[rest].Idle) rest = i;
            }
            // Two in the same bush: it follows the first.
            if (slot >= 0 && _holds[slot]) return slot;
            if (slot < 0)
            {
                if (rest < 0) return -1;
                slot = rest;
                _sways[slot] = new Sway { Foot = foot, Used = true };
            }
            _holds[slot] = true;
            _held[slot] = new Wader { At = new Vector2(at.x, at.z), Travel = travel, Bush = bush };
            return slot;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f) return;
            var p = transform.position;
            var step = p - _last;
            _last = p;
            // A respawn or a capture that moves the hero is not a stride.
            if (step.sqrMagnitude > 4f) step = Vector3.zero;
            var moved = step.magnitude;
            var pace = Mathf.Clamp01(moved / dt / 6.5f);
            _quiet -= dt;

            var was = Inside;
            Inside = InstancedNature.ThicketAt(p, out var bush);
            Swing(Inside, bush, step / dt, dt);
            _centre = Vector3.Lerp(p + Vector3.up * 0.75f, _centre, Mathf.Exp(-14f * dt));
            if (Inside)
            {
                _energy = Mathf.Max(_energy, Mathf.Clamp01(pace * 1.5f));
                _walked += moved;
                if (!was && pace > 0.04f && _quiet <= 0f)
                {
                    Play(Brushes + _turn % 2, 0.34f + 0.30f * pace);
                    Shed(5 + Mathf.RoundToInt(7f * pace), bush, step / dt);
                }
                else if (_walked > Stride)
                {
                    Play(_turn % Brushes, 0.16f + 0.30f * pace);
                    Shed(1 + Mathf.RoundToInt(3f * pace), bush, step / dt);
                }
            }
            else
            {
                // The branches spring back as the hero leaves.
                if (was && _quiet <= 0f && pace > 0.04f) Play(_turn % Brushes, 0.15f + 0.16f * pace);
                _energy *= Mathf.Exp(-3.2f * dt);
            }

            if (Inside) _energy *= Mathf.Exp(-2.4f * dt);
            Shader.SetGlobalVector(RustleId, new Vector4(_centre.x, _centre.y, _centre.z, _energy < 0.01f ? 0f : _energy));
        }

        private void Play(int clip, float volume)
        {
            _turn++;
            _walked = 0f;
            _quiet = 0.22f;
            // Every stride jolts the branches, to one side and then the other.
            if (_latest >= 0 && _sways[_latest].Idle < 0.2f)
            {
                var side = new Vector2(transform.right.x, transform.right.z) * (_turn % 2 == 0 ? 1f : -1f);
                var jolt = (side + new Vector2(transform.forward.x, transform.forward.z) * 0.6f) * volume;
                _sways[_latest].SlowSpeed += jolt * 0.75f;
                _sways[_latest].QuickSpeed += jolt * 1.8f;
            }
            Sounds++;
            _sound.pitch = 1f + 0.09f * Mathf.Sin(_turn * 2.7f);
            _sound.PlayOneShot(_clips[clip], volume);
        }

        private void Shed(int count, InstancedNature.Thicket bush, Vector3 velocity)
        {
            // Particles are unlit: follow the sun so they do not glow at night.
            var day = AtmosphereController.Current != null ? Mathf.Clamp01(Shader.GetGlobalVector("_ZxSunDir").y * 4f) : 1f;
            var light = Mathf.Lerp(0.16f, 1f, day);
            for (var i = 0; i < count; i++)
            {
                var a = (_turn * 3 + i) * 2.4f;
                var roll = Mathf.Repeat(Mathf.Sin(a * 12.9f) * 437.5f, 1f);
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var tone = Color.Lerp(new Color(0.12f, 0.36f, 0.16f), new Color(0.42f, 0.66f, 0.20f), roll) * light;
                tone.a = 1f;
                _leaves.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.position + side * (0.32f + 0.2f * roll) + Vector3.up * (bush.Height * (0.55f + 0.35f * roll)),
                    velocity = side * (0.3f + 0.5f * roll) + velocity * 0.25f + Vector3.up * (0.2f + 0.5f * roll),
                    startLifetime = 1.0f + 0.9f * roll,
                    startSize = 0.035f + 0.025f * roll,
                    rotation3D = new Vector3(roll * 360f, a * 57f, roll * 190f),
                    startColor = tone
                }, 1);
            }
        }

        /// <summary>
        /// Dry leaves sliding over each other: a bed of bright hiss that swells and dies, broken by many tiny flicks.
        /// The first clips are one stride; the last two are the longer rush of pushing in.
        /// </summary>
        private static AudioClip Rustle(int index)
        {
            const int rate = 32000;
            var rush = index >= Brushes;
            var length = rush ? 0.62f : 0.34f;
            var data = new float[(int)(rate * length)];
            var random = new System.Random(7307 + index * 61);
            float Pick() => (float)random.NextDouble();
            float low = 0f, mid = 0f, flick = 0f, fade = 0.99f, swell = 0f, peak = 0.001f;
            var crest = rush ? 0.16f : 0.07f + 0.05f * Pick();
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)rate;
                var n = Pick() * 2f - 1f;
                low += (n - low) * 0.16f;
                mid += (n - mid) * 0.62f;
                if (Pick() < (rush ? 0.0042f : 0.0034f))
                {
                    flick = Mathf.Max(flick, 0.25f + 0.75f * Pick());
                    fade = 0.982f + 0.014f * Pick();
                }
                flick *= fade;
                swell += (Pick() - swell) * 0.0016f;
                var body = t < crest ? Mathf.SmoothStep(0f, 1f, t / crest) : Mathf.Exp(-(t - crest) * (rush ? 6.2f : 11f));
                var leaf = (mid - low) * (0.20f + 1.1f * flick + 0.5f * swell) + low * 0.10f;
                data[i] = leaf * body * Mathf.Clamp01((length - t) * 24f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            for (var i = 0; i < data.Length; i++) data[i] *= 0.8f / peak;
            var clip = AudioClip.Create("Folhagem " + index, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => BuildCapture.Register("-zxarbusto", Sequence);

        /// <summary>
        /// "-zxshot path.png -zxarbusto": the hero walks through a bush seen from the side (path-andar-000.., 30 a
        /// second), runs through it with the game's camera (path-correr-000..), stands in it (path-dentro) and then the orbit looks at them from under and over a tree (path-arvore-1..3).
        /// </summary>
        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var motor = world != null ? world.Motor : null;
            if (motor == null || !world.Nature.FindThicket(motor.transform.position, 1.1f, out var bush))
            {
                Debug.LogError("ZXARBUSTO needs ValeInicial with a bush.");
                Application.Quit(1);
                yield break;
            }

            AtmosphereController.Current?.Set(10f, Zeldexile.Domain.WeatherKind.Clear);
            void Put(Vector3 p)
            {
                var body = motor.GetComponent<CharacterController>();
                body.enabled = false;
                var local = p - world.Origin;
                motor.transform.position = world.WorldAt(local.x, local.z, 0.05f);
                body.enabled = true;
            }

            var rig = motor.CameraRig;
            var cam = Camera.main;
            PlayerInputReader.ScriptedMove = Vector2.zero;
            Put(bush.Foot - Vector3.right * 3.2f);
            yield return new WaitForSecondsRealtime(1.5f);
            rig.enabled = false;
            cam.transform.SetPositionAndRotation(bush.Foot + new Vector3(0f, 1.7f, -4.6f), Quaternion.Euler(12f, 0f, 0f));
            Time.captureFramerate = 60;
            var rustle = motor.GetComponent<FoliageRustle>();

            IEnumerator Film(string id, int frames)
            {
                for (var i = 0; i < frames; i++)
                {
                    if (i % 2 == 0) ScreenCapture.CaptureScreenshot($"{stem}-{id}-{i / 2:D3}.png");
                    if (i % 20 == 0)
                        Debug.Log($"ZXARBUSTO {id} {i / 2}: x={motor.transform.position.x - bush.Foot.x:F2} dentro={rustle.Inside} " +
                            $"sons={rustle.Sounds} verga={rustle.Lean.x:F2},{rustle.Lean.y:F2} treme={rustle._energy:F2}");
                    yield return null;
                }
            }

            PlayerInputReader.ScriptedMove = new Vector2(0.6f, 0f);
            yield return Film("andar", 300);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            // The same bush at a run, through the player's own camera.
            Put(bush.Foot - Vector3.right * 4f);
            rig.enabled = true;
            for (var f = 0; f < 40; f++) yield return null;
            PlayerInputReader.ScriptedLook = new Vector2((90f - rig.Yaw) / 10f / 1.6f, 0f);
            for (var f = 0; f < 10; f++) yield return null;
            PlayerInputReader.ScriptedLook = Vector2.zero;
            for (var f = 0; f < 30; f++) yield return null;
            PlayerInputReader.ScriptedMove = new Vector2(0f, 1f);
            yield return Film("correr", 150);
            PlayerInputReader.ScriptedMove = Vector2.zero;
            Put(bush.Foot);
            for (var f = 0; f < 60; f++) yield return null;
            ScreenCapture.CaptureScreenshot(stem + "-dentro.png");
            yield return null;

            rig.enabled = true;
            foreach (var inst in world.Scatter)
            {
                if (world.Scatterer.Layers[inst.Layer].Id != Zeldexile.Domain.Regions.ScatterCatalog.PearTree) continue;
                Put(world.Origin + new Vector3(inst.U + 1.1f, 0f, inst.V));
                break;
            }
            for (var f = 0; f < 90; f++) yield return null;
            for (var i = 1; i <= 5; i++)
            {
                ScreenCapture.CaptureScreenshot(stem + "-arvore-" + i + ".png");
                yield return null;
                PlayerInputReader.ScriptedLook = new Vector2(0f, -0.45f);
                for (var f = 0; f < 20; f++) yield return null;
                PlayerInputReader.ScriptedLook = Vector2.zero;
                for (var f = 0; f < 30; f++) yield return null;
            }
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
