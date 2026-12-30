using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Measures the drawn hands against the drawn body and clothes, triangle corners against triangle corners and not the outline
    /// the arms are cleared with (<see cref="BodyOutline"/>): how deep the deepest point of each hand is inside.
    /// </summary>
    internal sealed class HandGauge
    {
        internal struct Reading
        {
            /// <summary>Metres the deepest point is inside, 0 when out; the share of the hand's points that are in by over 2 mm; metres of air when it is out.</summary>
            public float Deep, Share, Air;
            /// <summary>The mesh and the bone the deepest point is under.</summary>
            public string Where;
            /// <summary>More of the hand is in than the tip of one finger. A tip may pass behind something that hangs from the belt.</summary>
            public bool In => Deep > 0.008f && Share > 0.04f;
        }

        private sealed class Cloth
        {
            public SkinnedMeshRenderer Skin;
            public readonly Mesh Baked = new Mesh();
            public readonly List<int> Trunk = new List<int>();
            /// <summary>Corners of the triangles that are neither arm nor hand.</summary>
            public readonly List<int> Shell = new List<int>();
            public readonly List<int>[] Hand = { new List<int>(), new List<int>() };
        }

        private const float Cell = 0.03f, Near = 0.05f;
        private readonly KayaRig _kaya;
        private readonly List<Cloth> _all = new List<Cloth>();
        private readonly List<Vector3> _at = new List<Vector3>(), _out = new List<Vector3>();
        private readonly Dictionary<Vector3Int, List<(Vector3 p, Vector3 n, Cloth c, int v)>> _grid = new Dictionary<Vector3Int, List<(Vector3, Vector3, Cloth, int)>>();

        internal HandGauge(KayaRig kaya) => _kaya = kaya;

        /// <summary>Call after the clothes changed: only what is drawn counts, triangle by triangle.</summary>
        internal string Look()
        {
            foreach (var cloth in _all) Object.Destroy(cloth.Baked);
            _all.Clear();
            var names = "";
            foreach (var skin in _kaya.Drawn)
            {
                var cloth = new Cloth { Skin = skin };
                var mesh = skin.sharedMesh;
                var bones = skin.bones;
                var kind = new int[bones.Length];
                for (var b = 0; b < bones.Length; b++) kind[b] = Kind(bones[b]);
                var weights = mesh.boneWeights;
                var drawn = new bool[mesh.vertexCount];
                for (var s = 0; s < mesh.subMeshCount; s++)
                    foreach (var v in mesh.GetTriangles(s)) drawn[v] = true;
                int trunk = 0, hand = 0;
                for (var v = 0; v < drawn.Length; v++)
                {
                    if (!drawn[v]) continue;
                    var k = kind[weights[v].boneIndex0];
                    if (k == 1 && trunk++ % 2 == 0) cloth.Trunk.Add(v);
                    if (k >= 2 && hand++ % 5 == 0) cloth.Hand[k - 2].Add(v);
                }

                for (var s = 0; s < mesh.subMeshCount; s++)
                {
                    var corners = mesh.GetTriangles(s);
                    for (var t = 0; t < corners.Length; t += 3)
                        if (!OfTheArm(bones[weights[corners[t]].boneIndex0]))
                            for (var c = 0; c < 3; c++) cloth.Shell.Add(corners[t + c]);
                }

                if (cloth.Trunk.Count + cloth.Hand[0].Count + cloth.Hand[1].Count == 0) continue;
                names += (names == "" ? "" : ", ") + skin.name;
                _all.Add(cloth);
            }

            return names;
        }

        // 1: trunk and thighs; 2 and 3: left and right hand; 0: neither, loose cloth included.
        private static int Kind(Transform bone)
        {
            for (var t = bone; t != null; t = t.parent)
            {
                if (PetalSkirt.PrefixOf(t.name) != null) return 0;
                if (t.name.StartsWith("LeftHand")) return 2;
                if (t.name.StartsWith("RightHand")) return 3;
                if (t.name is "Hips" or "Spine" or "Spine1" or "Spine2" or "LeftUpLeg" or "RightUpLeg") return 1;
                if (t.name.EndsWith("Shoulder") || t.name.EndsWith("Arm") || t.name is "Neck" or "LeftLeg" or "RightLeg") return 0;
            }

            return 0;
        }

        private static bool OfTheArm(Transform bone)
        {
            for (var t = bone; t != null; t = t.parent)
                if (t.name.EndsWith("Shoulder") || t.name.EndsWith("Arm") || t.name.EndsWith("Hand")) return true;
            return false;
        }

        /// <summary>How many times the drawn trunk and legs close round a point: about 1 or more inside, about 0 outside and beside a flap. It looks at every triangle.</summary>
        internal float Winding(Vector3 p)
        {
            var sum = 0.0;
            foreach (var cloth in _all)
            {
                cloth.Baked.GetVertices(_at);
                var place = cloth.Skin.transform.localToWorldMatrix;
                p = cloth.Skin.transform.InverseTransformPoint(p);
                var turn = place.determinant < 0f ? -1.0 : 1.0;
                for (var t = 0; t < cloth.Shell.Count; t += 3)
                {
                    Vector3 a = _at[cloth.Shell[t]] - p, b = _at[cloth.Shell[t + 1]] - p, c = _at[cloth.Shell[t + 2]] - p;
                    double la = a.magnitude, lb = b.magnitude, lc = c.magnitude;
                    double up = Vector3.Dot(a, Vector3.Cross(b, c));
                    var down = la * lb * lc + Vector3.Dot(a, b) * lc + Vector3.Dot(b, c) * la + Vector3.Dot(c, a) * lb;
                    sum += turn * 2.0 * System.Math.Atan2(up, down);
                }

                p = place.MultiplyPoint3x4(p);
            }

            return (float)(sum / (4.0 * System.Math.PI));
        }

        /// <summary>At the end of a frame. Left, then right.</summary>
        internal Reading[] Read()
        {
            foreach (var list in _grid.Values) list.Clear();
            var hands = new[] { new List<Vector3>(), new List<Vector3>() };
            foreach (var cloth in _all)
            {
                cloth.Skin.BakeMesh(cloth.Baked, true);
                cloth.Baked.GetVertices(_at);
                cloth.Baked.GetNormals(_out);
                var place = cloth.Skin.transform.localToWorldMatrix;
                foreach (var v in cloth.Trunk)
                {
                    var p = place.MultiplyPoint3x4(_at[v]);
                    var key = Key(p);
                    if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = new List<(Vector3, Vector3, Cloth, int)>();
                    list.Add((p, place.MultiplyVector(_out[v]).normalized, cloth, v));
                }

                for (var i = 0; i < 2; i++)
                    foreach (var v in cloth.Hand[i]) hands[i].Add(place.MultiplyPoint3x4(_at[v]));
            }

            var readings = new Reading[2];
            for (var i = 0; i < 2; i++)
            {
                float deep = 0f, air = Near;
                var doubts = new List<(Vector3 p, float deep, Cloth cloth, int v)>();
                (Cloth cloth, int v) under = default, first = default;
                var inside = 0;
                foreach (var p in hands[i])
                {
                    var (found, off) = (Near * Near, float.NaN);
                    var key = Key(p);
                    for (var x = -2; x <= 2; x++)
                        for (var y = -2; y <= 2; y++)
                            for (var z = -2; z <= 2; z++)
                                if (_grid.TryGetValue(key + new Vector3Int(x, y, z), out var list))
                                    foreach (var (q, n, c, v) in list)
                                    {
                                        var d = (p - q).sqrMagnitude;
                                        if (d >= found) continue;
                                        (found, off, first) = (d, Vector3.Dot(p - q, n), (c, v));
                                    }

                    if (float.IsNaN(off)) continue;
                    if (off < 0f && !Within(p, key, Mathf.Sqrt(found) + 0.015f)) continue;
                    if (off < -0.002f) doubts.Add((p, -off, first.cloth, first.v));
                    if (off > 0f) air = Mathf.Min(air, Mathf.Sqrt(found));
                }

                // Beside a flap of one face the nearest corner looks away too. Where it reads deep, what is drawn has to close round the point.
                var check = doubts.Exists(d => d.deep > 0.008f);
                foreach (var d in doubts)
                {
                    if (check && Winding(d.p) < 0.5f) continue;
                    inside++;
                    if (d.deep > deep) (deep, under) = (d.deep, (d.cloth, d.v));
                }

                readings[i] = new Reading { Deep = deep, Share = hands[i].Count == 0 ? 0f : (float)inside / hands[i].Count, Air = deep > 0f ? 0f : air, Where = under.cloth == null ? "" : under.cloth.Skin.name + "/" + under.cloth.Skin.bones[under.cloth.Skin.sharedMesh.boneWeights[under.v].boneIndex0].name };
            }

            return readings;
        }

        /// <summary>Cloth with two faces has one that looks inwards: a point is inside when nearly all of what is round it says so.</summary>
        private bool Within(Vector3 p, Vector3Int key, float reach)
        {
            int says = 0, all = 0;
            for (var x = -2; x <= 2; x++)
                for (var y = -2; y <= 2; y++)
                    for (var z = -2; z <= 2; z++)
                        if (_grid.TryGetValue(key + new Vector3Int(x, y, z), out var list))
                            foreach (var (q, n, _, _) in list)
                            {
                                if ((p - q).sqrMagnitude > reach * reach) continue;
                                all++;
                                if (Vector3.Dot(p - q, n) < 0f) says++;
                            }

            return says > all * 0.8f;
        }

        private static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell));
    }
}
