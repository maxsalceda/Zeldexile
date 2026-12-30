using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>
    /// The bronze pieces of the HUD, painted by Tools/HUD/pintar.sh. Places and sizes are in points of a screen of 1080 lines,
    /// the same ones of Tools/HUD/bronze.html: who changes one changes the other.
    /// </summary>
    internal sealed class BronzeSheet
    {
        private const float Wide = 1024f, High = 512f;
        /// <summary>Units of the HUD in one point of the painting.</summary>
        internal const float Unit = 900f / 1080f;

        internal static readonly Rect Dial = new Rect(0, 0, 288, 288), Way = new Rect(292, 0, 104, 196),
            Sight = new Rect(400, 0, 136, 136), Hero = new Rect(400, 140, 40, 40), Heat = new Rect(444, 140, 24, 24),
            Sun = new Rect(472, 140, 32, 32), Moon = new Rect(504, 140, 32, 32),
            Socket = new Rect(544, 0, 72, 72), Ring = new Rect(620, 0, 72, 72), Wedge = new Rect(696, 0, 72, 72), Sliver = new Rect(772, 0, 72, 72),
            Breath = new Rect(0, 300, 308, 52), AirLeft = new Rect(270, 356, 10, 8), AirRight = new Rect(284, 356, 10, 8),
            LifeFrame = new Rect(0, 384, 424, 36), ThinFrame = new Rect(0, 424, 220, 30),
            Shade = new Rect(640, 350, 256, 150),
            Shaft = new Rect(930, 114, 32, 32);

        /// <summary>The nights to the Blood Moon: 0 gone, 1 this one, 2 to come, 3 the red one.</summary>
        internal static Rect Phase(int i) => new Rect(800 + i * 24, 114, 24, 24);
        private const string Letters = "0123456789:°C−";
        private static readonly float[] Advances = { 15.5f, 15.5f, 15.5f, 15.5f, 15.5f, 15.5f, 15.5f, 15.5f, 15.5f, 15.5f, 8.62f, 12.5f, 22.38f, 24.12f };

        private readonly Texture2D _sheet = Resources.Load<Texture2D>("UI/bronze");

        /// <summary>Draws a piece of the sheet over <paramref name="r"/>, in units of the HUD.</summary>
        internal void Draw(Rect piece, Rect r, Color tint)
        {
            if (_sheet == null || tint.a <= 0f) return;
            var prior = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, _sheet,
                new Rect(piece.x / Wide, 1f - piece.yMax / High, piece.width / Wide, piece.height / High));
            GUI.color = prior;
        }

        /// <summary>A piece in its own size, by its middle.</summary>
        internal void Centred(Rect piece, float x, float y, Color tint, float size = 1f)
        {
            float w = piece.width * Unit * size, h = piece.height * Unit * size;
            Draw(piece, new Rect(x - w * 0.5f, y - h * 0.5f, w, h), tint);
        }

        internal static float Measure(string text, float size)
        {
            float w = 0f;
            foreach (var c in text)
            {
                int i = Letters.IndexOf(c);
                w += i < 0 ? 7f : Advances[i];
            }
            return w * size * Unit;
        }

        /// <summary>Numbers of a clock and of a thermometer, standing on <paramref name="y"/>.</summary>
        internal void Write(string text, float x, float y, float size, Color tint)
        {
            float k = size * Unit;
            foreach (var c in text)
            {
                int i = Letters.IndexOf(c);
                if (i >= 0) Draw(new Rect(544 + i * 34, 280, 34, 42), new Rect(x - 6f * k, y - 30f * k, 34f * k, 42f * k), tint);
                x += (i < 0 ? 7f : Advances[i]) * k;
            }
        }
    }
}
