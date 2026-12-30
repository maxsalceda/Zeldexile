using UnityEngine;
using Zeldexile.Characters;
using Ring = Zeldexile.Characters.TravelGear.Ring;

namespace Zeldexile.World
{
    /// <summary>
    /// What goblins build with what the woods drop: leaf lean-tos, sharpened stakes, log seats, a straw target for the
    /// archer and a post with the spiny shells they wear as helmets. Millimetres, +Z up, the open side towards -Y;
    /// the gear shader hides anything above two metres, so nothing here is taller.
    /// </summary>
    internal static class GoblinCampProps
    {
        private static Color C(byte r, byte g, byte b) => new Color32(r, g, b, 12);
        private static readonly Color Bark = C(112, 74, 48), Pale = C(206, 168, 112), Vine = C(214, 182, 118);
        private static readonly Color Shell = C(124, 70, 40), ShellDark = C(80, 44, 32), Cloth = C(186, 58, 44);
        private static readonly Color[] Leaves = { C(86, 128, 52), C(112, 148, 58), C(146, 146, 66), C(166, 124, 62), C(70, 108, 54) };
        private static readonly Color Straw = C(226, 190, 108), Cream = C(246, 232, 196);

        private static Mesh _shelter, _stakes, _seat, _target, _totem, _basket;

        internal static Mesh Shelter => _shelter != null ? _shelter : _shelter = MakeShelter();
        internal static Mesh Stakes => _stakes != null ? _stakes : _stakes = MakeStakes();
        internal static Mesh Seat => _seat != null ? _seat : _seat = MakeSeat();
        internal static Mesh Target => _target != null ? _target : _target = MakeTarget();
        internal static Mesh Totem => _totem != null ? _totem : _totem = MakeTotem();
        internal static Mesh Basket => _basket != null ? _basket : _basket = MakeBasket();

        /// <summary>Stands a prop on the ground, its open side along the root's forward.</summary>
        internal static Transform Stand(string name, Mesh mesh, Transform parent, Vector3 position, float yaw)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            // -90° about X sends the mesh's +Z up and its -Y to the root's forward.
            TravelGear.Piece("Forma", root, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f)).sharedMesh = mesh;
            return root;
        }

        internal static void Block(Transform root, Vector3 center, Vector3 size)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            if (root.GetComponent<Region.NoHolds>() == null) root.gameObject.AddComponent<Region.NoHolds>();
        }

        private static void Leaf(TravelGear.Form b, Vector3 at, Vector3 along, Vector3 up, float length, float width, Color tint)
        {
            var tip = Color.Lerp(tint, Leaves[3], 0.45f);
            b.Sweep(at, Quaternion.LookRotation(along, up), 6, new Ring(0, width * 0.25f, 9, tint), new Ring(length * 0.35f, width, 12, tint),
                new Ring(length * 0.75f, width * 0.7f, 9, tip, 0, 8), new Ring(length, 4, 3, tip));
        }

        private static Mesh MakeShelter()
        {
            var b = new TravelGear.Form();
            var dice = new System.Random(41);
            float R(float a, float c) => a + (c - a) * (float)dice.NextDouble();
            for (var side = -1; side <= 1; side += 2)
            {
                var foot = new Vector3(1060 * side, -760, -80);
                var fork = new Vector3(1010 * side, -700, 1530);
                b.Rod(foot, fork, 48, 36, Bark, 8);
                b.Rod(fork, fork + new Vector3(70 * side, -60, 170), 32, 20, Bark);
                b.Rod(fork, fork + new Vector3(-50 * side, 70, 160), 30, 16, Bark);
                b.Sweep(fork - Vector3.forward * 30f, Quaternion.identity, 8, new Ring(0, 50, 50, Vine), new Ring(60, 52, 52, Vine));
            }

            var ridge = new Vector3(0, -700, 1570);
            b.Rod(ridge + Vector3.left * 1300, ridge + Vector3.right * 1300, 40, 34, Bark, 8);
            var down = new Vector3(0, 1640, -1560);
            var slope = down.normalized;
            var normal = new Vector3(0, -slope.z, slope.y);
            for (var i = 0; i < 6; i++)
            {
                var x = -1130f + 452f * i;
                b.Rod(ridge + new Vector3(x, 0, 30), ridge + new Vector3(x + R(-50, 50), 0, 0) + down, 24, 18, Bark);
            }

            // Courses of leaves, laid from the ground up so each covers the tie of the one below.
            for (var row = 6; row >= 0; row--)
            for (var i = 0; i < 17; i++)
            {
                var at = ridge + new Vector3(-1220 + i * 153 + R(-45, 45), 0, 0) + slope * (row * 305f - 60f + R(-40, 40)) + normal * (42 + R(0, 22) + (6 - row) * 3);
                var along = (slope + Vector3.right * R(-0.16f, 0.16f) + normal * R(0.0f, 0.10f)).normalized;
                Leaf(b, at, along, normal, R(430, 560), R(88, 120), Leaves[dice.Next(Leaves.Length)]);
            }

            // A bed of dry leaves underneath.
            for (var i = 0; i < 26; i++)
            {
                var a = R(0, 6.28f);
                Leaf(b, new Vector3(R(-800, 800), R(-450, 250), 26 + i), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.03f), Vector3.forward, R(360, 520), R(70, 110), Leaves[2 + i % 2]);
            }

            return b.Build("Abrigo de folhas");
        }

        private static Mesh MakeStakes()
        {
            var b = new TravelGear.Form();
            var dice = new System.Random(7);
            for (var i = 0; i < 6; i++)
            {
                var x = -750f + 300f * i + dice.Next(-40, 40);
                var lean = 260f + dice.Next(-60, 90);
                var foot = new Vector3(x, 0, -120);
                var neck = new Vector3(x + dice.Next(-90, 90), lean, 800 + dice.Next(-120, 180));
                b.Rod(foot, neck, 46, 40, Bark, 7);
                b.Rod(neck, neck + (neck - foot).normalized * 190f, 40, 3, Pale, 7);
            }

            b.Rod(new Vector3(-860, 110, 380), new Vector3(880, 150, 430), 26, 22, Bark);
            for (var i = 0; i < 6; i++)
            {
                var x = -750f + 300f * i;
                b.Rod(new Vector3(x - 46, 60, 350), new Vector3(x + 46, 190, 470), 15, 15, Vine);
            }

            return b.Build("Estacas afiadas");
        }

        private static Mesh MakeSeat()
        {
            var b = new TravelGear.Form();
            b.Sweep(new Vector3(-760, 0, 130), Quaternion.Euler(0f, 90f, 0f), 12, new Ring(-6, 120, 120, Pale), new Ring(0, 168, 164, Pale),
                new Ring(2, 178, 172, Bark), new Ring(500, 170, 180, Bark), new Ring(1020, 182, 170, Bark), new Ring(1518, 166, 166, Bark),
                new Ring(1520, 156, 156, Pale), new Ring(1526, 100, 100, Pale));
            b.Rod(new Vector3(330, -90, 230), new Vector3(470, -240, 360), 42, 30, Bark);
            b.Rod(new Vector3(470, -240, 360), new Vector3(474, -244, 364), 28, 24, Pale);
            return b.Build("Tronco de sentar");
        }

        private static Mesh MakeTarget()
        {
            var b = new TravelGear.Form();
            b.Rod(new Vector3(-420, -120, -80), new Vector3(-60, 60, 1500), 34, 26, Bark);
            b.Rod(new Vector3(420, -120, -80), new Vector3(60, 60, 1500), 34, 26, Bark);
            b.Rod(new Vector3(0, 620, -80), new Vector3(0, 70, 1480), 34, 26, Bark);
            // The disc faces -Y, leaning back a little.
            b.Sweep(new Vector3(0, 30, 900), Quaternion.LookRotation(new Vector3(0, -1, 0.14f), Vector3.forward), 22,
                new Ring(-60, 400, 400, Straw), new Ring(40, 430, 430, Straw), new Ring(56, 400, 400, Straw), new Ring(60, 300, 300, Straw),
                new Ring(61, 298, 298, Cloth), new Ring(63, 200, 200, Cloth), new Ring(64, 198, 198, Cream), new Ring(66, 100, 100, Cream),
                new Ring(67, 98, 98, Cloth), new Ring(69, 4, 4, Cloth));
            foreach (var (x, z, dx, dz) in new[] { (60f, 960f, 60f, 40f), (-150f, 820f, -90f, 60f), (230f, 1090f, 110f, -30f) })
            {
                var hit = new Vector3(x, -30, z);
                var nock = hit + new Vector3(dx, -520, dz);
                b.Rod(hit, nock, 7, 7, Pale);
                b.Rod(nock - (nock - hit).normalized * 130f, nock, 22, 15, Leaves[1], 3);
            }

            return b.Build("Alvo de palha");
        }

        private static Mesh MakeTotem()
        {
            var b = new TravelGear.Form();
            b.Rod(new Vector3(0, 0, -150), new Vector3(30, 10, 1500), 58, 42, Bark, 8);
            b.Rod(new Vector3(-420, 0, 1150), new Vector3(450, 0, 1210), 30, 24, Bark);
            b.Band(1180, 66, 66, 110, Vine);
            void Husk(Vector3 at, float r)
            {
                b.Sweep(at, Quaternion.identity, 14, new Ring(-r * 0.86f, r * 0.45f, r * 0.45f, ShellDark), new Ring(-r * 0.4f, r * 0.92f, r * 0.92f, Shell),
                    new Ring(r * 0.1f, r, r, Shell), new Ring(r * 0.6f, r * 0.76f, r * 0.76f, Shell), new Ring(r * 0.95f, r * 0.2f, r * 0.2f, ShellDark));
                for (var i = 0; i < 26; i++)
                {
                    var h = 1f - 2f * (i + 0.5f) / 26f;
                    var a = i * 2.399f;
                    var w = Mathf.Sqrt(1f - h * h);
                    var n = new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, h);
                    b.Rod(at + n * r * 0.9f, at + n * r * 1.22f, r * 0.09f, 1f, Pale, 4);
                }
            }

            Husk(new Vector3(30, 10, 1640), 165);
            Husk(new Vector3(-380, 0, 1010), 105);
            Husk(new Vector3(400, 0, 1060), 105);
            b.Rod(new Vector3(-380, 0, 1110), new Vector3(-380, 0, 1170), 8, 8, Vine, 4);
            b.Rod(new Vector3(400, 0, 1160), new Vector3(400, 0, 1210), 8, 8, Vine, 4);
            // Torn cloth.
            foreach (var (x, w, l) in new[] { (-190f, 70f, 520f), (170f, 84f, 610f), (20f, 60f, 430f) })
                b.Sweep(new Vector3(x, -46, 1180), Quaternion.LookRotation(new Vector3(0.05f, -0.06f, -1f), Vector3.up), 6,
                    new Ring(0, w, 7, Cloth), new Ring(l * 0.5f, w * 0.9f, 6, Cloth, 14, 12), new Ring(l, w * 0.35f, 4, Cloth, -8, -6));
            return b.Build("Mastro dos ouriços");
        }

        private static Mesh MakeBasket()
        {
            var b = new TravelGear.Form();
            b.Loft(16, new Ring(0, 170, 170, Bark), new Ring(120, 230, 230, Straw), new Ring(250, 250, 250, Straw), new Ring(300, 236, 236, Vine),
                new Ring(300, 206, 206, Bark), new Ring(220, 190, 190, ShellDark));
            b.Band(90, 224, 224, 24, Vine, 16);
            b.Band(190, 248, 248, 24, Vine, 16);
            for (var i = 0; i < 9; i++)
            {
                var a = i * 2.399f;
                var r = 34f * Mathf.Sqrt(i) * 1.5f;
                b.Sweep(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 268 - r * 0.25f), Quaternion.Euler(20 * i, 40 * i, 0), 8, new Ring(-52, 12, 10, ShellDark), new Ring(-20, 46, 38, Shell),
                    new Ring(22, 44, 36, Shell), new Ring(54, 10, 8, Pale));
            }

            return b.Build("Cesto de castanhas");
        }
    }
}
