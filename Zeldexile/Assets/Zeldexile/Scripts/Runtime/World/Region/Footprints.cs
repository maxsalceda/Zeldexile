using System;
using UnityEngine;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// Footprints left on soft ground. One shared trail holds the most recent prints of every character as a single
    /// dynamic mesh (one quad per print, its vertex alpha fading with age), drawn with Zeldexile/Footprint. The
    /// region says where the ground is soft (dirt paths, sand) and where its surface is.
    /// </summary>
    public sealed class FootprintTrail : MonoBehaviour
    {
        /// <summary>Ground under a world point: soft enough to take a print, its height and normal.</summary>
        public delegate bool SurfaceQuery(Vector3 world, out float y, out Vector3 normal);

        public const int Capacity = 240;
        public const float Lifetime = 50f;
        private const float FadeTime = 18f;
        private const float Length = 0.27f;
        private const float Width = 0.12f;

        public static FootprintTrail Current { get; private set; }

        public SurfaceQuery Soft;

        private Mesh _mesh;
        private Vector3[] _vertices;
        private Color[] _colors;
        private float[] _born;
        private int _next;
        private float _refresh;

        public int Count { get; private set; }

        private void Awake()
        {
            Current = this;
            _vertices = new Vector3[Capacity * 4];
            _colors = new Color[Capacity * 4];
            _born = new float[Capacity];
            for (var i = 0; i < Capacity; i++) _born[i] = float.NegativeInfinity;
            var uvs = new Vector2[Capacity * 4];
            var triangles = new int[Capacity * 6];
            for (var i = 0; i < Capacity; i++)
            {
                uvs[i * 4] = new Vector2(0f, 0f);
                uvs[i * 4 + 1] = new Vector2(1f, 0f);
                uvs[i * 4 + 2] = new Vector2(1f, 1f);
                uvs[i * 4 + 3] = new Vector2(0f, 1f);
                var v = i * 4;
                triangles[i * 6] = v;
                triangles[i * 6 + 1] = v + 2;
                triangles[i * 6 + 2] = v + 1;
                triangles[i * 6 + 3] = v;
                triangles[i * 6 + 4] = v + 3;
                triangles[i * 6 + 5] = v + 2;
            }

            _mesh = new Mesh { name = "Pegadas" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.uv = uvs;
            _mesh.colors = _colors;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Zeldexile/Footprint");
            r.sharedMaterial = shader != null ? new Material(shader) : null;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Presses a print at a foot position, facing along the walk. False where the ground is not soft.</summary>
        public bool Press(Vector3 foot, Vector3 forward)
        {
            if (Soft == null || !Soft(foot, out var y, out var normal)) return false;
            forward = Vector3.ProjectOnPlane(forward, normal);
            if (forward.sqrMagnitude < 1e-4f) return false;
            forward.Normalize();
            var side = Vector3.Cross(normal, forward).normalized;
            var center = new Vector3(foot.x, y + 0.015f, foot.z);
            var i = _next;
            _next = (_next + 1) % Capacity;
            var v = i * 4;
            var back = center - forward * Length * 0.5f;
            var front = center + forward * Length * 0.5f;
            _vertices[v] = back - side * Width * 0.5f;
            _vertices[v + 1] = back + side * Width * 0.5f;
            _vertices[v + 2] = front + side * Width * 0.5f;
            _vertices[v + 3] = front - side * Width * 0.5f;
            _born[i] = Time.time;
            _mesh.vertices = _vertices;
            _refresh = 0f;
            return true;
        }

        private void Update()
        {
            _refresh -= Time.deltaTime;
            if (_refresh > 0f) return;
            _refresh = 0.2f;
            var now = Time.time;
            var count = 0;
            for (var i = 0; i < Capacity; i++)
            {
                var age = now - _born[i];
                var fresh = age < Lifetime ? Mathf.Clamp01((Lifetime - age) / FadeTime) : 0f;
                if (fresh > 0f) count++;
                var c = new Color(1f, 1f, 1f, fresh);
                _colors[i * 4] = c;
                _colors[i * 4 + 1] = c;
                _colors[i * 4 + 2] = c;
                _colors[i * 4 + 3] = c;
            }

            Count = count;
            _mesh.colors = _colors;
        }
    }

    /// <summary>
    /// Leaves footprints on the shared trail while its character walks on the ground: one per stride, left and right
    /// in turn, the stride lengthening with speed. Works with any character that has a CharacterController; an
    /// optional grounded test (the hero's motor) can replace the controller's own.
    /// </summary>
    public sealed class FootprintMaker : MonoBehaviour
    {
        /// <summary>Half the distance between the feet (m).</summary>
        public float Stance = 0.11f;
        public Func<bool> Grounded;

        private CharacterController _controller;
        private Vector3 _last;
        private float _walked;
        private bool _left;

        private void Start()
        {
            _controller = GetComponent<CharacterController>();
            _last = transform.position;
        }

        private void LateUpdate()
        {
            var trail = FootprintTrail.Current;
            var p = transform.position;
            var move = new Vector3(p.x - _last.x, 0f, p.z - _last.z);
            _last = p;
            var grounded = Grounded != null ? Grounded() : _controller == null || _controller.isGrounded;
            var dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (trail == null || !grounded || move.magnitude > 3f || move.sqrMagnitude < 1e-8f)
            {
                _walked = 0f;
                return;
            }

            _walked += move.magnitude;
            var speed = move.magnitude / dt;
            var stride = Mathf.Clamp(speed * 0.34f, 0.55f, 1.2f);
            if (_walked < stride) return;
            _walked = 0f;
            var forward = move.normalized;
            var right = new Vector3(forward.z, 0f, -forward.x);
            _left = !_left;
            trail.Press(p + right * (_left ? -Stance : Stance), forward);
        }
    }
}
