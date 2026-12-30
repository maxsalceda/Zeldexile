using System;
using System.Collections.Generic;

namespace Zeldexile.Domain.Regions
{
    /// <summary>
    /// The closed rock of the ranges, corner by corner of the ground: where nobody holds or stands, and which way whoever
    /// lands there slides. Every corner knows its way down to the land, always on its own side of the crest, so the push
    /// never leads over the mountain and never into a hollow it cannot leave.
    /// </summary>
    public sealed class ShedField
    {
        /// <summary>From this much barrier on (TerrainSample.Barrier) the rock sheds.</summary>
        public const float Closed = 0.5f;
        /// <summary>A metre climbed on the way out counts as this many on the level.</summary>
        private const float Uphill = 200f;
        /// <summary>Steps ahead along the way out the slide aims at (cells).</summary>
        private const int Ahead = 2;
        private const float CrestStep = 10f;

        private readonly HeightField _field;
        private readonly bool[] _sheds;
        private readonly float[] _left;
        private readonly int[] _next, _drains;
        private readonly sbyte[] _side;
        private readonly List<P2[]> _crests = new List<P2[]>();

        /// <summary>
        /// Null in a region without ranges. Raises the hollows of the closed rock in the field, so that every slope of it leads
        /// out: only before anything is built on that ground.
        /// </summary>
        public static ShedField Of(RegionTerrain terrain, HeightField field) => terrain.Ranges.Count == 0 ? null : new ShedField(terrain, field);

        private ShedField(RegionTerrain terrain, HeightField field)
        {
            _field = field;
            _sheds = new bool[field.Samples.Length];
            _left = new float[field.Samples.Length];
            _next = new int[field.Samples.Length];
            _drains = new int[field.Samples.Length];
            foreach (var range in terrain.Ranges) _crests.AddRange(CrestsOf(range));
            Close();
            var side = _side = new sbyte[_sheds.Length];
            for (var k = 0; k < _sheds.Length; k++)
                if (_sheds[k]) side[k] = (sbyte)SideOf(k % field.CountU * field.Cell, k / field.CountU * field.Cell);
            Fill(side);
            Drain(side);
            for (var k = 0; k < _sheds.Length; k++)
                for (int to = k, n = 0; _next[to] >= 0 && n < 400; n++) _drains[to = _next[to]]++;
        }

        /// <summary>How much the deepest hollow was raised (m).</summary>
        public float Filled { get; private set; }

        /// <summary>The lines of the ridge as it came out, one stretch between two clefts each.</summary>
        public IReadOnlyList<P2[]> Crests => _crests;

        public bool Sheds(int i, int j) => i >= 0 && j >= 0 && i < _field.CountU && j < _field.CountV && _sheds[j * _field.CountU + i];

        /// <summary>The closed rock reaches a spot, or comes nearer than a distance.</summary>
        public bool Near(float u, float v, float reach = 0f)
        {
            var c = _field.Cell;
            for (var j = (int)Math.Round((v - reach) / c); j <= (int)Math.Round((v + reach) / c); j++)
            for (var i = (int)Math.Round((u - reach) / c); i <= (int)Math.Round((u + reach) / c); i++)
                if (Sheds(i, j)) return true;
            return false;
        }

        /// <summary>Closed rock all around a spot, up to a distance: no open land there and none beside it.</summary>
        public bool Inside(float u, float v, float reach = 0f)
        {
            var c = _field.Cell;
            for (var j = (int)Math.Floor((v - reach) / c); j <= (int)Math.Ceiling((v + reach) / c); j++)
            for (var i = (int)Math.Floor((u - reach) / c); i <= (int)Math.Ceiling((u + reach) / c); i++)
                if (!Sheds(Math.Max(0, Math.Min(_field.CountU - 1, i)), Math.Max(0, Math.Min(_field.CountV - 1, j)))) return false;
            return true;
        }

        /// <summary>The foot of a gully much of the rock drains through: a stone there would shut in whoever slides down.</summary>
        public bool Mouth(float u, float v, float reach)
        {
            var c = _field.Cell;
            for (var j = Math.Max(0, (int)Math.Floor((v - reach) / c)); j <= Math.Min(_field.CountV - 1, (int)Math.Ceiling((v + reach) / c)); j++)
            for (var i = Math.Max(0, (int)Math.Floor((u - reach) / c)); i <= Math.Min(_field.CountU - 1, (int)Math.Ceiling((u + reach) / c)); i++)
                if (_drains[j * _field.CountU + i] > 25) return true;
            return false;
        }

        /// <summary>The way out from a spot, and how much of it is left (metres, climbs counted dear). False on open land.</summary>
        public bool Way(float u, float v, out P2 way, out float left)
        {
            var c = _field.Cell;
            int i = (int)Math.Floor(u / c), j = (int)Math.Floor(v / c);
            way = default;
            left = 0f;
            var at = -1;
            var near = float.MaxValue;
            var side = SideOf(u, v);
            for (var y = j; y <= j + 1; y++)
            for (var x = i; x <= i + 1; x++)
            {
                if (!Sheds(x, y)) continue;
                var d = (x * c - u) * (x * c - u) + (y * c - v) * (y * c - v);
                // Beside the ridge the corners of the other side lead into it.
                if (_side[y * _field.CountU + x] * side < 0) d += 100f;
                if (d >= near) continue;
                near = d;
                at = y * _field.CountU + x;
            }

            if (at < 0 || _next[at] < 0) return false;
            var to = at;
            for (var k = 0; k < Ahead && _next[to] >= 0; k++) to = _next[to];
            way = (new P2(to % _field.CountU * c, to / _field.CountU * c) - new P2(u, v)).Normalized;
            // Between two corners what is left keeps falling as he advances.
            left = _left[at] + P2.Dot(way, new P2(at % _field.CountU * c, at / _field.CountU * c) - new P2(u, v));
            return true;
        }

        /// <summary>Which side of the ridge a spot is on: 1 to its left, -1 to its right, 0 in a cleft or away from the range.</summary>
        public int SideOf(float u, float v)
        {
            var p = new P2(u, v);
            var near = float.MaxValue;
            var side = 0;
            foreach (var crest in _crests)
                for (var k = 0; k + 1 < crest.Length; k++)
                {
                    P2 a = crest[k], run = crest[k + 1] - a;
                    var t = P2.Dot(p - a, run) / P2.Dot(run, run);
                    // Past the end of a stretch there is no ridge; inside a bend the nearer leg decides.
                    if (t < 0f && k == 0 || t > 1f && k + 2 == crest.Length) continue;
                    var held = Math.Max(0f, Math.Min(1f, t));
                    var d = P2.Distance(p, a + run * held);
                    if (d >= near) continue;
                    near = d;
                    side = P2.Cross(run, p - a) >= 0f ? 1 : -1;
                }
            return side;
        }

        /// <summary>Where the ridge of a range really runs: from one end to the other by the highest ground, in short steps.</summary>
        private IEnumerable<P2[]> CrestsOf(MountainRange range)
        {
            const int lanes = 17;
            const float lane = 2.5f;
            var count = Math.Max(2, (int)(range.Spine.Length / CrestStep));
            var spots = new P2[count + 1, lanes];
            var best = new float[count + 1, lanes];
            var from = new int[count + 1, lanes];
            for (var k = 0; k <= count; k++)
            {
                var p = range.Spine.At(range.Spine.Length * k / count, out var dir);
                for (var n = 0; n < lanes; n++)
                {
                    var q = spots[k, n] = p + dir.Left * ((n - lanes / 2) * lane);
                    var high = _field.Bare(q.u, q.v);
                    best[k, n] = k == 0 ? high : float.MinValue;
                    if (k == 0) continue;
                    for (var m = Math.Max(0, n - 3); m <= Math.Min(lanes - 1, n + 3); m++)
                    {
                        var sum = best[k - 1, m] + high - 0.6f * (n - m) * (n - m);
                        if (sum <= best[k, n]) continue;
                        best[k, n] = sum;
                        from[k, n] = m;
                    }
                }
            }

            var at = 0;
            for (var n = 1; n < lanes; n++) if (best[count, n] > best[count, at]) at = n;
            var line = new P2[count + 1];
            for (var k = count; k >= 0; at = from[k, at], k--) line[k] = spots[k, at];

            var stretch = new List<P2>();
            for (var k = 0; k < count; k++)
            for (var part = 0; part < 4; part++)
            {
                var p = P2.Lerp(line[k], line[k + 1], part / 4f);
                if (!range.InCleft(p)) stretch.Add(p);
                else if (stretch.Count > 0)
                {
                    if (stretch.Count > 1) yield return stretch.ToArray();
                    stretch.Clear();
                }
            }
            if (stretch.Count > 1) yield return stretch.ToArray();
        }

        /// <summary>Closed is the rock itself and any pocket of open land it shuts in.</summary>
        private void Close()
        {
            int w = _field.CountU, h = _field.CountV;
            var open = new bool[_sheds.Length];
            var queue = new Queue<int>();
            void Enter(int k)
            {
                if (open[k] || _field.Samples[k].Barrier >= Closed) return;
                open[k] = true;
                queue.Enqueue(k);
            }

            for (var i = 0; i < w; i++)
            {
                Enter(i);
                Enter((h - 1) * w + i);
            }

            while (queue.Count > 0)
            {
                var k = queue.Dequeue();
                int i = k % w, j = k / w;
                if (i > 0) Enter(k - 1);
                if (i < w - 1) Enter(k + 1);
                if (j > 0) Enter(k - w);
                if (j < h - 1) Enter(k + w);
            }

            for (var k = 0; k < _sheds.Length; k++) _sheds[k] = !open[k];
        }

        private bool OpenBeside(int k)
        {
            int i = k % _field.CountU, j = k / _field.CountU;
            return !_sheds[k] && (Sheds(i + 1, j) || Sheds(i - 1, j) || Sheds(i, j + 1) || Sheds(i, j - 1));
        }

        /// <summary>From the lowest rim upwards, no corner of the closed rock stays lower than the way that leads out of it.</summary>
        private void Fill(sbyte[] side)
        {
            const float lean = 0.12f;
            int w = _field.CountU, h = _field.CountV;
            var known = new bool[_sheds.Length];
            var line = new SortedSet<(float high, int at)>();
            for (var k = 0; k < _sheds.Length; k++)
                if (OpenBeside(k))
                {
                    known[k] = true;
                    line.Add((_field.Samples[k].H, k));
                }

            while (line.Count > 0)
            {
                var first = line.Min;
                line.Remove(first);
                int from = first.at, i = from % w, j = from / w;
                for (var y = Math.Max(0, j - 1); y <= Math.Min(h - 1, j + 1); y++)
                for (var x = Math.Max(0, i - 1); x <= Math.Min(w - 1, i + 1); x++)
                {
                    var k = y * w + x;
                    if (known[k] || !_sheds[k] || _sheds[from] && side[k] * side[from] < 0) continue;
                    known[k] = true;
                    ref var corner = ref _field.Samples[k];
                    var least = first.high + lean * _field.Cell * (x != i && y != j ? 1.414f : 1f);
                    if (corner.H < least && corner.Water == WaterKind.None)
                    {
                        Filled = Math.Max(Filled, least - corner.H);
                        corner.H = least;
                    }

                    line.Add((corner.H, k));
                }
            }
        }

        /// <summary>From the open land inwards, the cheapest way out of every corner of the closed rock.</summary>
        private void Drain(sbyte[] side)
        {
            int w = _field.CountU, h = _field.CountV;
            var line = new SortedSet<(float cost, int at)>();
            for (var k = 0; k < _sheds.Length; k++)
            {
                _next[k] = -1;
                _left[k] = _sheds[k] ? float.MaxValue : 0f;
            }

            void Reach(int from)
            {
                int i = from % w, j = from / w;
                for (var y = Math.Max(0, j - 1); y <= Math.Min(h - 1, j + 1); y++)
                for (var x = Math.Max(0, i - 1); x <= Math.Min(w - 1, i + 1); x++)
                {
                    var k = y * w + x;
                    if (!_sheds[k] || _sheds[from] && side[k] * side[from] < 0) continue;
                    var run = _field.Cell * (x != i && y != j ? 1.414f : 1f);
                    var cost = _left[from] + run + Uphill * Math.Max(0f, _field.Samples[from].H - _field.Samples[k].H);
                    if (cost >= _left[k]) continue;
                    line.Remove((_left[k], k));
                    _left[k] = cost;
                    _next[k] = from;
                    line.Add((cost, k));
                }
            }

            for (var k = 0; k < _sheds.Length; k++)
                if (OpenBeside(k)) Reach(k);
            while (line.Count > 0)
            {
                var first = line.Min;
                line.Remove(first);
                Reach(first.at);
            }
        }
    }
}
