using System;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The offering at the crossroads (OfferingSite): it comes at dusk, its eight candles are lit one by one, and before dawn
    /// they go out and it is gone, with its colliders, its shade and its light. The model is Art/Oferenda/oferenda.glb through
    /// Tools/Oferenda/refaz.sh; after its mesh the file brings the tip of every wick.
    /// </summary>
    internal sealed class NightOffering : MonoBehaviour
    {
        internal static NightOffering Current { get; private set; }

        /// <summary>What is around it, wherever it is there or not, for whoever plans a way (engine axes).</summary>
        internal Bounds Home { get; private set; }
        /// <summary>0 not there, 1 whole.</summary>
        internal float Shown { get; private set; }
        internal bool Here => _things.activeSelf;
        internal int Candles => _wicks.Length;
        /// <summary>How many candles burn whole.</summary>
        internal int Lit
        {
            get
            {
                var n = 0;
                for (var i = 0; i < _wicks.Length; i++) if (Here && OfferingSite.Burning(i, _burnt) >= 1f) n++;
                return n;
            }
        }

        private const float FlameHalf = 0.024f, FlameTall = 0.088f, HaloSize = 0.13f;
        /// <summary>Rows of points up a flame: it bends with the wind instead of tilting stiff.</summary>
        private const int Rows = 8;
        private static readonly Vector3 Middle = new Vector3(0f, 0.18f, -0.12f), Size = new Vector3(1.02f, 0.36f, 0.72f);
        /// <summary>Candles light what is beside them and little else: metres they reach and strength.</summary>
        private const float LightReach = 2.6f, LightStrength = 0.46f;
        // The four at the back and the four around the front.
        private static readonly Vector3[] Lamps = { new Vector3(0.04f, 0.62f, -0.34f), new Vector3(0f, 0.46f, 0.50f) };

        private RegionWorld _world;
        private GameObject _things;
        private Collider _solid;
        private Vector3[] _wicks;
        private Material _paint;
        private Mesh _flames, _halos, _shade;
        private Vector4[] _marks;
        private Color[] _tints, _dark;
        private Light[] _lights;
        private float _burnt, _drawn = -1f, _veiled = -1f;

        internal static void Build(RegionWorld world, Transform root)
        {
            if (world.Data.id != OfferingSite.Region || !PaintedModel.Load("oferenda", "Tools/Oferenda/refaz.sh", out var file, out var paint)) return;
            var place = OfferingSite.Place;
            var all = new GameObject("Oferenda da encruzilhada").AddComponent<NightOffering>();
            all.transform.SetParent(root, false);
            all._world = world;
            Current = all;
            Physics.SyncTransforms();
            all.Seat(new Vector3(WorldCoords.EngineX(place), WorldCoords.EngineY(place.Z.Value), WorldCoords.EngineZ(place)), WorldCoords.EngineYaw(place.H.Value));
            all.Furnish(file.bytes, paint);
            Resources.UnloadAsset(file);
            all.Dusk(true);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>The ground the feet find there, relief of the road included; never what stands on it.</summary>
        private float Floor(Vector3 p)
        {
            var bare = _world.GroundY(p);
            var top = bare;
            foreach (var hit in Physics.RaycastAll(new Vector3(p.x, bare + 0.45f, p.z), Vector3.down, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!(hit.collider is CharacterController) && hit.collider.attachedRigidbody == null && hit.normal.y > 0.7f) top = Mathf.Max(top, hit.point.y);
            return top;
        }

        /// <summary>On the ground of the place, leaning as the ground does.</summary>
        private void Seat(Vector3 at, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            float Side(float x, float z) => Floor(at + turn * new Vector3(x, 0f, z));
            const float w = 0.42f, d = 0.34f;
            float a = Side(-w, d), b = Side(w, d), c = Side(-w, -d), e = Side(w, -d);
            var right = turn * new Vector3(2f * w, 0f, 0f) + Vector3.up * ((b + e - a - c) * 0.5f);
            var ahead = turn * new Vector3(0f, 0f, 2f * d) + Vector3.up * ((a + b - c - e) * 0.5f);
            var written = at.y;
            at.y = (a + b + c + e + 2f * Floor(at)) / 6f + 0.004f;
            transform.SetPositionAndRotation(at, Quaternion.LookRotation(ahead.normalized, Vector3.Cross(ahead, right).normalized));
            Home = new Bounds(at + transform.rotation * Middle, new Vector3(1.15f, 0.7f, 1.05f));
            Debug.Log(FormattableString.Invariant($"Exzel: oferenda a {at.y - written:0.000} m da altitude pedida, ladeira de {Vector3.Angle(transform.up, Vector3.up):0.0} graus."));
        }

        private void Furnish(byte[] data, Texture2D paint)
        {
            _things = new GameObject("Peças da oferenda");
            _things.transform.SetParent(transform, false);
            var at = 0;
            var body = PaintedModel.Part("Corpo da oferenda", _things.transform, data, ref at, paint);
            _paint = body.sharedMaterial;
            Limit(body, 0.010f);

            _wicks = new Vector3[BitConverter.ToInt32(data, at)];
            for (var i = 0; i < _wicks.Length; i++)
                _wicks[i] = new Vector3(BitConverter.ToSingle(data, at + 4 + i * 12), BitConverter.ToSingle(data, at + 8 + i * 12), BitConverter.ToSingle(data, at + 12 + i * 12));

            // Every candle has its own beat, height and halo; the cards open in the shaders (Flame, CampAir).
            var flames = new StylizedTree.Builder();
            var halos = new StylizedTree.Builder();
            for (var i = 0; i < _wicks.Length; i++)
            {
                var tall = FlameTall * (0.90f + 0.20f * RegionMath.Hash01(41, i, 7, 3));
                Flame(flames, _wicks[i] - Vector3.up * 0.014f, new Vector4(i * 1.37f, tall, FlameHalf, 1f));
                Halo(halos, _wicks[i] + Vector3.up * 0.03f, new Color(1f, 0.51f, 0.12f), new Vector4(HaloSize, HaloSize, 0.03f, 0.24f));
            }
            _marks = flames.Centers.ToArray();
            _tints = halos.Colors.ToArray();
            _flames = Mount("Chamas das velas", flames, FireLook.Flames, 0.0035f);
            var air = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/CampAir")) { name = "Halos e contato da oferenda" });
            _halos = Mount("Halos das velas", halos, air, 0.0035f);
            var shade = Shade();
            _dark = shade.Colors.ToArray();
            _shade = Mount("Sombra de contato da oferenda", shade, air, 0.06f);

            _lights = new Light[Lamps.Length];
            for (var i = 0; i < Lamps.Length; i++)
            {
                var light = new GameObject("Luz das velas").AddComponent<Light>();
                light.transform.SetParent(_things.transform, false);
                light.transform.localPosition = Lamps[i];
                light.type = LightType.Point;
                light.color = new Color(1f, 0.68f, 0.38f);
                light.range = LightReach;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _lights[i] = light;
            }

            // One box around the whole: nobody walks over the candles.
            var solid = _things.AddComponent<BoxCollider>();
            solid.center = Middle;
            solid.size = Size;
            _solid = solid;
            // Too low to hide him: the camera looks over it.
            _world.CameraCutouts.Add(solid);
            _things.AddComponent<NoHolds>();
        }

        /// <summary>A strip that stands on the wick; Flame.shader opens it, bends it with the wind and draws a candle on it.</summary>
        private static void Flame(StylizedTree.Builder into, Vector3 at, Vector4 mark)
        {
            for (var row = 0; row < Rows; row++)
            {
                var up = row / (Rows - 1f);
                var a = into.Add(at, Vector3.up, Color.white, mark, new Vector2(-1f, up));
                into.Add(at, Vector3.up, Color.white, mark, new Vector2(1f, up));
                if (row > 0) into.Triangles.AddRange(new[] { a - 2, a, a + 1, a - 2, a + 1, a - 1 });
            }
        }

        private static void Halo(StylizedTree.Builder into, Vector3 at, Color tint, Vector4 mark)
        {
            var a = into.Add(at, Vector3.up, tint, mark, new Vector2(-1f, -1f));
            into.Add(at, Vector3.up, tint, mark, new Vector2(-1f, 1f));
            into.Add(at, Vector3.up, tint, mark, new Vector2(1f, 1f));
            into.Add(at, Vector3.up, tint, mark, new Vector2(1f, -1f));
            into.Triangles.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
        }

        /// <summary>The soft shade under the bowl, the bottle, the jar and the whole, laid on the ground as it is.</summary>
        private StylizedTree.Builder Shade()
        {
            var shade = new StylizedTree.Builder();
            void Pool(float x, float z, float w, float d, float dark)
            {
                const int n = 5;
                for (var j = 0; j <= n; j++)
                for (var i = 0; i <= n; i++)
                {
                    var uv = new Vector2(2f * i / n - 1f, 2f * j / n - 1f);
                    var p = transform.TransformPoint(new Vector3(x + uv.x * w, 0f, z + uv.y * d));
                    p.y = Floor(p) + 0.012f;
                    var a = shade.Add(transform.InverseTransformPoint(p), Vector3.up, new Color(0.05f, 0.026f, 0.02f, dark), default, uv);
                    if (i > 0 && j > 0) shade.Triangles.AddRange(new[] { a - n - 2, a - 1, a, a - n - 2, a, a - n - 1 });
                }
            }
            Pool(0.02f, -0.02f, 0.66f, 0.54f, 0.34f);
            Pool(0.028f, -0.07f, 0.31f, 0.31f, 0.50f);
            Pool(0.46f, -0.075f, 0.11f, 0.11f, 0.45f);
            Pool(-0.416f, -0.10f, 0.15f, 0.15f, 0.45f);
            return shade;
        }

        private Mesh Mount(string name, StylizedTree.Builder source, Material material, float until)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_things.transform, false);
            var mesh = RegionAssets.Own(go, StylizedTree.Finish(source, name));
            var bounds = mesh.bounds;
            bounds.Expand(0.4f);
            mesh.bounds = bounds;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            Limit(view, until);
            return mesh;
        }

        private static void Limit(Renderer view, float until)
        {
            var lod = view.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(until, new[] { view }) });
            lod.RecalculateBounds();
        }

        private void Update() => Dusk(false);

        private void Dusk(bool atOnce)
        {
            var sky = AtmosphereController.Current;
            var night = sky != null && OfferingSite.IsNight(sky.SunHeight);
            var whole = OfferingSite.AllLit(_wicks.Length);
            var hero = _world.Player;
            if (atOnce)
            {
                Shown = night ? 1f : 0f;
                _burnt = night ? whole : 0f;
            }
            // It never comes up under the feet of the hero.
            else if (night && Shown <= 0f && hero != null && (hero.transform.position - transform.position).sqrMagnitude < OfferingSite.Room * OfferingSite.Room) return;
            // The flames come after it and go before it: it takes shape in a breath, never in a blink.
            else if (night)
            {
                Shown = Mathf.MoveTowards(Shown, 1f, Time.deltaTime / OfferingSite.Coming);
                if (Shown >= 1f) _burnt = Mathf.MoveTowards(_burnt, whole, Time.deltaTime);
            }
            else
            {
                _burnt = Mathf.MoveTowards(_burnt, 0f, Time.deltaTime);
                if (_burnt <= 0f) Shown = Mathf.MoveTowards(Shown, 0f, Time.deltaTime / OfferingSite.Coming);
            }

            var here = Shown > 0.01f;
            if (_things.activeSelf != here) _things.SetActive(here);
            if (!here) return;
            _solid.enabled = Shown > 0.6f;
            if (_veiled != Shown) Veil();
            if (_drawn != _burnt) Kindle();
            Shine();
        }

        /// <summary>It takes shape from the ground up, with the shade under it.</summary>
        private void Veil()
        {
            _veiled = Shown;
            _paint.SetFloat("_Veil", Shown);
            _paint.SetFloat("_VeilTall", 0.37f);
            if (Shown < 1f) _paint.EnableKeyword("ZX_VEIL");
            else _paint.DisableKeyword("ZX_VEIL");
            var dark = new Color[_dark.Length];
            for (var i = 0; i < dark.Length; i++)
            {
                dark[i] = _dark[i];
                dark[i].a *= Shown;
            }
            _shade.colors = dark;
        }

        /// <summary>The size of every flame and the strength of its halo, by how long it has been lit.</summary>
        private void Kindle()
        {
            _drawn = _burnt;
            var marks = new Vector4[_marks.Length];
            var tints = new Color[_tints.Length];
            for (var i = 0; i < marks.Length; i++)
            {
                var lit = OfferingSite.Burning(i / (Rows * 2), _burnt);
                marks[i] = _marks[i];
                marks[i].y *= lit;
                marks[i].z *= lit;
            }
            for (var i = 0; i < tints.Length; i++)
            {
                var lit = OfferingSite.Burning(i / 4, _burnt);
                tints[i] = _tints[i];
                tints[i].a = lit;
            }
            _flames.SetUVs(1, marks);
            _halos.colors = tints;
        }

        private void Shine()
        {
            var burning = 0f;
            for (var i = 0; i < _wicks.Length; i++) burning += OfferingSite.Burning(i, _burnt);
            burning /= _wicks.Length;
            var cam = Camera.main;
            var near = cam == null ? 1f : Mathf.InverseLerp(75f, 48f, Vector3.Distance(cam.transform.position, transform.position));
            // The same wind that lays the flames over (Flame.shader): it carries their light a little and takes some of it.
            var wind = WindField.At(transform.position);
            var air = 1f - Mathf.Exp(-1.7f * wind.z);
            var drift = transform.InverseTransformDirection(new Vector3(wind.x, 0f, wind.y)) * (0.05f * air);
            for (var i = 0; i < _lights.Length; i++)
            {
                _lights[i].transform.localPosition = Lamps[i] + drift;
                var glow = burning * near;
                _lights[i].enabled = glow > 0.002f;
                // Eight small flames together hardly waver.
                if (_lights[i].enabled) _lights[i].intensity = glow * LightStrength * (1.06f - 0.16f * air + 0.05f * Mathf.Sin(Time.time * 2.9f + i * 2.1f) + 0.025f * Mathf.Sin(Time.time * 5.3f + i));
            }
        }
    }
}
