using UnityEngine;
using Zeldexile.Gameplay;

namespace Zeldexile.World.Region
{
    /// <summary>A single low-resolution planar view for the open lake. The mirror
    /// camera has no gameplay scripts, audio listener or post-processing stack.</summary>
    public sealed class LakeReflection : MonoBehaviour
    {
        private const int WaterLayer = 4;
        private static readonly int Mirror = Shader.PropertyToID("_ZxLakeMirror");
        private static readonly int Weight = Shader.PropertyToID("_ZxLakeMirrorWeight");
        private static readonly int ViewProjection = Shader.PropertyToID("_ZxLakeMirrorVP");
        private static bool _rendering;

        private readonly Plane[] _planes = new Plane[6];
        private Renderer _surface;
        private MaterialPropertyBlock _block;
        private Camera _camera;
        private RenderTexture _target;
        private Matrix4x4 _vp;
        private Camera _lastSource;
        private float _lastTime;
        private bool _bound;
        private int _originalLayer;

        public static void Attach(GameObject lakeSurface, RegionWorld world)
        {
            if (lakeSurface == null || lakeSurface.TryGetComponent<LakeReflection>(out _)) return;
            lakeSurface.AddComponent<LakeReflection>()._world = world;
        }

        private RegionWorld _world;

        private void OnEnable()
        {
            _surface = GetComponent<Renderer>();
            if (_surface == null) return;
            _originalLayer = gameObject.layer;
            gameObject.layer = WaterLayer;
            _block = new MaterialPropertyBlock();
            Bind(Texture2D.blackTexture, 0f, Matrix4x4.identity);
            Camera.onPreCull += BeforeCull;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= BeforeCull;
            if (_surface != null)
            {
                gameObject.layer = _originalLayer;
                Bind(Texture2D.blackTexture, 0f, Matrix4x4.identity);
            }
            Release();
        }

        private void Release()
        {
            if (_camera != null)
            {
                _camera.targetTexture = null;
                Destroy(_camera.gameObject);
                _camera = null;
            }
            if (_target != null)
            {
                _target.Release();
                Destroy(_target);
                _target = null;
            }
            _lastSource = null;
        }

        private void Bind(Texture texture, float weight, Matrix4x4 vp)
        {
            _surface.GetPropertyBlock(_block);
            _block.SetFloat(Weight, weight);
            _block.SetTexture(Mirror, texture);
            _block.SetMatrix(ViewProjection, vp);
            _surface.SetPropertyBlock(_block);
            _bound = weight > 0f;
        }

        private float Visibility(Camera source, RegionWorld world)
        {
            var eye = source.transform.position;
            var altitude = eye.y - transform.position.y;
            if (altitude <= 0.055f || altitude >= 68f) return 0f;
            var bounds = _surface.bounds;
            if (bounds.SqrDistance(eye) > 85f * 85f) return 0f;
            GeometryUtility.CalculateFrustumPlanes(source, _planes);
            if (!GeometryUtility.TestPlanesAABB(_planes, bounds)) return 0f;

            // The open bay and the peninsula both fall inside the mesh bounds.
            // Use the baked shoreline distance to exclude dry land in the bay.
            var distance = Mathf.Sqrt(bounds.SqrDistance(eye));
            if (world != null && world.Field != null)
            {
                var p = eye - world.Origin;
                if (world.Field.Contains(p.x, p.z))
                    distance = Mathf.Max(distance, world.Field.Nearest(p.x, p.z).LakeDistance);
            }
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.055f, 0.48f, altitude))
                 * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(25f, 68f, altitude))
                 * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(22f, 78f, distance));
        }

        private void BeforeCull(Camera source)
        {
            // The build's manual vista camera is a disabled clone of MainCamera.
            if (_rendering || source == null || source == _camera || source.cameraType != CameraType.Game ||
                !source.CompareTag("MainCamera") || _surface == null || !_surface.enabled) return;
            var weight = Visibility(source, _world);
            var now = Time.unscaledTime;
            if (weight <= 0f)
            {
                if (_bound) Bind(Texture2D.blackTexture, 0f, Matrix4x4.identity);
                if (_target != null && now - _lastTime > 3f) Release();
                return;
            }

            var scale = Mathf.Min(1f / 3f, Mathf.Max(768f, source.pixelHeight * 0.593f) / Mathf.Max(1, source.pixelWidth));
            var w = Mathf.Max(1, Mathf.RoundToInt(source.pixelWidth * scale));
            var h = Mathf.Max(1, Mathf.RoundToInt(source.pixelHeight * scale));
            if (_target != null && (_target.width != w || _target.height != h || !_target.IsCreated()))
                Release();
            if (_target == null)
            {
                _target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Reflexo do lago",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    antiAliasing = 1,
                    useMipMap = false
                };
                if (!_target.Create())
                {
                    Bind(Texture2D.blackTexture, 0f, Matrix4x4.identity);
                    Release();
                    return;
                }
                var go = new GameObject("Câmera do espelho") { hideFlags = HideFlags.HideAndDontSave };
                _camera = go.AddComponent<Camera>();
                _camera.enabled = false;
            }
            // World-space reprojection keeps the last reflection anchored between
            // refreshes. Explicit Render() calls may request multiple views in one frame.
            var capture = !source.enabled && source.targetTexture != null;
            if (capture || !_bound || source != _lastSource || now - _lastTime >= 1f / 34f)
            {
                RenderMirror(source, capture ? _world : null);
                _lastTime = now;
                _lastSource = source;
            }
            Bind(_target, weight, _vp);
        }

        private void RenderMirror(Camera source, RegionWorld captureWorld)
        {
            var y = transform.position.y;
            var reflection = Matrix4x4.identity;
            reflection.m11 = -1f;
            reflection.m13 = 2f * y;
            var view = source.worldToCameraMatrix * reflection;
            var eye = source.transform;
            _camera.CopyFrom(source);
            _camera.enabled = false;
            _camera.cameraType = CameraType.Reflection;
            _camera.targetTexture = _target;
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.allowDynamicResolution = false;
            _camera.useOcclusionCulling = false;
            _camera.depthTextureMode = DepthTextureMode.None;
            _camera.cullingMask = source.cullingMask & ~(1 << WaterLayer);
            _camera.transform.SetPositionAndRotation(reflection.MultiplyPoint3x4(eye.position),
                Quaternion.LookRotation(reflection.MultiplyVector(eye.forward), -reflection.MultiplyVector(eye.up)));
            _camera.worldToCameraMatrix = view;

            var point = view.MultiplyPoint3x4(new Vector3(0f, y + 0.022f, 0f));
            var normal = view.MultiplyVector(Vector3.up).normalized;
            var clip = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal));
            // Overscan keeps the distorted UVs inside the mirror at the edges
            // of the screen, including the frames reprojected while turning.
            var wider = source.projectionMatrix;
            wider.m00 *= 0.83f;
            wider.m11 *= 0.83f;
            _camera.projectionMatrix = wider;
            _camera.projectionMatrix = _camera.CalculateObliqueMatrix(clip);
            _camera.ResetCullingMatrix();
            var gpu = GL.GetGPUProjectionMatrix(_camera.projectionMatrix, true);
            // Convert the target's GPU NDC directly to the shader's UV convention:
            // uv = 0.5 + 0.5 * (VP * world).xy / (VP * world).w on all backends.
            if (SystemInfo.graphicsUVStartsAtTop) gpu.SetRow(1, -gpu.GetRow(1));
            _vp = gpu * view;

            var inverted = GL.invertCulling;
            var active = RenderTexture.active;
            var shadows = QualitySettings.shadowDistance;
            _rendering = true;
            try
            {
                QualitySettings.shadowDistance = 0f;
                GL.invertCulling = !inverted;
                // Normal gameplay already submits instances to all cameras. Vista
                // captures are elsewhere in the valley and submit them exclusively.
                if (captureWorld != null && captureWorld.Nature != null)
                    captureWorld.Nature.Draw(_camera, true);
                // This target is not multisampled: leaves are cut, not blended by coverage.
                var coverage = Shader.GetGlobalFloat("_ZxCoverage");
                Shader.SetGlobalFloat("_ZxCoverage", 0f);
                _camera.Render();
                Shader.SetGlobalFloat("_ZxCoverage", coverage);
            }
            finally
            {
                GL.invertCulling = inverted;
                QualitySettings.shadowDistance = shadows;
                RenderTexture.active = active;
                _rendering = false;
            }
        }
    }
}
