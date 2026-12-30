using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// The far country goes slightly out of focus, as through a lens set on the hero. Only distance softens: nothing near
    /// the camera is ever touched, and the open sky (stars, moon, clouds) stays as painted.
    /// </summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class FarBlur : MonoBehaviour
    {
        /// <summary>Metres from the camera where the softening starts and where it is whole.</summary>
        private const float From = 90f, To = 450f;
        /// <summary>Radius at its strongest, in pixels of a picture of 1080 lines.</summary>
        private const float Radius = 2.4f;

        // Only here is the multisampled picture resolved: read any earlier, it is still the one of the frame before.
        private const CameraEvent Stage = CameraEvent.BeforeImageEffects;
        private static readonly int Picture = Shader.PropertyToID("_ZxFarPicture");
        private static readonly int Range = Shader.PropertyToID("_ZxFarRange");
        private static readonly int Lens = Shader.PropertyToID("_ZxFarLens");
        private Material _material;
        private Camera _camera;
        private CommandBuffer _commands, _blank;

        private void OnEnable()
        {
            var shader = Shader.Find("Zeldexile/FarBlur");
            if (shader == null || !shader.isSupported) return;
            _camera = GetComponent<Camera>();
            _camera.depthTextureMode |= DepthTextureMode.Depth;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _commands = new CommandBuffer { name = "Desfoque da distância" };
            // Foliage never writes its alpha. Without this it keeps whatever the frame before left there, and far trees pass for near grass.
            _blank = new CommandBuffer { name = "Alfa limpo" };
            _camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, _blank);
            // Bloom, grading and antialiasing wait at this same stage and must come after: they take their place in line again.
            var post = GetComponent("PostProcessLayer") as Behaviour;
            var graded = post != null && post.enabled;
            if (graded) post.enabled = false;
            _camera.AddCommandBuffer(Stage, _commands);
            if (graded) post.enabled = true;
        }

        private void OnDisable()
        {
            if (_commands == null) return;
            if (_camera != null)
            {
                _camera.RemoveCommandBuffer(Stage, _commands);
                _camera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, _blank);
            }
            _commands.Release();
            _blank.Release();
            _commands = _blank = null;
            if (_material != null) Destroy(_material);
        }

        private void OnPreRender()
        {
            if (_commands == null) return;
            _commands.Clear();
            _blank.Clear();
            // The water has its own way of losing what is far.
            if (_camera.orthographic || Underwater.UnderwaterView.Submerged || QualitySettings.GetQualityLevel() < 2) return;
            _blank.ClearRenderTarget(false, true, Color.clear);
            var tall = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _material.SetVector(Lens, new Vector4(tall * _camera.aspect, tall, 0f, 0f));
            _material.SetVector(Range, new Vector4(From, 1f / (To - From), Radius * _camera.pixelHeight / 1080f, 0f));
            _commands.GetTemporaryRT(Picture, _camera.pixelWidth, _camera.pixelHeight, 0, FilterMode.Bilinear,
                _camera.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default);
            _commands.Blit(BuiltinRenderTextureType.CameraTarget, Picture, _material, 0);
            _commands.Blit(Picture, BuiltinRenderTextureType.CameraTarget, _material, 1);
            _commands.ReleaseTemporaryRT(Picture);
        }
    }
}
