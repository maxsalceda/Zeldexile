using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Gameplay
{
    /// <summary>The lens of the film camera: focus on one plane, everything else in soft discs. Used only by <see cref="TeaserCapture"/>.</summary>
    [RequireComponent(typeof(Camera))]
    internal sealed class CineLens : MonoBehaviour
    {
        private const CameraEvent Stage = CameraEvent.BeforeImageEffects;
        private static readonly int Picture = Shader.PropertyToID("_ZxCinePicture"), Cine = Shader.PropertyToID("_ZxCine");
        /// <summary>Metres to the sharp plane, and how wide the far country opens, in pixels of a picture of 1080 lines.</summary>
        internal float Focus = 5f, Aperture;
        internal Material Glass { get; private set; }
        internal int LastFrame { get; private set; } = -1;
        private Camera _camera;
        private CommandBuffer _commands, _blank;
        private readonly List<(Renderer skin, Material[] originals)> _wardrobe = new();
        private readonly List<Material> _dyed = new();

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            Glass = new Material(Shader.Find("Zeldexile/CineLens"));
            _commands = new CommandBuffer { name = "Lente de cinema" };
            _blank = new CommandBuffer { name = "Alfa limpo" };
            _blank.ClearRenderTarget(false, true, Color.clear);
            _camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, _blank);
            _camera.depthTextureMode |= DepthTextureMode.Depth;
            // Bloom, grading and antialiasing take their place in line again, behind the lens.
            var post = GetComponent("PostProcessLayer") as Behaviour;
            var graded = post != null && post.enabled;
            if (graded) post.enabled = false;
            _camera.AddCommandBuffer(Stage, _commands);
            if (graded) post.enabled = true;
        }

        private void OnPreRender()
        {
            LastFrame = Time.frameCount;
            _commands.Clear();
            if (Aperture <= 0.05f) return;
            Glass.SetVector(Cine, new Vector4(Focus, Aperture * _camera.pixelHeight / 1080f, 0f, 0f));
            _commands.GetTemporaryRT(Picture, _camera.pixelWidth, _camera.pixelHeight, 0, FilterMode.Bilinear, RenderTextureFormat.DefaultHDR);
            _commands.Blit(BuiltinRenderTextureType.CameraTarget, Picture, Glass, 0);
            _commands.Blit(Picture, BuiltinRenderTextureType.CameraTarget, Glass, 1);
            _commands.ReleaseTemporaryRT(Picture);
        }

        /// <summary>Lays one exposure over the others.</summary>
        internal void Expose(Texture seen, RenderTexture film, float share)
        {
            Glass.SetVector(Cine, new Vector4(0f, 0f, share, 0f));
            Graphics.Blit(seen, film, Glass, 2);
        }

        /// <summary>Print the costume once, after the rig has fitted the pieces. Each actor gets private copies.</summary>
        internal bool Dye(Transform actor, string costume)
        {
            var count = _dyed.Count;
            var previous = RenderTexture.active;
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled) continue;
                var parts = skin.sharedMaterials;
                var changed = false;
                for (var i = 0; i < parts.Length; i++)
                {
                    if (parts[i] == null || parts[i].mainTexture is not Texture2D map) continue;
                    var leather = map.name.Contains("_vq_") || map.name.Contains("_ex_");
                    if (!leather && !map.name.Contains("_co_")) continue;
                    var print = new RenderTexture(map.width, map.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear,
                        wrapMode = map.wrapMode, anisoLevel = 4
                    };
                    Glass.SetVector(Cine, new Vector4(costume == "guara" ? 1f : 0f, leather ? 1f : 0f, 0f, 0f));
                    Graphics.Blit(map, print, Glass, 3);
                    parts[i] = new Material(parts[i]) { mainTexture = print };
                    _dyed.Add(parts[i]);
                    changed = true;
                }
                if (!changed) continue;
                _wardrobe.Add((skin, skin.sharedMaterials));
                skin.sharedMaterials = parts;
            }
            RenderTexture.active = previous;
            return _dyed.Count > count;
        }

        internal void ClearCostumes()
        {
            foreach (var (skin, originals) in _wardrobe)
                if (skin != null) skin.sharedMaterials = originals;
            _wardrobe.Clear();
            foreach (var part in _dyed)
            {
                Destroy(part.mainTexture);
                Destroy(part);
            }
            _dyed.Clear();
        }
    }
}
