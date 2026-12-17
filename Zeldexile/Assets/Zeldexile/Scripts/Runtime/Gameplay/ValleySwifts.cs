using UnityEngine;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Gameplay
{
    // One moving mesh for the entire flock. Wing tips lag the elbows on the upstroke.
    public sealed class ValleySwifts : MonoBehaviour
    {
        public Vector3 Home;
        private const int Count = 9;
        private readonly Vector3[] _points = new Vector3[Count * 10];
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private float _visibility = 1f;

        private void Start()
        {
            var flock = new GameObject("Andorinhões");
            flock.transform.SetParent(transform, false);
            flock.transform.position = Home;
            _renderer = flock.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Palette.Solid(new Color(0.12f, 0.18f, 0.24f));
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mesh = new Mesh { name = "Voo sobre o pomar" };
            _mesh.MarkDynamic();
            flock.AddComponent<MeshFilter>().sharedMesh = _mesh;
            int[] one = {0,1,2, 1,3,2, 2,3,4, 0,5,6, 5,7,6, 6,7,8, 0,2,9, 0,6,9};
            var triangles = new int[Count * one.Length * 2];
            var normals = new Vector3[_points.Length];
            for (int i = 0; i < Count; i++)
            for (int j = 0; j < one.Length; j++)
            {
                int k = i * one.Length + j;
                triangles[k] = triangles[triangles.Length - 1 - k] = i * 10 + one[j];
            }
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            _mesh.vertices = _points;
            _mesh.normals = normals;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(106, 28, 72));
        }

        private void LateUpdate()
        {
            var sky = AtmosphereController.Current;
            float target = sky == null ? 1f : Mathf.Clamp01(sky.SunHeight * 7f - sky.RainIntensity * 6f);
            _visibility = Mathf.MoveTowards(_visibility, target, Time.deltaTime * 0.45f);
            _renderer.enabled = _visibility > 0;
            if (!_renderer.enabled) return;
            float t = Time.time;
            for (int i = 0; i < Count; i++)
            {
                int k = 10 * i;
                float phase = t * (0.23f + i * 0.001f) + i * 0.09f - 1.05f;
                float a = Mathf.Sin(phase), b = Mathf.Cos(phase);
                float height = 3f * Mathf.Sin(i * 7.95f + t * 0.55f) + i * 0.47f;
                var p = new Vector3((34 + i) * a, height, (20 + i) * b);
                var f = new Vector3(34 * b, 0, -20 * a).normalized * _visibility;
                var r = Vector3.Cross(Vector3.up, f) + Vector3.up * (_visibility * 0.27f);
                float beat = 16f * t + i * 2.49f;
                float power = Mathf.Clamp01(1.7f * Mathf.Sin(t * 1.63f + i) + 0.37f) * _visibility;
                var wrist = Vector3.up * (0.25f * power * Mathf.Sin(beat));
                var tip = Vector3.up * (0.56f * power * Mathf.Sin(beat - 0.58f));
                _points[k] = p + f * 0.34f;
                _points[k + 9] = p - f * 0.56f;
                for (int side = 0; side < 2; side++)
                {
                    int j = k + 1 + side * 4;
                    var wing = r * (side == 0 ? 1 : -1);
                    _points[j] = p + wing * 0.44f + f * 0.27f + wrist;
                    _points[j + 1] = p + wing * 0.105f - f * 0.16f;
                    _points[j + 2] = p + wing * 0.52f - f * 0.04f + wrist;
                    _points[j + 3] = p + wing * 0.97f - f * 0.27f + tip;
                }
            }
            _mesh.vertices = _points;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
