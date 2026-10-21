using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain.Regions;
using Zeldexile.World.Terrain;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Dense instanced grass for a large region, generated cell by cell only around the camera and dropped behind
    /// it, so a square kilometer never holds millions of instances in memory. Each cell is seeded from its world
    /// coordinates: the same spot always grows the same grass. Same shader as the island grass (wind, trampling).
    /// </summary>
    public sealed class StreamedGrass : MonoBehaviour
    {
        public Transform Player;

        [SerializeField] private float cellSize = 16f;
        [SerializeField] private float clumpsPerSquareMeter = 2.6f;
        [SerializeField] private float drawDistance = 75f;
        [SerializeField] private int bladesPerClump = 26;
        /// <summary>Beyond this, cells draw a lighter clump (fewer, wider blades in one piece).</summary>
        [SerializeField] private float detailDistance = 30f;

        private sealed class Cell
        {
            public Bounds Bounds;
            public readonly List<Matrix4x4> Instances = new List<Matrix4x4>();
        }

        private HeightField _field;
        private Vector3 _origin;
        private int _seed;
        private Mesh _clump;
        private Mesh _farClump;
        private Material _material;
        private readonly Dictionary<(int, int), Cell> _cells = new Dictionary<(int, int), Cell>();
        private readonly Stack<Cell> _pool = new Stack<Cell>();
        private readonly List<(int, int)> _drop = new List<(int, int)>();

        private static readonly int PlayerPosId = Shader.PropertyToID("_ZxPlayerPos");
        private static readonly int DrawDistanceId = Shader.PropertyToID("_DrawDistance");

        public int LiveInstances { get; private set; }

        private const float ContactBucket = 8f;
        private readonly Dictionary<(int, int), List<RegionTerrainBuilder.ContactSpot>> _contacts = new Dictionary<(int, int), List<RegionTerrainBuilder.ContactSpot>>();

        /// <summary>
        /// Trunks, boulders and bushes: grass thins out and stays short around their base, so the baked contact
        /// shade of the ground shows there. Call before the first cells grow.
        /// </summary>
        public void SetContacts(List<RegionTerrainBuilder.ContactSpot> spots)
        {
            _contacts.Clear();
            foreach (var spot in spots)
            {
                for (var bz = Mathf.FloorToInt((spot.V - spot.Radius) / ContactBucket); bz <= Mathf.FloorToInt((spot.V + spot.Radius) / ContactBucket); bz++)
                for (var bx = Mathf.FloorToInt((spot.U - spot.Radius) / ContactBucket); bx <= Mathf.FloorToInt((spot.U + spot.Radius) / ContactBucket); bx++)
                {
                    if (!_contacts.TryGetValue((bx, bz), out var list)) _contacts[(bx, bz)] = list = new List<RegionTerrainBuilder.ContactSpot>();
                    list.Add(spot);
                }
            }
        }

        /// <summary>0 in the open, up to 1 right at the foot of a trunk, boulder or bush.</summary>
        private float ContactAt(float u, float v)
        {
            if (!_contacts.TryGetValue((Mathf.FloorToInt(u / ContactBucket), Mathf.FloorToInt(v / ContactBucket)), out var list)) return 0f;
            var best = 0f;
            foreach (var spot in list)
            {
                var d = Mathf.Sqrt((u - spot.U) * (u - spot.U) + (v - spot.V) * (v - spot.V));
                if (d < spot.Radius) best = Mathf.Max(best, 1f - Mathf.SmoothStep(0f, 1f, d / spot.Radius));
            }

            return best;
        }

        public void Setup(HeightField field, int seed)
        {
            _field = field;
            _seed = seed;
            _origin = new Vector3(field.Data.originX, field.Data.lakeLevel, field.Data.originZ);
            _clump = GrassField.BuildClump(bladesPerClump, seed, 0.0105f, 3);
            _farClump = GrassField.BuildClump(bladesPerClump / 2, seed, 0.022f, 1);
            if (!SystemInfo.supportsInstancing) return;
            var saved = Resources.Load<Material>("Materials/Grama");
            var shader = Shader.Find("Zeldexile/Grass");
            if (saved == null && shader == null) return;
            _material = saved != null ? new Material(saved) : new Material(shader);
            _material.enableInstancing = true;
            _material.SetFloat(DrawDistanceId, drawDistance);
            _material.SetColor("_BaseColor", new Color(0.24f, 0.47f, 0.15f));
            _material.SetColor("_TipColor", new Color(0.60f, 0.81f, 0.30f));
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || _material == null) return;
            if (Player != null) Shader.SetGlobalVector(PlayerPosId, new Vector4(Player.position.x, Player.position.y, Player.position.z, 1f));
            // A few new cells per frame while moving keeps the frame time flat; the rest follow next frames.
            Refresh(cam.transform.position, 6);
            Draw(cam, false);
        }

        /// <summary>Creates cells that came into range (nearest first, at most maxNew) and recycles those that left it.</summary>
        public void Refresh(Vector3 eye, int maxNew = int.MaxValue)
        {
            var reach = drawDistance + cellSize;
            var cx0 = Mathf.FloorToInt((eye.x - reach) / cellSize);
            var cx1 = Mathf.FloorToInt((eye.x + reach) / cellSize);
            var cz0 = Mathf.FloorToInt((eye.z - reach) / cellSize);
            var cz1 = Mathf.FloorToInt((eye.z + reach) / cellSize);

            _drop.Clear();
            foreach (var pair in _cells)
            {
                var (x, z) = pair.Key;
                if (x < cx0 || x > cx1 || z < cz0 || z > cz1) _drop.Add(pair.Key);
            }

            foreach (var key in _drop)
            {
                LiveInstances -= _cells[key].Instances.Count;
                _pool.Push(_cells[key]);
                _cells.Remove(key);
            }

            _wanted.Clear();
            for (var z = cz0; z <= cz1; z++)
            for (var x = cx0; x <= cx1; x++)
            {
                if (_cells.ContainsKey((x, z))) continue;
                var center = new Vector2((x + 0.5f) * cellSize, (z + 0.5f) * cellSize);
                var d2 = (center - new Vector2(eye.x, eye.z)).sqrMagnitude;
                if (d2 <= reach * reach) _wanted.Add((d2, x, z));
            }

            _wanted.Sort((a, b) => a.d2.CompareTo(b.d2));
            for (var k = 0; k < _wanted.Count && k < maxNew; k++)
            {
                var (_, x, z) = _wanted[k];
                var cell = _pool.Count > 0 ? _pool.Pop() : new Cell();
                Grow(cell, x, z);
                _cells[(x, z)] = cell;
                LiveInstances += cell.Instances.Count;
            }
        }

        private readonly List<(float d2, int x, int z)> _wanted = new List<(float, int, int)>();

        private void Grow(Cell cell, int cx, int cz)
        {
            cell.Instances.Clear();
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            var candidates = Mathf.RoundToInt(cellSize * cellSize * clumpsPerSquareMeter);
            for (var i = 0; i < candidates; i++)
            {
                var wx = (cx + RegionMath.Hash01(_seed, cx, cz, i * 4)) * cellSize;
                var wz = (cz + RegionMath.Hash01(_seed, cx, cz, i * 4 + 1)) * cellSize;
                var u = wx - _origin.x;
                var v = wz - _origin.z;
                if (!_field.Contains(u, v)) continue;
                ref var s = ref _field.Nearest(u, v);
                var density = Density(s);
                var contact = ContactAt(u, v);
                var stand = Stand(s, u, v, out var growth);
                density *= (1f - contact * 0.75f) * stand;
                if (density <= 0f || RegionMath.Hash01(_seed, cx, cz, i * 4 + 2) > density) continue;
                if (_field.NormalY(u, v) < 0.82f) continue;
                var y = _origin.y + _field.Height(u, v) - 0.04f;
                var r = RegionMath.Hash01(_seed, cx, cz, i * 4 + 3);
                // Taller in open meadows, shorter by paths and under trees.
                var tall = Mathf.Lerp(0.85f, 1.5f, (1f - s.Path) * (1f - s.Forest * 0.5f) * Mathf.Clamp01(s.Variation * 1.3f));
                var scale = tall * growth * (0.75f + r * 0.4f) * (1f - contact * 0.5f);
                var rotation = Quaternion.Euler(0f, r * 360f * 7.3f, 0f);
                cell.Instances.Add(Matrix4x4.TRS(new Vector3(wx, y, wz), rotation, new Vector3(scale, scale * (0.85f + r * 0.45f), scale)));
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }

            var c = new Vector3((cx + 0.5f) * cellSize, (minY + maxY) * 0.5f, (cz + 0.5f) * cellSize);
            cell.Bounds = cell.Instances.Count == 0 ? new Bounds(c, Vector3.zero) : new Bounds(c, new Vector3(cellSize + 1f, maxY - minY + 2f, cellSize + 1f));
        }

        /// <summary>
        /// How the meadow varies across the map (0..~1.3 density, and a height factor): broad patches of thick tall
        /// tussocks and thin short turf from low-frequency noise, fuller and taller by water, short and open in the
        /// flower meadows, sparse and low in the woods' shade, thinning and shortening toward the paths.
        /// </summary>
        private float Stand(in TerrainSample s, float u, float v, out float growth)
        {
            var patches = RegionMath.Fbm(u / 38f, v / 38f, _seed + 700, 2) * 0.5f + 0.5f;
            var tufts = RegionMath.Noise(u / 7f, v / 7f, _seed + 711) * 0.5f + 0.5f;
            var thick = RegionMath.SmoothStep(0.25f, 0.75f, patches);
            var density = Mathf.Lerp(0.4f, 1.3f, thick) * Mathf.Lerp(0.75f, 1.1f, tufts);
            growth = Mathf.Lerp(0.72f, 1.3f, thick) * Mathf.Lerp(0.9f, 1.1f, tufts);
            density *= Mathf.Lerp(1f, 1.2f, s.Moisture);
            growth *= Mathf.Lerp(1f, 1.15f, s.Moisture);
            density *= 1f - s.Flowers * 0.35f;
            growth *= 1f - s.Flowers * 0.3f;
            var shade = Mathf.Max(s.Forest, s.SparseForest * 0.6f) * (1f - s.Clearing);
            growth *= 1f - shade * 0.3f;
            var trail = RegionMath.SmoothStep(0f, 0.35f, s.Path);
            growth *= 1f - trail * 0.45f;
            return density;
        }

        /// <summary>Where grass grows and how thick: open dry ground, thinner under trees, none on paths or rock.</summary>
        public static float Density(in TerrainSample s)
        {
            if (s.Water != WaterKind.None || s.Cliff > 0.3f) return 0f;
            if (s.LakeDistance < 1.5f || s.StreamDistance < 0.4f) return 0f;
            if (s.Beach > 0.5f && s.LakeDistance < 14f) return 0f;
            var d = 1f - RegionMath.SmoothStep(0.05f, 0.6f, s.Path);
            d *= 1f - s.Rock * 0.6f;
            d *= 1f - s.Forest * (1f - s.Clearing) * 0.55f;
            return d;
        }

        public void Draw(Camera cam, bool exclusive)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var eye = cam.transform.position;
            var reach = drawDistance + cellSize;
            foreach (var cell in _cells.Values)
            {
                if (cell.Instances.Count == 0) continue;
                if (cell.Bounds.SqrDistance(eye) > reach * reach) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, cell.Bounds)) continue;
                var rp = new RenderParams(_material)
                {
                    worldBounds = cell.Bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    layer = gameObject.layer,
                    camera = exclusive ? cam : null
                };
                var near = cell.Bounds.SqrDistance(eye) < detailDistance * detailDistance;
                Graphics.RenderMeshInstanced(rp, near ? _clump : _farClump, 0, cell.Instances);
            }
        }
    }
}
