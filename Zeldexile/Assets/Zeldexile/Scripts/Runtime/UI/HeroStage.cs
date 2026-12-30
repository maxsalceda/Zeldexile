using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;

namespace Zeldexile.UI
{
    /// <summary>
    /// The heroes of the choice page, alive: each one stands somewhere of their own, breathing, with a breeze in the hair,
    /// and is drawn by a camera of their own on a clear picture that the title lays over its art. The files are read while
    /// the opening plays, one body is built a frame, and nothing is drawn while the page is closed.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    internal sealed class HeroStage : MonoBehaviour
    {
        private const int Layer = 31;
        /// <summary>What a picture holds, in metres: from under the feet to over the hair, with room at the sides for long hair in the wind.</summary>
        internal const float Tall = 2.16f, Wide = 1.62f;
        private const float Middle = 0.93f, Eye = 1.16f, Away = 6.2f;
        private const string Folder = "Models/Skinned/";

        private sealed class Actor : IAnimationSource
        {
            public HeroDefinition Hero;
            public Transform Root;
            public CharacterAnimator Animator;
            public Camera Lens;
            public RenderTexture Picture;
            /// <summary>Read from the disk; built; without a model, or with one that could not be built.</summary>
            public bool Read, Built, Missing;
            public int Frames;

            public Locomotion Locomotion => Locomotion.Grounded;
            public Vector3 Velocity => Vector3.zero;
            public float MaxGroundSpeed => 7f;
        }

        /// <summary>What this class needs of a rig's json: the textures it will ask for.</summary>
        [Serializable]
        private sealed class Sheet
        {
            public Part[] pecas = new Part[0];
        }

        [Serializable]
        private sealed class Part
        {
            public string[] materiais = new string[0];
        }

        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        /// <summary>Dusk on the meadow of the opening: a warm light from the left, the blue of the sky above, a horizon that still glows.</summary>
        private static readonly (int id, Vector4 value)[] Dusk =
        {
            (Shader.PropertyToID("_ZxAmbient"), Vector4.one), (Shader.PropertyToID("_ZxHemiSky"), new Vector4(0.86f, 0.98f, 1.12f, 1f)),
            (Shader.PropertyToID("_ZxHemiGround"), new Vector4(0.92f, 0.90f, 0.90f, 1f)), (Shader.PropertyToID("_ZxSkyHorizon"), new Vector4(0.62f, 0.80f, 0.86f, 1f)),
            (Shader.PropertyToID("_ZxKeyLight"), new Vector4(1f, 1f, 0f, 1f)), (Shader.PropertyToID("_ZxCloudParams"), Vector4.zero),
            (Shader.PropertyToID("_ZxFogParams"), Vector4.zero), (Shader.PropertyToID("_ZxSunColor"), new Vector4(1f, 0.965f, 0.89f, 1f)),
            (Shader.PropertyToID("_ZxSunDir"), new Vector4(0.44f, 0.59f, 0.68f, 1f)), (Shader.PropertyToID("_ZxSkyTime"), new Vector4(11f, 0f, 0f, 0f))
        };

        private readonly List<Actor> _actors = new List<Actor>();
        private readonly Vector4[] _before = new Vector4[Dusk.Length];
        private Light _key, _edge;
        private float _gust;
        private bool _open;

        /// <summary>Somebody may come to choose: from here on the bodies are built.</summary>
        internal bool Wanted;
        /// <summary>They are wanted and somebody is still being read or built.</summary>
        internal bool Waited => Wanted && _actors.Exists(a => !a.Built && !a.Missing);
        /// <summary>How far up the picture the ground under the feet lies, 0 to 1.</summary>
        internal float Ground { get; private set; }

        /// <param name="first">Who is read first: the hero of the journey that is kept, whom the valley will need too.</param>
        internal static HeroStage Open(HeroDefinition first)
        {
            var stage = new GameObject("Palco dos heróis").AddComponent<HeroStage>();
            foreach (var hero in Heroes.All) stage._actors.Add(new Actor { Hero = hero });
            stage.StartCoroutine(stage.Read(first));
            return stage;
        }

        internal bool Here(int i) => _actors[i].Built && _actors[i].Frames > 1;
        internal bool Missing(int i) => _actors[i].Missing;
        internal Texture Picture(int i) => _actors[i].Picture;

        private void Awake()
        {
            _key = Lamp("Luz da tarde", new Color(1f, 0.965f, 0.89f), 1.03f, new Vector3(-0.52f, -0.70f, -0.80f));
            _key.shadows = LightShadows.Soft;
            _key.shadowStrength = 0.75f;
            // From behind, low, on the other side: the glow of the river on the edge of the hair and of the arm.
            _edge = Lamp("Luz do rio", new Color(0.34f, 0.80f, 0.86f), 0.42f, new Vector3(0.44f, -0.26f, 0.86f));
        }

        private Light Lamp(string what, Color color, float intensity, Vector3 way)
        {
            var lamp = new GameObject(what).AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.rotation = Quaternion.LookRotation(way);
            lamp.type = LightType.Directional;
            lamp.renderMode = LightRenderMode.ForcePixel;
            lamp.cullingMask = 1 << Layer;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.enabled = false;
            return lamp;
        }

        // ------------------------------------------------------------------------------------------------ reading

        private IEnumerator Read(HeroDefinition first)
        {
            var queue = new List<Actor>(_actors);
            var ahead = queue.Find(a => a.Hero == first);
            if (queue.Remove(ahead)) queue.Insert(0, ahead);
            foreach (var actor in queue)
            {
                var body = Resources.LoadAsync<GameObject>(Folder + actor.Hero.Id);
                yield return body;
                if (body.asset == null)
                {
                    actor.Missing = true;
                    Debug.LogWarning("Abertura: falta Models/Skinned/" + actor.Hero.Id + "; " + actor.Hero.Name + " aparece só pelo nome.");
                    continue;
                }

                // What the build asks for next, sets of armour included: found in memory instead of on the disk.
                yield return Textures(actor.Hero.Id + "_rig");
                yield return Resources.LoadAsync<TextAsset>(Folder + actor.Hero.Id + "_repouso");
                yield return Set(actor.Hero.Id + "_" + KayaBody.Extremes);
                foreach (var set in ArmorCatalog.All) yield return Set(actor.Hero.Id + "_" + set.Id);
                actor.Read = true;
            }
        }

        private static IEnumerator Set(string name)
        {
            var sheet = Resources.LoadAsync<TextAsset>(Folder + name);
            yield return sheet;
            if (sheet.asset == null) yield break;
            yield return Resources.LoadAsync<GameObject>(Folder + name);
            yield return Textures(name);
        }

        private static IEnumerator Textures(string name)
        {
            var text = Resources.LoadAsync<TextAsset>(Folder + name);
            yield return text;
            if (text.asset == null) yield break;
            var asked = new HashSet<string>();
            foreach (var part in JsonUtility.FromJson<Sheet>(((TextAsset)text.asset).text).pecas)
                foreach (var texture in part.materiais)
                    if (asked.Add(texture)) yield return Resources.LoadAsync<Texture2D>(Folder + texture);
        }

        // ------------------------------------------------------------------------------------------------ building

        /// <summary>Builds the next body that is ready, if any. True when it did: that frame was a long one.</summary>
        internal bool Step()
        {
            if (!Wanted) return false;
            for (var i = 0; i < _actors.Count; i++)
            {
                var actor = _actors[i];
                if (!actor.Read || actor.Built || actor.Missing) continue;
                // Marked first: a body that breaks half way is not tried again every frame.
                actor.Missing = true;
                Build(actor, i);
                return true;
            }
            return false;
        }

        private void Build(Actor actor, int place)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            actor.Root = new GameObject(actor.Hero.Name).transform;
            actor.Root.SetParent(transform, false);
            var style = RigStyle.Hero;
            style.SkinnedModel = actor.Hero.Id;
            var rig = CharacterRig.Build(actor.Root, style);
            if (rig == null || rig.GetComponent<KayaRig>() == null)
            {
                Debug.LogError("Abertura: não consegui montar " + actor.Hero.Name + "; aparece só pelo nome.");
                Destroy(actor.Root.gameObject);
                return;
            }

            actor.Animator = actor.Root.gameObject.AddComponent<CharacterAnimator>();
            actor.Animator.Rig = rig;
            actor.Animator.Source = actor;
            foreach (var part in rig.GetComponentsInChildren<Renderer>(true))
            {
                part.gameObject.layer = Layer;
                // They are not on the way yet: no sword, no shield, no bow.
                if (CharacterRig.Classify(part.name) != GearPart.None) part.enabled = false;
            }

            // Far enough from the next one for neither to be in the other's picture, and turned a little to each other.
            var last = Mathf.Max(1, _actors.Count - 1);
            actor.Root.SetPositionAndRotation(Vector3.right * (40f * place), Quaternion.Euler(0f, Mathf.Lerp(-13f, 13f, place / (float)last), 0f));
            actor.Lens = new GameObject("Câmera de " + actor.Hero.Name).AddComponent<Camera>();
            var lens = actor.Lens;
            lens.transform.SetParent(transform, false);
            var eye = actor.Root.position + new Vector3(0f, Eye, Away);
            lens.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(actor.Root.position + Vector3.up * Middle - eye));
            lens.enabled = false;
            lens.fieldOfView = 2f * Mathf.Atan2(Tall * 0.5f, Away) * Mathf.Rad2Deg;
            lens.aspect = Wide / Tall;
            lens.clearFlags = CameraClearFlags.SolidColor;
            // Clear, but dark: where a contour melts into the art behind it, it melts into this.
            lens.backgroundColor = new Color(0.03f, 0.07f, 0.10f, 0f);
            lens.cullingMask = 1 << Layer;
            lens.allowHDR = false;
            lens.nearClipPlane = 0.5f;
            lens.farClipPlane = 20f;
            Ground = lens.WorldToViewportPoint(actor.Root.position).y;
            actor.Missing = false;
            actor.Built = true;
            Look(actor);
            // Two people do not breathe in step.
            if (place > 0) StartCoroutine(Later(actor.Animator, 1.3f * place));
            Debug.Log($"Abertura: {actor.Hero.Name} em cena, {watch.ElapsedMilliseconds} ms");
        }

        private IEnumerator Later(CharacterAnimator animator, float seconds)
        {
            // A frame first, for the body to leave the pose it was built in.
            yield return null;
            yield return null;
            animator.enabled = false;
            for (var end = Time.unscaledTime + seconds; !_open && Time.unscaledTime < end;) yield return null;
            animator.enabled = true;
        }

        // ------------------------------------------------------------------------------------------------ the page

        /// <summary>The page opened or closed. Closed, no camera looks at anybody, and the light is as it was.</summary>
        internal void Show(bool open)
        {
            if (_open == open) return;
            _open = open;
            for (var i = 0; i < Dusk.Length; i++)
            {
                if (open) _before[i] = Shader.GetGlobalVector(Dusk[i].id);
                Shader.SetGlobalVector(Dusk[i].id, open ? Dusk[i].value : _before[i]);
            }
            Shader.SetGlobalVector(Wind, Vector4.zero);
            _key.enabled = _edge.enabled = open;
            foreach (var actor in _actors) Look(actor);
        }

        private void Look(Actor actor)
        {
            if (!actor.Built) return;
            actor.Frames = 0;
            // Without its picture it would draw on the screen.
            actor.Lens.enabled = _open && actor.Picture != null;
        }

        /// <summary>A breath of wind: somebody was looked at.</summary>
        internal void Gust() => _gust = 1f;

        /// <summary>The pictures at the size they are seen on the screen, in pixels.</summary>
        internal void Size(float height)
        {
            var h = Mathf.Clamp(Mathf.RoundToInt(height / 16f) * 16, 128, 2048);
            var w = Mathf.RoundToInt(h * Wide / Tall);
            foreach (var actor in _actors)
            {
                if (!actor.Built || actor.Picture != null && actor.Picture.height == h) continue;
                Drop(actor);
                actor.Picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = actor.Hero.Name, hideFlags = HideFlags.HideAndDontSave };
                actor.Lens.targetTexture = actor.Picture;
                actor.Lens.enabled = _open;
            }
        }

        private void Update()
        {
            if (!_open) return;
            foreach (var actor in _actors) actor.Frames++;
            _gust = Mathf.MoveTowards(_gust, 0f, Time.unscaledDeltaTime * 0.7f);
            var t = Time.unscaledTime;
            // Across the picture and a little to the back, never the same, never a storm.
            var turn = 0.35f + 0.25f * Mathf.Sin(t * 0.31f);
            var breath = 0.34f + 0.42f * Mathf.PerlinNoise(t * 0.23f, 4.1f) + 0.45f * Mathf.SmoothStep(0f, 1f, _gust);
            Shader.SetGlobalVector(Wind, new Vector4(-Mathf.Cos(turn), -Mathf.Sin(turn), breath, Mathf.PerlinNoise(t * 0.4f, 9.7f)));
        }

        private static void Drop(Actor actor)
        {
            if (actor.Picture == null) return;
            actor.Lens.enabled = false;
            actor.Lens.targetTexture = null;
            actor.Picture.Release();
            Destroy(actor.Picture);
            actor.Picture = null;
        }

        private void OnDestroy()
        {
            Show(false);
            foreach (var actor in _actors)
            {
                if (actor.Built) Drop(actor);
                if (actor.Hero != Heroes.Current) KayaBody.Release(HeroModel.Of(actor.Hero.Id));
            }
        }
    }
}
