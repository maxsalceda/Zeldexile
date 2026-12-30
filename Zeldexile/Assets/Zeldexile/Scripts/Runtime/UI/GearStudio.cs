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
    /// Pictures for the equipment screen: the hero's figure (GearFigure) under a steady studio light, whatever the hour outside, and
    /// one small picture per kind of item taken from the same models that lie in the world.
    /// </summary>
    internal sealed class GearStudio : IDisposable
    {
        private const int Stage = 31;
        /// <summary>Side of a small picture, about twice what the screen shows: a bowstring is thinner than one of its points.</summary>
        private readonly int _iconSize = UnityEngine.Screen.height > 1080 ? 512 : 384;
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
        private readonly Queue<(string key, WeaponInstance weapon, ArmorPiece armor, FlaskItem flask, MaterialDefinition goods, bool tall)> _wanted = new();
        private readonly HashSet<string> _asked = new();
        private readonly List<Renderer> _cast = new();
        private readonly List<int> _layers = new();
        private readonly List<Light> _lamps = new();
        private readonly List<int> _masks = new();
        private bool _onlySuns;
        private Transform _posed;
        private int _counted;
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
            // Drawn 1773 pixels tall on a 4K screen.
            var fine = Mathf.Clamp(UnityEngine.Screen.height / 1080f, 1f, 1.25f);
            _hero = new RenderTexture(Mathf.RoundToInt(640 * fine), Mathf.RoundToInt(1498 * fine), 24) { antiAliasing = 4, name = "Herói", hideFlags = HideFlags.HideAndDontSave };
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

        /// <summary>Captures: how much of a picture is covered, 0 to 1, or -1 while it has not been taken.</summary>
        internal float Covered(MaterialDefinition goods)
        {
            if (!(Icon(null, null, null, goods) is RenderTexture icon)) return -1f;
            var before = RenderTexture.active;
            var flat = RenderTexture.GetTemporary(icon.width, icon.height, 0);
            Graphics.Blit(icon, flat);
            RenderTexture.active = flat;
            var read = new Texture2D(flat.width, flat.height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0f, 0f, flat.width, flat.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(flat);
            var seen = 0;
            var pixels = read.GetPixels32();
            foreach (var pixel in pixels) if (pixel.a > 128) seen++;
            Object.Destroy(read);
            return (float)seen / pixels.Length;
        }

        /// <summary>Whether the figure exists for the cameras at all: between its pictures no other one may find it.</summary>
        internal void Reveal(Transform figure, bool on)
        {
            // Right after its picture the cast is still the figure's.
            if (on || _posed != figure)
            {
                _cast.Clear();
                figure.GetComponentsInChildren(_cast);
            }

            _posed = null;
            foreach (var part in _cast) part.forceRenderingOff = !on;
        }

        /// <summary>Whoever carries more on one side stands a little <paramref name="aside"/> of the middle, so that all of it is in.</summary>
        internal void ShootHero(Transform hero, float yaw, float aside = 0f)
        {
            _cast.Clear();
            hero.GetComponentsInChildren(_cast);
            var around = Quaternion.Euler(0f, hero.eulerAngles.y + yaw, 0f);
            // Room for a wizard's hat and for the head of a staff on the back.
            var at = hero.position + Vector3.up * 1.05f + around * Vector3.left * aside;
            var eye = at + around * new Vector3(0f, 0.16f, 5.6f);
            _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            _camera.orthographic = false;
            _camera.fieldOfView = 22.6f;
            _camera.backgroundColor = new Color32(24, 52, 60, 0);
            _posed = hero;
            // The figure's own place: its shadows need no more depth than itself.
            if (High)
            {
                _camera.nearClipPlane = 3.6f;
                _camera.farClipPlane = 7.8f;
            }

            Shoot(_hero, around * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(38f, 34f, 0f) * Vector3.forward);
        }

        /// <summary>
        /// The item's picture, or null for the frame or two it takes to make it. The tall one is for the weapon places:
        /// the blade stands upright in it instead of lying across a square.
        /// </summary>
        internal Texture Icon(WeaponInstance weapon, ArmorPiece armor, FlaskItem flask, MaterialDefinition goods, bool tall = false)
        {
            // Clothes are cut for whoever wears them: each hero has their own pictures.
            var key = weapon != null ? weapon.Definition.Id + (tall ? "|" : "") : flask != null ? FlaskArt.Key(flask) + (tall ? "|" : "")
                : goods != null ? "material/" + goods.Id
                : Heroes.Current.Id + "/" + armor.Set.Id + (int)armor.Slot;
            if (_icons.TryGetValue(key, out var icon) && icon != null) return icon;
            if (_asked.Add(key)) _wanted.Enqueue((key, weapon, armor, flask, goods, tall));
            return null;
        }

        /// <summary>Three arrows side by side; taken with the first pictures.</summary>
        internal Texture Arrows => _icons.TryGetValue("flechas", out var icon) ? icon : null;

        /// <summary>Pictures asked for and not taken yet.</summary>
        internal int Missing => _wanted.Count;

        /// <summary>Takes a few of the pictures asked for. Outside OnGUI.</summary>
        internal void Develop(int most = 4)
        {
            if (Arrows == null)
                _icons["flechas"] = Portrait(table =>
                {
                    // Stouter than the ones that fly, or a cell of the bag would show three hairs.
                    for (var i = -1; i < 2; i++)
                    {
                        var arrow = TravelGear.Piece("Flecha", table, new Vector3(i * 0.15f, 0f, i == 0 ? 0.05f : 0f), Quaternion.Euler(0f, i * 4f, 0f));
                        arrow.sharedMesh = TravelGear.Arrow();
                        arrow.transform.localScale = new Vector3(4f, 4f, 1f);
                    }
                }, Quaternion.Euler(0f, -42f, 0f) * Vector3.forward);
            for (; most > 0 && _wanted.Count > 0; most--)
            {
                var (key, weapon, armor, flask, goods, tall) = _wanted.Dequeue();
                var table = new GameObject("Mesa do equipamento").transform;
                table.position = new Vector3(0f, 3000f, 0f);
                try
                {
                    _icons[key] = Photograph(table, weapon, armor, flask, goods, tall);
                }
                finally { Object.DestroyImmediate(table.gameObject); }
            }
        }

        private RenderTexture Photograph(Transform table, WeaponInstance weapon, ArmorPiece armor, FlaskItem flask, MaterialDefinition goods, bool tall)
        {
            var up = Vector3.forward;
            if (weapon != null)
            {
                var item = DroppedGear.Build(table, weapon);
                // A bow is all length and no body: a little shorter, its limbs are seen in a cell of the bag.
                if (weapon.Class == WeaponClass.Bow && !tall) item.localScale = Vector3.Scale(item.localScale, new Vector3(1f, 1f, 0.6f));
                // Long things lie across the square.
                if (weapon.Class != WeaponClass.Shield)
                    up = Quaternion.Euler(0f, tall ? -9f : -42f, 0f) * Vector3.ProjectOnPlane(item.forward, Vector3.up).normalized;
            }
            else if (flask != null)
                // Seen a little from above, as it stands on a table.
                TravelGear.Piece(flask.Name, table, Vector3.zero, Quaternion.Euler(-12f, 0f, 0f)).sharedMesh = FlaskArt.For(flask);
            else if (goods != null)
            {
                // The camera looks straight down: tipped back, they are seen as they lie on the ground before the hero.
                // Fruit shows its best side: from the front when it sits, from above when it lies.
                GatheredGoods.Build(table, goods);
                table.rotation = Quaternion.Euler(!FruitModels.TryFind(goods.Id, out var fruit) ? 52f : fruit.Lies ? 14f : 68f, 0f, 0f);
            }
            else if (KayaBody.LayOut(table, armor))
            {
                // A hat is known from a little above.
                if (armor.Slot == ArmorSlot.Head) table.rotation = Quaternion.Euler(-24f, 0f, 0f);
                if (armor.Slot == ArmorSlot.Feet) table.rotation = Quaternion.Euler(-16f, 0f, 0f);
            }
            else
                TravelGear.Piece(armor.Name, table, Vector3.zero, Quaternion.Euler(armor.Slot == ArmorSlot.Head ? -18f : armor.Slot == ArmorSlot.Feet ? -14f : 0f, 0f, 0f)).sharedMesh = ClothingArt.For(armor);

            return Frame(table, up, tall);
        }

        /// <summary>A picture of something that is not in the bag (an arrow, a bell). The camera looks straight down at the table; the caller releases it.</summary>
        internal RenderTexture Portrait(Action<Transform> lay, Vector3 up)
        {
            var table = new GameObject("Mesa do equipamento").transform;
            table.position = new Vector3(0f, 3000f, 0f);
            try
            {
                lay(table);
                return Frame(table, up, false);
            }
            finally { Object.DestroyImmediate(table.gameObject); }
        }

        /// <summary>The picture of what lies on the table, filling it.</summary>
        private RenderTexture Frame(Transform table, Vector3 up, bool tall)
        {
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
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 20f;
            var height = tall ? _iconSize * 21 / 10 * 3 / 2 : _iconSize;
            var width = tall ? _iconSize * 3 / 2 : _iconSize;
            _camera.orthographicSize = Mathf.Max((high.x - low.x) * height / width, high.y - low.y) * 0.53f;
            _camera.backgroundColor = Color.clear;
            var icon = new RenderTexture(width, height, 0)
            {
                useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, mipMapBias = -0.25f,
                name = "Ícone", hideFlags = HideFlags.HideAndDontSave
            };
            // Only the picture is kept: with its samples and its depth each one would hold sixteen times the memory.
            var plate = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 8);
            Shoot(plate, look * new Vector3(0.45f, -0.55f, 0.9f));
            Graphics.Blit(plate, icon);
            RenderTexture.ReleaseTemporary(plate);
            return icon;
        }

        private bool High => _camera.transform.position.y is > World.Atmosphere.WindField.Still and < 2000f;

        /// <summary>The world's lamps that could light the picture. High over the valley only the sun reaches, and it is always the same.</summary>
        private List<Light> Lamps()
        {
            var high = _camera.transform.position.y > World.Atmosphere.WindField.Still;
            if (high && _onlySuns && Time.frameCount - _counted < 60 && !_lamps.Contains(null)) return _lamps;
            _counted = Time.frameCount;
            _onlySuns = high;
            _lamps.Clear();
            foreach (var lamp in Object.FindObjectsByType<Light>())
                if (!high || lamp.type == LightType.Directional) _lamps.Add(lamp);
            return _lamps;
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

            var lamps = Lamps();
            _masks.Clear();
            for (var i = 0; i < lamps.Count; i++)
            {
                _masks.Add(lamps[i].cullingMask);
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
            var cascades = QualitySettings.shadowCascades;
            if (High) QualitySettings.shadowCascades = 1;
            try
            {
                _camera.targetTexture = target;
                _camera.Render();
            }
            finally
            {
                _camera.targetTexture = null;
                _key.enabled = false;
                QualitySettings.shadowCascades = cascades;
                for (var i = 0; i < Globals.Length; i++) Shader.SetGlobalVector(Globals[i], _before[i]);
                Shader.SetGlobalFloat(Wetness, wet);
                for (var i = 0; i < lamps.Count; i++) lamps[i].cullingMask = _masks[i];
                for (var i = 0; i < _cast.Count; i++) _cast[i].gameObject.layer = _layers[i];
            }
        }
    }
}
