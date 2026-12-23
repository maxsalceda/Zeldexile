using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.World
{
    /// <summary>Loose materials on the island and spoils of battle. Each definition owns one
    /// shared, opaque mesh. Placement and interaction stay on the pickup.</summary>
    internal static class GatheredGoods
    {
        private static readonly Dictionary<string, Mesh> Meshes = new();
        private static Material _surface;

        internal static Transform Build(Transform parent, MaterialDefinition material)
        {
            if (!Meshes.TryGetValue(material.Id, out var mesh) || mesh == null)
            {
                mesh = OfTheValley(material.Id, out var pear) ? Region.StylizedTree.LooseFruit(pear) : new Carver().Make(material);
                Meshes[material.Id] = mesh;
            }
            if (_surface == null)
            {
                var shader = Shader.Find("Zeldexile/GatheredGoods");
                _surface = shader != null ? new Material(shader) { name = "Colheita" } : Palette.Solid(Color.white);
            }

            var look = new GameObject(material.Name);
            look.transform.SetParent(parent, false);
            var picked = OfTheValley(material.Id, out _) ? Region.InstancedNature.Fruit : null;
            if (picked == null) look.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.78f, Mathf.InverseLerp(0.18f, 0.29f, mesh.bounds.size.y));
            look.AddComponent<MeshFilter>().sharedMesh = mesh;
            look.AddComponent<MeshRenderer>().sharedMaterial = picked != null ? picked : _surface;
            return look.transform;
        }

        /// <summary>The fruit of the orchards is the same thing on the branch, on the grass and in the crates.</summary>
        private static bool OfTheValley(string id, out bool pear)
        {
            pear = id == "pera_dourada";
            return pear || id == "laranja_vale";
        }

        private static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        private const float Tau = Mathf.PI * 2f;
        private static Vector3 P(float x, float y, float z = 0f) => new Vector3(x, y, z);
        private static Vector3 Radial(float t) => P(Mathf.Cos(t), 0, Mathf.Sin(t));
        private static Color C(int rgb, float polish = 0.16f) =>
            new Color((rgb >> 16) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, polish);
        private static Color Shade(Color tint, float k) => new Color(tint.r * k, tint.g * k, tint.b * k, tint.a);
        private static readonly Color Ink = C(0x291f33), Bark = C(0x713d2a), OldGold = C(0xe6a13c, 0.68f);
        private static readonly Color Green = C(0x599e32), Lime = C(0xa7d749), Pine = C(0x146047);
        private static readonly Color Bone = C(0xffe3a9, 0.31f), Pearl = C(0xfff3d8, 0.38f);
        private static readonly Color Bronze = C(0xa3582e, 0.75f), Steel = C(0x414058, 0.69f), Sky = C(0x39d7d1, 0.65f);

        // Stations of a sweep in centimetres. A zero radius closes the end at a single pole.
        private readonly struct Section
        {
            public readonly Vector3 Center;
            public readonly float Width, Depth;
            public readonly Color Tint;
            public Section(Vector3 center, float width, float depth, Color tint)
            {
                Center = center;
                Width = width;
                Depth = depth;
                Tint = tint;
            }
        }

        private static Section R(Vector3 p, float radius, Color c) => new Section(p, radius, radius, c);
        private static Section R(Vector3 p, float width, float depth, Color c) => new Section(p, width, depth, c);
        private static Section H(float y, float radius, Color c) => R(Y * y, radius, c);

        private sealed class Carver
        {
            private readonly List<Vector3> _points = new();
            private readonly List<Color32> _pigment = new();
            private readonly List<int> _faces = new();

            public Mesh Make(MaterialDefinition item)
            {
                switch (item.Category)
                {
                    case MaterialCategory.Fruit: Orchard(item.Id); break;
                    case MaterialCategory.Mushroom: Mushroom(item); break;
                    case MaterialCategory.Herb: Herbs(item); break;
                    case MaterialCategory.Meat: Food(item.Id); break;
                    case MaterialCategory.Critter: Critter(item.Id); break;
                    case MaterialCategory.MonsterPart: Trophy(item.Id); break;
                    case MaterialCategory.Ore: Mineral(item.Id); break;
                    case MaterialCategory.Wood: Firewood(); break;
                    default: DragonScale(); break;
                }

                var min = _points[0];
                var max = min;
                foreach (var p in _points)
                {
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                var foot = P((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                for (int i = 0; i < _points.Count; i++) _points[i] = (_points[i] - foot) * 0.01f;
                var mesh = new Mesh { name = "Colheita " + item.Id };
                mesh.SetVertices(_points);
                mesh.SetColors(_pigment);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            private int Point(Vector3 p, Color c)
            {
                _points.Add(p);
                _pigment.Add(c);
                return _points.Count - 1;
            }

            private void Face(int a, int b, int c)
            {
                if (a == b || b == c || a == c) return;
                _faces.Add(a);
                _faces.Add(b);
                _faces.Add(c);
            }

            private void Sweep(int sides, Vector3 across, params Section[] stations) =>
                Sweep(sides, across, 0f, 1f, stations);

            // Transport a frame along the centreline so small tubes, curling horns and
            // multi-lobed fruit can all share rings without seams or flipped ends.
            private void Sweep(int sides, Vector3 across, float fluting, float stripe, params Section[] stations)
            {
                int previous = 0;
                bool wasPole = false;
                var axis = Y;
                for (int i = 0; i < stations.Length; i++)
                {
                    var s = stations[i];
                    var before = i == 0 ? s.Center : stations[i - 1].Center;
                    var after = i == stations.Length - 1 ? s.Center : stations[i + 1].Center;
                    var tangent = after - before;
                    if (tangent.sqrMagnitude > 0.0001f) axis = tangent.normalized;
                    var other = Vector3.Cross(axis, across);
                    if (other.sqrMagnitude < 0.0001f)
                        other = Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.85f ? X : Z);
                    other.Normalize();
                    across = Vector3.Cross(other, axis);
                    bool pole = s.Width == 0f;
                    int start = _points.Count;
                    if (pole) Point(s.Center, s.Tint);
                    else
                    {
                        for (var k = 0; k < sides; k++)
                        {
                            var angle = Tau * k / sides;
                            var ray = across * (Mathf.Cos(angle) * s.Width) + other * (Mathf.Sin(angle) * s.Depth);
                            var odd = (k & 1) != 0;
                            Point(s.Center + ray * (odd ? 1f - fluting : 1f), odd ? Shade(s.Tint, stripe) : s.Tint);
                        }
                    }

                    if (i > 0)
                    {
                        for (int k = 0; k < sides; k++)
                        {
                            int next = (k + 1) % sides;
                            int a = previous + (wasPole ? 0 : k), b = previous + (wasPole ? 0 : next);
                            int c = start + (pole ? 0 : next), d = start + (pole ? 0 : k);
                            Face(a, b, d);
                            Face(b, c, d);
                        }
                    }
                    if (!pole && (i == 0 || i == stations.Length - 1))
                    {
                        // Independent cap vertices give cut ends a crisp rim.
                        int center = Point(s.Center, s.Tint);
                        for (int j = 0; j < sides; j++) Point(_points[start + j], s.Tint);
                        for (int j = 0; j < sides; j++)
                        {
                            var a = center + 1 + j;
                            var b = center + 1 + (j + 1) % sides;
                            if (i == 0) Face(center, b, a);
                            else Face(center, a, b);
                        }
                    }
                    previous = start;
                    wasPole = pole;
                }
            }

            private void Stem(Vector3 from, Vector3 to, float wide, float narrow, Color tint, int sides = 6) =>
                Sweep(sides, X, R(from, wide, Shade(tint, 0.74f)), R(to, narrow, tint));

            private void Oval(Vector3 center, Vector3 size, Color c, int n = 8)
            {
                var height = Y * size.y;
                Sweep(n, X, R(center - height, 0, Shade(c, 0.53f)),
                    R(center - height * 0.61f, size.x * 0.79f, size.z * 0.79f, Shade(c, 0.76f)),
                    R(center, size.x, size.z, c),
                    R(center + height * 0.67f, size.x * 0.74f, size.z * 0.74f, Shade(c, 1.08f)),
                    R(center + height, 0, c));
            }

            private void Leaf(Vector3 basePoint, Vector3 tip, Vector3 side, float width, Color tint)
            {
                var mid = Vector3.Lerp(basePoint, tip, 0.52f) + Y * width * 0.45f;
                Sweep(4, side, R(basePoint, 0f, Shade(tint, 0.47f)),
                    R(mid, width, width * 0.23f, tint), R(tip, 0f, Shade(tint, 1.26f)));
            }


            private void Orchard(string id)
            {
                switch (id)
                {
                    case "banana":
                        // Three fingers share a dark cut stalk, but diverge at the blossom end.
                        for (int j = -1; j <= 1; j++)
                        {
                            var z = j * 6.6f;
                            var h = j == 0 ? 5f : 0f;
                            var yellow = j == 1 ? C(0xffb714) : C(0xffda30);
                            Sweep(7, Z,
                                R(P(-16, 21, z * 0.22f), 1.65f, Green),
                                R(P(-14, 15, z * 0.57f), 2.8f, C(0xcfb31c)),
                                R(P(-9, 8 + h * 0.45f, z), 3.9f, yellow),
                                R(P(1, 4 + h, z * 1.22f), 4.2f, yellow),
                                R(P(11, 5 + h, z * 1.18f), 3.7f, C(0xffcf18)),
                                R(P(18, 10 + h, z), 2.4f, yellow),
                                R(P(20, 13 + h, z), 1.1f, C(0xbb7320)),
                                R(P(21, 14 + h, z), 1.1f, Bark));
                        }
                        Stem(P(-15, 19), P(-18, 26), 3.8f, 3.2f, Green);
                        Stem(P(-18, 25), P(-18.4f, 26.8f), 3.3f, 3.1f, Bark);
                        break;

                    case "pimenta":
                        Sweep(10, Z, R(P(-19, 8), 0f, C(0xb02518)), R(P(-13, 5), 2.1f, C(0xde221e, 0.42f)),
                            R(P(-5, 5), 4.3f, C(0xff3313, 0.43f)), R(P(4, 9), 6.5f, C(0xe70e20, 0.53f)),
                            R(P(10, 17), 7.4f, C(0xf52b18, 0.57f)), R(P(11, 22), 5.3f, C(0xf85222, 0.38f)),
                            R(P(10, 24), 0f, C(0xff7e23)));
                        Calyx(P(10, 23), 7f, Green);
                        Sweep(6, Z, R(P(10, 22), 2.8f, Pine), R(P(10, 28), 1.6f, Green),
                            R(P(7, 32), 1f, Lime), R(P(3, 33), 0.8f, Green));
                        break;

                    case "cenoura":
                        var carrot = C(0xff751f);
                        Sweep(10, Z, R(P(-23, 1), 0f, C(0xffc256)), R(P(-16, 2), 2.2f, C(0xf39625)),
                            R(P(-6, 4), 4.5f, carrot), R(P(-4, 4.4f), 4.65f, C(0xc34a14)),
                            R(P(-3.6f, 4.52f), 4.85f, carrot), R(P(6, 6), 7f, C(0xff8f20)),
                            R(P(11, 7.2f), 7.35f, carrot), R(P(14, 8), 5.2f, C(0xe8af2e)),
                            R(P(15, 8), 0f, C(0x909422)));
                        for (int j = -2; j <= 2; j++)
                        {
                            var shoot = P(27 - j * j, 24 - j * j * 3, j * 4.8f);
                            var start = P(14, 8);
                            Leaf(start, shoot, Z, 3.3f, j % 2 == 0 ? Green : Lime);
                            Leaf(Vector3.Lerp(start, shoot, 0.48f), shoot + P(-4, 1, 2.3f), Z, 1.9f, Green);
                        }
                        break;

                    case "melancia":
                        var rind = C(0x8dcf46, 0.32f);
                        Sweep(24, X, 0.025f, 0.42f,
                            H(0, 0, Pine), H(1, 10, C(0xd2de67)), H(6, 17, rind), H(13, 20, rind),
                            H(23, 19, rind), H(29, 14, rind), H(32, 7, C(0xa3d948)), H(33, 0, Green));
                        Sweep(5, Z, R(P(0, 32), 1.5f, Pine), R(P(1, 36), 1.3f, Green),
                            R(P(5, 37), 0.9f, Lime), R(P(7, 35), 0.4f, Green));
                        Leaf(P(1, 35), P(-12, 36, -4), Z, 5.5f, Pine);
                        break;

                    case "abobora":
                        var gourd = C(0xff941c, 0.24f);
                        Sweep(24, X, 0.16f, 0.63f, H(0, 0, Bark), H(1, 12, C(0xcd5119)),
                            H(7, 19, gourd), H(16, 21, gourd), H(25, 17, gourd),
                            H(28, 9, C(0xffb431)), H(26, 0, Bark));
                        Stalk(P(0, 26), 3.5f);
                        break;

                    case "duriao":
                        Oval(P(0, 16), P(15, 16, 15), C(0xb4b22c), 12);
                        for (int band = -1; band <= 2; band++)
                        for (int i = 0; i < 9; i++)
                        {
                            var spine = (Radial(Tau * (i + band * 0.5f) / 9f) + Y * (band * 0.51f)).normalized;
                            var basePoint = P(0, 16) + spine * 13.3f;
                            Stem(basePoint, basePoint + spine * (5.5f + (i % 3)), 4.5f, 0f,
                                band == 2 ? C(0xddd650) : C(0xbac52f), 4);
                        }
                        Stalk(P(0, 31), 2.1f);
                        break;

                    case "fruta_raio":
                        Sweep(14, X, 0.45f, 0.63f, H(0, 0, Bronze), H(6, 14, OldGold),
                            H(17, 19, C(0xffda36, 0.48f)), H(27, 14, C(0xffef53)), H(31, 0, Lime));
                        for (int i = 0; i < 5; i++)
                        {
                            var d = Radial(Tau * i / 5);
                            Leaf(P(0, 28), P(0, 37) + d * 9, Vector3.Cross(d, Y), 3.8f, C(0x29b6ac));
                        }
                        break;

                    case "pera_dourada":
                        var gold = C(0xfcd339, 0.39f);
                        Sweep(11, X, H(0, 0, Bark), H(1, 7, C(0xe7901c)), H(7, 13.8f, gold),
                            H(15, 14.2f, gold), H(23, 9.4f, gold), H(31, 6.3f, C(0xffeb68)), H(34, 0, Lime));
                        Stalk(P(0, 32), 1.35f);
                        break;

                    case "laranja_vale":
                        Oval(P(0, 14), P(15, 14, 15), C(0xff8b16, 0.31f), 12);
                        Calyx(P(0, 28), 4, Pine);
                        Stalk(P(0, 27), 1.25f);
                        break;

                    default:
                        Sweep(14, X, 0.051f, 0.935f, H(0, 0, Bark), H(1, 8.3f, C(0xad1528)),
                            H(8, 13.4f, C(0xcb1227, 0.45f)), H(17, 15.5f, C(0xf22c25, 0.53f)),
                            H(24, 13, C(0xff4d32, 0.53f)), H(27.5f, 7, C(0xfa4326, 0.43f)),
                            H(25.3f, 0f, C(0x901b28)));
                        Stalk(P(0, 25), 1.4f);
                        break;
                }
            }

            private void Stalk(Vector3 at, float width)
            {
                Sweep(6, Z, R(at, width, Bark), R(at + P(1, 5), width * 0.84f, C(0x864520)),
                    R(at + P(4, 9), width * 0.76f, C(0xc17a36)));
                Leaf(at + P(1, 5), at + P(-14, 9, -6), Z, 5.7f, Green);
                Stem(at + P(1, 5.4f), at + P(-9, 9.3f, -4), 0.47f, 0.16f, Lime, 4);
            }

            private void Calyx(Vector3 center, float radius, Color color)
            {
                for (int j = 0; j < 5; j++)
                {
                    var d = Radial(j * Tau / 5);
                    Leaf(center, center + d * radius - Y * 2.3f, Vector3.Cross(Y, d), radius * 0.31f, color);
                }
            }

            private void Mushroom(MaterialDefinition item)
            {
                var cap = item.Effect switch
                {
                    FoodEffect.Energizing => C(0x28cba4, 0.32f),
                    FoodEffect.Hasty => C(0x6061d8, 0.40f),
                    FoodEffect.Sneaky => C(0xa453ce, 0.39f),
                    FoodEffect.Spicy => C(0xff5e21),
                    FoodEffect.Tough => C(0x667188, 0.61f),
                    _ => C(0xc74924, 0.22f)
                };
                // Distinct cap profiles help identify the effect even in moonlight.
                var (r, h, peak, flecks) = item.Effect switch
                {
                    FoodEffect.Hasty => (10f, 23f, 19f, 4),
                    FoodEffect.Sneaky => (13f, 21f, 16f, 5),
                    FoodEffect.Energizing => (16f, 21f, 9f, 4),
                    FoodEffect.Spicy => (14f, 17f, 15f, 7),
                    FoodEffect.Tough => (17f, 14f, 13f, 3),
                    _ => (15.4f, 18f, 10f, 6)
                };
                Sweep(10, X, H(0, 6.8f, C(0xcda46c)), H(6, 6.1f, Pearl),
                    R(P(2, h - 4), 3.6f, Bone), R(P(2, h + 1), 5.8f, C(0xbd844b)));
                Sweep(16, X, 0.048f, 0.91f,
                    R(P(2, h - 1), 3, Bone), R(P(2, h), r * 0.76f, C(0xffca79)),
                    R(P(2, h + 2), r, Pearl), R(P(2, h + 3), r, Shade(cap, 0.74f)),
                    R(P(2, h + peak * 0.79f), r * 0.68f, cap), R(P(2, h + peak), 0, Shade(cap, 1.21f)));
                for (int j = 0; j < flecks; j++)
                {
                    var d = Radial(Tau * j / flecks + 0.17f);
                    var reach = 0.39f + 0.09f * Mathf.Sin(j * 2.2f);
                    var dot = P(2, h + peak * (1f - 0.31f * reach)) + d * r * reach;
                    float radius = r * (j % 2 == 0 ? 0.17f : 0.12f);
                    Oval(dot, P(radius, 1.25f, radius), j % 2 == 0 ? Pearl : Bone, 5);
                }
                // A squat button in the lee of the taller mushroom.
                Stem(P(-10, 0, -4), P(-12, 9, -5), 3.3f, 2.1f, Bone);
                Oval(P(-12, 10, -5), P(6.8f, 4.8f, 6.5f), cap, 8);
            }

            private void Herbs(MaterialDefinition item)
            {
                for (int j = 0; j < 9; j++)
                {
                    var d = Radial(Tau * j / 9f);
                    var height = 10f + (j * 7 % 10);
                    Leaf(P(0, 0), d * (18f - (j % 3) * 2f) + Y * height,
                        Vector3.Cross(d, Y), 4.5f, (j & 1) == 0 ? Green : C(0x329551));
                }
                var petal = item.Effect switch
                {
                    FoodEffect.Chilly => C(0x65d9ff, 0.44f),
                    FoodEffect.Spicy => C(0xff411d),
                    FoodEffect.Sneaky => C(0xba81ff, 0.36f),
                    _ => Pearl
                };
                for (int j = 0; j < 3; j++)
                {
                    var center = P((1 - j) * 10, j == 1 ? 31 : 21, j == 1 ? 2 : -4);
                    Stem(P(0, 0), center, 1.12f, 0.67f, Green, 5);
                    var size = (j == 1 ? 11f : 6f) * (item.Id == "erva" ? 0.53f : 1f);
                    for (int i = 0; i < 6; i++)
                    {
                        var ray = Radial(Tau * i / 6);
                        ray.y = 0.42f + 0.44f * ray.z;
                        Leaf(center, center + ray * size, Vector3.Cross(ray, Y), size * 0.39f, petal);
                    }
                    Oval(center + P(0, 2, -0.7f), P(2.6f, 2.5f, 2.6f), OldGold, 6);
                }
            }


            private void Food(string id)
            {
                if (id == "peixe" || id == "peixe_robusto")
                {
                    bool salmon = id == "peixe_robusto";
                    var skin = salmon ? C(0xd75157, 0.52f) : C(0x329cbb, 0.58f);
                    var fin = salmon ? C(0x762b45) : C(0x205479);
                    Sweep(10, Y, R(P(-17, 10), 0f, Bone), R(P(-11, 10), 6f, 4.7f, skin),
                        R(P(-6, 11), 8f, 5.8f, skin), R(P(3, 11), 8.4f, 5.7f, skin),
                        R(P(11, 10), 5f, 3.8f, skin), R(P(16, 11), 2.4f, 2, fin));
                    Oval(P(-1, 6), P(12, 4.2f, 4.9f), Pearl);
                    Leaf(P(-6, 17), P(7, 22), Y, 4.2f, fin);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Leaf(P(13, 11), P(25, 11 + side * 9), Y, 4.6f, skin);
                        Leaf(P(-4, 10, side * 5), P(5, 5, side * 8), Y, 2.6f, fin);
                        Oval(P(-10, 12, side * 4.9f), P(1.92f, 1.9f, 0.79f), Bone, 6);
                        Oval(P(-10.5f, 12, side * 5.54f), P(1.12f, 1.10f, 0.44f), Ink, 6);
                    }
                    return;
                }

                if (id == "carne")
                {
                    var cut = C(0xe35559, 0.35f);
                    // A bone-in cut with two ends of the knuckle and a narrow fat collar.
                    Sweep(10, Y, R(P(-18, 11), 0, C(0x912b3d)), R(P(-14, 11), 9f, 8f, C(0xb8283d)),
                        R(P(-6, 12), 12.4f, 11.1f, cut), R(P(4, 13), 10, 9.4f, C(0xe4494a, 0.33f)),
                        R(P(10, 16), 6, 6, C(0xfd8f77)), R(P(11, 16), 5.8f, Bone),
                        R(P(12, 17), 3.9f, Pearl));
                    Stem(P(8, 15), P(21, 22), 2.8f, 2.35f, Bone);
                    Oval(P(19.6f, 24, -1), P(3.7f, 3.8f, 3.5f), Pearl, 7);
                    Oval(P(22.7f, 20.3f, 1), P(3.5f, 3.5f, 3.4f), Bone, 7);
                    return;
                }

                bool prime = id == "carne_gourmet";
                var flesh = C(prime ? 0xff7b76 : 0xdb394a, 0.38f);
                Sweep(12, X, R(P(0, 0), 16, 11, C(0x991e31)),
                    R(P(0, 3), 19, 13, flesh), R(P(0, 9), 18, 12, Bone),
                    R(P(0, 11), 16, 10, Pearl), R(P(0, 11.5f), 14, 9, flesh));
                for (int j = 0; j < (prime ? 4 : 2); j++)
                {
                    var x = 6 * j - 9;
                    Stem(P(x - 2, 11.6f, -5), P(x + 1, 11.7f, 0), 0.72f, 0.85f, Bone, 4);
                    Stem(P(x + 1, 11.7f, 0), P(x, 11.6f, 5), 0.8f, 0.43f, Bone, 4);
                }
            }

            private void Critter(string id)
            {
                if (id == "lagarto_brasa" || id == "lagarto_veloz")
                {
                    bool fire = id == "lagarto_brasa";
                    var scales = fire ? C(0xf85e1f, 0.36f) : C(0x36c697, 0.34f);
                    var feet = fire ? C(0x982b2c) : C(0x27637c);
                    var crest = fire ? C(0xffcd24) : C(0xa3efff);
                    Sweep(8, Y, R(P(-10, 7), 3.3f, scales), R(P(-3, 6), 4.9f, 5.7f, scales),
                        R(P(6, 6), 4.2f, 4.9f, scales), R(P(14, 5), 3.1f, feet),
                        R(P(21, 4, 3), 2, scales), R(P(24, 5, 10), 1.3f, crest),
                        R(P(20, 7, 15), 0, crest));
                    Oval(P(-12, 10), P(7.6f, 5.5f, 6.4f), scales);
                    Oval(P(-15, 8), P(5.7f, 2.7f, 5.7f), Bone);
                    for (int k = 0; k < 5; k++)
                        Stem(P(-7 + k * 4, 10 - k * 0.45f), P(-5 + k * 4, 15 - k), 1.85f, 0f, crest, 4);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Eye(P(-14, 12.8f, side * 4.6f), side, 2f);
                        for (int end = -1; end <= 1; end += 2)
                        {
                            var hip = P(end * 6, 6, side * 3);
                            var knee = hip + P(3 * end, -1.8f, side * 5);
                            var foot = hip + P(-2, -4.8f, side * 7);
                            Stem(hip, knee, 2.1f, 1.6f, scales);
                            Stem(knee, foot, 1.6f, 0.9f, feet);
                            for (int j = -1; j <= 1; j++)
                                Stem(foot, foot + P(-3.2f, -0.4f, side * j * 2), 0.7f, 0, crest, 4);
                        }
                    }
                    return;
                }

                bool frog = id == "sapo", cricket = id == "grilo", moth = id == "borboleta_gelada";
                var tint = frog ? C(0x27a788) : cricket ? C(0x89c536) : C(0x213863, 0.68f);
                var back = frog ? C(0x237767) : cricket ? C(0x3c8023) : C(0x5351ac, 0.65f);
                if (moth)
                {
                    Oval(P(0, 8), P(2.8f, 3, 10), Ink);
                    foreach (int side in new[] { -1, 1 })
                    {
                        var front = P(side * 21, 23, -13);
                        var rear = P(side * 15, 14, 15);
                        Leaf(P(0, 8, -3), front, Z, 11, C(0x5873cd));
                        Leaf(P(0, 8, 1), rear, Z, 8, C(0x3bbdcf));
                        Leaf(P(side * 3, 11, -3), front + P(-4 * side, 0, 1), Z, 7.5f, C(0x89eaff));
                        Oval(P(13 * side, 22, -7), P(2.6f, 1.6f, 2.6f), Pearl, 6);
                        Stem(P(0, 9, -8), P(side * 5, 16, -14), 0.6f, 0.31f, Ink, 4);
                    }
                    return;
                }

                Oval(P(0, 8), frog ? P(12, 7, 9) : P(12, 6.5f, 6), back);
                Oval(P(-9, 10), frog ? P(8, 6, 9) : P(6, 6.3f, 6), tint);
                if (frog) Oval(P(-10, 7), P(7.5f, 3.6f, 8), Bone);
                else if (!cricket)
                {
                    Sweep(6, Z, R(P(-11, 10), 2.4f, Ink), R(P(-17, 14), 1.6f, tint),
                        R(P(-20, 23), 0, OldGold));
                }
                foreach (int side in new[] { -1, 1 })
                {
                    Eye(P(-11, 13, side * (frog ? 6 : 4)), side, frog ? 3.5f : 2.1f);
                    if (frog)
                    {
                        Oval(P(6, 6, 7 * side), P(8, 5.5f, 5.2f), Green);
                        Stem(P(-4, 8, side * 6), P(-10, 1, side * 11), 2f, 1.38f, Green);
                        Oval(P(-11, 1, side * 11), P(3.2f, 1.4f, 3.2f), Lime, 6);
                        continue;
                    }
                    if (cricket)
                    {
                        Leaf(P(-5, 12, 2 * side), P(16, 7, 3 * side), Z, 4.7f, Lime);
                        var knee = P(8, 19, 9 * side);
                        Stem(P(0, 8, 4 * side), knee, 2.5f, 1.9f, Green);
                        Stem(knee, P(15, 1, 11 * side), 1.1f, 0.7f, Pine, 5);
                        Stem(P(15, 1, 11 * side), P(10, 0, 13 * side), 0.94f, 0.31f, Bronze, 5);
                        Stem(P(-11, 14, side * 2), P(-20, 23, side * 5), 0.71f, 0.32f, Ink, 4);
                    }
                    else Oval(P(3, 11, side * 3.6f), P(10, 6, 4.1f), C(0x365c99, 0.74f));
                    for (int j = 0; j < (cricket ? 2 : 3); j++)
                    {
                        var knee = P(j * 7 - 9, 6, side * 9);
                        Stem(P(j * 6 - 7, 8, side * 4), knee, 1.28f, 1f, tint, 5);
                        Stem(knee, knee + P(-3 + 3 * j, -5, side * 1.5f), 1f, 0.46f, Ink, 5);
                    }
                }
            }

            private void Eye(Vector3 p, int side, float r)
            {
                Oval(p, P(r, r, r), C(0xffbb2c, 0.38f), 6);
                Oval(p + P(-0.34f, 0.09f, side * 0.52f) * r, P(0.74f, 0.70f, 0.59f) * r, Ink, 6);
            }


            private void Trophy(string id)
            {
                switch (id)
                {
                    case "nucleo_ancestral":
                        Sweep(12, X, H(0, 10, Ink), H(2, 14, Bronze), H(4, 14, OldGold), H(5, 11, Steel),
                            H(8, 11, Bronze), H(9, 10, OldGold), H(10, 9, Steel));
                        Crystal(P(0, 9), 9, 14, Sky, 6);
                        for (int i = 0; i < 8; i++)
                        {
                            var r = Radial(i * Tau / 8);
                            var side = Vector3.Cross(Y, r);
                            Sweep(4, side, R(r * 13 + Y * 2, 4.7f, 3.3f, Bronze),
                                R(r * 14 + Y * 6, 4.7f, 3.3f, OldGold), R(r * 12 + Y * 7, 4, 3, Steel));
                            if (i % 2 == 0)
                                Sweep(6, side, R(r * 9 + Y * 6, 3.6f, Bronze), R(r * 11 + Y * 13, 2.7f, OldGold),
                                    R(r * 8 + Y * 18, 2.2f, Bronze), R(r * 6 + Y * 19, 1.8f, OldGold));
                        }
                        return;
                    case "parafuso_ancestral":
                        Sweep(8, Y, R(P(-18, 11), 9, Bronze), R(P(-16, 11), 11, OldGold),
                            R(P(-10, 11), 11, Bronze), R(P(-8, 11), 9, OldGold));
                        Stem(P(-18.2f, 11), P(-18, 11), 5.5f, 5.5f, Ink);
                        Stem(P(-18.5f, 11), P(-18.1f, 11), 3, 3.4f, Sky);
                        Sweep(8, Z, R(P(-9, 11), 6, Ink), R(P(13, 7), 5, Steel), R(P(18, 6), 2, Sky));
                        var turns = new Section[33];
                        for (int i = 0; i < turns.Length; i++)
                        {
                            var p = P(-8 + i * 0.7f, 10.7f - i * 0.13f);
                            float a = i * Tau / 8;
                            turns[i] = R(p + P(0, Mathf.Cos(a), Mathf.Sin(a)) * (6f - i * 0.024f), 1.38f,
                                i % 8 < 2 ? OldGold : Bronze);
                        }
                        Sweep(5, Y, turns);
                        return;
                    case "visceras_cascudo":
                        var grape = C(0x9c3d81, 0.52f);
                        Oval(P(-6, 9), P(10, 9, 11), grape);
                        Oval(P(6, 11), P(9, 10, 9), C(0xc0548c, 0.56f));
                        Sweep(7, Z, R(P(-7, 12), 4, grape), R(P(-4, 21), 4, Ink),
                            R(P(4, 24), 3, Pine), R(P(6, 29), 1.8f, Sky));
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Oval(P(-1, 12, side * 8), P(4, 4, 4), Pine, 6);
                            Oval(P(4, 14, side * 8), P(2.8f, 2.8f, 2.8f), Sky, 6);
                        }
                        return;
                    case "cauda_lagartao":
                        Sweep(9, Y, R(P(-18, 10), 8, C(0xd77961)), R(P(-16, 10), 10, Pine),
                            R(P(-5, 9), 10, Green), R(P(7, 8, 1), 8, Pine), R(P(14, 7, 8), 6, Green),
                            R(P(11, 6, 17), 4.5f, Pine), R(P(3, 8, 19), 3, Lime), R(P(-3, 12, 17), 0, OldGold));
                        for (int i = 0; i < 4; i++)
                        {
                            var p = P(-14 + i * 7, 16 - i, i * 0.4f);
                            Stem(p, p + P(5, 13 - i * 2), 4.2f - i * 0.4f, 0, Bone);
                        }
                        return;
                    case "casco_elite":
                        Sweep(12, X, R(P(0, 0), 15, 12, Ink), R(P(0, 2), 16, 13, Bronze),
                            R(P(0, 4), 16, 13, OldGold), R(P(0, 5), 15, 12, Ink),
                            R(P(3, 17), 12, 10, Steel), R(P(4, 19), 11.5f, 10, Bronze),
                            R(P(4, 21), 12, 10, OldGold), R(P(5, 23), 9, 8, Ink));
                        for (int i = 0; i < 6; i++)
                        {
                            var r = Radial(i * Tau / 6);
                            var p = P(r.x * 13, 10, r.z * 11) + X * 1.3f;
                            Stem(p - r, p + r * 1.3f, 2, 1.3f, OldGold);
                        }
                        return;
                    case "ourico_castanha":
                        // Half of a Brazil-nut pod, with the nuts still inside and a sprout.
                        Sweep(12, X, H(0, 7, Ink), H(2, 14, Bark), H(8, 18, Bronze), H(15, 18.5f, Bark), H(17, 17, OldGold), H(16, 14, Ink));
                        for (int i = 0; i < 5; i++)
                        {
                            var r = Radial(i * Tau / 5);
                            Oval(P(r.x * 8, 16, r.z * 8), P(5, 4.2f, 3.6f), i % 2 == 0 ? Bronze : C(0xa5714a));
                        }
                        Stem(P(2, 16), P(4, 29), 1.5f, 1f, Green, 5);
                        Leaf(P(4, 28), P(16, 33, 2), Z, 4.5f, Lime);
                        Leaf(P(4, 28), P(-7, 34, -2), Z, 4f, Green);
                        return;
                    case "pinha_araucaria":
                        // An araucaria cone: a fat body of overlapping scales and a short stalk.
                        Sweep(10, X, 0.35f, 0f, H(2, 4, Ink), H(5, 12, Bark), H(12, 16, Bronze), H(19, 14, Bark), H(25, 8, Bronze), H(28, 2, Bark));
                        Stem(P(0, 27), P(2, 33), 1.6f, 1.1f, Bark, 5);
                        return;
                    case "barba_de_velho":
                        // A hank of Spanish moss, tied at the top.
                        for (int i = 0; i < 7; i++)
                        {
                            var r = Radial(i * Tau / 7);
                            Stem(P(r.x * 2, 30, r.z * 2), P(r.x * (7 + i % 3 * 2), 3 + i % 2 * 5, r.z * (7 + i % 2 * 3)), 2.6f, 0.8f, i % 2 == 0 ? C(0x8fa39a) : C(0x6f867c), 5);
                        }
                        Sweep(6, X, H(28, 3, Bark), H(31, 3.6f, Bark), H(33, 2, Bark));
                        return;
                    case "gota_de_geleca":
                        // A drop of gel that kept its shape: fat below, a soft point above.
                        Sweep(12, X, H(1, 0, C(0x1f8f96, 0.7f)), H(3, 9, C(0x1f8f96, 0.7f)), H(9, 14, Sky), H(16, 12.5f, Sky),
                            H(23, 7, C(0x8ff0e0, 0.7f)), H(28, 3, C(0x8ff0e0, 0.7f)), H(31, 0, Pearl));
                        Oval(P(-5, 17, 9), P(3, 4.5f, 2), Pearl);
                        return;
                    case "flor_de_aguape":
                        // A water hyacinth: the swollen stalk that floats, two round leaves and the lilac spike.
                        Sweep(8, X, H(1, 2, Pine), H(5, 6.5f, Green), H(10, 6, Lime), H(15, 2.5f, Green));
                        Leaf(P(0, 13), P(13, 21, 3), Z, 7f, Green);
                        Leaf(P(0, 13), P(-12, 19, -3), Z, 6.5f, Lime);
                        Stem(P(0, 14), P(1, 25), 1.4f, 1f, Green, 5);
                        for (int i = 0; i < 6; i++)
                        {
                            var r = Radial(i * Tau / 6);
                            Leaf(P(1, 25 + i % 2 * 3), P(1 + r.x * 8, 30 + i % 2 * 3, r.z * 8), Y, 3.6f, i % 2 == 0 ? C(0xa68ce0) : C(0xc4b2f0));
                        }
                        Oval(P(1, 30, 0), P(2.2f, 2.2f, 2.2f), OldGold);
                        return;
                    case "lasca_ferrugem":
                        Crystal(P(0, 2), 8, 27, C(0x9c2f20, 0.45f), 5);
                        Crystal(P(-8, 2, 3), 5, 15, C(0xc4552c, 0.4f), 5);
                        Crystal(P(8, 2, -3), 4.5f, 18, Pearl, 5);
                        return;
                    case "presa_cascudo":
                        Sweep(8, Z, R(P(-13, 9), 6, C(0xaa5c46)), R(P(-8, 9), 8, Bone),
                            R(P(-5, 10), 9, Pearl), R(P(5, 12), 6.5f, Bone),
                            R(P(14, 19), 3.4f, Pearl), R(P(19, 29), 0, Pearl));
                        return;
                    case "chifre_brutamontes":
                        Sweep(12, Z, 0.12f, 0.77f, R(P(-17, 14), 10, C(0xba7263)), R(P(-15, 14), 14, Steel),
                            R(P(-9, 13), 13, Ink), R(P(-8, 13), 14, Bronze), R(P(0, 12), 11, Ink),
                            R(P(1, 12), 12, OldGold), R(P(9, 14), 9, Bark), R(P(11, 15), 10, OldGold),
                            R(P(19, 22), 7, Bone), R(P(20, 32), 4, OldGold), R(P(14, 43), 0, Pearl));
                        return;
                    default:
                        Sweep(10, Z, 0.055f, 0.8f, R(P(-15, 11), 8, Bark), R(P(-13, 11), 11, Ink),
                            R(P(-10, 11), 11, Bronze), R(P(-9, 11), 10, Steel), R(P(-4, 11), 9, Ink),
                            R(P(-3, 11), 10, OldGold), R(P(0, 11), 9, Bone), R(P(10, 14), 6, Bone),
                            R(P(18, 21), 3.4f, Pearl), R(P(22, 30), 0, OldGold));
                        return;
                }
            }

            private void Mineral(string id)
            {
                var tint = id switch
                {
                    "pederneira" => C(0x425973, 0.51f),
                    "ambar" => C(0xff871c, 0.76f),
                    "topazio" => C(0xffcf3f, 0.83f),
                    "rubi" => C(0xef2348, 0.82f),
                    "safira" => C(0x346aff, 0.87f),
                    _ => C(0xb6f1ff, 0.95f)
                };
                // Flint flakes are squat, corundum grows in six-sided prisms.
                var (width, height, sides) = id switch
                {
                    "pederneira" => (15f, 16f, 5),
                    "ambar" => (14f, 23f, 7),
                    "topazio" => (12f, 30f, 8),
                    "diamante" => (16f, 25f, 10),
                    "safira" => (11f, 33f, 6),
                    _ => (13f, 28f, 6)
                };
                Crystal(P(-3, 0), width, height, tint, sides);
                Crystal(P(10, 0, -4), 7, height * 0.42f, Shade(tint, 0.87f), 5);
                Crystal(P(6, 0, 8), 6, height * 0.64f, tint, 5);
            }

            // Give each bevel its own normal. The crown twists relative to the lower facets.
            private void Crystal(Vector3 origin, float size, float height, Color tint, int sides)
            {
                Vector3 Ray(int i) => Radial(Tau * i / sides) * size;
                Vector3 Shoulder(int i) => origin + Ray(i) + Y * (height * (0.57f + 0.06f * Mathf.Sin(i * 2f)));
                Vector3 Crown(int i) => origin + (Ray(i) + Ray((i + 1) % sides)) * 0.31f + Y * height * 0.9f;
                var top = origin + Y * height + X * size * 0.26f;
                var shine = new Color(1, 0.96f, 0.88f, tint.a);
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    var a = Shoulder(i);
                    var b = Shoulder(j);
                    var l = origin + Ray(i) * 0.61f;
                    var r = origin + Ray(j) * 0.61f;
                    float k = (i & 1) == 0 ? 0.68f : 0.94f;
                    Facet(origin, l, r, Shade(tint, 0.4f));
                    Facet(l, a, b, Shade(tint, k));
                    Facet(l, b, r, Shade(tint, k * 0.83f));
                    Facet(a, Crown(i), b, Shade(tint, k * 1.1f));
                    Facet(b, Crown(i), Crown(j), Color.Lerp(tint, shine, i % 3 == 0 ? 0.54f : 0.17f));
                    Facet(Crown(i), top, Crown(j), Color.Lerp(tint, shine, 0.36f));
                }
            }

            private void Facet(Vector3 a, Vector3 b, Vector3 c, Color tint) =>
                Face(Point(a, tint), Point(b, tint), Point(c, tint));

            private void Firewood()
            {
                for (int i = 0; i < 3; i++)
                {
                    var p = P(0, i == 2 ? 17 : 6, (i == 2 ? 0 : i * 2 - 1) * 6.1f);
                    var a = p - X * (23 - i * 2);
                    var b = p + X * (19 + i * 2);
                    Sweep(10, Y, 0.08f, 0.68f, R(a, 5.9f, Bark), R(p, 6.5f, C(0xb77546)), R(b, 6, Bark));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var end = s == 1 ? b : a;
                        Sweep(10, Y, R(end, 5.3f, Bark), R(end + X * s * 0.4f, 5, Bone),
                            R(end + X * s * 0.52f, 3.1f, C(0xc68341)), R(end + X * s * 0.62f, 2.3f, Bone));
                    }
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    // Both ends of the three straight runs touch their logs tangentially.
                    var band = new Section[15];
                    for (int k = 0; k < band.Length; k++)
                    {
                        int log = k / 5;
                        float a = (log * 4 + k % 5 - 2) * Tau / 12;
                        var d = P(0, Mathf.Cos(a), Mathf.Sin(a));
                        var hub = log == 0 ? P(0, 17) : P(0, 6, log == 1 ? 6.1f : -6.1f);
                        band[k] = R(X * s * 10 + hub + d * 6.7f, 1.3f, C(0xe4af5b));
                    }
                    Sweep(5, X, band);
                    Stem(band[14].Center, band[0].Center, 1.3f, 1.3f, C(0xe4af5b), 5);
                }
            }

            private void DragonScale()
            {
                Sweep(8, Z, R(P(-15, 6), 4, 4, Bronze), R(P(-9, 8), 10, 7, OldGold),
                    R(P(3, 10), 14, 8, Pine), R(P(14, 15), 10, 5, Sky), R(P(24, 23), 0, Bone));
                Sweep(6, Z, R(P(-13, 9), 1.8f, Bronze), R(P(-2, 17), 3, OldGold),
                    R(P(12, 19), 2.2f, Bone), R(P(24, 23), 0, OldGold));
                for (int s = -1; s <= 1; s += 2)
                    Leaf(P(-8, 10, 6 * s), P(13, 18, 8 * s), Z, 4.8f, Sky);
            }
        }
    }
}
