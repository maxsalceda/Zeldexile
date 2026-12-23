using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zeldexile.Gameplay
{
    /// <summary>The three trial rewards share a sun motif with the shield. The metalwork,
    /// barrel lid and reward are children of the original interaction/collision box.</summary>
    internal sealed class TrialCoffer : MonoBehaviour
    {
        private static readonly Color Iron = Paint(0x253340, 0.37f), Bronze = Paint(0xa55125, 0.58f);
        private static readonly Color Brass = Paint(0xe49936, 0.67f), Edge = Paint(0xffda75, 0.73f);
        private static readonly Color Jade = Paint(0x147579, 0.30f), Dark = Paint(0x162335, 0.21f);
        private static readonly Color Oak = Paint(0x9a4523), Pine = Paint(0xc16b34);
        private static readonly Color Sun = Paint(0xffcf42, 1f);
        private static readonly Vector3 Hinge = P(0, 47, 37);
        private Material _metal, _rays;
        private Mesh _baseMesh, _lidMesh, _orbMesh, _rayMesh;
        private Transform _lid, _orb, _lightShafts;
        private Color _jewel;
        private Light _light;
        private AudioClip _song;
        private float _age;

        private static Color Paint(int hex, float kind = 0f) =>
            new((hex >> 16) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, kind);
        private static Vector3 P(float x, float y, float z) => new(x, y, z);

        internal static TrialCoffer Dress(TrialChest chest)
        {
            if (!chest.TryGetComponent<BoxCollider>(out var box) || chest.transform.childCount == 0) return null;
            var old = chest.transform.GetChild(0).gameObject;
            var root = new GameObject("Relicário do sol");
            root.transform.SetParent(chest.transform, false);
            root.transform.localPosition = box.center - Vector3.up * (box.size.y * 0.5f);
            var art = root.AddComponent<TrialCoffer>();
            // On the island the topaz one stands with its back to the pillars.
            if (chest.MaterialId == "topazio" && !chest.Faced) root.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            art.Forge(chest.MaterialId);
            old.SetActive(false);
            Destroy(old);
            return art;
        }

        private void Forge(string id)
        {
            enabled = false;
            _jewel = id == "safira" ? Paint(0x53adff, 1f) : id == "rubi" ? Paint(0xff4151, 1f) : Sun;
            _metal = new Material(Shader.Find("Zeldexile/TrialCoffer")) { name = "Cobre solar" };
            var body = new Parts();
            Case(body);
            _baseMesh = body.Finish("Madeira e ferragens");
            Mount(_baseMesh, _metal);
            var cover = new Parts();
            Cover(cover);
            _lidMesh = cover.Finish("Tampa abobadada", Hinge);
            _lid = Mount(_lidMesh, _metal);
            _lid.localPosition = Hinge * 0.01f;
        }

        private Transform Mount(Mesh mesh, Material mat, bool shadow = true)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var view = part.AddComponent<MeshRenderer>();
            view.sharedMaterial = mat;
            if (!shadow) view.shadowCastingMode = ShadowCastingMode.Off;
            return part.transform;
        }

        // In centimetres, with the front facing -Z. The space under the cover
        // remains open, with a lowered velvet tray and a scattering of coins.
        private void Case(Parts b)
        {
            b.Box(P(0, 6, 0), P(114, 10, 74), Iron);
            b.Box(P(0, 11, 0), P(116, 3, 76), Brass);
            b.Box(P(0, 22, 0), P(109, 21, 68), Dark);
            b.Box(P(0, 33, 0), P(106, 2, 66), Paint(0x70263b));
            for (int s = -1; s <= 1; s += 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    var wood = k == 1 ? Pine : Oak;
                    b.Box(P(0, 17.3f + k * 10, s * 34), P(111, 9.5f, 6), wood);
                    b.Box(P(s * 53, 17.3f + k * 10, 0), P(5, 9.5f, 66), wood);
                }
                b.Box(P(0, 44, s * 34), P(114, 6, 7), Iron);
                b.Box(P(0, 46, s * 34), P(115, 1.8f, 8), Brass);
                b.Box(P(s * 53, 44, 0), P(7, 6, 67), Iron);
                b.Box(P(s * 53, 46, 0), P(8, 1.8f, 67), Brass);
                b.Box(P(s * 56, 26, 0), P(2.4f, 20, 43), Jade);
                for (int z = -1; z <= 1; z += 2)
                {
                    b.Box(P(s * 49, 6, z * 31), P(19, 12, 17), Bronze);
                    b.Box(P(s * 49, 3, z * 31), P(20, 4, 18), Brass);
                    b.Box(P(s * 45, 28, z * 37), P(14, 39, 5), Iron);
                    b.Box(P(s * 45, 28, z * 39), P(10, 37, 3), Jade);
                    for (int e = -1; e <= 1; e += 2)
                    {
                        b.Box(P(s * 45 + e * 5.6f, 28, z * 40), P(1.6f, 37, 2), Brass);
                        b.Tube(P(s * 45, 27 + e * 11, z * 40), P(s * 45, 27 + e * 11, z * 42), 2.7f, 1.8f, Edge, 8);
                    }
                    b.Box(P(s * 25, 28, z * 37), P(22, 10, 2), Bronze);
                    b.Box(P(s * 25, 28, z * 38), P(20, 8, 2), Dark);
                    for (int k = -1; k <= 1; k++)
                        b.Box(P(s * 25 + k * 6, 28, z * 39), P(3.6f, 3.6f, 1),
                            k == 0 ? _jewel : Paint(0x4bede0, 1f), Quaternion.Euler(0, 0, 45));
                }
                // Swing handles, set into the two short sides.
                for (int end = -1; end <= 1; end += 2)
                {
                    b.Tube(P(s * 56, 31, end * 13), P(s * 60, 31, end * 13), 4, 3, Brass, 8);
                    b.Tube(P(s * 60, 31, end * 13), P(s * 60, 22, end * 11), 1.65f, 1.65f, Bronze);
                }
                b.Tube(P(s * 60, 22, -11), P(s * 60, 22, 11), 2, 2, Edge);
                b.Tube(P(s * 42, 47, 37), P(s * 22, 47, 37), 3.5f, 3.5f, Bronze, 10);
            }
            for (int i = 0; i < 18; ++i)
            {
                var p = P((i * 37 % 81) - 40, 34, (i * 23 % 45) - 22);
                b.Tube(p, p + Vector3.up * (1.2f + i % 5), 5.1f, 5.1f, i % 2 == 1 ? Brass : Edge, 10);
            }
            Seal(b, P(0, 28, -39), 1f, _jewel);
        }

        private static void Seal(Parts b, Vector3 p, float scale, Color jewel)
        {
            var n = Vector3.back * scale;
            b.Tube(p - n * 2, p + n * 1.5f, 16, 15, Bronze, 16);
            b.Tube(p + n, p + n * 2, 14.3f, 14.3f, Brass, 16);
            b.Tube(p + n * 2, p + n * 2.7f, 13.1f, 12.7f, Dark, 16);
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.PI * i / 4;
                var r = P(Mathf.Cos(a), Mathf.Sin(a), 0);
                var side = P(-r.y, r.x, 0);
                var tip = p + r * (i % 2 == 0 ? 17 : 12) + n * 3.3f;
                var peak = p + r * 5 + n * 5;
                var basePoint = p + r * 4 + n * 2.8f;
                b.Face(peak, basePoint + side * 2.8f, tip, Edge, p);
                b.Face(peak, basePoint - side * 2.8f, tip, Brass, p);
            }
            b.Tube(p + n * 3, p + n * 5, 6.8f, 6.1f, Edge, 12);
            b.Tube(p + n * 5, p + n * 6, 5.4f, 4.9f, Iron, 12);
            b.Tube(p + n * 6, p + n * 8, 4.5f, 3.2f, jewel, 8);
        }

        private void Cover(Parts b)
        {
            b.Box(P(0, 50, 0), P(114, 5.6f, 75), Iron);
            b.Box(P(0, 52, 0), P(116, 2.7f, 76), Brass);
            b.Box(P(0, 47.5f, 0), P(92, 1.4f, 53), Jade);
            b.Box(P(0, 47, 0), P(86, 1, 47), Dark);
            for (int i = 0; i < 10; ++i)
            {
                Vector3 Rim(int j)
                {
                    float a = Mathf.PI * j / 10f;
                    return P(0, 53 + Mathf.Sin(a) * 23, -Mathf.Cos(a) * 36);
                }
                var a = Rim(i);
                var c = Rim(i + 1);
                var mid = (a + c) * 0.5f;
                var d = c - a;
                var tilt = Quaternion.Euler(-Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg, 0, 0);
                var normal = tilt * Vector3.up;
                b.Box(mid, P(110, 3.6f, d.magnitude + 0.37f), i % 2 == 0 ? Oak : Pine, tilt);
                for (int s = -1; s <= 1; s += 2)
                {
                    var side = Vector3.right * (s * 55);
                    b.Face(side + P(0, 52, 0), side + a, side + c, Jade, mid);
                    var strap = mid + Vector3.right * (s * 45) + normal * 2;
                    b.Box(strap, P(14, 4, d.magnitude + 2.3f), Iron, tilt);
                    b.Box(strap + normal * 1.8f, P(10, 1.4f, d.magnitude + 2.1f), Jade, tilt);
                    for (int e = -1; e <= 1; e += 2)
                        b.Box(strap + Vector3.right * (e * 5.5f) + normal * 2,
                            P(1.8f, 1.7f, d.magnitude + 3), Brass, tilt);
                    if (i % 3 == 0)
                        b.Tube(strap + normal * 2, strap + normal * 4, 2.3f, 1.4f, Edge);
                }
                b.Box(mid + normal * 1.8f, P(9, 2, d.magnitude + 1.9f), Bronze, tilt);
                b.Box(mid + normal * 2.8f, P(3.6f, 0.9f, d.magnitude + 1.9f), Edge, tilt);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var end = Vector3.right * s;
                b.Tube(P(s * 55, 62, 0), P(s * 57, 62, 0), 9, 8, Brass, 10);
                b.Tube(P(s * 57, 62, 0), P(s * 58, 62, 0), 6, 5, Dark, 10);
                b.Tube(P(s * 58, 62, 0), P(s * 59, 62, 0), 4, 3, _jewel, 8);
                b.Tube(Hinge + end * 14, Hinge + end * 22, 3, 3, Edge, 10);
            }
        }

        internal Vector3 Latch => transform.TransformPoint(P(0f, 0.53f, -0.42f));

        /// <summary>Open since before the journey was saved: no light, no song.</summary>
        internal void StandOpen(float squash)
        {
            Unsquash(squash);
            _lid.localRotation = Quaternion.Euler(OpenAngle - Settle, 0, 0);
            _metal.SetFloat("_Lit", Rest);
        }

        private const float OpenAngle = 108f, Settle = 7f, Rest = 0.09f;

        // TrialChest retains its original collision change. Undo it only on the art.
        private void Unsquash(float squash)
        {
            transform.localScale = P(1, 1f / squash, 1);
            transform.localPosition /= squash;
        }

        internal void Reveal(float squash, float delay)
        {
            _age = -delay;
            Unsquash(squash);
            var orb = new Parts();
            Seal(orb, Vector3.zero, 1f, Sun);
            _orbMesh = orb.Finish("Orbe de espírito");
            _orb = Mount(_orbMesh, _metal, false);
            _orb.localScale = Vector3.zero;

            var rays = new Parts();
            for (int j = 0; j < 16; j++)
            {
                float angle = j * Mathf.PI / 8;
                var ray = P(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var width = P(-ray.z, 0, ray.x) * (3.5f + j % 5);
                var start = ray * 11;
                var tip = ray * (24 + 5 * (j % 7)) + Vector3.up * (53 + j * 37 % 95);
                rays.Shine(start, tip, width);
            }
            _rays = new Material(Shader.Find("Zeldexile/ImpactInk"));
            _rayMesh = rays.Finish("Partículas solares");
            _lightShafts = Mount(_rayMesh, _rays, false);
            _lightShafts.localPosition = P(0, 0.41f, 0);
            _lightShafts.localScale = Vector3.zero;
            _light = new GameObject("Luz do prêmio").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.transform.localPosition = P(0, 0.78f, 0);
            _light.type = LightType.Point;
            _light.shadows = LightShadows.None;
            _light.range = 2.8f;
            _light.color = new Color(1f, 0.64f, 0.23f);
            _light.intensity = 0;
            var sound = gameObject.AddComponent<AudioSource>();
            sound.spatialBlend = 0.67f;
            sound.minDistance = 4f;
            sound.dopplerLevel = 0;
            sound.playOnAwake = false;
            _song = Chime();
            if (_song != null)
            {
                sound.clip = _song;
                sound.volume = 0.55f;
                sound.PlayDelayed(delay);
            }
            enabled = true;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float swing = Mathf.SmoothStep(0f, 1f, (_age - 0.07f) / 0.47f);
            float settle = Mathf.SmoothStep(0f, 1f, (_age - 0.54f) / 0.22f);
            _lid.localRotation = Quaternion.Euler(OpenAngle * swing - Settle * settle, 0, 0);
            float peak = Mathf.SmoothStep(0f, 1f, (_age - 0.19f) / 0.29f);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (_age - 0.92f) / 0.52f);
            _light.intensity = peak * fade * 1.56f;
            _lightShafts.localRotation = Quaternion.Euler(0, _age * 57f, 0);
            _lightShafts.localScale = Vector3.one * (peak * fade);
            _orb.localScale = Vector3.one * (peak * fade * 1.25f);
            _orb.localPosition = P(0, 0.43f + Mathf.SmoothStep(0, 0.92f, (_age - 0.19f) / 0.64f) + (1f - fade) * 0.49f, 0);
            _orb.localRotation = Quaternion.Euler(0, -62f * (1f - peak) + 23f * Mathf.Sin(_age * 4f), 0);
            if (_age < 1.45f) return;
            _metal.SetFloat("_Lit", Rest);
            _light.enabled = false;
            _lightShafts.gameObject.SetActive(false);
            _orb.gameObject.SetActive(false);
            enabled = false;
        }

        private static AudioClip Chime()
        {
            const int rate = 22050;
            var data = new float[rate * 3 / 2];
            float[] notes = { 587.33f, 739.99f, 880f, 1174.66f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float tone = 0.35f * Mathf.Sin(1450f * t + 5f * Mathf.Sin(77f * t)) * Mathf.Exp(-29f * t);
                for (int j = 0; j < notes.Length; ++j)
                {
                    float local = t - 0.18f - 0.119f * j;
                    if (local < 0f) continue;
                    float a = local * notes[j] * Mathf.PI * 2f;
                    tone += (0.25f * Mathf.Sin(a) + 0.085f * Mathf.Sin(a * 2.006f) + 0.04f * Mathf.Sin(a * 3.41f))
                        * Mathf.Exp(-local * 6f) * Mathf.Clamp01(local * 170f);
                }
                data[i] = tone * Mathf.Clamp01((1.5f - t) * 18f);
            }
            var clip = AudioClip.Create("Tesouro do sol", data.Length, 1, rate, false);
            if (clip != null) clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_baseMesh != null) Destroy(_baseMesh);
            if (_lidMesh != null) Destroy(_lidMesh);
            if (_orbMesh != null) Destroy(_orbMesh);
            if (_rayMesh != null) Destroy(_rayMesh);
            if (_metal != null) Destroy(_metal);
            if (_rays != null) Destroy(_rays);
            if (_song != null) Destroy(_song);
        }

        private sealed class Parts
        {
            private readonly List<Vector3> _points = new();
            private readonly List<Color32> _colors = new();
            private readonly List<int> _faces = new();

            private void Vertex(Vector3 p, Color color)
            {
                _faces.Add(_points.Count);
                _points.Add(p);
                _colors.Add(color);
            }

            internal void Face(Vector3 a, Vector3 b, Vector3 c, Color tint, Vector3 inside)
            {
                bool reverse = Vector3.Dot(Vector3.Cross(b - a, c - a), a - inside) < 0;
                Vertex(a, tint);
                Vertex(reverse ? c : b, tint);
                Vertex(reverse ? b : c, tint);
            }

            internal void Shine(Vector3 start, Vector3 tip, Vector3 width)
            {
                var gold = new Color(1f, 0.62f, 0.08f, 0.53f);
                var end = new Color(1f, 0.87f, 0.34f, 0);
                Vertex(start - width * 0.45f, gold);
                Vertex(start + width * 0.45f, gold);
                Vertex(tip + width, end);
                Vertex(start - width * 0.45f, gold);
                Vertex(tip + width, end);
                Vertex(tip - width, end);
                var star = new Color(1, 0.91f, 0.42f, 0.97f);
                Face(tip + Vector3.up * 6, tip + width * 0.45f, tip - width * 0.45f, star, start);
                Face(tip - Vector3.up * 6, tip + width * 0.45f, tip - width * 0.45f, star, start);
            }

            internal void Box(Vector3 p, Vector3 size, Color c) => Box(p, size, c, Quaternion.identity);

            internal void Box(Vector3 p, Vector3 size, Color c, Quaternion turn)
            {
                var x = turn * Vector3.right * (size.x * 0.5f);
                var y = turn * Vector3.up * (size.y * 0.5f);
                var z = turn * Vector3.forward * (size.z * 0.5f);
                void Wall(Vector3 axial, Vector3 a, Vector3 b)
                {
                    var o = p + axial;
                    Face(o - a - b, o + a - b, o + a + b, c, p);
                    Face(o - a - b, o + a + b, o - a + b, c, p);
                }
                Wall(x, y, z); Wall(-x, y, z);
                Wall(y, x, z); Wall(-y, x, z);
                Wall(z, x, y); Wall(-z, x, y);
            }

            internal void Tube(Vector3 a, Vector3 b, float r, float s, Color tint, int sides = 6)
            {
                var axis = (b - a).normalized;
                var x = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.85f ? Vector3.up : Vector3.forward).normalized;
                var y = Vector3.Cross(axis, x);
                Vector3 Dir(int i) => x * Mathf.Cos(2f * Mathf.PI * i / sides) + y * Mathf.Sin(2f * Mathf.PI * i / sides);
                var mid = (a + b) * 0.5f;
                for (int i = 0; i < sides; ++i)
                {
                    var u = Dir(i);
                    var v = Dir((i + 1) % sides);
                    Face(a, a + r * u, a + r * v, tint, mid);
                    Face(b, b + s * u, b + s * v, tint, mid);
                    Face(a + r * u, b + s * u, b + s * v, tint, mid);
                    Face(a + r * u, b + s * v, a + r * v, tint, mid);
                }
            }

            internal Mesh Finish(string name, Vector3 pivot = default)
            {
                for (int i = 0; i < _points.Count; ++i) _points[i] = (_points[i] - pivot) * 0.01f;
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_points);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
