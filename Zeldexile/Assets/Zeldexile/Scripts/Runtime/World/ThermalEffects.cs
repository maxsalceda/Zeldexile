using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World
{
    /// <summary>Shared geometry for the island hearth, burning grass and thermals.
    /// A patch uses one renderer per effect. All motion runs in the vertex shader.</summary>
    internal static class ThermalEffects
    {
        private static Mesh _fire, _air;
        private static Material _material;
        private static readonly int Born = Shader.PropertyToID("_Birth");
        private static MaterialPropertyBlock _properties;

        internal static GameObject Flames(Transform parent, float topY)
        {
            if (_fire == null) _fire = BuildFire();
            bool hearth = parent.TryGetComponent<Campfire>(out _);
            var position = parent.position;
            // Bury the blades' roots in the grass. On the island hearth the
            // stone rim is 70 cm in radius and the pot sits 25 cm above it.
            position.y = topY - (hearth ? 0.015f : 0.22f);
            return Mount(parent, _fire, position, hearth ? new Vector3(0.58f, 0.46f, 0.58f) : Vector3.one);
        }

        internal static void UpdraftColumn(Transform parent, float radius, float height)
        {
            if (radius <= 0f || height <= 0f) return;
            if (_air == null) _air = BuildAir();
            Mount(parent, _air, parent.position, new Vector3(radius, height, radius));
        }

        private static GameObject Mount(Transform parent, Mesh mesh, Vector3 position, Vector3 scale)
        {
            if (_material == null)
            {
                _material = new Material(Resources.Load<Shader>("Shaders/Thermal"))
                {
                    name = "Brasa e ar quente",
                    enableInstancing = true
                };
            }
            var go = new GameObject(mesh.name);
            // Rotate the distribution between tiles without advancing the gameplay RNG.
            var yaw = Mathf.Repeat(position.x * 137.508f + position.z * 51.142f, 360f);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = scale;
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _properties ??= new MaterialPropertyBlock();
            _properties.SetFloat(Born, Time.time);
            renderer.SetPropertyBlock(_properties);
            return go;
        }

        private static Mesh BuildFire()
        {
            var mesh = new Strips();
            var random = new System.Random(9167);
            float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Vector3 Scatter(float r)
            {
                var a = Range(0f, Mathf.PI * 2f);
                return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
            }

            // Draw diffuse shapes first, then the white-hot cores and cinders.
            mesh.Add(Vector3.up * 0.35f, 1, 1, 0f, 1.65f, 1.1f);
            for (int i = 0; i < 5; i++)
                mesh.Add(Scatter(Range(0.12f, 0.53f)), 1, 2, i / 5f, Range(0.34f, 0.62f), Range(1.7f, 2.8f));
            for (int i = 0; i < 17; i++)
            {
                // A broken crown of shorter tongues around taller central flames.
                float r = 0.86f * Mathf.Sqrt((16.5f - i) / 17f);
                float angle = i * 2.39996f + Range(-0.23f, 0.23f);
                var anchor = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
                float height = Range(0.94f, 1.52f) * (1f - 0.35f * r);
                mesh.Add(anchor, 8, 0, Range(0f, 1f), Range(0.16f, 0.31f), height);
            }
            for (int i = 0; i < 21; i++)
                mesh.Add(Scatter(Range(0.1f, 0.82f)), 1, 3, i / 21f, Range(0.012f, 0.031f), Range(1.35f, 2.95f));
            return mesh.Finish("Chamas", new Bounds(Vector3.up * 1.8f, new Vector3(5f, 4.8f, 5f)));
        }

        private static Mesh BuildAir()
        {
            var mesh = new Strips();
            // Full column height is normalized. Stroke lengths stay in metres.
            for (int i = 0; i < 7; i++)
                mesh.Add(Vector3.zero, 14, 4, i / 7f, i % 3 == 0 ? 0.072f : 0.043f, 2.6f + i * 0.37f);
            for (int i = 0; i < 14; i++)
                mesh.Add(Vector3.zero, 1, 5, i / 14f, i % 2 == 0 ? 0.019f : 0.012f, 0.08f + i * 0.009f);
            return mesh.Finish("Espirais de ar quente", new Bounds(Vector3.up * 0.5f, new Vector3(2.3f, 1.1f, 2.3f)));
        }

        private sealed class Strips
        {
            private readonly List<Vector3> _points = new();
            private readonly List<Vector2> _uv = new();
            private readonly List<Vector4> _shape = new();
            private readonly List<int> _indices = new();

            // The two edges share the same centerline anchor. The vertex shader
            // unfolds them toward each camera, including the lake mirror.
            public void Add(Vector3 anchor, int steps, int kind, float seed, float width, float length)
            {
                var shape = new Vector4(kind, seed, width, length);
                for (int j = 0; j <= steps; j++)
                {
                    int a = _points.Count;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        _points.Add(anchor);
                        _uv.Add(new Vector2(side, (float)j / steps));
                        _shape.Add(shape);
                    }
                    if (j == 0) continue;
                    _indices.Add(a - 2); _indices.Add(a); _indices.Add(a - 1);
                    _indices.Add(a - 1); _indices.Add(a); _indices.Add(a + 1);
                }
            }

            public Mesh Finish(string name, Bounds bounds)
            {
                var result = new Mesh { name = name };
                result.SetVertices(_points);
                result.SetUVs(0, _uv);
                result.SetUVs(1, _shape);
                result.SetTriangles(_indices, 0, false);
                result.bounds = bounds;
                result.UploadMeshData(true);
                return result;
            }
        }
    }
}
