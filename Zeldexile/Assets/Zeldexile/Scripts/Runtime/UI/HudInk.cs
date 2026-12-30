using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>Artwork for the travelling HUD. A single atlas is painted once, in screen coordinates.</summary>
    internal sealed class HudInk
    {
        internal enum Mark
        {
            Empty, Ruby1, Ruby2, Ruby3, Ruby4, Gold1, Gold2, Gold3, Gold4,
            Seal, Fire, Sword, Shield, Sun, Moon, Cloud, Rain, Storm, Leaf, Dot, Sight, Diamond, Lock
        }

        private const int Width = 1024, Height = 600;
        internal const int Steps = 36;
        private readonly Texture2D _sheet;
        /// <summary>
        /// Texels for each unit the shapes are described in. On screens finer than 1080 lines the HUD is drawn larger than the
        /// sheet, so there it is painted twice as fine.
        /// </summary>
        internal readonly int Fine;
        private readonly float _step, _first;
        private Color32[] _pixels;
        private static readonly Color Ink = new Color32(12, 27, 35, 242);
        private static readonly Color Brass = new Color32(229, 190, 116, 255);
        private int _x, _y;

        internal static int FineFor(int height) => height > 1080 ? 2 : 1;

        internal HudInk(int fine = 1)
        {
            Fine = fine;
            _step = 1f / fine;
            _first = 0.5f * _step - 0.5f;
            _pixels = new Color32[Width * Height * fine * fine];
            Plate(0, 128, 448, 324, 24);
            Plate(450, 128, 572, 130, 18);
            for (int i = 0; i <= 8; i++) Heart(i);
            Symbols();
            Rings();
            _sheet = new Texture2D(Width * fine, Height * fine, TextureFormat.RGBA32, true)
            {
                name = "Insígnias do vale", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            _sheet.SetPixels32(_pixels);
            _sheet.Apply(true, true);
            _pixels = null;
        }

        internal void Dispose() => Object.Destroy(_sheet);

        private void Draw(Rect rect, int x, int y, int w, int h, Color tint)
        {
            var prior = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(rect, _sheet,
                new Rect(x / (float)Width, 1f - (y + h) / (float)Height, w / (float)Width, h / (float)Height));
            GUI.color = prior;
        }

        internal void Badge(Mark mark, Rect r, Color tint) =>
            Draw(r, (int)mark % 16 * 64 + 2, (int)mark / 16 * 64 + 2, 60, 60, tint);

        internal void Panel(Rect r, bool tall = false) =>
            Draw(r, tall ? 0 : 450, 128, tall ? 448 : 572, tall ? 324 : 130, Color.white);

        internal void Card(Rect r, float alpha)
        {
            var tall = r.height > 170f;
            Draw(r, tall ? 0 : 450, 128, tall ? 448 : 572, tall ? 324 : 130, new Color(1f, 1f, 1f, alpha));
        }

        internal void Ring(Rect r, int count, Color tint)
        {
            if (count > 0) Draw(r, 450 + count % 9 * 64, 276 + count / 9 * 64, 60, 60, tint);
        }

        private int Texel(float x, float y) =>
            (Height * Fine - 1 - Mathf.RoundToInt((y + 0.5f) * Fine - 0.5f)) * Width * Fine + Mathf.RoundToInt((x + 0.5f) * Fine - 0.5f);

        private void Put(float x, float y, Color c) => _pixels[Texel(x, y)] = c;

        // Stepped shoulders and a fine inlaid rule. Keep the ink opaque enough
        // to read cream lettering over the sun and snow.
        private void Plate(int x0, int y0, int w, int h, int cut)
        {
            for (float y = _first; y < h - 0.5f; y += _step)
            for (float x = _first; x < w - 0.5f; x += _step)
            {
                float side = Mathf.Min(x, w - 1 - x);
                float end = Mathf.Min(y, h - 1 - y);
                float edge = Mathf.Min(Mathf.Min(side, end), (side + end - cut) * 0.7071f);
                if (edge < 1f) continue;
                float t = x / (float)w;
                float wash = (1f - t) * (1f - 0.59f * y / h);
                var c = new Color(0.032f + wash * 0.027f, 0.079f + wash * 0.117f,
                    0.115f + wash * 0.112f, 0.81f + wash * 0.074f);
                if (edge < 3f) c = Ink;
                else if (edge < 5f) c = Color.Lerp(c, Brass, side < cut * 2 ? 0.81f : 0.23f);
                else if (edge < 10f && side < cut + 3 && end < cut + 3) c = Color.Lerp(c, Brass, 0.47f);
                Put(x0 + x, y0 + y, c);
            }
        }

        private static bool InHeart(float x, float y, float scale)
        {
            x = Mathf.Abs(x) / scale;
            y /= scale;
            float u = x - 12.35f, v = y + 8f;
            return u * u + v * v < 224f || (y >= -6f && y < 25f - 1.10f * x && x < 26.5f);
        }

        private void Heart(int i)
        {
            int quarters = i > 4 ? i - 4 : i;
            Color light = i > 4 ? new Color32(255, 239, 120, 255) : new Color32(255, 108, 98, 255);
            Color deep = i > 4 ? new Color32(233, 141, 23, 255) : new Color32(187, 26, 58, 255);
            for (float v = _first; v < 60 - 0.5f; v += _step)
            for (float u = _first; u < 60 - 0.5f; u += _step)
            {
                float x = u - 29.5f, y = v - 29f;
                Color c = Ink;
                if (!InHeart(x, y - 1f, 1.068f)) continue;
                if (InHeart(x, y, 0.956f)) c = Brass;
                if (InHeart(x, y, 0.861f))
                {
                    c = new Color32(50, 38, 44, 255);
                    if (quarters == 4 || quarters > 0 && y >= 10f - quarters * 7f)
                    {
                        float shade = Mathf.Clamp01(0.52f + y * 0.018f + x * 0.004f);
                        if (y > 1f - Mathf.Abs(x) * 0.57f) shade += 0.11f;
                        if (x < -5f && x < -13f + y * 0.12f) shade -= 0.20f;
                        c = Color.Lerp(light, deep, shade);
                        if ((x + 12f) * (x + 12f) + (y + 12.5f) * (y + 12.5f) * 1.65f < 13f)
                            c = new Color32(255, 242, 208, 255);
                    }
                }
                Put(i * 64 + 2 + u, v + 2, c);
            }
        }

        private void Cell(Mark mark)
        {
            _x = (int)mark % 16 * 64 + 2;
            _y = (int)mark / 16 * 64 + 2;
        }

        // Rounded engraving strokes are only rasterised while building the atlas.
        private void Stroke(float ax, float ay, float bx, float by, float width, Color color)
        {
            float dx = bx - ax, dy = by - ay;
            float denom = Mathf.Max(0.0001f, dx * dx + dy * dy);
            float r = 0.5f * width;
            float x0 = Mathf.Max(0, (int)(Mathf.Min(ax, bx) - r)) + _first;
            float x1 = Mathf.Min(59, (int)(Mathf.Max(ax, bx) + r)) + 0.5f;
            float y0 = Mathf.Max(0, (int)(Mathf.Min(ay, by) - r)) + _first;
            float y1 = Mathf.Min(59, (int)(Mathf.Max(ay, by) + r)) + 0.5f;
            for (float y = y0; y < y1; y += _step)
            for (float x = x0; x < x1; x += _step)
            {
                float u = x - ax, v = y - ay;
                float t = Mathf.Clamp01((u * dx + v * dy) / denom);
                u -= dx * t;
                v -= dy * t;
                if (Fine == 1)
                {
                    if (u * u + v * v <= r * r) Put(_x + x, _y + y, color);
                    continue;
                }
                float cover = Mathf.Clamp01((r - Mathf.Sqrt(u * u + v * v)) * Fine + 0.5f);
                if (cover <= 0f) continue;
                int i = Texel(_x + x, _y + y);
                Color under = _pixels[i];
                // An edge over nothing keeps the colour of the stroke, one that erases keeps the colour under it.
                var over = under.a <= 0f ? new Color(color.r, color.g, color.b, 0f) : under;
                _pixels[i] = Color.Lerp(over, color.a <= 0f ? new Color(under.r, under.g, under.b, 0f) : color, cover);
            }
        }

        private void Line(float width, params float[] p)
        {
            for (int i = 2; i < p.Length; i += 2)
                Stroke(p[i - 2], p[i - 1], p[i], p[i + 1], width, Color.white);
        }

        private void Disc(float x, float y, float radius, Color color) => Stroke(x, y, x, y, radius * 2f, color);

        private void Symbols()
        {
            var white = Color.white;
            Cell(Mark.Seal);
            Disc(30, 30, 29, Ink);
            Disc(30, 30, 26, Brass);
            Disc(30, 30, 24, new Color32(21, 61, 66, 255));
            Disc(30, 30, 20, new Color32(17, 41, 51, 255));
            Cell(Mark.Fire);
            Line(5, 25, 51, 15, 44, 12, 32, 20, 19, 21, 28, 30, 18, 29, 7, 40, 17, 47, 31, 46, 41, 37, 51);
            Line(6, 28, 50, 26, 43, 32, 32, 37, 42, 34, 50);
            Cell(Mark.Sword);
            Line(5, 20, 32, 41, 11, 51, 9, 49, 19, 28, 40);
            Line(5, 12, 29, 31, 48);
            Line(6, 10, 50, 23, 37);
            Disc(10, 50, 4, white);
            Cell(Mark.Shield);
            Line(5, 30, 8, 49, 16, 46, 37, 40, 46, 30, 53, 20, 46, 14, 37, 11, 16, 30, 8);
            Line(5, 30, 20, 38, 29, 30, 40, 22, 29, 30, 20);
            Cell(Mark.Sun);
            Disc(30, 30, 13, white);
            for (int i = 0; i < 8; i++)
            {
                float t = i * Mathf.PI * 0.25f, x = Mathf.Sin(t), y = Mathf.Cos(t);
                Line(4, 30 + x * 19, 30 + y * 19, 30 + x * 26, 30 + y * 26);
            }
            Cell(Mark.Moon);
            Disc(28, 31, 22, white);
            Disc(37, 23, 20, Color.clear);
            Line(4, 44, 9, 44, 23);
            Line(4, 37, 16, 51, 16);
            for (int i = 0; i < 3; i++)
            {
                Cell((Mark)((int)Mark.Cloud + i));
                int y = i == 0 ? 32 : 24;
                Disc(17, y, 11, white);
                Disc(30, y - 6, 14, white);
                Disc(44, y, 10, white);
                Line(13, 17, y + 4, 45, y + 4);
                if (i == 1)
                    for (int j = 0; j < 3; j++) Line(4, 19 + j * 12, 41, 14 + j * 12, 50);
                if (i == 2) Line(4, 30, 37, 23, 45, 35, 43, 26, 54);
            }
            Cell(Mark.Leaf);
            Line(5, 12, 48, 16, 27, 26, 17, 49, 10, 44, 32, 34, 43, 12, 48, 37, 24);
            Cell(Mark.Dot);
            Disc(30, 30, 24, Ink);
            Disc(30, 30, 13, white);
            Cell(Mark.Sight);
            for (int i = 0; i < 2; i++)
            {
                var c = i == 0 ? Ink : white;
                int w = i == 0 ? 9 : 4;
                for (int j = -1; j <= 1; j += 2)
                {
                    Stroke(30 + 11 * j, 30, 30 + 25 * j, 30, w, c);
                    Stroke(30, 30 + 11 * j, 30, 30 + 25 * j, w, c);
                }
                Disc(30, 30, i == 0 ? 5 : 2, c);
            }
            Cell(Mark.Diamond);
            Line(12, 30, 8, 52, 30, 30, 52, 8, 30, 30, 8);
            LockArrow();
        }

        // The arrow over a locked creature: two facets of amber with a notch on top, in its own colours.
        private void LockArrow()
        {
            Cell(Mark.Lock);
            for (float v = _first; v < 60 - 0.5f; v += _step)
            for (float u = _first; u < 60 - 0.5f; u += _step)
            {
                // Half of the shape, mirrored: under the edge from the notch to the shoulder, inside the one to the tip.
                float x = Mathf.Abs(u - 29.5f), y = v;
                float top = (y - 20f + x * 0.40f) / 1.077f;
                float side = ((51f - y) * 21f / 40f - x) / 1.129f;
                float d = Mathf.Min(top, side);
                if (d < -3.6f) continue;
                bool lit = u < 29.5f;
                var light = lit ? new Color32(255, 226, 142, 255) : new Color32(250, 168, 62, 255);
                var deep = lit ? new Color32(247, 152, 44, 255) : new Color32(203, 92, 24, 255);
                var c = Color.Lerp(light, deep, (y - 11f) / 38f);
                if (d < 2.2f && top <= side) c = Color.Lerp(c, new Color32(255, 246, 214, 255), 0.6f);
                c = Color.Lerp(Ink, c, Mathf.Clamp01(d + 0.5f));
                c.a *= Mathf.Clamp01(d + 3.6f);
                Put(_x + u, _y + v, c);
            }
        }

        private void Rings()
        {
            // Cache angular coverage once. Each extra stamina vessel uses
            // a maximum of three quads, including the temporary gold layer.
            for (float v = _first; v < 60 - 0.5f; v += _step)
            for (float u = _first; u < 60 - 0.5f; u += _step)
            {
                float x = u - 29.5f, y = v - 29.5f;
                float r = Mathf.Sqrt(x * x + y * y);
                if (r < 22f || r > 29f) continue;
                float t = Mathf.Repeat(Mathf.Atan2(x, -y) / (2f * Mathf.PI), 1f);
                var color = r < 23.5f || r > 27.5f ? Ink : Color.white;
                if (Mathf.Repeat(t * 5f, 1f) < 0.031f) color = Ink;
                for (int k = Mathf.FloorToInt(t * Steps) + 1; k <= Steps; k++)
                    Put(450 + k % 9 * 64 + u, 276 + k / 9 * 64 + v, color);
            }
        }
    }
}
