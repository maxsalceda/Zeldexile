using System;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.World;
using Object = UnityEngine.Object;

namespace Zeldexile.UI
{
    /// <summary>
    /// Pictures for the equipment screen: the living hero under a steady studio light, whatever the hour outside, and
    /// one small picture per kind of item taken from the same models that lie in the world.
    /// </summary>
    internal sealed class GearStudio : IDisposable
    {
        private const int Stage = 31, IconSize = 192;
        private static readonly int[] Globals =
        {
            Shader.PropertyToID("_ZxAmbient"), Shader.PropertyToID("_ZxHemiSky"), Shader.PropertyToID("_ZxHemiGround"),
            Shader.PropertyToID("_ZxKeyLight"), Shader.PropertyToID("_ZxCloudParams"), Shader.PropertyToID("_ZxFogParams"),
            Shader.PropertyToID("_ZxSunDir"), Shader.PropertyToID("_ZxSunColor"), Shader.PropertyToID("_ZxSkyTime")
        };
        private static readonly int Wetness = Shader.PropertyToID("_ZxWetness");

        private readonly Camera _camera;
        private readonly Light _key;
        private readonly GameObject _root;
        private readonly RenderTexture _hero;
        private readonly Dictionary<string, RenderTexture> _icons = new();
        private readonly Queue<(string key, WeaponInstance weapon, ArmorPiece armor, bool tall)> _wanted = new();
        private readonly HashSet<string> _asked = new();
        private readonly List<Renderer> _cast = new();
        private readonly List<int> _layers = new();
        private readonly Vector4[] _before = new Vector4[Globals.Length];

        internal Texture Hero => _hero;

        internal GearStudio()
        {
            _root = new GameObject("Estúdio do equipamento") { hideFlags = HideFlags.HideAndDontSave };
            _camera = new GameObject("Câmera do equipamento").AddComponent<Camera>();
            _camera.transform.SetParent(_root.transform, false);
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.cullingMask = 1 << Stage;
            _camera.allowHDR = false;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 20f;
            _key = new GameObject("Luz do equipamento").AddComponent<Light>();
            _key.transform.SetParent(_root.transform, false);
            _key.type = LightType.Directional;
            _key.cullingMask = 1 << Stage;
            _key.shadows = LightShadows.Soft;
            _key.shadowStrength = 0.75f;
            _key.enabled = false;
            _hero = new RenderTexture(640, 1498, 24) { antiAliasing = 4, name = "Herói", hideFlags = HideFlags.HideAndDontSave };
        }

        public void Dispose()
        {
            Object.Destroy(_root);
            _hero.Release();
            Object.Destroy(_hero);
            foreach (var icon in _icons.Values)
            {
                icon.Release();
                Object.Destroy(icon);
            }
        }

        internal void ShootHero(Transform hero, float yaw)
        {
            _cast.Clear();
            hero.GetComponentsInChildren(_cast);
            var around = Quaternion.Euler(0f, hero.eulerAngles.y + yaw, 0f);
            var at = hero.position + Vector3.up * 0.82f;
            var eye = at + around * new Vector3(0f, 0.16f, 5.6f);
            _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            _camera.orthographic = false;
            _camera.fieldOfView = 20.6f;
            _camera.backgroundColor = new Color32(35, 62, 70, 255);
            Shoot(_hero, around * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(38f, 34f, 0f) * Vector3.forward);
        }

        /// <summary>
        /// The item's picture, or null for the frame or two it takes to make it. The tall one is for the weapon places:
        /// the blade stands upright in it instead of lying across a square.
        /// </summary>
        internal Texture Icon(WeaponInstance weapon, ArmorPiece armor, bool tall = false)
        {
            // Clothes are cut for whoever wears them: each hero has their own pictures.
            var key = weapon != null ? weapon.Definition.Id + (tall ? "|" : "") : Heroes.Current.Id + "/" + armor.Set.Id + (int)armor.Slot;
            if (_icons.TryGetValue(key, out var icon) && icon != null) return icon;
            if (_asked.Add(key)) _wanted.Enqueue((key, weapon, armor, tall));
            return null;
        }

        /// <summary>Takes a few of the pictures asked for. Outside OnGUI.</summary>
        internal void Develop(int most = 4)
        {
            for (; most > 0 && _wanted.Count > 0; most--)
            {
                var (key, weapon, armor, tall) = _wanted.Dequeue();
                var table = new GameObject("Mesa do equipamento").transform;
                table.position = new Vector3(0f, 3000f, 0f);
                try
                {
                    _icons[key] = Photograph(table, weapon, armor, tall);
                }
                finally { Object.DestroyImmediate(table.gameObject); }
            }
        }

        private RenderTexture Photograph(Transform table, WeaponInstance weapon, ArmorPiece armor, bool tall)
        {
            var up = Vector3.forward;
            if (weapon != null)
            {
                var item = DroppedGear.Build(table, weapon);
                // Long things lie across the square.
                if (weapon.Class != WeaponClass.Shield)
                    up = Quaternion.Euler(0f, tall ? -9f : -42f, 0f) * Vector3.ProjectOnPlane(item.forward, Vector3.up).normalized;
            }
            else if (KayaBody.LayOut(table, armor))
            {
                // A hat is known from a little above.
                if (armor.Slot == ArmorSlot.Head) table.rotation = Quaternion.Euler(-24f, 0f, 0f);
                if (armor.Slot == ArmorSlot.Feet) table.rotation = Quaternion.Euler(-16f, 0f, 0f);
            }
            else
                TravelGear.Piece(armor.Name, table, Vector3.zero, Quaternion.Euler(armor.Slot == ArmorSlot.Head ? -18f : armor.Slot == ArmorSlot.Feet ? -14f : 0f, 0f, 0f)).sharedMesh = ClothingArt.For(armor);

            _cast.Clear();
            table.GetComponentsInChildren(_cast);
            var look = Quaternion.LookRotation(Vector3.down, up);
            var inverse = Quaternion.Inverse(look);
            var low = Vector3.positiveInfinity;
            var high = Vector3.negativeInfinity;
            foreach (var filter in table.GetComponentsInChildren<MeshFilter>())
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var p = inverse * filter.transform.TransformPoint(vertex);
                    low = Vector3.Min(low, p);
                    high = Vector3.Max(high, p);
                }

            var centre = (low + high) * 0.5f;
            centre.z = low.z - 1f;
            _camera.transform.SetPositionAndRotation(look * centre, look);
            _camera.orthographic = true;
            var height = tall ? IconSize * 8 / 5 * 3 / 2 : IconSize;
            var width = tall ? IconSize * 3 / 2 : IconSize;
            _camera.orthographicSize = Mathf.Max((high.x - low.x) * height / width, high.y - low.y) * 0.53f;
            _camera.backgroundColor = Color.clear;
            var icon = new RenderTexture(width, height, 16) { antiAliasing = 8, name = "Ícone", hideFlags = HideFlags.HideAndDontSave };
            Shoot(icon, look * new Vector3(0.45f, -0.55f, 0.9f));
            return icon;
        }

        /// <summary>One picture in which only the cast exists. Everything it changes is put back before the frame goes on.</summary>
        private void Shoot(RenderTexture target, Vector3 light)
        {
            _layers.Clear();
            foreach (var actor in _cast)
            {
                _layers.Add(actor.gameObject.layer);
                actor.gameObject.layer = Stage;
            }

            var lamps = Object.FindObjectsByType<Light>();
            var masks = new int[lamps.Length];
            for (var i = 0; i < lamps.Length; i++)
            {
                masks[i] = lamps[i].cullingMask;
                if (lamps[i] != _key) lamps[i].cullingMask &= ~(1 << Stage);
            }

            for (var i = 0; i < Globals.Length; i++) _before[i] = Shader.GetGlobalVector(Globals[i]);
            var wet = Shader.GetGlobalFloat(Wetness);
            var toLight = -light.normalized;
            Shader.SetGlobalVector(Globals[0], Vector4.one);
            Shader.SetGlobalVector(Globals[1], new Vector4(0.90f, 0.97f, 1.06f, 1f));
            Shader.SetGlobalVector(Globals[2], new Vector4(0.97f, 0.95f, 0.86f, 1f));
            Shader.SetGlobalVector(Globals[3], new Vector4(1f, 1f, 0f, 1f));
            Shader.SetGlobalVector(Globals[4], Vector4.zero);
            Shader.SetGlobalVector(Globals[5], Vector4.zero);
            Shader.SetGlobalVector(Globals[6], new Vector4(toLight.x, toLight.y, toLight.z, 1f));
            Shader.SetGlobalVector(Globals[7], new Vector4(1f, 0.979f, 0.928f, 1f));
            Shader.SetGlobalVector(Globals[8], new Vector4(11f, 0f, 0f, 0f));
            Shader.SetGlobalFloat(Wetness, 0f);
            _key.transform.rotation = Quaternion.LookRotation(light);
            _key.color = new Color(1f, 0.985f, 0.95f);
            _key.intensity = 1.02f;
            _key.enabled = true;
            try
            {
                _camera.targetTexture = target;
                _camera.Render();
            }
            finally
            {
                _camera.targetTexture = null;
                _key.enabled = false;
                for (var i = 0; i < Globals.Length; i++) Shader.SetGlobalVector(Globals[i], _before[i]);
                Shader.SetGlobalFloat(Wetness, wet);
                for (var i = 0; i < lamps.Length; i++) lamps[i].cullingMask = masks[i];
                for (var i = 0; i < _cast.Count; i++) _cast[i].gameObject.layer = _layers[i];
            }
        }
    }
}
