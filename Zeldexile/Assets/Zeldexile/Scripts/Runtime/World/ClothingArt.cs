using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Ring = Zeldexile.Characters.TravelGear.Ring;

namespace Zeldexile.World
{
    /// <summary>
    /// Hats, jackets, trousers, gloves and boots as objects: what lies on the ground and what the equipment screen pictures.
    /// Millimetres, +Z from hem to collar, +Y on the front of the garment.
    /// </summary>
    internal static class ClothingArt
    {
        private static readonly Dictionary<(string, ArmorSlot), Mesh> Meshes = new();

        internal static Mesh For(ArmorPiece piece)
        {
            var key = (piece.Set.Id, piece.Slot);
            if (Meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var (main, shade, trim) = Cloth(piece.Set);
            var form = new TravelGear.Form();
            if (piece.Slot == ArmorSlot.Head) Hat(form, piece.Set, main, shade, trim);
            else if (piece.Slot == ArmorSlot.Body) Jacket(form, main, shade, trim);
            else if (piece.Slot == ArmorSlot.Hands) Gloves(form, piece.Set, main, shade, trim);
            else if (piece.Slot == ArmorSlot.Feet) Boots(form, piece.Set, main, shade, trim);
            else Trousers(form, main, shade, trim);
            return Meshes[key] = form.Build(piece.Set.PieceNames[(int)piece.Slot]);
        }

        // Alpha below 0.3 keeps the gear shader on leather and cloth; above it, polished metal.
        private static (Color main, Color shade, Color trim) Cloth(ArmorSetDefinition set)
        {
            var alpha = (byte)(set.IsMetal ? 225 : 18);
            Color C(byte r, byte g, byte b) => new Color32(r, g, b, alpha);
            switch (set.Id)
            {
                case "velha": return (C(176, 160, 132), C(122, 106, 88), C(98, 80, 66));
                case "basico": return (C(72, 124, 84), C(44, 84, 66), C(222, 184, 112));
                case "vaqueiro": return (C(168, 96, 50), C(112, 58, 34), C(234, 196, 132));
                case "furtivo": return (C(60, 62, 92), C(38, 38, 62), C(126, 206, 200));
                case "frio": return (C(224, 218, 206), C(150, 160, 180), C(196, 84, 60));
                case "deserto": return (C(220, 178, 104), C(168, 116, 62), C(60, 144, 152));
                case "fogo": return (C(150, 62, 48), C(92, 38, 42), C(250, 176, 70));
                case "nado": return (C(60, 134, 176), C(36, 84, 128), C(214, 232, 226));
                case "ancestral": return (C(92, 96, 122), C(58, 60, 84), C(96, 240, 240));
                default: return (C(134, 126, 88), C(90, 82, 60), C(220, 130, 70));
            }
        }

        private static void Hat(TravelGear.Form b, ArmorSetDefinition set, Color main, Color shade, Color trim)
        {
            if (set.Id == "vaqueiro")
            {
                // The round crown and short turned-up brim of the cowhand's hat, with its chin cord.
                b.Loft(24, new Ring(6, 92, 104, shade), new Ring(0, 132, 142, shade), new Ring(16, 166, 176, shade),
                    new Ring(22, 167, 177, trim), new Ring(26, 163, 173, main), new Ring(12, 130, 140, main),
                    new Ring(14, 98, 110, main), new Ring(62, 94, 106, main), new Ring(96, 80, 91, main),
                    new Ring(116, 52, 60, main), new Ring(124, 6, 7, main));
                b.Band(26, 101, 113, 15, shade, 24);
                b.Band(36, 100, 112, 4, trim, 24);
                b.Sweep(new Vector3(0, 112, 34), Quaternion.Euler(-90f, 0f, 0f), 5, new Ring(0, 19, 19, trim), new Ring(5, 15, 15, trim));
                for (var side = -1; side <= 1; side += 2)
                    b.Rod(new Vector3(98 * side, 0, 16), new Vector3(70 * side, 20, -74), 4f, 3f, trim);
                return;
            }

            if (set.IsMetal)
            {
                b.Loft(20, new Ring(-30, 96, 108, shade), new Ring(30, 102, 114, main), new Ring(84, 92, 103, main),
                    new Ring(124, 60, 68, main), new Ring(140, 5, 5, trim));
                b.Band(-22, 104, 116, 18, trim, 20);
                b.Rod(new Vector3(0, 116, -20), new Vector3(0, 108, 86), 9f, 5f, trim, 8);
                b.Rod(new Vector3(0, 0, 132), new Vector3(0, -10, 176), 8f, 2f, trim, 8);
                return;
            }

            // A hood or cap: soft crown falling to a point behind, with a bound edge.
            b.Loft(20, new Ring(0, 98, 110, shade), new Ring(40, 102, 116, main), new Ring(88, 90, 104, main, 0, -14),
                new Ring(122, 60, 74, main, 0, -44), new Ring(140, 30, 34, main, 0, -92), new Ring(136, 5, 5, shade, 0, -124));
            b.Band(8, 104, 116, 18, trim, 20);
        }

        private static void Jacket(TravelGear.Form b, Color main, Color shade, Color trim)
        {
            b.Loft(22, new Ring(0, 178, 96, shade), new Ring(26, 180, 98, main), new Ring(150, 158, 88, main),
                new Ring(250, 166, 92, main), new Ring(350, 182, 92, main), new Ring(410, 160, 80, main),
                new Ring(446, 96, 62, shade), new Ring(450, 68, 46, shade));
            b.Band(6, 182, 100, 14, trim, 22);
            b.Band(150, 163, 93, 24, shade, 22);
            b.Sweep(new Vector3(0, 88, 150), Quaternion.Euler(-90f, 0f, 0f), 4, new Ring(0, 24, 20, trim), new Ring(10, 18, 15, trim));
            // Collar, front opening and lacing.
            b.Loft(16, new Ring(430, 92, 62, trim), new Ring(474, 82, 58, main), new Ring(472, 66, 44, shade), new Ring(440, 60, 40, shade));
            b.Rod(new Vector3(0, 93, 174), new Vector3(0, 66, 442), 6f, 5f, shade);
            for (var i = 0; i < 5; i++)
            {
                var z = 206f + i * 44f;
                var y = Mathf.Lerp(94f, 84f, i / 4f);
                b.Rod(new Vector3(-24, y, z), new Vector3(24, y, z + 14), 3.4f, 3.4f, trim);
            }

            for (var side = -1; side <= 1; side += 2)
            {
                var shoulder = new Vector3(138 * side, 0, 378);
                var cuff = new Vector3(262 * side, 14, 176);
                b.Rod(shoulder, cuff, 62f, 46f, main, 14);
                var axis = (cuff - shoulder).normalized;
                b.Rod(cuff - axis * 34f, cuff + axis * 8f, 52f, 54f, trim, 14);
                b.Rod(cuff + axis * 8f, cuff + axis * 9f, 42f, 42f, shade, 14);
                b.Rod(new Vector3(104 * side, 66, 396), new Vector3(168 * side, 40, 356), 26f, 20f, shade, 8);
            }
        }

        private static void Trousers(TravelGear.Form b, Color main, Color shade, Color trim)
        {
            b.Loft(20, new Ring(372, 128, 78, main), new Ring(440, 146, 90, main), new Ring(520, 134, 82, main), new Ring(524, 112, 64, shade));
            b.Band(506, 140, 88, 26, shade, 20);
            b.Sweep(new Vector3(0, 84, 506), Quaternion.Euler(-90f, 0f, 0f), 4, new Ring(0, 24, 20, trim), new Ring(8, 18, 15, trim));
            for (var side = -1; side <= 1; side += 2)
            {
                var hip = new Vector3(66 * side, 0, 430);
                var knee = new Vector3(78 * side, 8, 226);
                var foot = new Vector3(86 * side, 0, 12);
                b.Rod(hip, knee, 78f, 62f, main, 14);
                b.Rod(knee + Vector3.forward * 14f, foot, 63f, 52f, main, 14);
                b.Rod(foot + Vector3.forward * 34f, foot, 57f, 59f, trim, 14);
                // Knee guard and the laced outer seam.
                b.Sweep(knee + new Vector3(0, 48, 0), Quaternion.Euler(-90f, 0f, 0f), 8, new Ring(0, 44, 56, shade), new Ring(16, 34, 44, shade), new Ring(22, 8, 10, trim));
                for (var i = 0; i < 6; i++)
                {
                    var t = Vector3.Lerp(hip, foot, 0.12f + i * 0.13f);
                    var r = Mathf.Lerp(76f, 54f, 0.12f + i * 0.13f);
                    b.Rod(t + new Vector3(side * r, -14, 0), t + new Vector3(side * r, 16, 8), 3f, 3f, trim);
                }
            }
        }

        /// <summary>A pair side by side, backs up, fingers away from the cuffs.</summary>
        private static void Gloves(TravelGear.Form b, ArmorSetDefinition set, Color main, Color shade, Color trim)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                var turn = Quaternion.Euler(0f, 9f * side, 0f);
                var at = new Vector3(74f * side, side * 3f, 0f);
                Vector3 P(float x, float y, float z) => at + turn * new Vector3(x * side, y, z);
                // The cuff opens over the sleeve; the hand is flat and widest at the knuckles.
                b.Sweep(at, turn, 18, new Ring(-104, 50, 40, shade), new Ring(-98, 58, 46, main), new Ring(-40, 44, 32, main),
                    new Ring(-8, 34, 24, main), new Ring(20, 40, 24, main), new Ring(66, 48, 23, main), new Ring(92, 45, 19, main), new Ring(100, 34, 12, shade));
                b.Hoop(P(0, 0, -98), turn, 18, 56f, 44f, (-9f, 4f, trim), (9f, 1f, trim), (9f, -4f, shade), (-9f, -4f, shade));
                b.Hoop(P(0, 0, -10), turn, 18, 35f, 25f, (-9f, 3f, trim), (9f, 3f, trim), (9f, -3f, shade), (-9f, -3f, shade));
                float[] reach = { 162f, 178f, 172f, 150f };
                for (var i = 0; i < 4; i++)
                {
                    var x = -34f + i * 22.5f;
                    var bend = P(x * 1.06f, 6f, Mathf.Lerp(94f, reach[i], 0.55f));
                    b.Rod(P(x, 4f, 82f), bend, 12.5f, 12f, main, 10);
                    b.Rod(bend, P(x * 1.12f, 0f, reach[i]), 12f, 9f, main, 10);
                }

                var thumb = P(-62f, -2f, 62f);
                b.Rod(P(-30f, -2f, 18f), thumb, 16f, 13.5f, main, 10);
                b.Rod(thumb, P(-66f, -4f, 98f), 13.5f, 9f, main, 10);
                if (set.IsMetal)
                {
                    // Plates over the back of the hand and the knuckles.
                    b.Sweep(P(0, 20f, 42f), turn * Quaternion.Euler(-90f, 0f, 0f), 6, new Ring(0, 38, 40, trim), new Ring(9, 30, 32, main), new Ring(12, 6, 8, trim));
                    for (var i = 0; i < 4; i++)
                        b.Sweep(P(-34f + i * 22.5f, 14f, 94f), turn * Quaternion.Euler(-90f, 0f, 0f), 8, new Ring(0, 12, 14, trim), new Ring(8, 5, 6, trim));
                    continue;
                }

                // Three seams on the back of the hand and the strap that closes the wrist.
                for (var i = -1; i <= 1; i++) b.Rod(P(i * 15f, 24f, 14f), P(i * 21f, 22f, 78f), 2.6f, 2.2f, trim);
                b.Sweep(P(0, 26f, -10f), turn * Quaternion.Euler(-90f, 0f, 0f), 4, new Ring(0, 13, 13, trim), new Ring(5, 9, 9, trim));
            }
        }

        /// <summary>A pair standing on its soles, toes to the front and a little to one side.</summary>
        private static void Boots(TravelGear.Form b, ArmorSetDefinition set, Color main, Color shade, Color trim)
        {
            // Along the foot: heel to toe, the height up.
            var along = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            for (var side = -1; side <= 1; side += 2)
            {
                var turn = Quaternion.Euler(0f, 0f, -34f + 7f * -side);
                var at = Quaternion.Euler(0f, 0f, -34f) * new Vector3(74f * side, 0f, 0f);
                Vector3 P(float x, float y, float z) => at + turn * new Vector3(x * side, y, z);
                b.Sweep(at, turn, 18, new Ring(56, 40, 48, main), new Ring(96, 42, 46, main), new Ring(150, 47, 50, main),
                    new Ring(220, 56, 58, main), new Ring(262, 58, 60, main), new Ring(263, 50, 52, shade));
                b.Hoop(P(0, 0, 246), turn, 18, 58f, 60f, (-22f, 2f, trim), (18f, 6f, trim), (18f, -5f, shade), (-22f, -5f, shade));
                b.Sweep(at, turn * along, 16, new Ring(-54, 24, 22, main, 0, 42), new Ring(-44, 36, 36, main, 0, 46), new Ring(0, 42, 44, main, 0, 50),
                    new Ring(50, 43, 38, main, 0, 46), new Ring(110, 46, 28, main, 0, 36), new Ring(150, 40, 22, main, 0, 31), new Ring(172, 20, 13, shade, 0, 27));
                // The sole, thicker under the heel, with its welt.
                b.Sweep(at, turn * along, 16, new Ring(-60, 26, 7, shade, 0, 9), new Ring(-46, 41, 9, shade, 0, 9), new Ring(56, 45, 8, shade, 0, 9),
                    new Ring(118, 50, 8, shade, 0, 9), new Ring(162, 40, 7, shade, 0, 9), new Ring(182, 18, 5, shade, 0, 9));
                b.Hoop(P(0, 0, 84), turn * Quaternion.Euler(16f, 0f, 0f), 18, 42f, 50f, (-9f, 5f, trim), (9f, 5f, trim), (9f, -2f, shade), (-9f, -2f, shade));
                if (set.IsMetal)
                {
                    for (var i = 0; i < 3; i++)
                        b.Sweep(P(0, 52f + i * 38f, 74f - i * 15f), turn * Quaternion.Euler(-28f, 0f, 0f), 12, new Ring(-3, 42, 26, trim), new Ring(5, 36, 20, main), new Ring(8, 10, 6, trim));
                    continue;
                }

                for (var i = 0; i < 4; i++)
                {
                    var z = 118f + i * 28f;
                    var y = 48f + i * 3.4f;
                    b.Rod(P(-19f, y, z), P(19f, y, z + 10f), 3f, 3f, trim);
                }
            }
        }

        /// <summary>The garment laid on the ground, under a root at the point of contact.</summary>
        internal static void Lay(Transform parent, ArmorPiece piece)
        {
            var hat = piece.Slot == ArmorSlot.Head;
            var boots = piece.Slot == ArmorSlot.Feet;
            var cloth = new GameObject(piece.Name).transform;
            cloth.SetParent(parent, false);
            if (KayaBody.LayOut(cloth, piece))
            {
                // The very thing he will wear: clothes flat on their back, a hat on its brim (its chin cord goes in the grass), boots standing.
                cloth.localRotation = Quaternion.Euler(0f, 37f, 0f) * (hat ? Quaternion.Euler(-82f, 0f, 0f) : boots ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity);
                if (!hat && !boots) cloth.localScale = new Vector3(1f, 0.55f, 1f);
                var bounds = cloth.GetComponentInChildren<MeshRenderer>().bounds;
                var floor = hat ? bounds.max.y - 0.135f : bounds.min.y + 0.004f;
                // Only the mesh moves: whoever picks it up reaches for the cloth's own place and carries it from there.
                cloth.GetChild(0).position += parent.position - new Vector3(bounds.center.x, floor, bounds.center.z);
                return;
            }

            Object.DestroyImmediate(cloth.gameObject);
            if (boots)
            {
                // Boots stand where they were left.
                TravelGear.Piece(piece.Name, parent, Vector3.zero, Quaternion.Euler(0f, 37f, 0f) * Quaternion.Euler(-90f, 0f, 0f)).sharedMesh = For(piece);
                return;
            }

            var body = TravelGear.Piece(piece.Name, parent, Vector3.up * (hat ? 0.01f : 0.06f),
                Quaternion.Euler(0f, 37f, 0f) * (hat ? Quaternion.Euler(-82f, 0f, 0f) : Quaternion.identity));
            body.sharedMesh = For(piece);
            // Empty clothes lie flat.
            body.transform.localScale = hat ? Vector3.one * 1.25f : new Vector3(1f, 0.6f, 1f);
        }
    }

    /// <summary>A thin light over an item with attributes, in the colour of its rarity.</summary>
    public sealed class LootBeam : MonoBehaviour
    {
        private LineRenderer _line;
        private Color _color;
        private float _height, _born;

        public static Color ColorOf(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return new Color32(120, 190, 255, 255);
                case ItemRarity.Rare: return new Color32(255, 220, 96, 255);
                case ItemRarity.Unique: return new Color32(255, 136, 56, 255);
                default: return new Color32(232, 228, 214, 255);
            }
        }

        internal static void Attach(Transform item, ItemRarity rarity)
        {
            var beam = new GameObject("Brilho do item").AddComponent<LootBeam>();
            beam.transform.SetParent(item, false);
            beam._color = ColorOf(rarity);
            beam._height = 1.1f + 0.5f * (int)rarity;
            beam._born = Time.time;
            var line = beam._line = beam.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = Palette.Glow(Color.white);
            line.useWorldSpace = true;
            line.positionCount = 3;
            line.numCapVertices = 2;
            line.startWidth = 0.09f;
            line.endWidth = 0.02f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            beam.LateUpdate();
        }

        private void LateUpdate()
        {
            var rise = Mathf.SmoothStep(0f, 1f, (Time.time - _born) / 0.5f);
            var at = transform.position;
            for (var i = 0; i < 3; i++) _line.SetPosition(i, at + Vector3.up * (0.04f + _height * rise * i * 0.5f));
            var c = _color;
            c.a = 0.62f + 0.14f * Mathf.Sin(Time.time * 3.1f);
            _line.startColor = c;
            c.a = 0f;
            _line.endColor = c;
        }
    }

    /// <summary>A piece of clothing with its own attributes, lying in the world.</summary>
    public sealed class ArmorPickup : Interactable
    {
        public ArmorPiece Piece;
        public bool Taken { get; private set; }

        public override string Prompt => Piece == null ? "" : $"Pegar {Piece.Name}";

        public static ArmorPickup Spawn(ArmorPiece piece, Vector3 position)
        {
            var go = new GameObject("Roupa: " + piece.Name);
            if (Physics.Raycast(position + Vector3.up, Vector3.down, out var ground, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !(ground.collider is CharacterController)) position.y = ground.point.y;
            go.transform.position = position;
            ClothingArt.Lay(go.transform, piece);
            LootBeam.Attach(go.transform, piece.Rarity);
            var pickup = go.AddComponent<ArmorPickup>();
            pickup.Piece = piece;
            pickup.Range = 2.4f;
            return pickup;
        }

        public override void Interact(Player.PlayerCharacter player)
        {
            if (Taken || Piece == null) return;
            Taken = true;
            enabled = false;
            player.GiveArmor(Piece, wear: player.Worn(Piece.Slot) == null);
            var beam = GetComponentInChildren<LootBeam>();
            if (beam != null) Destroy(beam.gameObject);
            PickupFlight.Lift(transform, player, true, false);
        }
    }
}
