using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Characters;
using Zeldexile.World.Region;

namespace Zeldexile.Player
{
    /// <summary>
    /// A body that turns to water and back. First the water climbs over the skin from the feet to the head, as a shell drawn over the hero;
    /// then every part is water and the figure sinks into the ground; past that nothing of it is drawn. Coming back is the same, reversed.
    /// </summary>
    internal sealed class WaterBody
    {
        /// <summary>Where the shell is whole and the figure starts to sink.</summary>
        private const float Whole = 0.4f;
        private const float Away = 0.30f, Back = 0.80f;
        private static readonly int Sink = Shader.PropertyToID("_ZxBodySink"), Floor = Shader.PropertyToID("_ZxBodyFloor"),
            Cover = Shader.PropertyToID("_ZxBodyCover"), Middle = Shader.PropertyToID("_ZxBodyMiddle");

        private readonly CharacterRig _rig;
        private readonly List<Renderer> _parts = new();
        private readonly Dictionary<Renderer, Material[]> _own = new();
        private readonly HashSet<Renderer> _hidden = new();
        private Material _water;
        private CommandBuffer _shell;
        private Camera _camera;

        public WaterBody(CharacterRig rig) => _rig = rig;

        /// <summary>0 herself, 1 all wave.</summary>
        public float Form { get; private set; }

        public void Tick(bool water, float dt, float floor, Vector3 feet)
        {
            if (Form <= 0f && !water) return;
            Form = Mathf.MoveTowards(Form, water ? 1f : 0f, dt / (water ? Away : Back));
            if (_rig == null) return;
            if (_water == null)
            {
                _water = new Material(Shader.Find("Zeldexile/WaterBody")) { name = "Corpo de água" };
                _water.SetTexture("_WaterTex", Waterfalls.Texture);
                _shell = new CommandBuffer { name = "Corpo de água" };
            }

            var sinking = Mathf.Clamp01((Form - Whole) / (1f - Whole));
            _water.SetFloat(Sink, 1.95f * sinking * sinking);
            _water.SetFloat(Floor, floor);
            _water.SetFloat(Cover, Form >= Whole ? 2f : Mathf.Lerp(-0.2f, 1.2f, Form / Whole));
            _water.SetVector(Middle, feet);

            _parts.Clear();
            _rig.GetComponentsInChildren(false, _parts);
            _shell.Clear();
            bool gone = Form >= 1f, whole = Form >= Whole && !gone;
            foreach (var part in _parts)
            {
                if (part is ParticleSystemRenderer or TrailRenderer or LineRenderer || !part.enabled) continue;
                Hide(part, gone);
                if (whole) Soak(part);
                else if (!gone && Form > 0f)
                {
                    Dry(part);
                    if (part.forceRenderingOff) continue;
                    var count = part.sharedMaterials.Length;
                    for (var i = 0; i < count; i++) _shell.DrawRenderer(part, _water, i, 0);
                }
            }

            if (Form <= 0f) Restore();
            Watch(Form > 0f && Form < Whole);
        }

        private void Hide(Renderer part, bool gone)
        {
            if (gone && !part.forceRenderingOff)
            {
                part.forceRenderingOff = true;
                _hidden.Add(part);
            }
            else if (!gone && _hidden.Remove(part)) part.forceRenderingOff = false;
        }

        private void Soak(Renderer part)
        {
            var now = part.sharedMaterials;
            if (now.Length == 0 || now[0] == _water) return;
            _own[part] = now;
            var all = new Material[now.Length];
            for (var i = 0; i < all.Length; i++) all[i] = _water;
            part.sharedMaterials = all;
        }

        private void Dry(Renderer part)
        {
            if (!_own.Remove(part, out var own)) return;
            // Whoever changed the clothes meanwhile has the last word.
            if (part.sharedMaterials.Length > 0 && part.sharedMaterials[0] == _water) part.sharedMaterials = own;
        }

        private void Restore()
        {
            foreach (var part in _hidden) if (part != null) part.forceRenderingOff = false;
            _hidden.Clear();
            foreach (var pair in new List<Renderer>(_own.Keys)) if (pair != null) Dry(pair);
            _own.Clear();
        }

        private void Watch(bool on)
        {
            var camera = on ? Camera.main : null;
            if (camera == _camera) return;
            if (_camera != null) _camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque, _shell);
            _camera = camera;
            if (_camera != null) _camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque, _shell);
        }

        public void Dispose()
        {
            Restore();
            Watch(false);
            _shell?.Release();
            if (_water != null) Object.Destroy(_water);
        }
    }
}
