using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Gameplay;

namespace Zeldexile.World
{
    /// <summary>Footprints of the spells themselves, independent of contact reactions on
    /// creatures. All ongoing wavefronts and chain discharges share one translucent mesh.</summary>
    [DefaultExecutionOrder(1170)]
    internal sealed class ElementEchoes : MonoBehaviour
    {
        private enum Form { Dust, Ember, Frost, Gust, Charge, Chain, Pool }

        private struct Wake
        {
            internal Form Shape;
            internal Vector3 At, End;
            internal Color Ink;
            internal float Radius, Heading, Spread, Age, Duration;
            internal uint Seed;
            internal WaterVolume Water;
        }

        private const float Tau = 2f * Mathf.PI;
        private static readonly Color Violet = new(0.53f, 0.29f, 1f);
        private static readonly Color Gold = new(1f, 0.94f, 0.39f);
        private static readonly Color Mint = new(0.34f, 1f, 0.84f);

        private static ElementEchoes _active;
        private readonly Wake[] _wakes = new Wake[14];
        private readonly Vector3[] _bolt = new Vector3[22];
        private readonly List<Vector3> _points = new(4096);
        private readonly List<Color32> _tints = new(4096);
        private readonly List<Vector2> _uv = new(4096);
        private readonly List<int> _indices = new(12288);
        private Mesh _mesh;
        private MeshRenderer _view;
        private Material _material;
        private Vector3 _eye, _front, _right;
        private int _count, _previous;
        private uint _seed = 3817u;

        internal static void Area(Vector3 position, float radius, Color tint,
            Element element = Element.None, Vector3 direction = default)
        {
            if (radius <= 0f) return;
            var w = new Wake
            {
                At = position, Radius = radius, Ink = tint, Duration = 0.34f
            };
            switch (element)
            {
                case Element.Fire:
                    w.Shape = Form.Ember;
                    w.Ink = new Color(1f, 0.26f, 0.055f);
                    break;
                case Element.Ice:
                    w.Shape = Form.Frost;
                    w.Ink = new Color(0.22f, 0.71f, 1f);
                    break;
                case Element.Wind:
                    w.Shape = Form.Gust;
                    w.Ink = Mint;
                    w.Duration = 0.42f;
                    w.Heading = Mathf.Atan2(direction.z, direction.x);
                    // Lufada uses range for reach and radius to widen the fan.
                    w.Spread = (35f + radius * 3f) * Mathf.Deg2Rad;
                    w.Radius = RuneCatalog.Lufada.Base.Range;
                    break;
                case Element.Lightning:
                    w.Shape = Form.Charge;
                    w.Duration = radius < 0.4f ? 0.16f : 0.26f;
                    if (radius > 4f)
                    {
                        w.Water = WaterVolume.At(position - Vector3.up * 0.08f);
                        if (w.Water != null) w.Shape = Form.Pool;
                    }
                    break;
                default:
                    w.Shape = Form.Dust;
                    w.Duration = 0.22f;
                    break;
            }
            Queue(w);
        }

        internal static void Chain(Vector3 from, Vector3 to)
        {
            float length = Vector3.Distance(from, to);
            if (length < 0.02f) return;
            Queue(new Wake { At = from, End = to, Shape = Form.Chain, Radius = length, Duration = 0.20f });
        }

        private static void Queue(Wake w)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            if (camera == null || Vector3.Distance(camera.transform.position, w.At) > 85f + w.Radius) return;
            if (_active == null)
                _active = new GameObject("Rastros de runas").AddComponent<ElementEchoes>();
            _active.StartWake(w);
        }

        private void StartWake(Wake w)
        {
            int index = _count;
            if (index < _wakes.Length) ++_count;
            else
            {
                index = 0;
                for (int i = 1; i < _count; ++i)
                    if (_wakes[i].Age > _wakes[index].Age) index = i;
            }
            Next(ref _seed);
            w.Seed = _seed;
            _wakes[index] = w;
            enabled = true;
        }

        private void Awake()
        {
            _mesh = new Mesh { name = "Ondas e filamentos" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _view = gameObject.AddComponent<MeshRenderer>();
            _view.enabled = false;
            _material = new Material(Shader.Find("Zeldexile/ImpactInk")) { name = "Contorno das runas" };
            _view.sharedMaterial = _material;
            _view.shadowCastingMode = ShadowCastingMode.Off;
            _view.receiveShadows = false;
            _view.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _view.lightProbeUsage = LightProbeUsage.Off;
            _view.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void OnDestroy()
        {
            if (_active == this) _active = null;
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            if (camera != null)
            {
                var pose = camera.transform;
                _eye = pose.position;
                _front = pose.forward;
                _right = pose.right;
            }
            _points.Clear();
            _tints.Clear();
            _uv.Clear();
            _indices.Clear();
            for (int i = _count - 1; i >= 0; --i)
            {
                var w = _wakes[i];
                float t = w.Age / w.Duration;
                if (t >= 1f)
                {
                    _wakes[i] = _wakes[--_count];
                    _wakes[_count] = default;
                    continue;
                }
                _wakes[i].Age += Time.deltaTime;
                if (camera == null || Vector3.Dot(_front, w.At - _eye) < -w.Radius) continue;
                float strength = 1f - t * t;
                switch (w.Shape)
                {
                    case Form.Chain: Lightning(w, t, strength); break;
                    case Form.Pool: Conduct(w, t, strength); break;
                    case Form.Gust: Gale(w, t, strength); break;
                    case Form.Charge: Charge(w, t, strength); break;
                    default: Wave(w, t, strength * w.Ink.a); break;
                }
            }
            _view.enabled = _indices.Count != 0;
            if (_view.enabled)
            {
                _mesh.Clear();
                _mesh.SetVertices(_points);
                _mesh.SetColors(_tints);
                _mesh.SetUVs(0, _uv);
                _mesh.SetTriangles(_indices, 0);
            }
            if (_count == 0) enabled = false;
        }

        private static float Next(ref uint seed)
        {
            seed = unchecked(1664525u * seed + 1013904223u);
            return (seed >> 8) * (1f / 16777216f);
        }

        private static Vector3 Ray(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        private void Begin() => _previous = -1;

        private void Row(Vector3 p, Vector3 width, Color a, Color b, float opacity, float feather = 0f)
        {
            opacity *= Mathf.InverseLerp(0.31f, 1.15f, Vector3.Distance(_eye, p));
            a.a = b.a = Mathf.Clamp01(opacity);
            int n = _points.Count;
            _points.Add(p - width);
            _points.Add(p + width);
            _tints.Add(a);
            _tints.Add(b);
            _uv.Add(new Vector2(-feather, 0f));
            _uv.Add(new Vector2(feather, 0f));
            if (_previous >= 0)
            {
                _indices.Add(_previous);
                _indices.Add(_previous + 1);
                _indices.Add(n);
                _indices.Add(n);
                _indices.Add(_previous + 1);
                _indices.Add(n + 1);
            }
            _previous = n;
        }

        // Allow the wake to climb low banks, but do not teleport it to a cliff above.
        private static Vector3 Surface(Vector3 p)
        {
            var world = RegionWorld.Current;
            if (world == null || world.Field == null) return p;
            var local = p - world.Origin;
            if (!world.Field.Contains(local.x, local.z)) return p;
            float y = world.Field.Height(local.x, local.z) + world.Origin.y + 0.075f;
            if (y > p.y && y - p.y < 0.63f) p.y = y;
            return p;
        }

        private void Wave(Wake w, float t, float opacity)
        {
            bool hot = w.Shape == Form.Ember;
            bool dust = w.Shape == Form.Dust;
            var seed = w.Seed;
            var tip = hot ? new Color(1f, 0.88f, 0.30f) : Color.white;
            float reach = w.Radius * (1f - Mathf.Pow(1f - t, 3f) * 0.74f);
            float phase = Next(ref seed) * Tau;
            float scale = Mathf.Clamp(w.Radius, 0.3f, 2f);
            float lift = scale * (0.055f + t * (hot ? 0.21f : 0.065f));
            if (!dust)
            {
                // Broken edge of the pressure wave. Leave the central contact unobstructed.
                for (int arc = 0; arc < 4; arc++)
                {
                    float angle = phase + Tau * arc * 0.25f + (hot ? t * 0.55f : 0f);
                    Begin();
                    for (int i = 0; i <= 9; i++)
                    {
                        float u = i / 9f;
                        var ray = Ray(angle + u * 1.25f);
                        var p = Surface(w.At + ray * reach + Vector3.up * (lift * (0.86f + u * 0.29f)));
                        float crest = Mathf.Sin(u * Mathf.PI);
                        var width = (ray * 0.022f + Vector3.up * 0.046f) * (scale * (0.08f + crest));
                        Row(p, width, w.Ink, tip, opacity * crest * 0.68f);
                    }
                }
            }

            int amount = dust ? 6 : hot ? 13 : 10;
            for (int i = 0; i < amount; ++i)
            {
                float angle = phase + Tau * (i + Next(ref seed) * 0.58f) / amount;
                float length = (0.49f + Next(ref seed) * 0.51f) * reach;
                float height = scale * (0.18f + 0.25f * Next(ref seed));
                var ray = Ray(angle);
                var side = new Vector3(-ray.z, 0f, ray.x);
                var basePoint = Surface(w.At + ray * length + Vector3.up * lift);
                Begin();
                if (hot)
                {
                    // Small, detached tongues with a hooked tip and a shrinking waist.
                    for (int j = 0; j <= 4; j++)
                    {
                        float u = j * 0.25f;
                        var p = basePoint + (Vector3.up * u + side * (u * u * 0.61f)
                            - ray * (u * 0.42f)) * height;
                        float waist = Mathf.Sin(u * Mathf.PI) * (1.19f - u * 0.68f);
                        var width = (ray + side * 0.67f) * (height * (0.012f + waist * (1f - t) * 0.28f));
                        Row(p, width, tip, w.Ink, opacity * (0.95f - u * 0.64f));
                    }
                }
                else
                {
                    // Ice splinters are elongated wedges. Dry hits only kick up a small chip.
                    var axis = Vector3.up + ray * (dust ? 1.16f : 0.52f);
                    var width = (side - ray * 0.4f) * height * (dust ? 0.14f : 0.24f);
                    var offset = axis * (height * (dust ? 0.49f : 1f) * (1f - 0.64f * t));
                    Row(basePoint, width * 0.11f, w.Ink, w.Ink, opacity * 0.19f);
                    Row(basePoint + offset * 0.46f, width, w.Ink, tip, opacity * 0.83f);
                    Row(basePoint + offset, width * 0.035f, tip, tip, opacity * 0.68f);
                }
            }
        }

        private void Gale(Wake w, float t, float opacity)
        {
            // Three successive folded ribbons fan out only inside the cast cone.
            for (int k = 0; k < 3; k++)
            {
                float f = Mathf.Clamp01((t - k * 0.104f) * 1.37f);
                if (f <= 0f && k != 0) continue;
                float reach = w.Radius * (0.12f + 0.88f * f * (2f - f));
                float spin = k * 1.91f + t * 5.4f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Begin();
                    for (int i = 0; i <= 12; i++)
                    {
                        float u = i / 12f;
                        var ray = Ray(w.Heading + w.Spread * side * u);
                        float curl = Mathf.Sin(u * 5f + spin);
                        var p = w.At + ray * (reach * (1f - 0.21f * u * u))
                            + Vector3.up * (curl * 0.29f - 0.23f * k);
                        var width = (Vector3.up * 0.083f + ray * (0.068f * curl)) *
                            (0.12f + Mathf.Sin(u * Mathf.PI));
                        float strength = opacity * (1f - f * 0.62f);
                        Row(p, width, w.Ink, Color.white, strength * (0.85f - u * 0.18f), 0.24f);
                    }
                }
            }

            // Loose leaves bend up into the pressure front and turn edge-on.
            uint seed = w.Seed;
            for (int i = 0; i < 9; i++)
            {
                float angle = w.Heading + w.Spread * (i + Next(ref seed) - 4.5f) * 0.21f;
                var ray = Ray(angle);
                float distance = w.Radius * (0.14f + 0.81f * t) * (0.61f + Next(ref seed) * 0.39f);
                float phase = i * 4.21f + 8f * t;
                var p = w.At + ray * distance + Vector3.up * (0.39f * Mathf.Sin(phase) - 0.17f);
                var axis = ray * 0.17f + Vector3.up * (Mathf.Cos(phase) * 0.09f);
                var side = new Vector3(-ray.z, 0.61f, ray.x) * 0.047f;
                var leaf = i % 2 == 0 ? new Color(0.78f, 0.99f, 0.42f) : w.Ink;
                Begin();
                Row(p - axis, side * 0.03f, leaf, leaf, opacity * 0.26f);
                Row(p, side, leaf, Color.white, opacity * 0.88f);
                Row(p + axis, side * 0.03f, leaf, leaf, opacity * 0.61f);
            }
        }

        private void Lightning(Wake w, float t, float opacity)
        {
            uint seed = w.Seed;
            if (t > 0.38f) Next(ref seed);
            // The return stroke takes another path between the same two conductors.
            float pulse = 1f - 0.61f * Mathf.Exp(-430f * (t - 0.37f) * (t - 0.37f));
            float width = Mathf.Clamp(w.Radius * 0.008f, 0.017f, 0.046f);
            Filament(w.At, w.End, width, opacity * pulse, ref seed, true);
        }

        private void Charge(Wake w, float t, float opacity)
        {
            bool warning = w.Radius < 0.4f;
            var seed = w.Seed;
            float phase = Next(ref seed) * Tau;
            float reach = w.Radius * (warning ? 1f : 1f - 0.59f * (1f - t) * (1f - t));
            if (t > 0.47f) Next(ref seed);
            int strokes = warning ? 3 : 5;
            for (int i = 0; i < strokes; ++i)
            {
                float angle = phase + Tau * i / strokes;
                var dir = Ray(angle);
                var start = w.At + dir * reach * (warning ? 0.04f : 0.42f);
                var end = w.At + Ray(angle + 0.68f) * reach;
                if (warning)
                {
                    start.y -= 0.075f;
                    end.y += 0.12f;
                }
                else
                {
                    start = Surface(start + Vector3.up * 0.07f);
                    end = Surface(end + Vector3.up * 0.13f);
                }
                Filament(start, end, warning ? 0.008f : 0.018f, opacity, ref seed, false);
            }
        }

        private void Conduct(Wake w, float t, float opacity)
        {
            if (w.Water == null) return;
            // The whole lake can conduct. Keep the cost bounded and the charge on
            // the visible water near the viewer, irrespective of the trigger's size.
            var seed = w.Seed;
            var focus = _eye + _front * Mathf.Min(w.Radius, 9f);
            focus.y = w.At.y;
            var at = w.At + Vector3.ClampMagnitude(focus - w.At, w.Radius * 0.83f);
            float span = Mathf.Min(w.Radius * 0.71f, 8f);
            for (int j = 0; j < 6; j++)
            {
                float angle = Tau * (j + Next(ref seed) * 0.41f) / 6f;
                var a = at + Ray(angle) * span * 0.24f;
                var b = at + Ray(angle + 0.74f) * (span * (0.63f + 0.35f * t));
                if (!w.Water.Contains(a - Vector3.up * 0.08f) || !w.Water.Contains(b - Vector3.up * 0.08f)) continue;
                a.y = w.Water.HeightAt(a) + 0.09f;
                b.y = w.Water.HeightAt(b) + 0.09f;
                Filament(a, b, 0.031f, opacity * 0.85f, ref seed, false);
            }
        }

        private void Filament(Vector3 a, Vector3 b, float width, float alpha, ref uint seed, bool branch)
        {
            var axis = b - a;
            float length = axis.magnitude;
            var side = Vector3.Cross(axis, _front);
            side = side.sqrMagnitude < 0.0001f ? _right : side.normalized;
            var away = Vector3.Cross(axis.normalized, side);
            float amplitude = Mathf.Min(length * 0.19f, 0.32f);
            int n = Mathf.Clamp(Mathf.CeilToInt(length * 3.5f), 4, _bolt.Length - 1);
            _bolt[0] = a;
            _bolt[n] = b;
            for (int j = 1; j < n; j++)
            {
                var random = side * (2f * Next(ref seed) - 1f) + away * (Next(ref seed) - 0.5f);
                _bolt[j] = Vector3.Lerp(a, b, j / (float)n) + random * amplitude;
            }
            // A narrow white-gold wire inside a dim violet sheath.
            for (int k = 0; k < 2; ++k)
            {
                Begin();
                for (int j = 0; j <= n; ++j)
                {
                    float taper = j == 0 || j == n ? 0.09f : 1.14f - 0.56f * j / n;
                    var path = _bolt[j];
                    if (k == 0)
                        Row(path, side * (taper * width * 5.6f), Violet, Violet, alpha * 0.62f, 1f);
                    else
                        Row(path, side * (taper * width), Gold, Color.white, alpha);
                }
            }
            if (!branch) return;
            for (int i = 1; i <= 2; i++)
            {
                float sign = i == 1 ? 1f : -1f;
                var off = _bolt[i * n / 3];
                var twig = side * (sign * amplitude * 1.52f) + axis * 0.11f;
                Begin();
                Row(off, side * width * 0.58f, Gold, Color.white, alpha * 0.85f);
                Row(off + twig * 0.4f, side * width * 0.41f, Gold, Color.white, alpha * 0.72f);
                Row(off + twig * 0.56f - side * (amplitude * 0.43f * sign), side * width * 0.28f, Gold, Violet, alpha * 0.63f);
                Row(off + twig, side * width * 0.04f, Violet, Violet, 0f);
            }
        }
    }
}
