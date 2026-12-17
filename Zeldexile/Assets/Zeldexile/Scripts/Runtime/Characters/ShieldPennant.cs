using UnityEngine;
using Zeldexile.World;

namespace Zeldexile.Characters
{
    // A woven strip tied to the lower right of the stowed shield. Driven after DirectLayer
    // so the anchor follows both retargeted and bone-for-bone actions.
    [DefaultExecutionOrder(1200)]
    public sealed class ShieldPennant : MonoBehaviour
    {
        private const int Rows = 15;
        private const int Columns = 5;
        private static readonly int Wet = Shader.PropertyToID("_ZxWetness");
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        private const int Side = Rows * Columns;
        private readonly Vector3[] _vertices = new Vector3[Side * 2];
        private Mesh _mesh;
        private Transform _root;
        private Vector3 _previous, _flow;
        private MeshRenderer _renderer;

        public static void Attach(Transform joint, Vector3 center, Transform root)
        {
            var go = new GameObject("Tórax~Escudo Costas Fita@tunic");
            go.transform.SetParent(joint, false);
            go.transform.localPosition = center + new Vector3(0.155f, -0.20f, -0.022f);
            var strip = go.AddComponent<ShieldPennant>();
            strip._root = root;
            strip._previous = root.position;
            strip.Build();
        }

        private void Build()
        {
            var triangles = new int[(Rows - 1) * (Columns - 1) * 12];
            var colors = new Color[_vertices.Length];
            var k = 0;
            for (int i = 0; i < Rows; i++)
            for (int j = 0; j < Columns; j++)
            {
                var n = i * Columns + j;
                colors[n] = j == 0 || j == 4 || i == 11 || i == 12
                    ? new Color(1f, 0.71f, 0.27f)
                    : Color.Lerp(new Color(0.06f, 0.24f, 0.35f), new Color(0.06f, 0.68f, 0.69f), i / 14f);
                colors[n + Side] = colors[n];
                if (i == Rows - 1 || j == Columns - 1) continue;
                triangles[k++] = n;
                triangles[k++] = n + 1;
                triangles[k++] = n + Columns;
                triangles[k++] = n + Columns;
                triangles[k++] = n + 1;
                triangles[k++] = n + Columns + 1;
            }
            // Separate back vertices preserve opposite normals when the cloth twists.
            for (var i = 0; i < k; i++) triangles[k + i] = triangles[k - 1 - i] + Side;
            _mesh = new Mesh { name = "Fita solar" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.colors = colors;
            _mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Palette.Solid(Color.white);
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            var delta = _root.position - _previous;
            _previous = _root.position;
            if (!_renderer.enabled) return;
            var wind = Shader.GetGlobalVector(Wind);
            var air = new Vector3(wind.x, 0f, wind.y) * wind.z;
            if (dt > 0f) air -= Vector3.ClampMagnitude(delta / dt, 8f);
            float wet = Shader.GetGlobalFloat(Wet);
            air *= 1f - wet * 0.22f;
            _flow = Vector3.Lerp(_flow, transform.InverseTransformDirection(air), 1f - Mathf.Exp(-(7f - wet * 2f) * dt));
            var point = Vector3.zero;
            for (int i = 0; i < Rows; i++)
            {
                var t = i / 14f;
                var wave = Mathf.Sin(Time.time * 5f - t * 4f) * (1f - wet * 0.32f);
                var side = Mathf.Clamp(_flow.x * 0.23f, -0.52f, 0.72f);
                var back = Mathf.Max(0f, -_flow.z * 0.24f);
                var tangent = new Vector3(0.18f + t * (side + wave * 0.22f), -1f,
                    -0.22f - t * (back + 0.17f * wave));
                if (i > 0) point += tangent.normalized * 0.026f;
                var width = new Vector3(1f, 0f, wave * t * 0.54f).normalized * Mathf.Lerp(0.023f, 0.045f, t);
                for (int j = 0; j < Columns; j++)
                {
                    var across = j == 0 ? -1f : j == 4 ? 1f : (j - 2) * 0.77f;
                    var notch = j == 2 && i >= 13 ? 0.019f * (i - 12) : 0f;
                    var n = i * Columns + j;
                    _vertices[n + Side] = _vertices[n] = point + width * across - tangent.normalized * notch;
                }
            }
            _mesh.vertices = _vertices;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
