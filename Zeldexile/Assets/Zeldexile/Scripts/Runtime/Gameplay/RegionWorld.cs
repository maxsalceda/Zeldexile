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
    public sealed partial class RegionWorld : MonoBehaviour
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
        internal HashSet<Collider> CameraCutouts { get; private set; } = new();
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
            if (IsGuest)
            {
                BuildAsGuest();
                return;
            }

            Current = this;
            Enlist();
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
            var guests = PrepareGuests();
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
                LakeReflection.Attach(Water.LakeSurface, this);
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
            Dormideira.Build(this, _root);
            HiddenOutfit.Build(this, _root);
            StoneSword.Build(this, _root);
            NightOffering.Build(this, _root);
            RegionTerrainBuilder.ShadeContacts(_terrain, Field, _contacts);
            Mark("marcos");

            Grass = new GameObject("Grama").AddComponent<StreamedGrass>();
            Grass.transform.SetParent(_root, false);
            Grass.Player = Player != null ? Player.transform : null;
            Grass.Setup(Field, Data.seed);
            Grass.SetContacts(_contacts);
            Grass.gameObject.AddComponent<WalkersInGrass>();
            World.Atmosphere.AirMotes.Create(_root);
            FarScenery.Build(_root, Field, Nature, new[] { Kind("arvore_copa_0_lod"), Kind("arvore_copa_1_lod"), Kind("cipreste_0_lod") }, GuestLands());
            BuildFootprints();
            _root.gameObject.AddComponent<ValleySwifts>().Home = SpawnPoint + new Vector3(-16, 15, 74);
            ValleyBirds.Build(this, _root);
            var swarms = new GameObject("Borboletas e vaga-lumes").AddComponent<MeadowSwarms>();
            swarms.transform.SetParent(_root, false);
            swarms.World = this;
            GoblinCamp.Build(this, _root);
            BugioTroop.Build(this, _root);
            GelecaPools.Build(this, _root);
            FlamirubuFlock.Build(this, _root);
            CorralHerd.Build(this, _root);
            MapinguariLair.Build(this, _root);
            if (cave != null) cave.Populate();
            if (Ruins != null) Ruins.Populate();
            Cave = cave;
            Combat.AndiraSwarm.Build(this, _root);
            Village = World.Village.VillageLife.Build(this, _root);
            CampDog.Build(this, _root);
            Mark("moradores");
            var nearest = _root.gameObject.AddComponent<NearLights>();
            nearest.Watch(Lamps());
            Mark("horizonte e limites");
            // Before the journey: whoever saved on the other side needs ground there to wake up on.
            OpenGuests(guests, nearest, journey);
            BuildLimits();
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

            Debug.Log($"Exzel: região '{Data.id}' pronta em {_clock.ElapsedMilliseconds} ms — {Nature.InstanceCount} objetos instanciados, {ColliderCount} colisores, {PickupCount} coletáveis. {Stages()}");
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Delist();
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
            trail.Soft = (Vector3 at, out float y, out Vector3 normal) => At(at).SoftGround(at, out y, out normal);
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
            // Of the sea every bit of sand takes a print, wet or dry, up to the dune.
            var sand = s.Beach > 0.5f && s.LakeDistance > 0.5f && s.LakeDistance < 14f || s.Sand > 0.45f && s.LakeDistance > 0f;
            if (!path && !sand) return false;
            // On a road the print follows the wheel beds and the crown.
            y = Origin.y + Field.Height(u, v);
            normal = path ? GroundNormal(u, v, 0.13f) : GroundNormal(u, v);
            return true;
        }

        /// <summary>The sand of a sea beach at a world point of this region.</summary>
        internal bool OnSeaSand(Vector3 world)
        {
            float u = world.x - Origin.x, v = world.z - Origin.z;
            return Field.Contains(u, v) && Field.Nearest(u, v).Sand > 0.45f;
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
            var there = Holding(point);
            if (there == null) return false;
            if (there != this) return there.TryPlace(cds, out point);
            float u = point.x - Origin.x, v = point.z - Origin.z;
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

        /// <summary>World height of the bare ground at an engine position, in whichever region it falls.</summary>
        public float GroundY(Vector3 p)
        {
            var there = Holding(p) ?? this;
            return there.Origin.y + there.Field.Height(p.x - there.Origin.x, p.z - there.Origin.z);
        }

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
            var species = TreeSpecies.OfModel(model);
            // Every tree of the scatter, whatever its name, is drawn like the first ones.
            var family = species != null ? "arvore" : model.Split('_')[0];
            switch (family)
            {
                case "arvore":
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
                    if (!lod && species != null && species.Leaves != null) kind.Paint = LeavesOf(species.Leaves);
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
                    kind.LodDistance = model.StartsWith("rocha_grande") || model.StartsWith("rocha_do_mar") ? 140f : 70f;
                    kind.DrawDistance = model.StartsWith("rocha_grande") || model.StartsWith("rocha_do_mar") ? 2000f : 450f;
                    kind.OutlineDistance = model.StartsWith("rocha_grande") ? 160f : 70f;
                    kind.WindStrength = 0f;
                    break;
                case "pedra":
                {
                    // The small ones are gone long before the ones that make the outline of a hill.
                    var reach = kind.Near != null ? kind.Near.bounds.extents.magnitude : 1f;
                    kind.Hewn = true;
                    kind.Outline = false;
                    kind.LodDistance = reach > 2.4f ? 85f : reach > 1.3f ? 55f : 34f;
                    kind.DrawDistance = reach > 2.4f ? 2000f : reach > 1.3f ? 600f : 240f;
                    kind.WindStrength = 0f;
                    break;
                }
                case "tronco":
                case "toco":
                    if (RainforestPlants.Dress(kind, family, model, LeavesOf("Textures/mata"))) break;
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
                case "guriri":
                    kind.Mid = NatureMeshes.Get(model + "_meio");
                    kind.MidDistance = 24f;
                    kind.LodDistance = 85f;
                    kind.DrawDistance = 320f;
                    kind.Painted = true;
                    kind.Paint = LeavesOf("Textures/palmas");
                    kind.Outline = false;
                    break;
                case "palma":
                    kind.Mid = null;
                    kind.LodDistance = 55f;
                    kind.DrawDistance = 130f;
                    kind.Painted = true;
                    kind.Paint = LeavesOf("Textures/palmas");
                    kind.Outline = false;
                    kind.WindStrength = 0f;
                    break;
                case "madeira":
                    kind.LodDistance = 45f;
                    kind.DrawDistance = 260f;
                    kind.Outline = false;
                    kind.WindStrength = 0f;
                    break;
                case "salsa":
                case "capim":
                    kind.LodDistance = 22f;
                    kind.DrawDistance = 100f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    break;
                case "alga":
                case "coco":
                    kind.DrawDistance = 75f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    kind.WindStrength = 0f;
                    break;
                case "concha":
                case "estrela":
                    kind.DrawDistance = 34f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    kind.WindStrength = 0f;
                    break;
                default: // flores, or the undergrowth of the rain forest
                    if (RainforestPlants.Dress(kind, family, model, LeavesOf("Textures/mata"))) break;
                    kind.DrawDistance = 90f;
                    kind.Outline = false;
                    kind.CastShadows = false;
                    break;
            }

            // The code-built trees read as soft masses: no contour, like the trees of anime open worlds.
            // Rocks drop it too: like the dressed stone of the ruins, their faces and grain carry the form.
            if (family == "arvore" || family == "arbusto" || family == "rocha") kind.Outline = false;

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

        private readonly Dictionary<string, Material> _leaves = new Dictionary<string, Material>();

        /// <summary>The material of the trees whose leaves come from another painting, one for each painting.</summary>
        internal Material LeavesOf(string texture)
        {
            if (!_leaves.TryGetValue(texture, out var material)) _leaves[texture] = material = Nature.PaintedWith(texture);
            return material;
        }

        private static string ModelOf(string layer, int variant)
        {
            switch (layer)
            {
                case ScatterCatalog.Stump: return "toco";
                case ScatterCatalog.FlowerWhite: return "flor_branca_" + variant;
                case ScatterCatalog.FlowerYellow: return "flor_amarela_" + variant;
                case ScatterCatalog.Boulder: return "rocha_grande_" + variant;
                case ScatterCatalog.Crag: return "rocha_grande_" + (variant + 3);
                case ScatterCatalog.SeaStack: return "pedra_" + ScatterCatalog.SeaStacks[variant];
                default: return layer + "_" + variant;
            }
        }

        private void BuildScatter()
        {
            var layers = ScatterCatalog.Of(Data);
            if (Scatter == null)
            {
                Scatterer = new Scatterer(Terrain, Field, layers, Scatterer.ReservesOf(Data));
                Scatter = Scatterer.Run();
            }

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
                var model = RainforestPlants.LogOf(this, layer, inst) ?? ModelOf(layer, inst.Variant);
                var position = Origin + new Vector3(inst.U, inst.H - inst.Sink, inst.V);
                if (ScatterCatalog.IsStone(layer))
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
                    if (hash < (RainforestPlants.In(this) ? 0.03f : 0.12f) && wood != null) SpawnPickup(pickups, id, wood, position + Vector3.up * 0.02f, rotation);
                    continue;
                }

                var kind = Kind(model);
                if (kind.Near == null) continue;
                var stone = layer == ScatterCatalog.Outcrop ? StoneGroups.Stones[inst.Variant] : default;
                Nature.Add(kind, Matrix4x4.TRS(position, rotation, Vector3.one * inst.Scale), (stone.Reach > 0f ? Mathf.Max(stone.Reach * 1.2f, stone.Height) : TreeSpecies.Of(layer) != null ? ReachOf(model) : RadiusOf(layer)) * inst.Scale);
                AddCollider(colliders, layer, inst, id, position, rotation, kind);
                RainforestPlants.OnStone(this, layer, inst, kind, position, rotation);
                var flowering = TreeSpecies.Of(layer);
                if (flowering != null && flowering.Petals > 0) Petals.Plant(kind, position, rotation, inst.Scale, flowering, inst.CellU, inst.CellV);
                var floor = TreeSpecies.Of(layer)?.Floor ?? 0;
                if (floor > 0) ForestFloor.UnderTree(this, inst, floor == 2);
                var contact = stone.Reach > 0f ? new Vector2(stone.Reach * 1.25f, 0.5f) : ContactOf(layer);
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

        /// <summary>One tree set by hand, outside the scatter, with its trunk, shade and petals. Only before the terrain is shaded.</summary>
        internal void PlantTree(string model, float u, float v, float yaw, float scale)
        {
            var species = TreeSpecies.OfModel(model);
            var kind = Kind(model);
            if (species == null || kind.Near == null) return;
            var foot = WorldAt(u, v, -0.12f);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Nature.Add(kind, Matrix4x4.TRS(foot, turn, Vector3.one * scale), ReachOf(model) * scale);
            AddCollider(_root, species.Layer, new ScatterInstance { U = u, V = v, Yaw = yaw, Scale = scale }, "Árvore: " + model, foot, turn, kind);
            if (species.Petals > 0) Petals.Plant(kind, foot, turn, scale, species, Mathf.RoundToInt(u), Mathf.RoundToInt(v));
            AddContact(u, v, species.Shade * scale, species.ShadeStrength);
        }

        /// <summary>A tree far larger than its kind, set by hand: every version of it holds to twice the distance, so the
        /// change is as small in the view as that of the others. Only before the terrain is shaded.</summary>
        internal void PlantGiant(string model, float u, float v, float yaw, float scale)
        {
            var species = TreeSpecies.OfModel(model);
            var common = Kind(model);
            if (species == null || common.Near == null) return;
            const float reach = 2f;
            var kind = Nature.AddKind(new InstancedNature.Kind
            {
                Name = model + "_rei", Near = common.Near, Far = common.Far, Mid = common.Mid, Close = common.Close, Horizon = common.Horizon,
                CloseDistance = common.CloseDistance * reach, MidDistance = common.MidDistance * reach, LodDistance = common.LodDistance * reach,
                HorizonDistance = common.HorizonDistance * reach, DrawDistance = common.DrawDistance, OutlineDistance = common.OutlineDistance,
                Painted = common.Painted, Paint = common.Paint, Own = common.Own, Outline = common.Outline, CastShadows = common.CastShadows, WindStrength = common.WindStrength * 0.6f
            });
            var foot = WorldAt(u, v, -0.12f);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Nature.Add(kind, Matrix4x4.TRS(foot, turn, Vector3.one * scale), ReachOf(model) * scale);
            AddCollider(_root, species.Layer, new ScatterInstance { U = u, V = v, Yaw = yaw, Scale = scale }, "Árvore: " + model, foot, turn, kind);
            AddContact(u, v, species.Shade * scale, species.ShadeStrength);
        }

        private Quaternion Orientation(string layer, ScatterInstance inst)
        {
            var yaw = Quaternion.Euler(0f, inst.Yaw, 0f);
            // The palms of a sea beach lean out over the sand, each a little its own way.
            if (layer == ScatterCatalog.CoconutPalm) return Quaternion.Euler(0f, PalmYaw(inst), 0f);
            if (layer == ScatterCatalog.Fern || layer == ScatterCatalog.Litter || layer == ScatterCatalog.BeachCreeper || layer == ScatterCatalog.Driftwood)
                return Quaternion.FromToRotation(Vector3.up, GroundNormal(inst.U, inst.V)) * yaw;
            if (layer == ScatterCatalog.Outcrop)
            {
                var stone = StoneGroups.Stones[inst.Variant];
                var slope = GroundNormal(inst.U, inst.V, stone.Reach * inst.Scale);
                return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, slope), stone.Follow) * yaw;
            }
            if (layer == ScatterCatalog.Log || layer == ScatterCatalog.Branch || layer == ScatterCatalog.Rock ||
                layer == ScatterCatalog.Boulder || layer == ScatterCatalog.Crag || layer == ScatterCatalog.Pebble || layer == ScatterCatalog.SeaBoulder)
            {
                // Lie along the ground (rocks only partly), then lean a little.
                var normal = GroundNormal(inst.U, inst.V);
                var follow = layer == ScatterCatalog.Log || layer == ScatterCatalog.Branch ? 1f : 0.5f;
                var align = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), follow);
                return align * yaw * Quaternion.Euler(inst.Tilt, 0f, inst.Tilt * 0.5f);
            }

            return yaw;
        }

        internal float PalmYaw(ScatterInstance inst) => Data.lake.sea && TowardsTheSea(inst.U, inst.V, out var sea)
            ? sea - StylizedTree.LeanOf(inst.Variant) + (inst.Yaw - 180f) * (inst.Variant >= ScatterCatalog.BowedPalm ? 0.22f : 0.42f)
            : inst.Yaw;

        /// <summary>Heading of the shortest way to the sea, in degrees; false far from it.</summary>
        private bool TowardsTheSea(float u, float v, out float yaw)
        {
            const float e = 7.5f;
            var du = Field.Nearest(u - e, v).LakeDistance - Field.Nearest(u + e, v).LakeDistance;
            var dv = Field.Nearest(u, v - e).LakeDistance - Field.Nearest(u, v + e).LakeDistance;
            yaw = Mathf.Atan2(du, dv) * Mathf.Rad2Deg;
            return du * du + dv * dv > 4f && Field.Nearest(u, v).LakeDistance < 80f;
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
            var species = TreeSpecies.Of(layer);
            if (species != null) return new Vector2(species.Shade, species.ShadeStrength);
            switch (layer)
            {
                case ScatterCatalog.Boulder:
                case ScatterCatalog.Crag: return new Vector2(2.6f, 0.5f);
                case ScatterCatalog.Bush: return new Vector2(1.5f, 0.4f);
                case ScatterCatalog.DuneShrub: return new Vector2(1.7f, 0.34f);
                case ScatterCatalog.LowPalm:
                case ScatterCatalog.Heliconia:
                case ScatterCatalog.Taioba:
                case ScatterCatalog.Guaimbe: return new Vector2(1.2f, 0.4f);
                case ScatterCatalog.SeaBoulder: return new Vector2(1.9f, 0.3f);
                default: return Vector2.zero;
            }
        }

        private readonly Dictionary<string, float> _reach = new Dictionary<string, float>();
        private readonly List<Vector3> _measured = new List<Vector3>();
        private BlossomPetals _petals;

        /// <summary>The petals falling around the trees in flower.</summary>
        internal BlossomPetals Petals => _petals != null ? _petals : _petals = BlossomPetals.Create(this, _root);

        /// <summary>
        /// How far a tree model reaches at scale 1, to any side and half its height, whichever is larger: the box it is
        /// culled by. Measured on every level of the model, so no crown leaves the picture while part of it is still in view.
        /// </summary>
        internal float ReachOf(string model)
        {
            if (_reach.TryGetValue(model, out var reach)) return reach;
            var kind = Kind(model);
            foreach (var mesh in new[] { kind.Close, kind.Near, kind.Mid, kind.Far, kind.Horizon })
            {
                if (mesh == null) continue;
                // The tree is turned on its foot, so what counts is how far from the trunk line its farthest leaf is.
                mesh.GetVertices(_measured);
                var wide = 0f;
                foreach (var p in _measured) wide = Mathf.Max(wide, p.x * p.x + p.z * p.z);
                reach = Mathf.Max(reach, Mathf.Max(mesh.bounds.max.y * 0.5f, Mathf.Sqrt(wide)));
            }
            _measured.Clear();
            return _reach[model] = reach * 1.05f;
        }

        private static float RadiusOf(string layer)
        {
            switch (layer)
            {
                case ScatterCatalog.Boulder: return 1.2f;
                case ScatterCatalog.Crag: return 2.1f;
                case ScatterCatalog.Log: return 3f;
                case ScatterCatalog.Reed: return 1f;
                case ScatterCatalog.SeaBoulder: return 2f;
                case ScatterCatalog.SeaStack: return 6.5f;
                case ScatterCatalog.Driftwood: return 2.8f;
                case ScatterCatalog.LowPalm:
                case ScatterCatalog.Heliconia: return 2.2f;
                case ScatterCatalog.Guriri:
                case ScatterCatalog.DuneShrub: return 1.9f;
                case ScatterCatalog.BeachCreeper: return 1.8f;
                default: return 1.2f;
            }
        }

        private void AddCollider(Transform parent, string layer, ScatterInstance inst, string id, Vector3 position, Quaternion rotation, InstancedNature.Kind kind)
        {
            // Nobody walks among them up there; whoever slides past must not be caught between a trunk and a gully.
            if (Shed != null && Shed.Inside(inst.U, inst.V, TreeSpecies.Of(layer) != null ? 2.5f : 1.5f + inst.Scale)) return;
            GameObject go = null;
            var species = TreeSpecies.Of(layer);
            if (species != null)
            {
                // Trunk only: the crown stays open to the camera and to gliding.
                go = new GameObject(id);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = species.TrunkOf(inst.Variant) * inst.Scale;
                CameraCutouts.Add(cap);
                if (species.Roots) ForestFloor.Roots(this, position, cap.radius, inst.Yaw * Mathf.Deg2Rad, layer);
                cap.height = Mathf.Max(species.Stem * inst.Scale, cap.radius * 2f);
                cap.center = Vector3.up * cap.height * 0.5f;
                if (layer == ScatterCatalog.CoconutPalm && inst.Variant >= ScatterCatalog.BowedPalm)
                {
                    // Bowed trunks: the capsule lies along the first stretch and ends where one walks under it.
                    cap.height = 3.4f * inst.Scale;
                    cap.center = Vector3.up * cap.height * 0.45f;
                    rotation *= Quaternion.Euler(0f, StylizedTree.LeanOf(inst.Variant), 0f) * Quaternion.Euler(inst.Variant == ScatterCatalog.BowedPalm ? 56f : 46f, 0f, 0f);
                }
            }
            else switch (layer)
            {
                case ScatterCatalog.Boulder:
                case ScatterCatalog.Crag:
                case ScatterCatalog.Rock:
                case ScatterCatalog.Outcrop:
                    go = new GameObject(id);
                    go.AddComponent<MeshCollider>().sharedMesh = kind.Near;
                    break;
                case ScatterCatalog.SeaBoulder:
                case ScatterCatalog.SeaStack:
                    go = new GameObject(id);
                    go.AddComponent<MeshCollider>().sharedMesh = kind.Near;
                    go.transform.localScale = Vector3.one * inst.Scale;
                    break;
                case ScatterCatalog.Driftwood:
                {
                    // One steps over the thin end; the body of it and the root stop the hero.
                    go = new GameObject(id);
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.direction = 0;
                    cap.radius = new[] { 0.2f, 0.12f, 0.42f }[inst.Variant] * inst.Scale;
                    cap.height = new[] { 4.2f, 2.2f, 1.6f }[inst.Variant] * inst.Scale;
                    cap.center = new Vector3(0f, new[] { 0.12f, 0.08f, 0.2f }[inst.Variant] * inst.Scale, 0f);
                    break;
                }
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
            if (ScatterCatalog.IsStone(layer)) go.transform.localScale = Vector3.one * inst.Scale;
            // A stone or a trunk on the closed rock of a range is no foothold either.
            if (Shed != null && Shed.Near(inst.U, inst.V, species != null ? 1f : 3f)) Slippery.Mark(go, Shed, Origin);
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
            // Small fruit stops drawing nearer than a branch does: at the same few pixels.
            lod.size = FruitModels.TryFind(h.Material.Id, out var fruit) ? Mathf.Clamp(fruit.Spread / 0.24f, 0.55f, 1f) * 2f : 2f;
        }

        // ---------------------------------------------------------------- landmarks and camp

        private void BuildLandmarks()
        {
            foreach (var poi in Data.pois)
            {
                if (poi.kind != "arvore_ancia") continue;
                var p = WorldAt(poi.u, poi.v);
                // A gap between two roots opens to the path that climbs to it.
                var arrival = WorldAt(Data.spawn.u, Data.spawn.v) - p;
                foreach (var path in Data.paths)
                    if (path.id == "acesso_" + poi.id && path.points.Length > 1)
                    {
                        var a = path.points[0];
                        var z = path.points[path.points.Length - 1];
                        var first = (new Vector2(a.u, a.v) - new Vector2(poi.u, poi.v)).sqrMagnitude < (new Vector2(z.u, z.v) - new Vector2(poi.u, poi.v)).sqrMagnitude;
                        arrival = first ? WorldAt(a.u, a.v) - p : WorldAt(z.u, z.v) - p;
                    }
                float Soil(float x, float z) => Field.Contains(x - Origin.x, z - Origin.z) ? Field.WorldY(x - Origin.x, z - Origin.z) : p.y;
                AncientTree.Plant(_root, Nature, p, arrival, Soil);
                ColliderCount++;
                // The roots break the ground they enter.
                var sprouts = new List<AncientTree.Sprout>();
                var broken = AncientTree.BreakGround(_root, Nature, p, arrival, Soil, (x, z) => LawnUnderTree(x - Origin.x, z - Origin.z, poi.u, poi.v), sprouts);
                if (broken != null) ColliderCount++;
                foreach (var s in sprouts)
                {
                    var up = GroundNormal(s.At.x - Origin.x, s.At.z - Origin.z);
                    Nature.Add(Kind(s.Look == 2 ? "cogumelos_mel" : "samambaia_" + s.Look), Matrix4x4.TRS(OnTop(s.At), Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, s.Yaw, 0f),
                        Vector3.one * s.Size), s.Size * 0.85f);
                }

                Vector3 OnTop(Vector3 at) => broken != null && broken.Raycast(new Ray(at + Vector3.up * 3f, Vector3.down), out var hit, 4f) && hit.point.y > at.y ? hit.point : at;
                // Earth worn bare at the foot, and the deep shade of the parasol over the meadow.
                _contacts.Add(new RegionTerrainBuilder.ContactSpot { U = poi.u, V = poi.v, Radius = 11f, Strength = 0.45f });
                _contacts.Add(new RegionTerrainBuilder.ContactSpot { U = poi.u, V = poi.v, Radius = 40f, Strength = 0.22f });
                var wood = MaterialCatalog.Find("lenha");
                for (var k = 0; k < 5; k++)
                {
                    var a = k * 1.3f + 0.4f;
                    var r = 13f + k * 2.3f;
                    SpawnPickup(_root, $"{Data.id}/{poi.id}/galho{k}", wood, OnTop(WorldAt(poi.u + Mathf.Cos(a) * r, poi.v + Mathf.Sin(a) * r, 0.02f)), Quaternion.Euler(0f, k * 77f, 0f));
                }
            }
        }

        /// <summary>The colour the terrain has around the ancient tree, contact shade included (see the spots above).</summary>
        private Color LawnUnderTree(float u, float v, float treeU, float treeV)
        {
            if (!Field.Contains(u, v)) return new Color(0.37f, 0.63f, 0.22f);
            var cell = Field.Cell;
            int i = Mathf.FloorToInt(u / cell), j = Mathf.FloorToInt(v / cell);
            var mix = Color.Lerp(Color.Lerp(Corner(i, j), Corner(i + 1, j), u / cell - i), Color.Lerp(Corner(i, j + 1), Corner(i + 1, j + 1), u / cell - i), v / cell - j);
            return mix;

            Color Corner(int a, int b)
            {
                float cu = a * cell, cv = b * cell;
                var c = NaturePalette.Ground(Field.At(a, b), Field.Height(cu, cv), GroundNormal(cu, cv).y, 0.5f);
                var d = Mathf.Sqrt((cu - treeU) * (cu - treeU) + (cv - treeV) * (cv - treeV));
                var shade = (1f - 0.45f * (1f - Mathf.SmoothStep(0f, 1f, d / 11f))) * (1f - 0.22f * (1f - Mathf.SmoothStep(0f, 1f, d / 40f)));
                return new Color(Mathf.Max(c.r * shade, c.r * 0.5f), Mathf.Max(c.g * shade, c.g * 0.5f), Mathf.Max(c.b * shade, c.b * 0.5f), 1f);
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

        /// <summary>Closes every side of every region that has no region beyond it.</summary>
        private void BuildLimits()
        {
            var limits = new GameObject("Limites da região").transform;
            limits.SetParent(_root, false);
            const float height = 600f;
            const float thick = 4f;
            foreach (var region in All)
            {
                var land = region.Land;
                bool Free(float x, float z) => Holding(new Vector3(x, 0f, z)) == null;
                void Side(bool open, float x, float z, float wide, float deep)
                {
                    if (open) Wall(limits, new Vector3(x, Origin.y, z), new Vector3(wide, height, deep));
                }

                Side(Free(land.center.x, land.yMin - 1f), land.center.x, land.yMin - thick / 2f, land.width + 2 * thick, thick);
                Side(Free(land.center.x, land.yMax + 1f), land.center.x, land.yMax + thick / 2f, land.width + 2 * thick, thick);
                Side(Free(land.xMin - 1f, land.center.y), land.xMin - thick / 2f, land.center.y, thick, land.height);
                Side(Free(land.xMax + 1f, land.center.y), land.xMax + thick / 2f, land.center.y, thick, land.height);
            }

            var guard = limits.gameObject.AddComponent<RegionLimits>();
            guard.World = this;
        }

        private void Wall(Transform parent, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Limite");
            go.transform.SetParent(parent, false);
            go.transform.position = center + Vector3.up * (size.y / 2f - 120f);
            go.AddComponent<BoxCollider>().size = size;
            // Nobody climbs the air.
            go.AddComponent<NoHolds>();
            ColliderCount++;
        }

        /// <summary>Renders a capture camera with the instanced props and grass included.</summary>
        public void RenderFor(Camera cam)
        {
            foreach (var region in All)
            {
                if (region.Nature != null) region.Nature.Draw(cam, true);
                if (region.Grass == null) continue;
                region.Grass.Refresh(cam.transform.position);
                region.Grass.Draw(cam, true);
            }

            cam.Render();
        }
    }
}
