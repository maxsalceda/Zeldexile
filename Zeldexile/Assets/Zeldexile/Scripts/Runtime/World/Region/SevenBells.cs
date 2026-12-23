using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The Ruins of the Seven Bells on the southwestern hill: the great front of a church of the Order, two rows of arches
    /// of its nave, the dais of its altar, a round tower with a stair, and the ring of standing stones that was there
    /// before all of it. Every stone comes from Tools/Esculturas; metres are to the right and to the front of the court.
    /// </summary>
    internal sealed class SevenBells : MonoBehaviour
    {
        internal readonly List<Combat.EnemyBrain> Goblins = new List<Combat.EnemyBrain>();
        internal readonly List<TrialChest> Chests = new List<TrialChest>();
        internal EchoBell Bell { get; private set; }
        /// <summary>Where the nave, the lookout of the tower and the stones are, in the world.</summary>
        internal Vector3 Nave => Spot(0f, -9f);
        internal Vector3 Tower => Spot(TowerX, TowerZ);
        internal Vector3 Lookout { get; private set; }
        /// <summary>The steps of the winding stair of the tower, from the ground up (torreao in Tools/Esculturas/formas.py).</summary>
        internal List<Vector3> Stair
        {
            get
            {
                var steps = new List<Vector3>();
                for (var k = 0; k < 15; k++)
                {
                    var turn = (130f + 15f * k) * Mathf.Deg2Rad;
                    // The tower stands turned a quarter from the ruins.
                    steps.Add(Spot(TowerX + 2.28f * Mathf.Sin(turn), TowerZ - 2.28f * Mathf.Cos(turn), 0.23f + 0.27f * k));
                }
                return steps;
            }
        }

        private const float TowerX = -14.2f, TowerZ = 11.6f, LookoutHeight = 4.02f;

        private RegionWorld _world;
        private Material _stone;
        private CampCraft _craft;
        private readonly List<Light> _torches = new List<Light>();
        private readonly List<Renderer> _small = new List<Renderer>();
        private bool? _near;

        internal static SevenBells Build(RegionWorld world, Transform parent)
        {
            if (world.Data.id != "vale_inicial") return null;
            var go = new GameObject(RuinSites.Name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(world.WorldAt(RuinSites.U, RuinSites.V), Quaternion.Euler(0f, RuinSites.Yaw, 0f));
            var ruins = go.AddComponent<SevenBells>();
            ruins.Raise(world);
            return ruins;
        }

        private Vector3 Spot(float x, float z, float rise = 0f)
        {
            var p = transform.TransformPoint(new Vector3(x, 0f, z));
            p.y = _world.Origin.y + _world.Field.Height(p.x - _world.Origin.x, p.z - _world.Origin.z) + rise;
            return p;
        }

        private Transform Stand(string name, float x, float z, float yaw, float scale = 1f, float sink = 0.05f, float ivy = 0f, Quaternion? tilt = null)
        {
            var at = Spot(x, z, -sink);
            var turn = Quaternion.Euler(0f, RuinSites.Yaw + yaw, 0f);
            var stone = Sculptures.Place(name, transform, _stone, at, turn * (tilt ?? Quaternion.identity), scale);
            var far = Sculptures.Get(name).far;
            // The ground darkens along the whole foot of the piece, not only around its middle.
            var size = far.bounds.size * scale;
            float length = Mathf.Max(size.x, size.z), breadth = Mathf.Min(size.x, size.z);
            var along = turn * (size.x >= size.z ? Vector3.right : Vector3.forward);
            var count = Mathf.Max(1, Mathf.RoundToInt((length - breadth) / 1.8f));
            for (var i = 0; i < count && name != "lajes"; i++)
            {
                var p = at - _world.Origin + along * (count == 1 ? 0f : ((float)i / (count - 1) - 0.5f) * (length - breadth));
                _world.AddContact(p.x, p.z, Mathf.Clamp(breadth * 0.75f, 0.9f, 3f), 0.5f);
            }
            if (ivy > 0f) CliffGarden.Drape(_world, stone, far, ivy);
            return stone;
        }

        private void Raise(RegionWorld world)
        {
            _world = world;
            _stone = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Sundial")) { name = "Pedra dos sete sinos" });
            _stone.SetFloat("_Weather", 0.42f);

            // The church: its front looks at the court, the nave runs back to the dais of the altar.
            Stand("fachada", 0f, 3f, 0f, 1f, 0.02f, 0.55f);
            Stand("nave", -7f, -5.2f, 90f, 1f, 0.04f, 0.5f);
            Stand("nave", -7f, -16.4f, 90f, 1f, 0.1f, 0.7f);
            Stand("nave", 7f, -4.6f, -90f, 1f, 0.04f, 0.4f);
            Stand("nave", 7f, -15.8f, -90f, 1f, 0.12f, 0.8f);
            Stand("muralha", -12.6f, -4.6f, 90f, 1.05f, 0.05f, 0.9f);
            Stand("muralha", -12.9f, -16.5f, -90f, 1.1f, 0.05f, 0.8f);
            Stand("muralha", 12.7f, -14.4f, -90f, 1.1f, 0.05f, 0.9f);
            Stand("muro", 12.3f, -3.4f, 84f, 1.25f, 0.1f, 0.5f);
            Stand("muralha", -4.35f, -24.6f, 0f, 1.18f, 0.05f, 0.6f);
            Stand("muralha", 4.45f, -24.7f, 180f, 1.22f, 0.05f, 0.7f);
            Stand("escadaria", 0f, -20.1f, 0f, 1f, 0.02f);
            Stand("altar", 0f, -21.6f, 0f, 1.1f, -0.66f);

            // The court, from the gate to the doors.
            Stand("lajes", 0.2f, 9.6f, 12f, 1.05f, 0.03f);
            Stand("lajes", -0.4f, 19.2f, 71f, 1f, 0.04f);
            Stand("lajes", 0f, -4.4f, 40f, 0.98f, 0.03f);
            Stand("lajes", 0.2f, -14.2f, 160f, 0.98f, 0.04f);
            Stand("arcada", 0f, 25f, 0f, 1.35f, 0.08f, 0.6f);
            Stand("muralha", -8.6f, 25.2f, 0f, 1f, 0.05f, 0.8f);
            Stand("muralha", 9.1f, 25f, 180f, 1f, 0.05f, 0.8f);
            Stand("guardia", -4.7f, 19.8f, 52f, 1.25f, 0.05f);
            Stand("guardia", 4.7f, 19.4f, -52f, 1.25f, 0.05f);
            Stand("coluna", -4.6f, 13.8f, 20f, 1.35f, 0.08f, 0.2f);
            Stand("coluna", 4.7f, 14.2f, 170f, 1.2f, 0.12f, 0.2f);
            Stand("tambor", 5.6f, 12.0f, 70f, 1.2f, 0.15f);
            Stand("coluna", -4.7f, 8.2f, 95f, 1.05f, 0.16f);
            Stand("tambor", -6.5f, 9.4f, 20f, 1.15f, 0.12f);
            Bell = Stand("sinocaido", 3.7f, 7.6f, -28f, 1f, 0.06f).gameObject.AddComponent<EchoBell>();

            // The round tower: its stair still climbs to a floor of boards somebody laid.
            var tower = Stand("torreao", TowerX, TowerZ, 90f, 1f, 0.02f, 0.8f);
            // Its winding stair is walked on: the simplified stone would swallow the steps.
            tower.GetComponent<MeshCollider>().sharedMesh = Sculptures.Get("torreao").near;
            Indoors.Stairwell(tower.position, 2.75f, LookoutHeight + 0.6f);
            Stand("muro", -16.8f, 20.6f, 118f, 1.3f, 0.12f, 0.6f);

            // The stones that were here before the Order.
            for (var i = 0; i < 9; i++)
            {
                var a = (i + 0.15f * Mathf.Sin(i * 4.1f)) * 40f;
                var lean = Quaternion.Euler(5f * Mathf.Sin(i * 2.7f), 0f, 6f * Mathf.Cos(i * 1.9f));
                Stand("megalito", 14f + Mathf.Sin(a * Mathf.Deg2Rad) * 4.9f, 12.4f + Mathf.Cos(a * Mathf.Deg2Rad) * 4.9f, a + 180f, 0.78f + 0.26f * Mathf.Abs(Mathf.Sin(i * 1.7f)), 0.05f, 0.12f, lean);
            }
            Stand("altar", 14f, 12.4f, 20f, 0.8f, 0.42f);

            Boards();
            Fire(0.4f, -9.4f);
        }

        /// <summary>What living hands left here: a floor in the tower, torches by the doors, crates and bedding.</summary>
        private void Boards()
        {
            var c = _craft = new CampCraft(_world, transform.position, 977) { Loosens = true };
            c.Face(RuinSites.Yaw);
            var out45 = new Vector2(0.7071f, -0.7071f);
            c.Put(TowerX + out45.x * 1.35f, TowerZ + out45.y * 1.35f, 135f, () => c.Lookout(3.6f, 2.4f), 0f, 0f, 1f, LookoutHeight);
            Lookout = Spot(TowerX + out45.x * 1.1f, TowerZ + out45.y * 1.1f, LookoutHeight + 0.05f);
            foreach (var x in new[] { -2.45f, 2.45f }) c.Put(x, 4.06f, 0f, () => c.WallTorch(Vector3.zero, Vector3.forward), 0f, 0f, 1.15f, 2.7f);
            c.Put(-3.9f, -10.9f, 24f, () => c.Barrel(), 0.7f);
            c.Put(-4.6f, -10.0f, 60f, () => c.Barrel(true), 0.7f);
            c.Put(3.9f, -11.4f, -20f, () => c.Crate(new Color(0.90f, 0.42f, 0.06f, 0f)), 0.7f);
            c.Put(4.1f, -7.2f, 12f, () => c.Hay(2), 1.2f);

            var wood = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Camp")) { name = "Madeira das ruínas" });
            wood.SetFloat("_Hearth", 0f);
            var air = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/CampAir")) { name = "Halos das ruínas" });
            Show("Tábuas e trastes", c.Solid, wood, true);
            Show("Chamas dos archotes", c.Flames, FireLook.Flames, false);
            Show("Halos dos archotes", c.Halos, air, false);
            Show("Sombras de contato", c.Haze, air, false);
            var solids = new GameObject("Apoios").transform;
            solids.SetParent(transform, false);
            solids.rotation = Quaternion.identity;
            foreach (var block in c.Blocks)
            {
                if (block.Thing != null)
                {
                    LooseProp.Place(solids, block);
                    continue;
                }
                var go = new GameObject("Apoio");
                go.transform.SetParent(solids, false);
                go.transform.localPosition = block.Centre;
                go.transform.localRotation = block.Turn;
                var box = go.AddComponent<BoxCollider>();
                box.size = block.Size;
                if (block.Thin) _world.CameraCutouts.Add(box);
            }
            foreach (var x in new[] { -2.45f, 2.45f })
            {
                var light = new GameObject("Luz do archote").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.localPosition = new Vector3(x, 3.3f, 4.8f);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.22f);
                light.range = 9f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _torches.Add(light);
            }
        }

        private void Show(string label, StylizedTree.Builder source, Material material, bool shadow)
        {
            if (source.Vertices.Count == 0) return;
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            // The craft already turned everything to face the court.
            go.transform.rotation = Quaternion.identity;
            var mesh = RegionAssets.Own(gameObject, StylizedTree.Finish(source, label));
            var bounds = mesh.bounds;
            bounds.Expand(1f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
            _small.Add(renderer);
        }

        private Vector3 _hearth;

        private void Fire(float x, float z)
        {
            var fire = new GameObject("Fogueira das ruínas");
            fire.transform.SetParent(transform, false);
            fire.transform.SetPositionAndRotation(_hearth = Spot(x, z, -0.02f), Quaternion.identity);
            var trigger = fire.AddComponent<SphereCollider>();
            trigger.radius = 1.2f;
            trigger.isTrigger = true;
            fire.AddComponent<Campfire>();
            CampfireLook.Build(fire.transform, null, _world);
            fire.AddComponent<CookingPot>().Range = 2.8f;
            _world.AddContact(_hearth.x - _world.Origin.x, _hearth.z - _world.Origin.z, 2.2f, 0.75f);
        }

        /// <summary>The goblins that lit the fire and the chests they have not managed to open.</summary>
        internal void Populate()
        {
            Chests.Add(TrialChest.Place(transform, Spot(0f, -22.9f, 0.68f), RuinSites.Yaw, RuinSites.Name, WeaponClass.OneHanded, 3, "diamante", true));
            Chests.Add(TrialChest.Place(transform, Spot(TowerX + 1.75f, TowerZ - 0.65f, LookoutHeight), RuinSites.Yaw - 60f, "Torreão dos sinos", WeaponClass.Bow, 3, "rubi"));
            if (_world.Player == null) return;
            void Spawn(float x, float z, float yaw, EnemyTier tier, int weapon, WeaponClass kind)
            {
                var goblin = GoblinCamp.Spawn(transform, Spot(x, z, 0.05f), RuinSites.Yaw + yaw, _world.Player.transform, _world.Player.World.Promote(tier), weapon, kind);
                goblin.Group = 41;
                Goblins.Add(goblin);
            }
            Spawn(2.6f, -8.2f, -115f, EnemyTier.Blue, 2, WeaponClass.OneHanded);
            Spawn(-2.1f, -8.6f, 105f, EnemyTier.Red, 1, WeaponClass.OneHanded);
            Spawn(0.2f, -12.4f, 0f, EnemyTier.Blue, 1, WeaponClass.Spear);
            Spawn(-1.2f, 8.4f, 20f, EnemyTier.Red, 1, WeaponClass.OneHanded);
            Spawn(2.2f, -17.2f, 0f, EnemyTier.Red, 1, WeaponClass.Bow);
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var away = Vector3.Distance(cam.transform.position, transform.position);
            var near = away < (_near == true ? 150f : 142f);
            if (near != _near)
            {
                _near = near;
                foreach (var renderer in _small) renderer.forceRenderingOff = !near;
            }
            for (var i = 0; i < _torches.Count; i++)
            {
                var reach = Mathf.InverseLerp(64f, 44f, away);
                _torches[i].enabled = reach > 0.01f;
                if (_torches[i].enabled) _torches[i].intensity = reach * (1.25f + 0.14f * Mathf.Sin(Time.time * 7.1f + i * 2.4f) + 0.09f * Mathf.Sin(Time.time * 12.3f + i));
            }
        }
    }

    /// <summary>A cracked bell of the Order. Struck, it tells what the place remembers of the Night of the Rapyta.</summary>
    internal sealed class EchoBell : Interactable
    {
        internal int Rung { get; private set; }
        /// <summary>Raised with the sight that ringing it counts as.</summary>
        internal static event System.Action<string> Tolled;
        internal string Title = "Sino rachado", Sight = QuestCatalog.Bell, Verb = "Tocar o sino rachado";
        /// <summary>What the place remembers now, page by page.</summary>
        internal System.Func<string[]> Remembers = () => Story.CourtMemory;
        private string[] _memory = System.Array.Empty<string>();
        private AudioSource _voice;
        private PlayerCharacter _listener;
        private float _wait;
        private int _line;

        private void Awake()
        {
            Range = 2.6f;
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0.8f;
            _voice.minDistance = 6f;
            _voice.maxDistance = 160f;
            _voice.volume = 0.55f;
        }

        public override string Prompt => Verb;

        public override void Interact(PlayerCharacter player)
        {
            if (_voice.clip == null) _voice.clip = Toll();
            _voice.Play();
            Rung++;
            _memory = Remembers();
            _listener = player;
            _line = 0;
            _wait = 0.4f;
            Tolled?.Invoke(Sight);
        }

        private void Update()
        {
            if (_line >= _memory.Length || _listener == null) return;
            _wait -= Time.deltaTime;
            if (_wait > 0f) return;
            // Walking away leaves the memory behind.
            if ((_listener.transform.position - transform.position).sqrMagnitude > 14f * 14f) { _line = _memory.Length; return; }
            var words = Heroes.Fit(_memory[_line++]);
            _listener.Tell(Title, words);
            _wait = Mathf.Max(5.2f, 2.2f + words.Length * 0.052f);
        }

        /// <summary>A big bronze voice: hum, prime, minor third and fifth, with the buzz of the crack at the stroke.</summary>
        private static AudioClip Toll()
        {
            const int rate = 24000;
            var data = new float[rate * 6];
            var partials = new[] { (0.5f, 0.55f, 0.42f), (1f, 0.62f, 0.72f), (1.004f, 0.40f, 0.70f), (1.19f, 0.46f, 0.95f), (1.5f, 0.26f, 1.3f), (2.0f, 0.40f, 1.5f), (2.67f, 0.20f, 2.6f), (4.1f, 0.12f, 4.5f) };
            var noise = new System.Random(7);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / rate;
                var sum = 0f;
                foreach (var (ratio, level, fall) in partials) sum += level * Mathf.Sin(2f * Mathf.PI * 146.8f * ratio * t) * Mathf.Exp(-fall * t);
                var buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 293.6f * t)) * 0.10f * Mathf.Exp(-5f * t) + ((float)noise.NextDouble() - 0.5f) * 0.5f * Mathf.Exp(-60f * t);
                data[i] = (sum * 0.26f + buzz) * Mathf.Clamp01(t * 260f) * Mathf.Clamp01((6f - t) * 2f);
            }
            var clip = AudioClip.Create("Sino caído", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
