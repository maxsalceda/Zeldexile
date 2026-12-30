using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.Domain;

namespace Zeldexile.Combat
{
    /// <summary>
    /// The red ray of the Mapinguari: it leaves the pupil already split, a turning cone of rays around a thicker one
    /// that sweeps the mesa from side to side. Thin, faint rays announce where it starts before it burns. Stone stops a ray, so the boulders of the
    /// mesa are shelter. The feet of the rays leave a glowing line that cools down.
    /// </summary>
    public sealed class PrismBeams : MonoBehaviour
    {
        private static readonly int Power = Shader.PropertyToID("_Power"), Shape = Shader.PropertyToID("_Shape"), Tint = Shader.PropertyToID("_Tint");
        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private const float Longest = 64f;

        private Transform _root, _glare;
        private readonly LineRenderer[] _rays = new LineRenderer[PrismPattern.Most];
        private readonly Transform[] _feet = new Transform[PrismPattern.Most];
        private readonly TrailRenderer[] _scars = new TrailRenderer[PrismPattern.Most];
        private readonly Vector3[] _ends = new Vector3[PrismPattern.Most];
        private readonly bool[] _lands = new bool[PrismPattern.Most];
        private Material _beam, _pool, _flare, _scar;
        private Mesh _quad;
        private Light _light;
        private int _count;
        private bool _live;

        /// <summary>The pupil, where every ray is born, and the point of the ground the sweep is passing over.</summary>
        public Vector3 EyeAt { get; private set; }
        public Vector3 Focus { get; private set; }
        public int Count => _count;
        public Vector3 End(int ray) => _ends[ray];
        public bool Burning => _live && _root.gameObject.activeSelf;

        public static PrismBeams Build(Transform owner)
        {
            var go = new GameObject("Raio do Mapinguari");
            go.transform.SetParent(owner.parent, false);
            var beams = go.AddComponent<PrismBeams>();
            beams.Make();
            return beams;
        }

        private Material Paint(float shape, Color tint)
        {
            var material = new Material(Shader.Find("Zeldexile/Prism")) { name = "Prisma " + shape };
            material.SetFloat(Shape, shape);
            material.SetColor(Tint, tint);
            return material;
        }

        private void Make()
        {
            _root = new GameObject("Prisma").transform;
            _root.SetParent(transform, false);
            var red = new Color(1f, 0.07f, 0.06f);
            _beam = Paint(0f, red);
            _pool = Paint(1f, red);
            _flare = Paint(1f, new Color(1f, 0.12f, 0.10f));
            _scar = Paint(3f, new Color(1f, 0.20f, 0.05f));
            _quad = Square();

            _glare = Piece("Olho", _quad, _flare, _root);
            for (var i = 0; i < PrismPattern.Most; i++)
            {
                _rays[i] = Line("Raio " + (i + 1), _root);
                // Neighbours differ a little, as light split by glass does, and all of them stay red.
                var hue = i % 3 == 0 ? Color.white : i % 3 == 1 ? new Color(1f, 2.6f, 0.9f) : new Color(1f, 0.8f, 3.4f);
                _rays[i].startColor = _rays[i].endColor = new Color(Mathf.Min(1f, hue.r), Mathf.Min(1f, hue.g / 3.4f), Mathf.Min(1f, hue.b / 3.4f));
                _feet[i] = Piece("Pé " + (i + 1), _quad, _pool, _root);
                var trail = new GameObject("Marca " + (i + 1)).AddComponent<TrailRenderer>();
                trail.transform.SetParent(transform, false);
                trail.sharedMaterial = _scar;
                trail.alignment = LineAlignment.TransformZ;
                trail.time = 1.5f;
                trail.minVertexDistance = 0.18f;
                trail.startWidth = 0.55f;
                trail.endWidth = 0.18f;
                trail.startColor = Color.white;
                trail.endColor = new Color(1f, 0.6f, 0.4f, 0f);
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.emitting = false;
                _scars[i] = trail;
            }

            _light = new GameObject("Luz").AddComponent<Light>();
            _light.transform.SetParent(_glare, false);
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.22f, 0.16f);
            _light.range = 20f;
            _light.shadows = LightShadows.None;
            _root.gameObject.SetActive(false);
        }

        private LineRenderer Line(string name, Transform parent)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = _beam;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private static Transform Piece(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var view = go.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            return go.transform;
        }

        private void OnDestroy()
        {
            foreach (var thing in new Object[] { _beam, _pool, _flare, _scar, _quad })
                if (thing != null) Destroy(thing);
        }

        public void Hide()
        {
            _live = false;
            _count = 0;
            if (_root != null) _root.gameObject.SetActive(false);
            foreach (var scar in _scars) if (scar != null) scar.emitting = false;
        }

        /// <summary>Draws the figure at <paramref name="k"/>; not live, it is only the announcement.</summary>
        internal void Show(Vector3 eye, Quaternion facing, float ground, PrismDance dance, bool furious, float k, float aim, bool live, float strength, Transform owner, Transform hero)
        {
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            EyeAt = eye;
            Focus = owner.position + facing * Quaternion.Euler(0f, dance == PrismDance.Cross ? 0f : PrismPattern.Sweep(k), 0f) * Vector3.forward * aim;
            Focus = new Vector3(Focus.x, ground, Focus.z);
            _count = PrismPattern.Rays(dance, furious);
            _live = live;
            _beam.SetFloat(Power, live ? 1.1f : 0.42f * strength);
            _pool.SetFloat(Power, live ? strength : 0.45f * strength);
            _flare.SetFloat(Power, live ? 1.1f * strength : 0.7f * strength);
            _light.intensity = live ? 1.1f * strength : 0.5f * strength;
            // The glow of the eye, always turned to who looks, just in front of the helmet.
            var view = Camera.main != null ? (Camera.main.transform.position - eye).normalized : facing * Vector3.forward;
            _glare.SetPositionAndRotation(eye + view * 0.35f, Quaternion.LookRotation(-view));
            _glare.localScale = Vector3.one * (live ? 2.6f : 1.5f);
            for (var i = 0; i < _rays.Length; i++)
            {
                var on = i < _count;
                if (_rays[i].gameObject.activeSelf != on) _rays[i].gameObject.SetActive(on);
                if (!on)
                {
                    _feet[i].gameObject.SetActive(false);
                    _scars[i].emitting = false;
                    continue;
                }

                PrismPattern.Foot(dance, i, _count, k, aim, out var angle, out var radius);
                var foot = owner.position + facing * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                foot.y = ground;
                var thick = PrismPattern.IsMiddle(dance, i, _count);
                _lands[i] = Reach(eye, foot, owner, hero, out var end, out var normal);
                _ends[i] = end;
                // All of them are born in the pupil, thin, and open on their way.
                _rays[i].startWidth = live ? (thick ? 0.42f : 0.20f) * strength : 0.06f;
                _rays[i].endWidth = live ? (thick ? 1.15f : 0.62f) * strength : 0.11f;
                _rays[i].SetPosition(0, eye);
                _rays[i].SetPosition(1, end);
                if (_feet[i].gameObject.activeSelf != _lands[i]) _feet[i].gameObject.SetActive(_lands[i]);
                var lie = Quaternion.LookRotation(normal, facing * Vector3.forward);
                _feet[i].SetPositionAndRotation(end + normal * 0.06f, lie);
                _feet[i].localScale = Vector3.one * (live ? thick ? 3.4f : 2.1f : 0.9f);
                var scar = _scars[i];
                if (live && !scar.emitting) { scar.transform.position = end + normal * 0.05f; scar.Clear(); }
                scar.transform.SetPositionAndRotation(end + normal * 0.05f, lie);
                scar.emitting = live && _lands[i];
            }
        }

        /// <summary>One ray alone, from the pupil to a body, through whatever stands between them; not live, it only takes aim.</summary>
        internal void Strike(Vector3 eye, Vector3 at, bool live, float strength)
        {
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            EyeAt = eye;
            Focus = _ends[0] = at;
            _count = 1;
            _live = live;
            _beam.SetFloat(Power, live ? 1.35f : 0.42f * strength);
            _pool.SetFloat(Power, live ? 1.2f * strength : 0f);
            _flare.SetFloat(Power, (live ? 1.3f : 0.9f) * strength);
            _light.intensity = (live ? 1.6f : 0.6f) * strength;
            var lens = Camera.main;
            Quaternion Facing(Vector3 from) => Quaternion.LookRotation(lens != null ? from - lens.transform.position : at - eye);
            var turn = Facing(eye);
            _glare.SetPositionAndRotation(eye - turn * Vector3.forward * 0.35f, turn);
            _glare.localScale = Vector3.one * (live ? 3.4f : Mathf.Lerp(0.8f, 2.2f, strength));
            for (var i = 0; i < _rays.Length; i++)
            {
                if (_rays[i].gameObject.activeSelf != (i == 0)) _rays[i].gameObject.SetActive(i == 0);
                if (_feet[i].gameObject.activeSelf != (i == 0 && live)) _feet[i].gameObject.SetActive(i == 0 && live);
                _scars[i].emitting = false;
            }

            _rays[0].startWidth = live ? 0.55f * strength : 0.05f;
            _rays[0].endWidth = live ? 1.25f * strength : 0.09f;
            _rays[0].SetPosition(0, eye);
            _rays[0].SetPosition(1, at);
            var where = Facing(at);
            _feet[0].SetPositionAndRotation(at - where * Vector3.forward * 0.5f, where);
            _feet[0].localScale = Vector3.one * 3.2f;
        }

        /// <summary>Where a ray ends: the first solid thing that is not a creature.</summary>
        private static bool Reach(Vector3 from, Vector3 aim, Transform owner, Transform hero, out Vector3 end, out Vector3 normal)
        {
            var way = (aim - from).normalized;
            var count = Physics.RaycastNonAlloc(from, way, Hits, Longest, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = Longest;
            end = from + way * Longest;
            normal = Vector3.up;
            var landed = false;
            for (var i = 0; i < count; i++)
            {
                if (Hits[i].distance >= best) continue;
                var t = Hits[i].collider.transform;
                if (t.IsChildOf(owner) || hero != null && t.IsChildOf(hero) || Hits[i].collider.GetComponentInParent<Health>() != null) continue;
                best = Hits[i].distance;
                end = Hits[i].point;
                normal = Hits[i].normal;
                landed = true;
            }

            return landed;
        }

        /// <summary>Whether a burning ray passes within <paramref name="reach"/> of a body.</summary>
        public bool Touches(Vector3 low, Vector3 high, float reach)
        {
            if (!Burning) return false;
            for (var i = 0; i < _count; i++)
                if (Gap(EyeAt, _ends[i], low, high) < reach) return true;
            return false;
        }

        /// <summary>Shortest distance between two segments.</summary>
        internal static float Gap(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u = b - a, v = d - c, w = a - c;
            float uu = Vector3.Dot(u, u), uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            var det = uu * vv - uv * uv;
            var s = det > 1e-6f ? Mathf.Clamp01((uv * vw - vv * uw) / det) : 0f;
            var t = vv > 1e-6f ? Mathf.Clamp01((uv * s + vw) / vv) : 0f;
            s = uu > 1e-6f ? Mathf.Clamp01((uv * t - uw) / uu) : 0f;
            return Vector3.Distance(a + u * s, c + v * t);
        }

        private static Mesh Square()
        {
            var mesh = new Mesh { name = "Poça de luz" };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
