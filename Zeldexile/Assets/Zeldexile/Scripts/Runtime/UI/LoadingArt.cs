using System;
using System.IO;
using System.IO.Compression;

namespace Zeldexile.UI
{
    /// <summary>
    /// The small logo of the loading screens, drawn by the processor without anything of Unity's, so a thread of its own can
    /// paint it while the game builds the valley. The ring of runes turns slowly behind the name, a light runs around it and,
    /// now and then, a glint crosses the gold. The art comes from Tools/Carregamento/pintar.py. Colours are BGRA with the
    /// alpha already multiplied, as Windows wants them for a window with transparency.
    /// </summary>
    internal sealed class LoadingArt
    {
        internal const string File = "Carregamento.bin";
        /// <summary>Seconds the ring takes to go around, the light to go around it, and between two glints; and how long a glint lasts.</summary>
        private const double RingTurn = 26, LightTurn = 3.4, GlintEvery = 5.2, GlintLasts = 1.7;
        private const float Dim = 0.56f, Lit = 0.74f;

        private readonly float[] _front, _ring;
        private readonly int _width, _height, _side;
        private readonly float _x, _y;

        // At the size in use.
        private float[] _name, _loop, _angle;
        private int _loopSide;
        private float _middleX, _middleY;

        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal int Widest => _width;

        private LoadingArt(BinaryReader from)
        {
            if (from.ReadInt32() != 0x47435845) throw new InvalidDataException(File + " não é a arte do carregamento");
            _width = from.ReadInt32();
            _height = from.ReadInt32();
            _side = from.ReadInt32();
            _x = from.ReadSingle();
            _y = from.ReadSingle();
            _front = Floats(from, _width * _height * 4);
            _ring = Floats(from, _side * _side * 4);
        }

        private static float[] Floats(BinaryReader from, int count)
        {
            var made = new float[count];
            for (var i = 0; i < count; i++) made[i] = from.ReadByte();
            return made;
        }

        /// <summary>Any thread.</summary>
        internal static LoadingArt Read(string path)
        {
            using var file = System.IO.File.OpenRead(path);
            using var zip = new GZipStream(file, CompressionMode.Decompress);
            using var all = new MemoryStream();
            zip.CopyTo(all);
            all.Position = 0;
            using var reader = new BinaryReader(all);
            return new LoadingArt(reader);
        }

        /// <summary>Prepares the art at a width in pixels, never above its own. Slow (some ms): once for each size of the screen.</summary>
        internal void Resize(int width)
        {
            width = Math.Max(32, Math.Min(width, _width));
            if (width == Width) return;
            var scale = width / (float)_width;
            Width = width;
            Height = Math.Max(1, (int)Math.Round(_height * scale));
            _loopSide = Math.Max(4, (int)Math.Round(_side * scale));
            _middleX = _x * scale;
            _middleY = _y * scale;
            _name = Shrink(_front, _width, _height, Width, Height);
            _loop = Shrink(_ring, _side, _side, _loopSide, _loopSide);
            _angle = new float[Width * Height];
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                _angle[y * Width + x] = (float)(Math.Atan2(y + 0.5 - _middleY, x + 0.5 - _middleX) / (2 * Math.PI));
        }

        /// <summary>Each point is the average of the ones it covers: thin gold edges neither break nor shimmer.</summary>
        private static float[] Shrink(float[] from, int w, int h, int toW, int toH)
        {
            var across = Pass(from, w, h, toW, 4, w * 4, 4, toW * 4);
            return Pass(across, h, toW, toH, toW * 4, 4, toW * 4, 4);
        }

        /// <summary>Shrinks one direction: "step" goes to the next point along it, "line" to the next line.</summary>
        private static float[] Pass(float[] from, int length, int lines, int to, int step, int line, int toStep, int toLine)
        {
            var made = new float[to * lines * 4];
            var ratio = length / (float)to;
            for (var i = 0; i < to; i++)
            {
                float a = i * ratio, b = Math.Min(length, (i + 1) * ratio);
                int first = (int)a, last = Math.Min(length - 1, (int)Math.Ceiling(b) - 1);
                for (var k = first; k <= last; k++)
                {
                    var part = (Math.Min(b, k + 1) - Math.Max(a, k)) / (b - a);
                    for (var n = 0; n < lines; n++)
                    for (var c = 0; c < 4; c++)
                        made[i * toStep + n * toLine + c] += part * from[k * step + n * line + c];
                }
            }

            return made;
        }

        /// <summary>One picture, "seconds" after the start, from the top line down. Allocates nothing.</summary>
        internal void Compose(double seconds, int[] target)
        {
            var turn = seconds / RingTurn * 2 * Math.PI;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            var head = (float)(seconds / LightTurn % 1.0);
            var pass = (float)((seconds + GlintEvery - 1.1) % GlintEvery / GlintLasts);
            var slope = 0.38f;
            var glint = -0.15f * Width + pass * (1.3f * Width + slope * Height);
            var wide = 0.055f * Width;
            var half = _loopSide * 0.5f;
            var reach = half * half;
            for (var y = 0; y < Height; y++)
            {
                var dy = y + 0.5f - _middleY;
                for (var x = 0; x < Width; x++)
                {
                    var at = y * Width + x;
                    var n = at * 4;
                    float b = _name[n], g = _name[n + 1], r = _name[n + 2], a = _name[n + 3];
                    // The gold only: the blade and the dark edge do not shine.
                    if (r > b + 24f)
                    {
                        var off = (x + slope * y - glint) / wide;
                        if (off > -2.5f && off < 2.5f)
                        {
                            var shine = 0.42f * (float)Math.Exp(-off * off);
                            b += (a * 0.72f - b) * shine;
                            g += (a * 0.95f - g) * shine;
                            r += (a - r) * shine;
                        }
                    }

                    var dx = x + 0.5f - _middleX;
                    if (a < 254f && dx * dx + dy * dy < reach)
                    {
                        // Where this point was before the ring turned.
                        float u = cos * dx + sin * dy + half - 0.5f, v = cos * dy - sin * dx + half - 0.5f;
                        int iu = (int)u, iv = (int)v;
                        if (u >= 0f && v >= 0f && iu < _loopSide - 1 && iv < _loopSide - 1)
                        {
                            float fu = u - iu, fv = v - iv;
                            var p = (iv * _loopSide + iu) * 4;
                            var q = p + _loopSide * 4;
                            float w00 = (1 - fu) * (1 - fv), w10 = fu * (1 - fv), w01 = (1 - fu) * fv, w11 = fu * fv;
                            var ra = _loop[p + 3] * w00 + _loop[p + 7] * w10 + _loop[q + 3] * w01 + _loop[q + 7] * w11;
                            if (ra > 0.5f)
                            {
                                // The light: a soft front and a long tail.
                                var behind = head - _angle[at];
                                behind -= (float)Math.Floor(behind);
                                var light = behind > 0.93f ? (behind - 0.93f) / 0.07f : 1f - behind / 0.62f;
                                if (light < 0f) light = 0f;
                                light = Dim + Lit * light * light;
                                var under = 1f - a / 255f;
                                b += under * Math.Min(ra, light * (_loop[p] * w00 + _loop[p + 4] * w10 + _loop[q] * w01 + _loop[q + 4] * w11));
                                g += under * Math.Min(ra, light * (_loop[p + 1] * w00 + _loop[p + 5] * w10 + _loop[q + 1] * w01 + _loop[q + 5] * w11));
                                r += under * Math.Min(ra, light * (_loop[p + 2] * w00 + _loop[p + 6] * w10 + _loop[q + 2] * w01 + _loop[q + 6] * w11));
                                a += under * ra;
                            }
                        }
                    }

                    target[at] = (int)(a + 0.5f) << 24 | (int)(r + 0.5f) << 16 | (int)(g + 0.5f) << 8 | (int)(b + 0.5f);
                }
            }
        }
    }
}
