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
        [SerializeField] private float clumpsPerSquareMeter = 3.6f;
        /// <summary>How many more clumps a tall-grass field may hold, as a share of the common turf.</summary>
        [SerializeField] private float lushShare = 0.7f;
        /// <summary>Share of the candidates that open ground keeps; hillsides keep them all, because a slope
        /// faces the camera and shows its ground between the clumps far more than a flat meadow does.</summary>
        [SerializeField] private float flatShare = 0.72f;
        [SerializeField] private float drawDistance = 75f;
        [SerializeField] private int bladesPerClump = 26;
        /// <summary>Beyond this, cells draw a lighter clump (fewer, wider blades in one piece).</summary>
        [SerializeField] private float detailDistance = 30f;

        private sealed class Cell
        {
            public Bounds Bounds;
            public readonly List<Matrix4x4> Blooms = new List<Matrix4x4>();
            public readonly List<Matrix4x4> SeedHeads = new List<Matrix4x4>();
            public readonly List<Matrix4x4> Instances = new List<Matrix4x4>();
            /// <summary>The clumps a tall-grass field has beyond the common turf: a list of its own, so neither grows too long for one draw.</summary>
            public readonly List<Matrix4x4> Lush = new List<Matrix4x4>();
        }

        private HeightField _field;
        private TrailWear _wear;
        private readonly Dictionary<(int, int), List<Vector3>> _sprigs = new Dictionary<(int, int), List<Vector3>>();
        private Vector3 _origin;
        private int _seed;
        private const float NearWidth = 0.0105f, FarWidth = 0.022f;
        private Mesh _clump;
        private Mesh _farClump;
        private Mesh _flowers;
        private Mesh _seedHeads;
        private Material _bloomMaterial;
        private Vector3 _wake;
        private static readonly int WakeId = Shader.PropertyToID("_GrassWake");
        private readonly Plane[] _planes = new Plane[6];
        private Material _material;
        private readonly Dictionary<(int, int), Cell> _cells = new Dictionary<(int, int), Cell>();
        private readonly Stack<Cell> _pool = new Stack<Cell>();
        private readonly List<(int, int)> _drop = new List<(int, int)>();

        private static readonly int PlayerPosId = Shader.PropertyToID("_ZxPlayerPos");
        private static readonly int DrawDistanceId = Shader.PropertyToID("_DrawDistance");

        public int LiveInstances { get; private set; }

        private const float ContactBucket = 8f;
        private readonly Dictionary<(int, int), List<RegionTerrainBuilder.ContactSpot>> _contacts = new Dictionary<(int, int), List<RegionTerrainBuilder.ContactSpot>>();
        private readonly List<(P2 center, P2 axis, float halfLength, float halfWidth)> _decks = new();
        private readonly List<GroundPad> _yards = new List<GroundPad>();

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
            _wear = transform.parent != null ? transform.parent.GetComponentInChildren<TrailWear>() : null;
            _sprigs.Clear();
            if (_wear != null)
                foreach (var tuft in _wear.Sprigs)
                {
                    var home = (Mathf.FloorToInt((tuft.x + field.Data.originX) / cellSize), Mathf.FloorToInt((tuft.y + field.Data.originZ) / cellSize));
                    if (!_sprigs.TryGetValue(home, out var list)) _sprigs[home] = list = new List<Vector3>();
                    list.Add(tuft);
                }
            _seed = seed;
            _origin = new Vector3(field.Data.originX, field.Data.lakeLevel, field.Data.originZ);
            _clump = GrassField.BuildClump(bladesPerClump, seed, NearWidth, 3);
            _farClump = GrassField.BuildClump(bladesPerClump / 2, seed, FarWidth, 1);
            if (!SystemInfo.supportsInstancing) return;
            var saved = Resources.Load<Material>("Materials/Grama");
            var shader = Shader.Find("Zeldexile/Grass");
            if (saved == null && shader == null) return;
            _material = saved != null ? new Material(saved) : new Material(shader);
            _material.enableInstancing = true;
            _material.SetFloat(DrawDistanceId, drawDistance);
            _material.SetFloat(DetailId, detailDistance);
            _material.SetFloat(WidenId, FarWidth / NearWidth - 1f);
            _material.SetColor("_BaseColor", new Color(0.12f, 0.39f, 0.24f));
            _material.SetColor("_TipColor", new Color(0.51f, 0.80f, 0.38f));
            _flowers = BuildCluster(grain: false);
            _seedHeads = BuildCluster(grain: true);
            _bloomMaterial = new Material(_material) { enableInstancing = true };
            _bloomMaterial.EnableKeyword("ZX_BLOOM");
            _bloomMaterial.SetFloat(DrawDistanceId, detailDistance + 8f);
        }

        // UV.x encodes leaf shade (0..1), petals and pollen (2..4) or grain (5..6).
        // Vertices at each joint share UV.y so gusts and trampling cannot detach a leaf or head.
        internal static Mesh BuildCluster(bool grain)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            int Point(Vector3 p, float shade, float bend)
            {
                vertices.Add(p);
                uv.Add(new Vector2(shade, bend));
                return vertices.Count - 1;
            }
            void Face(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            void Leaf(Vector3 start, Vector3 dir, float length, float width, float lift, float bend)
            {
                var across = Vector3.Cross(dir, Vector3.up) * width;
                var mid = start + dir * (length * 0.46f) + Vector3.up * lift;
                var a = Point(start, 0.08f, bend);
                var l = Point(mid - across, 0.28f, bend + 0.09f);
                var r = Point(mid + across, 0.53f, bend + 0.09f);
                var ridge = Point(mid + Vector3.up * (width * 0.48f), 0.84f, bend + 0.09f);
                var tip = Point(start + dir * length + Vector3.up * (lift * 0.78f), 0.72f, bend + 0.15f);
                Face(a, l, ridge);
                Face(a, ridge, r);
                Face(l, tip, ridge);
                Face(ridge, tip, r);
            }

            void Ear(Vector3 root, Vector3 axis, Vector3 side, float height, float lean)
            {
                var joint = root + Vector3.up * (height * 0.54f) + axis * (lean * 0.23f);
                var neck = root + Vector3.up * height + axis * lean;
                var mid = neck + Vector3.up * 0.083f + axis * (lean * 0.42f);
                var tip = mid + Vector3.up * 0.068f + axis * (lean * 0.86f);
                var bend = height / 0.8f;
                Leaf(joint, -axis, 0.19f, 0.016f, 0.14f, bend * 0.4f);
                for (var plane = 0; plane < 2; plane++)
                {
                    var dir = plane == 0 ? side : axis;
                    var a = Point(root - dir * 0.008f, 0f, 0f);
                    var b = Point(root + dir * 0.008f, 0f, 0f);
                    var c = Point(joint - dir * 0.006f, 0.48f, bend * 0.4f);
                    var d = Point(joint + dir * 0.006f, 0.48f, bend * 0.4f);
                    var e = Point(neck - dir * 0.005f, 0.94f, bend);
                    var f = Point(neck + dir * 0.005f, 0.94f, bend);
                    Face(a, b, c);
                    Face(b, d, c);
                    Face(c, d, e);
                    Face(d, f, e);
                    // Two interlocking, bowed husks with fine outer awns.
                    var width = plane == 0 ? side * 0.022f : (axis - Vector3.up * 0.72f) * 0.016f;
                    var basePoint = Point(neck, 5f, bend);
                    var l = Point(mid - width, 5.46f, bend + 0.1f);
                    var r = Point(mid + width, 5.72f, bend + 0.1f);
                    var end = Point(tip, 6f, bend + 0.18f);
                    Face(basePoint, l, r);
                    Face(l, r, end);
                    var center = Point(mid, 5.36f, bend + 0.1f);
                    Face(l, center, Point(tip - width * 1.7f - Vector3.up * 0.022f, 5.96f, bend + 0.18f));
                    Face(center, r, Point(tip + width * 1.9f - Vector3.up * 0.034f, 5.87f, bend + 0.18f));
                }
            }

            for (var j = 0; j < (grain ? 4 : 3); j++)
            {
                var axis = Quaternion.Euler(0, j * 133f, 0) * Vector3.right;
                var side = Vector3.Cross(axis, Vector3.up);
                var root = axis * (0.035f + j * 0.048f) - Vector3.up * 0.06f;
                if (grain)
                {
                    Ear(root, axis, side, 0.65f - j * 0.063f, 0.07f + j * 0.023f);
                    continue;
                }

                var h = 0.74f - 0.11f * j;
                var head = root + Vector3.up * h + axis * (0.055f + 0.024f * j);
                var bend = h / 0.8f;
                foreach (var width in new[] { side * 0.007f, axis * 0.007f })
                {
                    var a = Point(root - width, 0, 0);
                    var b = Point(root + width, 0, 0);
                    var c = Point(head - width, 0.46f, bend);
                    var d = Point(head + width, 0.46f, bend);
                    Face(a, b, c);
                    Face(b, d, c);
                }
                Leaf(Vector3.Lerp(root, head, 0.21f), axis, 0.27f - j * 0.024f, 0.059f, 0.125f, bend * 0.21f);
                Leaf(Vector3.Lerp(root, head, 0.29f), side, 0.205f, 0.048f, 0.148f, bend * 0.29f);
                Leaf(Vector3.Lerp(root, head, 0.52f), -side, 0.165f, 0.032f, 0.103f, bend * 0.52f);

                var normal = (Vector3.up + axis * (0.45f + j * 0.4f)).normalized;
                var center = Point(head, 2f, bend);
                var pollen = Point(head + normal * 0.027f, 4f, bend);
                var radius = 0.092f - j * 0.011f;
                for (var k = 0; k < 6; k++)
                {
                    var dir = Quaternion.AngleAxis(k * 60f, normal) * side;
                    var edge = Vector3.Cross(normal, dir);
                    var lip = head + dir * radius + normal * 0.03f;
                    var l = Point(lip - edge * radius * 0.41f, 3f, bend);
                    var r = Point(lip + edge * radius * 0.41f, 3f, bend);
                    var tip = Point(lip + dir * 0.019f + normal * 0.009f, 3f, bend);
                    Face(center, l, r);
                    Face(r, l, tip);
                    var baseRing = head + dir * 0.022f + normal * 0.01f;
                    Face(pollen, Point(baseRing - edge * 0.013f, 4f, bend), Point(baseRing + edge * 0.013f, 4f, bend));
                }
            }

            var mesh = new Mesh { name = grain ? "Espigas do vale" : "Estrelas do vale" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private void OnDestroy()
        {
            Release(_flowers);
            Release(_seedHeads);
            Release(_bloomMaterial);
            Release(_material);
            Release(_clump);
            Release(_farClump);
        }

        private static void Release(Object resource)
        {
            if (resource == null) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || _material == null) return;
            if (Player != null) Shader.SetGlobalVector(PlayerPosId, new Vector4(Player.position.x, Player.position.y, Player.position.z, 1f));
            if (Player != null)
            {
                var pos = Player.position;
                if ((pos - _wake).sqrMagnitude > 16f) _wake = pos;
                _wake = Vector3.Lerp(_wake, pos, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
                var trail = Vector3.ClampMagnitude(_wake - pos, 2.1f);
                _material.SetVector(WakeId, trail);
                _bloomMaterial.SetVector(WakeId, trail);
            }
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
                LiveInstances -= _cells[key].Instances.Count + _cells[key].Lush.Count;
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
                LiveInstances += cell.Instances.Count + cell.Lush.Count;
            }
        }

        private List<GroundPad> _pads;
        private readonly List<(float d2, int x, int z)> _wanted = new List<(float, int, int)>();

        private void Grow(Cell cell, int cx, int cz)
        {
            cell.Instances.Clear();
            cell.Lush.Clear();
            cell.Blooms.Clear();
            cell.SeedHeads.Clear();
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            // A circular trunk contact only thins the grass. The boards need
            // a clear rectangle, including their overlap with the bank.
            _decks.Clear();
            var center = new P2((cx + 0.5f) * cellSize - _origin.x, (cz + 0.5f) * cellSize - _origin.z);
            foreach (var span in _field.Data.bridges)
            {
                var a = new P2(span.u0, span.v0);
                var b = new P2(span.u1, span.v1);
                var reach = cellSize * 0.71f + span.width * 0.5f + BridgeBuilder.Overlap + 1.6f;
                if (RegionMath.SegmentDistance(center, a, b, out _) <= reach)
                    _decks.Add(((a + b) * 0.5f, (b - a).Normalized, P2.Distance(a, b) * 0.5f + BridgeBuilder.Overlap, span.width * 0.5f));
            }
            // Not a blade comes through a floor, nor hangs over the mouths of the cave.
            foreach (var house in BuildingSites.Of(_field.Data.id))
            {
                var reach = cellSize * 0.71f + (house.Width + house.Depth) * 0.5f + 1.6f;
                if (P2.Distance(center, new P2(house.U, house.V)) > reach) continue;
                _decks.Add((new P2(house.U, house.V), (house.At(1f, 0f) - new P2(house.U, house.V)).Normalized, house.Width * 0.5f + 0.1f, house.Depth * 0.5f + 0.1f));
            }
            // Around houses and in old courts the turf is kept low by feet and goats.
            _yards.Clear();
            foreach (var pad in _pads ??= GroundPad.Of(_field.Data.id))
                if (P2.Distance(center, new P2(pad.U, pad.V)) < cellSize * 0.71f + pad.HalfX + pad.HalfZ + pad.Blend) _yards.Add(pad);
            var candidates = Mathf.RoundToInt(cellSize * cellSize * clumpsPerSquareMeter);
            // A tall-grass field (area "capinzal") grows more clumps than the turf around it; they only exist inside it.
            var lush = 0f;
            for (var k = 0; k < 5; k++)
            {
                var pu = (cx + (k == 4 ? 0.5f : k % 2)) * cellSize - _origin.x;
                var pv = (cz + (k == 4 ? 0.5f : k / 2)) * cellSize - _origin.z;
                if (_field.Contains(pu, pv)) lush = Mathf.Max(lush, _field.Nearest(pu, pv).TallGrass);
            }

            var all = candidates + (lush > 0.02f ? Mathf.RoundToInt(candidates * lushShare) : 0);
            var hasWear = _wear != null;
            for (var i = 0; i < all; i++)
            {
                var wx = (cx + RegionMath.Hash01(_seed, cx, cz, i * 4)) * cellSize;
                var wz = (cz + RegionMath.Hash01(_seed, cx, cz, i * 4 + 1)) * cellSize;
                var u = wx - _origin.x;
                var v = wz - _origin.z;
                if (!_field.Contains(u, v) || _field.IsHole(u, v)) continue;
                ref var s = ref _field.Nearest(u, v);
                var wear = hasWear ? _wear.Coverage(_field, u, v) : s.Path;
                var density = Density(s, wear);
                if (i >= candidates) density *= s.TallGrass;
                var dune = Mathf.Max(s.Sand, s.Restinga);
                if (dune > 0f)
                {
                    // Turf gives way to sand in tongues and islands, and what holds the dune grows thin.
                    var tongue = RegionMath.Noise(u * 0.42f, v * 0.42f, _seed + 861) * 0.34f + RegionMath.Noise(u * 1.3f, v * 1.3f, _seed + 863) * 0.16f;
                    density *= (1f - RegionMath.SmoothStep(0.12f, 0.4f, s.Sand + tongue)) * (1f - 0.55f * s.Restinga);
                }
                if (density <= 0f) continue;
                var contact = ContactAt(u, v);
                for (int j = 0; j < _decks.Count; j++)
                {
                    var deck = _decks[j];
                    var delta = new P2(u, v) - deck.center;
                    var distance = Mathf.Max(Mathf.Abs(P2.Dot(delta, deck.axis)) - deck.halfLength,
                        Mathf.Abs(P2.Cross(delta, deck.axis)) - deck.halfWidth);
                    var clear = RegionMath.SmoothStep(0.38f, 1.25f, distance);
                    density *= clear;
                    contact = Mathf.Max(contact, 1f - clear);
                }
                if (density <= 0f) continue;
                var stand = Stand(s, u, v, wear, out var growth);
                growth *= 1f - 0.3f * s.Restinga;
                var mown = 0f;
                foreach (var pad in _yards) mown = Mathf.Max(mown, pad.Weight(u, v));
                growth *= 1f - mown * 0.52f;
                stand *= 1f - mown * 0.22f;
                // Hillsides keep their turf: it thins and shortens as the slope steepens and only gives way
                // where the stone breaks through (the terrain turns to bare rock between 0.8 and 0.62).
                var normalY = _field.NormalY(u, v);
                var hold = RegionMath.SmoothStep(0.63f, 0.8f, normalY);
                density *= (1f - contact * 0.75f) * stand * hold;
                density *= Mathf.Lerp(flatShare, 1f, RegionMath.SmoothStep(0.97f, 0.8f, normalY));
                if (density <= 0f || RegionMath.Hash01(_seed, cx, cz, i * 4 + 2) > density) continue;
                growth *= Mathf.Lerp(0.68f, 1f, RegionMath.SmoothStep(0.66f, 0.9f, normalY));
                // Seat the clump on its uphill side, so no blade root floats above a steep bank.
                var rise = Mathf.Sqrt(Mathf.Max(0f, 1f - normalY * normalY)) / Mathf.Max(normalY, 0.5f);
                var y = _origin.y + _field.Height(u, v) - 0.04f - Mathf.Min(rise * 0.24f, 0.3f);
                var r = RegionMath.Hash01(_seed, cx, cz, i * 4 + 3);
                // Taller in open meadows, shorter by paths and under trees.
                var tall = Mathf.Lerp(0.85f, 1.5f, (1f - wear) * (1f - s.Forest * 0.5f) * Mathf.Max(Mathf.Clamp01(s.Variation * 1.3f), s.TallGrass));
                var scale = tall * growth * (0.75f + r * 0.4f) * (1f - contact * 0.5f);
                var rotation = Quaternion.Euler(0f, r * 360f * 7.3f, 0f);
                // Waist high at most: taller than that a blade crosses the lens and hides whoever walks in it.
                var girth = Mathf.Min(scale, 2.3f);
                (i < candidates ? cell.Instances : cell.Lush).Add(Matrix4x4.TRS(new Vector3(wx, y, wz), rotation, new Vector3(girth, Mathf.Min(scale * (0.85f + r * 0.45f), 2.1f), girth)));
                // Prefer sheltered banks and trail shoulders. Noise breaks the bands into colonies.
                if (contact < 0.25f && wear < 0.22f && s.Rock < 0.45f)
                {
                    var verge = 1f - Mathf.InverseLerp(2f, 7f, s.PathDistance);
                    var bank = 1f - Mathf.InverseLerp(2f, 8f, Mathf.Min(s.StreamDistance, s.LakeDistance));
                    var habitat = Mathf.Max(Mathf.Max(verge, bank), Mathf.Max(s.Flowers, s.TallGrass * 0.45f));
                    var colony = RegionMath.Noise(u * 0.3f, v * 0.3f, _seed + 809);
                    var chance = Mathf.InverseLerp(0.58f - habitat * 0.6f, 0.94f, colony);
                    if (RegionMath.Hash01(_seed + 845, cx, cz, i) < chance * 0.62f)
                    {
                        var size = Mathf.Clamp(scale * 0.7f + 0.28f, 0.65f, 1.55f);
                        var spread = size * (0.76f + RegionMath.Hash01(_seed + 846, cx, cz, i) * 0.43f);
                        cell.Blooms.Add(Matrix4x4.TRS(new Vector3(wx, y, wz), rotation, new Vector3(spread, size, spread)));
                    }
                    // Low pockets of the same noise field leave space between flowers and ripe grass.
                    else if ((colony < -0.18f || s.TallGrass > 0.5f) && mown < 0.3f && s.PathDistance > 2.5f && wear < 0.08f && bank < 0.8f)
                    {
                        var sun = 1f - s.Forest * (1f - s.Clearing);
                        // In a tall-grass field the ripe ears are everywhere, not only in the pockets between flowers.
                        var ripe = Mathf.Max(RegionMath.SmoothStep(0.18f, 0.69f, -colony), s.TallGrass * 0.5f) * sun * (1f - bank);
                        if (RegionMath.Hash01(_seed + 847, cx, cz, i) < ripe * 0.55f)
                        {
                            var height = Mathf.Clamp(scale * 0.58f + 0.36f + ripe * 0.16f, 0.73f, 1.32f);
                            var spread = 0.7f + RegionMath.Hash01(_seed + 848, cx, cz, i) * 0.52f;
                            cell.SeedHeads.Add(Matrix4x4.TRS(new Vector3(wx, y, wz), rotation, new Vector3(spread, height, spread)));
                        }
                    }
                }
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }

            // The grass between the wheels and on the banks of a road: low, for every axle brushes over it, and in tight tufts.
            if (_sprigs.TryGetValue((cx, cz), out var sprigs))
                foreach (var tuft in sprigs)
                {
                    float u = tuft.x, v = tuft.y, size = tuft.z;
                    var turn = RegionMath.Hash01(_seed + 851, (int)(u * 50f), (int)(v * 50f));
                    var y = _origin.y + _field.Height(u, v) - 0.03f;
                    var spread = 0.34f + 0.26f * size;
                    cell.Instances.Add(Matrix4x4.TRS(new Vector3(u + _origin.x, y, v + _origin.z), Quaternion.Euler(0f, turn * 360f, 0f),
                        new Vector3(spread, 0.15f + 0.27f * size * (0.6f + 0.4f * turn), spread)));
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                }

            var c = new Vector3((cx + 0.5f) * cellSize, (minY + maxY) * 0.5f, (cz + 0.5f) * cellSize);
            // Include outward leaves and wind displacement at the edge of the camera frustum.
            cell.Bounds = cell.Instances.Count == 0 ? new Bounds(c, Vector3.zero) : new Bounds(c, new Vector3(cellSize + 2.4f, maxY - minY + 2.4f, cellSize + 2.4f));
        }

        /// <summary>
        /// How the meadow varies across the map (0..~1.3 density, and a height factor): broad patches of thick tall
        /// tussocks and thin short turf from low-frequency noise, fuller and taller by water, short and open in the
        /// flower meadows, sparse and low in the woods' shade, thinning and shortening toward the paths.
        /// </summary>
        private float Stand(in TerrainSample s, float u, float v, float wear, out float growth)
        {
            var patches = RegionMath.Fbm(u / 38f, v / 38f, _seed + 700, 2) * 0.5f + 0.5f;
            var tufts = RegionMath.Noise(u / 7f, v / 7f, _seed + 711) * 0.5f + 0.5f;
            var thick = Mathf.Max(RegionMath.SmoothStep(0.25f, 0.75f, patches), s.TallGrass);
            var density = Mathf.Lerp(0.4f, 1.3f, thick) * Mathf.Lerp(0.75f, 1.1f, tufts);
            growth = Mathf.Lerp(0.72f, 1.3f, thick) * Mathf.Lerp(0.9f, 1.1f, tufts);
            density *= Mathf.Lerp(1f, 1.2f, s.Moisture);
            growth *= Mathf.Lerp(1f, 1.15f, s.Moisture);
            density *= 1f - s.Flowers * 0.35f;
            growth *= 1f - s.Flowers * 0.3f;
            var shade = Mathf.Max(s.Forest, s.SparseForest * 0.6f) * (1f - s.Clearing);
            growth *= 1f - shade * 0.3f;
            growth *= 1f + s.TallGrass * 0.16f;
            var trail = RegionMath.SmoothStep(0f, 0.55f, wear);
            growth *= 1f - trail * 0.45f;
            return density;
        }

        /// <summary>Where grass grows and how thick: open dry ground, thinner under trees, none on paths or rock.</summary>
        public static float Density(in TerrainSample s) => Density(s, s.Path);

        private static float Density(in TerrainSample s, float wear)
        {
            if (s.Water != WaterKind.None || s.Cliff > 0.3f) return 0f;
            if (s.LakeDistance < 1.5f || s.StreamDistance < 0.4f) return 0f;
            if (s.Beach > 0.5f && s.LakeDistance < 14f || s.Sand > 0.8f) return 0f;
            var d = 1f - RegionMath.SmoothStep(0.05f, 0.82f, wear);
            d *= 1f - s.Rock * 0.6f;
            d *= 1f - s.Forest * (1f - s.Clearing) * 0.55f;
            d *= 1f - s.Litter * 0.86f;
            return d;
        }

        private static MaterialPropertyBlock _settled;

        private static RenderParams Far(RenderParams rp)
        {
            if (_settled == null)
            {
                _settled = new MaterialPropertyBlock();
                _settled.SetFloat(DetailId, 0f);
            }
            rp.matProps = _settled;
            return rp;
        }

        private static readonly int DetailId = Shader.PropertyToID("_DetailDistance");
        private static readonly int WidenId = Shader.PropertyToID("_Widen");

        public void Draw(Camera cam, bool exclusive)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            var eye = cam.transform.position;
            var reach = drawDistance + cellSize;
            foreach (var cell in _cells.Values)
            {
                if (cell.Instances.Count == 0) continue;
                var distanceSq = cell.Bounds.SqrDistance(eye);
                if (distanceSq > reach * reach) continue;
                if (!GeometryUtility.TestPlanesAABB(_planes, cell.Bounds)) continue;
                var rp = new RenderParams(_material)
                {
                    worldBounds = cell.Bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    layer = gameObject.layer,
                    camera = exclusive ? cam : null
                };
                var near = distanceSq < detailDistance * detailDistance;
                // The near clump has grown into the far one by the time its cell changes mesh.
                Graphics.RenderMeshInstanced(near ? rp : Far(rp), near ? _clump : _farClump, 0, cell.Instances);
                if (cell.Lush.Count > 0) Graphics.RenderMeshInstanced(near ? rp : Far(rp), near ? _clump : _farClump, 0, cell.Lush);
                if (distanceSq < (detailDistance + 8f) * (detailDistance + 8f))
                {
                    rp.material = _bloomMaterial;
                    if (cell.Blooms.Count > 0) Graphics.RenderMeshInstanced(rp, _flowers, 0, cell.Blooms);
                    if (cell.SeedHeads.Count > 0) Graphics.RenderMeshInstanced(rp, _seedHeads, 0, cell.SeedHeads);
                }
            }
        }
    }
}
