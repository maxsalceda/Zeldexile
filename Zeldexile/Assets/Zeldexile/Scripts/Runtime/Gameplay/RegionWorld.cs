using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Region;
using Zeldexile.World.Underwater;
using Debug = UnityEngine.Debug;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Builds an open-world region from its data (Resources/World/Regions/{RegionId}.json) when the scene starts:
    /// relief, lake and streams, graded paths, bridges, scattered nature, grass, fruit and branches to collect, a camp
    /// at the entrance, the horizon and the region limits; then the player at the entrance. Everything is seeded, so
    /// every run builds the same valley. The island prototype keeps its own world (PrototypeWorld).
    /// </summary>
    public sealed class RegionWorld : MonoBehaviour
    {
        public string RegionId = "vale_inicial";

        public static RegionWorld Current { get; private set; }

        public WorldGrid Grid { get; private set; }
        public WorldAtlas Atlas { get; private set; }
        public RegionData Data { get; private set; }
        public RegionTerrain Terrain { get; private set; }
        public HeightField Field { get; private set; }
        public List<ScatterInstance> Scatter { get; private set; }
        public Scatterer Scatterer { get; private set; }
        /// <summary>What lies under the lake; null in a region without one.</summary>
        public LakeBed LakeBed { get; private set; }
        public InstancedNature Nature { get; private set; }
        public StreamedGrass Grass { get; private set; }
        public RegionWaterBuilder.Result Water { get; private set; }
        public List<BridgeBuilder.Built> Bridges { get; private set; }
        public PlayerCharacter Player { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public Vector3 Origin { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        /// <summary>Build time of each stage, for the performance report.</summary>
        public readonly List<(string stage, long ms)> Timings = new List<(string, long)>();
        // Thin occluders with a traveller cutout in the material. Their collision
        // with the hero, projectiles and the camera near plane remains enabled.
        internal readonly HashSet<Collider> CameraCutouts = new();
        public int ColliderCount { get; private set; }
        public int PickupCount { get; private set; }
        /// <summary>Keeps this journey; null without a hero.</summary>
        internal JourneyKeeper Journey { get; private set; }

        private Transform _root;
        private Transform _terrain;
        /// <summary>Where trunks, boulders and bushes meet the ground (baked contact shade).</summary>
        private readonly List<RegionTerrainBuilder.ContactSpot> _contacts = new List<RegionTerrainBuilder.ContactSpot>();
        private readonly Dictionary<string, InstancedNature.Kind> _kinds = new Dictionary<string, InstancedNature.Kind>();
        private Stopwatch _clock;

        private void Awake()
        {
            Current = this;
            _clock = Stopwatch.StartNew();
            _root = new GameObject("Região").transform;
            Buildings.Begin(RegionId);

            Grid = new WorldGrid();
            Atlas = RegionLibrary.LoadAtlas(Grid);
            Data = Atlas.Find(RegionId) ?? RegionLibrary.Load(RegionId);
            Origin = new Vector3(Data.originX, Data.lakeLevel, Data.originZ);
            Terrain = new RegionTerrain(Data);
            Field = new HeightField(Terrain);
            RegionTerrainBuilder.SeatBridges(Terrain, Field);
            var cave = CaveWorld.Open(this, _root);
            // The ground is settled: the roads are worked out aside while the hero and the terrain are raised.
            var roads = PathRibbonBuilder.Begin(Terrain, Field);
            Mark("relevo");

            SpawnPoint = WorldAt(Data.spawn.u, Data.spawn.v, 0.15f);
            BuildPlayer();
            // Before the creatures: how strong they are depends on how many the hero has already defeated.
            var journey = JourneyKeeper.Take();
            if (journey != null && Player != null)
            {
                Player.Restore(journey.hero);
                _picked.UnionWith(journey.gathered);
            }
            Mark("jogador");

            var groundShader = Shader.Find("Zeldexile/Terrain");
            var ground = groundShader != null ? RegionAssets.Own(_root.gameObject, new Material(groundShader)) : Palette.Solid(Color.white);
            _terrain = RegionTerrainBuilder.Build(_root, Field, Grid, ground);
            // The paths share the ground's shader, so their faded edges match the meadow beside them.
            PathRibbonBuilder.Build(_root, Terrain, Field, ground, roads);
            if (cave != null) cave.Build();
            _root.gameObject.AddComponent<Indoors>();
            Mark("terreno e trilhas");
            Water = RegionWaterBuilder.Build(_root, Terrain, Field);
            if (Water.LakeVolume != null)
            {
                Water.LakeVolume.FollowWaves(Water.LakeSurface, 3f);
                LakeReflection.Attach(Water.LakeSurface);
            }
            Mark("água");

            Nature = new GameObject("Natureza instanciada").AddComponent<InstancedNature>();
            Nature.transform.SetParent(_root, false);
            Bridges = BridgeBuilder.Build(_root, Terrain, Field, Nature, Kind);
            Mark("pontes");

            BuildScatter();
            LakeGarden.Build(this);
            LakeBed = LakeBed.Build(this, _root);
            LakeLife.Build(this, _root);
            CliffGarden.Build(this);
            Mark("vegetação e rochas");
            BuildLandmarks();
            SundialRuins.Build(this, _root);
            BuildCamp();
            GoblinCamp.Prepare(this);
            LooseProps.Begin(this, _root);
            Wayside.Build(this, _root);
            Houses = Buildings.Build(this, _root);
            Ruins = SevenBells.Build(this, _root);
            RegionTerrainBuilder.ShadeContacts(_terrain, Field, _contacts);
            Mark("marcos");

            Grass = new GameObject("Grama").AddComponent<StreamedGrass>();
            Grass.transform.SetParent(_root, false);
            Grass.Player = Player != null ? Player.transform : null;
            Grass.Setup(Field, Data.seed);
            Grass.SetContacts(_contacts);
            FarScenery.Build(_root, Field, Nature, new[] { Kind("arvore_copa_0_lod"), Kind("arvore_copa_1_lod"), Kind("cipreste_0_lod") });
            BuildFootprints();
            _root.gameObject.AddComponent<ValleySwifts>().Home = SpawnPoint + new Vector3(-16, 15, 74);
            ValleyBirds.Build(this, _root);
            var swarms = new GameObject("Borboletas e vaga-lumes").AddComponent<MeadowSwarms>();
            swarms.transform.SetParent(_root, false);
            swarms.World = this;
            BuildLimits();
            GoblinCamp.Build(this, _root);
            BugioTroop.Build(this, _root);
            GelecaPools.Build(this, _root);
            MapinguariLair.Build(this, _root);
            if (cave != null) cave.Populate();
            if (Ruins != null) Ruins.Populate();
            Cave = cave;
            Combat.AndiraSwarm.Build(this, _root);
            Village = World.Village.VillageLife.Build(this, _root);
            Mark("moradores");
            var lamps = _root.GetComponentsInChildren<Light>(true);
            foreach (var lamp in lamps)
                if (lamp.type == LightType.Point) Nature.KeepLit(lamp.transform.position, lamp.range);
            _root.gameObject.AddComponent<NearLights>().Watch(lamps);
            Mark("horizonte e limites");
            Journey = JourneyKeeper.Attach(this, _root, journey);
            _sky = World.Atmosphere.AtmosphereController.Current;
            if (_sky != null) _sky.BloodMoonRose += Regrow;
            if (journey != null) Mark("jornada");
            // The first frame chooses its plants before the camera takes its place: from the origin it would show a bare valley.
            var lens = Camera.main;
            if (lens != null && Player != null)
            {
                var hero = Player.transform;
                lens.transform.SetPositionAndRotation(hero.position - hero.forward * 4f + Vector3.up * 1.9f, hero.rotation);
            }

            Debug.Log($"Exzel: região '{Data.id}' pronta em {_clock.ElapsedMilliseconds} ms — {Nature.InstanceCount} objetos instanciados, {ColliderCount} colisores, {PickupCount} coletáveis.");
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_sky != null) _sky.BloodMoonRose -= Regrow;
        }

        private void Mark(string stage)
        {
            Timings.Add((stage, _clock.ElapsedMilliseconds));
        }

        /// <summary>Characters leave prints on the dirt of the paths and on beach sand; the hero is the first.</summary>
        private void BuildFootprints()
        {
            var trail = new GameObject("Pegadas").AddComponent<FootprintTrail>();
            trail.transform.SetParent(_root, false);
            trail.Soft = SoftGround;
            if (Player == null) return;
            var maker = Player.gameObject.AddComponent<FootprintMaker>();
            if (Motor != null) maker.Grounded = () => Motor.IsGrounded;
        }

        /// <summary>Soft ground at a world point (path earth or dry sand), its surface height and normal.</summary>
        public bool SoftGround(Vector3 world, out float y, out Vector3 normal)
        {
            var u = world.x - Origin.x;
            var v = world.z - Origin.z;
            y = world.y;
            normal = Vector3.up;
            if (!Field.Contains(u, v)) return false;
            ref var s = ref Field.Nearest(u, v);
            if (s.Water != WaterKind.None) return false;
            var path = s.Path > 0.3f;
            var sand = s.Beach > 0.5f && s.LakeDistance > 0.5f && s.LakeDistance < 14f;
            if (!path && !sand) return false;
            // On a road the print follows the wheel beds and the crown.
            y = Origin.y + Field.Height(u, v);
            normal = path ? GroundNormal(u, v, 0.13f) : GroundNormal(u, v);
            return true;
        }

        /// <summary>World position of a region spot, on the ground, plus a lift.</summary>
        public Vector3 WorldAt(float u, float v, float lift = 0f) => Origin + new Vector3(u, Field.Height(u, v) + lift, v);

        /// <summary>
        /// Engine position of written coordinates (see Cds). Without an altitude, the highest surface there: ground,
        /// deck, rock or water. False outside the built regions.
        /// </summary>
        public bool TryPlace(Cds cds, out Vector3 point)
        {
            point = new Vector3(WorldCoords.EngineX(cds), 0f, WorldCoords.EngineZ(cds));
            float u = point.x - Origin.x, v = point.z - Origin.z;
            if (!Field.Contains(u, v)) return false;
            var ground = Origin.y + Field.Height(u, v);
            if (cds.Z.HasValue)
            {
                point.y = WorldCoords.EngineY(cds.Z.Value);
                return true;
            }

            point.y = ground;
            foreach (var hit in Physics.RaycastAll(new Vector3(point.x, ground + 400f, point.z), Vector3.down, 401f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!(hit.collider is CharacterController) && hit.collider.attachedRigidbody == null) point.y = Mathf.Max(point.y, hit.point.y);
            var water = WaterVolume.At(new Vector3(point.x, point.y + 0.3f, point.z));
            if (water != null) point.y = Mathf.Max(point.y, water.SurfaceY);
            return true;
        }

        /// <summary>World height of the bare ground at an engine position.</summary>
        public float GroundY(Vector3 p) => Origin.y + Field.Height(p.x - Origin.x, p.z - Origin.z);

        // ---------------------------------------------------------------- player

        private void BuildPlayer()
        {
            var host = new GameObject("Zeldexile");
            host.SetActive(false);
            var world = host.AddComponent<PrototypeWorld>();
            world.PlayerOnly = true;
            world.SpawnPoint = SpawnPoint;
            host.SetActive(true);
            Player = world.Player;
            if (Player == null) return;
            Player.transform.rotation = Quaternion.Euler(0f, Data.spawn.yaw, 0f);
            Motor = Player.GetComponent<PlayerMotor>();
            // Altitude counts from the meadows (8 m above the lake), cooling about 7 °C up to the summit.
            var climate = Player.GetComponent<PlayerClimate>();
            if (climate != null)
            {
                climate.AltitudeReference = Data.lakeLevel + Data.relief.baseHeight;
                climate.LapseScale = 0.12f;
            }

            if (world.Atmosphere != null) world.Atmosphere.FogDistanceScale = 3.4f;
            var cam = Camera.main;
            if (cam != null) cam.farClipPlane = 3000f;
        }

        // ---------------------------------------------------------------- nature

        /// <summary>The instanced kind for a model of Resources/Models/Nature (cached).</summary>
        public InstancedNature.Kind Kind(string model)
        {
            if (_kinds.TryGetValue(model, out var kind)) return kind;
            kind = new InstancedNature.Kind { Name = model, Near = NatureMeshes.Get(model) };
            var lod = model.EndsWith("_lod");
            if (!lod) kind.Far = NatureMeshes.Get(model + "_lod");
            var family = model.Split('_')[0];
            switch (family)
            {
                case "arvore":
                case "cipreste":
                case "laranjeira":
                case "pereira":
                    kind.LodDistance = 150f;
                    kind.DrawDistance = 3000f;
                    kind.OutlineDistance = 110f;
                    if (!lod)
                    {
                        kind.Mid = NatureMeshes.Get(model + "_meio");
                        kind.Close = NatureMeshes.Get(model + "_perto");
                    }
                    kind.Horizon = NatureMeshes.Get((lod ? model.Substring(0, model.Length - 4) : model) + "_longe");
                    kind.Painted = !lod;
                    break;
                case "arbusto":
                    kind.Mid = NatureMeshes.Get(model + "_meio");
                    kind.Close = NatureMeshes.Get(model + "_perto");
                    kind.CloseDistance = 11f;
                    kind.MidDistance = 30f;
                    kind.Painted = true;
                    kind.LodDistance = 90f;
                    kind.DrawDistance = 380f;
                    kind.OutlineDistance = 60f;
                    break;
                case "rocha":
                    kind.LodDistance = model.StartsWith("rocha_grande") ? 140f : 70f;
                    kind.DrawDistance = model.StartsWith("rocha_grande") ? 2000f : 450f;
                    kind.OutlineDistance = model.StartsWith("rocha_grande") ? 160f : 70f;
                    kind.WindStrength = 0f;
                    break;
                case "tronco":
                case "toco":
                    kind.DrawDistance = 380f;
                    kind.OutlineDistance = 70f;
                    kind.WindStrength = 0f;
                    break;
                case "ponte":
                    kind.DrawDistance = 1200f;
                    kind.OutlineDistance = 90f;
                    kind.WindStrength = 0f;
                    break;
                case "seixo":
                    kind.DrawDistance = 90f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    kind.WindStrength = 0f;
                    break;
                case "raiz":
                    kind.Painted = true;
                    kind.DrawDistance = 65f;
                    kind.Outline = false;
                    kind.WindStrength = 0f;
                    break;
                case "galho":
                case "folhas":
                case "cogumelos":
                    kind.DrawDistance = model == "folhas_cobre" || model == "cogumelos_mel" ? 45f : 80f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    kind.WindStrength = 0f;
                    break;
                case "junco":
                    kind.DrawDistance = 140f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    break;
                case "samambaia":
                    kind.LodDistance = 29f;
                    kind.DrawDistance = 90f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    break;
                default: // flores
                    kind.DrawDistance = 90f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    break;
            }

            // The code-built trees read as soft masses: no contour, like the trees of anime open worlds.
            // Rocks drop it too: like the dressed stone of the ruins, their faces and grain carry the form.
            if (family == "arvore" || family == "laranjeira" || family == "pereira" || family == "cipreste" || family == "arbusto" ||
                family == "rocha") kind.Outline = false;

            if (lod)
            {
                kind.Outline = false;
                kind.DrawDistance = 3000f;
                // Groves of the horizon start from the far version and have only the last step left.
                kind.Far = kind.Near;
                kind.LodDistance = 0f;
            }

            _kinds[model] = kind;
            return Nature.AddKind(kind);
        }

        private static string ModelOf(string layer, int variant)
        {
            switch (layer)
            {
                case ScatterCatalog.Stump: return "toco";
                case ScatterCatalog.FlowerWhite: return "flor_branca_" + variant;
                case ScatterCatalog.FlowerYellow: return "flor_amarela_" + variant;
                case ScatterCatalog.Boulder: return "rocha_grande_" + variant;
                default: return layer + "_" + variant;
            }
        }

        private void BuildScatter()
        {
            var layers = ScatterCatalog.Default();
            Scatterer = new Scatterer(Terrain, Field, layers, Scatterer.ReservesOf(Data));
            Scatter = Scatterer.Run();

            var colliders = new GameObject("Colisões").transform;
            colliders.SetParent(_root, false);
            var pickups = new GameObject("Coletáveis").transform;
            pickups.SetParent(_root, false);
            var orange = MaterialCatalog.Find("laranja_vale");
            var pear = MaterialCatalog.Find("pera_dourada");
            var wood = MaterialCatalog.Find("lenha");

            foreach (var inst in Scatter)
            {
                var layer = layers[inst.Layer].Id;
                var model = ModelOf(layer, inst.Variant);
                var position = Origin + new Vector3(inst.U, inst.H - inst.Sink, inst.V);
                if (layer == ScatterCatalog.Boulder || layer == ScatterCatalog.Rock)
                {
                    // A vertical offset barely seats a block on a high cliff.
                    // Sink the mesh and its collider into the same rock face.
                    var face = GroundNormal(inst.U, inst.V);
                    // On a wall nothing holds a loose block.
                    if (face.y < 0.5f) continue;
                    position -= face * (inst.Scale * 0.4f * Mathf.InverseLerp(0.69f, 0.22f, face.y));
                }
                var rotation = Orientation(layer, inst);
                var id = Scatterer.IdOf(inst);
                var hash = RegionMath.Hash01(Data.seed, RegionMath.HashString(layer), inst.CellU, inst.CellV);

                // Nothing lies about without a use: a few of these places hold firewood to gather, the others stay clean.
                if (layer == ScatterCatalog.Branch)
                {
                    if (hash < 0.12f && wood != null) SpawnPickup(pickups, id, wood, position + Vector3.up * 0.02f, rotation);
                    continue;
                }

                var kind = Kind(model);
                if (kind.Near == null) continue;
                Nature.Add(kind, Matrix4x4.TRS(position, rotation, Vector3.one * inst.Scale), RadiusOf(layer) * inst.Scale);
                AddCollider(colliders, layer, inst, id, position, rotation, kind);
                if (layer == ScatterCatalog.BroadTree) ForestFloor.UnderTree(this, inst, false);
                else if (layer == ScatterCatalog.OrangeTree || layer == ScatterCatalog.PearTree)
                    ForestFloor.UnderTree(this, inst, true);
                var contact = ContactOf(layer);
                if (contact.x > 0f)
                    _contacts.Add(new RegionTerrainBuilder.ContactSpot { U = inst.U, V = inst.V, Radius = contact.x * inst.Scale, Strength = contact.y });

                // Ripe fruit fallen under some orchard trees.
                if ((layer == ScatterCatalog.OrangeTree || layer == ScatterCatalog.PearTree) && hash < 0.3f)
                {
                    var count = hash < 0.1f ? 2 : 1;
                    for (var k = 0; k < count; k++)
                    {
                        var a = RegionMath.Hash01(Data.seed, 31, inst.CellU, inst.CellV + k) * Mathf.PI * 2f;
                        var r = 1.1f + RegionMath.Hash01(Data.seed, 37, inst.CellU, inst.CellV + k) * 1.6f;
                        var u = inst.U + Mathf.Cos(a) * r;
                        var v = inst.V + Mathf.Sin(a) * r;
                        var isOrange = layer == ScatterCatalog.OrangeTree;
                        SpawnPickup(pickups, $"{id}/fruta{k}", isOrange ? orange : pear,
                            WorldAt(u, v, -0.012f), Quaternion.Euler(0f, a * 57f, 0f));
                    }
                }
            }
        }

        private Quaternion Orientation(string layer, ScatterInstance inst)
        {
            var yaw = Quaternion.Euler(0f, inst.Yaw, 0f);
            if (layer == ScatterCatalog.Fern)
                return Quaternion.FromToRotation(Vector3.up, GroundNormal(inst.U, inst.V)) * yaw;
            if (layer == ScatterCatalog.Log || layer == ScatterCatalog.Branch || layer == ScatterCatalog.Rock ||
                layer == ScatterCatalog.Boulder || layer == ScatterCatalog.Pebble)
            {
                // Lie along the ground (rocks only partly), then lean a little.
                var normal = GroundNormal(inst.U, inst.V);
                var follow = layer == ScatterCatalog.Log || layer == ScatterCatalog.Branch ? 1f : 0.5f;
                var align = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), follow);
                return align * yaw * Quaternion.Euler(inst.Tilt, 0f, inst.Tilt * 0.5f);
            }

            return yaw;
        }

        /// <summary>Ground worn by whoever lives there: darker earth and short grass. Only before the terrain is shaded.</summary>
        internal void AddContact(float u, float v, float radius, float strength) =>
            _contacts.Add(new RegionTerrainBuilder.ContactSpot { U = u, V = v, Radius = radius, Strength = strength });

        internal CaveWorld Cave { get; private set; }
        internal List<House> Houses { get; private set; }
        internal SevenBells Ruins { get; private set; }
        /// <summary>The people of the valley; null in regions without villagers.</summary>
        internal World.Village.VillageLife Village { get; private set; }

        public Vector3 GroundNormal(float u, float v, float e = 0.8f)
        {
            var dx = (Field.Height(u + e, v) - Field.Height(u - e, v)) / (2f * e);
            var dz = (Field.Height(u, v + e) - Field.Height(u, v - e)) / (2f * e);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>Reach (m, at scale 1) and strength of the contact shade a layer leaves on the ground; 0 = none.</summary>
        private static Vector2 ContactOf(string layer)
        {
            switch (layer)
            {
                case ScatterCatalog.BroadTree: return new Vector2(2.8f, 0.5f);
                case ScatterCatalog.Cypress: return new Vector2(1.8f, 0.45f);
                case ScatterCatalog.OrangeTree:
                case ScatterCatalog.PearTree: return new Vector2(1.8f, 0.45f);
                case ScatterCatalog.Boulder: return new Vector2(2.6f, 0.5f);
                case ScatterCatalog.Bush: return new Vector2(1.5f, 0.4f);
                default: return Vector2.zero;
            }
        }

        private static float RadiusOf(string layer)
        {
            switch (layer)
            {
                case ScatterCatalog.BroadTree: return 8.5f;
                case ScatterCatalog.Cypress: return 6.5f;
                case ScatterCatalog.OrangeTree:
                case ScatterCatalog.PearTree: return 4.2f;
                case ScatterCatalog.Boulder: return 1.2f;
                case ScatterCatalog.Log: return 3f;
                case ScatterCatalog.Reed: return 1f;
                default: return 1.2f;
            }
        }

        private void AddCollider(Transform parent, string layer, ScatterInstance inst, string id, Vector3 position, Quaternion rotation, InstancedNature.Kind kind)
        {
            GameObject go = null;
            switch (layer)
            {
                case ScatterCatalog.BroadTree:
                case ScatterCatalog.Cypress:
                case ScatterCatalog.OrangeTree:
                case ScatterCatalog.PearTree:
                {
                    // Trunk only: the crown stays open to the camera and to gliding.
                    var radius = layer == ScatterCatalog.BroadTree ? new[] { 0.42f, 0.5f, 0.62f }[inst.Variant % 3]
                        : layer == ScatterCatalog.Cypress ? 0.2f : new[] { 0.14f, 0.21f, 0.23f, 0.2f }[inst.Variant % 4];
                    go = new GameObject(id);
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = radius * inst.Scale;
                    CameraCutouts.Add(cap);
                    ForestFloor.Roots(this, position, cap.radius, inst.Yaw * Mathf.Deg2Rad);
                    cap.height = (layer == ScatterCatalog.BroadTree ? 5f : 2.6f) * inst.Scale;
                    cap.center = Vector3.up * cap.height * 0.5f;
                    break;
                }
                case ScatterCatalog.Boulder:
                case ScatterCatalog.Rock:
                    go = new GameObject(id);
                    go.AddComponent<MeshCollider>().sharedMesh = kind.Near;
                    break;
                case ScatterCatalog.Log:
                {
                    go = new GameObject(id);
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.direction = 0;
                    cap.radius = (inst.Variant == 0 ? 0.28f : 0.36f) * inst.Scale;
                    cap.height = (inst.Variant == 0 ? 4.2f : 5.6f) * inst.Scale;
                    cap.center = new Vector3(0f, cap.radius * 0.85f, 0f);
                    break;
                }
                case ScatterCatalog.Stump:
                {
                    go = new GameObject(id);
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = 0.4f * inst.Scale;
                    cap.height = 0.9f * inst.Scale;
                    cap.center = Vector3.up * 0.3f * inst.Scale;
                    break;
                }
            }

            if (go == null) return;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            if (layer == ScatterCatalog.Boulder || layer == ScatterCatalog.Rock) go.transform.localScale = Vector3.one * inst.Scale;
            go.isStatic = true;
            ColliderCount++;
        }

        /// <summary>A collectable with a Blender model as its look. Far ones stop drawing (LOD cull).</summary>
        internal void SpawnPickup(Transform parent, string id, MaterialDefinition material, Vector3 position, Quaternion rotation)
        {
            if (material == null) return;
            var harvest = new Harvest { Id = id, Parent = parent, Material = material, Position = position, Rotation = rotation };
            _harvest.Add(harvest);
            if (!_picked.Contains(id)) Ripen(harvest);

            // Short grass and a patch of earth under the harvest. Keep the
            // original scatter and the orchard's saved object identities.
            var local = position - Origin;
            _contacts.Add(new RegionTerrainBuilder.ContactSpot
            {
                U = local.x, V = local.z, Radius = material.Category == MaterialCategory.Wood ? 0.95f : 0.84f,
                Strength = 0.06f
            });
            PickupCount++;
        }

        /// <summary>A fruit or a branch the valley itself puts on the ground, always in the same place.</summary>
        private sealed class Harvest
        {
            public string Id;
            public Transform Parent;
            public MaterialDefinition Material;
            public Vector3 Position;
            public Quaternion Rotation;
            public MaterialPickup Pickup;
            public bool Picked => Pickup == null || Pickup.Taken;
        }

        private readonly List<Harvest> _harvest = new List<Harvest>();
        /// <summary>Taken before the journey was saved: these are not born with the region.</summary>
        private readonly HashSet<string> _picked = new HashSet<string>();
        private World.Atmosphere.AtmosphereController _sky;

        /// <summary>Fruit and firewood the hero already took.</summary>
        internal IEnumerable<string> Gathered()
        {
            foreach (var h in _harvest) if (h.Picked) yield return h.Id;
        }

        internal bool IsHarvest(MaterialPickup pickup) => _grown.Contains(pickup);
        private readonly HashSet<MaterialPickup> _grown = new HashSet<MaterialPickup>();

        /// <summary>The Blood Moon brings everything back, also what the valley gives.</summary>
        private void Regrow()
        {
            _grown.RemoveWhere(p => p == null);
            foreach (var h in _harvest) if (h.Picked) Ripen(h);
        }

        private void Ripen(Harvest h)
        {
            var pickup = h.Pickup = MaterialPickup.Create(h.Material, h.Position);
            _grown.Add(pickup);
            pickup.name = h.Id;
            pickup.transform.SetParent(h.Parent, true);
            var look = GatheredGoods.Build(pickup.transform, h.Material);
            look.localRotation = h.Rotation;
            var lod = pickup.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.02f, look.GetComponentsInChildren<Renderer>()) });
            lod.size = 2f;
        }

        // ---------------------------------------------------------------- landmarks and camp

        private void BuildLandmarks()
        {
            foreach (var poi in Data.pois)
            {
                if (poi.kind != "arvore_ancia") continue;
                var p = WorldAt(poi.u, poi.v);
                // The face looks down the path that climbs to it, toward the entrance of the valley.
                var arrival = WorldAt(Data.spawn.u, Data.spawn.v) - p;
                foreach (var path in Data.paths)
                    if (path.id == "acesso_" + poi.id && path.points.Length > 1)
                    {
                        var a = path.points[0];
                        var z = path.points[path.points.Length - 1];
                        var first = (new Vector2(a.u, a.v) - new Vector2(poi.u, poi.v)).sqrMagnitude < (new Vector2(z.u, z.v) - new Vector2(poi.u, poi.v)).sqrMagnitude;
                        arrival = first ? WorldAt(a.u, a.v) - p : WorldAt(z.u, z.v) - p;
                    }
                AncientTree.Plant(_root, Nature, p, arrival, (x, z) => Field.Contains(x - Origin.x, z - Origin.z) ? Field.WorldY(x - Origin.x, z - Origin.z) : p.y);
                ColliderCount++;
                // Earth worn bare at the foot, and the deep shade of the parasol over the meadow.
                _contacts.Add(new RegionTerrainBuilder.ContactSpot { U = poi.u, V = poi.v, Radius = 11f, Strength = 0.45f });
                _contacts.Add(new RegionTerrainBuilder.ContactSpot { U = poi.u, V = poi.v, Radius = 40f, Strength = 0.22f });
                var wood = MaterialCatalog.Find("lenha");
                for (var k = 0; k < 5; k++)
                {
                    var a = k * 1.3f + 0.4f;
                    var r = 13f + k * 2.3f;
                    SpawnPickup(_root, $"{Data.id}/{poi.id}/galho{k}", wood, WorldAt(poi.u + Mathf.Cos(a) * r, poi.v + Mathf.Sin(a) * r, 0.02f), Quaternion.Euler(0f, k * 77f, 0f));
                }
            }
        }

        /// <summary>Campfire with a cooking pot beside the entrance path, two logs to sit on.</summary>
        private void BuildCamp()
        {
            var u = Data.spawn.u + 7f;
            var v = Data.spawn.v + 6f;
            var fireBase = WorldAt(u, v);
            var fire = new GameObject("Fogueira da entrada");
            fire.transform.SetParent(_root, false);
            fire.transform.position = fireBase;
            var trigger = fire.AddComponent<SphereCollider>();
            trigger.radius = 1.2f;
            trigger.isTrigger = true;
            fire.AddComponent<Campfire>();
            ColliderCount += CampfireLook.Build(fire.transform, this);
            fire.AddComponent<CookingPot>().Range = 2.8f;

            foreach (var (du, dv, yaw) in CampfireLook.Seats)
            {
                var p = WorldAt(u + du, v + dv, -0.05f);
                var r = Quaternion.Euler(0f, yaw, 0f);
                var seat = new GameObject("Assento").AddComponent<CapsuleCollider>();
                seat.transform.SetParent(_root, false);
                seat.transform.SetPositionAndRotation(p, r);
                seat.direction = 0;
                seat.radius = 0.16f;
                seat.height = 2.3f;
                seat.center = Vector3.up * 0.14f;
                ColliderCount++;
            }
        }

        // ---------------------------------------------------------------- limits and effects

        private void BuildLimits()
        {
            var limits = new GameObject("Limites da região").transform;
            limits.SetParent(_root, false);
            const float height = 600f;
            const float thick = 4f;
            var sizeU = Data.sizeU;
            var sizeV = Data.sizeV;
            Wall(limits, new Vector3(sizeU / 2f, 0f, -thick / 2f), new Vector3(sizeU + 2 * thick, height, thick));
            Wall(limits, new Vector3(sizeU / 2f, 0f, sizeV + thick / 2f), new Vector3(sizeU + 2 * thick, height, thick));
            Wall(limits, new Vector3(-thick / 2f, 0f, sizeV / 2f), new Vector3(thick, height, sizeV + 2 * thick));
            Wall(limits, new Vector3(sizeU + thick / 2f, 0f, sizeV / 2f), new Vector3(thick, height, sizeV + 2 * thick));
            var guard = limits.gameObject.AddComponent<RegionLimits>();
            guard.World = this;
        }

        private void Wall(Transform parent, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Limite");
            go.transform.SetParent(parent, false);
            go.transform.position = Origin + center + Vector3.up * (size.y / 2f - 120f);
            go.AddComponent<BoxCollider>().size = size;
            ColliderCount++;
        }

        /// <summary>Renders a capture camera with the instanced props and grass included.</summary>
        public void RenderFor(Camera cam)
        {
            if (Nature != null) Nature.Draw(cam, true);
            if (Grass != null)
            {
                Grass.Refresh(cam.transform.position);
                Grass.Draw(cam, true);
            }

            cam.Render();
        }
    }
}
