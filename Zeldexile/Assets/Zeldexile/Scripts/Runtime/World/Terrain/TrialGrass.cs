using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;

namespace Zeldexile.World.Terrain
{
    /// <summary>
    /// The mesa trial has separate gameplay triggers but one continuous meadow.
    /// Each registered surface drives one texel of a filtered burn and heat map.
    /// The island terrain itself remains visible between the living tufts.
    /// </summary>
    public sealed class TrialGrass : MonoBehaviour
    {
        private const float Cell = 2f;
        private readonly Dictionary<Transform, Plot> _plots = new();
        private int _left = int.MaxValue, _back = int.MaxValue;
        private int _right = int.MinValue, _front = int.MinValue;
        private Texture2D _map;
        private Mesh _field;
        private Material _material;

        private sealed class Plot
        {
            public int X, Z;
            public Vector2 State, Target;
        }

        internal static void Build(Transform patch)
        {
            var root = patch.parent;
            if (!root.TryGetComponent<TrialGrass>(out var meadow)) meadow = root.gameObject.AddComponent<TrialGrass>();
            int x = Mathf.FloorToInt((patch.position.x - IslandShape.MinX) / Cell);
            int z = Mathf.FloorToInt((patch.position.z - IslandShape.MinZ) / Cell);
            meadow._plots.Add(patch, new Plot { X = x, Z = z });
            meadow._left = Mathf.Min(meadow._left, x - 1);
            meadow._back = Mathf.Min(meadow._back, z - 1);
            meadow._right = Mathf.Max(meadow._right, x + 1);
            meadow._front = Mathf.Max(meadow._front, z + 1);
        }

        internal bool Repaint(Transform patch, SurfaceKind kind)
        {
            if (!_plots.TryGetValue(patch, out var plot)) return false;
            plot.Target = kind == SurfaceKind.BurningGrass ? Vector2.one :
                kind == SurfaceKind.Ash ? Vector2.right : Vector2.zero;
            enabled = true;
            return true;
        }

        private void Start()
        {
            int width = _right - _left + 1, depth = _front - _back + 1;
            var x0 = IslandShape.MinX + Cell * _left;
            var z0 = IslandShape.MinZ + Cell * _back;
            _map = new Texture2D(width, depth, TextureFormat.RGBA32, false, true)
            {
                name = "Queimada da mesa", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            _map.SetPixels32(new Color32[width * depth]);
            _material = new Material(Resources.Load<Shader>("Shaders/TrialGrass")) { name = "Capim da mesa" };
            _material.SetTexture("_Burn", _map);
            _material.SetVector("_Grid", new Vector4(x0, z0, 1f / (width * Cell), 1f / (depth * Cell)));
            _field = Meadow(width, depth, x0, z0);
            var go = new GameObject(_field.name);
            go.transform.SetParent(transform, true);
            go.AddComponent<MeshFilter>().sharedMesh = _field;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Only animate while a patch changes state. One small texture upload
        // per frame even when a whole wave of neighbouring fires catches.
        private void LateUpdate()
        {
            bool moving = false;
            foreach (var plot in _plots.Values)
            {
                var speed = plot.Target == Vector2.zero ? 1.6f : 4.5f;
                plot.State = Vector2.MoveTowards(plot.State, plot.Target, Time.deltaTime * speed);
                moving |= plot.State != plot.Target;
                _map.SetPixel(plot.X - _left, plot.Z - _back, new Color(plot.State.x, plot.State.y, 0f));
            }
            _map.Apply(false);
            enabled = moving;
        }

        private Mesh Meadow(int width, int depth, float x0, float z0)
        {
            var points = new List<Vector3>(56000);
            var blades = new List<Vector2>(56000);
            var roots = new List<Vector3>(56000);
            var indices = new List<int>(120000);
            var terrain = new Vector3[width + 1, depth + 1];
            for (int x = 0; x <= width; x++)
            for (int z = 0; z <= depth; z++)
            {
                float px = x0 + Cell * x, pz = z0 + Cell * z;
                terrain[x, z] = new Vector3(px, IslandShape.Height(px, pz), pz);
            }

            bool Diagonal(int x, int z) => ((_left + x + _back + z) & 1) == 0;

            // Match the alternating diagonals in FacetedTerrain exactly.
            // The shader discards this thin overlay everywhere except ash.
            for (int x = 0; x < width; x++)
            for (int z = 0; z < depth; z++)
            {
                int a = points.Count;
                void Corner(Vector3 point)
                {
                    points.Add(point + Vector3.up * 0.007f);
                    blades.Add(new Vector2(0f, -1f));
                    roots.Add(point);
                }
                Corner(terrain[x, z]);
                Corner(terrain[x, z + 1]);
                Corner(terrain[x + 1, z + 1]);
                Corner(terrain[x + 1, z]);
                if (Diagonal(x, z)) indices.AddRange(new[] { a, a+1, a+2, a, a+2, a+3 });
                else indices.AddRange(new[] { a, a+1, a+3, a+1, a+2, a+3 });
            }

            float Ground(float px, float pz)
            {
                float u = (px - x0) / Cell, v = (pz - z0) / Cell;
                int x = Mathf.FloorToInt(u), z = Mathf.FloorToInt(v);
                u -= x;
                v -= z;
                float a = terrain[x,z].y, b = terrain[x,z+1].y;
                float c = terrain[x+1,z+1].y, d = terrain[x+1,z].y;
                if (Diagonal(x, z))
                    return v >= u ? a + v*(b-a) + u*(c-b) : a + u*(d-a) + v*(c-d);
                return u + v <= 1f ? a + u*(d-a) + v*(b-a) : c + (1f-u)*(b-c) + (1f-v)*(d-c);
            }

            var random = new System.Random(27083);
            float Roll() => (float)random.NextDouble();
            var clump = GrassField.BuildClump(9, 471, 0.024f);
            var vertices = clump.vertices;
            var uv = clump.uv;
            var triangles = clump.triangles;
            Destroy(clump);
            foreach (var plot in _plots.Values)
            for (int i = 0; i < 11; i++)
            {
                var x = x0 + Cell * (plot.X - _left + Roll());
                var z = z0 + Cell * (plot.Z - _back + Roll());
                var spin = Quaternion.Euler(0f, Roll() * 360f, 0f);
                float scale = 0.66f + Roll() * 0.55f;
                int start = points.Count;
                var root = Vector3.zero;
                for (int j = 0; j < vertices.Length; j++)
                {
                    var v = spin * (vertices[j] * scale);
                    var tip = new Vector3(x + v.x, v.y, z + v.z);
                    if (uv[j].y == 0f)
                    {
                        // Opposite sides of each root share one pivot when charred.
                        if (j == 0 || uv[j-1].y != 0f)
                        {
                            var center = spin * ((vertices[j] + vertices[j+1]) * (0.5f * scale));
                            root = new Vector3(x + center.x, 0f, z + center.z);
                            root.y = Ground(root.x, root.z) - 0.016f;
                        }
                    }
                    tip.y += root.y;
                    points.Add(tip);
                    blades.Add(uv[j]);
                    roots.Add(root);
                }
                foreach (var t in triangles) indices.Add(start + t);
            }

            var mesh = new Mesh { name = "Campina da mesa" };
            if (points.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetUVs(0, blades);
            mesh.SetUVs(1, roots);
            mesh.SetTriangles(indices, 0);
            var bounds = mesh.bounds;
            bounds.Expand(1.5f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void OnDestroy()
        {
            if (_map != null) Destroy(_map);
            if (_material != null) Destroy(_material);
            if (_field != null) Destroy(_field);
        }
    }
}
