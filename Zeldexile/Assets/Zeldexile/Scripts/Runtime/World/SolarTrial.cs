using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.World.Region;
using Zeldexile.World.Terrain;
using Builder = Zeldexile.World.Region.StylizedTree.Builder;

namespace Zeldexile.World
{
    /// <summary>The three lenses over the doorway mirror the charge of the
    /// copper posts. Only the carved slab and sun lock ride the moving gate.</summary>
    internal sealed class SolarTrial : MonoBehaviour
    {
        private static readonly Color Basalt = new Color32(53, 58, 71, 18);
        private static readonly Color Slate = new Color32(78, 90, 102, 17);
        private static readonly Color Stone = new Color32(162, 147, 124, 10);
        private static readonly Color Rim = new Color32(218, 201, 164, 12);
        private static readonly Color Shade = new Color32(29, 34, 45, 24);
        private static readonly Color Copper = new Color32(212, 111, 56, 236);
        private static readonly Color Bronze = new Color32(123, 65, 38, 187);
        private static readonly Color Gold = new Color32(251, 187, 80, 238);
        private static readonly Color Ivory = new Color32(255, 228, 144, 245);
        private static readonly Color Jade = new Color32(24, 116, 118, 141);
        private static readonly Color Ocean = new Color32(21, 62, 72, 87);
        private static readonly Vector3 Up = Vector3.up;
        private static readonly Vector3 Front = Vector3.back;
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Color Tone(Color c, float t) => new Color(c.r * t, c.g * t, c.b * t, c.a);

        private PowerGate _gate;
        private Transform _arch, _lock;
        private readonly List<Mesh> _meshes = new();
        private readonly Renderer[] _posts = new Renderer[3], _lamps = new Renderer[3];
        private Renderer _lens;
        private Material _charged, _idle;
        private float _opening;

        internal static void Attach(PowerGate gate)
        {
            if (gate == null || gate.Conductors.Count != 3 || gate.TryGetComponent<SolarTrial>(out _)) return;
            var art = gate.gameObject.AddComponent<SolarTrial>();
            art._gate = gate;
            art.Build();
        }

        private void Build()
        {
            // Suppress only the imported art. Keep all puzzle transforms,
            // colliders, strike targets and the physical travel untouched.
            HideModel(transform);
            _idle = Palette.Solid(new Color(0.20f, 0.82f, 0.78f));
            _charged = Palette.Glow(new Color(1f, 0.94f, 0.45f));
            _arch = new GameObject("Pórtico dos três sóis").transform;
            _arch.SetParent(transform.parent, false);
            _arch.SetPositionAndRotation(transform.position, transform.rotation);
            Frame();
            Door();
            for (int i = 0; i < 3; i++)
            {
                var post = _gate.Conductors[i].transform;
                HideModel(post);
                Post(post, i);
            }
        }

        private static void HideModel(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        private Renderer Mount(Transform parent, Stonework work, string label, bool lens = false)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var mesh = StylizedTree.Finish(work.Data, label);
            mesh.name = label;
            mesh.UploadMeshData(true);
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = lens ? _idle : TravelGear.Surface;
            if (lens) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private void LateUpdate()
        {
            if (_gate == null) return;
            for (int i = 0; i < 3; i++)
            {
                bool live = _gate.Conductors[i].IsPowered;
                var glow = live ? _charged : _idle;
                if (_posts[i].sharedMaterial != glow) _posts[i].sharedMaterial = glow;
                var latched = _gate.IsOpen ? _charged : glow;
                if (_lamps[i].sharedMaterial != latched) _lamps[i].sharedMaterial = latched;
            }

            if (!_gate.IsOpen || _opening >= 1f) return;
            if (_opening == 0f) _lens.sharedMaterial = _charged;
            _opening = Mathf.Min(1f, _opening + Time.deltaTime / 0.58f);
            _lock.localRotation = Quaternion.Euler(0f, 0f, -75f * Mathf.SmoothStep(0f, 1f, _opening));
        }

        private void OnDestroy()
        {
            if (_arch != null) Destroy(_arch.gameObject);
            foreach (var mesh in _meshes) if (mesh != null) Destroy(mesh);
        }

        private void Post(Transform post, int index)
        {
            var stone = new Stonework();
            var light = new Stonework();
            // The right-hand post was placed on a steep mountainside. Extend
            // the foundation through the low side of the visible terrain.
            var p = post.position;
            float floor = -1.86f;
            for (int i = 0; i < 12; i++)
            {
                float t = i * Mathf.PI / 6f;
                float h = IslandShape.Height(p.x + 0.85f * Mathf.Cos(t), p.z + 0.85f * Mathf.Sin(t));
                floor = Mathf.Min(floor, h - p.y - 0.30f);
            }
            int courses = Mathf.CeilToInt((-1.33f - floor) / 0.36f);
            for (int j = 0; j < courses; j++)
            {
                float a = Mathf.Lerp(floor, -1.33f, (float)j / courses);
                float b = Mathf.Lerp(floor, -1.33f, (float)(j + 1) / courses);
                stone.Band(a, b - 0.03f, 0.62f, 0.60f, j % 2 == 0 ? Slate : Basalt);
                stone.Band(b - 0.03f, b, 0.60f, 0.62f, Stone);
            }
            stone.Band(-1.33f, -1.24f, 0.65f, 0.65f, Stone);
            stone.Band(-1.24f, -1.06f, 0.65f, 0.49f, Rim);
            stone.Band(-1.06f, -0.96f, 0.50f, 0.48f, Bronze);
            stone.Band(-0.96f, -0.91f, 0.48f, 0.46f, Gold);
            stone.Band(-0.91f, -0.53f, 0.46f, 0.40f, Slate);
            stone.Band(-0.53f, -0.46f, 0.45f, 0.45f, Copper);
            stone.Band(-0.46f, -0.39f, 0.45f, 0.38f, Gold);
            stone.Band(-0.39f, 0.73f, 0.318f, 0.302f, Ocean);
            stone.Band(0.73f, 0.81f, 0.38f, 0.46f, Bronze);
            stone.Band(0.81f, 0.89f, 0.46f, 0.48f, Gold);
            stone.Band(0.89f, 1.00f, 0.48f, 0.44f, Jade);
            stone.Band(1.00f, 1.11f, 0.44f, 0.37f, Copper);
            stone.Band(1.11f, 1.18f, 0.37f, 0.31f, Gold);

            // An exposed crystal cradled by four forked, forged contacts.
            light.Band(1.17f, 1.43f, 0.14f, 0.245f, Color.white);
            light.Band(1.43f, 1.79f, 0.245f, 0.014f, Color.white);
            light.Band(0.917f, 0.964f, 0.48f, 0.477f, Color.white);
            for (int j = 0; j < 8; j++)
            {
                float t = j * Mathf.PI / 4f;
                var outwards = V(Mathf.Sin(t), 0f, -Mathf.Cos(t));
                var side = V(Mathf.Cos(t), 0f, Mathf.Sin(t));
                Vector3 At(float r, float y) => outwards * r + Up * y;
                var rib = V(Mathf.Sin(t + Mathf.PI / 8f), 0f, -Mathf.Cos(t + Mathf.PI / 8f));
                stone.Turn(rib * 0.322f - Up * 0.414f, rib * 0.322f + Up * 0.75f, 0.075f, 0.063f, Copper, 6);
                stone.Turn(At(0.31f, -0.395f), At(0.31f, 0.755f), 0.053f, 0.053f, Bronze, 6);
                light.Turn(At(0.35f, -0.39f), At(0.35f, 0.75f), 0.034f, 0.034f, Color.white, 5);
                stone.Gem(At(0.426f, -0.72f), side * 0.105f, Up * 0.155f, outwards * 0.058f, Copper);
                if (j % 2 != 0) continue;
                stone.Turn(At(0.29f, 1.04f), At(0.344f, 1.34f), 0.105f, 0.085f, Copper, 5);
                stone.Turn(At(0.344f, 1.34f), At(0.273f, 1.65f), 0.085f, 0.012f, Gold, 5);
                stone.Gem(At(0.382f, 0.19f), side * 0.165f, Up * 0.314f, outwards * 0.066f, Gold);
                stone.Gem(At(0.431f, 0.19f), side * 0.127f, Up * 0.256f, outwards * 0.034f, Ocean);
                light.Gem(At(0.457f, 0.19f), side * 0.087f, Up * 0.188f, outwards * 0.05f, Color.white);
            }

            Mount(post, stone, "Condutor e embasamento");
            _posts[index] = Mount(post, light, "Veios de âmbar", true);
        }

        private void Frame()
        {
            var stone = new Stonework(relief: true);
            // Ashlar piers conceal the seam between the sliding slab and
            // the two existing walls. Their coloured recesses face the lake.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 3.25f;
                stone.Panel(x, -0.04f, -0.32f, 0.58f, 4.09f, 0.32f, Basalt);
                stone.Panel(x, -1.62f, -0.50f, 0.81f, 1.05f, 0.42f, Stone, 0.10f);
                stone.Panel(x, -1.15f, -0.54f, 0.83f, 0.14f, 0.45f, Rim);
                stone.Panel(x, -1.02f, -0.49f, 0.72f, 0.15f, 0.44f, Bronze);
                for (int j = 0; j < 5; j++)
                {
                    float y = -0.69f + j * 0.51f;
                    stone.Panel(x, y, -0.455f, 0.64f, 0.496f, 0.40f,
                        Color.Lerp(Stone, Rim, j % 2 == 0 ? 0.32f : 0.15f));
                    stone.Panel(x, y, -0.65f, 0.39f, 0.50f, 0.055f, Slate);
                    stone.Panel(x, y, -0.68f, 0.22f, 0.50f, 0.029f, Ocean);
                    stone.Mark(x, y, -0.703f, 0.101f, 0.169f, 0.045f, j % 2 == 0 ? Gold : Jade);
                }
                stone.Panel(x, 1.59f, -0.48f, 0.70f, 0.17f, 0.55f, Gold);
                stone.Panel(x, 1.78f, -0.48f, 0.88f, 0.30f, 0.65f, Stone);
                stone.Panel(x, 1.95f, -0.48f, 0.98f, 0.13f, 0.70f, Rim);
                stone.Panel(x, 2.27f, -0.45f, 0.86f, 0.56f, 0.64f, Slate);
                stone.Panel(x, 2.60f, -0.45f, 0.96f, 0.15f, 0.68f, Rim);
                stone.Mark(x, 2.27f, -0.79f, 0.31f, 0.26f, 0.084f, Gold);
                stone.Mark(x, 2.27f, -0.86f, 0.178f, 0.16f, 0.083f, Jade);
            }

            stone.Panel(0f, 2.21f, -0.39f, 6.12f, 0.52f, 0.47f, Basalt);
            stone.Panel(0f, 1.99f, -0.50f, 6.33f, 0.10f, 0.345f, Bronze);
            stone.Panel(0f, 2.05f, -0.548f, 6.32f, 0.041f, 0.29f, Gold);
            stone.Panel(0f, 2.49f, -0.355f, 6.10f, 0.165f, 0.66f, Stone);
            stone.Panel(0f, 2.57f, -0.396f, 6.22f, 0.093f, 0.67f, Rim);
            stone.Panel(0f, 2.27f, -0.646f, 5.96f, 0.085f, 0.054f, Copper);
            for (int i = -7; i <= 7; i++)
            {
                if (i % 5 == 0) continue;
                stone.Mark(i * 0.368f, 2.27f, -0.688f, 0.103f, 0.132f, 0.043f, Jade);
            }
            // Three independently powered stones remain visible after the
            // door has gone down. The middle one crowns a rising sun.
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 1.84f;
                float r = i == 1 ? 0.38f : 0.277f;
                if (i == 1)
                {
                    for (int k = -4; k <= 4; k++)
                    {
                        float t = k * 0.31f;
                        var ray = V(Mathf.Sin(t), Mathf.Cos(t), 0f);
                        var across = V(ray.y, -ray.x, 0f);
                        var crest = V(0f, 2.28f, -0.56f) + ray * 0.526f;
                        stone.Gem(crest, across * 0.091f, ray * (k % 2 == 0 ? 0.276f : 0.208f), Front * 0.116f, Copper);
                    }
                }
                stone.Disc(x, 2.27f, -0.72f, r * 1.24f, 0.20f, Basalt, 8);
                stone.Disc(x, 2.27f, -0.816f, r, 0.11f, Gold, 12);
                stone.Disc(x, 2.27f, -0.892f, r * 0.79f, 0.068f, Ocean, 12);
                var lamp = new Stonework(relief: true);
                lamp.Mark(x, 2.27f, -0.927f, r * 0.55f, r * 0.73f, 0.094f, Color.white);
                _lamps[i] = Mount(_arch, lamp, "Olho do pilar " + (i + 1), true);
            }
            Mount(_arch, stone, "Lintel dos três sóis");
        }

        private void Door()
        {
            var slab = new Stonework(relief: true);
            slab.Panel(0f, 0f, 0f, 5.996f, 4f, 0.47f, Shade, 0.015f);
            for (int j = 0; j < 7; j++)
            {
                float x = (j - 3) * 0.832f;
                var color = Color.Lerp(Slate, Basalt, j % 2 == 0 ? 0.40f : 0.16f);
                slab.Panel(x, 0f, -0.240f, 0.82f, 3.81f, 0.073f, color);
                slab.Panel(x, 0f, 0.222f, 0.815f, 3.84f, 0.079f, Stone);
            }
            slab.Panel(0f, 0.072f, -0.30f, 5.64f, 3.38f, 0.071f, Bronze, 0.31f);
            slab.Panel(0f, 0.072f, -0.336f, 5.51f, 3.25f, 0.062f, Copper, 0.27f);
            slab.Panel(0f, 0.072f, -0.37f, 5.39f, 3.13f, 0.055f, Ocean, 0.25f);
            for (int side = -1; side <= 1; side += 2)
            {
                slab.Panel(side * 2.52f, 0.072f, -0.399f, 0.075f, 2.62f, 0.038f, Jade);
                slab.Panel(side * 2.14f, 0.072f, -0.405f, 0.10f, 0.90f, 0.031f, Copper);
                slab.Mark(side * 2.14f, 0.072f, -0.427f, 0.275f, 0.51f, 0.056f, Gold);
                slab.Mark(side * 2.14f, 0.072f, -0.474f, 0.18f, 0.38f, 0.078f, Jade);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 Point(float x, float y) => V(x * side, 0.072f + y * sign, -0.409f);
                    var a = Point(0.78f, 0.54f);
                    var b = Point(1.53f, 0.54f);
                    var c = Point(2.14f, 1.15f);
                    slab.Turn(a, b, 0.045f, 0.045f, Copper, 5);
                    slab.Turn(b, c, 0.045f, 0.045f, Copper, 5);
                    slab.Turn(Point(0.36f, 1.29f), Point(1.67f, 1.29f), 0.032f, 0.032f, Jade, 5);
                    slab.Mark(c.x, c.y, -0.451f, 0.157f, 0.157f, 0.045f, Gold);
                    for (int j = 0; j < 3; j++)
                        slab.Mark(side * (1.07f + j * 0.225f), 0.072f + sign * 0.94f,
                            -0.412f, 0.08f, 0.15f, 0.056f, j == 1 ? Gold : Jade);
                }
            }

            slab.Disc(0f, 0.072f, -0.43f, 1.19f, 0.084f, Shade);
            slab.Disc(0f, 0.072f, -0.47f, 1.075f, 0.052f, Copper);
            slab.Disc(0f, 0.072f, -0.51f, 1.00f, 0.060f, Basalt);
            Mount(transform, slab, "Laje entalhada");

            var dial = new Stonework();
            for (int i = 0; i < 16; i++)
            {
                float t = i * Mathf.PI / 8f;
                var ray = V(Mathf.Sin(t), Mathf.Cos(t), 0f);
                var side = V(ray.y, -ray.x, 0f);
                bool longRay = i % 2 == 0;
                dial.Gem(ray * (longRay ? 0.837f : 0.696f), side * (longRay ? 0.152f : 0.111f),
                    ray * (longRay ? 0.506f : 0.231f), Front * 0.083f, longRay ? Gold : Copper);
            }
            dial.Disc(0f, 0f, -0.026f, 0.59f, 0.11f, Bronze);
            dial.Disc(0f, 0f, -0.093f, 0.535f, 0.076f, Ivory);
            dial.Disc(0f, 0f, -0.15f, 0.456f, 0.067f, Copper);
            dial.Disc(0f, 0f, -0.19f, 0.384f, 0.043f, Jade);
            dial.Disc(0f, 0f, -0.231f, 0.287f, 0.066f, Shade, 8);
            _lock = Mount(transform, dial, "Disco solar").transform;
            _lock.localPosition = Relief(V(0f, 0.072f, -0.55f));
            _lock.localScale = V(1f, 1f, ReliefDepth);
            var lens = new Stonework();
            lens.Mark(0f, 0f, -0.271f, 0.225f, 0.284f, 0.081f, Color.white);
            _lens = Mount(_lock, lens, "Âmbar do selo", true);
        }

        // Fit the stepped carving to the front of the existing half-metre
        // slab. Keep its rear flush with the side walls and leave room for
        // the hero to stand immediately against the closed gate.
        private const float ReliefDepth = 0.36f;
        private static Vector3 Relief(Vector3 p)
        {
            if (p.z < -0.25f) p.z = -0.25f + (p.z + 0.25f) * ReliefDepth;
            return p;
        }

        // A single vertex-colour mesh per rigid assembly, including the
        // bevelled sides, engraved bands and individually faceted stones.
        private sealed class Stonework
        {
            internal readonly Builder Data = new();
            private readonly bool _relief;
            internal Stonework(bool relief = false) => _relief = relief;

            internal void Band(float low, float high, float r, float top, Color c) =>
                Turn(Up * low, Up * high, r, top, c, 8);

            internal void Disc(float x, float y, float z, float r, float depth, Color c, int sides = 32)
            {
                var at = V(x, y, z);
                Turn(at - Front * (depth * 0.5f), at + Front * (depth * 0.5f), r, r * 0.957f, c, sides);
            }

            internal void Turn(Vector3 a, Vector3 b, float low, float high, Color c, int sides)
            {
                var axis = (b - a).normalized;
                var u = Mathf.Abs(axis.x) < 0.002f ? Vector3.right : Vector3.Cross(axis, Front).normalized;
                var v = Vector3.Cross(u, axis);
                var center = (a + b) * 0.5f;
                for (int i = 0; i < sides; i++)
                {
                    Vector3 Edge(float index)
                    {
                        float t = (index + 0.5f) * Mathf.PI * 2f / sides;
                        return u * Mathf.Cos(t) + v * Mathf.Sin(t);
                    }
                    var p = Edge(i);
                    var q = Edge(i + 1);
                    Face(center, c, a + p * low, a + q * low, b + q * high, b + p * high);
                    Face(center, Tone(c, 0.84f), a, a + p * low, a + q * low);
                    Face(center, c, b, b + p * high, b + q * high);
                }
            }

            internal void Mark(float x, float y, float z, float w, float h, float raise, Color c) =>
                Gem(V(x, y, z), Vector3.right * w, Up * h, Front * raise, c);

            internal void Gem(Vector3 center, Vector3 u, Vector3 v, Vector3 lift, Color c)
            {
                var front = center + lift;
                var back = center - lift * 0.62f;
                for (int i = 0; i < 4; i++)
                {
                    var a = center + u;
                    var b = center + v;
                    Face(center, Tone(c, i < 2 ? 1.05f : 0.82f), a, b, front);
                    Face(center, Tone(c, 0.72f), a, b, back);
                    (u, v) = (v, -u);
                }
            }

            internal void Panel(float x, float y, float z, float width, float height,
                float depth, Color c, float cut = 0.045f)
            {
                float w = width * 0.5f, h = height * 0.5f;
                cut = Mathf.Min(cut, Mathf.Min(w, h) * 0.67f);
                float bevel = Mathf.Min(0.033f, Mathf.Min(depth, Mathf.Min(w, h)) * 0.30f);
                var center = V(x, y, z);
                var a = center - Front * (depth * 0.5f);
                var b = center + Front * (depth * 0.5f - bevel);
                var d = b + Front * bevel;
                var corners = new[]
                {
                    V(-w + cut, -h, 0), V(w - cut, -h, 0), V(w, -h + cut, 0), V(w, h - cut, 0),
                    V(w - cut, h, 0), V(-w + cut, h, 0), V(-w, h - cut, 0), V(-w, -h + cut, 0)
                };
                var inset = V(1f - bevel / w, 1f - bevel / h, 1f);
                for (int i = 0; i < corners.Length; i++)
                {
                    var p = corners[i];
                    var q = corners[(i + 1) % corners.Length];
                    var r = Vector3.Scale(p, inset);
                    var s = Vector3.Scale(q, inset);
                    Face(center, Tone(c, 0.89f), a + p, a + q, b + q, b + p);
                    Face(center, Tone(c, 1.11f), b + p, b + q, d + s, d + r);
                    Face(center, c, d, d + r, d + s);
                    Face(center, Tone(c, 0.92f), a, a + p, a + q);
                }
            }

            private void Face(Vector3 inside, Color tint, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
            {
                if (_relief)
                {
                    inside = Relief(inside);
                    a = Relief(a);
                    b = Relief(b);
                    c = Relief(c);
                    if (d.HasValue) d = Relief(d.Value);
                }
                var normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, a - inside) < 0f) normal = -normal;
                var color = Tone(tint, 0.957f + 0.042f * normal.y);
                int k = Data.Add(a, normal, color, default);
                Data.Add(b, normal, color, default);
                Data.Add(c, normal, color, default);
                Data.Tri(k, k + 1, k + 2, inside);
                if (!d.HasValue) return;
                Data.Add(d.Value, normal, color, default);
                Data.Tri(k, k + 2, k + 3, inside);
            }
        }
    }
}
