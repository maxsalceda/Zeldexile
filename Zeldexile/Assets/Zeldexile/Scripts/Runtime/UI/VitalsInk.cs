using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>
    /// Artwork for the life and mana orbs, the flasks and the skill keys. Like <see cref="HudInk"/>, one
    /// atlas painted once; the liquid level is the same painting shown through a shorter window.
    /// </summary>
    internal sealed class VitalsInk
    {
        internal enum Piece
        {
            Glass, Life, Mana, Gloss, Frame, Ward, Surface, Slot, Glow,
            FlaskGlass, FlaskLiquid, FlaskFrame, MouseLeft, MouseRight, MouseMiddle, Cap, Heavy
        }

        private const int Width = 1024, Height = 512;
        private const float Orb = 180f, Inside = 66f;
        // Left, top, width and height of each piece on the sheet.
        private static readonly int[] Cells =
        {
            0, 0, 180, 180, 180, 0, 180, 180, 360, 0, 180, 180, 540, 0, 180, 180, 720, 0, 180, 180,
            0, 184, 180, 180, 184, 184, 180, 40, 368, 184, 80, 80, 452, 184, 80, 80,
            536, 184, 64, 96, 604, 184, 64, 96, 672, 184, 64, 96,
            740, 184, 32, 44, 776, 184, 32, 44, 812, 184, 32, 44, 848, 184, 44, 36, 896, 184, 60, 60
        };

        private static readonly Color Ink = new Color32(12, 27, 35, 255);
        private static readonly Color Brass = new Color32(229, 190, 116, 255);
        private static readonly Color Pale = new Color32(255, 238, 184, 255);
        private static readonly Color Bronze = new Color32(128, 88, 46, 255);

        private readonly Texture2D _sheet;
        private Color[] _pixels = new Color[Width * Height];
        private int _x, _y, _w, _h;

        internal VitalsInk()
        {
            Glass();
            Liquid(Piece.Life, new Color32(255, 158, 122, 255), new Color32(216, 38, 52, 255), new Color32(92, 8, 30, 255));
            Liquid(Piece.Mana, new Color32(156, 222, 255, 255), new Color32(42, 110, 230, 255), new Color32(12, 26, 104, 255));
            Gloss();
            Frame();
            Ward();
            Surface();
            Slot();
            Flask();
            Mouse(Piece.MouseLeft);
            Mouse(Piece.MouseRight);
            Mouse(Piece.MouseMiddle);
            Cap();
            Heavy();
            _sheet = new Texture2D(Width, Height, TextureFormat.RGBA32, true)
            {
                name = "Orbes e frascos", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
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

        /// <summary>Height of the liquid line inside an orb's rectangle (0 top, 1 bottom) for a fill from 0 to 1.</summary>
        internal static float OrbLine(float fill) =>
            (Orb * 0.5f - Inside + (1f - Mathf.Clamp01(fill)) * 2f * Inside) / Orb;

        /// <summary>
        /// One orb: the old level fading behind the liquid, the liquid with its surface, an outer ring
        /// (energy shield) and an inner one (temporary points), glass and frame.
        /// </summary>
        internal void DrawOrb(Rect r, Piece liquid, float fill, float ghost, Color surface, float pulse,
            float ward, Color wardTint, float inner, Color innerTint)
        {
            Draw(Piece.Glass, r, Color.white);
            if (ghost > fill + 0.004f) DrawBelow(liquid, r, OrbLine(ghost), new Color(1f, 1f, 1f, 0.42f));
            var body = Color.Lerp(Color.white, new Color(1f, 0.62f, 0.62f, 1f), pulse);
            DrawBelow(liquid, r, OrbLine(fill), body);
            if (fill > 0.015f && fill < 0.985f)
            {
                // The surface of a liquid in a ball is the chord at that height, seen a little from above.
                float y = (1f - fill) * 2f - 1f;
                float half = Mathf.Sqrt(1f - y * y) * Inside / Orb * r.width - 1.5f;
                float bob = Mathf.Sin(Time.unscaledTime * 2.1f) * 0.004f * r.height;
                float thick = Mathf.Max(4f, half * 0.27f);
                Draw(Piece.Surface, new Rect(r.center.x - half, r.y + OrbLine(fill) * r.height - thick * 0.5f + bob,
                    half * 2f, thick), surface);
            }
            if (inner > 0f)
            {
                float inset = r.width * 0.07f;
                var ring = new Rect(r.x + inset, r.y + inset, r.width - 2f * inset, r.height - 2f * inset);
                DrawBelow(Piece.Ward, ring, OrbLine(inner), innerTint);
            }
            if (ward > 0f) DrawBelow(Piece.Ward, r, OrbLine(ward), wardTint);
            Draw(Piece.Gloss, r, Color.white);
            Draw(Piece.Frame, r, Color.white);
        }

        /// <summary>A flask filled to <paramref name="fill"/> (0 to 1) with a liquid of the given colour.</summary>
        internal void DrawFlask(Rect r, float fill, Color liquid, float glow)
        {
            Draw(Piece.FlaskGlass, r, Color.white);
            // The liquid lives between 22 % and 91 % of the bottle's height.
            DrawBelow(Piece.FlaskLiquid, r, Mathf.Lerp(0.91f, 0.22f, Mathf.Clamp01(fill)), Color.Lerp(liquid, Color.white, glow * 0.55f));
            Draw(Piece.FlaskFrame, r, Color.white);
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
        private void Put(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= _w || y >= _h || c.a <= 0f) return;
            int i = (Height - 1 - (_y + y)) * Width + _x + x;
            var under = _pixels[i];
            float a = c.a + under.a * (1f - c.a);
            if (a <= 0f) return;
            float k = under.a * (1f - c.a);
            _pixels[i] = new Color((c.r * c.a + under.r * k) / a, (c.g * c.a + under.g * k) / a,
                (c.b * c.a + under.b * k) / a, a);
        }

        /// <summary>Coverage of a pixel whose centre is <paramref name="d"/> away from an edge (negative inside).</summary>
        private static float Cover(float d) => Mathf.Clamp01(0.5f - d);

        private static Color Fade(Color c, float alpha)
        {
            c.a *= alpha;
            return c;
        }

        private static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        private void Glass()
        {
            Cell(Piece.Glass);
            for (int v = 0; v < 180; v++)
            for (int u = 0; u < 180; u++)
            {
                float x = u - 89.5f, y = v - 89.5f, r = Mathf.Sqrt(x * x + y * y);
                if (r > Inside + 2f) continue;
                var c = Color.Lerp(new Color32(7, 17, 25, 255), new Color32(16, 38, 48, 255), (y + Inside) / (2f * Inside));
                c = Shade(c, 1f - 0.5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, Inside, r)));
                Put(u, v, Fade(c, 0.94f * Cover(r - Inside - 0.5f)));
            }
        }

        private void Liquid(Piece piece, Color light, Color mid, Color deep)
        {
            Cell(piece);
            var sun = new Vector3(-0.5f, -0.62f, 0.6f).normalized;
            // A few bubbles frozen in the glass.
            var bubbles = new[]
            {
                new Vector3(-22f, 30f, 4.5f), new Vector3(14f, 44f, 3f), new Vector3(31f, 8f, 3.6f),
                new Vector3(-36f, -6f, 2.6f), new Vector3(6f, -28f, 3.2f), new Vector3(-10f, 2f, 2.2f)
            };
            for (int v = 0; v < 180; v++)
            for (int u = 0; u < 180; u++)
            {
                float x = u - 89.5f, y = v - 89.5f, r = Mathf.Sqrt(x * x + y * y);
                if (r > Inside + 1f) continue;
                float nx = x / Inside, ny = y / Inside, nz = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx - ny * ny));
                float lit = Mathf.Max(0f, nx * sun.x + ny * sun.y + nz * sun.z);
                var c = Color.Lerp(deep, mid, Mathf.SmoothStep(0f, 0.9f, lit));
                c = Color.Lerp(c, light, Mathf.Pow(lit, 4f) * 0.55f);
                // Slow currents: two crossed waves, never a regular stripe.
                float swirl = Mathf.Sin(nx * 5f + Mathf.Sin(ny * 4f + 1.3f) * 1.7f) * Mathf.Sin(ny * 6.5f + nx * 2f);
                c = swirl > 0f ? Color.Lerp(c, light, 0.13f * swirl) : Color.Lerp(c, deep, -0.16f * swirl);
                c = Color.Lerp(c, Shade(deep, 0.45f), Mathf.Pow(1f - nz, 3f) * 0.85f);
                foreach (var b in bubbles)
                {
                    float d = Mathf.Sqrt((x - b.x) * (x - b.x) + (y - b.y) * (y - b.y));
                    c = Color.Lerp(c, light, 0.55f * Cover(Mathf.Abs(d - b.z) - 0.6f));
                    float dot = Mathf.Sqrt((x - b.x + b.z * 0.4f) * (x - b.x + b.z * 0.4f) + (y - b.y + b.z * 0.4f) * (y - b.y + b.z * 0.4f));
                    c = Color.Lerp(c, Color.white, 0.5f * Cover(dot - 0.7f));
                }
                c.a = Cover(r - Inside);
                Put(u, v, c);
            }
        }

        private void Gloss()
        {
            Cell(Piece.Gloss);
            for (int v = 0; v < 180; v++)
            for (int u = 0; u < 180; u++)
            {
                float x = u - 89.5f, y = v - 89.5f, r = Mathf.Sqrt(x * x + y * y);
                if (r > Inside) continue;
                // A crescent of sky on the upper left of the glass.
                float inner = Mathf.Sqrt((x - 10f) * (x - 10f) + (y - 14f) * (y - 14f));
                float crescent = Cover(Mathf.Max(r - 60f, 61f - inner)) * Mathf.Clamp01((-x * 0.6f - y * 0.8f) / 52f);
                float a = 0.34f * crescent;
                // The window itself: a slanted oval and a dot.
                float c = 0.8192f, s = -0.5736f, px = x + 27f, py = y + 36f;
                float ex = (px * c - py * s) / 12f, ey = (px * s + py * c) / 5.5f;
                a = Mathf.Max(a, 0.62f * Mathf.SmoothStep(0f, 1f, 1f - (ex * ex + ey * ey)));
                a = Mathf.Max(a, 0.5f * Cover(Mathf.Sqrt((x + 40f) * (x + 40f) + (y + 17f) * (y + 17f)) - 2.6f));
                // Light that crossed the ball and lit the far rim.
                float back = Mathf.Clamp01(((x * 0.6f + y * 0.8f) / 60f - 0.55f) / 0.45f);
                a = Mathf.Max(a, 0.2f * back * Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(r - 59f) / 5f));
                if (a > 0f) Put(u, v, new Color(1f, 1f, 1f, a));
            }
        }

        // A turned brass ring with a pearled groove and four studs on the compass points.
        private void Frame()
        {
            Cell(Piece.Frame);
            const float inner = 64f, outer = 84f;
            for (int v = 0; v < 180; v++)
            for (int u = 0; u < 180; u++)
            {
                float x = u - 89.5f, y = v - 89.5f, r = Mathf.Sqrt(x * x + y * y);
                if (r < inner - 2.5f || r > outer + 3.5f) continue;
                float lit = (-x * 0.55f - y * 0.83f) / Mathf.Max(1f, r);
                float t = Mathf.InverseLerp(inner, outer, r);
                var c = Color.Lerp(Bronze, Brass, 0.5f + 0.5f * lit);
                c = Color.Lerp(Shade(c, 0.66f), Color.Lerp(c, Pale, 0.45f + 0.35f * lit), Mathf.Sin(t * Mathf.PI));
                // The groove between the two beads of the ring.
                float groove = Mathf.Abs(r - 74f);
                if (groove < 3.4f) c = Shade(c, 0.6f + 0.1f * lit);
                float turn = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
                float along = Mathf.Abs(Mathf.DeltaAngle(turn, Mathf.Round(turn / 15f) * 15f)) * Mathf.Deg2Rad * r;
                float pearl = Mathf.Sqrt(along * along + groove * groove);
                c = Color.Lerp(c, Color.Lerp(Brass, Pale, 0.5f + 0.5f * lit), Cover(pearl - 2.3f));
                c = Color.Lerp(c, Ink, Mathf.Max(Cover(r - inner), Cover(outer - r)));
                c.a = Mathf.Min(Cover(inner - 2f - r), Cover(r - outer - 2.5f));
                Put(u, v, c);
            }
            for (int i = 0; i < 4; i++)
            {
                float cx = 89.5f + (i == 1 ? 81f : i == 3 ? -81f : 0f), cy = 89.5f + (i == 0 ? -81f : i == 2 ? 81f : 0f);
                for (int v = (int)cy - 9; v <= (int)cy + 9; v++)
                for (int u = (int)cx - 9; u <= (int)cx + 9; u++)
                {
                    float dx = u - cx, dy = v - cy, d = (Mathf.Abs(dx) + Mathf.Abs(dy)) * 0.7071f;
                    var c = Color.Lerp(Brass, Pale, Mathf.Clamp01(0.5f - (dx + dy) * 0.09f));
                    c = Color.Lerp(c, new Color32(120, 226, 208, 255), Cover(d - 1.6f));
                    c = Color.Lerp(c, Ink, Cover(3.9f - d));
                    c.a = Cover(d - 5.6f);
                    Put(u, v, c);
                }
            }
        }

        // A band of light just inside the frame, with its glow leaning into the liquid.
        private void Ward()
        {
            Cell(Piece.Ward);
            for (int v = 0; v < 180; v++)
            for (int u = 0; u < 180; u++)
            {
                float x = u - 89.5f, y = v - 89.5f, r = Mathf.Sqrt(x * x + y * y);
                if (r > 65f || r < 46f) continue;
                float band = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(r - 60.5f) / 3.6f);
                float glow = 0.34f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(47f, 59f, r));
                Put(u, v, new Color(1f, 1f, 1f, Mathf.Max(band, glow) * Cover(r - 64.5f)));
            }
        }

        private void Surface()
        {
            Cell(Piece.Surface);
            for (int v = 0; v < 40; v++)
            for (int u = 0; u < 180; u++)
            {
                float x = (u - 89.5f) / 88f, y = (v - 19.5f) / 18f, d = Mathf.Sqrt(x * x + y * y);
                if (d > 1.05f) continue;
                float a = Mathf.Lerp(0.95f, 0.62f, (y + 1f) * 0.5f);
                Put(u, v, new Color(1f, 1f, 1f, a * Cover((d - 1f) * 18f)));
            }
        }

        // A skill key: the same cut-corner plate as the panels, deeper in the middle; and its lit edge.
        private void Slot()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Cell(pass == 0 ? Piece.Slot : Piece.Glow);
                for (int v = 0; v < 80; v++)
                for (int u = 0; u < 80; u++)
                {
                    float side = Mathf.Min(u, 79 - u) + 0.5f, end = Mathf.Min(v, 79 - v) + 0.5f;
                    float edge = Mathf.Min(Mathf.Min(side, end), (side + end - 13f) * 0.7071f);
                    if (edge <= 0f) continue;
                    if (pass == 1)
                    {
                        float a = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(edge - 4f) / 3f) + 0.4f * Mathf.Clamp01(1f - edge / 22f);
                        Put(u, v, new Color(1f, 1f, 1f, Mathf.Clamp01(a) * Cover(0.5f - edge)));
                        continue;
                    }
                    float x = (u - 39.5f) / 40f, y = (v - 39.5f) / 40f;
                    var c = Color.Lerp(new Color32(24, 62, 70, 255), new Color32(8, 22, 31, 255),
                        Mathf.Clamp01(Mathf.Sqrt(x * x + (y + 0.35f) * (y + 0.35f)) * 0.95f));
                    if (edge < 11f) c = Shade(c, 0.62f + 0.38f * edge / 11f);
                    if (edge < 5.6f) c = Color.Lerp(Bronze, Pale, Mathf.Clamp01(0.55f - (x + y) * 0.45f));
                    if (edge < 3f || (edge > 5.6f && edge < 6.8f)) c = Ink;
                    c.a = Cover(0.5f - edge) * (edge < 6.8f ? 1f : 0.93f);
                    Put(u, v, c);
                }
            }
        }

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
                for (int v = 0; v < 96; v++)
                for (int u = 0; u < 64; u++)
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

        private void Mouse(Piece piece)
        {
            Cell(piece);
            var lit = new Color32(255, 176, 66, 255);
            var shell = new Color32(244, 236, 214, 255);
            for (int v = 0; v < 44; v++)
            for (int u = 0; u < 32; u++)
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
            for (int v = 0; v < 36; v++)
            for (int u = 0; u < 44; u++)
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
            for (int y = Mathf.Max(0, (int)(Mathf.Min(ay, by) - r - 1f)); y <= Mathf.Min(_h - 1, (int)(Mathf.Max(ay, by) + r + 1f)); y++)
            for (int x = Mathf.Max(0, (int)(Mathf.Min(ax, bx) - r - 1f)); x <= Mathf.Min(_w - 1, (int)(Mathf.Max(ax, bx) + r + 1f)); x++)
            {
                float u = x + 0.5f - ax, v = y + 0.5f - ay, t = Mathf.Clamp01((u * dx + v * dy) / denom);
                u -= dx * t;
                v -= dy * t;
                float a = Cover(Mathf.Sqrt(u * u + v * v) - r);
                int i = (Height - 1 - (_y + y)) * Width + _x + x;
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
