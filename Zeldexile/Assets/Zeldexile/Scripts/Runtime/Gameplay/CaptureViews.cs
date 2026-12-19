using System;
using UnityEngine;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxtri": three matched views of the hero in one image per frame, rendered after the pose is final.
    /// A motion is only judged well from several sides at once: a knee that reads straight in profile can be
    /// splayed from behind. The views turn with the hero, so the same limb stays in the same panel.
    /// </summary>
    internal sealed class TriView : IDisposable
    {
        public readonly struct View
        {
            public readonly float Yaw, Pitch, Distance;
            public View(float yaw, float pitch, float distance) { Yaw = yaw; Pitch = pitch; Distance = distance; }
        }

        /// <summary>Behind, right profile and a low three-quarter from behind: a body against a wall.</summary>
        public static readonly View[] Wall = { new(0f, 4f, 3.7f), new(-90f, 2f, 3.7f), new(38f, -9f, 3.9f) };
        /// <summary>Right profile, front three-quarter and behind: a body on the ground.</summary>
        public static readonly View[] Ground = { new(-90f, 3f, 3.5f), new(148f, 4f, 3.5f), new(0f, 8f, 3.6f) };

        private const int Width = 600, Height = 900;
        private readonly Camera _camera;
        private readonly RenderTexture _target;
        private readonly Texture2D _sheet;
        private readonly RegionWorld _world;

        public static bool Wanted => Array.IndexOf(Environment.GetCommandLineArgs(), "-zxtri") >= 0;

        /// <summary>Null unless "-zxtri" was passed and the scene has a camera.</summary>
        public static TriView Open() => Wanted && Camera.main != null ? new TriView(Camera.main) : null;

        private TriView(Camera main)
        {
            _world = RegionWorld.Current;
            // A copy keeps the post-processing of the game camera without moving the player's view.
            _camera = UnityEngine.Object.Instantiate(main.gameObject).GetComponent<Camera>();
            _camera.name = "Câmera de três vistas";
            foreach (var behaviour in _camera.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name != "PostProcessLayer") UnityEngine.Object.Destroy(behaviour);
            foreach (var listener in _camera.GetComponents<AudioListener>()) UnityEngine.Object.Destroy(listener);
            _camera.enabled = false;
            _camera.nearClipPlane = 0.05f;
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _target = new RenderTexture(Width, Height, 24);
            _sheet = new Texture2D(Width * 3, Height, TextureFormat.RGB24, false);
        }

        /// <summary>Call after <see cref="WaitForEndOfFrame"/>, when procedural IK and the skin driver have run.</summary>
        public void Capture(string file, Vector3 focus, float heading, View[] views, float fieldOfView = 40f)
        {
            var active = RenderTexture.active;
            _camera.fieldOfView = fieldOfView;
            _camera.targetTexture = _target;
            for (var i = 0; i < 3; i++)
            {
                var view = views[i];
                var rotation = Quaternion.Euler(view.Pitch, heading + view.Yaw, 0f);
                _camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * view.Distance, rotation);
                if (_world != null) _world.RenderFor(_camera);
                else _camera.Render();
                RenderTexture.active = _target;
                _sheet.ReadPixels(new Rect(0, 0, Width, Height), i * Width, 0);
            }
            RenderTexture.active = active;
            _camera.targetTexture = null;
            System.IO.File.WriteAllBytes(file, _sheet.EncodeToJPG(90));
        }

        public void Dispose()
        {
            if (_camera != null) UnityEngine.Object.Destroy(_camera.gameObject);
            if (_sheet != null) UnityEngine.Object.Destroy(_sheet);
            if (_target != null) _target.Release();
        }
    }
}
