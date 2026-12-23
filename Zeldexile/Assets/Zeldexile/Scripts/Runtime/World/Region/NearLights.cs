using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// A piece of ground only takes a few lamps, and the engine picks them among those the camera sees: turning the head
    /// could take the light of a fire off the earth beside it. The lamps nearest the eye are always drawn; the rest share
    /// what is left of the budget, too far away for a change to be noticed.
    /// </summary>
    internal sealed class NearLights : MonoBehaviour
    {
        private const int Always = 6;
        private const float Pause = 0.12f;
        private readonly List<Light> _lights = new List<Light>();
        private readonly Light[] _chosen = new Light[Always];
        private readonly float[] _gap = new float[Always];
        private float _next;

        internal void Watch(IEnumerable<Light> lights)
        {
            foreach (var light in lights)
                if (light != null && light.type == LightType.Point && light.renderMode == LightRenderMode.Auto) _lights.Add(light);
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Pause;
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            Array.Clear(_chosen, 0, Always);
            for (var i = 0; i < Always; i++) _gap[i] = float.MaxValue;
            for (var i = _lights.Count - 1; i >= 0; i--)
            {
                var light = _lights[i];
                if (light == null)
                {
                    _lights.RemoveAt(i);
                    continue;
                }

                if (!light.isActiveAndEnabled) continue;
                var gap = Vector3.Distance(eye, light.transform.position) - light.range;
                // Whoever has a place keeps it until somebody is clearly nearer.
                if (light.renderMode == LightRenderMode.ForcePixel) gap -= 2.5f;
                for (var k = 0; k < Always; k++)
                {
                    if (gap >= _gap[k]) continue;
                    for (var m = Always - 1; m > k; m--)
                    {
                        _gap[m] = _gap[m - 1];
                        _chosen[m] = _chosen[m - 1];
                    }

                    _gap[k] = gap;
                    _chosen[k] = light;
                    break;
                }
            }

            foreach (var light in _lights)
            {
                var mode = Array.IndexOf(_chosen, light) >= 0 ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
                if (light.renderMode != mode) light.renderMode = mode;
            }
        }
    }
}
