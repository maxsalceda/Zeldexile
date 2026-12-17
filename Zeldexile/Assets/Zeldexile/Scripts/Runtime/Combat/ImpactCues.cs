using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>Short-lived contact marks, detached from the participants. One dynamic
    /// mesh per scene, one local light and a bounded set of overlapping sounds.</summary>
    [DefaultExecutionOrder(1180)]
    internal sealed class ImpactCues : MonoBehaviour
    {
        private const int Capacity = 8;
        private const float Tau = Mathf.PI * 2f;
        private static ImpactCues _current;

        private enum Voice { Strike, Fire, Ice, Lightning, Wind, Guard, Perfect }

        private struct Burst
        {
            internal Vector3 Point, Direction;
            internal Quaternion Plane;
            internal Voice Kind;
            internal float Age, Scale, Angle;
            internal uint Seed;
            internal Color Edge, Core;
        }

        private readonly Burst[] _bursts = new Burst[Capacity];
        private readonly List<Vector3> _points = new(2048);
        private readonly List<Color32> _colors = new(2048);
        private readonly List<Vector2> _uv = new(2048);
        private readonly List<int> _faces = new(6144);
        private readonly AudioSource[] _voices = new AudioSource[4];
        private readonly AudioClip[] _samples = new AudioClip[7];
        private int _count, _channel;
        private uint _sequence = 7283u;
        private float _lastSound = -1f;
        private MeshRenderer _view;
        private Mesh _mesh;
        private Material _ink;
        private Light _light;
        private Vector3 _right, _up, _front;

        internal static void Emit(Transform victim, Vector3 point, Vector3 direction, float intensity,
            Element element, bool block, bool perfect)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            if (camera == null || (camera.transform.position - point).sqrMagnitude > 48f * 48f) return;
            if (direction.sqrMagnitude < 0.0001f)
                direction = victim != null ? -victim.forward : camera.transform.forward;
            if (_current == null)
                _current = new GameObject("Faíscas de combate").AddComponent<ImpactCues>();

            var kind = perfect ? Voice.Perfect : block ? Voice.Guard : element switch
            {
                Element.Fire => Voice.Fire,
                Element.Ice => Voice.Ice,
                Element.Lightning => Voice.Lightning,
                Element.Wind => Voice.Wind,
                _ => Voice.Strike
            };
            _current.Add(point, direction.normalized, Mathf.Clamp01(intensity), kind, camera.transform.rotation);
        }

        private void Awake()
        {
            _mesh = new Mesh { name = "Traços de impacto" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _view = gameObject.AddComponent<MeshRenderer>();
            _view.enabled = false;
            _view.shadowCastingMode = ShadowCastingMode.Off;
            _view.receiveShadows = false;
            _view.lightProbeUsage = LightProbeUsage.Off;
            _view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _view.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _ink = new Material(Shader.Find("Zeldexile/ImpactInk")) { name = "Faíscas" };
            _view.sharedMaterial = _ink;
            _light = new GameObject("Clarão de impacto").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.enabled = false;
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
        }

        private void OnDestroy()
        {
            if (_current == this) _current = null;
            if (_ink != null) Destroy(_ink);
            if (_mesh != null) Destroy(_mesh);
            foreach (var clip in _samples)
                if (clip != null) Destroy(clip);
        }

        // Local sequence, independent of loot, AI and world generation.
        private static float Next(ref uint state)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return (state >> 8) * (1f / 16777216f);
        }

        private void Add(Vector3 p, Vector3 axis, float intensity, Voice kind, Quaternion plane)
        {
            int slot = _count;
            if (_count < Capacity) _count++;
            else
            {
                slot = 0;
                for (int i = 1; i < Capacity; i++)
                    if (_bursts[i].Age > _bursts[slot].Age) slot = i;
            }
            var edge = kind switch
            {
                Voice.Guard => new Color(0.48f, 0.67f, 0.95f),
                Voice.Perfect => new Color(0.06f, 0.90f, 1f),
                Voice.Fire => new Color(1f, 0.20f, 0.034f),
                Voice.Ice => new Color(0.18f, 0.64f, 1f),
                Voice.Lightning => new Color(0.66f, 0.38f, 1f),
                Voice.Wind => new Color(0.17f, 0.88f, 0.63f),
                _ => new Color(1f, 0.45f, 0.09f)
            };
            var core = kind switch
            {
                Voice.Strike or Voice.Lightning => new Color(1f, 0.94f, 0.57f),
                Voice.Fire => new Color(1f, 0.83f, 0.20f),
                _ => Color.Lerp(edge, Color.white, 0.85f)
            };
            _bursts[slot] = new Burst
            {
                Point = p, Direction = axis, Plane = plane, Kind = kind, Core = core, Edge = edge,
                Scale = kind == Voice.Perfect ? 1.20f : Mathf.Lerp(0.72f, 1.10f, intensity),
                Angle = Tau * Next(ref _sequence), Seed = _sequence
            };
            enabled = true;
            Play(p, kind, intensity);
        }

        private void LateUpdate()
        {
            // Keep the initial flash during hit-stop, but let sparks separate while time
            // is slowed. Never let a long frame skip the first contact pose altogether.
            float dt = Time.timeScale > 0f ? Mathf.Lerp(Time.deltaTime, Time.unscaledDeltaTime, 0.38f) : 0f;
            var camera = Camera.main;
            Vector3 eye = default;
            if (camera != null)
            {
                var pose = camera.transform;
                eye = pose.position;
                _right = pose.right;
                _up = pose.up;
                _front = pose.forward;
            }
            _points.Clear();
            _colors.Clear();
            _uv.Clear();
            _faces.Clear();
            float brightest = 0f;
            for (int i = _count - 1; i >= 0; --i)
            {
                var b = _bursts[i];
                if (b.Age >= 0.48f)
                {
                    _bursts[i] = _bursts[--_count];
                    continue;
                }
                _bursts[i].Age += dt;
                if (camera == null) continue;
                var offset = b.Point - eye;
                float distance = offset.magnitude;
                if (Vector3.Dot(offset, _front) < 0.28f || distance > 48f) continue;
                float visible = Mathf.InverseLerp(0.44f, 1.42f, distance) * Mathf.InverseLerp(48f, 28f, distance);
                if (visible < 0.01f) continue;
                Draw(b, visible);
                float pulse = Mathf.Clamp01(1f - b.Age / 0.105f);
                pulse *= pulse * b.Scale * visible;
                if (pulse <= brightest || distance > 14f) continue;
                brightest = pulse;
                _light.transform.position = b.Point - b.Direction * 0.12f;
                _light.range = 1.72f * b.Scale;
                _light.color = Color.Lerp(b.Edge, b.Core, 0.31f);
            }
            _light.enabled = brightest > 0.025f;
            _light.intensity = brightest * 1.04f;
            _view.enabled = _faces.Count > 0;
            if (_view.enabled)
            {
                _mesh.Clear();
                _mesh.SetVertices(_points);
                _mesh.SetColors(_colors);
                _mesh.SetUVs(0, _uv);
                _mesh.SetTriangles(_faces, 0);
            }
            if (_count == 0) enabled = false;
        }

        // Screen-facing brushwork at the depth of the contact. The fragments below
        // leave this plane and continue on independent 3D trajectories.
        private Vector3 Ray(float angle) => _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);

        private static Color Fade(Color c, float opacity)
        {
            c.a = Mathf.Clamp01(opacity);
            return c;
        }

        private int Mark(Vector3 p, Color c, Vector2 uv = default)
        {
            _points.Add(p);
            _colors.Add(c);
            _uv.Add(uv);
            return _points.Count - 1;
        }

        private void Tri(int a, int b, int c)
        {
            _faces.Add(a);
            _faces.Add(b);
            _faces.Add(c);
        }

        private void Glow(Vector3 p, float size, Color tint)
        {
            var x = _right * size;
            var y = _up * size;
            int a = Mark(p - x - y, tint, new Vector2(-1f, -1f));
            Mark(p + x - y, tint, new Vector2(1f, -1f));
            Mark(p + x + y, tint, new Vector2(1f, 1f));
            Mark(p - x + y, tint, new Vector2(-1f, 1f));
            Tri(a, a + 1, a + 2);
            Tri(a, a + 2, a + 3);
        }

        // A bright, narrow leading bevel with a longer trailing facet.
        private void Streak(Vector3 start, Vector3 end, float width, Color tail, Color head, bool chip = false)
        {
            var span = end - start;
            var side = Vector3.Cross(_front, span);
            if (side.sqrMagnitude < 0.000001f) return;
            side = side.normalized * width;
            var spine = start + span * (chip ? 0.45f : 0.73f);
            int a = Mark(start, tail);
            Mark(spine + side, head);
            Mark(end, head);
            Mark(spine - side, chip ? tail : head);
            Tri(a, a + 1, a + 2);
            Tri(a, a + 2, a + 3);
        }

        private void Arc(Vector3 center, float radius, float begin, float sweep, float width,
            Color tint, Color tip, float alpha)
        {
            const int segments = 11;
            for (int j = 0; j <= segments; j++)
            {
                float t = j / (float)segments;
                var ray = Ray(begin + sweep * t);
                var p = center + ray * (radius * (0.88f + 0.12f * t));
                var w = ray * (width * Mathf.Sin(t * Mathf.PI) * (0.49f + t));
                int a = Mark(p + w, Fade(tip, alpha * (0.37f + 0.63f * t)));
                Mark(p - w, Fade(tint, alpha * 0.86f));
                if (j == 0) continue;
                if (j > 1) Tri(a - 2, a - 1, a);
                if (j < segments) Tri(a, a - 1, a + 1);
            }
        }

        private void Draw(Burst b, float opacity)
        {
            var center = b.Point - _front * 0.065f;
            float s = b.Scale;
            float t = b.Age;
            float x = Vector3.Dot(_right, b.Direction);
            float y = Vector3.Dot(_up, b.Direction);
            float bearing = x * x + y * y < 0.042f ? 0.3f + 0.34f * Mathf.Sin(b.Angle) : Mathf.Atan2(y, x);
            bool guard = b.Kind == Voice.Guard || b.Kind == Voice.Perfect;
            bool perfect = b.Kind == Voice.Perfect;
            float flash = opacity * Mathf.Clamp01(1f - t / (perfect ? 0.16f : 0.11f));
            if (flash > 0.01f)
            {
                var ray = Ray(bearing);
                Glow(center, (0.35f + 1.3f * t) * s, Fade(b.Edge, flash * 0.45f));
                var white = Fade(Color.white, flash);
                var edge = Fade(b.Core, flash * 0.48f);
                var length = (guard ? 0.44f : 0.36f) * s;
                Streak(center - ray * length, center + ray * length * 0.49f, 0.034f * s, edge, white);
                var cross = Ray(bearing + 1.51f) * length * 0.69f;
                Streak(center - cross, center + cross * 0.48f, 0.018f * s, edge, white);
            }
            if (guard || b.Kind == Voice.Wind)
            {
                float f = Mathf.Clamp01(t / (perfect ? 0.29f : 0.21f));
                if (f < 1f)
                {
                    float radius = s * (0.16f + (2f - f) * f * 0.51f);
                    float angle = b.Angle * 0.23f + bearing + f * (guard ? 0.47f : 2.2f);
                    float alpha = opacity * (1f - f * f);
                    Arc(center, radius, angle, 1.84f, s * 0.021f, b.Edge, b.Core, alpha);
                    Arc(center, radius * 1.08f, angle + 3.05f, 1.42f, s * 0.013f, b.Edge, b.Core, alpha);
                    if (perfect)
                    {
                        var gold = new Color(1f, 0.72f, 0.19f);
                        Arc(center, radius * 0.79f, angle - f * 2f, -1.57f, 0.014f, gold, Color.white, alpha);
                        var ray = Ray(angle + 1.84f);
                        var at = center + ray * radius;
                        Streak(at - ray * 0.09f, at + ray * 0.14f, 0.034f, Fade(gold, alpha), Fade(Color.white, alpha));
                    }
                }
            }
            else if (b.Kind == Voice.Lightning) Forks(b, center, opacity);
            else if (t < 0.14f)
            {
                // The cut grazes the point along the projected strike, not a full circle.
                float side = bearing + (b.Angle < Mathf.PI ? 1.57f : -1.57f);
                float radius = s * (0.60f + t * 0.97f);
                Arc(center - Ray(side) * radius, radius, side - 0.69f + t * 2.4f,
                    1.23f, 0.017f * s, b.Edge, b.Core, opacity * (1f - t / 0.14f));
            }
            Fragments(b, center, opacity, guard);
        }

        private void Forks(Burst b, Vector3 center, float opacity)
        {
            if (b.Age > 0.17f) return;
            // Two short electrical discharges with different paths.
            uint seed = b.Seed;
            if (b.Age > 0.071f) Next(ref seed);
            float fade = opacity * (1f - b.Age / 0.17f);
            float radius = b.Scale * (0.48f + b.Age * 1.87f);
            for (int j = 0; j < 3; j++)
            {
                float angle = b.Angle + j * Tau / 3f;
                var axis = Ray(angle);
                var side = Ray(angle + 1.57f);
                var last = center;
                for (int k = 1; k <= 5; k++)
                {
                    float reach = k / 5f;
                    var p = center + (axis * reach + side * ((Next(ref seed) - 0.5f) * 0.44f)) * radius;
                    var tip = Fade(b.Core, fade);
                    var glow = Fade(b.Edge, fade * 0.8f);
                    Streak(last, p, 0.027f * (1.25f - reach), glow, glow);
                    Streak(last, p, 0.013f * (1.25f - reach), tip, Fade(Color.white, fade));
                    if (k == 3)
                        Streak(p, p + (axis + side) * radius * 0.25f, 0.011f, tip, glow);
                    last = p;
                }
            }
        }

        private void Fragments(Burst b, Vector3 center, float opacity, bool guard)
        {
            uint seed = b.Seed;
            bool hot = b.Kind == Voice.Fire;
            bool ice = b.Kind == Voice.Ice;
            bool wind = b.Kind == Voice.Wind;
            int count = b.Kind == Voice.Perfect ? 16 : hot ? 14 : wind ? 7 : 11;
            for (int j = 0; j < count; j++)
            {
                float angle = b.Angle + Tau * (j + Next(ref seed) * 0.61f) / count;
                float life = (hot ? 0.26f : 0.17f) + 0.21f * Next(ref seed);
                float force = 0.58f + 0.61f * Next(ref seed);
                float depth = Next(ref seed) - 0.61f;
                float t = b.Age + 0.021f;
                if (t >= life) continue;
                float q = t / life;
                float fade = opacity * (1f - q * q);
                float weight = b.Scale * force;
                var radial = b.Plane * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), depth);
                var axis = radial + b.Direction * (guard ? -0.63f : 0.27f);
                var velocity = axis * (weight * (wind ? 2.8f : 4.2f));
                var gravity = Vector3.up * (hot ? 5.2f : wind ? 0.8f : -7.1f);
                float drag = 1f / (1f + 2.75f * t);
                var p = center + velocity * (t * drag) + gravity * (0.5f * t * t);
                var tail = Fade(b.Edge, fade * 0.73f);
                var core = Fade(b.Core, fade);
                float size = weight * (1.17f - 0.59f * q);
                if (ice || wind || j % 3 == 0)
                {
                    var spin = Ray(angle + q * (j % 2 == 0 ? 3.7f : -4.7f));
                    var span = spin * (size * (ice ? 0.085f : 0.042f));
                    Streak(p - span, p + span, size * (ice ? 0.035f : 0.021f), tail, core, true);
                }
                else
                {
                    var lead = (velocity * (drag * drag) + gravity * t) * (0.022f + 0.041f * (1f - q));
                    float width = size * (hot ? 0.028f : 0.013f);
                    Streak(p - lead * 0.36f, p + lead * 0.64f, width, tail, core);
                    if (hot) Glow(p, width * 3.6f, Fade(b.Edge, fade * 0.3f));
                }
            }
        }

        private void Play(Vector3 point, Voice kind, float intensity)
        {
            // A cleave can contact a whole group in one simulation step.
            if (kind != Voice.Perfect && Time.unscaledTime < _lastSound + 0.045f) return;
            _lastSound = Time.unscaledTime;
            var voice = _voices[_channel];
            if (voice == null)
            {
                voice = new GameObject("Som do golpe").AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 0.95f;
                voice.dopplerLevel = 0f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 3.5f;
                voice.maxDistance = 24f;
                _voices[_channel] = voice;
            }
            _channel = (_channel + 1) % _voices.Length;
            var sample = _samples[(int)kind];
            if (sample == null) _samples[(int)kind] = sample = Synthesize(kind);
            if (sample == null) return;
            voice.Stop();
            voice.transform.position = point;
            voice.clip = sample;
            voice.pitch = 1.09f - 0.12f * intensity + (Next(ref _sequence) - 0.5f) * 0.13f;
            voice.volume = kind == Voice.Perfect ? 0.67f : 0.38f + intensity * 0.22f;
            voice.Play();
        }

        // Original foley: a descending drum head, a noise transient and a resonator
        // matched to the material. Only the first use of a voice builds its sample.
        private static AudioClip Synthesize(Voice kind)
        {
            const int rate = 24000;
            bool perfect = kind == Voice.Perfect;
            bool metal = perfect || kind == Voice.Guard;
            float length = perfect ? 0.45f : metal || kind == Voice.Ice ? 0.33f : 0.245f;
            var data = new float[(int)(rate * length)];
            uint seed = 5317u + (uint)kind;
            float low = 0f, mid = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float a = t * Tau;
                float noise = Next(ref seed) * 2f - 1f;
                low += (noise - low) * 0.081f;
                mid += (noise - mid) * 0.46f;
                float body = Mathf.Sin(a * 81f + 10.5f * (1f - Mathf.Exp(-93f * t)));
                float tap = body * (metal ? 0.25f : 0.50f) * Mathf.Exp(-32f * t);
                tap += (mid - low) * 0.61f * Mathf.Exp(-95f * t);
                float detail;
                switch (kind)
                {
                    case Voice.Guard:
                    case Voice.Perfect:
                        float pitch = perfect ? 988f : 524f;
                        float ring = 0.26f * Mathf.Sin(a * pitch) + 0.11f * Mathf.Sin(a * pitch * 2.53f);
                        detail = ring * Mathf.Exp(-(perfect ? 10f : 18f) * t);
                        detail += 0.14f * Mathf.Sin(a * pitch * 1.497f) * Mathf.Exp(-10f * t);
                        detail += (noise - mid) * 0.30f * Mathf.Exp(-46f * t);
                        break;
                    case Voice.Ice:
                        float crystal = Mathf.Sin(a * 1930f) + 0.52f * Mathf.Sin(a * 2761f);
                        detail = crystal * 0.17f * Mathf.Exp(-18f * t);
                        detail += (noise - mid) * (0.24f + 0.16f * Mathf.Sin(a * 46f)) * Mathf.Exp(-23f * t);
                        break;
                    case Voice.Lightning:
                        float gate = Mathf.Sin(a * (32f + t * 230f));
                        detail = ((noise - mid) * 0.57f + 0.19f * Mathf.Sin(a * 134f)) *
                            (gate > 0f ? 1f : 0.18f) * Mathf.Exp(-15f * t);
                        break;
                    case Voice.Fire:
                        detail = (1.06f * low + 0.44f * mid) * Mathf.Exp(-13f * t);
                        break;
                    case Voice.Wind:
                        detail = (mid - low) * Mathf.Sin(a * (207f - 372f * t)) * 0.85f * Mathf.Exp(-10f * t);
                        break;
                    default:
                        detail = (0.47f * mid + 0.18f * Mathf.Sin(a * 321f)) * Mathf.Exp(-33f * t);
                        break;
                }
                float envelope = Mathf.Clamp01(t * 740f) * Mathf.Clamp01((length - t) * 110f);
                float sample = (tap + detail) * envelope;
                data[i] = sample / (1f + Mathf.Max(0f, Mathf.Abs(sample) - 0.8f));
            }
            var clip = AudioClip.Create("Combate " + kind, data.Length, 1, rate, false);
            if (clip != null) clip.SetData(data, 0);
            return clip;
        }
    }
}
