using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.World.Region;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// Pollen, dust and the odd downy seed in the air of a dry day: a box of points that repeats around the camera and
    /// goes with the wind (Zeldexile/AirMotes). They show against the sun and hardly at all with it behind one's back;
    /// none at night, in the rain, under a roof, in the cave or under water.
    /// </summary>
    internal sealed class AirMotes : MonoBehaviour
    {
        private const int Count = 800;
        private static readonly int ShowId = Shader.PropertyToID("_Show");
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private Material _material;
        private float _show;

        internal static AirMotes Create(Transform root)
        {
            var go = new GameObject("Poeira e sementes no ar");
            go.transform.SetParent(root, false);
            return go.AddComponent<AirMotes>();
        }

        private void Awake()
        {
            var shader = Shader.Find("Zeldexile/AirMotes");
            if (shader == null)
            {
                enabled = false;
                return;
            }
            var rng = new System.Random(8713);
            float Roll() => (float)rng.NextDouble();
            var at = new Vector3[Count * 4];
            var corner = new Vector2[Count * 4];
            var seed = new Vector4[Count * 4];
            var order = new int[Count * 6];
            for (var i = 0; i < Count; i++)
            {
                var p = new Vector3(Roll(), Roll(), Roll());
                // One in twenty is a seed with its down; the rest is dust.
                var s = new Vector4(Roll(), Roll(), Roll(), i % 20 == 0 ? 1f : 0f);
                for (var k = 0; k < 4; k++)
                {
                    at[i * 4 + k] = p;
                    corner[i * 4 + k] = new Vector2(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f);
                    seed[i * 4 + k] = s;
                }
                int b = i * 4, t = i * 6;
                order[t] = b; order[t + 1] = b + 1; order[t + 2] = b + 2;
                order[t + 3] = b; order[t + 4] = b + 2; order[t + 5] = b + 3;
            }
            _mesh = new Mesh { name = "Poeira no ar", hideFlags = HideFlags.HideAndDontSave };
            _mesh.SetVertices(at);
            _mesh.SetUVs(0, corner);
            _mesh.SetUVs(1, seed);
            _mesh.SetTriangles(order, 0);
            // The shader puts them around the camera, wherever it is.
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 20000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.enabled = false;
        }

        private void LateUpdate()
        {
            var sky = AtmosphereController.Current;
            var cam = Camera.main;
            var goal = 0f;
            if (sky != null && cam != null && !Underwater.UnderwaterView.Submerged)
                goal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.22f, sky.SunHeight)) *
                       (1f - Mathf.Clamp01(sky.RainIntensity * 5f)) * (1f - Indoors.Cover(cam.transform.position));
            _show = Mathf.MoveTowards(_show, goal, Time.deltaTime * 0.8f);
            var seen = _show > 0.004f;
            if (_renderer.enabled != seen) _renderer.enabled = seen;
            if (seen) _material.SetFloat(ShowId, _show);
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }
    }
}
