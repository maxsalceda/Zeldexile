using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Stands the taverns, manors and barns of <see cref="BuildingSites"/> on their levelled ground: walls and roof from
    /// <see cref="HouseCraft"/>, furniture from <see cref="Furnishing"/>, a door that opens, fires, lamps and smoke.
    /// The heavy geometry is raised on other threads while the region loads the rest.
    /// </summary>
    internal static class Buildings
    {
        private static Task<(HouseCraft house, Furnishing rooms)>[] _raising;

        /// <summary>Starts raising the walls. Call as early as possible.</summary>
        internal static void Begin(string region)
        {
            var sites = BuildingSites.Of(region);
            _raising = new Task<(HouseCraft, Furnishing)>[sites.Count];
            for (var i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                _raising[i] = Task.Run(() =>
                {
                    var house = HouseCraft.Raise(site);
                    return (house, new Furnishing(site, house));
                });
            }
        }

        /// <summary>Stands every house. Call before the ground is shaded: feet wear the earth around the doors.</summary>
        internal static List<House> Build(RegionWorld world, Transform root)
        {
            var sites = BuildingSites.Of(world.Data.id);
            var houses = new List<House>();
            if (sites.Count == 0) return houses;
            if (_raising == null || _raising.Length != sites.Count) Begin(world.Data.id);
            var parent = new GameObject("Casas").transform;
            parent.SetParent(root, false);
            var owner = parent.gameObject;
            var walls = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/House")) { name = "Pedra, tábua e telha" });
            var wood = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/Camp")) { name = "Móveis" });
            wood.SetFloat("_Hearth", 0f);
            var air = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/CampAir")) { name = "Halos das casas" });
            var glass = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/Glass")) { name = "Vidro antigo" });
            for (var i = 0; i < sites.Count; i++)
            {
                var (craft, rooms) = _raising[i].Result;
                var go = new GameObject(sites[i].Name);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(world.WorldAt(sites[i].U, sites[i].V), Quaternion.Euler(0f, sites[i].Yaw, 0f));
                var house = go.AddComponent<House>();
                house.Stand(world, sites[i], craft, rooms, walls, wood, air, glass);
                houses.Add(house);
            }

            _raising = null;
            return houses;
        }
    }

    /// <summary>One house standing in the world: swaps its near and far shapes, wakes its rooms, fires and lamps.</summary>
    internal sealed class House : MonoBehaviour
    {
        /// <summary>Beyond this the plain shape stands in for the stones and the furniture sleeps.</summary>
        private const float NearReach = 78f, RoomReach = 34f;

        internal BuildingSite Site { get; private set; }
        internal HouseDoor Door { get; private set; }
        internal HouseWindows Windows { get; private set; }
        internal readonly List<RestSpot> Beds = new List<RestSpot>();
        internal readonly List<TrialChest> Chests = new List<TrialChest>();
        /// <summary>Vases of flowers on the tables, in the world: no walls, but they hide a face from the camera.</summary>
        internal readonly List<Vector3> Bouquets = new List<Vector3>();
        internal CookingPot Pot { get; private set; }
        internal NoticeBoard Notes { get; private set; }
        internal Indoors.Room Room { get; private set; }
        /// <summary>Where its people stand, sit and sleep, in the axes of the house.</summary>
        internal IReadOnlyDictionary<string, Perch> Perches { get; private set; }
        /// <summary>First step of the stairs and the edge of the loft, in the world.</summary>
        internal Vector3 StairFoot { get; private set; }
        internal Vector3 StairHead { get; private set; }

        private RegionWorld _world;
        private readonly List<Renderer> _near = new List<Renderer>(), _far = new List<Renderer>(), _rooms = new List<Renderer>(), _yard = new List<Renderer>();
        private readonly List<Light> _indoor = new List<Light>(), _outdoor = new List<Light>();
        private readonly List<float> _strength = new List<float>();
        private ParticleSystem _smoke;
        private bool? _isNear, _isOpen, _isYard;
        private float _glow;

        internal void Stand(RegionWorld world, BuildingSite site, HouseCraft craft, Furnishing rooms, Material walls, Material wood, Material air, Material glass)
        {
            _world = world;
            Site = site;
            Perches = rooms.Perches;
            foreach (var at in rooms.Inside.Bouquets) Bouquets.Add(transform.TransformPoint(at));
            _near.Add(Show("Paredes e telhado", craft.Near, walls, true));
            _far.Add(Show("Casa ao longe", craft.Far, walls, true));
            var hull = new GameObject("Corpo da casa");
            hull.transform.SetParent(transform, false);
            var mesh = RegionAssets.Own(gameObject, new Mesh { name = "Corpo da casa" });
            mesh.SetVertices(craft.HullPoints);
            mesh.SetTriangles(craft.HullTriangles, 0);
            hull.AddComponent<MeshCollider>().sharedMesh = mesh;

            _rooms.Add(Show("Móveis", rooms.Inside.Solid, wood, true));
            _rooms.Add(Show("Chamas", rooms.Inside.Flames, FireLook.Flames, false));
            _rooms.Add(Show("Halos de dentro", rooms.Inside.Halos, air, false));
            _rooms.Add(Show("Sombras dos móveis", rooms.Inside.Haze, air, false));
            _yard.Add(Show("Quintal", rooms.Outside.Solid, wood, true));
            _yard.Add(Show("Sombras do quintal", rooms.Outside.Haze, air, false));
            Show("Halos do quintal", rooms.Outside.Halos, air, false);
            _rooms.RemoveAll(r => r == null);
            _yard.RemoveAll(r => r == null);
            Solidify(rooms.Inside, "Móveis firmes");
            Solidify(rooms.Outside, "Quintal firme");

            foreach (var door in craft.Doors) Hang(craft, door, walls);
            Windows = HouseWindows.Build(transform, craft, walls, glass, _near);
            foreach (var (centre, outward, wide, tall) in craft.Gates()) Doorways.Add(transform, centre, outward, wide, tall);
            foreach (var at in rooms.Beds)
            {
                var bed = Spot<RestSpot>("Cama", at);
                bed.Range = 1.75f;
                bed.House = site.Id;
                Beds.Add(bed);
            }
            foreach (var at in rooms.Boards)
            {
                Notes = Spot<NoticeBoard>("Quadro de recados", at);
                Notes.Setup(site);
            }
            if (site.Kind != BuildingKind.Barn)
            {
                var reach = Quaternion.Euler(0f, craft.HearthYaw, 0f) * Vector3.forward * (site.Kind == BuildingKind.Tavern ? 1.15f : 0.55f);
                Pot = Spot<CookingPot>("Panela no fogo", craft.Hearth + reach + Vector3.up * 0.8f);
                Pot.Range = 1.9f;
                Lamp(craft.Hearth + reach * 0.75f + Vector3.up * 0.75f, new Color(1f, 0.52f, 0.20f), 7.5f, 1.5f, true);
            }
            foreach (var at in rooms.Inside.Lamps) Lamp(at, new Color(1f, 0.72f, 0.38f), 7f, 0.95f, true);
            foreach (var at in rooms.Outside.Lamps) Lamp(at, new Color(1f, 0.70f, 0.33f), 7.5f, 1.65f, false);
            foreach (var (at, yaw) in rooms.Chests) Reward(at, yaw);
            foreach (var flue in craft.Flues) _smoke = Smoke(flue);

            foreach (var (at, reach) in rooms.Worn) Tread(at, reach, 0.62f);
            for (var k = 0; k < 4; k++) Tread(new Vector3(craft.Doors.Count > 0 ? craft.Doors[0].Hinge.x + 0.7f : 0f, 0f, site.Depth * 0.5f + 1.2f + k * 1.6f), 1.7f, 0.55f);

            // The skin of the room runs through the leaf of the closed door, inside the outer face of the walls.
            var inset = site.Kind == BuildingKind.Tavern ? 0.11f : 0.07f;
            Vector3 half = new Vector3(site.Width * 0.5f - inset, 0f, site.Depth * 0.5f - inset);
            var kept = craft.AlongWidth ? half.z / (site.Depth * 0.5f) : half.x / (site.Width * 0.5f);
            half.y = craft.Height + craft.Rise * (1f - kept) + 0.08f;
            Room = new Indoors.Room
            {
                Floor = transform.position, Yaw = site.Yaw, Half = half, Rise = craft.Rise * kept, AlongWidth = craft.AlongWidth,
                Daylight = site.Kind == BuildingKind.Barn ? 0.86f : 0.58f, Warmth = site.Kind == BuildingKind.Barn ? 0.46f : site.Kind == BuildingKind.Tavern ? 1.05f : 0.95f
            };
            Indoors.Add(Room);
            if (site.Kind == BuildingKind.Barn)
            {
                var lane = -craft.InX + 0.86f;
                StairFoot = transform.TransformPoint(new Vector3(lane, 0.05f, craft.StairFoot + 0.5f));
                StairHead = transform.TransformPoint(new Vector3(lane, craft.Loft, craft.LoftEdge - 0.7f));
            }
            else
            {
                StairFoot = transform.TransformPoint(new Vector3(craft.StairFoot - 0.5f, HouseCraft.Floor, craft.StairZ));
                StairHead = transform.TransformPoint(new Vector3(craft.LoftEdge + 0.7f, craft.Loft, craft.StairZ));
            }
        }

        private MeshRenderer Show(string name, StylizedTree.Builder source, Material material, bool shadow)
        {
            if (source.Vertices.Count == 0) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mesh = RegionAssets.Own(gameObject, StylizedTree.Finish(source, name));
            var bounds = mesh.bounds;
            bounds.Expand(0.8f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private void Solidify(CampCraft craft, string name)
        {
            var solids = new GameObject(name).transform;
            solids.SetParent(transform, false);
            foreach (var block in craft.Blocks)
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
        }

        private T Spot<T>(string name, Vector3 at) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            return go.AddComponent<T>();
        }

        private void Hang(HouseCraft craft, HouseCraft.Door door, Material walls)
        {
            var leaf = Show("Porta", craft.Leaf(door), walls, true);
            leaf.transform.localPosition = door.Hinge;
            _near.Add(leaf);
            var box = leaf.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(door.Width * 0.5f, door.Height * 0.5f, 0f);
            box.size = new Vector3(door.Width, door.Height, door.Thick);
            var use = Spot<HouseDoor>("Entrada", door.Hinge + new Vector3(door.Width * 0.5f, 0.9f, 0f));
            leaf.gameObject.AddComponent<ClosedToHands>();
            use.Leaf = leaf.transform;
            use.Body = box;
            Door = use;
        }

        private void Lamp(Vector3 at, Color colour, float range, float strength, bool indoor)
        {
            var light = Spot<Light>(indoor ? "Luz de dentro" : "Lampião da casa", at);
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            if (!indoor)
            {
                _outdoor.Add(light);
                return;
            }
            _indoor.Add(light);
            _strength.Add(strength);
        }

        private void Tread(Vector3 at, float reach, float strength)
        {
            var p = transform.TransformPoint(at) - _world.Origin;
            _world.AddContact(p.x, p.z, reach, strength);
        }

        private void Reward(Vector3 at, float yaw)
        {
            var (kind, tier, material) = Site.Kind == BuildingKind.Barn ? (WeaponClass.OneHanded, 2, "ambar") : Site.Look == 2 ? (WeaponClass.Bow, 2, "topazio") : (WeaponClass.Shield, 2, "ambar");
            Chests.Add(TrialChest.Place(transform, transform.TransformPoint(at), Site.Yaw + yaw, Site.Name, kind, tier, material));
        }

        private ParticleSystem Smoke(Vector3 at)
        {
            var go = new GameObject("Fumaça da chaminé");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.62f, 0.92f);
            main.maxParticles = 84;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 9.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 0.16f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 4.2f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(new Color(0.80f, 0.77f, 0.74f), 0f), new GradientColorKey(new Color(0.95f, 0.95f, 0.97f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.07f), new GradientAlphaKey(0.34f, 0.50f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.maxParticleSize = 1.5f;
            FireLook.Smoke(ps, true);
            // The column wavers on its own before the wind takes it.
            var turbulence = ps.noise;
            turbulence.enabled = true;
            turbulence.strength = 0.22f;
            turbulence.frequency = 0.34f;
            turbulence.scrollSpeed = 0.25f;
            turbulence.damping = true;
            ps.Play();
            return ps;
        }

        private static readonly int Wind = Shader.PropertyToID("_ZxWind");

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            var away = Mathf.Max(0f, Vector3.Distance(eye, transform.position) - Site.Width * 0.5f);
            // A few metres of slack, so nothing flickers when the hero paces around the line.
            var near = away < (_isNear == true ? NearReach + 5f : NearReach);
            if (near != _isNear)
            {
                _isNear = near;
                foreach (var r in _near) r.forceRenderingOff = !near;
                foreach (var r in _far) r.forceRenderingOff = near;
            }
            var yard = away < (_isYard == true ? 118f : 112f);
            if (yard != _isYard)
            {
                _isYard = yard;
                foreach (var r in _yard) r.forceRenderingOff = !yard;
            }
            var reach = Site.Kind == BuildingKind.Barn ? 70f : RoomReach;
            var open = away < (_isOpen == true ? reach + 3f : reach);
            if (open != _isOpen)
            {
                _isOpen = open;
                foreach (var r in _rooms) r.forceRenderingOff = !open;
            }

            var sky = AtmosphereController.Current;
            var sun = sky == null ? 1f : sky.SunHeight;
            var night = Mathf.InverseLerp(0.24f, -0.06f, sun);
            // The lamps inside reach through walls, so they only burn while somebody looks from inside.
            var inside = open && Room.Depth(eye) > 0f ? 1f : 0f;
            _glow = Mathf.MoveTowards(_glow, inside, Time.deltaTime * 4f);
            for (var i = 0; i < _indoor.Count; i++)
            {
                var light = _indoor[i];
                light.enabled = _glow > 0.01f;
                if (!light.enabled) continue;
                var fire = i == 0 && Pot != null;
                var flicker = fire ? 0.86f + 0.13f * Mathf.Sin(Time.time * 7.9f) * Mathf.Sin(Time.time * 3.1f) + 0.07f * Mathf.Sin(Time.time * 13.3f) : 0.98f + 0.03f * Mathf.Sin(Time.time * 3.3f + i * 2f);
                light.intensity = _glow * _strength[i] * flicker * Mathf.Lerp(1.05f, 1.12f, night);
            }
            var lit = night * Mathf.InverseLerp(75f, 48f, away) * (1f - _glow);
            for (var i = 0; i < _outdoor.Count; i++)
            {
                _outdoor[i].enabled = lit > 0.002f;
                if (_outdoor[i].enabled) _outdoor[i].intensity = lit * (1.65f + 0.12f * Mathf.Sin(Time.time * 2.7f + i * 1.9f));
            }

            if (_smoke == null) return;
            var wind = Shader.GetGlobalVector(Wind);
            var drift = _smoke.velocityOverLifetime;
            drift.x = wind.x * (0.35f + 0.75f * wind.z);
            drift.z = wind.y * (0.35f + 0.75f * wind.z);
        }
    }

    /// <summary>A front door: swings into the house on the use key and stays as it was left.</summary>
    internal sealed class HouseDoor : Interactable
    {
        internal Transform Leaf;
        internal Collider Body;
        internal bool Open { get; private set; }
        private float _turn;
        private const float Wide = 92f;

        private void Awake() => Range = 1.9f;

        public override string Prompt => Open ? "Fechar a porta" : "Abrir a porta";

        public override void Interact(PlayerCharacter player) => Swing(!Open);

        /// <summary>Opens or closes it, by the hero's hand or a villager's.</summary>
        internal void Swing(bool open)
        {
            if (Open == open) return;
            Open = open;
            // Nobody is pushed by a door on the move.
            Body.enabled = false;
        }

        /// <summary>For the captures and tests: sets the door without waiting.</summary>
        internal void Set(bool open)
        {
            Open = open;
            _turn = open ? Wide : 0f;
            Leaf.localRotation = Quaternion.Euler(0f, _turn, 0f);
            Body.enabled = true;
        }

        private void Update()
        {
            var goal = Open ? Wide : 0f;
            if (Mathf.Approximately(_turn, goal)) return;
            var left = Mathf.Abs(goal - _turn);
            _turn = Mathf.MoveTowards(_turn, goal, Time.deltaTime * Mathf.Lerp(45f, 190f, Mathf.Clamp01(left / 40f)));
            Leaf.localRotation = Quaternion.Euler(0f, _turn, 0f);
            if (!Mathf.Approximately(_turn, goal)) return;
            Body.enabled = true;
        }
    }

    /// <summary>The board by a tavern: every reading tells one more thing about the valley.</summary>
    internal sealed class NoticeBoard : Interactable
    {
        private string[] _notes = new string[0];
        private int _next;

        internal int Read { get; private set; }

        private void Awake() => Range = 2.2f;

        internal void Setup(BuildingSite site)
        {
            var common = new[]
            {
                "“Quem descer à Lapa da Mãe-d'Água, no pé da mesa do nordeste, leve tocha e coragem. Tem luz caindo do teto e goblin fazendo sopa.”",
                "“No morro do sudoeste, as Ruínas dos Sete Sinos amanheceram com fogo aceso. Não fomos nós.”"
            };
            _notes = site.Look == 0
                ? new[] { "“Procura-se carroça. Última vez vista sem uma roda, com as laranjas todas no mato.”", common[0], "“A Vó Jurema aluga cama e não aceita bota suja. O casão amarelo da praça.”", common[1], "“Tacho novo na lareira: traga o que colheu, o fogo é de todos.”" }
                : site.Look == 1
                    ? new[] { common[1], "“Cuidado nas margens do Lago Espelho: geleca grudou, pule e sacuda.”", "“O lago é fundo de verdade. Quem mergulhar, conte o que viu na barca afundada.”", common[0], "“Cama quente na Ponte: suba a escada do balcão.”" }
                    : new[] { "“Passo fechado para carroça. A pé, vá de capa: venta e chove sem aviso.”", common[0], "“Os barqueiros guardam boa madeira no casão acima do trapiche.”", common[1], "“O paiol da fazenda, no sudeste, tem mais que feno lá em cima.”" };
        }

        public override string Prompt => "Ler os recados";

        public override void Interact(PlayerCharacter player)
        {
            if (_notes.Length == 0) return;
            player.Tell($"Quadro de recados ({_next + 1} de {_notes.Length})", _notes[_next]);
            _next = (_next + 1) % _notes.Length;
            Read++;
        }
    }
}
