using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Domain.Regions;

namespace Zeldexile.World.Region
{
    /// <summary>
    /// The trodden earth of the whole region as one drawing. Every path is a strip of its own, and where two of them
    /// meet each used to end in its own edge, one over the other. Here all of them are joined first: a square holds how
    /// far the nearest earth is, in half widths of its path, and the corners between two paths open in a curve, as where
    /// feet cut across. All strips read it by their place in the world (Trail.shader), so they agree wherever they overlap.
    /// </summary>
    internal sealed class RoadMap
    {
        internal const float Texel = 0.5f;
        /// <summary>The farthest a square can tell, in half widths. The shader multiplies by the same number.</summary>
        internal const float Reach = 4f;
        private const float Bend = 2.2f, Wide = 3.4f, Narrow = 1.8f, Grain = 1f / 16000f;
        private const ushort None = ushort.MaxValue;

        private readonly struct Row
        {
            public readonly P2 Center, Left;
            public readonly float Base, LeftWidth, RightWidth;
            public readonly bool Crowded;

            public Row(P2 center, P2 left, P2 right, float half, bool crowded)
            {
                Center = center;
                Left = (left - right).Normalized;
                LeftWidth = P2.Distance(left, center);
                RightWidth = P2.Distance(right, center);
                Base = half * 1.05f;
                Crowded = crowded;
            }
        }

        private readonly int _width, _height;
        private ushort[] _first, _second, _own;
        private bool[] _laid;
        private readonly List<int> _touched = new List<int>();
        private byte[] _drawing;
        private RoadTangle _tangle;
        private Row _from, _to;
        private bool _pending, _openFrom, _started, _tip;

        internal RoadMap(HeightField field)
        {
            _width = Mathf.CeilToInt(field.Data.sizeU / Texel);
            _height = Mathf.CeilToInt(field.Data.sizeV / Texel);
            _first = Blank();
            _second = Blank();
            _own = Blank();
            _laid = new bool[_width * _height];
        }

        private ushort[] Blank()
        {
            var squares = new ushort[_width * _height];
            for (var i = 0; i < squares.Length; i++) squares[i] = None;
            return squares;
        }

        /// <summary>The next row of the current path. joined: it continues the row before. tip: the path itself begins here.</summary>
        internal void Add(P2 center, P2 left, P2 right, float half, bool crowded, bool joined, bool tip)
        {
            var row = new Row(center, left, right, half, crowded);
            if (joined && _started)
            {
                // The row before turned out to be a joint: its corner belongs to both sides.
                if (_pending) Stroke(_from, _to, _openFrom, true);
                _openFrom = _pending || _tip;
                _from = _to;
                _pending = true;
            }
            else
            {
                if (_pending) Stroke(_from, _to, _openFrom, false);
                _pending = false;
                _tip = tip;
            }

            _to = row;
            _started = true;
        }

        /// <summary>Ends the current path and joins it to the others. open: it stops there, instead of at a bridge or on itself.</summary>
        internal void Close(bool open)
        {
            if (_pending) Stroke(_from, _to, _openFrom, open);
            _pending = _started = _tip = false;
            foreach (var i in _touched)
            {
                var a = _own[i];
                _own[i] = None;
                if (a < _first[i])
                {
                    _second[i] = _first[i];
                    _first[i] = a;
                }
                else if (a < _second[i]) _second[i] = a;
            }

            _touched.Clear();
        }

        private void Stroke(in Row a, in Row b, bool openA, bool openB)
        {
            var reach = a.Crowded || b.Crowded ? Wide : Narrow;
            var span = Mathf.Max(a.Base, b.Base) * reach + 0.6f;
            var axis = b.Center - a.Center;
            var length = P2.Dot(axis, axis);
            if (length < 1e-6f) return;
            int fromX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.Center.u, b.Center.u) - span) / Texel));
            int toX = Mathf.Min(_width - 1, Mathf.CeilToInt((Mathf.Max(a.Center.u, b.Center.u) + span) / Texel));
            int fromY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.Center.v, b.Center.v) - span) / Texel));
            int toY = Mathf.Min(_height - 1, Mathf.CeilToInt((Mathf.Max(a.Center.v, b.Center.v) + span) / Texel));
            for (var y = fromY; y <= toY; y++)
            for (var x = fromX; x <= toX; x++)
            {
                float u = (x + 0.5f) * Texel - a.Center.u, v = (y + 0.5f) * Texel - a.Center.v;
                var t = (u * axis.u + v * axis.v) / length;
                if (t < 0f && !openA || t > 1f && !openB) continue;
                var k = Mathf.Clamp01(t);
                float du = u - axis.u * k, dv = v - axis.v * k;
                var left = du * Mathf.Lerp(a.Left.u, b.Left.u, k) + dv * Mathf.Lerp(a.Left.v, b.Left.v, k) > 0f;
                var width = Mathf.Lerp(left ? a.LeftWidth : a.RightWidth, left ? b.LeftWidth : b.RightWidth, k);
                var bare = Mathf.Lerp(a.Base, b.Base, k);
                var across = Across(Mathf.Sqrt(du * du + dv * dv), width, bare);
                if (across > reach) continue;
                var i = y * _width + x;
                if (t >= 0f && t <= 1f && across < 1.52f) _laid[i] = true;
                var mark = (ushort)Mathf.Clamp(across / Grain, 0f, None - 1);
                if (mark >= _own[i]) continue;
                if (_own[i] == None) _touched.Add(i);
                _own[i] = mark;
            }
        }

        // The coordinate the strip itself carries at this distance: its ragged edge is at 1 (see PathRibbonBuilder.Across).
        internal static float Across(float distance, float width, float bare)
        {
            var ragged = width - bare;
            if (distance >= width) return 1f + (distance - width) / bare;
            var plain = distance / bare;
            if (plain <= 0.35f) return plain;
            var slope = bare + ragged / 0.65f;
            return slope < 0.1f ? distance / Mathf.Max(0.1f, width) : Mathf.Clamp01((distance + ragged * 0.35f / 0.65f) / slope);
        }

        /// <summary>Joins the paths, and widens the earth along every course a cart takes where they meet.</summary>
        internal void Draw(RoadTangle tangle)
        {
            _tangle = tangle;
            _drawing = new byte[_width * _height * 2];
            var far = new float[_width * _height];
            System.Threading.Tasks.Parallel.For(0, _height, y =>
            {
                for (var i = y * _width; i < (y + 1) * _width; i++)
                {
                    if (_first[i] == None)
                    {
                        far[i] = Reach;
                        _drawing[i * 2] = 255;
                        continue;
                    }

                    float a = _first[i] * Grain, meet = 0f;
                    if (_second[i] != None)
                    {
                        var b = _second[i] * Grain;
                        var h = Mathf.Max(0f, Bend - (b - a)) / Bend;
                        a -= h * h * Bend * 0.25f;
                        meet = 1f - RegionMath.SmoothStep(1.6f, 3f, b);
                    }

                    far[i] = a;
                    _drawing[i * 2] = (byte)Mathf.RoundToInt(Mathf.Clamp01(a / Reach) * 255f);
                    _drawing[i * 2 + 1] = (byte)Mathf.RoundToInt(meet * 255f);
                }
            });

            // The earth opens where carts turn from one road into another.
            foreach (var pair in _tangle.Open(_width, _height, Texel))
            {
                float a = far[pair.Key], h = Mathf.Max(0f, 0.8f - Mathf.Abs(pair.Value - a)) / 0.8f;
                a = Mathf.Min(a, pair.Value) - h * h * 0.2f;
                _drawing[pair.Key * 2] = (byte)Mathf.RoundToInt(Mathf.Clamp01(a / Reach) * 255f);
            }

            foreach (var (i, share) in _tangle.Shares(_width, _height, Texel))
                _drawing[i * 2 + 1] = (byte)Mathf.Max(_drawing[i * 2 + 1], Mathf.RoundToInt(share * 255f));

            _first = _second = _own = null;
        }

        /// <summary>The drawing: red how far the earth is, green how much two paths share the place.</summary>
        internal Texture2D Finish()
        {
            var texture = new Texture2D(_width, _height, TextureFormat.RG16, false, true)
            {
                name = "Terra batida do vale", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            texture.LoadRawTextureData(_drawing);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>World to drawing: xy its corner, zw one over its size.</summary>
        internal Vector4 Frame(RegionData data) =>
            new Vector4(data.originX, data.originZ, 1f / (_width * Texel), 1f / (_height * Texel));

        /// <summary>Cells of the terrain with earth that no strip covers: the open corners of a junction and the end of a path.</summary>
        internal IEnumerable<(int, int)> Bare(float cell)
        {
            var found = new HashSet<(int, int)>();
            for (var y = 0; y < _height; y++)
            for (var x = 0; x < _width; x++)
            {
                var i = y * _width + x;
                if (_laid[i] || _drawing[i * 2] > 1.46f / Reach * 255f || _tangle.Covers((x + 0.5f) * Texel, (y + 0.5f) * Texel)) continue;
                found.Add((Mathf.FloorToInt((x + 0.5f) * Texel / cell), Mathf.FloorToInt((y + 0.5f) * Texel / cell)));
            }

            _laid = null;
            _tangle = null;
            return found;
        }

        /// <summary>How far the earth is at a place (its edge at 1) and how much two paths share it.</summary>
        internal float At(float u, float v, out float meet)
        {
            float x = Mathf.Clamp(u / Texel - 0.5f, 0f, _width - 1.001f), y = Mathf.Clamp(v / Texel - 0.5f, 0f, _height - 1.001f);
            int i = (int)x, j = (int)y;
            float fx = x - i, fy = y - j;
            float Read(int channel)
            {
                int k = (j * _width + i) * 2 + channel, row = _width * 2;
                return Mathf.Lerp(Mathf.Lerp(_drawing[k], _drawing[k + 2], fx), Mathf.Lerp(_drawing[k + row], _drawing[k + row + 2], fx), fy) / 255f;
            }

            meet = Read(1);
            return Read(0) * Reach;
        }
    }
}
