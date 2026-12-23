using System.Collections.Generic;
using UnityEngine;
using Ring = Zeldexile.Characters.TravelGear.Ring;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The solar shield as Kaya carries it: a domed face, painted by the enamel shader, inside a rolled steel rim, and a
    /// back of raw planks held by two battens. The borrowed copy keeps its places and names; only its meshes change.
    /// Millimetres from the rim's centre, Z out through the boss, Y up (to the elbow on the arm).
    /// </summary>
    internal static class HeroShield
    {
        /// <summary>Where the battens end behind the rim's centre: everything riveted to the back starts there.</summary>
        internal const float Batten = 15f;
        internal const float Rim = 285f;
        private const float Board = 10f, Face = 266f, Paint = 258f;

        private static readonly Color Steel = new Color32(74, 90, 109, 222);
        private static readonly Color Worn = new Color32(124, 142, 160, 235);
        private static readonly Color Soot = new Color32(38, 41, 54, 150);
        private static readonly Color Brass = new Color32(236, 167, 74, 255);
        private static readonly Color Gold = new Color32(255, 219, 132, 255);
        private static readonly Color Bronze = new Color32(128, 71, 39, 230);
        private static readonly Color Pine = new Color32(190, 137, 88, 8);
        private static readonly Color Heart = new Color32(160, 108, 66, 8);
        private static readonly Color Gap = new Color32(74, 46, 33, 8);
        private static readonly Color Oak = new Color32(134, 84, 50, 10);
        private static readonly Color Leather = new Color32(113, 53, 33, 18);
        private static readonly Color Hide = new Color32(158, 80, 44, 27);
        private static readonly Color Navy = new Color32(18, 64, 92, 15);
        private static readonly Color Teal = new Color32(20, 164, 168, 15);

        private static Mesh _face, _frame, _folded;

        /// <summary>
        /// Gives a borrowed copy its own meshes, around the same centre, and marks the socket the presenter hangs things
        /// on. The stowed copy keeps its arm strap lying flat; on the arm the strap is TravelGear.Straps.
        /// </summary>
        internal static void Reforge(List<Transform> pieces, Vector3 centre, Quaternion frame, bool stowed)
        {
            for (var i = pieces.Count - 1; i >= 0; i--)
            {
                var piece = pieces[i];
                var name = piece.name;
                if (name.Contains("Fita"))
                {
                    piece.GetComponent<ShieldPennant>().Tie(centre, frame);
                    continue;
                }

                if (name.Contains("Aro")) Dress(piece, Frame(), centre, frame * Quaternion.LookRotation(Vector3.up, Vector3.back), TravelGear.Inked);
                else if (name.Contains("Tábuas")) Enamel(piece, centre, frame);
                else if (name.Contains("Umbo")) Dress(piece, TravelGear.Boss(), centre, frame, TravelGear.Inked);
                else if (stowed && name.Contains("Braçadeira")) Dress(piece, Folded(), centre, frame, TravelGear.Inked);
                else
                {
                    pieces.RemoveAt(i);
                    Object.DestroyImmediate(piece.gameObject);
                    continue;
                }

                if (!name.Contains("Aro")) continue;
                var socket = new GameObject("Encaixe do escudo").transform;
                socket.SetParent(piece.parent, false);
                socket.SetPositionAndRotation(centre, frame);
            }
        }

        private static void Dress(Transform piece, Mesh mesh, Vector3 position, Quaternion rotation, Material material)
        {
            piece.SetPositionAndRotation(position, rotation);
            piece.localScale = Vector3.one;
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            piece.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Enamel(Transform piece, Vector3 centre, Quaternion frame)
        {
            var renderer = piece.GetComponent<Renderer>();
            Dress(piece, FaceMesh(), centre, frame, renderer.sharedMaterial);
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetVector("_DiscCenter", Vector3.zero);
            block.SetVector("_DiscU", Vector3.right / (Paint * 0.001f));
            block.SetVector("_DiscV", Vector3.up / (Paint * 0.001f));
            renderer.SetPropertyBlock(block);
        }

        private static Mesh FaceMesh()
        {
            if (_face != null) return _face;
            var b = new TravelGear.Form();
            var dome = new Ring[12];
            for (var j = 0; j < dome.Length; j++)
            {
                var r = Mathf.Lerp(Face, 3f, j / 11f);
                dome[j] = new Ring(45f - 35f * Mathf.Pow(r / 269f, 2.2f), r, r, Pine);
            }
            b.Loft(72, dome);
            return _face = b.Build("Face do escudo solar");
        }

        // Turned so its own Z runs up the shield: the wood grain of the gear shader follows the planks.
        private static Mesh Frame()
        {
            if (_frame != null) return _frame;
            var b = new TravelGear.Form();
            var turn = Quaternion.Inverse(Quaternion.LookRotation(Vector3.up, Vector3.back));
            b.Hoop(Vector3.zero, turn, 72, Rim, Rim,
                (-10f, -32f, Soot), (-13f, -27f, Steel), (-14.5f, -17f, Steel), (-12.5f, -7f, Steel), (-6f, -1.5f, Steel), (3f, 0f, Worn),
                (13f, 0f, Worn), (22f, -2.5f, Steel), (28.5f, -8.5f, Steel), (31.5f, -16.5f, Worn), (30f, -25f, Steel), (24f, -31f, Steel), (12f, -33f, Soot));
            for (var i = 0; i < 8; i++)
            {
                var t = (i + 0.5f) * Mathf.PI / 4f;
                b.Sweep(turn * new Vector3(239f * Mathf.Cos(t), 239f * Mathf.Sin(t), 15f), turn, 16, new Ring(0f, 11.6f, 11.6f, Bronze), new Ring(3.5f, 11.4f, 11.4f, Brass),
                    new Ring(6.5f, 9.3f, 9.3f, Brass), new Ring(9.2f, 5.4f, 5.4f, Gold), new Ring(10.4f, 0.4f, 0.4f, Gold));
            }

            // Six planks, each a little rounded to its joints and of its own tone, no line between them but the joint itself.
            const float back = 255f;
            const int planks = 6;
            for (var i = 0; i < planks; i++)
            {
                float x0 = Mathf.Lerp(-back, back, i / (float)planks), x1 = Mathf.Lerp(-back, back, (i + 1f) / planks);
                var tone = Color.Lerp(Pine, Heart, Mathf.Repeat(i * 0.618f + 0.2f, 1f));
                b.Plank(turn, x0, x1, back, -Board, tone, Gap);
            }

            b.Line = 0.5f;
            foreach (var y in new[] { -122f, 111f })
            {
                var length = Mathf.Sqrt(back * back - Mathf.Pow(Mathf.Abs(y) + 17f, 2f)) - 6f;
                b.Ribbon(new[] { turn * new Vector3(-length, y, 2.6f - Batten), turn * new Vector3(length, y, 2.6f - Batten) }, turn * Vector3.back,
                    17f, 2.4f, Oak, Gap, false);
                b.Line = 0f;
                for (var k = -3; k <= 3; k++)
                    if (k != 0)
                        for (var s = -1; s <= 1; s += 2)
                            b.Sweep(turn * new Vector3(k * length / 3.6f, y + 8f * s, -Batten + 0.4f), turn * Quaternion.LookRotation(Vector3.back, Vector3.up), 8,
                                new Ring(0f, 3.6f, 3.6f, Bronze), new Ring(1.2f, 2.8f, 2.8f, Brass), new Ring(1.8f, 0.8f, 0.8f, Brass));
                b.Line = 0.5f;
            }

            // The knot of the pennant: a cloth band round the rim and its two turns.
            var knot = ShieldPennant.Knot;
            var outward = new Vector3(knot.x, knot.y, 0f).normalized;
            var around = turn * Quaternion.LookRotation(Vector3.Cross(Vector3.forward, outward), outward);
            b.Line = 1f;
            b.Hoop(turn * (outward * (Rim - 17f) + Vector3.forward * 8.5f), around, 32, 26f, 20f, (-15f, 0f, Navy), (-13f, 2.4f, Navy), (-3f, 3.2f, Teal), (0f, 2.2f, Navy),
                (3f, 3.2f, Teal), (13f, 2.4f, Navy), (15f, 0f, Navy));
            b.Sweep(turn * (knot - outward * 9f), turn * Quaternion.LookRotation(outward, Vector3.forward), 20, TravelGear.Curve(2, new Ring(0f, 11f, 13f, Navy),
                new Ring(6f, 13.5f, 16f, Teal), new Ring(13f, 12f, 14f, Teal), new Ring(17f, 5f, 6f, Navy)));

            // Raw hide round the edge, where the rim bites the wood, and the washer of the boss.
            b.Hoop(Vector3.zero, turn * Quaternion.LookRotation(Vector3.back, Vector3.up), 72, 240f, 240f, (8f, 16f, Leather), (11.5f, 15f, Hide), (13f, 8f, Hide), (12.5f, 1f, Hide),
                (10.5f, -2.5f, Leather), (8f, -3f, Leather));
            b.Sweep(turn * new Vector3(0f, 0f, -Board + 1f), turn * Quaternion.LookRotation(Vector3.back, Vector3.up), 32,
                new Ring(0f, 46f, 46f, Soot), new Ring(2.5f, 45f, 45f, Steel), new Ring(4f, 42f, 42f, Worn), new Ring(4.4f, 12f, 12f, Steel));
            b.Line = 0f;
            for (var i = 0; i < 6; i++)
            {
                var t = i * Mathf.PI / 3f;
                b.Sweep(turn * new Vector3(33f * Mathf.Cos(t), 33f * Mathf.Sin(t), -Board - 3.2f), turn * Quaternion.LookRotation(Vector3.back, Vector3.up), 12,
                    new Ring(0f, 4.4f, 4.4f, Bronze), new Ring(1.2f, 3.4f, 3.4f, Brass), new Ring(1.8f, 1f, 1f, Gold));
            }
            return _frame = b.Build("Aro, tábuas e travessas", true);
        }

        // The strap of the arm pressed flat between the shield and the back, clear of the bow and of the clasp.
        private static Mesh Folded()
        {
            if (_folded != null) return _folded;
            var b = new TravelGear.Form();
            b.Ribbon(new[] { new Vector3(-46f, 111f, -Batten), new Vector3(-20f, 111f, -Batten - 4f), new Vector3(12f, 111f, -Batten - 4.4f), new Vector3(44f, 111f, -Batten) },
                Vector3.back, 21f, 2.2f, Hide, Leather, true);
            b.Line = 0f;
            for (var side = -1; side <= 1; side += 2)
                b.Sweep(new Vector3(61f * side, -122f, -Batten), Quaternion.LookRotation(Vector3.back, Vector3.up), 24,
                    new Ring(-1f, 23f, 23f, Bronze), new Ring(1f, 23f, 23f, Brass), new Ring(2.4f, 20f, 20f, Brass), new Ring(2.8f, 5f, 5f, Bronze));
            return _folded = b.Build("Alça dobrada", true);
        }
    }
}
