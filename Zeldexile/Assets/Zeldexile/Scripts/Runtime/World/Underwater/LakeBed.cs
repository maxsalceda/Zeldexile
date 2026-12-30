using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.World.Region;

namespace Zeldexile.World.Underwater
{
    /// <summary>A light down where the sun does not reach. It shows on whatever is near it and as a glow in the water
    /// (Underwater.shader); it costs nothing to a dry camera.</summary>
    internal struct DeepLamp
    {
        public Vector3 At;
        public float Reach;
        public Color Tint;
    }

    /// <summary>
    /// Everything on the bed of the lake: meadows of water plants, boulders and scree, the drowned forest, sponges, and
    /// the places of <see cref="LakeSites"/>. What lies in the shallows is drawn like the rest of the valley; the rest only
    /// while the camera is in the water or about to enter it, because from above the lake hides it.
    /// </summary>
    public sealed class LakeBed : MonoBehaviour
    {
        /// <summary>Deeper than this (m), nothing is seen from above the surface.</summary>
        private const float Hidden = 3.4f;
        private const float Tile = 1.75f;

        private RegionWorld _world;
        private InstancedNature _deep;
        private readonly List<Renderer> _pieces = new List<Renderer>();
        private readonly List<(Vector3 at, float force)> _springs = new List<(Vector3, float)>();
        private ParticleSystem _bubbles;
        private float _due;
        private bool _shown = true;
        private Bounds _basin;

        /// <summary>Boulders, logs and trunks: region metres and radius. Animals of the bed rest beside them, not inside.</summary>
        internal readonly List<Vector3> Bulk = new List<Vector3>();

        /// <summary>Plants and stones on the bed, for the report and the captures.</summary>
        public int Count { get; private set; }
        public bool Shown => _shown;

        public static LakeBed Build(RegionWorld world, Transform root)
        {
            if (world.Water?.LakeSurface == null || world.Data.lake == null) return null;
            var bed = new GameObject("Fundo do lago").AddComponent<LakeBed>();
            bed.transform.SetParent(root, false);
            bed._world = world;
            bed.Raise();
            return bed;
        }

        private void Raise()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _deep = new GameObject("Natureza do fundo").AddComponent<InstancedNature>();
            _deep.transform.SetParent(transform, false);
            var sea = _world.Data.lake.sea;
            _basin = sea ? _world.Water.LakeVolume.GetComponent<BoxCollider>().bounds : _world.Water.LakeSurface.GetComponentInChildren<Renderer>().bounds;
            var sites = LakeSites.For(_world.Data.id);
            foreach (var site in sites) Stand(site);
            if (sea) SowSea();
            else Sow(sites);
            _bubbles = Bubbles.Create("Nascentes", transform, 700);
            Debug.Log($"Exzel: fundo do {(sea ? "mar" : "lago")} com {Count} plantas e pedras em {watch.ElapsedMilliseconds} ms.");
            Show(false);
        }

        private void OnDestroy() => UnderwaterView.Lamps.Clear();

        // ---------------------------------------------------------------- what grows

        private sealed class Crop
        {
            public InstancedNature.Kind Shallow, Deep;
            public float Radius;
        }

        private Crop Plant(string name, Mesh near, Mesh far, float lod, float reach, float radius, float wind = -1f, bool shadows = false)
        {
            InstancedNature.Kind Kind(InstancedNature nature) => nature.AddKind(new InstancedNature.Kind
            {
                Name = "lago " + name, Near = near, Far = far, LodDistance = lod, DrawDistance = reach, Outline = false, CastShadows = shadows, WindStrength = wind
            });
            return new Crop { Shallow = Kind(_world.Nature), Deep = Kind(_deep), Radius = radius };
        }

        private void Put(Crop crop, float u, float v, float sink, Quaternion turn, Vector3 size)
        {
            var h = _world.Field.Height(u, v);
            var at = _world.Origin + new Vector3(u, h - sink, v);
            var deep = -h > Hidden;
            (deep ? _deep : _world.Nature).Add(deep ? crop.Deep : crop.Shallow, Matrix4x4.TRS(at, turn, size), crop.Radius * Mathf.Max(size.x, size.y));
            Count++;
        }

        private void Sow(IReadOnlyList<LakeSite> sites)
        {
            var field = _world.Field;
            var seed = _world.Data.seed + 811;
            Crop[] Two(string name, System.Func<int, bool, Mesh> mesh, float lod, float reach, float radius) => new[]
            {
                Plant(name + " 0", mesh(0, false), mesh(0, true), lod, reach, radius), Plant(name + " 1", mesh(1, false), mesh(1, true), lod, reach, radius)
            };
            var elodea = Two("elodea", WaterPlants.Elodea, 13f, 74f, 3.4f);
            var cabomba = Two("cabomba", WaterPlants.Cabomba, 9f, 52f, 1.4f);
            var ribbons = Two("valisneria", WaterPlants.Ribbons, 13f, 58f, 1.7f);
            var sword = Two("espada", WaterPlants.Sword, 14f, 58f, 1.3f);
            var wort = Plant("carofícea", WaterPlants.Stonewort(false), WaterPlants.Stonewort(true), 8f, 40f, 0.9f);
            var sponge = new[]
            {
                Plant("cauxi 0", WaterPlants.Sponge(0), null, 0f, 46f, 0.7f, 0f), Plant("cauxi 1", WaterPlants.Sponge(1), null, 0f, 46f, 0.7f, 0f),
                Plant("cauxi 2", WaterPlants.Sponge(2), null, 0f, 46f, 0.7f, 0f)
            };
            Crop Rock(string model, float lod, float reach, float radius, bool shadows) =>
                Plant(model, NatureMeshes.Get(model), NatureMeshes.Get(model + "_lod"), lod, reach, radius, 0f, shadows);
            var boulders = new[] { Rock("rocha_grande_0", 45f, 95f, 1.3f, true), Rock("rocha_grande_1", 45f, 95f, 1.3f, true), Rock("rocha_grande_2", 45f, 95f, 1.3f, true) };
            var rocks = new[] { Rock("rocha_0", 26f, 75f, 1.1f, true), Rock("rocha_1", 26f, 75f, 1.1f, true), Rock("rocha_2", 26f, 75f, 1.1f, true) };
            var pebbles = new[] { Rock("seixo_0", 0f, 34f, 0.8f, false), Rock("seixo_1", 0f, 34f, 0.8f, false), Rock("seixo_2", 0f, 34f, 0.8f, false) };
            foreach (var p in pebbles) { p.Shallow.Far = p.Deep.Far = null; }
            var trees = new[]
            {
                Plant("afogada 0", WaterPlants.DrownedTree(0, false), WaterPlants.DrownedTree(0, true), 26f, 90f, 11f, -1f, true),
                Plant("afogada 1", WaterPlants.DrownedTree(1, false), WaterPlants.DrownedTree(1, true), 26f, 90f, 11f, -1f, true),
                Plant("afogada 2", WaterPlants.DrownedTree(2, false), WaterPlants.DrownedTree(2, true), 26f, 90f, 11f, -1f, true)
            };
            var logs = new[]
            {
                Plant("tronco 0", NatureMeshes.Get("tronco_caido_0"), null, 0f, 70f, 3f, 0f, true), Plant("tronco 1", NatureMeshes.Get("tronco_caido_1"), null, 0f, 70f, 3f, 0f, true)
            };

            var solids = new GameObject("Pedras do fundo").transform;
            solids.SetParent(transform, false);
            var origin = _world.Origin;
            int u0 = (int)((_basin.min.x - origin.x) / Tile), u1 = (int)((_basin.max.x - origin.x) / Tile) + 1;
            int v0 = (int)((_basin.min.z - origin.z) / Tile), v1 = (int)((_basin.max.z - origin.z) / Tile) + 1;
            for (var j = v0; j <= v1; j++)
            for (var i = u0; i <= u1; i++)
            {
                float R(int n) => RegionMath.Hash01(seed, i, j, n);
                float u = (i + R(0)) * Tile, v = (j + R(1)) * Tile;
                if (!field.Contains(u, v)) continue;
                ref var sample = ref field.Nearest(u, v);
                if (sample.Water != WaterKind.Lake) continue;
                var depth = -field.Height(u, v);
                if (depth < 1.25f) continue;
                var taken = false;
                foreach (var site in sites)
                {
                    float du = u - site.U, dv = v - site.V, reach = site.Footprint;
                    if (du * du + dv * dv < reach * reach) { taken = true; break; }
                }
                if (taken) continue;

                var flat = field.NormalY(u, v);
                var turn = Quaternion.Euler(0f, R(2) * 360f, 0f);
                var meadow = 0.5f + 0.5f * RegionMath.Fbm(u * 0.045f, v * 0.045f, seed + 1, 3);
                var grove = 0.5f + 0.5f * RegionMath.Fbm(u * 0.030f + 40f, v * 0.030f, seed + 2, 3);
                var rough = 0.5f + 0.5f * RegionMath.Fbm(u * 0.060f, v * 0.060f + 90f, seed + 3, 3);
                var pick = R(3);
                var size = Mathf.Lerp(0.72f, 1.25f, R(4));

                // Stones first: scree at the foot of the walls, fields of boulders, pebbles in the shallows.
                var steep = 1f;
                for (var k = 0; k < 4; k++) steep = Mathf.Min(steep, field.NormalY(u + (k == 0 ? 6f : k == 1 ? -6f : 0f), v + (k == 2 ? 6f : k == 3 ? -6f : 0f)));
                var stone = 0.012f + 0.20f * RegionMath.SmoothStep(0.90f, 0.62f, steep) + 0.20f * RegionMath.SmoothStep(0.60f, 0.72f, rough);
                if (sample.RockyShore > 0.4f) stone += 0.05f;
                if (pick < stone && flat > 0.80f)
                {
                    var roll = R(5);
                    var big = depth > 5f && roll < 0.13f;
                    var group = big ? boulders : roll < 0.50f ? rocks : pebbles;
                    var k = (int)(R(6) * 2.99f);
                    var s = big ? Mathf.Lerp(1.1f, 3.0f, R(7) * R(7)) : roll < 0.50f ? Mathf.Lerp(0.45f, 1.25f, R(7)) : Mathf.Lerp(0.8f, 1.5f, R(7));
                    var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, _world.GroundNormal(u, v)), 0.6f) * turn * Quaternion.Euler(R(8) * 20f - 10f, 0f, R(9) * 20f - 10f);
                    Put(group[k], u, v, s * (big ? 0.30f : 0.14f), tilt, Vector3.one * s);
                    if (big || roll < 0.50f && s > 0.8f) Solid(solids, group[k].Deep.Near, u, v, s * (big ? 0.30f : 0.14f), tilt, s);
                    if (roll < 0.50f) Bulk.Add(new Vector3(u, v, s * 1.05f));
                    // Sponges sit on the lee of the big ones.
                    if (big && depth > 7f && R(10) < 0.7f)
                    {
                        var a = R(11) * 6.283f;
                        Put(sponge[(int)(R(12) * 2.99f)], u + Mathf.Cos(a) * s * 0.95f, v + Mathf.Sin(a) * s * 0.85f, 0f, turn, Vector3.one * Mathf.Lerp(0.8f, 1.7f, R(13)));
                    }
                    continue;
                }

                if (flat < 0.72f) continue;
                pick = R(14);
                // The drowned forest: on the north-western plain and in the northern basin.
                var forest = Mathf.Max(Patch(u, v, 762f, 516f, 52f, 17f), Mathf.Max(Patch(u, v, 858f, 640f, 17f, 26f), Patch(u, v, 760f, 670f, 26f, 8f)));
                if (depth > 12f && pick < 0.055f * forest)
                {
                    var s = Mathf.Lerp(0.75f, 1.15f, R(15));
                    var k = (int)(R(16) * 2.99f);
                    var lean = turn * Quaternion.Euler(R(17) * 14f - 7f, 0f, R(18) * 14f - 7f);
                    Put(trees[k], u, v, 0f, lean, Vector3.one * s);
                    Post(solids, u, v, lean, s);
                    Bulk.Add(new Vector3(u, v, 1.1f));
                    continue;
                }
                if (depth > 6f && pick < 0.055f * forest + 0.0022f)
                {
                    Bulk.Add(new Vector3(u, v, 2.4f));
                    Put(logs[(int)(R(16) * 1.99f)], u, v, 0.05f, Quaternion.FromToRotation(Vector3.up, _world.GroundNormal(u, v)) * turn, Vector3.one * Mathf.Lerp(0.9f, 1.4f, R(15)));
                    continue;
                }

                var kind = (int)(R(19) * 1.99f);
                pick = R(20);
                if (depth < 3.6f)
                {
                    // The shelf: open sand between tufts of ribbon grass and swords.
                    if (meadow > 0.53f && pick < 0.62f) Put(ribbons[0], u, v, 0f, turn, Vector3.one * (size * Mathf.Clamp(depth * 0.55f, 0.6f, 1.1f)));
                    else if (grove > 0.53f && pick < 0.34f) Put(sword[kind], u, v, 0f, turn, Vector3.one * size);
                    else if (pick > 0.985f) Put(cabomba[kind], u, v, 0f, turn, Vector3.one * size);
                }
                else if (depth < 12f)
                {
                    // Tall groves of elodea with a skirt of plumes and swords, then meadows; bare lanes in between to swim along.
                    if (grove > 0.545f && pick < 0.74f)
                        Put(elodea[kind], u, v, 0f, turn, new Vector3(size, size * Mathf.Clamp((depth - 1.6f) / 3.1f, 0.6f, 1.75f) * Mathf.Lerp(0.75f, 1.1f, R(21)), size));
                    else if (grove > 0.49f && pick < 0.52f) Put(pick < 0.30f ? cabomba[meadow > 0.52f ? 1 : 0] : sword[kind], u, v, 0f, turn, Vector3.one * size);
                    else if (meadow > 0.52f && pick < 0.70f) Put(ribbons[kind], u, v, 0f, turn, Vector3.one * size);
                    else if (pick < 0.035f) Put(sword[kind], u, v, 0f, turn, Vector3.one * size);
                }
                else if (depth < 26f)
                {
                    // Less light: carpets of stonewort, thin stands of what is left, sponges.
                    if (meadow > 0.53f && pick < 0.66f) Put(wort, u, v, 0f, turn, Vector3.one * (size * 1.25f));
                    else if (grove > 0.60f && pick < 0.45f) Put(elodea[1], u, v, 0f, turn, new Vector3(size, size * 0.8f, size));
                    else if (grove > 0.52f && pick < 0.20f) Put(ribbons[kind], u, v, 0f, turn, Vector3.one * size * 0.9f);
                    else if (pick < 0.012f) Put(sponge[(int)(R(22) * 2.99f)], u, v, 0f, turn, Vector3.one * Mathf.Lerp(0.9f, 1.8f, R(23)));
                }
                else if (pick < 0.055f) Put(sponge[(int)(R(22) * 2.99f)], u, v, 0f, turn, Vector3.one * Mathf.Lerp(0.9f, 2.4f, R(23)));
            }
        }

        /// <summary>
        /// The bed of the sea: bare sand with meadows of seagrass, reefs of boulders with sponges, thicker at the foot of the
        /// rocky shores, and pebbles. Nothing in the surf, where the waves would take it.
        /// </summary>
        private void SowSea()
        {
            const float tile = 1.7f;
            var field = _world.Field;
            var data = _world.Data;
            var seed = data.seed + 823;
            Crop[] Several(string name, System.Func<int, Mesh> near, System.Func<int, Mesh> far, int count, float lod, float reach, float radius, float wind, bool shadows)
            {
                var all = new Crop[count];
                for (var k = 0; k < count; k++) all[k] = Plant($"{name} {k}", near(k), far?.Invoke(k), lod, reach, radius, wind, shadows);
                return all;
            }
            var grass = Several("capim-marinho", k => WaterPlants.Ribbons(k, false), k => WaterPlants.Ribbons(k, true), 2, 13f, 62f, 1.7f, -1f, false);
            var sponge = Several("esponja", WaterPlants.Sponge, null, 3, 0f, 46f, 0.7f, 0f, false);
            var boulders = Several("rocha do mar grande", k => NatureMeshes.Get($"rocha_grande_{k}"), k => NatureMeshes.Get($"rocha_grande_{k}_lod"), 3, 45f, 110f, 1.3f, 0f, true);
            var rocks = Several("rocha do mar", k => NatureMeshes.Get($"rocha_{k}"), k => NatureMeshes.Get($"rocha_{k}_lod"), 3, 26f, 80f, 1.1f, 0f, true);
            var pebbles = Several("seixo do mar", k => NatureMeshes.Get($"seixo_{k}"), null, 3, 0f, 34f, 0.8f, 0f, false);
            var solids = new GameObject("Pedras do fundo").transform;
            solids.SetParent(transform, false);

            for (var j = 0; j * tile < data.sizeV; j++)
            for (var i = 0; i * tile < data.sizeU; i++)
            {
                float R(int n) => RegionMath.Hash01(seed, i, j, n);
                float u = (i + R(0)) * tile, v = (j + R(1)) * tile;
                if (!field.Contains(u, v)) continue;
                ref var sample = ref field.Nearest(u, v);
                // Past this distance from the sand nobody dives.
                if (sample.Water != WaterKind.Lake || sample.LakeDistance > -14f || sample.LakeDistance < -230f) continue;
                var depth = -field.Height(u, v);
                if (depth < 0.7f) continue;
                var turn = Quaternion.Euler(0f, R(2) * 360f, 0f);
                var rocky = sample.RockyShore;
                var reef = RegionMath.SmoothStep(0.66f, 0.76f, 0.5f + 0.5f * RegionMath.Fbm(u * 0.034f, v * 0.034f + 60f, seed + 3, 3)) * RegionMath.SmoothStep(1.5f, 2.4f, depth);
                var stone = 0.003f + 0.13f * reef + 0.10f * rocky * RegionMath.SmoothStep(-60f, -18f, sample.LakeDistance);
                if (R(3) < stone && !(data.id == RegionIds.South && SouthSites.InTheLane(u, v, 3f)))
                {
                    var roll = R(5);
                    var big = roll < 0.30f * Mathf.Max(reef, rocky);
                    var some = big ? boulders : roll < 0.66f ? rocks : pebbles;
                    var s = big ? Mathf.Lerp(0.9f, 2.7f, R(7) * R(7)) : roll < 0.66f ? Mathf.Lerp(0.5f, 1.35f, R(7)) : Mathf.Lerp(0.8f, 1.6f, R(7));
                    // Under a swimmer, never through the surface of the shallows.
                    s = Mathf.Min(s, 0.35f + depth * 0.62f);
                    var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, _world.GroundNormal(u, v)), 0.6f) * turn * Quaternion.Euler(R(8) * 20f - 10f, 0f, R(9) * 20f - 10f);
                    var k = (int)(R(6) * 2.99f);
                    var sink = s * (big ? 0.30f : 0.16f);
                    Put(some[k], u, v, sink, tilt, Vector3.one * s);
                    if (big || roll < 0.66f && s > 0.8f) Solid(solids, some[k].Deep.Near, u, v, sink, tilt, s);
                    if (roll < 0.66f) Bulk.Add(new Vector3(u, v, s * 1.05f));
                    if (!big || depth < 2.2f) continue;
                    for (var n = 0; n < 2; n++)
                    {
                        if (R(10 + n) > 0.6f) continue;
                        var a = R(12 + n) * 6.283f;
                        Put(sponge[(int)(R(14 + n) * 2.99f)], u + Mathf.Cos(a) * s * 0.95f, v + Mathf.Sin(a) * s * 0.85f, 0f, turn, Vector3.one * Mathf.Lerp(0.7f, 1.6f, R(16 + n)));
                    }
                    continue;
                }

                var meadow = SeaSurface.Meadow(u, v, depth, rocky, data.seed);
                if (R(20) < 0.92f * meadow)
                {
                    var size = Mathf.Lerp(0.85f, 1.45f, R(4)) * Mathf.Clamp(depth * 0.36f, 0.55f, 1f);
                    Put(grass[(int)(R(19) * 1.99f)], u, v, 0f, turn, new Vector3(size * 1.15f, size, size * 1.15f));
                }
            }
        }

        private static float Patch(float u, float v, float cu, float cv, float ru, float rv)
        {
            float x = (u - cu) / ru, y = (v - cv) / rv;
            return RegionMath.SmoothStep(1.15f, 0.7f, Mathf.Sqrt(x * x + y * y));
        }

        private void Solid(Transform parent, Mesh mesh, float u, float v, float sink, Quaternion turn, float size)
        {
            var go = new GameObject("Pedra");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(_world.Origin + new Vector3(u, _world.Field.Height(u, v) - sink, v), turn);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
        }

        private void Post(Transform parent, float u, float v, Quaternion turn, float size)
        {
            var go = new GameObject("Tronco");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(_world.Origin + new Vector3(u, _world.Field.Height(u, v), v), turn);
            var post = go.AddComponent<CapsuleCollider>();
            post.radius = 0.30f * size;
            post.height = 9.5f * size;
            post.center = Vector3.up * (4.2f * size);
            go.isStatic = true;
        }

        // ---------------------------------------------------------------- what stands

        private Material _stone, _carved, _wood;
        private readonly Dictionary<LakeSiteKind, Material> _gems = new Dictionary<LakeSiteKind, Material>();

        private Material Stone(bool carved)
        {
            ref var m = ref carved ? ref _carved : ref _stone;
            if (m != null) return m;
            m = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Sundial")) { name = carved ? "Pedra lavrada do fundo" : "Pedra do fundo" });
            m.SetFloat("_Weather", carved ? 0.5f : 0.85f);
            return m;
        }

        private Vector3 Seat(LakeSite site)
        {
            // Nothing floats: a wide piece rests on the lowest ground under it.
            var reach = Mathf.Min(site.Footprint * 0.55f, 4f);
            var low = _world.Field.Height(site.U, site.V);
            for (var k = 0; k < 8; k++)
            {
                var a = k * Mathf.PI / 4f;
                low = Mathf.Min(low, _world.Field.Height(site.U + Mathf.Cos(a) * reach, site.V + Mathf.Sin(a) * reach));
            }
            return _world.Origin + new Vector3(site.U, low, site.V);
        }

        private void Stand(LakeSite site)
        {
            var at = Seat(site);
            var turn = Quaternion.Euler(0f, site.Yaw, 0f) * Quaternion.Euler(site.Tilt * 0.6f, 0f, site.Tilt);
            void Carve(string name, bool carved = false, float sink = 0.1f)
            {
                var piece = Sculptures.Place(name, transform, Stone(carved), at - Vector3.up * (sink * site.Scale), turn, site.Scale);
                if (piece != null) _pieces.AddRange(piece.GetComponentsInChildren<Renderer>());
            }

            switch (site.Kind)
            {
                case LakeSiteKind.BellTower: Carve("torre", false, 0.35f); break;
                case LakeSiteKind.Nave: Carve("arcos", false, 0.15f); break;
                case LakeSiteKind.Wall: Carve("muro", false, 0.2f); break;
                case LakeSiteKind.Well: Carve("poco"); break;
                case LakeSiteKind.Altar: Carve("altar", true, 0.05f); break;
                case LakeSiteKind.Column: Carve("coluna", false, 0.2f); break;
                case LakeSiteKind.Drum: Carve("tambor", false, 0.12f); break;
                case LakeSiteKind.Guardian: Carve("guardia", true, 0.15f); break;
                case LakeSiteKind.Head: Carve("cabeca", true, 0.18f); break;
                case LakeSiteKind.Hand: Carve("mao", true, 0.25f); break;
                case LakeSiteKind.RockArch: Carve("arco", false, 0.6f); break;
                case LakeSiteKind.Needle: Carve("agulha", false, 0.5f); break;
                case LakeSiteKind.Wreck: Carve("batel", false, 0.25f); break;
                case LakeSiteKind.Canoe: Sink(at, turn); break;
                case LakeSiteKind.Spring: _springs.Add((at + Vector3.up * 0.05f, site.Scale)); break;
                default: Glow(site, at, turn); break;
            }
        }

        private void Sink(Vector3 at, Quaternion turn)
        {
            var hull = new CampCraft(null, Vector3.zero, 91);
            hull.Canoe(new Color(0.24f, 0.36f, 0.30f, 0f));
            var root = new GameObject("Canoa afundada").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(at + Vector3.up * 0.12f, turn);
            _wood = _wood != null ? _wood : RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Camp")) { name = "Madeira do fundo" });
            _wood.SetFloat("_Hearth", 0f);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = RegionAssets.Own(gameObject, StylizedTree.Finish(hull.Solid, "Canoa afundada"));
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _wood;
            _pieces.Add(renderer);
            var solid = root.gameObject.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 0.24f, 0f);
            solid.size = new Vector3(0.78f, 0.44f, 4.2f);
        }

        private void Glow(LakeSite site, Vector3 at, Quaternion turn)
        {
            var tint = site.Kind == LakeSiteKind.Amethyst ? new Color(0.62f, 0.30f, 1.0f) : site.Kind == LakeSiteKind.Topaz ? new Color(1.0f, 0.62f, 0.20f) : new Color(0.28f, 0.86f, 1.0f);
            if (!_gems.TryGetValue(site.Kind, out var material))
            {
                material = _gems[site.Kind] = RegionAssets.Own(gameObject, new Material(Shader.Find("Zeldexile/Quartz")) { name = site.Kind.ToString() });
                material.SetColor("_Tint", tint);
            }
            var go = new GameObject("Cristais");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, turn);
            go.transform.localScale = Vector3.one * site.Scale;
            var variant = (int)(site.U + site.V) % 2;
            var mesh = RegionAssets.Own(gameObject, WaterPlants.Quartz(variant));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _pieces.Add(renderer);
            var solid = go.AddComponent<CapsuleCollider>();
            solid.radius = 0.34f;
            solid.height = 1.6f;
            solid.center = Vector3.up * 0.7f;
            UnderwaterView.Lamps.Add(new DeepLamp { At = at + turn * Vector3.up * (0.85f * site.Scale), Reach = 5.5f + 3.6f * site.Scale, Tint = tint });
        }

        // ---------------------------------------------------------------- every frame

        private void Show(bool on)
        {
            if (_shown == on) return;
            _shown = on;
            _deep.enabled = on;
            foreach (var piece in _pieces) piece.forceRenderingOff = !on;
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var eye = cam.transform.position;
            // A little before the lens touches the water, so that nothing is missing in the first frame under it.
            var near = eye.y < _world.Origin.y + 1.6f && eye.x > _basin.min.x - 20f && eye.x < _basin.max.x + 20f && eye.z > _basin.min.z - 20f && eye.z < _basin.max.z + 20f;
            Show(near);
            if (!UnderwaterView.Submerged) return;
            _due -= Time.deltaTime;
            if (_due > 0f) return;
            _due = 0.07f;
            foreach (var (at, force) in _springs)
            {
                if ((at - eye).sqrMagnitude > 62f * 62f) continue;
                for (var k = 0; k < 2; k++)
                {
                    if (Random.value > force) continue;
                    var spread = Random.insideUnitCircle * (0.35f * force);
                    Bubbles.Release(_bubbles, at + new Vector3(spread.x, 0f, spread.y), new Vector3(spread.x, 0.6f, spread.y) * 0.5f,
                        Mathf.Lerp(0.02f, 0.13f, Random.value * Random.value) * (0.7f + force * 0.5f), _world.Origin.y);
                }
            }
        }
    }
}
