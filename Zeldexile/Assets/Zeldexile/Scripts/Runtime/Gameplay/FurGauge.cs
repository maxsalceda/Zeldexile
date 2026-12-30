using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.Gameplay
{
    /// <summary>For the captures: how far every drawn point of a hand is from the drawn coat of an animal, in or out. Call at the end of the frame.</summary>
    internal sealed class FurGauge
    {
        private const float Side = 0.03f;
        private readonly List<(SkinnedMeshRenderer skin, Mesh baked)> _coats = new List<(SkinnedMeshRenderer, Mesh)>();
        private readonly List<(SkinnedMeshRenderer skin, Mesh baked, List<(int v, string bone)> hand, List<int> sleeve)> _arms =
            new List<(SkinnedMeshRenderer, Mesh, List<(int, string)>, List<int>)>();
        private readonly Dictionary<Vector3Int, List<Face>> _grid = new Dictionary<Vector3Int, List<Face>>();
        private readonly List<Vector3> _at = new List<Vector3>(), _out = new List<Vector3>();

        private struct Face
        {
            public Vector3 A, B, C, Na, Nb, Nc;
        }

        internal struct Reading
        {
            /// <summary>The deepest point of the hand and of the forearm in the coat, and the air under the nearest point of the hand (m).</summary>
            public float Deep, Sleeve, Air;
            public string Where;
        }

        internal FurGauge(KayaRig kaya, Transform animal, bool left)
        {
            foreach (var skin in animal.GetComponentsInChildren<SkinnedMeshRenderer>()) if (skin.enabled) _coats.Add((skin, new Mesh()));
            var side = left ? "Left" : "Right";
            foreach (var skin in kaya.Drawn)
            {
                var weights = skin.sharedMesh.boneWeights;
                var bones = skin.bones;
                var drawn = new bool[weights.Length];
                for (var s = 0; s < skin.sharedMesh.subMeshCount; s++) foreach (var v in skin.sharedMesh.GetTriangles(s)) drawn[v] = true;
                var hand = new List<(int, string)>();
                var sleeve = new List<int>();
                for (var v = 0; v < weights.Length; v++)
                {
                    if (!drawn[v]) continue;
                    for (var b = bones[weights[v].boneIndex0]; b != null; b = b.parent)
                    {
                        if (b.name.StartsWith(side + "Hand")) { hand.Add((v, b.name)); break; }
                        if (b.name == side + "ForeArm") { sleeve.Add(v); break; }
                        if (b.name == side + "Arm" || b == kaya.transform) break;
                    }
                }
                if (hand.Count + sleeve.Count > 0) _arms.Add((skin, new Mesh(), hand, sleeve));
            }
        }

        internal Reading Read()
        {
            _grid.Clear();
            foreach (var (skin, baked) in _coats)
            {
                skin.BakeMesh(baked, true);
                baked.GetVertices(_at);
                baked.GetNormals(_out);
                var to = skin.transform.localToWorldMatrix;
                for (var i = 0; i < _at.Count; i++) (_at[i], _out[i]) = (to.MultiplyPoint3x4(_at[i]), to.MultiplyVector(_out[i]).normalized);
                var faces = baked.triangles;
                for (var f = 0; f < faces.Length; f += 3)
                {
                    int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                    var face = new Face { A = _at[a], B = _at[b], C = _at[c], Na = _out[a], Nb = _out[b], Nc = _out[c] };
                    Vector3Int from = Key(Vector3.Min(face.A, Vector3.Min(face.B, face.C))), last = Key(Vector3.Max(face.A, Vector3.Max(face.B, face.C)));
                    for (var x = from.x; x <= last.x; x++)
                        for (var y = from.y; y <= last.y; y++)
                            for (var z = from.z; z <= last.z; z++)
                            {
                                var key = new Vector3Int(x, y, z);
                                if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = new List<Face>();
                                list.Add(face);
                            }
                }
            }
            var reading = new Reading { Air = 9f, Where = "" };
            foreach (var (skin, baked, hand, sleeve) in _arms)
            {
                skin.BakeMesh(baked, true);
                baked.GetVertices(_at);
                var to = skin.transform.localToWorldMatrix;
                foreach (var (v, bone) in hand)
                {
                    if (!Off(to.MultiplyPoint3x4(_at[v]), out var off)) continue;
                    if (-off > reading.Deep) (reading.Deep, reading.Where) = (-off, bone);
                    reading.Air = Mathf.Min(reading.Air, Mathf.Max(0f, off));
                }
                foreach (var v in sleeve) if (Off(to.MultiplyPoint3x4(_at[v]), out var off)) reading.Sleeve = Mathf.Max(reading.Sleeve, -off);
            }
            return reading;
        }

        private static Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / Side);

        // The weights of the point of a face that is nearest (Ericson, Real-Time Collision Detection, 5.1.5).
        private static Vector3 Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a, bp = p - b, cp = p - c;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return new Vector3(1f, 0f, 0f);
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return new Vector3(0f, 1f, 0f);
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return new Vector3(1f - d1 / (d1 - d3), d1 / (d1 - d3), 0f);
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return new Vector3(0f, 0f, 1f);
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return new Vector3(1f - d2 / (d2 - d6), 0f, d2 / (d2 - d6));
            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) { var t = (d4 - d3) / (d4 - d3 + d5 - d6); return new Vector3(0f, 1f - t, t); }
            var sum = va + vb + vc;
            return sum <= 0f ? new Vector3(1f, 0f, 0f) : new Vector3(va / sum, vb / sum, vc / sum);
        }

        private bool Off(Vector3 p, out float off)
        {
            var best = 9f;
            off = 0f;
            var key = Key(p);
            for (var x = -1; x <= 1; x++)
                for (var y = -1; y <= 1; y++)
                    for (var z = -1; z <= 1; z++)
                        if (_grid.TryGetValue(key + new Vector3Int(x, y, z), out var list))
                            foreach (var face in list)
                            {
                                var w = Nearest(p, face.A, face.B, face.C);
                                var away = p - (face.A * w.x + face.B * w.y + face.C * w.z);
                                var d = away.sqrMagnitude;
                                if (d >= best) continue;
                                best = d;
                                off = Mathf.Sqrt(d) * (Vector3.Dot(away, face.Na * w.x + face.Nb * w.y + face.Nc * w.z) < 0f ? -1f : 1f);
                            }
            // In a fold the nearest face may look inwards. Whoever has no coat over it is not in it.
            if (best < 9f && off < 0f && !Covered(p)) off = -off;
            return best < 9f;
        }

        private bool Covered(Vector3 p)
        {
            var key = Key(p);
            for (var y = 0; y < 14; y++)
                if (_grid.TryGetValue(key + new Vector3Int(0, y, 0), out var list))
                    foreach (var face in list)
                    {
                        Vector3 a = face.A - p, b = face.B - p, c = face.C - p;
                        float u = b.x * c.z - b.z * c.x, v = c.x * a.z - c.z * a.x, w = a.x * b.z - a.z * b.x, sum = u + v + w;
                        if (Mathf.Abs(sum) < 1e-12f || u * sum < 0f || v * sum < 0f || w * sum < 0f) continue;
                        if ((a.y * u + b.y * v + c.y * w) / sum > 0f) return true;
                    }
            return false;
        }
    }
}
