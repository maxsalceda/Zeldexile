using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Characters
{
    /// <summary>Visible hand and hip gear for the skinned adventurer. Lengths are in millimetres
    /// from the centre of the fist, +Z along the blade and +Y towards the outside of the hip.</summary>
    internal static class TravelGear
    {
        private static readonly Color Brass = new Color32(236, 167, 74, 255);
        private static readonly Color Gold = new Color32(255, 219, 132, 255);
        private static readonly Color Bronze = new Color32(128, 71, 39, 230);
        private static readonly Color Teal = new Color32(19, 159, 158, 188);
        private static readonly Color Ink = new Color32(29, 28, 43, 20);
        private static readonly Color Leather = new Color32(113, 53, 33, 18);
        private static readonly Color Hide = new Color32(158, 80, 44, 27);
        private static readonly Color Cord = new Color32(228, 179, 102, 12);
        private static readonly Color Blade = new Color32(190, 212, 239, 245);
        private static readonly Color Edge = new Color32(245, 248, 255, 255);
        private static readonly Color Blue = new Color32(34, 66, 84, 50);

        private static readonly Dictionary<WeaponDefinition, (Mesh hand, Mesh sheath)> Arsenal = new();
        private static Mesh _boss, _sling, _arrow;
        private static Material _surface;
        public static Material Surface
        {
            get
            {
                if (_surface == null)
                    _surface = new Material(Shader.Find("Zeldexile/TravelGear")) { name = "Couro, aço e latão" };
                return _surface;
            }
        }

        public static MeshFilter Piece(string name, Transform parent, Vector3 offset, Quaternion rotation)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = offset;
            t.localRotation = rotation;
            var filter = t.gameObject.AddComponent<MeshFilter>();
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Surface;
            return filter;
        }

        private readonly struct Ring
        {
            public readonly Vector3 Center;
            public readonly float X, Y;
            public readonly Color Tint;
            public Ring(float z, float x, float y, Color tint, float dx = 0f, float dy = 0f)
            {
                Center = new Vector3(dx, dy, z);
                X = x; Y = y; Tint = tint;
            }
        }

        // One vertex-colour mesh for each moving piece, including its thread and fittings.
        private sealed class Form
        {
            private readonly List<Vector3> _positions = new();
            private readonly List<Color32> _colors = new();
            private readonly List<int> _faces = new();

            private int Add(Vector3 point, Color c)
            {
                _positions.Add(point * 0.001f);
                _colors.Add(c);
                return _positions.Count - 1;
            }

            private void Tri(int u, int v, int w)
            {
                _faces.Add(u); _faces.Add(v); _faces.Add(w);
            }

            public void Loft(int count, params Ring[] sections) =>
                Sweep(Vector3.zero, Quaternion.identity, count, sections);

            public void Sweep(Vector3 at, Quaternion rotation, int count, params Ring[] sections)
            {
                var start = _positions.Count;
                for (var j = 0; j < sections.Length; j++)
                {
                    var r = sections[j];
                    for (var i = 0; i < count; i++)
                    {
                        var t = i * (2f * Mathf.PI / count);
                        var local = r.Center + new Vector3(r.X * Mathf.Cos(t), r.Y * Mathf.Sin(t), 0f);
                        var k = Add(at + rotation * local, r.Tint);
                        if (j == 0) continue;
                        var next = i + 1 == count ? k + 1 - count : k + 1;
                        Tri(k - count, next - count, k);
                        Tri(k, next - count, next);
                    }
                }
                var end = _positions.Count - count;
                for (int j = 1; j + 1 < count; j++)
                {
                    Tri(start, start + j + 1, start + j);
                    Tri(end, end + j, end + j + 1);
                }
            }

            public void Band(float z, float rx, float ry, float h, Color color, int sides = 12)
            {
                var e = Mathf.Min(2f, h * 0.2f);
                var depth = new Color(color.r * 0.62f, color.g * 0.62f, color.b * 0.73f, color.a);
                Loft(sides, new Ring(z - h * 0.5f, rx - e, ry - e, depth),
                    new Ring(z - h * 0.5f + e, rx, ry, color), new Ring(z + h * 0.5f - e, rx, ry, color),
                    new Ring(z + h * 0.5f, rx - e, ry - e, depth));
            }

            public void Rod(Vector3 a, Vector3 b, float r, float tip, Color color, int n = 6)
            {
                var d = b - a;
                var up = Mathf.Abs(d.normalized.y) > 0.96f ? Vector3.right : Vector3.up;
                Sweep(a, Quaternion.LookRotation(d, up), n, new Ring(0f, r, r, color),
                    new Ring(d.magnitude, tip, tip, color));
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_positions);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_faces, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static (Mesh hand, Mesh sheath) For(WeaponDefinition item)
        {
            if (Arsenal.TryGetValue(item, out var pair) && pair.hand != null && pair.sheath != null)
                return pair;
            var shaft = item.Class == WeaponClass.Spear;
            var heavy = item.Class == WeaponClass.TwoHanded;
            bool stick = item.IsWood && !shaft;
            bool axe = heavy && item.Tier == 1;
            var color = item.Material == WeaponMaterial.Ancient ? (Color)new Color32(100, 246, 244, 255)
                : item.Tier >= 3 ? Gold : Brass;
            var body = new Form();
            if (stick) Branch(body, heavy);
            else if (shaft || axe) Haft(body, item, axe, color);
            else Sword(body, heavy, color);
            var scabbard = new Form();
            Holder(scabbard, heavy, stick || shaft || axe, color);
            pair = (body.Build(item.Name), scabbard.Build("Bainha de " + item.Name));
            Arsenal[item] = pair;
            return pair;
        }

        private static void Wrap(Form b, float start, float end, float r, Color binding)
        {
            b.Loft(12, new Ring(start, r, r, Ink), new Ring(end, r, r, Leather));
            var count = Mathf.RoundToInt((end - start) / 16f);
            for (int i = 0; i < count; i++)
                b.Band(Mathf.Lerp(start, end, (i + 0.5f) / count), r + 1.6f, r + 1.6f,
                    (end - start) / count - 0.9f, (i == 0 || i == count - 1) ? binding : Hide);
        }

        private static void Branch(Form b, bool heavy)
        {
            var size = heavy ? 1.65f : 1f;
            Wrap(b, -84f, 96f, 15f, Cord);
            b.Loft(9, new Ring(-118, 14, 13, Cord), new Ring(-114, 18, 17, Hide), new Ring(-80, 16, 16, Leather));
            // A worn dry branch, the sawn ends and broken forks still a lighter colour.
            b.Loft(9, new Ring(82, 16, 15, Hide), new Ring(154, 22, 19, Leather),
                new Ring(284, 19, 17, Hide, -3), new Ring(370, 20 * size, 17 * size, Leather, 7),
                new Ring(494, 24 * size, 19 * size, Hide, -18, 5), new Ring(536, 22 * size, 21 * size, Leather, -17, 6),
                new Ring(698, 18 * size, 15 * size, Hide, 18, 1), new Ring(734, 17 * size, 16 * size, Leather, 17, 1),
                new Ring(737, 12 * size, 11 * size, Cord, 17, 1));
            b.Rod(new Vector3(-14, 1, 499), new Vector3(-57, 12, 563), 15 * size, 11 * size, Leather);
            b.Rod(new Vector3(-57, 12, 563), new Vector3(-64, 15, 574), 11 * size, 6, Cord);
            b.Rod(new Vector3(8, 3, 360), new Vector3(39, 13, 397), 11, 8, Hide);
            b.Rod(new Vector3(4, 2, 632), new Vector3(38, 6, 669), 11 * size, 5, Hide);
            b.Band(105, 21, 21, 21, Blue);
            b.Band(120, 23, 22, 8, Teal);
            b.Band(129, 23, 22, 7, Cord);
            // Raised bark ridges taper away just before each knot.
            for (int j = 0; j < 7; j++)
            {
                float t = j * 0.898f;
                var n = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0);
                b.Rod(n * 20 * size + new Vector3(-15, 6, 536), n * 17 * size + new Vector3(17, 1, 693),
                    2.1f, 0.4f, j % 2 == 0 ? Leather : Hide);
            }
        }

        private static void Sword(Form b, bool heavy, Color metal)
        {
            var pommel = heavy ? -226f : -86f;
            var w = heavy ? 45f : 30f;
            float tip = heavy ? 958f : 797f;
            Wrap(b, pommel + 5f, 90f, 15f, Blue);
            b.Loft(8, new Ring(pommel - 33, 6, 6, Gold), new Ring(pommel - 13, 25, 23, metal),
                new Ring(pommel, 21, 21, Bronze), new Ring(pommel + 7, 19, 19, Brass));
            b.Band(96f, w + 8, 21, 25, metal);
            for (int i = -1; i <= 1; i += 2)
            {
                var quillon = new Vector3(i * 77, 0, 112);
                b.Rod(new Vector3(i * 13, 0, 98), quillon, 15f, 9f, metal, 8);
                b.Rod(quillon, new Vector3(i * 92, 0, 129), 11f, 2f, Gold);
            }
            b.Loft(4, new Ring(105, w, 10, Blade), new Ring(155, w, 10, Edge),
                new Ring(tip * 0.66f, w * 0.83f, 8, Blade), new Ring(tip * 0.91f, w * 0.60f, 5, Edge),
                new Ring(tip, 0.5f, 0.5f, Edge));
            for (int side = -1; side <= 1; side += 2)
            {
                b.Rod(new Vector3(0, 10 * side, 116), new Vector3(0, 8 * side, tip * 0.69f), 3, 0.5f, Blue);
                b.Rod(new Vector3(0, 15 * side, 98), new Vector3(0, 24 * side, 98), 16, 8, Teal, 4);
            }
        }

        private static void Haft(Form b, WeaponDefinition item, bool axe, Color metal)
        {
            var butt = axe ? -223f : -488f;
            var end = axe ? 711 : 816;
            b.Loft(12, new Ring(butt, 16, 16, Leather), new Ring(end, 16, 16, Hide));
            b.Band(butt + 3f, 21f, 21f, 32f, metal);
            Wrap(b, -154, 110, 17, Blue);
            b.Band(end - 10, 24f, 24f, 40f, metal);
            if (axe)
            {
                b.Sweep(new Vector3(-22f, 0f, end - 53), Quaternion.Euler(0, 90, 0), 8,
                    new Ring(0, 38, 23, Bronze), new Ring(42, 42, 19, Blade),
                    new Ring(110, 78, 12, Blade), new Ring(126, 81, 2, Edge));
            }
            else
            {
                b.Loft(4, new Ring(end, 11, 13, metal), new Ring(end + 51, 43, 14, item.IsWood ? Hide : Blade),
                    new Ring(end + 182, 0.5f, 0.5f, item.IsWood ? Cord : Edge));
            }
        }

        private static void Holder(Form b, bool heavy, bool open, Color trim)
        {
            // A pair of open belt loops can take a branch or haft. A blade also gets
            // a stitched leather scabbard below the second loop.
            float w = open ? 27 : heavy ? 54 : 39;
            float d = open ? 25 : 18;
            b.Band(174, w + 6, d + 7, 54, Leather);
            b.Band(157, w + 8, d + 9, 9, trim);
            b.Band(192, w + 8, d + 9, 9, trim);
            b.Band(242, w + 3, d + 4, 21, Hide);
            b.Band(244, w + 4, d + 6, 8, trim);
            b.Rod(new Vector3(0, d, 174), new Vector3(0, d + 12, 174), 18, 16, Bronze, 4);
            b.Rod(new Vector3(0, d + 12, 174), new Vector3(0, d + 15, 174), 15, 11, Gold, 4);
            b.Rod(new Vector3(0, d + 15, 174), new Vector3(0, d + 16, 174), 9, 7, Teal, 4);
            if (open)
            {
                b.Rod(new Vector3(0, -20, 182), new Vector3(0, -24, 349), 12, 9, Leather);
                b.Band(341, 37, 28, 23, Blue);
                b.Band(351, 38, 29, 6, Brass);
                return;
            }
            float end = heavy ? 981 : 825;
            b.Loft(12, new Ring(111, w, d, Ink), new Ring(153, w, d, Leather),
                new Ring(320, w - 2, d, Blue), new Ring(end - 95, w * 0.72f, d * 0.85f, Blue),
                new Ring(end - 12, w * 0.37f, d * 0.6f, Ink));
            b.Band(118, w + 2, d + 3, 13, trim);
            b.Band(282, w, d + 2, 14, Teal);
            b.Band(end - 92, w * 0.80f, d, 17, trim);
            b.Loft(10, new Ring(end - 60, w * 0.66f, d, Bronze),
                new Ring(end - 31, w * 0.6f, d, trim), new Ring(end, 7, 6, Gold));
            for (int side = -1; side <= 1; side += 2)
            {
                for (float z = 310; z < end - 127; z += 21)
                {
                    float t = (z - 310) / (end - 405);
                    var p = new Vector3(w * side * (0.53f - 0.14f * t), d * (0.84f - 0.13f * t), z);
                    b.Rod(p, p + Vector3.forward * 12f, 1.4f, 1.4f, Cord, 4);
                }
            }
        }

        // Fit a pair of leather keepers to the two actual sockets at rest. Both
        // endpoints follow the same pelvis bone, including in direct animation clips.
        public static Mesh Sling(Transform hips, Transform sheath)
        {
            if (_sling != null) return _sling;
            var b = new Form();
            Vector3 OnBelt(Vector3 location) => sheath.InverseTransformPoint(hips.TransformPoint(location * 0.001f)) * 1000f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                var upper = OnBelt(new Vector3(-117, 40, 46 * side));
                var anchor = OnBelt(new Vector3(-136, 5, 46 * side));
                var lower = new Vector3(0, -15, i == 0 ? 174 : 242);
                var mid = Vector3.Lerp(anchor, lower, 0.45f) + Vector3.up * 17;
                Strap(upper, anchor, 17f);
                Strap(anchor, mid, 16f);
                Strap(mid, lower, 15f);
                var hook = Vector3.Lerp(anchor, mid, 0.22f);
                b.Rod(hook + Vector3.down * 4, hook + Vector3.up * 11, 13, 12, Bronze, 8);
                b.Rod(hook + Vector3.up * 10, hook + Vector3.up * 13, 10, 8, Gold, 8);
            }
            void Strap(Vector3 a, Vector3 c, float width)
            {
                var d = c - a;
                var r = Quaternion.LookRotation(d, Vector3.up);
                b.Sweep(a, r, 8, new Ring(-3, width, 6, Hide), new Ring(d.magnitude + 3, width, 6, Leather));
                for (int k = -1; k <= 1; k += 2)
                {
                    var offset = r * new Vector3(k * width * 0.71f, 4, 0);
                    b.Rod(a + offset, c + offset, 1.5f, 1.5f, Cord, 4);
                }
            }
            return _sling = b.Build("Suspensão da bainha");
        }

        public static Mesh Arrow()
        {
            if (_arrow != null) return _arrow;
            var b = new Form();
            b.Rod(Vector3.zero, Vector3.forward * 768, 5, 4, Cord, 8);
            b.Band(8, 6, 6, 16, Teal);
            b.Loft(4, new Ring(750, 5, 5, Bronze), new Ring(765, 16, 6, Blade), new Ring(808, 0.4f, 0.4f, Edge));
            for (int i = 0; i < 3; i++)
                b.Sweep(Vector3.zero, Quaternion.Euler(0, 0, i * 120), 4,
                    new Ring(21, 2, 2, Teal, 3), new Ring(40, 10, 2, Teal, 11), new Ring(108, 2, 2, Cord, 4));
            return _arrow = b.Build("Flecha de viajante");
        }

        public static Mesh Boss()
        {
            if (_boss != null) return _boss;
            var b = new Form();
            b.Band(55, 69, 69, 13, Bronze, 32);
            b.Band(64, 60, 60, 13, Brass, 32);
            b.Band(73, 52, 52, 11, Blue, 32);
            b.Band(81, 42, 42, 11, Brass, 8);
            b.Loft(8, new Ring(85, 38, 38, Ink), new Ring(93, 28, 28, Teal), new Ring(98, 17, 17, Teal));
            // Raised stitching around the painted solar compass.
            for (int i = 0; i < 48; i++)
            {
                var t = i * Mathf.PI / 24f;
                var a = new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f);
                var side = new Vector3(-a.y, a.x, 0);
                var center = a * 218 + Vector3.forward * 30f;
                b.Rod(center - side * 4, center + side * 4, 2.1f, 2.1f, Cord, 4);
            }
            return _boss = b.Build("Medalhão de viagem");
        }
    }
}
