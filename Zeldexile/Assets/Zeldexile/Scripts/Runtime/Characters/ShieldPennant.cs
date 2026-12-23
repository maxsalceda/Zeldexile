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
        private readonly Vector4[] _hull = new Vector4[Side * 2];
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

        /// <summary>Hangs the strip from the knot on a rim: the place of the knot and the shield's frame.</summary>
        internal void Tie(Vector3 centre, Quaternion frame) =>
            transform.position = centre + frame * (Knot * 0.001f);

        /// <summary>Where the knot sits on the rim of Kaya's shield, in millimetres of its frame (X is his left).</summary>
        internal static readonly Vector3 Knot = Quaternion.Euler(0f, 0f, -128f) * new Vector3(HeroShield.Rim + 9f, 0f, 0f) + Vector3.forward * 9f;

        private void Build()
        {
            var triangles = new int[(Rows - 1) * (Columns - 1) * 12 + (Rows - 1) * 12 + (Columns - 1) * 6];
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
            var sheet = k;
            for (var i = 0; i < sheet; i++) triangles[k++] = triangles[sheet - 1 - i] + Side;
            // The thickness of the cloth, down both edges and across the cut end.
            void Wall(int a, int b)
            {
                triangles[k++] = a;
                triangles[k++] = b;
                triangles[k++] = a + Side;
                triangles[k++] = a + Side;
                triangles[k++] = b;
                triangles[k++] = b + Side;
            }
            for (var i = 0; i < Rows - 1; i++)
            {
                Wall(i * Columns, (i + 1) * Columns);
                Wall((i + 2) * Columns - 1, (i + 1) * Columns - 1);
            }
            for (var j = 0; j < Columns - 1; j++) Wall((Rows - 1) * Columns + j, (Rows - 1) * Columns + j + 1);
            _mesh = new Mesh { name = "Fita solar" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.colors = colors;
            _mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = TravelGear.Woven;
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
                tangent = tangent.normalized;
                if (i > 0) point += tangent * 0.026f;
                // Gathered in the knot, it opens and turns on its way down, so no side sees only its edge.
                var turn = 0.45f + 0.95f * t + 0.30f * wave * t;
                var side0 = Vector3.Cross(tangent, Vector3.back).normalized;
                var width = side0 * Mathf.Cos(turn) + Vector3.Cross(side0, tangent) * Mathf.Sin(turn);
                var normal = Vector3.Cross(width, tangent);
                var open = Mathf.SmoothStep(0f, 1f, t * 4.5f);
                var half = Mathf.Lerp(0.007f, Mathf.Lerp(0.023f, 0.040f, t), open);
                for (int j = 0; j < Columns; j++)
                {
                    var across = j == 0 ? -1f : j == 4 ? 1f : (j - 2) * 0.77f;
                    var notch = j == 2 && i >= 13 ? 0.019f * (i - 12) : 0f;
                    var thick = Mathf.Lerp(0.0055f, 0.0012f, open) * (j == 0 || j == 4 ? 0.45f : 1f);
                    // A fold down the middle, deepest under the knot.
                    var fold = (across * across - 0.4f) * Mathf.Lerp(0.0085f, 0.004f, t) * open;
                    var n = i * Columns + j;
                    var at = point + width * (across * half) + normal * fold - tangent * notch;
                    _vertices[n] = at + normal * thick;
                    _vertices[n + Side] = at - normal * thick;
                    var edge = width * (j == 0 ? -1.4f : j == 4 ? 1.4f : 0f) + tangent * (i == Rows - 1 ? 1f : 0f);
                    _hull[n] = edge + normal;
                    _hull[n + Side] = edge - normal;
                    _hull[n].w = _hull[n + Side].w = 1f;
                }
            }
            _mesh.vertices = _vertices;
            _mesh.tangents = _hull;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
