using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Gameplay
{
    /// <summary>The Dawn Keeper. The entire carving, metalwork and offerings share one
    /// mesh. The existing statue object owns the interaction and collision volume.</summary>
    internal sealed class TrialShrine : MonoBehaviour
    {
        private Mesh _stone;
        private Material _glaze;
        private AudioSource _bell;
        private UI.GameHud _visitor;
        private float _delay;
        private static readonly int Prayer = Shader.PropertyToID("_Prayer");

        internal static void Build(Transform parent)
        {
            var root = new GameObject("Guardiã da Aurora");
            root.transform.SetParent(parent, false);
            root.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
            var art = root.AddComponent<TrialShrine>();
            art._stone = new Carving().Finish();
            art._glaze = new Material(Shader.Find("Zeldexile/TrialShrine")) { name = "Calcário da aurora" };
            root.AddComponent<MeshFilter>().sharedMesh = art._stone;
            root.AddComponent<MeshRenderer>().sharedMaterial = art._glaze;
            art._bell = root.AddComponent<AudioSource>();
            art._bell.playOnAwake = false;
            art._bell.spatialBlend = 0.52f;
            art._bell.minDistance = 3.5f;
            art._bell.volume = 0.14f;
            art._bell.clip = Chime();
        }

        // Two slightly beating partials linger as the higher note enters.
        private static AudioClip Chime()
        {
            const int hz = 24000;
            var sound = new float[hz * 2];
            float Strike(float at, float f)
            {
                if (at < 0f) return 0f;
                float phase = at * 2f * Mathf.PI * f;
                float ring = Mathf.Sin(phase) + 0.26f * Mathf.Sin(phase * 1.004f)
                    + 0.37f * Mathf.Sin(phase * 2.41f) * Mathf.Exp(-6f * at);
                return ring * Mathf.SmoothStep(0f, 1f, at * 70f) * Mathf.Exp(-2.65f * at);
            }
            for (int i = 0; i < sound.Length; i++)
            {
                float t = (float)i / hz;
                sound[i] = (0.26f * Strike(t, 587.33f) + 0.15f * Strike(t - 0.29f, 880f))
                    * Mathf.SmoothStep(1f, 0f, (t - 1.86f) / 0.14f);
            }
            var clip = AudioClip.Create("Sino da aurora", sound.Length, 1, hz, false);
            clip.SetData(sound, 0);
            return clip;
        }

        private void OnEnable() => World.GoddessStatue.Opened += Welcome;
        private void OnDisable() => World.GoddessStatue.Opened -= Welcome;

        private void Welcome(World.GoddessStatue shrine)
        {
            if (shrine.transform != transform.parent) return;
            _visitor = FindAnyObjectByType<UI.GameHud>();
            _delay = 0.59f;
        }

        private void Update()
        {
            if (_visitor == null) return;
            if (!_visitor.Praying) { _visitor = null; return; }
            _delay -= Time.deltaTime;
            if (_delay > 0f) return;
            _visitor = null;
            _bell.Play();
            _glaze.SetFloat(Prayer, Time.time);
        }

        private void OnDestroy()
        {
            if (_bell != null && _bell.clip != null) Destroy(_bell.clip);
            if (_stone != null) Destroy(_stone);
            if (_glaze != null) Destroy(_glaze);
        }

        private sealed class Carving
        {
            // Dimensions in centimetres. Front is -Z. Alpha selects the finish:
            // stone, bronze, fresh foliage or luminous enamel.
            private static Vector3 P(float x, float y, float z = 0f) => new(x, y, z);
            private static Color Paint(int rgb, float finish = 0f) =>
                new((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, finish);
            private static Color Shade(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);
            private static readonly Color Chalk = Paint(0xe2d7bb), Ivory = Paint(0xffecc9), Ash = Paint(0x9aa2a1);
            private static readonly Color Veil = Paint(0x82abae), Blue = Paint(0x477380), Deep = Paint(0x244653);
            private static readonly Color Joint = Paint(0x34454d), Rock = Paint(0x777e79);
            private static readonly Color Bronze = Paint(0x955323, 0.4f), Gold = Paint(0xe7a94f, 0.4f);
            private static readonly Color Edge = Paint(0xffdb81, 0.4f), Jade = Paint(0x238c8a, 0.38f);
            private static readonly Color Light = Paint(0xffbd47, 1f), Dawn = Paint(0xffecac, 1f);
            private static readonly Color Opal = Paint(0x62efe2, 0.9f);
            private static readonly Vector3 Front = Vector3.back;
            private const float Tau = 2f * Mathf.PI;
            private readonly List<Vector3> _points = new(12000);
            private readonly List<Color> _colors = new(12000);
            private readonly List<int> _faces = new(60000);

            internal Mesh Finish()
            {
                Sculpt();
                var mesh = new Mesh { name = "A guardiã e a primeira luz" };
                mesh.SetVertices(_points);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }

            private void Sculpt()
            {
                Dais();
                Robe();
                Face();
                Halo();
                for (int side = -1; side <= 1; side += 2)
                {
                    Sleeve(side);
                    Garland(side);
                }
                Mantle();
                Sun();
            }

            // A sweep is built from welded rings. Keep the flat ends separate
            // from the curved sides so ridges read even at a distance.
            private int Add(Vector3 p, Color c)
            {
                _points.Add(p * 0.01f);
                _colors.Add(c);
                return _points.Count - 1;
            }

            private void Tri(int a, int b, int c)
            {
                _faces.Add(a);
                _faces.Add(b);
                _faces.Add(c);
            }

            private void Join(int start, int end, int count)
            {
                for (int k = 0; k < count; k++)
                {
                    int next = (k + 1) % count;
                    Tri(start + k, end + k, start + next);
                    Tri(start + next, end + k, end + next);
                }
            }

            private void Ends(int first, int last, int count)
            {
                int caps = _points.Count;
                for (int i = 0; i < count * 2; i++)
                {
                    int source = i < count ? first + i : last + i - count;
                    _points.Add(_points[source]);
                    _colors.Add(_colors[source]);
                }
                first = caps;
                last = caps + count;
                for (int k = 1; k < count - 1; k++)
                {
                    Tri(first, first + k, first + k + 1);
                    Tri(last, last + k + 1, last + k);
                }
            }

            private void Lathe(int count, Color color, int folds, params (float y, float width, float depth, float z)[] profile)
            {
                int first = _points.Count;
                for (int j = 0; j < profile.Length; j++)
                {
                    var (y, width, depth, z) = profile[j];
                    int ring = _points.Count;
                    for (int k = 0; k < count; k++)
                    {
                        float a = Tau * (k + (count <= 12 ? 0.5f : 0f)) / count;
                        float fold = folds == 0 ? 0f : Mathf.Cos(folds * a + 0.8f * Mathf.Sin(3f * a + 0.032f * y));
                        float scale = 1f + fold * 0.092f;
                        Add(P(Mathf.Sin(a) * width * scale, y, z - Mathf.Cos(a) * depth * scale),
                            Shade(color, (folds == 0 ? 1f : 0.94f + 0.12f * fold) * (j == 0 ? 0.82f : 1f)));
                    }
                    if (j != 0) Join(ring - count, ring, count);
                }
                Ends(first, _points.Count - count, count);
            }

            // Sweep an oval along a sculptor's gesture. The second radius is the
            // thickness measured towards the viewer, or towards a flower's normal.
            private void Sweep(Color color, int count, Vector3 normal,
                params (Vector3 p, float width, float depth)[] path)
            {
                int first = _points.Count;
                for (int j = 0; j < path.Length; j++)
                {
                    var (p, width, depth) = path[j];
                    var axis = (path[j == path.Length - 1 ? j : j + 1].p - path[j == 0 ? 0 : j - 1].p).normalized;
                    var across = Vector3.Cross(normal, axis);
                    if (across.sqrMagnitude < 0.001f) across = Vector3.Cross(Vector3.right, axis);
                    across.Normalize();
                    var face = Vector3.Cross(axis, across);
                    int ring = _points.Count;
                    for (int k = 0; k < count; k++)
                    {
                        float a = Tau * k / count;
                        Add(p + across * (Mathf.Sin(a) * width) + face * (Mathf.Cos(a) * depth),
                            Shade(color, j == 0 ? 0.82f : 1f));
                    }
                    if (j != 0) Join(ring - count, ring, count);
                }
                Ends(first, _points.Count - count, count);
            }

            private void Line(Color c, float radius, params Vector3[] path)
            {
                var knots = new (Vector3, float, float)[path.Length];
                for (int i = 0; i < path.Length; i++) knots[i] = (path[i], radius, radius);
                Sweep(c, 6, Front, knots);
            }

            private void Oval(Vector3 center, float w, float h, float d, Color c, int n = 12)
            {
                const int rows = 7;
                int first = _points.Count;
                for (int i = 0; i < rows; i++)
                {
                    float a = (i / (rows - 1f) - 0.5f) * 3.03f;
                    int ring = _points.Count;
                    for (int k = 0; k < n; k++)
                    {
                        float b = Tau * k / n;
                        Add(center + P(Mathf.Sin(b) * w * Mathf.Cos(a), Mathf.Sin(a) * h,
                            -Mathf.Cos(b) * d * Mathf.Cos(a)), Shade(c, 0.94f + 0.07f * Mathf.Sin(a)));
                    }
                    if (i > 0) Join(ring - n, ring, n);
                }
                Ends(first, _points.Count - n, n);
            }

            private static Vector3 Ray(float angle) => P(Mathf.Sin(angle), Mathf.Cos(angle));

            private void Ring(Vector3 p, float radius, float width, float depth, Color c, int count)
            {
                int first = _points.Count;
                for (int k = 0; k < count; k++)
                {
                    int ring = _points.Count;
                    var direction = Ray(k * Tau / count);
                    for (int j = 0; j < 8; j++)
                    {
                        float a = j * Tau / 8;
                        Add(p + direction * (radius - width * Mathf.Sin(a)) + Front * (depth * Mathf.Cos(a)), c);
                    }
                    if (k > 0) Join(ring - 8, ring, 8);
                }
                Join(_points.Count - 8, first, 8);
            }

            private void Petal(Vector3 foot, Vector3 end, float width, float thickness, Color c, Vector3 normal)
            {
                var middle = Vector3.Lerp(foot, end, 0.48f) + normal * thickness;
                Sweep(c, 6, normal, (foot, 0.25f * width, 0.3f * thickness),
                    (middle, width, thickness), (end, 0.12f, 0.1f));
            }

            private void Dais()
            {
                void Step(Color c, float bottom, float top, float width, float bevel)
                {
                    float lip = width - bevel;
                    Lathe(12, c, 0, (bottom, lip, lip, 0), (bottom + bevel, width, width, 0),
                        (top - bevel, width, width, 0), (top, lip, lip, 0));
                }

                Step(Rock, -13, 10, 61, 3);
                Step(Joint, 9, 37, 53, 1.8f);
                Step(Ash, 9, 16, 56, 1.7f);
                Step(Gold, 16, 17.5f, 53.5f, 0.55f);
                Step(Blue, 18, 33, 53.4f, 1.3f);
                Step(Bronze, 33, 36, 54, 1);
                Step(Chalk, 35, 44, 57, 2.3f);
                Step(Rock, 43, 47, 41, 1);
                Step(Gold, 46, 48, 39, 0.6f);
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Tau / 12;
                    var n = P(Mathf.Sin(a), 0, -Mathf.Cos(a));
                    var across = Vector3.Cross(n, Vector3.up);
                    var p = n * 51.5f + Vector3.up * 25.5f;
                    // A seed and two curling shoots on each facet of the drum.
                    Petal(p - Vector3.up * 6, p + Vector3.up * 6, 4, 1, Gold, n);
                    Petal(p + n * 1.7f - Vector3.up * 3, p + n * 1.7f + Vector3.up * 3, 1.8f, 0.55f, Jade, n);
                    for (int s = -1; s <= 1; s += 2)
                        Petal(p + across * (3 * s) - Vector3.up * 4, p + across * (12 * s) + Vector3.up * 3,
                            1.9f, 1.15f, Ash, n);
                }
            }

            private void Robe()
            {
                Lathe(60, Chalk, 12, (47, 34, 31, 1), (50, 34, 30, 1), (56, 30, 27, 2),
                    (73, 26, 24, 3), (89, 24, 21, 4), (108, 23, 18, 4), (120, 19, 15, 3));
                Lathe(32, Veil, 0, (107, 22, 16, 3), (116, 19, 15, 2), (134, 24, 16, 1),
                    (144, 28, 16, 1), (151, 26, 14, 1), (158, 12, 10, 0));
                Lathe(20, Ivory, 0, (150, 13, 10, 0), (163, 9, 10, -1), (173, 11, 10, -2));

                // The mantle runs from shoulder to floor with a heavy train behind.
                Lathe(48, Blue, 8, (47, 33, 22, 13), (56, 31, 21, 13), (101, 25, 17, 13),
                    (130, 30, 19, 10), (146, 31, 19, 8), (156, 23, 15, 5));
                Sweep(Deep, 12, Front, (P(0, 59, -25), 0.5f, 1), (P(0, 71, -22), 11, 3),
                    (P(0, 94, -18), 10, 4), (P(0, 119, -14), 8, 4), (P(0, 148, -14), 10, 4));
                for (int s = -1; s <= 1; s += 2)
                {
                    Sweep(Veil, 12, Front, (P(s * 28, 49, -13), 7, 7), (P(s * 26, 58, -12), 9, 10),
                        (P(s * 19, 83, -10), 7, 9), (P(s * 13, 106, -10), 7, 8),
                        (P(s * 10, 116, -9), 7, 7));
                    Line(Gold, 1.1f, P(0, 59, -26), P(s * 10.5f, 71, -22.5f), P(s * 9.2f, 95, -18.5f),
                        P(s * 7, 117, -16), P(s * 9, 141, -15));
                    Line(Chalk, 1.6f, P(s * 21, 50, -17), P(s * 18, 64, -19), P(s * 12, 86, -15.7f),
                        P(s * 7, 108, -14));
                    Line(Gold, 1.3f, P(s * 22, 150, -7), P(s * 12, 144, -15), P(0, 133, -18));
                }
                Petal(P(0, 68, -24), P(0, 98, -20), 6, 1.1f, Gold, Front);
                Petal(P(0, 74, -25.1f), P(0, 92, -23), 3.6f, 1, Jade, Front);
                Oval(P(0, 102, -21), 2.1f, 2.1f, 1.5f, Edge, 8);
            }

            private void Face()
            {
                // The mantle rolls over the back of the head. Give the face its
                // own chin, cheek, brow and crown sections under that overhang.
                Lathe(32, Blue, 0, (139, 25, 15, 6), (154, 26, 20, 6), (173, 22, 21, 4),
                    (187, 21, 21, 1), (196, 18, 18, 1), (202, 12, 12, 0), (205, 3, 4, 0));
                Lathe(32, Ivory, 0, (161, 2, 3, -12), (163, 6, 6, -12), (168, 11, 10, -10),
                    (175, 14.5f, 13.4f, -9), (180, 14.5f, 13.4f, -9), (187, 14, 13, -9),
                    (194, 10, 11, -7), (197, 4, 5, -7));

                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 V(float x, float y, float z) => P(x * s, y, z);
                    // Closely fitted curved lids under low relief brows.
                    Line(Paint(0x594f48), 0.54f, V(2.5f, 177.6f, -22.12f), V(4.3f, 176.8f, -21.79f),
                        V(6.6f, 176.5f, -20.95f), V(8.5f, 177.1f, -19.86f), V(10.4f, 178.4f, -18.31f));
                    Sweep(Paint(0xaf9274), 6, Front, (V(2.4f, 181.5f, -21.97f), 0.15f, 0.2f),
                        (V(5, 182.5f, -21.33f), 0.79f, 0.7f), (V(7.7f, 182.8f, -20.1f), 0.65f, 0.58f),
                        (V(10.8f, 181.5f, -17.64f), 0.1f, 0.2f));
                    // Unequal swept locks inside the scalloped hood opening.
                    Sweep(Ash, 12, Front, (P(3, 194, -15), 4, 4), (V(7, 191, -17.5f), 5, 5),
                        (V(13, 184, -14), 3.9f, 4), (V(15, 175, -11), 3, 4),
                        (V(13, 166, -13), 2.8f, 3), (V(18, 155, -13), 0.4f, 1));
                    Sweep(Veil, 12, Front, (V(0, 202, -7), 4, 5), (V(10, 198, -9), 6, 7),
                        (V(17, 190, -10), 5, 7), (V(20, 177, -7), 3.5f, 6),
                        (V(22, 160, -5), 6, 10), (V(27, 148, -3), 6, 11),
                        (V(25, 140, 0), 4, 6));
                    Line(Chalk, 1.8f, V(0, 201, -12), V(9, 198, -16), V(17.4f, 190, -16.5f),
                        V(20, 177, -13), V(21, 160, -14.5f), V(26, 148, -13));
                    Oval(V(16, 166, -15), 2.35f, 2.4f, 2.1f, Gold, 8);
                    Petal(V(16, 165, -15), V(17.7f, 155, -17), 2.65f, 1.3f, Jade, Front);
                }
                Lathe(10, Ivory, 0, (171, 1, 1.5f, -21.2f), (172.4f, 2.0f, 2.7f, -22.2f),
                    (174, 1.6f, 2.2f, -22), (181, 1.1f, 0.7f, -21.7f));
                Line(Paint(0x966954), 0.42f, P(-3.2f, 169.1f, -20.1f), P(-1, 168.6f, -20.27f),
                    P(1, 168.6f, -20.27f), P(3.2f, 169.1f, -20.1f));
                // Diadem fastened over the parting.
                Petal(P(0, 183, -22), P(0, 204, -12), 6.3f, 3.3f, Gold, Front);
                Petal(P(0, 187, -21.7f), P(0, 199, -19), 3.7f, 2.3f, Jade, Front);
                Oval(P(0, 192.5f, -24), 1.6f, 2.6f, 0.9f, Opal, 8);
            }

            private void Sleeve(int s)
            {
                Vector3 V(float x, float y, float z) => P(x * s, y, z);
                // Long, fluted sleeves hang below the elbows. The forearms turn
                // inward beneath the disk, leaving the negative space at the waist.
                Sweep(Veil, 14, Front, (V(24, 85, -2), 2, 2), (V(28, 100, -6), 8, 12),
                    (V(29, 117, -8), 11, 14), (V(28, 136, -4), 9, 11),
                    (V(25, 146, -1), 10, 12), (V(22, 151, 1), 6, 9));
                Sweep(Chalk, 12, Front, (V(26, 86, -3), 0.4f, 1), (V(30, 101, -12), 3.4f, 6),
                    (V(31, 113, -18), 5.5f, 5), (V(26, 121, -18), 7, 5),
                    (V(22, 125, -16), 4, 4));
                Line(Gold, 1.1f, V(25, 87, -4), V(25, 102, -16), V(25, 115, -21), V(21, 119, -21));
                Sweep(Chalk, 12, Vector3.up, (V(31, 118, -9), 6, 8), (V(26, 118, -18), 10, 9),
                    (V(21, 122, -23), 8, 8), (V(16, 127, -29), 6.5f, 6.2f));
                Sweep(Gold, 12, Vector3.up, (V(20, 123, -24), 8.7f, 8.5f), (V(18, 125, -27), 8, 7.5f),
                    (V(16.5f, 126.5f, -28.5f), 7.6f, 7.4f));
                Sweep(Ivory, 10, Front, (V(18, 126, -27), 5, 5), (V(12, 128, -32), 5.5f, 6),
                    (V(6, 128, -34), 3.8f, 4.6f), (V(1.2f, 129, -34), 1.4f, 2.8f));

                // Carved side folds turn over the sleeve and meet at the cuff.
                Sweep(Blue, 8, P(s, 0, 0), (V(25, 92, -4), 1, 1), (V(36, 106, -5), 6, 2.5f),
                    (V(39, 117, -4), 8, 2), (V(37, 132, 0), 4, 2), (V(30, 143, 0), 1, 1));
                Line(Chalk, 1.42f, V(29, 103, -10), V(35, 108, -12), V(39, 117, -12),
                    V(37, 128, -11), V(34, 138, -10), V(29, 144, -10));
                Petal(V(39, 109, -5), V(38, 129, -4), 4, 1.6f, Gold, P(s, 0, 0));
                // A raised thumb and three incised knuckle lines.
                Sweep(Ivory, 8, Front, (V(13, 127, -32), 3, 3), (V(12, 132, -35), 2.7f, 2.9f),
                    (V(10, 136, -35), 1.6f, 1.8f), (V(9.4f, 137, -35), 0.6f, 1));
                for (int i = 0; i < 3; i++)
                {
                    float y = 126.3f + i * 2.15f;
                    Sweep(Ivory, 7, Front, (V(12, y, -35), 1.4f, 1.8f),
                        (V(7, y + 0.25f, -38), 1.32f, 1.8f),
                        (V(2 + i, y + 1.2f, -38), 1f, 1.2f));
                }
            }

            private void Mantle()
            {
                // Draped collar and two brooches over the shoulders. The folds
                // continue over the back and frame the carved sprout on the train.
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 V(float x, float y, float z) => P(x * s, y, z);
                    Sweep(Deep, 10, Front, (V(28, 150, -3), 3, 3), (V(21, 152, -10), 5, 6),
                        (V(11, 150, -14), 5, 5), (V(0, 146, -15), 4, 5));
                    Line(Edge, 1.11f, V(0, 149, -19), V(11, 153, -18), V(20, 155, -14), V(24, 152, -12));
                    Oval(V(24, 147, -14), 4.8f, 5.4f, 2.7f, Gold);
                    Oval(V(24, 147, -16), 3.1f, 3.9f, 1.8f, Jade, 8);
                    Line(Chalk, 1.28f, V(19, 147, -4), V(16, 138, -13), V(15, 134, -15), V(7, 126, -14));

                    Sweep(Veil, 8, Vector3.forward, (V(0, 122, 29), 1, 1), (V(13, 132, 27), 5, 4),
                        (V(22, 147, 16), 6, 5), (V(25, 150, 5), 6, 6));
                    Line(Gold, 1.1f, V(0, 121, 31), V(13, 131, 30), V(19, 141, 23), V(24, 150, 14));
                    Petal(V(0, 86, 31), V(14, 103, 29), 4, 2, Ash, Vector3.forward);
                }
                Petal(P(0, 77, 34), P(0, 116, 31), 7, 2.1f, Gold, Vector3.forward);
                Petal(P(0, 84, 36), P(0, 110, 34), 4, 1.7f, Jade, Vector3.forward);
            }

            private void Halo()
            {
                var center = P(0, 181, 10);
                Ring(center, 33, 4.5f, 3.9f, Deep, 48);
                Ring(center + Front * 3, 30, 1.15f, 1.25f, Gold, 48);
                Ring(center + Front * 2.1f, 36, 1.6f, 1.4f, Edge, 48);
                Ring(center - Front * 3.5f, 33, 1.6f, 1.1f, Gold, 48);
                for (int i = -6; i <= 6; i++)
                {
                    var dir = Ray(i * Tau / 16f);
                    bool major = i % 2 == 0;
                    float reach = i == 0 ? 52 : major ? 47 : 42;
                    Petal(center + dir * 34, center + dir * reach, major ? 4.9f : 3.2f, 2.5f, Gold, Front);
                    Petal(center + dir * 34, center + dir * reach, major ? 4.9f : 3.2f, 2.5f, Bronze, -Front);
                    if (major)
                        Petal(center + dir * 37 + Front * 3.9f, center + dir * (reach - 2) + Front * 2.4f,
                            2.1f, 0.8f, Edge, Front);
                    var jewel = center + dir * 33 + Front * 4;
                    Oval(jewel, 2, 2, 1.4f, major ? Opal : Gold, 8);
                }
            }

            private void Sun()
            {
                var center = P(0, 140, -33);
                Oval(center, 10.6f, 10.6f, 9.4f, Light, 20);
                Ring(center + Front * 5.8f, 8.8f, 1.3f, 1.7f, Bronze, 32);
                Ring(center + Front * 7.6f, 7.4f, 0.8f, 1, Edge, 24);
                for (int i = 0; i < 8; i++)
                {
                    var dir = Ray(i * Tau / 8);
                    float reach = i == 0 ? 18 : i == 4 ? 11 : 14;
                    Petal(center + Front * 5 + dir * 7, center + dir * reach,
                        2.5f, 1.4f, Gold, Front);
                }
                Oval(center + Front * 8, 5.9f, 5.9f, 2.6f, Dawn, 12);
                // A four-point glint in relief, visible even with bloom disabled.
                var heart = center + Front * 10.55f;
                for (int i = 0; i < 4; i++)
                {
                    var dir = Ray(i * Tau / 4);
                    Petal(heart - dir, heart + dir * (i % 2 == 0 ? 6 : 4.6f) - Front, 1.86f, 0.53f, Gold, Front);
                }
                Oval(heart + Front * 0.75f, 1.65f, 1.65f, 0.92f, Dawn, 8);
            }

            private void Garland(int s)
            {
                var leaf = Paint(0x307865, 0.7f);
                var tip = Paint(0x85ae51, 0.7f);
                var stem = Paint(0x395e43, 0.7f);
                // Stems run along the ledge and spill over the rim.
                Vector3 V(float x, float y, float z) => P(x * s, y, z);
                Line(stem, 0.9f, V(42, 43, -10), V(38, 47, -25), V(25, 45, -38),
                    V(22, 45, -50), V(19, 39, -54), V(18, 27 + s * 4, -50));
                for (int i = 0; i < 10; i++)
                {
                    float t = i / 9f;
                    var a = V(40 - 19 * t, 44, -16 - 29 * t);
                    var b = a + V(5 * Mathf.Cos(i * 2.3f), 7 + 9 * Mathf.Sin(i * 2f + s) + 6, -7 * Mathf.Sin(i * 1.73f));
                    Petal(a, b, 3.7f, 1.3f, i % 3 == 0 ? tip : leaf, Front);
                }
                for (int i = 0; i < 4; i++)
                {
                    var a = V(20, 42 - i * 3, -53);
                    Petal(a, a + V(i % 2 == 0 ? 8 : -6, -7, -1), 3.1f, 1.2f, leaf, Front);
                }
                for (int i = 0; i < 4; i++)
                {
                    var basePoint = V(42 - i * 7, 44, -16 - i * 9);
                    var bloom = basePoint + V(0, i == 1 ? 17 + 3 * s : 7 + i, -4);
                    Line(stem, 0.58f, basePoint, bloom);
                    var normal = V(0.28f + i * 0.05f, i == 1 ? 0.36f : 0.8f, -1f).normalized;
                    var across = Vector3.Cross(normal, Vector3.up).normalized;
                    var up = Vector3.Cross(across, normal);
                    var color = Paint(i % 2 == 0 ? 0xff8262 : 0xfff0c6, 0.7f);
                    float length = i == 1 ? 7 : 5;
                    for (int petal = 0; petal < 6; petal++)
                    {
                        float turn = i + petal * Tau / 6;
                        var dir = across * Mathf.Cos(turn) + up * Mathf.Sin(turn);
                        Petal(bloom, bloom + dir * length + normal * 2.2f, length * 0.39f, 1.15f, color, normal);
                    }
                    Oval(bloom + normal * 1.6f, 1.9f, 1.8f, 1.65f, Light, 7);
                }
            }
        }
    }
}
