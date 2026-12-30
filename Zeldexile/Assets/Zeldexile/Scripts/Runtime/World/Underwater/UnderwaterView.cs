using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Underwater
{
    /// <summary>
    /// The view below the surface of any swimmable water. When the camera goes under, full-screen passes over the
    /// opaque scene (Underwater.shader) takes the colours away with distance and depth, lights the bed and draws the
    /// surface from below; drifting motes and bubbles come on top. Above the surface it costs nothing.
    /// </summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class UnderwaterView : MonoBehaviour
    {
        private const CameraEvent Stage = CameraEvent.BeforeForwardAlpha;
        private const int BeamsPass = 0, SoftenPass = 1, TakePass = 2, GivePass = 3, LidPass = 4;
        private static readonly int Water = Shader.PropertyToID("_ZxWater");
        private static readonly int Open = Shader.PropertyToID("_ZxOpenSea");
        private static readonly int At = Shader.PropertyToID("_ZxLensAt");
        private static readonly int Across = Shader.PropertyToID("_ZxLensX");
        private static readonly int Upward = Shader.PropertyToID("_ZxLensY");
        private static readonly int Ahead = Shader.PropertyToID("_ZxLensZ");
        private static readonly int Raw = Shader.PropertyToID("_ZxBeamsRaw");
        private static readonly int Beams = Shader.PropertyToID("_ZxBeams");
        private static readonly int Sun = Shader.PropertyToID("_ZxSunDir");
        private static readonly int Key = Shader.PropertyToID("_ZxKeyLight");

        /// <summary>The main camera is below the surface.</summary>
        public static bool Submerged { get; private set; }
        /// <summary>Metres of water over the main camera.</summary>
        public static float Depth { get; private set; }

        /// <summary>Glowing things on the bed (LakeBed fills it).</summary>
        internal static readonly List<DeepLamp> Lamps = new List<DeepLamp>();
        private const int MostLamps = 10;
        private const float LampFrom = 46f, LampTo = 62f;
        private static readonly int LampAt = Shader.PropertyToID("_ZxLampAt");
        private static readonly int LampTint = Shader.PropertyToID("_ZxLampTint");
        private static readonly int LampCount = Shader.PropertyToID("_ZxLampCount");
        private readonly Vector4[] _lampAt = new Vector4[MostLamps];
        private readonly Vector4[] _lampTint = new Vector4[MostLamps];
        private readonly List<(float far, int index)> _near = new List<(float, int)>();

        private Camera _camera;
        private Material _material;
        // The beams are made as soon as the depth is known; the water itself draws on the target already bound.
        private CommandBuffer _light, _commands;
        private RenderTexture _raw, _beams;
        private Mesh _quad;
        private WaterMotes _motes;

        private void OnEnable()
        {
            Submerged = false;
            var shader = Shader.Find("Zeldexile/Underwater");
            if (shader == null || !shader.isSupported) return;
            _camera = GetComponent<Camera>();
            _camera.depthTextureMode |= DepthTextureMode.Depth;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _commands = new CommandBuffer { name = "Debaixo d'água" };
            _camera.AddCommandBuffer(Stage, _commands);
            _light = new CommandBuffer { name = "Feixes na água" };
            _camera.AddCommandBuffer(CameraEvent.AfterDepthTexture, _light);
            _quad = new Mesh { name = "Tampa da água", hideFlags = HideFlags.HideAndDontSave };
            _quad.SetVertices(new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) });
            _quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        }

        private void OnDisable()
        {
            Submerged = false;
            Shader.SetGlobalVector(Water, Vector4.zero);
            if (_commands == null) return;
            if (_camera != null)
            {
                _camera.RemoveCommandBuffer(Stage, _commands);
                _camera.RemoveCommandBuffer(CameraEvent.AfterDepthTexture, _light);
            }
            _commands.Release();
            _light.Release();
            _commands = _light = null;
            Free();
            Destroy(_material);
            Destroy(_quad);
        }

        private void Free()
        {
            if (_raw != null) { _raw.Release(); Destroy(_raw); }
            if (_beams != null) { _beams.Release(); Destroy(_beams); }
            _raw = _beams = null;
        }

        private void Fit(int w, int h)
        {
            if (_raw != null && _raw.width == w && _raw.height == h) return;
            Free();
            _raw = new RenderTexture(w, h, 0, RenderTextureFormat.R8) { name = "Feixes crus", hideFlags = HideFlags.HideAndDontSave };
            _beams = new RenderTexture(w, h, 0, RenderTextureFormat.R8) { name = "Feixes na água", hideFlags = HideFlags.HideAndDontSave };
            _material.SetTexture(Raw, _raw);
            _material.SetTexture(Beams, _beams);
        }

        // The closest lamps, each faded in over a stretch so that none switches on in view.
        private void Kindle(Vector3 eye, float day)
        {
            _near.Clear();
            for (var i = 0; i < Lamps.Count; i++)
            {
                var far = Vector3.Distance(Lamps[i].At, eye);
                if (far < LampTo) _near.Add((far, i));
            }
            _near.Sort((a, b) => a.far.CompareTo(b.far));
            // With more in reach than there is room for, the last one gives way before the next takes its place.
            var limit = _near.Count > MostLamps ? Mathf.Min(LampTo, _near[MostLamps].far) : LampTo;
            var count = Mathf.Min(_near.Count, MostLamps);
            for (var i = 0; i < count; i++)
            {
                var lamp = Lamps[_near[i].index];
                var share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(limit, Mathf.Min(LampFrom, limit - 8f), _near[i].far));
                var pulse = 0.90f + 0.10f * Mathf.Sin(Time.time * 0.8f + _near[i].index * 1.7f);
                _lampAt[i] = new Vector4(lamp.At.x, lamp.At.y, lamp.At.z, 1f / (lamp.Reach * lamp.Reach));
                _lampTint[i] = (Vector4)lamp.Tint * (share * pulse);
                _lampTint[i].w = lamp.Reach;
            }
            _material.SetVectorArray(LampAt, _lampAt);
            _material.SetVectorArray(LampTint, _lampTint);
            _material.SetInteger(LampCount, count);
        }

        // Culling comes first: whoever asks whether the lens is wet (rain, motes, shafts) gets this frame's answer.
        private void OnPreCull()
        {
            if (_commands == null) return;
            _commands.Clear();
            _light.Clear();
            var eye = transform.position;
            var water = _camera.orthographic ? null : WaterVolume.At(eye);
            Submerged = water != null;
            Depth = Submerged ? water.SurfaceY - eye.y : 0f;
            if (Submerged && _motes == null) _motes = WaterMotes.Create(transform);
            if (_motes != null) _motes.Show(Submerged);
            if (!Submerged)
            {
                Shader.SetGlobalVector(Water, Vector4.zero);
                return;
            }

            Shader.SetGlobalFloat(Open, water.Sea != null ? 1f : 0f);
            Vector4 sun = Shader.GetGlobalVector(Sun);
            var key = Shader.GetGlobalVector(Key);
            // Sunlight that gets in: little at grazing angles, less under clouds, none at night.
            var day = key.w > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.06f, 0.20f, sun.y)) * (1f - 0.30f * key.z) : 1f;
            // Only the well lights the pool of the cave.
            if (Region.Indoors.Around(eye) != null) day *= 0.35f;
            Shader.SetGlobalVector(Water, new Vector4(water.SurfaceY, Mathf.Max(0.01f, Depth), day, 0.40f));

            var tall = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _material.SetVector(At, eye);
            _material.SetVector(Across, transform.right * (tall * _camera.aspect));
            _material.SetVector(Upward, transform.up * tall);
            _material.SetVector(Ahead, transform.forward);

            Kindle(eye, day);

            Fit(Mathf.Max(1, _camera.pixelWidth / 4), Mathf.Max(1, _camera.pixelHeight / 4));
            _light.Blit(Texture2D.blackTexture, _raw, _material, BeamsPass);
            _light.Blit(Texture2D.blackTexture, _beams, _material, SoftenPass);
            _commands.DrawMesh(_quad, Matrix4x4.TRS(new Vector3(eye.x, water.SurfaceY + 0.05f, eye.z), Quaternion.identity, Vector3.one * 1500f), _material, 0, LidPass);
            _commands.DrawProcedural(Matrix4x4.identity, _material, TakePass, MeshTopology.Triangles, 3);
            _commands.DrawProcedural(Matrix4x4.identity, _material, GivePass, MeshTopology.Triangles, 3);
        }
    }

    /// <summary>Specks hanging in the water around the lens: they give speed and depth to an empty blue.</summary>
    internal sealed class WaterMotes : MonoBehaviour
    {
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private Material _material;

        internal static WaterMotes Create(Transform lens)
        {
            var go = new GameObject("Partículas na água");
            go.transform.SetParent(lens, false);
            return go.AddComponent<WaterMotes>();
        }

        private void Awake()
        {
            const int count = 900;
            var rng = new System.Random(4127);
            var at = new Vector3[count * 4];
            var corner = new Vector2[count * 4];
            var seed = new Vector4[count * 4];
            var order = new int[count * 6];
            for (var i = 0; i < count; i++)
            {
                var p = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                var s = new Vector4((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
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

            _mesh = new Mesh { name = "Partículas na água", hideFlags = HideFlags.HideAndDontSave };
            _mesh.SetVertices(at);
            _mesh.SetUVs(0, corner);
            _mesh.SetUVs(1, seed);
            _mesh.SetTriangles(order, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _material = new Material(Shader.Find("Zeldexile/WaterMotes")) { hideFlags = HideFlags.HideAndDontSave };
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        internal void Show(bool wet)
        {
            if (_renderer.enabled != wet) _renderer.enabled = wet;
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }
    }
}
