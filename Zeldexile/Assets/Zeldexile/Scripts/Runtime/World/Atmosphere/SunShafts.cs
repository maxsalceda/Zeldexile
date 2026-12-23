using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>Forward scattering from the visible sky between branches, before colour grading.</summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class SunShafts : MonoBehaviour
    {
        private const CameraEvent Stage = CameraEvent.AfterForwardAlpha;
        private static readonly int Sun = Shader.PropertyToID("_ZxSunDir");
        private static readonly int Key = Shader.PropertyToID("_ZxKeyLight");
        private static readonly int SkyTime = Shader.PropertyToID("_ZxSkyTime");
        private static readonly int Source = Shader.PropertyToID("_ZxShaftSource");
        private static readonly int Tint = Shader.PropertyToID("_ZxShaftTint");
        private static readonly int Mask = Shader.PropertyToID("_ZxSkyHoles");
        private static readonly int Rays = Shader.PropertyToID("_ZxScatteredLight");
        private Material _material;
        private Camera _camera;
        private CommandBuffer _commands;

        private void OnEnable()
        {
            var shader = Shader.Find("Zeldexile/SunShafts");
            if (shader == null || !shader.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)) return;
            _camera = GetComponent<Camera>();
            _camera.depthTextureMode |= DepthTextureMode.Depth;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _commands = new CommandBuffer { name = "Luz entre as folhas" };
            _camera.AddCommandBuffer(Stage, _commands);
        }

        private void OnDisable()
        {
            if (_commands == null) return;
            if (_camera != null) _camera.RemoveCommandBuffer(Stage, _commands);
            _commands.Release();
            _commands = null;
            if (_material != null) Destroy(_material);
        }

        private void OnPreRender()
        {
            if (_commands == null) return;
            _commands.Clear();
            if (_camera.orthographic || Underwater.UnderwaterView.Submerged || QualitySettings.GetQualityLevel() < 2) return;
            Vector3 sun = Shader.GetGlobalVector(Sun);
            var key = Shader.GetGlobalVector(Key);
            if (sun.y < 0.03f || key.w <= 0f || key.z > 0.69f || Vector3.Dot(transform.forward, sun) < 0.39f) return;
            var point = _camera.WorldToViewportPoint(transform.position + sun * 100f);
            float edge = Mathf.Max(Mathf.Abs(point.x - 0.5f), Mathf.Abs(point.y - 0.5f));
            if (edge > 0.56f) return;
            float strength = Mathf.SmoothStep(0f, 1f, (0.56f - edge) / 0.16f)
                * Mathf.SmoothStep(0f, 1f, (sun.y - 0.03f) / 0.13f)
                * Mathf.SmoothStep(1f, 0f, key.z / 0.69f);
            if (strength < 0.005f) return;

            var dusk = Shader.GetGlobalVector(SkyTime).w;
            var tint = Color.Lerp(new Color(1f, 0.945f, 0.762f), new Color(1f, 0.613f, 0.286f), dusk);
            var size = Mathf.Clamp(Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.58f, 0.63f, 1.65f);
            _material.SetVector(Source, new Vector4(point.x, point.y, _camera.aspect * size, size));
            _material.SetColor(Tint, tint * (strength * (0.168f + 0.037f * dusk)));
            int w = Mathf.Max(1, _camera.pixelWidth / 4);
            int h = Mathf.Max(1, _camera.pixelHeight / 4);
            _commands.GetTemporaryRT(Mask, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
            _commands.GetTemporaryRT(Rays, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
            _commands.Blit(BuiltinRenderTextureType.CameraTarget, Mask, _material, 0);
            _commands.Blit(Mask, Rays, _material, 1);
            _commands.Blit(Rays, BuiltinRenderTextureType.CameraTarget, _material, 2);
            _commands.ReleaseTemporaryRT(Mask);
            _commands.ReleaseTemporaryRT(Rays);
        }
    }
}
