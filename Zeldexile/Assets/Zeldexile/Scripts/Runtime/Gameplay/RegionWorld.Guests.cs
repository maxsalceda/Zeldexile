using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.World;
using Zeldexile.World.Region;
using Zeldexile.World.Underwater;
using Debug = UnityEngine.Debug;

namespace Zeldexile.Gameplay
{
    // Several regions in one world. The first one (the host, always RegionWorld.Current) owns the hero, the sky, the
    // villagers, the journey and the limits; the others are its guests: their own ground, water, nature, places and
    // creatures, built in the same scene. Whoever asks something about a place asks the region of that place: At(p).
    public sealed partial class RegionWorld
    {
        /// <summary>The region that owns the hero; null in the host itself.</summary>
        internal RegionWorld Host { get; private set; }
        internal bool IsGuest => Host != null;

        private static readonly List<RegionWorld> _all = new List<RegionWorld>();
        /// <summary>Every region standing now, the host first.</summary>
        public static IReadOnlyList<RegionWorld> All => _all;

        private void Enlist()
        {
            if (!IsGuest) _all.Clear();
            _all.Add(this);
        }

        private void Delist() => _all.Remove(this);

        /// <summary>The land it covers in the world: x, y of the rectangle are X, Z.</summary>
        public Rect Land => new Rect(Data.originX, Data.originZ, Data.sizeU, Data.sizeV);

        /// <summary>The smallest rectangle (X, Z) around every region.</summary>
        public static Rect Extent
        {
            get
            {
                var land = _all.Count > 0 ? _all[0].Land : default;
                foreach (var region in _all)
                    land = Rect.MinMaxRect(Mathf.Min(land.xMin, region.Land.xMin), Mathf.Min(land.yMin, region.Land.yMin), Mathf.Max(land.xMax, region.Land.xMax), Mathf.Max(land.yMax, region.Land.yMax));
                return land;
            }
        }

        /// <summary>The region a world point falls in, whatever its height; null outside all of them. A shared border belongs to the host.</summary>
        public static RegionWorld Holding(Vector3 p)
        {
            foreach (var region in _all)
                if (region.Field != null && region.Field.Contains(p.x - region.Origin.x, p.z - region.Origin.z)) return region;
            return null;
        }

        /// <summary>The region of a world point: the one that holds it, or the nearest. Null only when there is none at all.</summary>
        public static RegionWorld At(Vector3 p)
        {
            var best = Holding(p);
            if (best != null || _all.Count == 0) return best ?? Current;
            var gap = float.MaxValue;
            foreach (var region in _all)
            {
                var land = region.Land;
                float dx = p.x - Mathf.Clamp(p.x, land.xMin, land.xMax), dz = p.z - Mathf.Clamp(p.z, land.yMin, land.yMax);
                if (dx * dx + dz * dz >= gap) continue;
                gap = dx * dx + dz * dz;
                best = region;
            }

            return best;
        }

        /// <summary>Everything of this region hangs from here.</summary>
        internal Transform Root => _root;

        /// <summary>What of a guest needs no scene: worked out aside while the host is raised.</summary>
        private sealed class Prepared
        {
            public RegionData Data;
            public RegionTerrain Terrain;
            public HeightField Field;
            public PathRibbonBuilder.Survey Roads;
            public Scatterer Scatterer;
            public List<ScatterInstance> Scatter;
            public ShedField Shed;
        }

        private Prepared _prepared;
        private JourneyData _journey;

        /// <summary>Starts on every other region of the atlas. This region's ground is settled and must not change any more.</summary>
        private List<Task<Prepared>> PrepareGuests()
        {
            var work = new List<Task<Prepared>>();
            foreach (var data in GuestLands())
            {
                var ground = Field;
                work.Add(Task.Run(() =>
                {
                    var terrain = RegionTerrain.Beside(data, ground);
                    var field = new HeightField(terrain);
                    RegionTerrainBuilder.SeatBridges(terrain, field);
                    var shed = ShedField.Of(terrain, field);
                    var roads = PathRibbonBuilder.Plan(terrain, field);
                    // The plants stand on the relief of the roads too, as in the host, where the roads are built first.
                    field.Laid = roads.Ground.Over;
                    var layers = ScatterCatalog.Of(data);
                    var scatterer = new Scatterer(terrain, field, layers, Scatterer.ReservesOf(data));
                    var scatter = scatterer.Run();
                    // At the foot of a gully no stone shuts in whoever slides down. Higher up they are only drawn (AddCollider).
                    if (shed != null)
                        scatter.RemoveAll(one => (ScatterCatalog.IsStone(layers[one.Layer].Id) || layers[one.Layer].Id == ScatterCatalog.Outcrop) &&
                                                 !shed.Inside(one.U, one.V, 1.5f + one.Scale) && shed.Mouth(one.U, one.V, 1.5f + one.Scale));
                    return new Prepared { Data = data, Terrain = terrain, Field = field, Roads = roads, Scatterer = scatterer, Scatter = scatter, Shed = shed };
                }));
            }

            return work;
        }

        /// <summary>The regions that open beside this one. For now every guest lies south of its host.</summary>
        private List<RegionData> GuestLands()
        {
            var lands = new List<RegionData>();
            foreach (var data in Atlas.Regions)
                if (data != Data && data.originZ + data.sizeV == Data.originZ && data.originX == Data.originX && data.sizeU == Data.sizeU) lands.Add(data);
            return lands;
        }

        private void OpenGuests(List<Task<Prepared>> work, NearLights nearest, JourneyData journey)
        {
            foreach (var one in work)
            {
                Prepared prepared;
                try
                {
                    prepared = one.GetAwaiter().GetResult();
                }
                catch (System.Exception fault)
                {
                    // The valley must still get its limits and its journey: that side stays closed, as if nobody lived there.
                    Debug.LogException(fault);
                    continue;
                }

                Mark("espera por " + prepared.Data.name);
                var go = new GameObject("Mundo de " + prepared.Data.name);
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                var guest = go.AddComponent<RegionWorld>();
                guest.RegionId = prepared.Data.id;
                guest.Host = this;
                guest._prepared = prepared;
                guest._journey = journey;
                go.SetActive(true);
                SeaHorizon.Build(guest, this);
                nearest.Watch(guest.Lamps());
                Mark(prepared.Data.name);
            }
        }

        /// <summary>The lamps of this region; its own plants keep lit around them.</summary>
        private Light[] Lamps()
        {
            var lamps = _root.GetComponentsInChildren<Light>(true);
            foreach (var lamp in lamps)
                if (lamp.type == LightType.Point) Nature.KeepLit(lamp.transform.position, lamp.range);
            return lamps;
        }

        private string Stages()
        {
            var text = new System.Text.StringBuilder("Etapas (ms): ");
            var last = 0L;
            foreach (var (stage, ms) in Timings)
            {
                text.Append(stage).Append(' ').Append(ms - last).Append("; ");
                last = ms;
            }
            return text.ToString();
        }

        /// <summary>The same stages as the host, without what the world has only once.</summary>
        private void BuildAsGuest()
        {
            _clock = Stopwatch.StartNew();
            _root = new GameObject("Região " + RegionId).transform;
            Grid = Host.Grid;
            Atlas = Host.Atlas;
            Data = _prepared.Data;
            Origin = new Vector3(Data.originX, Data.lakeLevel, Data.originZ);
            Terrain = _prepared.Terrain;
            Field = _prepared.Field;
            Scatterer = _prepared.Scatterer;
            Scatter = _prepared.Scatter;
            Shed = _prepared.Shed;
            Player = Host.Player;
            Motor = Host.Motor;
            // One camera, one set of things it sees through.
            CameraCutouts = Host.CameraCutouts;
            SpawnPoint = WorldAt(Data.spawn.u, Data.spawn.v, 0.15f);
            if (_journey != null) _picked.UnionWith(_journey.gathered);
            Buildings.Begin(RegionId);
            Enlist();

            var shader = Shader.Find("Zeldexile/Terrain");
            var ground = shader != null ? RegionAssets.Own(_root.gameObject, new Material(shader)) : Palette.Solid(Color.white);
            if (Data.lake != null && Data.lake.sea) ground.SetFloat("_SeaLevel", Origin.y);
            foreach (var range in Data.ranges)
            {
                float south = float.MaxValue, north = float.MinValue;
                foreach (var p in range.points) (south, north) = (Mathf.Min(south, p.v), Mathf.Max(north, p.v));
                ground.SetVector("_WetRock", new Vector4(Origin.z + south - range.footSouth, Origin.z + north + range.footNorth, 1f));
            }
            _terrain = RegionTerrainBuilder.Build(_root, Field, Grid, ground, RimOf(Host.Field), Shed);
            CloseCrests();
            PathRibbonBuilder.Build(_root, Terrain, Field, ground, Task.FromResult(_prepared.Roads));
            Mark("terreno e trilhas");
            Water = RegionWaterBuilder.Build(_root, Terrain, Field);
            if (Water.LakeVolume != null)
            {
                Water.LakeVolume.FollowWaves(Water.LakeSurface, 3f);
                // A sea has swell: a flat mirror would lie.
                if (!Data.lake.sea) LakeReflection.Attach(Water.LakeSurface, this);
            }
            Mark("água");

            Nature = new GameObject("Natureza instanciada").AddComponent<InstancedNature>();
            Nature.transform.SetParent(_root, false);
            Bridges = BridgeBuilder.Build(_root, Terrain, Field, Nature, Kind);
            BuildScatter();
            TideLine.Build(this);
            LakeGarden.Build(this);
            LakeBed = LakeBed.Build(this, _root);
            LakeLife.Build(this, _root);
            CliffGarden.Build(this);
            Mark("vegetação e rochas");
            BuildLandmarks();
            GoblinCamp.Prepare(this);
            Wayside.Build(this, _root);
            Houses = Buildings.Build(this, _root);
            Dormideira.Build(this, _root);
            RegionTerrainBuilder.ShadeContacts(_terrain, Field, _contacts);
            Mark("marcos");

            Grass = new GameObject("Grama").AddComponent<StreamedGrass>();
            Grass.transform.SetParent(_root, false);
            Grass.Player = Player != null ? Player.transform : null;
            Grass.Setup(Field, Data.seed);
            Grass.SetContacts(_contacts);
            ValleyBirds.Build(this, _root);
            CrabColony.Build(this, _root);
            var swarms = new GameObject("Borboletas e vaga-lumes").AddComponent<MeadowSwarms>();
            swarms.transform.SetParent(_root, false);
            swarms.World = this;
            GoblinCamp.Build(this, _root);
            BugioTroop.Build(this, _root);
            GelecaPools.Build(this, _root);
            FlamirubuFlock.Build(this, _root);
            Combat.AndiraSwarm.Build(this, _root);
            IpupiaraLair.Build(this, _root);
            Mark("moradores");
            _sky = World.Atmosphere.AtmosphereController.Current;
            if (_sky != null) _sky.BloodMoonRose += Regrow;
            _prepared = null;
            Debug.Log($"Exzel: região '{Data.id}' pronta em {_clock.ElapsedMilliseconds} ms — {Nature.InstanceCount} objetos instanciados, {ColliderCount} colisores, {PickupCount} coletáveis. {Stages()}");
        }

        /// <summary>One more collider for the report of the region.</summary>
        internal void CountCollider() => ColliderCount++;

        /// <summary>The closed rock of its ranges; null in a region without one.</summary>
        internal ShedField Shed { get; private set; }

        /// <summary>
        /// The rock already sheds whoever lands on a range. In case something ever carries the hero to the top (a leap from an
        /// unforeseen place, a new power), the air over the ridge is closed too, except above the clefts. Rays do not see it.
        /// </summary>
        private void CloseCrests()
        {
            if (Shed == null) return;
            var root = new GameObject("Crista fechada").transform;
            root.SetParent(_root, false);
            const float under = 12f, over = 500f;
            foreach (var crest in Shed.Crests)
                for (var k = 0; k + 1 < crest.Length; k++)
                {
                    Vector3 a = WorldAt(crest[k].u, crest[k].v), b = WorldAt(crest[k + 1].u, crest[k + 1].v);
                    var run = new Vector3(b.x - a.x, 0f, b.z - a.z);
                    var wall = new GameObject("Crista") { layer = LayerMask.NameToLayer("Ignore Raycast") };
                    wall.transform.SetParent(root, false);
                    wall.transform.SetPositionAndRotation(new Vector3((a.x + b.x) / 2f, Mathf.Min(a.y, b.y) + (over - under) / 2f, (a.z + b.z) / 2f), Quaternion.LookRotation(run));
                    wall.AddComponent<BoxCollider>().size = new Vector3(0.8f, over + under, run.magnitude + 0.8f);
                    wall.AddComponent<NoHolds>();
                    wall.isStatic = true;
                    ColliderCount++;
                }
        }

        /// <summary>The corners it shares with the host look exactly as the host draws them.</summary>
        private System.Func<int, int, (Vector3 normal, Color colour)?> RimOf(HeightField host)
        {
            var top = Field.CountV - 1;
            return (i, j) => j == top ? RegionTerrainBuilder.Dressed(host, i, 0) : ((Vector3, Color)?)null;
        }
    }
}
