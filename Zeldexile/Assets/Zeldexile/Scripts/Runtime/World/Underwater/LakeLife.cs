using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.World.Underwater
{
    /// <summary>One kind of animal of the lake: its body (Tools/Peixes), its pace and its manners.</summary>
    public sealed class LakeSpecies
    {
        public string Name { get; internal set; }
        /// <summary>From nose to tail (m).</summary>
        internal float Length;
        /// <summary>Metres per second when nothing bothers it, and when it flees.</summary>
        internal float Cruise, Dash;
        /// <summary>Radians per second: how fast it turns, and the beat of its tail or fins while cruising.</summary>
        internal float Turn, Stroke;
        /// <summary>How near a swimmer may come (m).</summary>
        internal float Shy;
        internal float Reach = 50f, Gloss = 1f, Belly = 0.15f;
        internal int Motion;
        internal bool Shadow;

        internal Mesh Near, Far;
        internal Material Skin;
        internal readonly Crowd Close = new Crowd(), Distant = new Crowd();

        /// <summary>What is drawn in one call.</summary>
        internal sealed class Crowd
        {
            private const int Most = 256;
            private static readonly int Swim = Shader.PropertyToID("_Swim");
            private readonly Matrix4x4[] _where = new Matrix4x4[Most];
            private readonly Vector4[] _how = new Vector4[Most];
            private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
            private int _count;

            internal void Add(in Matrix4x4 where, in Vector4 how, Mesh mesh, Material skin, bool shadow)
            {
                if (_count == Most) Draw(mesh, skin, shadow);
                _where[_count] = where;
                _how[_count++] = how;
            }

            internal void Draw(Mesh mesh, Material skin, bool shadow)
            {
                if (_count == 0) return;
                _block.SetVectorArray(Swim, _how);
                Graphics.DrawMeshInstanced(mesh, 0, skin, _where, _count, _block, shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, false, 0, null, LightProbeUsage.Off);
                _count = 0;
            }
        }
    }

    /// <summary>
    /// The animals of the lake. Schools of lambaris, piraputangas, pacus and dourados travel together and burst apart
    /// when a swimmer comes near; tucunarés hold the drowned forest; pintados, cascudos and stingrays keep to the bed;
    /// the pirarucu and the turtles come up for air, and now and then a fish leaps out of the water. Only what is near
    /// the camera is moved or drawn. The free camera frightens nobody.
    /// </summary>
    public sealed class LakeLife : MonoBehaviour
    {
        public struct Animal
        {
            public Vector3 At, Velocity, Nose, Slot, Goal, Away;
            public float Size, Phase, Hard, Bend, Shade, Fear, Timer, Ground;
            public bool Resting, Gulping;
        }

        public sealed class School
        {
            public LakeSpecies Kind { get; internal set; }
            public Animal[] Fish { get; internal set; }
            /// <summary>Home: region metres and radius. Depths are below the surface; Clear is above the bed.</summary>
            internal float U, V, Range, Shallow, Deep, Clear, Spread;
            /// <summary>Each goes its own way instead of keeping together; Hug = always at Clear above the bed.</summary>
            internal bool Solo, Hug, Breathes;
            internal Vector3 Goal, Drift;
            /// <summary>Middle of a school that keeps together.</summary>
            public Vector3 Centre;
            internal float Timer;
        }

        private struct Leap
        {
            public LakeSpecies Kind;
            public Vector3 At, Velocity, Nose;
            public float Size, Age, Phase;
            public bool Out, Done;
        }

        public static LakeLife Current { get; private set; }
        public readonly List<School> Schools = new List<School>();
        public readonly List<LakeSpecies> Kinds = new List<LakeSpecies>();
        /// <summary>Animals moved in the last frame, and leaps since the start (captures).</summary>
        public int Awake { get; private set; }
        public int Leaps { get; private set; }
        public int Total { get; private set; }

        private RegionWorld _world;
        private Transform _hero;
        private Combat.Health _heroLife;
        private Player.PlayerMotor _motor;
        private readonly List<(Vector2 at, float reach, float top)> _blocks = new List<(Vector2, float, float)>();
        private readonly System.Random _dice = new System.Random(20413);
        private readonly List<Leap> _leaps = new List<Leap>();
        private ParticleSystem _spray, _air;
        private AudioClip _plop;
        private float _nextLeap = 6f;
        private Bounds _basin;

        private float R(float from = 0f, float to = 1f) => Mathf.Lerp(from, to, (float)_dice.NextDouble());

        public static LakeLife Build(RegionWorld world, Transform root)
        {
            if (world.Data.id != RegionIds.Valley && world.Data.id != RegionIds.South || world.Water?.LakeSurface == null) return null;
            var life = new GameObject(world.Data.id == RegionIds.South ? "Bichos do mar" : "Bichos do lago").AddComponent<LakeLife>();
            life.transform.SetParent(root, false);
            life._world = world;
            life.Settle();
            return life;
        }

        private void Settle()
        {
            // The one asked for by name is the lake of the valley, built first.
            if (Current == null) Current = this;
            _hero = _world.Player != null ? _world.Player.transform : null;
            if (_hero != null)
            {
                _hero.TryGetComponent(out _heroLife);
                _hero.TryGetComponent(out _motor);
            }
            // The surface of a sea is many sheets: its water volume is the whole of it.
            _basin = _world.Data.lake.sea ? _world.Water.LakeVolume.GetComponent<BoxCollider>().bounds : _world.Water.LakeSurface.GetComponentInChildren<Renderer>().bounds;
            foreach (var site in LakeSites.For(_world.Data.id))
            {
                var tall = site.Kind == LakeSiteKind.BellTower ? 14f : site.Kind == LakeSiteKind.Needle ? 8.6f * site.Scale : site.Kind == LakeSiteKind.Head || site.Kind == LakeSiteKind.Hand ? 1.7f * site.Scale : site.Kind == LakeSiteKind.Guardian ? 4f : 0f;
                if (tall > 0f) _blocks.Add((new Vector2(site.U, site.V), site.Footprint, _world.Field.Height(site.U, site.V) + tall));
            }

            if (_world.Data.id == RegionIds.South) Sea();
            else Lake();
            _spray = WaterSplash.Create("Respingos dos peixes", transform, 260);
            _air = Bubbles.Create("Bolhas dos bichos", transform, 160);
        }

        private void Lake()
        {
            var lambari = Kind("lambari", 0.21f, 0.55f, 2.6f, 5.5f, 11f, 2.6f, 40f);
            var piraputanga = Kind("piraputanga", 0.58f, 0.85f, 3.8f, 3.4f, 7.5f, 3.4f, 52f, shadow: true);
            var dourado = Kind("dourado", 0.98f, 1.15f, 4.8f, 2.6f, 6.2f, 4.2f, 60f, 1.4f, shadow: true);
            var pacu = Kind("pacu", 0.66f, 0.6f, 3.2f, 2.6f, 5.6f, 3.2f, 54f, 0.8f, 0.24f, shadow: true);
            var tucunare = Kind("tucunare", 0.70f, 0.45f, 3.6f, 3.0f, 5.2f, 3.0f, 52f, shadow: true);
            var pintado = Kind("pintado", 1.45f, 0.5f, 3.0f, 1.5f, 3.6f, 3.0f, 60f, 0.6f, 0.08f, shadow: true);
            var pirarucu = Kind("pirarucu", 2.65f, 0.75f, 3.4f, 0.85f, 2.8f, 3.6f, 75f, 1.1f, 0.10f, shadow: true);
            var cascudo = Kind("cascudo", 0.46f, 0.25f, 1.9f, 3.2f, 6.0f, 1.8f, 38f, 0.3f, 0.05f, shadow: true);
            var arraia = Kind("arraia", 0.95f, 0.45f, 2.2f, 1.6f, 4.4f, 2.8f, 50f, 0.35f, 0.035f, 1, true);
            var tracaja = Kind("tracaja", 0.62f, 0.42f, 1.5f, 1.4f, 2.9f, 2.4f, 52f, 0.35f, 0.11f, 2, true);

            // Lambaris: clouds of silver over the shelf, near enough to the surface to be seen from the shore.
            foreach (var (u, v, range) in new[] { (664f, 312f, 12f), (707f, 324f, 13f), (768f, 320f, 14f), (698f, 440f, 12f), (736f, 420f, 11f), (752f, 556f, 14f), (712f, 478f, 9f), (802f, 640f, 12f), (872f, 520f, 11f), (760f, 446f, 12f) })
                Together(lambari, 26, u, v, range, 0.55f, 2.6f, 0.45f, 0.85f);
            foreach (var (u, v, range) in new[] { (724f, 358f, 18f), (762f, 536f, 18f), (850f, 566f, 14f), (800f, 662f, 13f) })
                Together(piraputanga, 11, u, v, range, 1.6f, 8f, 0.8f, 1.5f);
            foreach (var (u, v, range) in new[] { (752f, 446f, 20f), (842f, 556f, 16f), (846f, 470f, 20f) })
                Together(dourado, 5, u, v, range, 2.2f, 13f, 1.2f, 2.1f);
            foreach (var (u, v, range) in new[] { (778f, 340f, 16f), (868f, 430f, 15f), (712f, 488f, 16f) })
                Together(pacu, 8, u, v, range, 2.6f, 15f, 0.9f, 1.5f);
            foreach (var (u, v, range, deep) in new[] { (696f, 400f, 13f, 8f), (766f, 516f, 20f, 19f), (840f, 640f, 14f, 19f) })
                Together(tucunare, 4, u, v, range, 2.0f, deep, 0.7f, 1.8f);

            Apart(pintado, 3, 728f, 374f, 18f, 0.28f);
            Apart(pintado, 2, 854f, 436f, 20f, 0.28f);
            Apart(pintado, 2, 802f, 436f, 22f, 0.30f);
            Apart(cascudo, 6, 856f, 440f, 17f, 0.03f);
            Apart(cascudo, 5, 712f, 480f, 12f, 0.03f);
            Apart(cascudo, 5, 728f, 368f, 12f, 0.03f);
            Apart(cascudo, 4, 762f, 542f, 15f, 0.03f);
            Apart(arraia, 3, 702f, 334f, 14f, 0.05f);
            Apart(arraia, 3, 848f, 412f, 18f, 0.05f);
            Apart(arraia, 3, 770f, 356f, 18f, 0.05f);
            Apart(arraia, 2, 850f, 636f, 15f, 0.05f);
            Apart(pirarucu, 2, 786f, 440f, 32f, 1.2f, 3f, 26f, true);
            Apart(pirarucu, 1, 848f, 634f, 16f, 1.2f, 3f, 19f, true);
            Apart(tracaja, 3, 712f, 478f, 24f, 0.6f, 0.8f, 8f, true);
            Apart(tracaja, 2, 762f, 334f, 16f, 0.6f, 0.8f, 8f, true);
            Apart(tracaja, 2, 762f, 546f, 16f, 0.6f, 0.8f, 8f, true);
        }

        /// <summary>
        /// The sea of the southern region, with the bodies of the lake in the silver of salt water: clouds of peixe-rei in
        /// the wading water, tainhas that leap over the bar, rays on the sand and turtles off the rocky points.
        /// </summary>
        private void Sea()
        {
            var silver = new Color(1.05f, 1.16f, 1.22f, 0.85f);
            var peixeRei = Kind("lambari", 0.19f, 0.6f, 2.8f, 5.5f, 11f, 2.6f, 42f, 1.2f, dress: silver);
            var dourado = Kind("dourado", 0.95f, 1.2f, 4.8f, 2.6f, 6.2f, 4.2f, 60f, 1.4f, shadow: true);
            // The third kind is the one that leaps most.
            var tainha = Kind("piraputanga", 0.62f, 0.95f, 4.0f, 3.2f, 7.5f, 3.4f, 55f, 1.2f, shadow: true, dress: new Color(0.95f, 1.05f, 1.12f, 0.9f));
            var arraia = Kind("arraia", 1.15f, 0.45f, 2.2f, 1.6f, 4.0f, 2.8f, 50f, 0.35f, 0.035f, 1, true, new Color(1.05f, 0.92f, 0.72f, 0.55f));
            var tartaruga = Kind("tracaja", 1.05f, 0.5f, 1.7f, 1.2f, 2.2f, 2.4f, 58f, 0.35f, 0.11f, 2, true, new Color(0.86f, 0.98f, 0.62f, 0.45f));

            // Over the first shelf, twenty to thirty metres from the sand.
            foreach (var (u, v) in new[] { (72f, 1148f), (48f, 954f), (90f, 849f), (56f, 724f), (80f, 608f), (152f, 420f), (254f, 348f), (335f, 318f), (407f, 287f), (704f, 307f), (803f, 345f), (907f, 461f), (887f, 605f), (907f, 689f), (927f, 869f), (908f, 955f), (944f, 1064f) })
                Together(peixeRei, 24, u, v, 9f, 0.45f, 1.7f, 0.35f, 0.8f);
            // Between the bar and the open water.
            foreach (var (u, v) in new[] { (34f, 1138f), (15f, 944f), (24f, 730f), (124f, 392f), (322f, 280f), (384f, 254f), (720f, 272f), (824f, 308f), (940f, 450f), (930f, 640f), (950f, 878f), (944f, 951f) })
                Together(tainha, 12, u, v, 15f, 0.8f, 3.2f, 0.7f, 1.6f);
            foreach (var (u, v) in new[] { (302f, 232f), (744f, 232f), (968f, 640f) })
                Together(dourado, 5, u, v, 22f, 1.8f, 6f, 1.2f, 2.2f);
            foreach (var (u, v) in new[] { (60f, 1062f), (52f, 726f), (250f, 336f), (402f, 280f), (712f, 296f), (910f, 688f), (912f, 956f) })
                Apart(arraia, 2, u, v, 14f, 0.05f, 0.9f);
            foreach (var (u, v) in new[] { (548f, 176f), (944f, 800f), (92f, 540f), (306f, 262f), (966f, 1100f) })
                Apart(tartaruga, 2, u, v, 26f, 0.6f, 0.7f, 6f, true);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_plop != null) Destroy(_plop);
        }

        private LakeSpecies Kind(string name, float length, float cruise, float dash, float turn, float stroke, float shy, float reach, float gloss = 1f, float belly = 0.16f, int motion = 0, bool shadow = false, Color? dress = null)
        {
            var k = new LakeSpecies { Name = name, Length = length, Cruise = cruise, Dash = dash, Turn = turn, Stroke = stroke, Shy = shy, Reach = reach, Gloss = gloss, Belly = belly * length, Motion = motion, Shadow = shadow };
            var data = Resources.Load<TextAsset>("World/Peixes/" + name);
            var saved = Resources.Load<Material>("Materials/Peixe");
            if (data == null || saved == null)
            {
                Debug.LogError($"Exzel: falta o bicho '{name}' (Tools/Peixes/peixes.py) ou Materials/Peixe.");
                return k;
            }
            var bytes = data.bytes;
            var at = 0;
            k.Near = RegionAssets.Own(gameObject, Read(bytes, ref at, name));
            k.Far = RegionAssets.Own(gameObject, Read(bytes, ref at, name + " ao longe"));
            Resources.UnloadAsset(data);
            k.Skin = RegionAssets.Own(gameObject, new Material(saved) { name = name, enableInstancing = true });
            k.Skin.SetTexture("_MainTex", Resources.Load<Texture2D>("World/Peixes/" + name));
            k.Skin.SetFloat("_Motion", motion);
            k.Skin.SetFloat("_Gloss", gloss);
            if (dress.HasValue) k.Skin.SetColor("_Dress", dress.Value);
            Kinds.Add(k);
            return k;
        }

        private static Mesh Read(byte[] bytes, ref int at, string name)
        {
            int count = BitConverter.ToInt32(bytes, at), indices = BitConverter.ToInt32(bytes, at + 4);
            at += 8;
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var colours = new Color32[count];
            var triangles = new ushort[indices];
            for (var i = 0; i < count; i++, at += 12)
                vertices[i] = new Vector3(BitConverter.ToSingle(bytes, at), BitConverter.ToSingle(bytes, at + 4), BitConverter.ToSingle(bytes, at + 8));
            for (var i = 0; i < count; i++, at += 3)
                normals[i] = new Vector3((sbyte)bytes[at], (sbyte)bytes[at + 1], (sbyte)bytes[at + 2]).normalized;
            for (var i = 0; i < count; i++, at += 8)
                uv[i] = new Vector2(BitConverter.ToSingle(bytes, at), BitConverter.ToSingle(bytes, at + 4));
            for (var i = 0; i < count; i++, at += 4)
                colours[i] = new Color32(bytes[at], bytes[at + 1], bytes[at + 2], bytes[at + 3]);
            Buffer.BlockCopy(bytes, at, triangles, 0, indices * 2);
            at += indices * 2;
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, uv = uv, colors32 = colours };
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1.6f);
            return mesh;
        }

        private void Together(LakeSpecies kind, int count, float u, float v, float range, float shallow, float deep, float clear, float spread) =>
            Join(new School { Kind = kind, U = u, V = v, Range = range, Shallow = shallow, Deep = deep, Clear = clear, Spread = spread }, count);

        private void Apart(LakeSpecies kind, int count, float u, float v, float range, float clear, float shallow = 1.6f, float deep = 60f, bool breathes = false) =>
            Join(new School { Kind = kind, U = u, V = v, Range = range, Shallow = shallow, Deep = deep, Clear = clear, Solo = true, Hug = !breathes, Breathes = breathes }, count);

        private void Join(School s, int count)
        {
            if (s.Kind.Near == null || !Pick(s, out s.Centre)) return;
            s.Goal = s.Centre;
            s.Fish = new Animal[count];
            for (var i = 0; i < count; i++)
            {
                // Slots fill an egg that is longer than it is tall.
                var slot = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));
                while (slot.sqrMagnitude > 1f) slot = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));
                var at = s.Centre + slot * s.Spread;
                if (s.Solo) Pick(s, out at);
                // The egg may reach past the surface or into the slope beside it.
                float top = _world.Origin.y - s.Kind.Belly - 0.1f, bed = _world.Origin.y + _world.Field.Height(at.x - _world.Origin.x, at.z - _world.Origin.z);
                at.y = Mathf.Clamp(at.y, Mathf.Min(bed + s.Kind.Belly, top), top);
                var heading = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                s.Fish[i] = new Animal
                {
                    At = at, Goal = at, Slot = Vector3.Scale(slot, new Vector3(1f, 0.62f, 1.5f)), Nose = heading, Velocity = heading * 0.1f, Size = s.Kind.Length * R(0.80f, 1.18f),
                    Phase = R(0f, 6.28f), Hard = 0.5f, Shade = R(0.88f, 1.10f), Timer = R(0f, 9f), Resting = s.Hug && R() < 0.6f
                };
            }
            Total += count;
            Schools.Add(s);
        }

        /// <summary>Somewhere in the school's home with water enough for it.</summary>
        private bool Pick(School s, out Vector3 at)
        {
            var field = _world.Field;
            for (var k = 0; k < 24; k++)
            {
                float a = R(0f, 6.2832f), r = Mathf.Sqrt(R()) * s.Range, u = s.U + Mathf.Cos(a) * r, v = s.V + Mathf.Sin(a) * r;
                if (!field.Contains(u, v) || field.Nearest(u, v).Water != WaterKind.Lake) continue;
                var floor = -field.Height(u, v) - s.Clear;
                var low = Mathf.Min(s.Deep, floor);
                if (low < s.Shallow || Blocked(u, v, -low, s.Kind.Length) || s.Hug && Crowded(u, v, s.Kind.Length * 0.55f)) continue;
                at = _world.Origin + new Vector3(u, -(s.Hug ? floor : R(s.Shallow, low)), v);
                return true;
            }
            at = s.Goal != Vector3.zero ? s.Goal : _world.Origin + new Vector3(s.U, -Mathf.Max(s.Shallow, 0.5f), s.V);
            return s.Goal != Vector3.zero;
        }

        private bool Crowded(float u, float v, float margin)
        {
            if (_world.LakeBed == null) return false;
            foreach (var b in _world.LakeBed.Bulk)
                if (Square(b.x - u) + Square(b.y - v) < Square(b.z + margin)) return true;
            return false;
        }

        private bool Blocked(float u, float v, float h, float margin)
        {
            foreach (var (at, reach, top) in _blocks)
                if (h < top && (at - new Vector2(u, v)).sqrMagnitude < (reach + margin) * (reach + margin)) return true;
            return false;
        }

        // ---------------------------------------------------------------- every frame

        private Vector3 _eye, _ahead, _across;
        private float _tan, _aspect, _level;
        private Vector3 _threat;
        private float _scare;

        private void LateUpdate()
        {
            var cam = Camera.main;
            Awake = 0;
            if (cam == null) return;
            _eye = cam.transform.position;
            _level = _world.Origin.y;
            var far = _basin.SqrDistance(new Vector3(_eye.x, _basin.center.y, _eye.z));
            if (far > 90f * 90f) return;
            _ahead = cam.transform.forward;
            _across = cam.transform.right;
            _tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _aspect = cam.aspect;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);

            // The free camera scares no fish; a hurried swimmer scares them from farther away.
            var hidden = _hero == null || _heroLife != null && _heroLife.Untouchable;
            _threat = hidden ? Vector3.zero : _hero.position + Vector3.up * 0.8f;
            _scare = hidden || _hero.position.y > _level + 0.25f ? 0f : 1f + 0.16f * (_motor != null ? _motor.Velocity.magnitude : 0f);
            var wet = _eye.y < _level + 1.6f;
            foreach (var s in Schools)
            {
                if (!wet && s.Shallow > 2.7f) continue;
                var reach = s.Kind.Reach + (s.Solo ? s.Range : s.Spread * 2f) + 4f;
                var middle = s.Solo ? _world.Origin + new Vector3(s.U, _eye.y - _level, s.V) : s.Centre;
                if ((middle - _eye).sqrMagnitude > reach * reach) continue;
                if (dt > 0f)
                {
                    if (!s.Solo) Lead(s, dt);
                    for (var i = 0; i < s.Fish.Length; i++) Move(s, i, dt);
                }
                Awake += s.Fish.Length;
                foreach (ref var f in s.Fish.AsSpan())
                {
                    if (!wet && _level - f.At.y > 3.4f) continue;
                    var up = Vector3.up;
                    if (f.Ground > 0.01f) up = Vector3.Slerp(up, _world.GroundNormal(f.At.x - _world.Origin.x, f.At.z - _world.Origin.z), f.Ground);
                    if (s.Kind.Motion > 0) up -= Vector3.Cross(f.Nose, Vector3.up) * (-f.Bend * 0.45f);
                    Show(s.Kind, f.At, f.Nose, up, f.Size, new Vector4(f.Phase, f.Hard, f.Bend, f.Shade));
                }
            }
            Jump(dt);
            foreach (var k in Kinds)
            {
                k.Close.Draw(k.Near, k.Skin, k.Shadow);
                k.Distant.Draw(k.Far, k.Skin, false);
            }
        }

        private void Show(LakeSpecies kind, Vector3 at, Vector3 nose, Vector3 up, float size, Vector4 swim)
        {
            var to = at - _eye;
            var deep = Vector3.Dot(to, _ahead);
            if (deep < -size) return;
            var room = deep * _tan * 1.05f + size * 1.2f;
            if (Mathf.Abs(Vector3.Dot(to, _across)) > room * _aspect || Mathf.Abs(Vector3.Dot(to, Vector3.Cross(_ahead, _across))) > room) return;
            var far = to.magnitude;
            if (far > kind.Reach) return;
            // At the end of its reach an animal is a speck in the haze: it grows from nothing there.
            size *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(kind.Reach, kind.Reach * 0.84f, far));
            if (size < 0.01f) return;
            var where = Matrix4x4.TRS(at, Quaternion.LookRotation(nose, up), Vector3.one * size);
            if (far < 3f + kind.Length * 15f) kind.Close.Add(where, swim, kind.Near, kind.Skin, kind.Shadow);
            else kind.Distant.Add(where, swim, kind.Far, kind.Skin, false);
        }

        /// <summary>The middle of a school wanders between places of its home.</summary>
        private void Lead(School s, float dt)
        {
            s.Timer -= dt;
            var to = s.Goal - s.Centre;
            if (s.Timer <= 0f || to.sqrMagnitude < 1.2f)
            {
                s.Timer = R(9f, 22f);
                Pick(s, out s.Goal);
                to = s.Goal - s.Centre;
            }
            var want = to.sqrMagnitude > 0.01f ? to.normalized * s.Kind.Cruise : Vector3.zero;
            var from = s.Centre - _threat;
            if (_scare > 0f && from.sqrMagnitude < Square(s.Kind.Shy * _scare * 0.9f)) want = new Vector3(from.x, from.y * 0.3f, from.z).normalized * s.Kind.Dash * 0.55f;
            s.Drift = Vector3.MoveTowards(s.Drift, want, s.Kind.Cruise * 1.6f * dt);
            s.Centre += s.Drift * dt;
            var floor = _world.Field.Height(s.Centre.x - _world.Origin.x, s.Centre.z - _world.Origin.z) + _level;
            s.Centre.y = Mathf.Clamp(s.Centre.y, Mathf.Min(floor + s.Clear + s.Spread * 0.3f, _level - 0.4f), _level - 0.4f - s.Spread * 0.25f);
        }

        private static float Square(float x) => x * x;

        private void Move(School s, int index, float dt)
        {
            ref var f = ref s.Fish[index];
            var k = s.Kind;
            var origin = _world.Origin;
            float u = f.At.x - origin.x, v = f.At.z - origin.z;
            var bed = _world.Field.Height(u, v) + _level;
            var want = s.Solo ? Alone(s, ref f, dt, bed) : Along(s, index, ref f);

            // Fear lasts a moment longer than its cause.
            f.Fear = Mathf.MoveTowards(f.Fear, 0f, dt * 0.75f);
            if (_scare > 0f)
            {
                var from = f.At - _threat;
                var reach = k.Shy * _scare;
                var near = from.sqrMagnitude;
                if (near < reach * reach)
                {
                    near = Mathf.Sqrt(near);
                    f.Fear = Mathf.Max(f.Fear, Mathf.Clamp01(1.5f * (1f - near / reach) + 0.25f));
                    f.Away = (new Vector3(from.x, from.y * 0.45f, from.z) + f.Slot * 0.5f).normalized;
                    f.Resting = f.Gulping = false;
                }
            }
            if (f.Fear > 0f) want = Vector3.Lerp(want, f.Away * k.Dash, Mathf.Clamp01(f.Fear * 1.6f));

            if (!f.Resting)
            {
                // Things that stand on the bed push sideways; the bed itself lifts, looking a little ahead.
                foreach (var (at, reach, top) in _blocks)
                {
                    float du = u - at.x, dv = v - at.y, r = reach + k.Length * 0.6f, d = du * du + dv * dv;
                    if (d > r * r || f.At.y - _level > top) continue;
                    d = Mathf.Sqrt(d) + 0.001f;
                    want += new Vector3(du / d, 0f, dv / d) * (k.Cruise * 3f * (1f - d / r) + 0.1f);
                }
                var next = f.At + f.Velocity * 0.7f + f.Nose * f.Size * 0.6f;
                var rise = Mathf.Max(bed, _world.Field.Height(next.x - origin.x, next.z - origin.z) + _level) + Mathf.Max(s.Clear, k.Belly);
                if (s.Hug && f.Fear < 0.1f) want.y = (rise - f.At.y) * 1.8f;
                else if (f.At.y < rise) want.y = Mathf.Max(want.y, (rise - f.At.y) * 2.4f);
                var lid = _level - k.Belly - (f.Gulping ? 0f : 0.22f);
                if (f.At.y > lid) want.y = Mathf.Min(want.y, (lid - f.At.y) * 2f);
                if (_level - bed < 0.7f) want += (new Vector3(s.U - u, 0f, s.V - v)).normalized * k.Dash;
                // They climb at an angle, never straight up.
                var flat = Mathf.Sqrt(want.x * want.x + want.z * want.z);
                want.y = Mathf.Clamp(want.y, -flat * 0.8f - 0.06f, flat * 0.8f + 0.06f);
            }

            var before = f.Nose;
            f.Velocity = Vector3.RotateTowards(f.Velocity, want, k.Turn * (1f + 2.6f * f.Fear) * dt, (k.Cruise * 1.6f + k.Dash * 4f * f.Fear) * dt);
            f.At += f.Velocity * dt;
            f.At.y = Mathf.Clamp(f.At.y, Mathf.Min(bed + k.Belly * 0.55f, _level - 0.1f), _level - k.Belly * 0.4f);
            var speed = f.Velocity.magnitude;
            if (speed > 0.04f * k.Cruise + 0.01f)
                f.Nose = Vector3.RotateTowards(f.Nose, f.Velocity / speed, k.Turn * (1.3f + 3f * f.Fear) * dt, 0f).normalized;
            var turned = Mathf.Atan2(before.z * f.Nose.x - before.x * f.Nose.z, before.x * f.Nose.x + before.z * f.Nose.z) / Mathf.Max(dt, 0.001f);
            f.Bend = Mathf.Lerp(f.Bend, Mathf.Clamp(turned / k.Turn, -1.2f, 1.2f), 1f - Mathf.Exp(-5f * dt));
            var pace = speed / k.Cruise;
            f.Phase += dt * k.Stroke * (f.Resting ? 0.30f : 0.42f + 0.58f * Mathf.Min(pace, 3.2f));
            if (f.Phase > 628.3185f) f.Phase -= 628.3185f;
            var hard = f.Resting ? (k.Motion == 0 ? 0.16f : 0.06f) : Mathf.Clamp(0.45f + 0.5f * pace, 0.45f, 1.35f);
            f.Hard = Mathf.Lerp(f.Hard, hard, 1f - Mathf.Exp(-3.5f * dt));
            f.Ground = Mathf.MoveTowards(f.Ground, s.Hug && f.Fear < 0.1f ? 1f : 0f, dt * 1.5f);
        }

        /// <summary>In a school: keep the slot, match the pace, give the neighbours room.</summary>
        private Vector3 Along(School s, int index, ref Animal f)
        {
            var heading = s.Drift.sqrMagnitude > 0.001f ? Quaternion.LookRotation(new Vector3(s.Drift.x, 0f, s.Drift.z) + f.Nose * 0.001f) : Quaternion.identity;
            var t = Time.time * 0.33f;
            var sway = new Vector3(Mathf.Sin(t + index * 1.7f), 0.5f * Mathf.Sin(t * 1.3f + index * 2.9f), Mathf.Cos(t * 0.8f + index * 0.9f)) * 0.34f;
            var want = s.Drift + (s.Centre + heading * ((f.Slot + sway) * s.Spread) - f.At) * 0.75f;
            var room = s.Kind.Length * 1.25f;
            for (var j = 0; j < s.Fish.Length; j++)
            {
                if (j == index) continue;
                var from = f.At - s.Fish[j].At;
                var d = from.sqrMagnitude;
                if (d < room * room) want += from * (s.Kind.Cruise * 1.5f * (1f - Mathf.Sqrt(d) / room) / Mathf.Max(Mathf.Sqrt(d), 0.02f));
            }
            var most = s.Kind.Cruise * 2f + s.Drift.magnitude * 0.5f;
            return Vector3.ClampMagnitude(want, most);
        }

        /// <summary>On its own: from place to place, with rests on the bed or trips to the surface for air.</summary>
        private Vector3 Alone(School s, ref Animal f, float dt, float bed)
        {
            f.Timer -= dt;
            if (f.Resting)
            {
                f.At.y = Mathf.MoveTowards(f.At.y, bed + s.Kind.Belly * 0.6f, dt * 0.25f);
                if (f.Timer > 0f) return Vector3.zero;
                f.Resting = false;
                f.Timer = R(12f, 24f);
                Pick(s, out f.Goal);
            }

            var to = f.Goal - f.At;
            if (s.Hug) to.y = 0f;
            var far = to.magnitude;
            if (far < s.Kind.Length * 0.6f + 0.3f || f.Timer <= 0f)
            {
                if (f.Gulping && f.At.y > _level - 0.8f) Breathe(s.Kind, f);
                f.Gulping = false;
                f.Timer = R(14f, 30f);
                Pick(s, out f.Goal);
                if (s.Hug && R() < 0.72f)
                {
                    f.Resting = true;
                    f.Timer = R(8f, 26f);
                    return Vector3.zero;
                }
                if (s.Breathes && R() < 0.35f)
                {
                    f.Gulping = true;
                    f.Goal.y = _level - 0.05f;
                }
                to = f.Goal - f.At;
            }
            return to.normalized * s.Kind.Cruise;
        }

        /// <summary>The pirarucu gulps air with a loud smack; a turtle barely breaks the surface.</summary>
        private void Breathe(LakeSpecies kind, in Animal f)
        {
            var big = kind.Length > 1.5f;
            var mouth = f.At + f.Nose * f.Size * 0.45f;
            WaterSplash.Burst(_spray, _dice, mouth, _level, big ? 30 : 6, big ? 0.85f : 0.35f, big ? 1.1f : 0.4f);
            for (var i = 0; i < (big ? 16 : 5); i++)
                Bubbles.Release(_air, mouth + new Vector3(R(-0.2f, 0.2f), R(-0.7f, -0.3f), R(-0.2f, 0.2f)), new Vector3(R(-0.2f, 0.2f), 0f, R(-0.2f, 0.2f)), R(0.012f, 0.045f), _level);
            if (big) Plop(mouth, 0.55f, 0.72f);
        }

        // ---------------------------------------------------------------- leaps

        /// <summary>Every now and then something golden jumps in front of whoever is looking at the lake.</summary>
        private void Jump(float dt)
        {
            _nextLeap -= dt;
            if (_nextLeap <= 0f)
            {
                _nextLeap = R(8f, 19f);
                var sky = AtmosphereController.Current;
                if (_leaps.Count < 2 && (sky == null || sky.SunHeight > -0.05f)) TryLeap(R(13f, 42f), R(-40f, 40f));
            }

            for (var i = _leaps.Count - 1; i >= 0; i--)
            {
                var l = _leaps[i];
                l.Age += dt;
                var above = l.At.y > _level;
                if (above) l.Velocity.y -= 9.81f * dt;
                else if (l.Done)
                {
                    // Back in the water it levels off and swims away.
                    var away = new Vector3(l.Velocity.x, 0f, l.Velocity.z).normalized * l.Kind.Cruise * 1.6f + Vector3.down * 0.25f;
                    l.Velocity = Vector3.MoveTowards(l.Velocity, away, 9f * dt);
                }
                l.At += l.Velocity * dt;
                if (l.At.y > _level != above)
                {
                    WaterSplash.Burst(_spray, _dice, l.At, _level, above ? 46 : 22, above ? 1.05f : 0.8f, 0.8f);
                    if (above) Plop(l.At, 0.5f, 1f);
                    if (above) l.Done = true;
                }
                l.Phase += dt * l.Kind.Stroke * (above ? 2.6f : 2f);
                l.Nose = Vector3.RotateTowards(l.Nose, l.Velocity.normalized, 7f * dt, 0f).normalized;
                var size = l.Size * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 4.6f, l.Age));
                if (size > 0.01f && l.At.y > _level - 3.4f) Show(l.Kind, l.At, l.Nose, Vector3.up, size, new Vector4(l.Phase, 1.25f, 0.4f * Mathf.Sin(l.Phase * 0.5f), 1f));
                if (l.Age > 6f) _leaps.RemoveAt(i);
                else _leaps[i] = l;
            }
        }

        /// <summary>A leap at a distance and bearing from the camera, if there is open water there.</summary>
        internal bool TryLeap(float far, float bearing)
        {
            var dir = Quaternion.Euler(0f, bearing, 0f) * new Vector3(_ahead.x, 0f, _ahead.z).normalized;
            var at = _eye + dir * far;
            float u = at.x - _world.Origin.x, v = at.z - _world.Origin.z;
            if (Kinds.Count < 3 || !_world.Field.Contains(u, v) || _world.Field.Nearest(u, v).Water != WaterKind.Lake || _world.Field.Height(u, v) > -2.4f) return false;
            var kind = Kinds[R() < 0.62f ? 2 : 1];
            var run = Quaternion.Euler(0f, (R() < 0.5f ? 90f : -90f) + R(-35f, 35f), 0f) * dir;
            var velocity = run * R(1.7f, 2.7f) + Vector3.up * R(4.1f, 5.3f);
            _leaps.Add(new Leap { Kind = kind, At = new Vector3(at.x, _level - 1.1f, at.z), Velocity = velocity, Nose = velocity.normalized, Size = kind.Length * R(0.9f, 1.15f) });
            Leaps++;
            return true;
        }

        private void Plop(Vector3 at, float volume, float pitch)
        {
            if (_plop == null)
            {
                const int rate = 22050;
                var data = new float[(int)(rate * 0.75f)];
                float a = 0f, b = 0f, phase = 0f;
                for (var i = 0; i < data.Length; i++)
                {
                    var t = i / (float)rate;
                    var noise = (float)_dice.NextDouble() * 2f - 1f;
                    a += (noise - a) * Mathf.Lerp(0.55f, 0.10f, Mathf.Clamp01(t * 5f));
                    b += (a - b) * 0.03f;
                    phase += (150f + 260f * t) / rate;
                    data[i] = Mathf.Clamp((a - b) * 1.1f * Mathf.Exp(-t * 8.5f) + Mathf.Sin(phase * 6.2832f) * 0.35f * Mathf.Exp(-t * 17f), -0.95f, 0.95f) * Mathf.Min(1f, i / 50f);
                }
                _plop = AudioClip.Create("Peixe na água", data.Length, 1, rate, false);
                _plop.SetData(data, 0);
            }
            var go = new GameObject("Salto na água");
            go.transform.position = at;
            var source = go.AddComponent<AudioSource>();
            source.clip = _plop;
            source.spatialBlend = 1f;
            source.minDistance = 4f;
            source.maxDistance = 60f;
            source.volume = volume;
            source.pitch = pitch * R(0.92f, 1.08f);
            source.Play();
            Destroy(go, 1.6f);
        }

        /// <summary>The animal of a kind closest to a point, for captures.</summary>
        internal bool Closest(string kind, Vector3 from, out Vector3 at, out Vector3 nose, out float size)
        {
            at = nose = Vector3.zero;
            size = 0f;
            var best = float.MaxValue;
            foreach (var s in Schools)
            {
                if (s.Kind.Name != kind) continue;
                foreach (var f in s.Fish)
                {
                    var d = (f.At - from).sqrMagnitude;
                    if (d >= best) continue;
                    (best, at, nose, size) = (d, f.At, f.Nose, f.Size);
                }
            }
            return size > 0f;
        }
    }
}
