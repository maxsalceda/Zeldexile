using UnityEngine;
using UnityEngine.Rendering;
using Zeldexile.World.Region;

namespace Zeldexile.World.Village
{
    /// <summary>
    /// A curtain on a rail behind which somebody changes: open it hangs gathered at one end; it runs around whoever stands
    /// inside, swells where an elbow touches it and goes back. The cloth is worked out only while it moves.
    /// Its axes are those of the person: x to the right, z where they look.
    /// </summary>
    internal sealed class DressingCorner : MonoBehaviour
    {
        /// <summary>The share of the rail that the gathered cloth takes.</summary>
        private const float Folded = 0.17f;
        /// <summary>From the rail to the hem and which cloth: 0 the field, 1 the narrow band, 2 the wide one. Two rows at each change keep its edge.</summary>
        private static readonly (float v, int cloth)[] Bolt = Cut();
        private static readonly int Rows = Bolt.Length - 1;

        private static (float, int)[] Cut()
        {
            var rows = new System.Collections.Generic.List<(float, int)> { (0f, 1), (0.035f, 1) };
            for (var i = 0; i <= 14; i++) rows.Add((Mathf.Lerp(0.035f, 0.80f, i / 14f), 0));
            foreach (var row in new[] { (0.80f, 1), (0.822f, 1), (0.822f, 0), (0.838f, 0), (0.838f, 2), (0.898f, 2), (0.898f, 0), (0.914f, 0), (0.914f, 1), (0.936f, 1), (0.936f, 0), (0.968f, 0), (1f, 0) }) rows.Add(row);
            return rows.ToArray();
        }

        private Vector3[] _path, _verts, _norms;
        private float[] _along;
        private float _length, _high, _low, _closed, _shownAt = -1f, _drag, _stir;
        private int _cols, _pleats;
        private Mesh _cloth;
        private MeshRenderer _shown;
        private bool _still, _drops;
        /// <summary>The ring with its cloth. In the tent it hangs over the only way out: while nobody changes it is hauled up flat against the canvas.</summary>
        private Transform _hoop, _kept;
        private Vector3 _keptAt;
        private Vector3[] _knots, _ties;
        private Transform[] _ropes;
        private static readonly Vector3 Hauled = new Vector3(-0.043f, 1.985f, 0f);
        private const float Pitch = -51.6f;

        /// <summary>Where the sword hangs by night, or null.</summary>
        internal (Vector3 at, Quaternion turn)? Hook { get; private set; }

        internal static DressingCorner Build(Spot spot, bool smith, Transform root)
        {
            var go = new GameObject(smith ? "Cortina do Jorge" : "Cortina do Cosme") { layer = 2 };
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(spot.At, Quaternion.Euler(0f, spot.Yaw, 0f));
            var corner = go.AddComponent<DressingCorner>();
            corner._high = smith ? 2.12f : 1.50f;
            corner._low = 0.045f;
            corner._drops = !smith;
            corner._hoop = new GameObject("Argola") { layer = 2 }.transform;
            corner._hoop.SetParent(go.transform, false);
            Vector3[] rail;
            if (smith)
            {
                // Out of the wall beside the foot of the bed, around, and back to the wall by the bench.
                const float wall = -0.642f, side = 0.42f, front = 0.40f, round = 0.20f;
                rail = new Vector3[20];
                rail[0] = new Vector3(-side, 0f, wall);
                for (var i = 0; i < 9; i++)
                {
                    var a = i / 8f * Mathf.PI * 0.5f;
                    rail[1 + i] = new Vector3(-side + round - round * Mathf.Cos(a), 0f, front - round + round * Mathf.Sin(a));
                    rail[10 + i] = new Vector3(side - round + round * Mathf.Sin(a), 0f, front - round + round * Mathf.Cos(a));
                }
                rail[19] = new Vector3(side, 0f, wall);
                corner.Piece("Varão", CampCraft.SmithRail(rail, corner._high, wall));
                // The stones of the wall come farther in than its boards: the cloth starts in front of them.
                rail[0].z = rail[19].z = -0.495f;
                var pegs = corner.Piece("Cavilhas", CampCraft.SwordPegs(0.10f, 0.150f));
                pegs.localPosition = new Vector3(0.27f, 1.52f, wall - 0.004f);
                corner.Hook = (go.transform.TransformPoint(new Vector3(0.27f, 1.565f, -0.490f)), go.transform.rotation * Quaternion.LookRotation(Vector3.back, Vector3.up));
            }
            else
            {
                rail = new Vector3[37];
                for (var i = 0; i < rail.Length; i++)
                {
                    // It starts on the side of the canvas, out of the way.
                    var a = (62f + i * 10f) * Mathf.Deg2Rad;
                    rail[i] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.36f;
                }
                corner.Piece("Aro", CampCraft.TentRing(rail, corner._high)).SetParent(corner._hoop, false);
                corner._knots = new Vector3[3];
                corner._ties = new Vector3[3];
                corner._ropes = new Transform[3];
                var rope = CampCraft.HoistRope();
                for (var k = 0; k < 3; k++)
                {
                    corner._knots[k] = new Vector3(-0.30f, 2.44f, 0.10f * (k - 1));
                    corner._ties[k] = rail[k * (rail.Length - 1) / 3] + Vector3.up * corner._high;
                    corner._ropes[k] = corner.Piece("Corda", rope);
                }
                corner.Piece("Nós", CampCraft.RidgeKnots(corner._knots));
            }
            corner._path = rail;
            corner._along = new float[rail.Length];
            for (var i = 1; i < rail.Length; i++) corner._along[i] = corner._along[i - 1] + Vector3.Distance(rail[i - 1], rail[i]);
            corner._length = corner._along[rail.Length - 1];
            corner.Weave(smith);
            corner.Hang();
            return corner;
        }

        private Transform Piece(string name, Mesh mesh)
        {
            var piece = new GameObject(name) { layer = 2 };
            piece.transform.SetParent(transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VillageLife.PropPaint;
            piece.AddComponent<LODGroup>().SetLODs(new[] { new LOD(0.012f, new Renderer[] { renderer }) });
            return piece.transform;
        }

        private void Weave(bool smith)
        {
            _pleats = Mathf.RoundToInt(_length / 0.125f);
            _cols = _pleats * 10;
            var row = _cols + 1;
            var count = row * (Rows + 1);
            _verts = new Vector3[count * 2];
            _norms = new Vector3[count * 2];
            var colours = new Color[count * 2];
            var uv = new Vector2[count * 2];
            var tris = new int[_cols * Rows * 12];
            var t = 0;
            for (var j = 0; j <= Rows; j++)
            for (var i = 0; i <= _cols; i++)
            {
                var k = j * row + i;
                float u = i / (float)_cols, v = Bolt[j].v;
                colours[k] = CampCraft.CurtainCloth(smith, Bolt[j].cloth);
                colours[k + count] = colours[k] * 0.86f;
                colours[k + count].a = colours[k].a;
                uv[k] = uv[k + count] = new Vector2(u, v);
                if (i == 0 || j == 0) continue;
                int a = k - row - 1, b = k - row, c = k, d = k - 1;
                foreach (var x in new[] { a, b, c, a, c, d }) tris[t++] = x;
                foreach (var x in new[] { a, c, b, a, d, c }) tris[t++] = x + count;
            }
            _cloth = new Mesh { name = "Cortina", hideFlags = HideFlags.HideAndDontSave };
            _cloth.MarkDynamic();
            _cloth.vertices = _verts;
            _cloth.normals = _norms;
            _cloth.colors = colours;
            _cloth.uv = uv;
            _cloth.uv2 = new Vector2[count * 2];
            _cloth.triangles = tris;
            var most = new Bounds(Vector3.up * (_high * 0.5f), new Vector3(1.4f, _high + 0.2f, 1.6f));
            _cloth.bounds = most;
            _shown = Piece("Pano", _cloth).GetComponent<MeshRenderer>();
            _shown.transform.SetParent(_hoop, false);
        }

        /// <summary>Hangs something from the ring, by a point of it, and it goes up and down with it.</summary>
        internal void Keep(Transform thing, Vector3 at)
        {
            _kept = thing;
            _keptAt = at;
            Haul(0f);
        }

        /// <summary>0 up against the canvas, 1 down over whoever changes.</summary>
        private void Haul(float down)
        {
            if (!_drops) return;
            var turn = Quaternion.Euler(0f, 0f, Mathf.Lerp(Pitch, 0f, down));
            var centre = Vector3.up * _high;
            _hoop.localRotation = turn;
            _hoop.localPosition = Vector3.Lerp(Hauled, centre, down) - turn * centre;
            for (var k = 0; k < _ropes.Length; k++)
            {
                var tie = _hoop.localPosition + turn * _ties[k];
                var up = _knots[k] - tie;
                _ropes[k].localPosition = tie;
                _ropes[k].localRotation = Quaternion.FromToRotation(Vector3.up, up);
                _ropes[k].localScale = new Vector3(1f, up.magnitude, 1f);
            }
            // What hangs from it stays plumb.
            if (_kept != null) _kept.localPosition = _hoop.localPosition + turn * _keptAt + Vector3.down * 0.12f;
        }

        private readonly Vector3[] _touch = new Vector3[8];
        private int _touches;

        /// <summary>0 gathered, 1 all around. "stir" is how much somebody moves behind it.</summary>
        internal void Set(float closed, float stir, float dt, Vector3[] limbs = null)
        {
            _touches = 0;
            if (limbs != null)
                foreach (var limb in limbs) _touch[_touches++] = transform.InverseTransformPoint(limb);
            var pace = dt > 1e-4f ? (closed - _closed) / dt : 0f;
            _closed = closed;
            // The hem comes after the rings and swings a little when they stop.
            _drag = Mathf.Lerp(_drag, pace, 1f - Mathf.Exp(-6f * dt));
            _stir = Mathf.Lerp(_stir, stir, 1f - Mathf.Exp(-5f * dt));
            var moves = _touches > 0 || Mathf.Abs(_drag) > 0.004f || _stir > 0.01f || Mathf.Abs(closed - _shownAt) > 1e-4f;
            if (!moves && _still) return;
            _still = !moves;
            if (_still) _drag = _stir = 0f;
            Hang();
        }

        private void Hang()
        {
            _shownAt = _closed;
            // The ring comes down first; then the cloth falls from it.
            var closed = _drops ? Mathf.Clamp01((_closed - 0.32f) / 0.68f) : _closed;
            Haul(Mathf.SmoothStep(0f, 1f, _closed / 0.38f));
            // Drawn up in a roll its folds lie closer than the shadow map can tell apart, and it would shade itself in blots.
            var open = !_drops || closed > 0.12f;
            _shown.shadowCastingMode = open ? ShadowCastingMode.On : ShadowCastingMode.Off;
            _shown.receiveShadows = open;
            int row = _cols + 1, count = row * (Rows + 1);
            // One runs along its rail; the other falls from the ring, where it waits drawn up in folds.
            var share = _drops ? 1f : Mathf.Lerp(Folded, 1f, closed);
            var low = _drops ? Mathf.Lerp(_high - 0.125f, _low, closed) : _low;
            float deep = _drops ? Mathf.Lerp(0.006f, 0.017f, closed) : Mathf.Lerp(0.046f, 0.017f, Mathf.Sqrt(closed)), clock = Time.time;
            for (var j = 0; j <= Rows; j++)
            {
                var v = Bolt[j].v;
                var y = Mathf.Lerp(_high + 0.014f, low, v);
                var drawn = _drops ? (1f - closed) * 0.034f * Mathf.Sin(Mathf.Clamp01(v * 1.12f) * Mathf.PI * 0.86f) : 0f;
                for (var i = 0; i <= _cols; i++)
                {
                    var u = i / (float)_cols;
                    var s = Mathf.Clamp(u * _length * share - (_drops ? 0f : _drag) * 0.075f * v * v * Mathf.Sin(u * Mathf.PI * 0.5f), 0f, _length);
                    var (at, outward) = On(s);
                    var wave = u * _pleats * Mathf.PI * 2f;
                    // Under the rail it lies close to it; the folds open on the way down, no two alike.
                    var fold = deep * Mathf.Lerp(0.30f, 1f, Mathf.SmoothStep(0f, 1f, v * 2.2f)) * (Mathf.Sin(wave) + 0.28f * Mathf.Sin(wave * 0.5f + 1.3f + v * 1.7f) + 0.16f * Mathf.Sin(wave * 2f + 0.6f));
                    var swell = 0f;
                    if (_stir > 0.01f)
                        for (var e = 0; e < 3; e++)
                        {
                            // An elbow, a shoulder, the hem of a shirt pulled over the head.
                            float where = 0.24f + 0.26f * e + 0.05f * Mathf.Sin(clock * (1.3f + 0.4f * e) + e), height = 0.40f + 0.12f * Mathf.Sin(clock * 1.9f + e * 2.1f), push = Mathf.Max(0f, Mathf.Sin(clock * (2.6f + 0.7f * e) + e * 2.4f));
                            float du = (u - where) / 0.075f, dv = (v - height) / 0.17f;
                            swell += 0.055f * push * Mathf.Exp(-du * du - dv * dv);
                        }
                    float body = drawn + swell * _stir, out1 = body, held = 0f;
                    // An arm that comes to the cloth takes it along: it never goes through. The folds go on over it, shallower.
                    for (var e = 0; e < _touches; e++)
                    {
                        float dy = _touch[e].y - y, dx = _touch[e].x - at.x, dz = _touch[e].z - at.z, deepest = dx * outward.x + dz * outward.z;
                        if (deepest < -0.12f || dy > 0.42f || dy < -0.42f) continue;
                        var near = Mathf.Sqrt(Mathf.Max(0f, dx * dx + dz * dz - deepest * deepest) + dy * dy);
                        var takes = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.08f, 0.42f, near));
                        var pushed = Mathf.Lerp(body, deepest + 0.116f, takes);
                        if (pushed <= out1) continue;
                        held = Mathf.Max(held, takes * Mathf.InverseLerp(0f, 0.03f, pushed - body));
                        out1 = pushed;
                    }
                    var p = at + outward * (out1 + fold * (1f - 0.5f * held));
                    p.y = y;
                    var k = j * row + i;
                    _verts[k] = _verts[k + count] = p;
                }
            }
            for (var j = 0; j <= Rows; j++)
            for (var i = 0; i <= _cols; i++)
            {
                var k = j * row + i;
                Vector3 du = _verts[i < _cols ? k + 1 : k] - _verts[i > 0 ? k - 1 : k], dv = _verts[Mathf.Min(j + 2, Rows) * row + i] - _verts[Mathf.Max(j - 2, 0) * row + i];
                var n = Vector3.Cross(du, dv).normalized;
                if (_drops && closed < 0.35f)
                {
                    // A roll takes the light as one body, not fold by fold: the toon light would cut it in teeth.
                    var outward = On(i / (float)_cols * _length).outward;
                    var round = (outward + Vector3.up * Mathf.Lerp(0.5f, -0.5f, Bolt[j].v)).normalized;
                    n = Vector3.Slerp(Vector3.Dot(n, outward) < 0f ? -round : round, n, closed / 0.35f);
                }
                _norms[k] = n;
                _norms[k + count] = -n;
            }
            _cloth.vertices = _verts;
            _cloth.normals = _norms;
        }

        private (Vector3 at, Vector3 outward) On(float s)
        {
            var i = 1;
            while (i < _along.Length - 1 && _along[i] < s) i++;
            var t = Mathf.InverseLerp(_along[i - 1], _along[i], s);
            var way = _path[i] - _path[i - 1];
            // The corner between two stretches is shared by both.
            var before = i > 1 ? _path[i - 1] - _path[i - 2] : way;
            var after = i < _path.Length - 1 ? _path[i + 1] - _path[i] : way;
            var along = Vector3.Slerp((before.normalized + way.normalized).normalized, (way.normalized + after.normalized).normalized, t);
            return (Vector3.Lerp(_path[i - 1], _path[i], t), new Vector3(-along.z, 0f, along.x));
        }

        private void OnDestroy()
        {
            if (_cloth != null) Destroy(_cloth);
        }
    }
}
