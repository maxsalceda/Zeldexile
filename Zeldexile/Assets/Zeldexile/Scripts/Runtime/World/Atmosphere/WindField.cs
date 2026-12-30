using UnityEngine;

namespace Zeldexile.World.Atmosphere
{
    /// <summary>
    /// Where the gusts are. One map of them lies over the whole valley and travels with the wind: a front comes in
    /// quickly, leaves slowly and is followed by a calm. The shaders read it with ZxGust and ZxWindAt (Atmosphere.cginc)
    /// and the scripts with <see cref="At"/>, so grass, crowns, water, smoke, cloth and hair answer to the same gust,
    /// each when it gets there.
    /// </summary>
    public static class WindField
    {
        /// <summary>Metres after which the map repeats, and its points to a side.</summary>
        public const float Span = 512f;
        private const int Size = 256;
        /// <summary>Mean of the map. The wind at a place is the wind of the valley times <see cref="Share"/>, 1 on average.</summary>
        public const float Mean = 0.4f;
        /// <summary>The way the fronts face: the wind that prevails (AtmosphereController veers around it).</summary>
        private const float FaceX = 0.8f, FaceZ = 0.6f;

        private static readonly int MapId = Shader.PropertyToID("_ZxGustMap");
        private static readonly int GustId = Shader.PropertyToID("_ZxGust");
        private static readonly int WindId = Shader.PropertyToID("_ZxWind");
        private static float[] _map;
        private static Texture2D _picture;
        private static Vector2 _scroll;
        private static bool _blowing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            _scroll = Vector2.zero;
            _blowing = false;
        }

        /// <summary>The gusts move on: called once a frame by the weather.</summary>
        internal static void Advance(Vector2 wind, float strength, float dt)
        {
            if (_map == null) _map = Draw();
            if (_picture == null)
            {
                _picture = new Texture2D(Size, Size, TextureFormat.RHalf, false, true)
                {
                    name = "Rajadas", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
                };
                var half = new ushort[_map.Length];
                for (var i = 0; i < half.Length; i++) half[i] = Mathf.FloatToHalf(_map[i]);
                _picture.SetPixelData(half, 0);
                _picture.Apply(false, true);
            }
            _scroll += Turn(wind) * ((5.5f + 7.5f * strength) * dt / Span);
            // Kept short, so that a long play never wears out its precision.
            _scroll = new Vector2(Mathf.Repeat(_scroll.x, 1f), Mathf.Repeat(_scroll.y, 1f));
            _blowing = true;
            Shader.SetGlobalTexture(MapId, _picture);
            Shader.SetGlobalVector(GustId, new Vector4(_scroll.x, _scroll.y, 1f / Span, 1f));
        }

        internal static void Stop()
        {
            _blowing = false;
            Shader.SetGlobalVector(GustId, Vector4.zero);
        }

        /// <summary>From this height up, far over the highest table, the air does not move: the figure of the inventory stands there.</summary>
        internal const float Still = 900f;

        /// <summary>The gust at a place, 0 calm to 1.</summary>
        public static float Gust(Vector3 at)
        {
            if (!_blowing || _map == null) return Mean;
            var p = (Turn(new Vector2(at.x, at.z)) / Span - _scroll) * Size - Vector2.one * 0.5f;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            float u = p.x - x, v = p.y - y;
            return Mathf.Lerp(Mathf.Lerp(Point(x, y), Point(x + 1, y), u), Mathf.Lerp(Point(x, y + 1), Point(x + 1, y + 1), u), v);
        }

        /// <summary>How much of the wind of the valley there is where the gust is this strong.</summary>
        public static float Share(float gust) => 0.5f + 1.25f * gust;

        /// <summary>The wind at a place, laid out like _ZxWind: xy its way, z its strength, w its gust.</summary>
        public static Vector4 At(Vector3 at)
        {
            if (at.y >= Still) return Vector4.zero;
            var wind = Shader.GetGlobalVector(WindId);
            if (!_blowing) return wind;
            var share = Share(Gust(at));
            return new Vector4(wind.x, wind.y, wind.z * share, Mathf.Clamp01(wind.w * share));
        }

        private static float Point(int x, int y) => _map[(y & (Size - 1)) * Size + (x & (Size - 1))];

        private static Vector2 Turn(Vector2 p) => new Vector2(p.x * FaceX + p.y * FaceZ, p.y * FaceX - p.x * FaceZ);

        /// <summary>
        /// The map, x the way the wind goes. The fronts are twice as wide as they are deep; behind each one the gust dies away
        /// over some twenty metres, so that a place feels it arrive at once and leave little by little.
        /// </summary>
        private static float[] Draw()
        {
            var map = new float[Size * Size];
            const float metres = Span / Size;
            var fade = Mathf.Exp(-metres / 21f);
            for (var y = 0; y < Size; y++)
            {
                float Raw(int x)
                {
                    float u = x / (float)Size, v = y / (float)Size;
                    // A bend in the line of the front: no gust comes in ruled.
                    var bent = u + 0.022f * (Noise(u, v, 6, 9, 5) - 0.5f);
                    var front = Noise(bent, v, 14, 7, 11) * 0.72f + Noise(bent, v, 31, 17, 23) * 0.28f;
                    return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.47f, 0.76f, front));
                }

                // Twice around, against the wind: the second time the start already knows how the end left it.
                var held = 0f;
                for (var pass = 0; pass < 2; pass++)
                for (var x = Size - 1; x >= 0; x--)
                {
                    held = Mathf.Max(Raw(x), held * fade);
                    map[y * Size + x] = held;
                }
            }

            // Rounded once in each direction: no crease where one gust takes over from another.
            var round = new float[map.Length];
            for (var turn = 0; turn < 2; turn++)
            {
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    float At(int dx, int dy) => map[((y + dy) & (Size - 1)) * Size + ((x + dx) & (Size - 1))];
                    round[y * Size + x] = At(0, 0) * 0.25f + (At(1, 0) + At(-1, 0) + At(0, 1) + At(0, -1)) * 0.125f +
                                          (At(1, 1) + At(-1, 1) + At(1, -1) + At(-1, -1)) * 0.0625f;
                }
                (map, round) = (round, map);
            }

            // Brought to its mean without cutting the crests: a few turns, because the ceiling takes a little away.
            for (var turn = 0; turn < 6; turn++)
            {
                var sum = 0.0;
                foreach (var value in map) sum += value;
                var gain = Mean / Mathf.Max(0.01f, (float)(sum / map.Length));
                for (var i = 0; i < map.Length; i++) map[i] = Mathf.Min(1f, map[i] * gain);
            }
            return map;
        }

        /// <summary>Soft noise that closes on itself after across by along cells.</summary>
        private static float Noise(float u, float v, int along, int across, int seed)
        {
            float x = Mathf.Repeat(u, 1f) * along, y = Mathf.Repeat(v, 1f) * across;
            int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
            float s = x - i, t = y - j;
            s = s * s * (3f - 2f * s);
            t = t * t * (3f - 2f * t);
            float Corner(int a, int b)
            {
                unchecked
                {
                    var h = (uint)((i + a) % along * 374761393 + (j + b) % across * 668265263 + seed * 1442695040);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
                }
            }
            return Mathf.Lerp(Mathf.Lerp(Corner(0, 0), Corner(1, 0), s), Mathf.Lerp(Corner(0, 1), Corner(1, 1), s), t);
        }
    }
}
