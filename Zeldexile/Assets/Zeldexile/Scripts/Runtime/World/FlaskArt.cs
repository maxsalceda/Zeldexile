using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Ring = Zeldexile.Characters.TravelGear.Ring;

namespace Zeldexile.World
{
    /// <summary>
    /// Flasks as objects: what lies on the ground and what the inventory pictures. Millimetres, standing on Z = 0 with the
    /// mouth up; +Y is the front.
    /// </summary>
    internal static class FlaskArt
    {
        private static readonly Dictionary<string, Mesh> Meshes = new();

        private static Color C(byte r, byte g, byte b, byte polish = 24) => new Color32(r, g, b, polish);
        private static readonly Color Brass = C(214, 164, 84, 235), Bronze = C(140, 94, 48, 225);
        private static readonly Color Cork = C(196, 146, 92), Hole = C(72, 46, 36), Glass = C(196, 224, 222, 150), Shine = C(246, 252, 250, 150);
        private static readonly Color Rope = C(186, 142, 84), Straw = C(214, 176, 100), StrawDark = C(150, 108, 58);

        /// <summary>The colour of what is inside, on the model, on the bar and in the inventory.</summary>
        internal static Color Liquid(FlaskDefinition flask)
        {
            switch (flask.Id)
            {
                case "frasco_vida": return new Color32(232, 58, 68, 255);
                case "frasco_mana": return new Color32(66, 134, 244, 255);
                case "cabaca_mel": return new Color32(248, 164, 44, 255);
                case "cabaca_jenipapo": return new Color32(92, 88, 226, 255);
                case "garrafada_raizes": return new Color32(186, 58, 34, 255);
                case "garrafada_luar": return new Color32(164, 208, 250, 255);
                default: return new Color32(196, 84, 200, 255);
            }
        }

        internal static string Key(FlaskItem flask) => flask.Traits?.Unique != null ? flask.Traits.Unique.Id : flask.Definition.Id;

        internal static Mesh For(FlaskItem flask)
        {
            var key = Key(flask);
            if (Meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var form = new TravelGear.Form();
            var juice = Liquid(flask.Definition);
            juice.a = 0.55f;
            if (flask.Definition.Shape == FlaskShape.Gourd) Gourd(form, juice);
            else if (flask.Definition.Shape == FlaskShape.Tall) Tall(form, juice);
            else Round(form, juice, flask.Traits?.Unique != null);
            return Meshes[key] = form.Build(flask.Definition.Name);
        }

        private static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>A ball of glass on a brass foot, filled to the shoulder. The one the saci lives in wears his red cap.</summary>
        private static void Round(TravelGear.Form b, Color juice, bool saci)
        {
            const float middle = 78f, radius = 62f, level = 108f;
            b.Loft(28, new Ring(0, 36, 36, Bronze), new Ring(4, 40, 40, Brass), new Ring(12, 34, 34, Brass), new Ring(22, 28, 28, Bronze));
            var belly = new List<Ring>();
            for (var i = 1; i < 16; i++)
            {
                var turn = Mathf.Lerp(-72f, 74f, i / 15f) * Mathf.Deg2Rad;
                var z = middle + radius * Mathf.Sin(turn);
                var r = radius * Mathf.Cos(turn);
                if (belly.Count > 0 && belly[belly.Count - 1].Center.z < level && z >= level)
                {
                    // The line of the liquid is a sharp change of colour.
                    var edge = Mathf.Sqrt(radius * radius - (level - middle) * (level - middle));
                    belly.Add(new Ring(level - 0.2f, edge, edge, Color.Lerp(juice, Color.white, 0.35f)));
                    belly.Add(new Ring(level, edge, edge, Glass));
                }
                belly.Add(new Ring(z, r, r, z < level ? Dim(juice, Mathf.Lerp(0.62f, 1.06f, Mathf.InverseLerp(20f, 90f, z))) : Glass));
            }
            b.Loft(28, belly.ToArray());
            Highlight(b, new Vector3(-27f, 53f, 92f), Quaternion.Euler(-68f, 0f, 24f), 7f, 17f);
            Highlight(b, new Vector3(-33f, 51f, 66f), Quaternion.Euler(-80f, 0f, 30f), 3.4f, 4.4f);
            // Neck, collar and lip.
            b.Loft(20, new Ring(132, 22, 22, Glass), new Ring(140, 18, 18, Glass), new Ring(172, 17, 17, Glass));
            b.Hoop(new Vector3(0, 0, 141), Quaternion.identity, 20, 18f, 18f, (-7f, 3f, Bronze), (-4f, 8f, Brass), (4f, 8f, Brass), (7f, 3f, Bronze));
            b.Hoop(new Vector3(0, 0, 172), Quaternion.identity, 20, 15f, 15f, (-6f, 4f, Bronze), (-3f, 9f, Brass), (3f, 9f, Brass), (6f, 4f, Bronze));
            b.Sweep(new Vector3(0, 27, 141), Quaternion.Euler(-90f, 0f, 0f), 4, new Ring(-2, 9, 9, Brass), new Ring(3, 7, 7, Brass), new Ring(5, 3, 3, Color.Lerp(juice, Color.white, 0.3f)));
            b.Loft(16, new Ring(168, 13, 13, Cork), new Ring(192, 15, 15, Cork), new Ring(197, 12, 12, Dim(Cork, 0.86f)));
            if (!saci) return;
            // The cross scratched on the cork keeps him in; the cap is what he would give anything to have back.
            var red = C(214, 40, 38);
            var dark = C(140, 22, 30);
            b.Hoop(new Vector3(0, 0, 190), Quaternion.Euler(8f, 0f, 0f), 18, 17f, 17f, (-6f, 1f, dark), (-4f, 5f, red), (5f, 4f, red), (7f, -1f, dark));
            b.Loft(18, new Ring(194, 18, 18, red), new Ring(212, 17, 17, red, 4, 0), new Ring(228, 12, 12, red, 12, 0), new Ring(236, 7, 7, red, 23, 0), new Ring(233, 5, 5, dark, 33, 0));
            b.Rod(new Vector3(-10, 19, 180), new Vector3(10, 19, 180), 1.8f, 1.8f, Hole);
            b.Rod(new Vector3(0, 19, 172), new Vector3(0, 19, 187), 1.8f, 1.8f, Hole);
        }

        /// <summary>A long bottle in a woven straw jacket, corked and sealed with wax, with the root it steeps tied to the neck.</summary>
        private static void Tall(TravelGear.Form b, Color juice)
        {
            b.Loft(24, new Ring(0, 36, 36, StrawDark), new Ring(5, 41, 41, StrawDark), new Ring(96, 41, 41, StrawDark), new Ring(99, 37, 37, StrawDark));
            for (var i = 0; i < 9; i++) b.Band(9f + i * 10.4f, 44f, 44f, 9.4f, i % 3 == 1 ? Dim(Straw, 0.84f) : Straw, 24, i % 2 == 0 ? 1.6f : -1.6f);
            for (var i = 0; i < 8; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, i * 45f + 22.5f);
                b.Rod(turn * new Vector3(0, 44.5f, 6), turn * new Vector3(0, 44.5f, 98), 3.4f, 3.4f, Dim(Straw, 1.06f), 6);
            }
            b.Loft(24, new Ring(96, 38, 38, Dim(juice, 0.66f)), new Ring(120, 39, 39, Dim(juice, 0.86f)), new Ring(154, 38, 38, juice), new Ring(166, 35, 35, Color.Lerp(juice, Color.white, 0.12f)),
                new Ring(176, 29, 29, Color.Lerp(juice, Color.white, 0.32f)), new Ring(176.2f, 29, 29, Glass), new Ring(188, 19, 19, Glass), new Ring(200, 15, 15, Glass), new Ring(228, 14, 14, Glass));
            Highlight(b, new Vector3(-17f, 36f, 138f), Quaternion.Euler(-90f, 0f, 26f), 4.6f, 20f);
            b.Hoop(new Vector3(0, 0, 199), Quaternion.identity, 16, 15f, 15f, (-6f, 1f, Rope), (-4f, 5f, Rope), (4f, 5f, Rope), (6f, 1f, Rope));
            // The tied root hangs over the shoulder.
            var root = C(128, 84, 54);
            b.Rod(new Vector3(6, 20, 200), new Vector3(16, 38, 176), 4.6f, 5.6f, root, 7);
            b.Rod(new Vector3(16, 38, 177), new Vector3(24, 45, 138), 5.6f, 2.6f, root, 7);
            b.Rod(new Vector3(17, 40, 168), new Vector3(6, 45, 142), 3.6f, 1.6f, root, 6);
            var wax = Dim(juice, 0.74f);
            wax.a = 0.2f;
            b.Loft(16, new Ring(218, 17, 17, wax), new Ring(224, 19, 19, wax), new Ring(246, 17, 17, wax), new Ring(252, 12, 12, wax));
            b.Rod(new Vector3(-4, 17, 226), new Vector3(-5, 16.5f, 209), 4f, 5f, wax, 8);
            b.Rod(new Vector3(8, 15, 226), new Vector3(8.5f, 14.5f, 214), 3.4f, 4.2f, wax, 8);
        }

        /// <summary>A dried gourd, burnt with a zigzag and painted at the waist with the colour of what it carries.</summary>
        private static void Gourd(TravelGear.Form b, Color juice)
        {
            Color shell = C(206, 138, 70, 92), deep = C(150, 88, 44, 92), burnt = C(84, 44, 32);
            var paint = juice;
            paint.a = 0.2f;
            b.Loft(28, TravelGear.Curve(4, new Ring(0, 22, 22, deep), new Ring(6, 40, 40, deep), new Ring(30, 60, 60, shell), new Ring(58, 65, 65, shell), new Ring(88, 54, 54, shell),
                new Ring(112, 34, 34, deep), new Ring(130, 34, 34, shell), new Ring(152, 41, 41, shell), new Ring(174, 33, 33, shell), new Ring(190, 19, 19, deep), new Ring(202, 15, 15, deep)));
            b.Band(60f, 66.4f, 66.4f, 24f, paint, 28);
            b.Band(46f, 65.6f, 65.6f, 3.6f, burnt, 28);
            b.Band(74f, 63.4f, 63.4f, 3.6f, burnt, 28);
            for (var i = 0; i < 12; i++)
            {
                var one = Quaternion.Euler(0f, 0f, i * 30f) * new Vector3(0f, 67f, 50.5f);
                var top = Quaternion.Euler(0f, 0f, i * 30f + 15f) * new Vector3(0f, 66.4f, 69.5f);
                var two = Quaternion.Euler(0f, 0f, i * 30f + 30f) * new Vector3(0f, 67f, 50.5f);
                b.Rod(one, top, 2.4f, 2.4f, burnt, 6);
                b.Rod(top, two, 2.4f, 2.4f, burnt, 6);
            }
            Highlight(b, new Vector3(-28f, 45f, 90f), Quaternion.Euler(-55f, 0f, 30f), 5.5f, 9f);
            Highlight(b, new Vector3(-16f, 36f, 158f), Quaternion.Euler(-72f, 0f, 24f), 4f, 8f);
            // The cord at the waist, its knot and two beads.
            b.Hoop(new Vector3(0, 0, 117), Quaternion.identity, 20, 33f, 33f, (-7f, 1f, Rope), (-5f, 5f, Rope), (-1f, 6f, Rope), (0f, 4f, Dim(Rope, 0.7f)), (1f, 6f, Rope), (5f, 5f, Rope), (7f, 1f, Rope));
            foreach (var side in new[] { -1f, 1f })
            {
                b.Rod(new Vector3(4f * side, 40f, 117f), new Vector3(15f * side, 57f, 96f), 2.8f, 2.8f, Rope, 6);
                b.Sweep(new Vector3(17f * side, 60f, 90f), Quaternion.identity, 10, new Ring(-8, 3, 3, paint), new Ring(-3, 7.6f, 7.6f, paint), new Ring(3, 7.6f, 7.6f, paint), new Ring(8, 3, 3, paint));
            }
            b.Loft(14, new Ring(196, 13, 13, Hole), new Ring(204, 17, 17, Dim(Cork, 0.8f)), new Ring(216, 18, 18, Cork), new Ring(224, 13, 13, Cork), new Ring(228, 5, 5, Dim(Cork, 0.9f)));
        }

        /// <summary>A patch of window light, almost flush with the glass.</summary>
        private static void Highlight(TravelGear.Form b, Vector3 at, Quaternion turn, float wide, float tall)
        {
            var line = b.Line;
            b.Line = 0f;
            b.Sweep(at, turn, 12, new Ring(-2.4f, wide, tall, Shine), new Ring(1.2f, wide * 0.92f, tall * 0.92f, Shine), new Ring(2f, wide * 0.4f, tall * 0.4f, Shine));
            b.Line = line;
        }
    }

    /// <summary>A flask standing in the world, waiting for the hand.</summary>
    public sealed class FlaskPickup : Interactable
    {
        public FlaskItem Flask;
        public bool Taken { get; private set; }

        public override string Prompt => Flask == null ? "" : $"Pegar {Flask.Name}";

        public static FlaskPickup Spawn(FlaskItem flask, Vector3 position)
        {
            var go = new GameObject("Frasco: " + flask.Name);
            if (Physics.Raycast(position + Vector3.up, Vector3.down, out var ground, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !(ground.collider is CharacterController)) position.y = ground.point.y;
            go.transform.position = position;
            // A little larger than life, or the grass would hide it.
            var art = TravelGear.Piece(flask.Name, go.transform, Vector3.zero, Quaternion.Euler(0f, 24f, 0f) * Quaternion.Euler(-90f, 0f, 0f));
            art.sharedMesh = FlaskArt.For(flask);
            art.transform.localScale = Vector3.one * 1.3f;
            LootBeam.Attach(go.transform, flask.Rarity);
            var pickup = go.AddComponent<FlaskPickup>();
            pickup.Flask = flask;
            pickup.Range = 2.4f;
            return pickup;
        }

        public override void Interact(Player.PlayerCharacter player)
        {
            if (Taken || Flask == null) return;
            if (!player.GiveFlask(Flask)) return;
            Taken = true;
            enabled = false;
            var beam = GetComponentInChildren<LootBeam>();
            if (beam != null) Destroy(beam.gameObject);
            PickupFlight.Lift(transform, player, true, false);
        }
    }
}
