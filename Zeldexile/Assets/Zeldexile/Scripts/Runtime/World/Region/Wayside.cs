using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.World.Region
{
    /// <summary>Furnishes the sites of <see cref="ValleySites"/>: statues and ruins of the Antigos, the carts, tents and
    /// stalls of the orchard people, road lanterns. Each site is one mesh of wood and cloth plus its sculptures.</summary>
    internal static partial class Wayside
    {
        private static readonly Color CloudWhite = new Color(0.93f, 0.85f, 0.67f, 0.63f), BrickRed = new Color(0.74f, 0.23f, 0.12f, 0.63f);
        private static readonly Color DeepTeal = new Color(0.07f, 0.43f, 0.44f, 0.63f), Gold = new Color(0.93f, 0.62f, 0.16f, 0.63f);
        private static readonly Color Moss = new Color(0.36f, 0.43f, 0.22f, 0.63f), Night = new Color(0.12f, 0.21f, 0.34f, 0.63f);
        private static readonly Color Orange = new Color(0.97f, 0.50f, 0.09f, 0.3f), Pear = new Color(0.83f, 0.78f, 0.25f, 0.3f);
        private static readonly Color Nut = new Color(0.52f, 0.24f, 0.11f, 0.3f);

        /// <summary>Builds every site. Call before the ground is shaded: each piece leaves worn earth under it.</summary>
        internal static void Build(RegionWorld world, Transform root)
        {
            var sites = ValleySites.Of(world.Data.id);
            if (sites.Count == 0) return;
            var parent = new GameObject("Beira do caminho").transform;
            parent.SetParent(root, false);
            var owner = parent.gameObject;
            var kit = new Kit
            {
                World = world,
                Stone = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/Sundial")) { name = "Pedra dos Antigos" }),
                Carved = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/Sundial")) { name = "Pedra lavrada" }),
                Wood = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/Camp")) { name = "Madeira e lona" }),
                Air = RegionAssets.Own(owner, new Material(Shader.Find("Zeldexile/CampAir")) { name = "Halos e contato" }),
                Night = owner.AddComponent<NightLamps>()
            };
            kit.Wood.SetFloat("_Hearth", 0f);
            kit.Carved.SetFloat("_Weather", 0.42f);
            kit.Night.Eye = world.Player != null ? world.Player.transform : null;
            for (var i = 0; i < sites.Count; i++) new Place(kit, sites[i], parent, i).Build();
            kit.Night.Collect();
        }

        private sealed class Kit
        {
            internal RegionWorld World;
            internal Material Stone, Carved, Wood, Air;
            internal NightLamps Night;
        }

        /// <summary>Lights every lantern at dusk. Only the ones near the hero cost a light pass.</summary>
        internal sealed class NightLamps : MonoBehaviour
        {
            internal Transform Eye;
            private Light[] _lights = new Light[0];

            // The name of an object is a new string each time it is asked for: once is enough.
            internal void Collect() => _lights = System.Array.FindAll(GetComponentsInChildren<Light>(true), light => light.name == LampName);

            private void Update()
            {
                var sky = AtmosphereController.Current;
                var night = sky == null ? 0f : Mathf.InverseLerp(0.24f, -0.06f, sky.SunHeight);
                for (var i = 0; i < _lights.Length; i++)
                {
                    var light = _lights[i];
                    if (light == null) continue;
                    var near = Eye == null ? 1f : Mathf.InverseLerp(75f, 48f, Vector3.Distance(Eye.position, light.transform.position));
                    var glow = night * near;
                    light.enabled = glow > 0.002f;
                    if (light.enabled) light.intensity = glow * (1.75f + 0.12f * Mathf.Sin(Time.time * 2.7f + i * 1.9f)) * Mathf.Min(1f, light.range / 7.5f);
                }
            }
        }

        private const string LampName = "Lampião";

        /// <summary>A moored canoe rides the small waves.</summary>
        internal sealed class Mooring : MonoBehaviour
        {
            private Vector3 _rest;
            private Quaternion _turn;

            private void Start()
            {
                _rest = transform.localPosition;
                _turn = transform.localRotation;
            }

            private void Update()
            {
                var t = Time.time;
                transform.localPosition = _rest + Vector3.up * (0.018f * Mathf.Sin(t * 1.1f) + 0.010f * Mathf.Sin(t * 1.9f));
                transform.localRotation = _turn * Quaternion.Euler(0.7f * Mathf.Sin(t * 0.9f), 1.4f * Mathf.Sin(t * 0.37f), 1.5f * Mathf.Sin(t * 1.23f));
            }
        }

        private sealed partial class Place
        {
            private readonly Kit _kit;
            private readonly RegionWorld _world;
            private readonly ValleySite _site;
            private readonly Transform _root;
            private readonly CampCraft _craft;

            internal Place(Kit kit, ValleySite site, Transform parent, int index)
            {
                _kit = kit;
                _world = kit.World;
                _site = site;
                _root = new GameObject(NameOf(site.Kind)).transform;
                _root.SetParent(parent, false);
                _root.position = _world.WorldAt(site.U, site.V);
                _craft = new CampCraft(_world, _root.position, 31 * index + 7) { Loosens = true };
                _craft.Face(site.Yaw);
                _craft.Wear = (at, reach) => _world.AddContact(site.U + at.x, site.V + at.z, reach, 0.62f);
            }

            private static string NameOf(ValleySiteKind kind)
            {
                switch (kind)
                {
                    case ValleySiteKind.TravellersRest: return "Pouso da Laranjeira";
                    case ValleySiteKind.Market: return "Feira dos pomareiros";
                    case ValleySiteKind.Guardian: return "Guardiã do Sino Rachado";
                    case ValleySiteKind.DawnCourt: return "Terreiro da Aurora";
                    case ValleySiteKind.FallenHead: return "O Antigo adormecido";
                    case ValleySiteKind.WestRuin: return "Ruína das corujas";
                    case ValleySiteKind.KitchenGarden: return "Roça da Vó Jurema";
                    case ValleySiteKind.Woodcutter: return "Rancho do lenhador";
                    case ValleySiteKind.LostCart: return "Carroça perdida";
                    case ValleySiteKind.Hives: return "Meliponário";
                    case ValleySiteKind.Lookout: return "Posto de vigia";
                    case ValleySiteKind.Pier: return "Trapiche do lago";
                    case ValleySiteKind.Capybaras: return "Capivaras de pedra";
                    case ValleySiteKind.RisingHand: return "A mão do lago";
                    case ValleySiteKind.Jaguar: return "Onça da entrada";
                    case ValleySiteKind.Well: return "Poço da Sexta Badalada";
                    case ValleySiteKind.NorthStones: return "Pedras do norte";
                    case ValleySiteKind.DroverCamp: return "Pouso dos tropeiros";
                    case ValleySiteKind.Harvest: return "Carro da colheita";
                    case ValleySiteKind.PassShrine: return "Mastro do passo";
                    case ValleySiteKind.Owl: return "Coruja de pedra";
                    case ValleySiteKind.Signpost: return "Placa de caminho";
                    case ValleySiteKind.Encampment: return Encampment.Name;
                    case ValleySiteKind.Square: return "Poço da vila";
                    default: return SouthName(kind) ?? "Lampião da trilha";
                }
            }

            /// <summary>A sculpture at metres to the right and front of the site, sunk into uneven ground.</summary>
            private void Carve(string name, float x, float z, float yaw, float scale = 1f, float sink = 0f, float worn = 1.6f, Quaternion? tilt = null)
            {
                var at = _craft.Spot(x, z, -sink);
                var figure = name == "guardia" || name == "onca" || name == "capivara" || name == "coruja" || name == "cabeca" || name == "mao";
                Sculptures.Place(name, _root, figure ? _kit.Carved : _kit.Stone, _root.position + at, Quaternion.Euler(0f, _site.Yaw + yaw, 0f) * (tilt ?? Quaternion.identity), scale);
                if (worn > 0f) _world.AddContact(_site.U + at.x, _site.V + at.z, worn, 0.5f);
            }

            /// <param name="place">Part of the name each one is saved under.</param>
            private void Fruit(string id, string place, float x, float z)
            {
                var at = _craft.Spot(x, z);
                var material = MaterialCatalog.Find(id);
                if (material != null)
                    _world.SpawnPickup(_root, $"{_world.Data.id}/{_site.Kind}/{place}/{Mathf.RoundToInt(x * 10f)}_{Mathf.RoundToInt(z * 10f)}", material,
                        _root.position + at - Vector3.up * 0.012f, Quaternion.Euler(0f, x * 97f, 0f));
            }

            private void Fire(float x, float z)
            {
                var fire = new GameObject("Fogueira do pouso");
                fire.transform.SetParent(_root, false);
                fire.transform.position = _root.position + _craft.Spot(x, z, -0.02f);
                var trigger = fire.AddComponent<SphereCollider>();
                trigger.radius = 1.2f;
                trigger.isTrigger = true;
                fire.AddComponent<Campfire>();
                CampfireLook.Build(fire.transform, null, _world);
                fire.AddComponent<CookingPot>().Range = 2.8f;
                var at = fire.transform.position - _world.Origin;
                _world.AddContact(at.x, at.z, 2.2f, 0.75f);
            }

            private Vector3[] Run(params (float x, float z)[] corners)
            {
                var feet = new List<Vector3>();
                for (var i = 0; i + 1 < corners.Length; i++)
                {
                    var a = new Vector2(corners[i].x, corners[i].z);
                    var b = new Vector2(corners[i + 1].x, corners[i + 1].z);
                    var count = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 2.1f));
                    for (var k = i == 0 ? 0 : 1; k <= count; k++)
                    {
                        var p = Vector2.Lerp(a, b, (float)k / count);
                        feet.Add(_craft.Spot(p.x, p.y));
                    }
                }
                return feet.ToArray();
            }

            internal void Build()
            {
                var c = _craft;
                if (!BuildSouth()) switch (_site.Kind)
                {
                    case ValleySiteKind.Jaguar:
                        Carve("onca", 0f, 0f, 0f, 0.95f, 0.05f, 2f);
                        break;

                    case ValleySiteKind.TravellersRest:
                        c.Put(-4.6f, -3.2f, 28f, () => c.RoundTent(CloudWhite, DeepTeal), 3f);
                        c.Put(4.4f, -3.6f, -24f, () => c.RidgeTent(BrickRed, Gold), 2.2f);
                        c.Put(5.8f, 2.6f, 118f, () => c.Cart(true), 2.2f);
                        Fire(0f, 0.6f);
                        c.Put(-2.5f, 1.6f, 62f, c.Bench, 1.2f);
                        c.Put(1.2f, -1.9f, 8f, c.Bench, 1.2f);
                        c.Put(-0.6f, -6.4f, 4f, () => c.Washing(4.6f), 0.8f);
                        c.Put(2.1f, -5.3f, 0f, () => c.Barrel(true), 0.8f);
                        c.Put(-1.5f, -4.4f, 12f, c.Pots, 0.9f);
                        c.Put(7.3f, -0.6f, 14f, () => c.Hay(3), 1.5f);
                        c.Put(-6.9f, 1.6f, -18f, () => c.SackPile(3, Nut), 1f);
                        c.Put(-5.4f, 4.6f, 180f, () => c.Mast(3.4f, true), 0.6f);
                        break;

                    case ValleySiteKind.Market:
                        c.Put(-3.4f, -1.8f, 24f, () => c.Stall(BrickRed, CloudWhite, Orange, Pear), 2.4f);
                        c.Put(3.4f, -2.0f, -22f, () => c.Stall(DeepTeal, CloudWhite, Pear, Nut), 2.4f);
                        c.Put(7.0f, 1.8f, -62f, () => c.Cart(false), 2.2f);
                        c.Put(0f, -4.6f, 0f, () => c.Crate(Orange), 0.9f);
                        c.Put(0.75f, -4.9f, 20f, () => c.Crate(Pear), 0.9f);
                        c.Put(-0.9f, -4.7f, 0f, () => c.Barrel(), 0.8f);
                        c.Put(-7.2f, 1.4f, 64f, () => c.Hay(3), 1.5f);
                        c.Put(-5.3f, 3.6f, 40f, c.Bench, 1.1f);
                        c.Put(4.6f, 3.7f, 0f, () => c.Basket(Orange), 0.7f);
                        c.Put(5.2f, 4.1f, 30f, () => c.Basket(Pear), 0.7f);
                        c.Put(-6.4f, -4.4f, 0f, c.Pots, 0.9f);
                        c.Put(6.6f, -4.4f, 0f, () => c.SackPile(4, Nut), 1.1f);
                        foreach (var (x, z) in new[] { (-7.6f, -0.8f), (-0.2f, 4.8f), (7.6f, -0.9f), (0.1f, -6.4f) }) c.Put(x, z, 0f, () => c.Mast(4.3f), 0.5f);
                        Vector3 Top(float x, float z) => c.Spot(x, z, 4.15f);
                        c.Flags(Top(-7.6f, -0.8f), Top(-0.2f, 4.8f), 0.55f);
                        c.Flags(Top(-0.2f, 4.8f), Top(7.6f, -0.9f), 0.55f);
                        c.Flags(Top(0.1f, -6.4f), Top(-0.2f, 4.8f), 0.70f);
                        c.Flags(Top(-7.6f, -0.8f), Top(0.1f, -6.4f), 0.55f);
                        c.Flags(Top(0.1f, -6.4f), Top(7.6f, -0.9f), 0.55f);
                        Fruit("laranja_vale", "fruta_laranja", 1.7f, 2.2f);
                        Fruit("pera_dourada", "fruta_pera", 5.9f, 4.3f);
                        break;

                    case ValleySiteKind.Guardian:
                        Carve("guardia", 0f, -0.6f, 0f, 1.15f, 0.04f, 2.2f);
                        Carve("coluna", -3.3f, -1.9f, 20f, 0.9f, 0.1f);
                        Carve("tambor", 3.1f, -1.4f, 50f, 0.9f, 0.15f);
                        c.Put(0f, 1.15f, 0f, c.Offerings, 1.1f);
                        c.Put(-2.1f, 0.5f, 30f, () => c.Ribbons(2.7f, 15), 0.6f);
                        c.Put(2.6f, 1.2f, -55f, c.Bench, 1.1f);
                        break;

                    case ValleySiteKind.DawnCourt:
                        _world.AddContact(_site.U, _site.V, 7.5f, 0.6f);
                        Carve("arcada", 0f, -5.2f, 0f, 1.05f, 0.1f, 3.2f);
                        Carve("altar", 0f, -0.6f, 0f, 1.15f, 0.03f, 2f);
                        Carve("coluna", -5.0f, -2.2f, 0f, 1.05f, 0.1f);
                        Carve("coluna", 5.1f, -2.0f, 140f, 1.0f, 0.12f);
                        Carve("tambor", 4.8f, 1.9f, 30f, 1.1f, 0.1f);
                        Carve("tambor", 6.1f, 3.2f, 110f, 1.0f, 0.2f, 1.4f, Quaternion.Euler(84f, 0f, 12f));
                        Carve("coluna", -5.2f, 2.4f, 75f, 0.8f, 0.3f);
                        Carve("muro", -7.6f, -5.4f, 64f, 1f, 0.15f, 2.4f);
                        c.Put(1.5f, 1.0f, 20f, c.Offerings, 1f);
                        break;

                    case ValleySiteKind.FallenHead:
                        _world.AddContact(_site.U, _site.V, 5f, 0.6f);
                        Carve("cabeca", 0f, -0.4f, 18f, 1.25f, 0.12f, 3.4f);
                        Carve("tambor", 4.3f, 1.0f, 70f, 0.9f, 0.25f);
                        Carve("tambor", -4.0f, -2.0f, 10f, 0.8f, 0.3f, 1.4f, Quaternion.Euler(80f, 0f, 0f));
                        break;

                    case ValleySiteKind.WestRuin:
                        Carve("muro", -3.6f, -4.4f, 8f, 1f, 0.15f, 2.4f);
                        Carve("muro", 5.4f, -1.2f, -76f, 1f, 0.2f, 2.4f);
                        Carve("altar", 0f, -1.6f, 0f, 1f, 0.04f, 1.8f);
                        Carve("coruja", -2.2f, 0.4f, 14f, 1.1f, 0.05f);
                        Carve("coruja", 2.3f, 0.5f, -14f, 1.1f, 0.05f);
                        Carve("coluna", 3.3f, -5.2f, 33f, 1.1f, 0.1f);
                        c.Put(0f, 0.5f, 0f, c.Offerings, 0.9f);
                        break;

                    case ValleySiteKind.KitchenGarden:
                        c.Put(-2.6f, -2.0f, 0f, () => c.Garden(5, 6.4f), 3.4f);
                        c.Put(-2.6f, 2.0f, 12f, () => c.Scarecrow(5878724), 0.6f);
                        Carve("poco", 4.6f, -1.0f, 0f, 1f, 0.05f, 2f);
                        c.Put(4.6f, -1.0f, 90f, c.WellHead, 0f);
                        c.Put(5.2f, -5.6f, -32f, () => c.RidgeTent(Moss, CloudWhite), 2.2f);
                        c.Put(2.1f, 2.6f, 25f, () => c.Basket(Pear), 0.7f);
                        c.Put(2.8f, 3.1f, 60f, () => c.Crate(Orange), 0.8f);
                        c.Put(7.4f, 2.4f, 150f, () => c.Ladder(2.7f), 0.8f);
                        c.Put(1.6f, -6.6f, 0f, () => c.Barrel(true), 0.8f);
                        c.Put(6.6f, -3.3f, 40f, () => c.Ribbons(2.5f, 12), 0.6f);
                        c.Fence(Run((-6f, 3.4f), (-6.2f, -6.2f), (0.6f, -6.6f)));
                        c.Fence(Run((0.4f, 3.6f), (-4.0f, 3.7f)));
                        break;

                    case ValleySiteKind.Woodcutter:
                        c.Put(-3.0f, -1.6f, 24f, c.LogPile, 1.6f, 0.6f);
                        c.Put(0.2f, 1.0f, 0f, c.ChoppingStump, 1.3f);
                        c.Put(3.4f, -2.2f, -30f, () => c.RidgeTent(DeepTeal, Gold), 2.2f, 0.7f);
                        c.Put(-3.6f, 2.0f, 70f, c.LogPile, 1.6f, 0.6f, 0.8f);
                        c.Put(2.8f, 1.8f, -40f, c.Bench, 1f, 0.8f);
                        Fruit("lenha", "galho_0", 0.9f, 2.2f);
                        Fruit("lenha", "galho_1", -0.9f, -0.8f);
                        Fruit("lenha", "galho_0", -1.6f, 2.9f);
                        break;

                    case ValleySiteKind.DroverCamp:
                        c.Put(-2.8f, -2.2f, 22f, () => c.RidgeTent(Night, Gold), 2.2f, 0.5f);
                        c.Put(3.4f, -1.2f, -50f, () => c.Cart(true), 2.2f, 0.7f);
                        Fire(-0.4f, 2.0f);
                        c.Put(-2.8f, 2.4f, 80f, c.Bench, 1.1f, 0.8f);
                        c.Put(1.0f, -3.6f, 0f, () => c.SackPile(3, Nut), 1f);
                        c.Put(4.8f, 2.6f, 20f, () => c.Hay(2), 1.4f, 0.6f);
                        break;

                    case ValleySiteKind.Lookout:
                        c.Put(0.6f, -2.6f, 180f, c.Spyglass, 0.8f);
                        c.Put(-1.8f, -0.4f, 165f, c.Bench, 1.1f);
                        c.Put(3.0f, 0.2f, -60f, () => c.RidgeTent(Gold, BrickRed), 2.2f);
                        c.Put(-3.2f, -2.8f, 0f, () => c.Mast(4.6f, true), 0.6f);
                        c.Put(-3.4f, 1.6f, 30f, () => c.Barrel(), 0.8f);
                        break;

                    case ValleySiteKind.NorthStones:
                        Carve("coluna", -2.6f, -1.8f, 10f, 1.1f, 0.12f);
                        Carve("coluna", 2.7f, -1.4f, 200f, 0.85f, 0.2f);
                        Carve("coruja", 0f, 0.6f, 0f, 1.25f, 0.05f);
                        Carve("tambor", 3.9f, 1.8f, 20f, 1f, 0.15f);
                        Carve("muro", -1.2f, -4.4f, 4f, 0.9f, 0.2f, 2.2f);
                        break;

                    case ValleySiteKind.LostCart:
                        c.Put(0f, 0f, 24f, c.BrokenCart, 2.6f, 0.9f);
                        foreach (var (x, z) in new[] { (-2.4f, 1.8f), (-3.1f, 0.6f), (-2.0f, 2.8f) }) Fruit("laranja_vale", "fruta_laranja", x, z);
                        foreach (var (x, z) in new[] { (-1.2f, 2.5f), (-3.4f, -0.8f) }) Fruit("pera_dourada", "fruta_pera", x, z);
                        break;

                    case ValleySiteKind.Hives:
                        c.Put(-1.2f, -1.6f, 8f, c.Hives, 2.2f, 0.5f);
                        c.Put(1.2f, -4.4f, -6f, c.Hives, 2.2f, 0.5f);
                        c.Put(3.6f, 0.6f, -50f, c.Bench, 1.1f);
                        c.Put(3.0f, -1.2f, 0f, c.Pots, 0.9f);
                        c.Fence(Run((-5.2f, 2.2f), (-5.4f, -5.6f), (5.2f, -6.2f), (5.4f, 1.6f)));
                        break;

                    case ValleySiteKind.Harvest:
                        c.Put(1.0f, 0f, -34f, () => c.Cart(false), 2.2f, 0.8f);
                        c.Put(-4.4f, -2.4f, 20f, () => c.Hay(3), 1.5f, 0.5f);
                        c.Put(-5.6f, 1.4f, -50f, () => c.Hay(2), 1.4f, 0.5f);
                        c.Put(4.8f, -3.4f, 12f, () => c.Scarecrow(108724), 0.6f);
                        c.Put(4.0f, 2.6f, 0f, () => c.Crate(Pear), 0.8f, 0.7f);
                        c.Put(4.7f, 2.2f, 40f, () => c.Basket(Orange), 0.7f, 0.7f);
                        c.Fence(Run((-8f, 4f), (-8f, -6f), (2f, -7f), (7.4f, -6.2f)));
                        break;

                    case ValleySiteKind.Well:
                        Carve("poco", 0f, -0.4f, 0f, 1f, 0.05f, 2f);
                        c.Put(0f, -0.4f, 90f, c.WellHead, 0f);
                        c.Put(-2.5f, 0.2f, 60f, c.Bench, 1.1f);
                        c.Put(2.1f, 0.6f, 20f, () => c.Barrel(true), 0.8f);
                        c.Put(2.7f, -0.5f, 0f, c.Pots, 0.9f);
                        break;

                    case ValleySiteKind.Square:
                        Carve("lajes", 0f, -0.2f, 14f, 1.04f, 0.03f, 0f);
                        Carve("poco", 0f, 0f, 0f, 1.06f, 0.05f, 2.2f);
                        c.Put(0f, 0f, 90f, c.WellHead, 0f);
                        c.Put(-2.9f, 2.0f, 125f, c.Bench, 1.2f);
                        c.Put(2.9f, 2.0f, -125f, c.Bench, 1.2f);
                        c.Put(-0.4f, -3.2f, 0f, c.Bench, 1.2f);
                        c.Put(1.9f, -1.2f, 20f, () => c.Barrel(true), 0.8f);
                        c.Put(2.5f, -0.5f, 0f, c.Pots, 0.8f);
                        c.Put(-5.2f, 4.0f, 0f, () => c.Mast(4.2f, true), 0.6f);
                        c.Put(5.2f, 4.0f, 180f, () => c.Mast(4.2f, true), 0.6f);
                        c.Put(-5.0f, -5.0f, 0f, () => c.Mast(4.2f), 0.6f);
                        c.Put(5.4f, -5.0f, 0f, () => c.Mast(4.2f), 0.6f);
                        Vector3 Rope(float x, float z) => c.Spot(x, z, 4.05f);
                        c.Flags(Rope(-5.2f, 4.0f), Rope(5.4f, -5.0f), 0.7f);
                        c.Flags(Rope(5.2f, 4.0f), Rope(-5.0f, -5.0f), 0.5f);
                        c.Put(-4.9f, -1.4f, 82f, () => c.Stall(Gold, CloudWhite, Pear, Orange), 2.2f);
                        c.Put(-3.2f, -4.9f, 10f, () => c.Crate(Orange), 0.8f);
                        c.Put(-2.4f, -5.2f, -14f, () => c.Crate(Pear), 0.8f);
                        c.Put(5.6f, -0.8f, -86f, c.HitchingRail, 1.2f);
                        c.Put(5.0f, -3.2f, 24f, () => c.Hay(2), 1.3f);
                        foreach (var (x, z) in new[] { (-3.7f, 3.5f), (3.7f, 3.5f), (1.6f, -3.3f) }) c.Put(x, z, 0f, () => c.FlowerBox(0.62f, true), 0.6f);
                        Fruit("pera_dourada", "fruta_pera", -2.2f, 3.0f);
                        break;

                    case ValleySiteKind.PassShrine:
                        c.Put(0f, -0.8f, 0f, () => c.Ribbons(3.6f, 26), 0.8f);
                        c.Put(0f, 0.6f, 0f, c.Offerings, 0.9f, 0.8f);
                        Carve("coluna", -2.4f, -1.8f, 0f, 0.9f, 0.15f);
                        c.Put(2.3f, 0f, -70f, c.Bench, 1.1f, 0.8f);
                        break;

                    case ValleySiteKind.Pier:
                        // Deck half a metre above the lake, whatever the shore does below it.
                        var foot = c.Spot(0f, 0f).y;
                        var deck = LakeLevel + 0.55f - foot;
                        c.Put(0f, 0f, 0f, () => c.Pier(12.5f, deck, (x, z) => c.Spot(x, z).y - foot), 0f);
                        c.Put(-4.4f, -5.0f, 30f, c.FishRack, 1.4f);
                        c.Put(4.6f, -5.4f, -30f, () => c.RidgeTent(CloudWhite, DeepTeal), 2.2f);
                        c.Put(-2.4f, -3.4f, 0f, () => c.Barrel(), 0.8f);
                        c.Put(-6.2f, -1.6f, 104f, () => c.Canoe(new Color(0.10f, 0.38f, 0.40f, 0f)), 1.6f, 0.9f);
                        Moored(2.0f, 7.2f, 6f);
                        break;

                    case ValleySiteKind.Capybaras:
                        Carve("capivara", 0f, -3.4f, 12f, 1.6f, 0.05f, 1.6f);
                        Carve("capivara", 2.1f, -2.6f, -28f, 1.0f, 0.05f, 1.2f);
                        Carve("capivara", -1.7f, -2.2f, 40f, 0.72f, 0.04f, 1f);
                        Carve("capivara", 1.2f, 1.6f, 5f, 1.2f, 0.12f, 1f);
                        break;

                    case ValleySiteKind.RisingHand:
                        Carve("mao", 0f, 8.5f, 172f, 1.7f, 0.1f, 0.5f);
                        Carve("tambor", -3.4f, 4.2f, 30f, 1f, 0.2f, 0.5f);
                        break;

                    case ValleySiteKind.Encampment:
                        Camp();
                        break;

                    case ValleySiteKind.Corral:
                        Pasture();
                        break;

                    case ValleySiteKind.Owl:
                        Carve("coruja", 0f, 0f, 0f, 0.85f, 0.04f, 1.3f);
                        break;

                    case ValleySiteKind.Signpost:
                        var planks = Signage.At(_world.Data, _site.U, _site.V);
                        var headings = new float[planks.Count];
                        for (var i = 0; i < headings.Length; i++) headings[i] = planks[i].Bearing - _site.Yaw;
                        c.Put(0f, 0f, 0f, () => c.Signpost(headings), 0.7f);
                        _root.gameObject.AddComponent<Signboard>().Setup(planks);
                        break;

                    default:
                        c.Put(0f, 0f, 0f, c.LampPost, 0.7f);
                        break;
                }

                Solidify(_root, c, _root.position);
                Show(_root, c, _root.name);
                foreach (var lamp in c.Lamps) Light(lamp);
            }

            /// <summary>The lake in the axes of the site.</summary>
            private float LakeLevel => _world.Origin.y - _root.position.y;

            private void Moored(float x, float z, float yaw, Color? trim = null, bool skiff = false)
            {
                var canoe = new GameObject("Canoa").transform;
                canoe.SetParent(_root, false);
                var at = _craft.Spot(x, z);
                canoe.localPosition = new Vector3(at.x, LakeLevel - 0.10f, at.z);
                canoe.localRotation = Quaternion.Euler(0f, _site.Yaw + yaw, 0f);
                var hull = new CampCraft(null, Vector3.zero, 91);
                if (skiff) hull.Skiff(trim ?? PaintBlue, PaintWhite);
                else hull.Canoe(trim ?? new Color(0.70f, 0.22f, 0.12f, 0f));
                Solidify(canoe, hull, Vector3.zero);
                Show(canoe, hull, "Canoa");
                var body = canoe.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                canoe.gameObject.AddComponent<Mooring>();
            }

            private void Solidify(Transform parent, CampCraft craft, Vector3 _)
            {
                if (craft.Blocks.Count == 0) return;
                var solids = new GameObject("Apoios").transform;
                solids.SetParent(parent, false);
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
                    if (!block.Holds) go.AddComponent<NoHolds>();
                }
            }

            private void Show(Transform parent, CampCraft craft, string name)
            {
                Mount(parent, craft.Solid, _kit.Wood, name, 0.007f, true);
                // The soft shade under each piece only matters up close; the halos carry far at night.
                Mount(parent, craft.Haze, _kit.Air, "Sombra de contato", 0.11f, false);
                Mount(parent, craft.Halos, _kit.Air, "Halos", 0.006f, false);
            }

            private static void Mount(Transform parent, StylizedTree.Builder source, Material material, string name, float until, bool shadow)
            {
                if (source.Vertices.Count == 0) return;
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var mesh = RegionAssets.Own(go, StylizedTree.Finish(source, name));
                var bounds = mesh.bounds;
                bounds.Expand(1f);
                mesh.bounds = bounds;
                mesh.UploadMeshData(true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (!shadow) renderer.shadowCastingMode = ShadowCastingMode.Off;
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(until, new Renderer[] { renderer }) });
                lod.RecalculateBounds();
            }

            private void Light(Vector3 at, float reach = 7.5f)
            {
                var light = new GameObject(LampName).AddComponent<Light>();
                light.transform.SetParent(_root, false);
                light.transform.localPosition = at;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.70f, 0.33f);
                light.range = reach;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                light.enabled = false;
            }
        }
    }

    /// <summary>A signpost one can read: which way each place lies and how far.</summary>
    internal sealed class Signboard : Interactable
    {
        internal IReadOnlyList<Signage.Plank> Planks { get; private set; } = new Signage.Plank[0];

        private void Awake() => Range = 2.2f;

        internal void Setup(IReadOnlyList<Signage.Plank> planks) => Planks = planks;

        public override string Prompt => "Ler a placa";

        public override void Interact(PlayerCharacter player)
        {
            player.Tell("Placa do caminho", string.Join("\n", Planks));
        }
    }
}
