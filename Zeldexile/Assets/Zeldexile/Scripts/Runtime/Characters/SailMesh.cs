using UnityEngine;
using System.Collections.Generic;

namespace Zeldexile.Characters
{
    /// <summary>One deforming mesh, in the hero's frame. Only the vertices
    /// and normals change after the first inflation.</summary>
    internal sealed class SailMesh
    {
        private const int Bays = 6, Span = Bays * 6, Chord = 10;
        private readonly List<Vector3> _p = new(3400);
        private readonly List<Color> _colour = new(3400);
        private readonly List<int> _idx = new(12000);
        private static Material _silk;
        private readonly Mesh _mesh;
        private readonly GameObject _go;
        private bool _first = true;
        private Vector3 _origin;
        private Quaternion _q;
        private float _time, _spread;
        private static readonly Color Wood = new(0.28f, 0.104f, 0.051f);
        private static readonly Color Gold = new(1f, 0.62f, 0.17f);
        private static readonly Color Rope = new(0.76f, 0.51f, 0.28f);
        private static readonly Color Ink = new(0.048f, 0.12f, 0.19f);
        private static readonly Color Ribbon = new(1f, 0.29f, 0.066f);

        public SailMesh(Transform parent)
        {
            _go = new GameObject("Asa dos ventos");
            _go.transform.SetParent(parent, false);
            if (_silk == null) _silk = new Material(Shader.Find("Zeldexile/Sail")) { name = "Seda do poente" };
            _mesh = new Mesh { name = "Vela, vergas e tirantes" };
            _mesh.MarkDynamic();
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _go.AddComponent<MeshRenderer>().sharedMaterial = _silk;
        }

        public void Hide() => _go.SetActive(false);
        public void Release()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) Object.Destroy(_mesh);
            else Object.DestroyImmediate(_mesh);
        }

        public void Shape(Vector3 origin, Quaternion q, float spread, float time,
            Vector3 leftHandle, Vector3 rightHandle, Vector3 shoulders, out Vector3 left, out Vector3 right)
        {
            _origin = origin;
            _q = q;
            _spread = spread;
            _time = time;
            if (!_go.activeSelf) _go.SetActive(true);
            _p.Clear();
            for (int i = -Span; i <= Span; i++)
            {
                var s = i / (float)Span;
                for (int j = 0; j <= Chord; j++)
                {
                    var t = j / (float)Chord;
                    Add(Surface(s, t), new Color(Mathf.Abs(s), t, 0f, 0f));
                    if (_first && i < Span && j < Chord)
                    {
                        var k = _p.Count - 1;
                        Quad(k, k + Chord + 1, k + Chord + 2, k + 1);
                    }
                }
            }
            left = Surface(-1f, 0.18f);
            right = Surface(1f, 0.18f);
            Frame(-1, leftHandle, shoulders);
            Frame(1, rightHandle, shoulders);
            Tube(Surface(0, 0), Surface(0, 1), 0.021f, Wood);
            _mesh.SetVertices(_p);
            if (_first)
            {
                _mesh.SetColors(_colour);
                _mesh.SetTriangles(_idx, 0);
                _first = false;
            }
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        // Each pocket fills between ribs. The tip flexes a beat after the
        // centre and the loose trailing hem flutters at a higher frequency.
        private Vector3 Surface(float s, float t)
        {
            float w = Mathf.Abs(s), w2 = w * w;
            float bay = Mathf.Abs(Mathf.Sin(w * Bays * Mathf.PI));
            float arch = Mathf.Sin(t * Mathf.PI);
            float flutter = Mathf.Sin(17f * _time + 10f * s - 6f * t);
            float flex = Mathf.Sin(5.6f * _time - w * 2.9f + s * 0.43f);
            var chord = 1.50f - 0.32f * w - 0.87f * w2 * w2 + 0.065f * bay;
            var sweep = 0.72f - 0.42f * w - 0.85f * w2;
            var x = s * (0.045f + 1.78f * _spread);
            var y = arch * (0.17f - 0.13f * w2 + 0.046f * bay) - 0.28f * w2 +
                0.065f * flex * w2 + 0.019f * flutter * t * t * t + 0.07f * (0.5f - t);
            var z = sweep - t * chord;
            return _origin + _q * new Vector3(x, y * _spread + (1f - _spread) * w * 0.26f,
                Mathf.Lerp(-0.22f * w - 0.07f * t, z, _spread));
        }

        private void Frame(int side, Vector3 handle, Vector3 shoulders)
        {
            var front = Surface(0, 0);
            for (int i = 1; i <= Span; i++)
            {
                var s = side * i / (float)Span;
                var next = Surface(s, 0);
                Tube(front, next, Mathf.Lerp(0.022f, 0.009f, Mathf.Abs(s)), i % 6 == 0 ? Gold : Ink);
                front = next;
            }
            for (int i = 1; i <= Bays; i++)
            {
                var s = side * i / (float)Bays;
                var a = Surface(s, 0);
                for (int j = 1; j <= Chord; j++)
                {
                    var b = Surface(s, j / (float)Chord);
                    Tube(a, b, j == 1 ? 0.012f : 0.006f, j == 1 || j == Chord ? Gold : Wood);
                    a = b;
                }
            }

            var axis = _q * Vector3.right * (side * 0.108f * _spread);
            var outer = handle + axis;
            var inner = handle - axis;
            // The load stays on the harness while the hands work the bow.
            var harness = shoulders + new Vector3(side * 0.14f, 0.01f, -0.08f);
            var eye = Surface(side / 6f, 0.67f);
            Tube(harness, eye, 0.012f, Wood);
            Tube(Vector3.Lerp(harness, eye, 0.41f), Vector3.Lerp(harness, eye, 0.46f), 0.018f, Gold);
            Tube(inner, outer, 0.023f, Wood);
            Tube(outer - axis * 0.24f, outer, 0.028f, Gold);
            Tube(inner + axis * 0.24f, inner, 0.028f, Gold);
            Tube(inner, Surface(0, 0.24f), 0.014f, Wood);
            Tube(outer, Surface(side * 0.5f, 0.06f), 0.011f, Wood);
            Tube(outer, Surface(side * 0.5f, 0.84f), 0.008f, Rope);
            Tube(outer, Surface(side * 5f / Bays, 0.1f), 0.005f, Rope);
            Streamer(side);
        }

        private void Streamer(int side)
        {
            var origin = Surface(side * 5f / Bays, 1f);
            for (int i = 0; i <= 18; i++)
            {
                float t = i / 18f;
                float phase = _time * 11.5f - t * 7f + side * 0.79f;
                var centre = origin + _q * new Vector3(side * t * (0.18f + Mathf.Sin(phase) * 0.075f),
                    t * (-0.22f + Mathf.Cos(phase) * 0.088f), -0.87f * t) * _spread;
                var half = _q * new Vector3(side, 0.86f * Mathf.Sin(phase), 0f) *
                    Mathf.Lerp(0.046f, 0.003f, t * t) * _spread;
                var c = i is 1 or 2 or 13 or 14 ? Gold : Ribbon;
                Add(centre - half, c);
                Add(centre + half, c);
                if (_first && i > 0) Quad(_p.Count - 4, _p.Count - 3, _p.Count - 1, _p.Count - 2);
            }
        }

        private void Tube(Vector3 a, Vector3 b, float radius, Color tint)
        {
            const int n = 5;
            var w = (b - a).normalized;
            var u = Vector3.Cross(w, Mathf.Abs(w.y) < 0.92f ? Vector3.up : Vector3.forward).normalized;
            var v = Vector3.Cross(w, u);
            var start = _p.Count;
            radius *= Mathf.Lerp(0.2f, 1f, _spread);
            for (int j = 0; j < n; j++)
            {
                var theta = j * (2f * Mathf.PI / n);
                var r = (Mathf.Cos(theta) * u + Mathf.Sin(theta) * v) * radius;
                Add(a + r, tint);
                Add(b + r, tint);
                if (!_first) continue;
                int k = start + j * 2, next = start + ((j + 1) % n) * 2;
                Quad(k, next, next + 1, k + 1);
            }
        }

        private void Add(Vector3 p, Color c)
        {
            _p.Add(p);
            if (_first) _colour.Add(c);
        }

        private void Quad(int a, int b, int c, int d)
        {
            _idx.Add(a); _idx.Add(b); _idx.Add(c);
            _idx.Add(a); _idx.Add(c); _idx.Add(d);
        }
    }
}
