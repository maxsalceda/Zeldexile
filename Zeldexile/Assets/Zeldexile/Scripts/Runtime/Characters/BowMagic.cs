using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The light a bow is made of: a dozen slivers that gather on it while it takes shape in the hand, and as many that
    /// drift off it when it goes. One small mesh, only while there is something to draw. Costs no mana: it is only seen.
    /// </summary>
    internal sealed class BowMagic : MonoBehaviour
    {
        private const int Capacity = 40;
        private static readonly Color Pale = new Color(1f, 0.96f, 0.80f), Tinge = new Color(0.36f, 0.88f, 0.76f);

        private struct Sliver
        {
            /// <summary>Coming: from where, in the bow's space, to a point of it. Leaving: a place and a speed in the world.</summary>
            public Vector3 From, To;
            public bool Coming;
            public float Age, Life, Size, Turn;
        }

        private readonly Sliver[] _slivers = new Sliver[Capacity];
        private readonly List<Vector3> _points = new(Capacity * 4);
        private readonly List<Color32> _colors = new(Capacity * 4);
        private readonly List<int> _faces = new(Capacity * 6);
        /// <summary>Its own luck: looking at a bow changes nothing in the world.</summary>
        private static readonly System.Random Luck = new(7283);
        private int _count;
        private Mesh _mesh;
        private Material _ink;
        private MeshRenderer _view;

        internal int Count => _count;

        internal static BowMagic Create(Transform bow)
        {
            var go = new GameObject("Luz do arco");
            // Beside the hero and not under him: what leaves the bow stays behind in the air.
            var magic = go.AddComponent<BowMagic>();
            magic._mesh = new Mesh { name = "Lascas de luz" };
            magic._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = magic._mesh;
            magic._ink = new Material(Shader.Find("Zeldexile/ImpactInk")) { name = "Luz do arco" };
            var view = magic._view = go.AddComponent<MeshRenderer>();
            view.enabled = false;
            view.sharedMaterial = magic._ink;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return magic;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_ink != null) Destroy(_ink);
        }

        internal static float Between(float a, float b) => Mathf.Lerp(a, b, (float)Luck.NextDouble());

        internal static Vector3 Around() => Quaternion.Euler(0f, Between(0f, 360f), 0f) * Quaternion.Euler(Mathf.Asin(Between(-1f, 1f)) * Mathf.Rad2Deg, 0f, 0f) * Vector3.forward;

        private void Add(Sliver s)
        {
            if (_count < Capacity) _slivers[_count++] = s;
        }

        /// <summary>A sliver on its way to a point of the bow, both in the bow's space.</summary>
        internal void Gather(Vector3 to, float life)
        {
            var way = Around();
            way.y *= 0.6f;
            // From ahead and from the sides, never through his arm.
            way.z = Mathf.Abs(way.z);
            Add(new Sliver { From = to + way * Between(0.11f, 0.24f), To = to, Coming = true, Life = life, Size = Between(0.030f, 0.055f), Turn = Between(-0.05f, 0.05f) });
        }

        /// <summary>A sliver let go at a point of the world.</summary>
        internal void Release(Vector3 at, Vector3 speed) =>
            Add(new Sliver { From = at, To = speed, Life = Between(0.32f, 0.58f), Size = Between(0.026f, 0.050f), Turn = Between(0f, 6.28f) });

        internal void Clear()
        {
            _count = 0;
            if (_view.enabled) _view.enabled = false;
        }

        /// <summary>Moves and draws them. Called by the bow once it is in its place for this frame.</summary>
        internal void Draw(Transform bow, bool seen, float dt)
        {
            if (_count == 0 && !_view.enabled) return;
            _points.Clear();
            _colors.Clear();
            _faces.Clear();
            var camera = Camera.main;
            var eye = camera != null ? camera.transform.position : Vector3.zero;
            for (var i = _count - 1; i >= 0; i--)
            {
                ref var s = ref _slivers[i];
                s.Age += dt;
                if (s.Age >= s.Life)
                {
                    _slivers[i] = _slivers[--_count];
                    continue;
                }

                if (camera == null) continue;
                var t = s.Age / s.Life;
                Vector3 at, along;
                float light;
                if (s.Coming)
                {
                    var way = s.To - s.From;
                    var bend = Vector3.Cross(way, Vector3.up) * (s.Turn * 9f * t * (1f - t));
                    at = bow.TransformPoint(Vector3.Lerp(s.From, s.To, t * t) + bend);
                    along = bow.TransformVector(way);
                    light = Mathf.Clamp01(t * 4f);
                }
                else
                {
                    // It leaves with what is left of the hand's speed and rises like an ember.
                    var spent = (1f - Mathf.Exp(-4f * s.Age)) * 0.25f;
                    at = s.From + s.To * spent + Vector3.up * (0.30f * s.Age * s.Age + 0.08f * s.Age);
                    along = s.To * Mathf.Exp(-4f * s.Age) + Vector3.up * (0.6f * s.Age + 0.08f);
                    light = Mathf.Clamp01((1f - t) * 1.6f);
                }

                var view = at - eye;
                if (view.sqrMagnitude < 0.16f) continue;
                var side = Vector3.Cross(view, along);
                if (side.sqrMagnitude < 1e-8f) continue;
                along = along.normalized * (s.Size * (s.Coming ? 1f : 1f - 0.5f * t));
                side = side.normalized * (s.Size * 0.13f);
                var tint = Color.Lerp(Pale, Tinge, s.Coming ? 1f - t : t);
                tint.a = light * 0.85f;
                var a = _points.Count;
                _points.Add(at - along);
                _points.Add(at + side + along * 0.2f);
                _points.Add(at + along * 0.6f);
                _points.Add(at - side + along * 0.2f);
                Color32 c = tint;
                var tail = c;
                tail.a = 0;
                _colors.Add(tail);
                _colors.Add(c);
                _colors.Add(c);
                _colors.Add(c);
                _faces.Add(a);
                _faces.Add(a + 1);
                _faces.Add(a + 2);
                _faces.Add(a);
                _faces.Add(a + 2);
                _faces.Add(a + 3);
            }

            _view.enabled = seen && _faces.Count > 0;
            if (!_view.enabled) return;
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_faces, 0);
        }
    }
}
