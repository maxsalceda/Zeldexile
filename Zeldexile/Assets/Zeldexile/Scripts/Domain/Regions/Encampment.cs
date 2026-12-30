using System;

namespace Zeldexile.Domain.Regions
{
    /// <summary>The camp where the journey begins. Every piece stands at metres to the east and to the north of the fire;
    /// what belongs to a piece is told in metres to its right and to its front.</summary>
    public static class Encampment
    {
        /// <summary>The fire in the middle of it, in region metres.</summary>
        public const float U = 510f, V = 122f;
        public const string Name = "Pouso da Lua Mansa";

        public readonly struct Piece
        {
            public readonly float East, North, Yaw;

            public Piece(float east, float north, float yaw)
            {
                East = east;
                North = north;
                Yaw = yaw;
            }

            /// <summary>A point of the piece, in region metres, and the bearing of a turn told in its own axes.</summary>
            public (float u, float v, float yaw) At(float right, float front, float yaw = 0f)
            {
                var (east, north) = Out(right, front);
                return (U + east, V + north, Yaw + yaw);
            }

            /// <summary>The same point, from the fire.</summary>
            public (float east, float north) Out(float right, float front)
            {
                var a = Yaw * Math.PI / 180.0;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                return (East + right * c + front * s, North - right * s + front * c);
            }
        }

        /// <summary>The great tent of Matinta: its door looks to the fire.</summary>
        public static readonly Piece Witch = new Piece(-8.6f, 6.2f, 122f);
        /// <summary>The hut of Jorge, open to the south.</summary>
        public static readonly Piece Forge = new Piece(0.6f, 12.9f, 180f);
        /// <summary>The wagon of Carmem: the open side looks to the road and to the fire.</summary>
        public static readonly Piece Wagon = new Piece(8.9f, 9.0f, 204f);
        /// <summary>The stump of Pai Justino, by the fire.</summary>
        public static readonly Piece Stump = new Piece(-3.0f, 2.2f, 152f);
        /// <summary>The fruit of Cosme, where whoever wakes up passes first.</summary>
        public static readonly Piece Fruit = new Piece(-6.1f, -0.7f, 168f);
        /// <summary>Where the old man and the boy sleep, and the tent of the dancer.</summary>
        public static readonly Piece Family = new Piece(-5.6f, 13.4f, 158f), Solo = new Piece(6.6f, 14.6f, 196f);
        /// <summary>The tent of the hero, across the road: whoever leaves it sees the fire.</summary>
        public static readonly Piece Hero = new Piece(4.2f, -10f, -18f);
        /// <summary>The tent of Chiquinha, who braids hair, west of it: open to the road and to the fire.</summary>
        public static readonly Piece Braider = new Piece(-4.2f, -12.8f, 16f);
        /// <summary>In her tent: where she stands to braid, how far before her the braid hangs, and the stool of whoever has the hair done.</summary>
        public static readonly (float right, float front) Braiding = (0.06f, -0.66f), BraidStool = (0.50f, 0.80f);
        /// <summary>Before her tent, in the light: where whoever has the hair done stands to be seen from every side.</summary>
        public static readonly (float right, float front) BraidShow = (0.75f, 4.00f);
        public const float BraidReach = 0.36f, BraidTurn = 64f;
        /// <summary>The corner of Sereno, the dog of the camp: a mat under a low awning that looks to the fire, a bowl, and where his stick waits.</summary>
        public static readonly Piece Den = new Piece(-2.5f, 6.9f, 157f);
        public static readonly (float right, float front) DenStick = (1.55f, 0.55f);
        /// <summary>What his bed answers to: it costs nothing.</summary>
        public const string HeroBed = "tenda_do_heroi", HeroTent = "Sua tenda";

        /// <summary>Paths trodden between them, from the fire: pairs of points and half a width.</summary>
        public static readonly (float e0, float n0, float e1, float n1, float half)[] Trodden =
        {
            (-1.8f, 1.6f, -5.6f, 4.3f, 0.75f), (0.2f, 2.8f, 0.5f, 10.0f, 0.80f), (1.6f, 2.6f, 6.8f, 6.4f, 0.75f), (-5.6f, 4.4f, -4.9f, 10.9f, 0.55f),
            (3.4f, 9.6f, 6.6f, 7.2f, 0.60f), (-4.9f, -2.4f, -1.6f, -0.6f, 1.0f), (0.9f, 9.8f, -4.3f, 10.6f, 0.60f), (3.6f, 10.0f, 6.1f, 12.4f, 0.55f),
            (3.2f, -7.0f, 1.3f, -2.4f, 0.80f), (-3.7f, -11.0f, -2.7f, -7.6f, 0.70f)
        };

        /// <summary>Ground worn bare around the pieces: middle and half sizes along their axes.</summary>
        public static readonly (Piece piece, float right, float front, float halfX, float halfZ)[] Yards =
        {
            (Witch, 0f, 0f, 3.1f, 3.1f), (Witch, 0f, 3.6f, 1.1f, 1.1f), (Forge, 0f, 0.2f, 3.2f, 2.9f), (Wagon, 0f, 1.7f, 1.9f, 1.3f), (Stump, 0.1f, 0.3f, 0.95f, 0.95f),
            (Fruit, 0f, 0.7f, 1.35f, 0.75f), (Family, 0f, 0f, 1.8f, 1.7f), (Solo, 0f, 0f, 1.45f, 1.7f), (Hero, 0f, 0f, 2.5f, 2.6f), (Hero, 0f, 3.0f, 1.3f, 0.9f), (Braider, 0f, 0f, 1.6f, 1.5f), (Braider, 0.2f, 1.8f, 1.5f, 0.7f), (Den, 0f, 0.1f, 0.85f, 0.95f)
        };

        /// <summary>The two lamp posts by the ways in, clear of the wheels of whoever passes.</summary>
        public static readonly Piece[] Lamps = { new Piece(-7.9f, 1.7f, 40f), new Piece(8.9f, 3.9f, -30f) };

        /// <summary>Ceramic jars standing in little groups beside the doors, the wares and the way in, clear of where people walk:
        /// whoever runs into them sees them fall and roll. The model, the place and its size against the usual one.</summary>
        public static readonly (string model, Piece at, float scale)[] Jars =
        {
            // Along the wall of the great tent, inside its ropes.
            Jar("azul", Witch, 1.34f, 3.00f, 20f), Jar("escuro", Witch, 1.87f, 2.74f, 75f), Jar("branco", Witch, 2.33f, 2.33f, 0f),
            Jar("branco", Wagon, -2.70f, 1.50f, 0f), Jar("azul", Wagon, -3.15f, 1.15f, -35f, 0.9f), Jar("laranja", Wagon, -3.10f, 1.82f, 50f, 0.8f),
            Jar("laranja", Hero, -1.75f, 2.85f, 15f), Jar("escuro", Hero, -2.24f, 3.05f, 110f, 0.85f),
            Jar("branco", Family, 1.22f, 2.16f, 0f, 0.95f), Jar("laranja", Family, 1.70f, 2.32f, -20f, 0.9f),
            ("escuro", new Piece(7.95f, 3.10f, 40f), 1f), ("laranja", new Piece(7.40f, 3.45f, -15f), 1f), ("azul", new Piece(7.45f, 2.88f, 65f), 0.88f)
        };

        private static (string, Piece, float) Jar(string model, Piece beside, float right, float front, float yaw, float scale = 1f)
        {
            var (east, north) = beside.Out(right, front);
            return (model, new Piece(east, north, beside.Yaw + yaw), scale);
        }

        /// <summary>The terrace the camp was pitched on, so no floor leans and no rug sinks.</summary>
        private static readonly GroundPad Terrace = new GroundPad(U + 0.4f, V + 5.6f, 0f, 14.6f, 13.2f, 10f, 0f);

        /// <summary>The terrace, and the earth trodden bare under the tent and the forge.</summary>
        internal static readonly GroundPad[] Pads =
        {
            Terrace, Worn(Witch, 2.6f, 2.6f), Worn(Forge, 3.0f, 2.6f), Worn(Hero, 2.6f, 2.8f), Worn(Braider, 1.9f, 1.9f)
        };

        private static GroundPad Worn(Piece piece, float halfX, float halfZ) =>
            new GroundPad(U + piece.East, V + piece.North, piece.Yaw, halfX, halfZ, 2f, 0.7f, float.NaN, Terrace);

        /// <summary>Floors where not a flower grows: a point in region metres and a radius.</summary>
        internal static readonly (float u, float v, float radius)[] Bare =
        {
            Round(Witch, 0f, 0f, 3.6f), Round(Forge, -1.4f, 0f, 2.7f), Round(Forge, 1.4f, 0f, 2.7f), Round(Wagon, -1.2f, 0.9f, 2.1f), Round(Wagon, 1.2f, 0.9f, 2.1f),
            Round(Stump, 0f, 0.2f, 1.3f), Round(Fruit, 0f, 0.2f, 1.7f), Round(Family, 0f, 0f, 2.3f), Round(Solo, 0f, 0f, 2.1f),
            Round(Hero, 0f, 0f, 3.5f), Round(Hero, 0f, 3.2f, 1.7f), Round(Braider, 0f, 0f, 2.5f), Round(Braider, 0.2f, 2.0f, 1.5f), Round(Den, 0f, 0f, 1.7f), (U, V, 2.4f)
        };

        private static (float u, float v, float radius) Round(Piece piece, float right, float front, float radius)
        {
            var (u, v, _) = piece.At(right, front);
            return (u, v, radius);
        }
    }
}
