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

        [SerializeField] private float cellSize = 16f;
        [SerializeField] private float clumpsPerSquareMeter = 1.9f;
        [SerializeField] private float drawDistance = 70f;
        [SerializeField] private int bladesPerClump = 9;

        private readonly List<Cell> _cells = new List<Cell>();
        private Mesh _clump;
        private Material _material;
        private RenderParams _params;

        private static readonly int PlayerPosId = Shader.PropertyToID("_ZxPlayerPos");
        private static readonly int DrawDistanceId = Shader.PropertyToID("_DrawDistance");

        private sealed class Cell
        {
            public Vector3 Center;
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
                    if (!allowed(x, z)) continue;
                    var y = height(x, z) - 0.04f;
                    var scale = 0.6f + (float)random.NextDouble() * 0.45f;
                    var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                    cell.Instances.Add(Matrix4x4.TRS(new Vector3(x, y, z), rotation, new Vector3(scale, scale * (0.8f + (float)random.NextDouble() * 0.5f), scale)));
                }

                if (cell.Instances.Count == 0) continue;
                cell.Center = new Vector3(cx + cellSize / 2f, height(cx + cellSize / 2f, cz + cellSize / 2f), cz + cellSize / 2f);
                _cells.Add(cell);
                InstanceCount += cell.Instances.Count;
            }

            var bounds = new Bounds(new Vector3(area.center.x, 0f, area.center.y), new Vector3(area.width, 200f, area.height));
            _params.worldBounds = bounds;
        }

        private void Update()
        {
            if (_material == null) return;
            if (Player != null) Shader.SetGlobalVector(PlayerPosId, new Vector4(Player.position.x, Player.position.y, Player.position.z, 1f));

            var cam = Camera.main;
            if (cam == null) return;
            var camPos = cam.transform.position;
            var reach = drawDistance + cellSize;
            foreach (var cell in _cells)
            {
                if ((cell.Center - camPos).sqrMagnitude > reach * reach) continue;
                Graphics.RenderMeshInstanced(_params, _clump, 0, cell.Instances);
            }
        }

        /// <summary>A clump of thin triangular blades. uv.y is 0 at the root and 1 at the tip (drives sway and color).</summary>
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
                    }
                    else
                    {
                        vertices.Add(center);
                        uvs.Add(new Vector2(shade, 1f));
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
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
