using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.UI
{
    /// <summary>
    /// Artwork for the flasks and the keys. Like <see cref="HudInk"/>, one
    /// atlas painted once; the liquid level is the same painting shown through a shorter window.
    /// </summary>
    internal sealed class VitalsInk
    {
        internal enum Piece
        {
            FlaskGlass, FlaskLiquid, FlaskFrame, MouseLeft, MouseRight, MouseMiddle, Cap, Heavy,
            TallGlass, TallLiquid, TallFrame, GourdGlass, GourdLiquid, GourdFrame
        }

        private const int Width = 1024, Height = 288;
        // Left, top, width and height of each piece on the sheet.
        private static readonly int[] Cells =
        {
            536, 0, 64, 96, 604, 0, 64, 96, 672, 0, 64, 96, 740, 0, 32, 44, 776, 0, 32, 44, 812, 0, 32, 44, 848, 0, 44, 36,
            896, 0, 60, 60, 0, 184, 64, 96, 68, 184, 64, 96, 136, 184, 64, 96, 204, 184, 64, 96, 272, 184, 64, 96, 340, 184, 64, 96
        };

        private static readonly Color Ink = new Color32(12, 27, 35, 255);
        private static readonly Color Brass = new Color32(229, 190, 116, 255);
        private static readonly Color Pale = new Color32(255, 238, 184, 255);
        private static readonly Color Bronze = new Color32(128, 88, 46, 255);

        private readonly Texture2D _sheet;
        /// <summary>
        /// Texels for each unit the shapes are described in. On screens finer than 1080 lines the HUD is drawn larger than the
        /// sheet, so there it is painted twice as fine.
        /// </summary>
        internal readonly int Fine;
        private readonly float _step, _first;
        private Color[] _pixels;
        private int _x, _y, _w, _h;

        internal VitalsInk(int fine = 1)
        {
            Fine = fine;
            _step = 1f / fine;
            _first = 0.5f * _step - 0.5f;
            _pixels = new Color[Width * Height * fine * fine];
            Flask();
            TallFlask();
            GourdFlask();
            Mouse(Piece.MouseLeft);
            Mouse(Piece.MouseRight);
            Mouse(Piece.MouseMiddle);
            Cap();
            Heavy();
            _sheet = new Texture2D(Width * fine, Height * fine, TextureFormat.RGBA32, true)
            {
                name = "Frascos e teclas", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            _sheet.SetPixels(_pixels);
            _sheet.Apply(true, true);
            _pixels = null;
        }

        internal void Dispose() => Object.Destroy(_sheet);

        // ---------- drawing on screen ----------

        internal void Draw(Piece piece, Rect rect, Color tint)
        {
            int i = (int)piece * 4;
            var prior = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(rect, _sheet, new Rect(Cells[i] / (float)Width,
                1f - (Cells[i + 1] + Cells[i + 3]) / (float)Height, Cells[i + 2] / (float)Width, Cells[i + 3] / (float)Height));
            GUI.color = prior;
        }

        /// <summary>The lower part of a piece, from <paramref name="line"/> (0 top, 1 bottom) down.</summary>
        internal void DrawBelow(Piece piece, Rect rect, float line, Color tint)
        {
            float cut = Mathf.Clamp01(line) * rect.height;
            if (cut >= rect.height - 0.01f) return;
            GUI.BeginGroup(new Rect(rect.x, rect.y + cut, rect.width, rect.height - cut));
            Draw(piece, new Rect(0f, -cut, rect.width, rect.height), tint);
            GUI.EndGroup();
        }

        /// <summary>A flask filled to <paramref name="fill"/> (0 to 1) with a liquid of the given colour.</summary>
        internal void DrawFlask(Rect r, FlaskShape shape, float fill, Color liquid, float glow, float alpha = 1f)
        {
            var glass = shape == FlaskShape.Tall ? Piece.TallGlass : shape == FlaskShape.Gourd ? Piece.GourdGlass : Piece.FlaskGlass;
            // Where the liquid starts and ends, in parts of the bottle's height; in a gourd it shows through a slit.
            var (top, foot) = shape == FlaskShape.Tall ? (0.36f, 0.93f) : shape == FlaskShape.Gourd ? (0.33f, 0.87f) : (0.22f, 0.91f);
            var clear = new Color(1f, 1f, 1f, alpha);
            Draw(glass, r, clear);
            var body = Color.Lerp(liquid, Color.white, glow * 0.55f);
            body.a *= alpha;
            DrawBelow(glass + 1, r, Mathf.Lerp(foot, top, Mathf.Clamp01(fill)), body);
            Draw(glass + 2, r, clear);
        }

        /// <summary>The shadow of a bottle, where a flask could be.</summary>
        internal void DrawEmptyFlask(Rect r)
        {
            Draw(Piece.FlaskGlass, r, new Color(1f, 1f, 1f, 0.42f));
            Draw(Piece.FlaskFrame, r, new Color(0.55f, 0.72f, 0.78f, 0.34f));
        }

        // ---------- painting the sheet ----------

        private void Cell(Piece piece)
        {
            int i = (int)piece * 4;
            _x = Cells[i];
            _y = Cells[i + 1];
            _w = Cells[i + 2];
            _h = Cells[i + 3];
        }

        // Source-over, so ornaments can be layered on a piece.
        private void Put(float u, float v, Color c)
        {
            int x = Mathf.RoundToInt((u + 0.5f) * Fine - 0.5f), y = Mathf.RoundToInt((v + 0.5f) * Fine - 0.5f);
            if (x < 0 || y < 0 || x >= _w * Fine || y >= _h * Fine || c.a <= 0f) return;
            int i = Texel(x, y);
            var under = _pixels[i];
            float a = c.a + under.a * (1f - c.a);
            if (a <= 0f) return;
            float k = under.a * (1f - c.a);
            _pixels[i] = new Color((c.r * c.a + under.r * k) / a, (c.g * c.a + under.g * k) / a,
                (c.b * c.a + under.b * k) / a, a);
        }

        private int Texel(int x, int y) => (Height * Fine - 1 - (_y * Fine + y)) * Width * Fine + _x * Fine + x;

        /// <summary>Coverage of a pixel whose centre is <paramref name="d"/> away from an edge (negative inside).</summary>
        private float Cover(float d) => Mathf.Clamp01(0.5f - d * Fine);

        private static Color Fade(Color c, float alpha)
        {
            c.a *= alpha;
            return c;
        }

        private static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // Distance to the outline of the bottle: a round belly with a straight neck.
        private static float Bottle(float x, float y)
        {
            float belly = Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 63f) * (y - 63f)) - 27f;
            float dx = Mathf.Abs(x - 32f) - 8.5f, dy = Mathf.Abs(y - 31f) - 13f;
            float neck = Mathf.Min(Mathf.Max(dx, dy), 0f) + new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
            return Mathf.Min(belly, neck);
        }

        private static float Box(float x, float y, float cx, float cy, float hw, float hh, float round)
        {
            float dx = Mathf.Abs(x - cx) - hw + round, dy = Mathf.Abs(y - cy) - hh + round;
            return Mathf.Min(Mathf.Max(dx, dy), 0f) + new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude - round;
        }

        private void Flask()
        {
            for (int pass = 0; pass < 3; pass++)
            {
                Cell(pass == 0 ? Piece.FlaskGlass : pass == 1 ? Piece.FlaskLiquid : Piece.FlaskFrame);
                for (float v = _first; v < 96 - 0.5f; v += _step)
                for (float u = _first; u < 64 - 0.5f; u += _step)
                {
                    float x = u + 0.5f, y = v + 0.5f, d = Bottle(x, y);
                    if (pass == 0)
                    {
                        var c = Color.Lerp(new Color32(9, 22, 30, 255), new Color32(20, 46, 56, 255), y / 96f);
                        Put(u, v, Fade(c, 0.9f * Cover(d + 2f)));
                    }
                    else if (pass == 1)
                    {
                        // White, to take the colour of what is inside.
                        float lit = Mathf.Clamp01(0.78f - (x - 32f) * 0.012f - Mathf.Max(0f, y - 60f) * 0.006f);
                        lit += 0.2f * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(x - 21f) / 5f);
                        Put(u, v, new Color(lit, lit, lit, Cover(d + 4f)));
                    }
                    else
                    {
                        if (d < 1f && d > -5f)
                        {
                            var glass = Color.Lerp(Ink, new Color(0.75f, 0.93f, 0.95f, 0.55f), Cover(d + 3.2f));
                            Put(u, v, Fade(glass, Mathf.Min(Cover(d), Cover(-4.4f - d))));
                        }
                        // A streak of window on the belly.
                        float sx = (x - 20f) / 3.2f, sy = (y - 58f) / 11f;
                        Put(u, v, new Color(1f, 1f, 1f, 0.5f * Mathf.SmoothStep(0f, 1f, 1f - (sx * sx + sy * sy))));
                        // Brass collar, lip and cork.
                        float collar = Box(x, y, 32f, 42f, 11.5f, 3.4f, 1.5f);
                        var metal = Color.Lerp(Bronze, Pale, Mathf.Clamp01(0.9f - Mathf.Abs(x - 26f) * 0.06f));
                        Put(u, v, Fade(Color.Lerp(metal, Ink, Cover(-1.6f - collar)), Cover(collar)));
                        float lip = Box(x, y, 32f, 17f, 13f, 4f, 2f);
                        Put(u, v, Fade(Color.Lerp(metal, Ink, Cover(-1.6f - lip)), Cover(lip)));
                        float cork = Box(x, y, 32f, 8f, 8f, 6.5f, 2.5f);
                        var wood = Color.Lerp(new Color32(196, 142, 88, 255), new Color32(118, 76, 44, 255), Mathf.Clamp01((x - 24f) / 16f));
                        if (y < 13.5f) Put(u, v, Fade(Color.Lerp(wood, Ink, Cover(-1.6f - cork)), Cover(cork)));
                    }
                }
            }
        }

        /// <summary>The long bottle: glass above, a jacket of woven straw below, wax on the cork.</summary>
        private void TallFlask()
        {
            float Shape(float x, float y)
            {
                float body = Box(x, y, 32f, 62f, 18.5f, 31f, 9f), neck = Box(x, y, 32f, 28f, 7.5f, 16f, 2f);
                // The shoulder joins them in a curve.
                float k = Mathf.Clamp01(0.5f + 0.5f * (body - neck) / 9f);
                return Mathf.Lerp(body, neck, k) - 9f * k * (1f - k);
            }

            for (int pass = 0; pass < 3; pass++)
            {
                Cell(Piece.TallGlass + pass);
                for (float v = _first; v < 96 - 0.5f; v += _step)
                for (float u = _first; u < 64 - 0.5f; u += _step)
                {
                    float x = u + 0.5f, y = v + 0.5f, d = Shape(x, y);
                    if (pass == 0) Put(u, v, Fade(Color.Lerp(new Color32(9, 22, 30, 255), new Color32(20, 46, 56, 255), y / 96f), 0.9f * Cover(d + 2f)));
                    else if (pass == 1)
                    {
                        float lit = Mathf.Clamp01(0.84f - (x - 32f) * 0.014f) + 0.2f * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(x - 23f) / 4f);
                        Put(u, v, new Color(lit, lit, lit, Cover(d + 4f)));
                    }
                    else
                    {
                        if (d < 1f && d > -5f)
                            Put(u, v, Fade(Color.Lerp(Ink, new Color(0.75f, 0.93f, 0.95f, 0.55f), Cover(d + 3.2f)), Mathf.Min(Cover(d), Cover(-4.4f - d))));
                        float sx = (x - 22f) / 2.4f, sy = (y - 49f) / 9f;
                        Put(u, v, new Color(1f, 1f, 1f, 0.5f * Mathf.SmoothStep(0f, 1f, 1f - (sx * sx + sy * sy))));
                        // Straw: slanted strands in rows, each row the other way.
                        if (y > 66f)
                        {
                            float row = (y - 66f) / 5.6f, across = Mathf.Repeat(x / 5.6f + ((int)row % 2 == 0 ? row : -row) * 0.7f, 1f);
                            var straw = Color.Lerp(new Color32(150, 104, 54, 255), new Color32(236, 200, 122, 255), Mathf.Sin(across * Mathf.PI) * Mathf.Sin(Mathf.Repeat(row, 1f) * Mathf.PI));
                            straw = Shade(straw, 1.08f - 0.018f * Mathf.Abs(x - 26f));
                            Put(u, v, Fade(Color.Lerp(straw, Ink, Mathf.Max(Cover(-1.6f - d), Cover(y - 67.4f))), Cover(d)));
                        }
                        float cord = Box(x, y, 32f, 30f, 10f, 2.8f, 2.4f);
                        Put(u, v, Fade(Color.Lerp(new Color32(206, 160, 96, 255), Ink, Cover(-1.4f - cord)), Cover(cord)));
                        float wax = Mathf.Min(Box(x, y, 32f, 10f, 10f, 7.5f, 4f), Mathf.Min(Box(x, y, 27f, 17f, 2.6f, 6f, 2.5f), Box(x, y, 36f, 15f, 2.4f, 5f, 2.3f)));
                        var tone = Color.Lerp(new Color32(206, 74, 56, 255), new Color32(112, 28, 34, 255), Mathf.Clamp01((x - 24f) / 18f));
                        Put(u, v, Fade(Color.Lerp(tone, Ink, Cover(-1.5f - wax)), Cover(wax)));
                    }
                }
            }
        }

        /// <summary>The gourd: a dry shell of two bulges, with a slit that shows how much is left.</summary>
        private void GourdFlask()
        {
            float Shape(float x, float y)
            {
                float low = Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 66f) * (y - 66f)) - 25.5f, high = Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 33f) * (y - 33f)) - 15.5f;
                float k = Mathf.Clamp01(0.5f + 0.5f * (low - high) / 6f);
                return Mathf.Min(Mathf.Lerp(low, high, k) - 6f * k * (1f - k), Box(x, y, 32f, 16f, 6.5f, 6f, 2f));
            }

            for (int pass = 0; pass < 3; pass++)
            {
                Cell(Piece.GourdGlass + pass);
                for (float v = _first; v < 96 - 0.5f; v += _step)
                for (float u = _first; u < 64 - 0.5f; u += _step)
                {
                    float x = u + 0.5f, y = v + 0.5f, d = Shape(x, y), slit = Box(x, y, 32f, 57.5f, 7.6f, 27f, 7.4f);
                    if (pass == 0) Put(u, v, Fade(new Color32(12, 26, 34, 255), Cover(slit)));
                    else if (pass == 1)
                    {
                        float lit = Mathf.Clamp01(0.92f - (x - 32f) * 0.02f) + 0.16f * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(x - 29f) / 2.6f);
                        Put(u, v, new Color(lit, lit, lit, Cover(slit + 1f)));
                    }
                    else
                    {
                        if (d < 1f)
                        {
                            float turn = Mathf.Clamp01(0.5f - (x - 26f) * 0.02f - (y - 52f) * 0.008f);
                            var shell = Color.Lerp(new Color32(134, 76, 38, 255), new Color32(232, 166, 90, 255), turn);
                            // The burnt line above and below the painted belt.
                            if (y > 47f && Mathf.Min(Mathf.Abs(y - 60f + Mathf.Abs(x - 32f) * 0.06f), Mathf.Abs(y - 75f + Mathf.Abs(x - 32f) * 0.10f)) < 1.1f) shell = Shade(shell, 0.5f);
                            shell = Color.Lerp(shell, Ink, Mathf.Max(Cover(-1.7f - d), Cover(slit - 1.6f)));
                            Put(u, v, Fade(shell, Mathf.Min(Cover(d), Cover(-slit))));
                        }
                        float shine = (x - 16f) * (x - 16f) / 14f + (y - 58f) * (y - 58f) / 60f;
                        Put(u, v, new Color(1f, 1f, 1f, 0.42f * Mathf.SmoothStep(0f, 1f, 1f - shine)));
                        float cord = Mathf.Max(Box(x, y, 32f, 46f, 16.5f, 2.8f, 2.4f), -slit - 0.4f);
                        Put(u, v, Fade(Color.Lerp(new Color32(212, 168, 104, 255), Ink, Cover(-1.3f - cord)), Cover(cord)));
                        float cork = Box(x, y, 32f, 9f, 9f, 6f, 3f);
                        var wood = Color.Lerp(new Color32(196, 142, 88, 255), new Color32(118, 76, 44, 255), Mathf.Clamp01((x - 24f) / 16f));
                        Put(u, v, Fade(Color.Lerp(wood, Ink, Cover(-1.6f - cork)), Cover(cork)));
                    }
                }
            }
        }

        private void Mouse(Piece piece)
        {
            Cell(piece);
            var lit = new Color32(255, 176, 66, 255);
            var shell = new Color32(244, 236, 214, 255);
            for (float v = _first; v < 44 - 0.5f; v += _step)
            for (float u = _first; u < 32 - 0.5f; u += _step)
            {
                float x = u + 0.5f, y = v + 0.5f, d = Box(x, y, 16f, 22f, 12.5f, 19.5f, 11.5f);
                if (d > 1f) continue;
                Color c = shell;
                if (y < 19f && (piece == Piece.MouseLeft && x < 16f || piece == Piece.MouseRight && x > 16f)) c = lit;
                if (Mathf.Abs(y - 19.5f) < 1.1f || (y < 19f && Mathf.Abs(x - 16f) < 1.1f)) c = Ink;
                float wheel = Box(x, y, 16f, 12f, 3.6f, 5.6f, 3f);
                if (piece == Piece.MouseMiddle) c = Color.Lerp(c, Color.Lerp(lit, Ink, Cover(-1.5f - wheel)), Cover(wheel));
                c = Color.Lerp(c, Ink, Cover(-2.4f - d));
                c.a = Cover(d);
                Put(u, v, c);
            }
        }

        private void Cap()
        {
            Cell(Piece.Cap);
            for (float v = _first; v < 36 - 0.5f; v += _step)
            for (float u = _first; u < 44 - 0.5f; u += _step)
            {
                float x = u + 0.5f, y = v + 0.5f, d = Box(x, y, 22f, 18f, 21.5f, 17.5f, 7f);
                if (d > 1f) continue;
                var c = Color.Lerp(new Color32(46, 84, 90, 255), new Color32(18, 42, 52, 255), y / 36f);
                if (d > -4.6f && d < -2.6f) c = Color.Lerp(c, Brass, y < 12f ? 0.75f : 0.3f);
                c = Color.Lerp(c, Ink, Cover(-2.6f - d));
                c.a = Cover(d);
                Put(u, v, c);
            }
        }

        // Rounded engraving strokes, white, like the marks of the first sheet.
        private void Stroke(float ax, float ay, float bx, float by, float width)
        {
            float dx = bx - ax, dy = by - ay, denom = Mathf.Max(0.0001f, dx * dx + dy * dy), r = 0.5f * width;
            for (int y = Mathf.Max(0, (int)((Mathf.Min(ay, by) - r - 1f) * Fine)); y <= Mathf.Min(_h * Fine - 1, (int)((Mathf.Max(ay, by) + r + 1f) * Fine)); y++)
            for (int x = Mathf.Max(0, (int)((Mathf.Min(ax, bx) - r - 1f) * Fine)); x <= Mathf.Min(_w * Fine - 1, (int)((Mathf.Max(ax, bx) + r + 1f) * Fine)); x++)
            {
                float u = (x + 0.5f) * _step - ax, v = (y + 0.5f) * _step - ay, t = Mathf.Clamp01((u * dx + v * dy) / denom);
                u -= dx * t;
                v -= dy * t;
                float a = Cover(Mathf.Sqrt(u * u + v * v) - r);
                int i = Texel(x, y);
                if (a > _pixels[i].a) _pixels[i] = new Color(1f, 1f, 1f, a);
            }
        }

        private void Path(float width, params float[] p)
        {
            for (int i = 2; i < p.Length; i += 2) Stroke(p[i - 2], p[i - 1], p[i], p[i + 1], width);
        }

        // The heavy attack: the sword brought down.
        private void Heavy()
        {
            Cell(Piece.Heavy);
            // Point down, driven into the ground, with the ground breaking on both sides.
            Path(5f, 30, 5, 30, 13);
            Path(5f, 20, 15, 40, 15);
            Path(7.5f, 30, 18, 30, 40);
            Path(4.5f, 30, 40, 30, 46);
            Path(3.5f, 9, 53, 51, 53);
            Path(3.5f, 17, 47, 9, 39);
            Path(3.5f, 43, 47, 51, 39);
        }
    }
}
