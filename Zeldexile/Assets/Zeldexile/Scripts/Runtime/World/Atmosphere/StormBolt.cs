using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>One discharge and its cooling trail. WeatherEffects owns the
    /// timing, damage and chain reactions. This object draws only the channel.</summary>
    internal sealed class StormBolt : MonoBehaviour
    {
        private const float Duration = 0.425f;
        private const int Steps = 128;
        private static readonly int Age = Shader.PropertyToID("_Age");
        private static StormBolt _active;
        private readonly Vector3[] _channel = new Vector3[Steps + 1];
        private readonly Vector3[] _branch = new Vector3[17];
        private readonly Vector3[] _twig = new Vector3[9];
        private readonly List<Vector3> _vertices = new(1280);
        private readonly List<Vector3> _directions = new(1280);
        private readonly List<Vector4> _data = new(1280);
        private readonly List<int> _triangles = new(3840);
        private MeshRenderer _renderer;
        private Material _material;
        private Mesh _mesh;
        private Light _light;
        private Vector3 _right, _depth;
        private float _start;
        private uint _seed = 0x731ac14u;

        internal static void Show(Vector3 ground)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (_active == null)
                _active = new GameObject("Descarga na tempestade").AddComponent<StormBolt>();
            // Keep the first envelope if several strikes arrive in one burst.
            if (!_active.enabled) _active.Ignite(ground, cam.transform);
        }

        private void Awake()
        {
            _mesh = new Mesh { name = "Canal de descarga" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _material = new Material(Shader.Find("Zeldexile/StormBolt")) { name = "Corona da descarga" };
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var pool = new GameObject("Luz do impacto");
            pool.transform.SetParent(transform, false);
            pool.transform.localPosition = Vector3.up * 1.56f;
            _light = pool.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.color = new Color(0.34f, 0.59f, 1f);
            _light.range = 7.5f;
            _light.renderMode = LightRenderMode.ForcePixel;
            enabled = false;
        }

        private void OnDisable()
        {
            if (_renderer != null) _renderer.enabled = false;
            if (_light != null) _light.enabled = false;
        }

        private void OnDestroy()
        {
            if (_active == this) _active = null;
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void Ignite(Vector3 ground, Transform eye)
        {
            transform.position = ground;
            _vertices.Clear();
            _directions.Clear();
            _data.Clear();
            _triangles.Clear();

            // Choose a plane once, then leave the entire fork fixed in the
            // landscape. Only the cross-section faces the moving camera.
            var toGround = ground - eye.position;
            _depth = Vector3.ProjectOnPlane(toGround, Vector3.up).normalized;
            if (_depth.sqrMagnitude < 0.5f) _depth = Vector3.forward;
            _right = Vector3.Cross(Vector3.up, _depth);
            if (Vector3.Dot(toGround, eye.right) < 0f) _right = -_right;
            Leader();
            Forks();
            Bloom();

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetNormals(_directions);
            _mesh.SetUVs(0, _data);
            _mesh.SetTriangles(_triangles, 0);
            var bounds = _mesh.bounds;
            bounds.Expand(5f);
            _mesh.bounds = bounds;
            _start = Time.time;
            enabled = true;
            _renderer.enabled = true;
            _light.enabled = true;
            Envelope(0f);
        }

        private void LateUpdate()
        {
            float t = (Time.time - _start) / Duration;
            if (t >= 1f) enabled = false;
            else Envelope(t);
        }

        private void Envelope(float t)
        {
            _material.SetFloat(Age, t);
            float rise = Mathf.SmoothStep(0.64f, 1f, t / 0.085f);
            float fall = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.085f, 0.71f, t));
            _light.intensity = 2.2f * rise * fall;
            if (fall == 0f) _light.enabled = false;
        }

        // Local noise keeps cosmetic variation out of the weather simulation.
        private float Range(float min, float max)
        {
            _seed = unchecked(_seed * 1664525u + 1013904223u);
            return Mathf.Lerp(min, max, (_seed >> 8) * (1f / 16777216f));
        }

        private void Leader()
        {
            _channel[0] = Vector3.down * 0.12f;
            float drift = Range(3.1f, 5.2f);
            float lateral = 0f;
            float depth = 0f;
            for (int i = 8; i <= Steps; i += 8)
            {
                float h = i * (72f / Steps);
                float bias = drift * Mathf.Min(1f, h / 14f);
                lateral = 0.46f * (lateral - bias) + bias + Range(-2.1f, 2.1f);
                depth = depth * 0.63f + Range(-1.65f, 1.65f);
                _channel[i] = Vector3.up * h + _right * lateral + _depth * depth;
                Subdivide(_channel, i - 8, i, _right, 0.96f);
            }
            Trace(_channel, 0, 1f);
        }

        private void Forks()
        {
            // Strong low forks divide again, but never connect to a second
            // point on the ground. The electrical hit remains unambiguous.
            int anchor = 8;
            for (int i = 0; i < 12 && anchor < Steps - 3; i++)
            {
                var root = _channel[anchor];
                var outwards = _right * (i % 2 == 0 ? 1f : -1f);
                float reach = Mathf.Min(13f, 1.6f + root.y * Range(0.34f, 0.62f));
                float drop = Mathf.Min(root.y - 1.1f, reach * Range(0.38f, 1.11f));
                _branch[0] = root;
                _branch[16] = root + outwards * reach - Vector3.up * drop + _depth * Range(-0.55f, 0.55f) * reach;
                var across = (outwards * drop + Vector3.up * reach).normalized;
                Subdivide(_branch, 0, 16, across, reach * 0.29f);
                Trace(_branch, 1, Range(0.41f, 0.60f));

                int twigs = i % 3 == 0 ? 1 : 2;
                for (int j = 0; j < twigs; j++)
                {
                    int split = j == 0 ? (int)Range(3f, 7.95f) : (int)Range(9f, 13.9f);
                    float span = reach * Range(0.24f, 0.49f);
                    _twig[0] = _branch[split];
                    var direction = j == 0 ? outwards * Range(0.07f, 0.46f) - Vector3.up :
                        outwards + Vector3.up * Range(-0.17f, 0.35f);
                    _twig[8] = _twig[0] + (direction + _depth * Range(-0.54f, 0.54f)) * span;
                    _twig[8].y = Mathf.Max(0.63f, _twig[8].y);
                    Subdivide(_twig, 0, 8, across, span * 0.28f);
                    Trace(_twig, 2, Range(0.20f, 0.31f));
                }
                anchor += i < 5 ? (int)Range(6f, 10f) : (int)Range(10f, 16f);
            }
        }

        // Uneven midpoint displacements at successively finer scales make
        // small kinks along the stroke without regenerating it every frame.
        private void Subdivide(Vector3[] points, int start, int end, Vector3 across, float spread)
        {
            for (int step = end - start; step > 1; step /= 2)
            {
                for (int i = start; i < end; i += step)
                {
                    var p = (points[i] + points[i + step]) * 0.5f;
                    p += (across * Range(-1f, 1f) + _depth * Range(-0.53f, 0.53f)) * spread;
                    points[i + step / 2] = p;
                }
                spread *= 0.52f;
            }
        }

        private void Trace(Vector3[] points, int order, float width)
        {
            int last = points.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                var p = points[i];
                var tangent = (points[Mathf.Min(i + 1, last)] - points[Mathf.Max(0, i - 1)]).normalized;
                float t = (float)i / last;
                float taper = order == 0 ? Mathf.Lerp(0.64f, 1f, Mathf.Clamp01(p.y / 16f)) : 1f - 0.91f * t;
                float radius = width * taper * Range(0.90f, 1.07f);
                float heat = order == 0 ? 1f : (order == 1 ? 0.90f : 0.64f) * (1f - t * t);
                float life = order == 0 ? 1f : (order == 1 ? 0.82f : 0.59f) - t * 0.28f;
                Row(p, tangent, new Vector4(-1f, radius, heat, life), new Vector4(1f, radius, heat, life), i != 0);
            }
        }

        // A small veil of ionised rain at the foot of the channel. No extra
        // particle system, and the hill can still occlude the impact.
        private void Bloom()
        {
            var p = Vector3.up * 0.56f;
            Row(p, Vector3.zero, new Vector4(-1, -1, 1, -1), new Vector4(1, -1, 1, -1), false);
            Row(p, Vector3.zero, new Vector4(-1, 1, 1, -1), new Vector4(1, 1, 1, -1), true);
        }

        private void Row(Vector3 p, Vector3 tangent, Vector4 a, Vector4 b, bool join)
        {
            int k = _vertices.Count;
            _vertices.Add(p);
            _vertices.Add(p);
            _directions.Add(tangent);
            _directions.Add(tangent);
            _data.Add(a);
            _data.Add(b);
            if (!join) return;
            _triangles.Add(k - 2);
            _triangles.Add(k - 1);
            _triangles.Add(k);
            _triangles.Add(k);
            _triangles.Add(k - 1);
            _triangles.Add(k + 1);
        }
    }
}
