using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// Measures, before anything is lit, how closed in every point of the screen is, from the depth the camera already
    /// draws. Walls, furniture and rock read it in their own shaders. Also hands them the library of matters.
    /// </summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class NookShade : MonoBehaviour
    {
        /// <summary>How far a corner reaches, in metres.</summary>
        private const float Reach = 0.62f;
        private static readonly int Nook = Shader.PropertyToID("_ZxNook"), Raw = Shader.PropertyToID("_ZxNookRaw"), Soft = Shader.PropertyToID("_ZxNookSoft");
        private static readonly int Lens = Shader.PropertyToID("_ZxNookLens"), Step = Shader.PropertyToID("_ZxNookStep"), Size = Shader.PropertyToID("_ZxNookSize");
        private static readonly int[] Targets = { Raw, Soft, Nook };
        private Material _material;
        private Camera _camera;
        private CommandBuffer _measure, _rest;

        // Held here: a texture only the shaders know about is thrown away when the scene changes.
        private static Texture2DArray _paint, _relief;

        /// <summary>For captures that compare with and without it.</summary>
        internal static bool Asleep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Lay()
        {
            _paint = Resources.Load<Texture2DArray>("World/Materia/cor");
            _relief = Resources.Load<Texture2DArray>("World/Materia/relevo");
            if (_paint == null || _relief == null) Debug.LogError("Faltam as texturas de World/Materia (Tools/Materiais/materia.py).");
            Shader.SetGlobalTexture("_ZxMatter", _paint);
            Shader.SetGlobalTexture("_ZxRelief", _relief);
            Shader.SetGlobalVector(Size, Vector4.zero);
        }

        private void OnEnable()
        {
            var shader = Shader.Find("Zeldexile/Nook");
            if (shader == null || !shader.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)) return;
            _camera = GetComponent<Camera>();
            _camera.depthTextureMode |= DepthTextureMode.Depth;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _measure = new CommandBuffer { name = "Sombra dos cantos" };
            _rest = new CommandBuffer { name = "Fim da sombra dos cantos" };
            _rest.SetGlobalVector(Size, Vector4.zero);
            _rest.ReleaseTemporaryRT(Nook);
            _camera.AddCommandBuffer(CameraEvent.AfterDepthTexture, _measure);
            _camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, _rest);
        }

        private void OnDisable()
        {
            if (_measure == null) return;
            if (_camera != null)
            {
                _camera.RemoveCommandBuffer(CameraEvent.AfterDepthTexture, _measure);
                _camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, _rest);
            }
            _measure.Release();
            _rest.Release();
            _measure = _rest = null;
            if (_material != null) Destroy(_material);
            Shader.SetGlobalVector(Size, Vector4.zero);
        }

        private void OnPreRender()
        {
            if (_measure == null) return;
            _measure.Clear();
            if (Asleep || _camera.orthographic || QualitySettings.GetQualityLevel() < 1) return;
            int w = Mathf.Max(1, _camera.pixelWidth / 2), h = Mathf.Max(1, _camera.pixelHeight / 2);
            var tall = 2f * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _measure.SetGlobalVector(Lens, new Vector4(tall * _camera.aspect, tall, _camera.pixelHeight / tall, Reach));
            foreach (var target in Targets) _measure.GetTemporaryRT(target, w, h, 0, FilterMode.Point, RenderTextureFormat.RGHalf);
            _measure.Blit(BuiltinRenderTextureType.None, Raw, _material, 0);
            _measure.SetGlobalVector(Step, new Vector4(1f / w, 0f, 0f, 0f));
            _measure.Blit(Raw, Soft, _material, 1);
            _measure.SetGlobalVector(Step, new Vector4(0f, 1f / h, 0f, 0f));
            _measure.SetGlobalTexture(Raw, Soft);
            _measure.Blit(Soft, Nook, _material, 1);
            _measure.SetGlobalTexture(Nook, Nook);
            _measure.SetGlobalVector(Size, new Vector4(w, h, 0f, 1f));
            _measure.ReleaseTemporaryRT(Raw);
            _measure.ReleaseTemporaryRT(Soft);
        }
    }
}
