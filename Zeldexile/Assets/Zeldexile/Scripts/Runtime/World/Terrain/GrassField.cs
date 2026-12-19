using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.World.Terrain
{
    /// <summary>
    /// Dense decorative grass drawn with GPU instancing: clumps of one-triangle blades, grouped in cells
    /// and drawn only near the camera. Wind, trampling and distance fade happen in the Grass shader.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        public Transform Player;

        [SerializeField] private float cellSize = 10f;
        [SerializeField] private float clumpsPerSquareMeter = 4.64f;
        [SerializeField] private float drawDistance = 70f;
        [SerializeField] private int bladesPerClump = 12;

        private readonly List<Cell> _cells = new List<Cell>();
        private Mesh _clump;
        private Material _material;
        private RenderParams _params;
        private RenderParams _petals;
        private Mesh _flowers, _grain;
        private Material _bloom;
        private Vector3 _last;
        private Vector3 _wake;
        private static readonly int Wake = Shader.PropertyToID("_GrassWake");

        private static readonly int PlayerPosId = Shader.PropertyToID("_ZxPlayerPos");
        private static readonly int DrawDistanceId = Shader.PropertyToID("_DrawDistance");

        private sealed class Cell
        {
            public Vector3 Center;
            public readonly List<Matrix4x4> Flowers = new();
            public readonly List<Matrix4x4> Grain = new();
            public readonly List<Matrix4x4> Instances = new List<Matrix4x4>();
        }

        public int InstanceCount { get; private set; }

        /// <summary>Scatters clumps over the area where allowed(x, z) says grass grows.</summary>
        public void Build(Rect area, Func<float, float, float> height, Func<float, float, bool> allowed, int seed)
        {
            _clump = BuildClump(bladesPerClump, seed);
            if (!SystemInfo.supportsInstancing) return;
            // A saved material keeps the instanced shader variant in builds.
            var saved = Resources.Load<Material>("Materials/Grama");
            var shader = Shader.Find("Zeldexile/Grass");
            if (saved == null && shader == null) return;
            _material = saved != null ? new Material(saved) : new Material(shader);
            _material.enableInstancing = true;
            _material.SetFloat(DrawDistanceId, drawDistance);
            _params = new RenderParams(_material)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                layer = 0
            };

            _flowers = Region.StreamedGrass.BuildCluster(false);
            _grain = Region.StreamedGrass.BuildCluster(true);
            _bloom = new Material(_material);
            _bloom.EnableKeyword("ZX_BLOOM");
            _bloom.SetFloat(DrawDistanceId, 46f);
            _petals = _params;
            _petals.material = _bloom;
            if (Player != null) _last = Player.position;
            var random = new System.Random(seed);
            var perCell = Mathf.RoundToInt(cellSize * cellSize * clumpsPerSquareMeter);
            for (var cz = area.yMin; cz < area.yMax; cz += cellSize)
            for (var cx = area.xMin; cx < area.xMax; cx += cellSize)
            {
                var cell = new Cell();
                for (var i = 0; i < perCell; i++)
                {
                    var x = cx + (float)random.NextDouble() * cellSize;
                    var z = cz + (float)random.NextDouble() * cellSize;
                    if (x > area.xMax || z > area.yMax || !allowed(x, z)) continue;
                    var y = height(x, z) - 0.04f;
                    float variety = Mathf.PerlinNoise(12.79f + x * 0.21f, 13.1f + z * 0.21f);
                    var scale = (0.82f + (float)random.NextDouble() * 0.52f) * Mathf.Lerp(0.58f, 1.25f, variety);
                    var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                    var spot = new Vector3(x, y, z);
                    cell.Instances.Add(Matrix4x4.TRS(spot, rotation, new Vector3(scale, scale * (0.8f + (float)random.NextDouble() * 0.5f), scale)));
                    float roll = (float)random.NextDouble();
                    if (variety > 0.49f && roll < (variety - 0.49f) * 1.18f)
                        cell.Flowers.Add(Matrix4x4.TRS(spot, rotation, Vector3.one * (0.45f + scale * 0.58f)));
                    else if (variety < 0.44f && roll < (0.44f - variety) * 0.93f)
                        cell.Grain.Add(Matrix4x4.TRS(spot, rotation, Vector3.one * (0.46f + scale * 0.65f)));
                }

                if (cell.Instances.Count == 0) continue;
                cell.Center = new Vector3(cx + cellSize / 2f, height(cx + cellSize / 2f, cz + cellSize / 2f), cz + cellSize / 2f);
                _cells.Add(cell);
                InstanceCount += cell.Instances.Count;
            }

            var bounds = new Bounds(new Vector3(area.center.x, 0f, area.center.y), new Vector3(area.width, 200f, area.height));
            _params.worldBounds = bounds;
            _petals.worldBounds = bounds;
        }

        private void Update()
        {
            if (_material == null) return;
            if (Player != null)
            {
                Shader.SetGlobalVector(PlayerPosId, new Vector4(Player.position.x, Player.position.y, Player.position.z, 1f));
                var dt = Mathf.Max(0.001f, Time.deltaTime);
                var delta = _last - Player.position;
                _last = Player.position;
                _wake = delta.sqrMagnitude > 2f ? Vector3.zero : Vector3.Lerp(_wake,
                    Vector3.ClampMagnitude(delta * (0.18f / dt),1.21f), 1f - Mathf.Exp(-7f * dt));
                _material.SetVector(Wake, _wake);
                _bloom.SetVector(Wake, _wake);
            }

            var cam = Camera.main;
            if (cam == null) return;
            var camPos = cam.transform.position;
            var reach = drawDistance + cellSize;
            foreach (var cell in _cells)
            {
                if ((cell.Center - camPos).sqrMagnitude > reach * reach) continue;
                Graphics.RenderMeshInstanced(_params, _clump, 0, cell.Instances);
                if ((cell.Center - camPos).sqrMagnitude > 56f * 56f) continue;
                if (cell.Flowers.Count > 0) Graphics.RenderMeshInstanced(_petals, _flowers, 0, cell.Flowers);
                if (cell.Grain.Count > 0) Graphics.RenderMeshInstanced(_petals, _grain, 0, cell.Grain);
            }
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_clump != null) Destroy(_clump);
            if (_flowers != null) Destroy(_flowers);
            if (_grain != null) Destroy(_grain);
            if (_bloom != null) Destroy(_bloom);
        }


        /// <summary>
        /// A clump of grass blades. Each blade is a thin strip in <paramref name="segments"/> pieces that tapers to a
        /// point and curves over to one side, so a clump reads as soft grass instead of flat triangles. UV.y is the
        /// height along the blade (0 root, 1 tip), UV.x a per-blade random value the shader uses for its shade.
        /// </summary>
        public static Mesh BuildClump(int blades, int seed, float halfWidth = 0.016f, int segments = 3)
        {
            var random = new System.Random(seed + 77);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            // Half width of the blade along the ground and whether the far clump lacks it (see _DetailDistance).
            var thin = new List<Vector3>();
            var triangles = new List<int>();
            segments = Mathf.Max(1, segments);
            for (var b = 0; b < blades; b++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                // Denser toward the clump's middle, so clumps read as tufts.
                var radius = Mathf.Sqrt((float)random.NextDouble()) * 0.32f;
                var root = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                var facing = (float)random.NextDouble() * Mathf.PI;
                var side = new Vector3(Mathf.Cos(facing), 0f, Mathf.Sin(facing));
                var height = 0.28f + (float)random.NextDouble() * 0.34f;
                // Blades lean outward from the clump and curl over at the top.
                var outward = radius > 1e-3f ? root / radius : side;
                var bendDir = (outward + new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.8f).normalized;
                var bend = height * (0.15f + (float)random.NextDouble() * 0.45f);
                var width = halfWidth * (0.7f + (float)random.NextDouble() * 0.6f);
                var shade = (float)random.NextDouble();

                var i = vertices.Count;
                for (var k = 0; k <= segments; k++)
                {
                    var t = k / (float)segments;
                    var center = root + Vector3.up * height * t * (1f - 0.18f * t * t) + bendDir * bend * t * t;
                    var w = width * Mathf.Pow(1f - t, 0.8f);
                    if (k < segments)
                    {
                        vertices.Add(center - side * w);
                        vertices.Add(center + side * w);
                        uvs.Add(new Vector2(shade, t));
                        uvs.Add(new Vector2(shade, t));
                        thin.Add(new Vector3(-side.x * w, -side.z * w, b < blades / 2 ? 0f : 1f));
                        thin.Add(new Vector3(side.x * w, side.z * w, b < blades / 2 ? 0f : 1f));
                    }
                    else
                    {
                        vertices.Add(center);
                        uvs.Add(new Vector2(shade, 1f));
                        thin.Add(new Vector3(0f, 0f, b < blades / 2 ? 0f : 1f));
                    }
                }

                for (var k = 0; k < segments; k++)
                {
                    var a = i + k * 2;
                    if (k < segments - 1)
                    {
                        triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                    }
                    else
                    {
                        triangles.AddRange(new[] { a, a + 2, a + 1 });
                    }
                }
            }

            var mesh = new Mesh { name = "Tufo de grama" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, thin);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
