using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    /// <summary>
    /// Kaya's hands on the skin the game draws, from the open hand to the fist, as the animator closes them (the "Dedos"
    /// joints). What HeroHandTests asks of the old hero's fitted hands is asked here of the sculpted ones: every finger
    /// folds toward the palm and comes to rest on it, the thumb closes last over the index and middle fingers, nothing
    /// sinks into anything else, and the two hands do the same.
    /// </summary>
    public sealed class KayaHandTests
    {
        private static readonly string[] Digits = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
        private const int Thumb = 4, Palm = 5;

        private sealed class Hand
        {
            public string Side;
            public Transform Wrist, Fold;
            public readonly Transform[,] Joints = new Transform[5, 4];
            // Every vertex the hand and its fingers carry, whose it is (Digits, or the palm) and how far along it lies:
            // 1 at the second joint, 2 at the third.
            public readonly List<int> Skin = new List<int>();
            public int[] Owner;
            public float[] Along;
            public Vector3 Out, Up, Across;

            /// <summary>Out of the palm, up to the knuckles, and across toward the index on either hand.</summary>
            public void Frame(Vector3 channel)
            {
                var wrist = Wrist.position;
                var knuckles = (Joints[0, 0].position + Joints[1, 0].position + Joints[2, 0].position + Joints[3, 0].position) * 0.25f;
                Out = Vector3.Cross(Joints[0, 0].position - wrist, Joints[3, 0].position - wrist).normalized;
                if (Vector3.Dot(channel - (wrist + knuckles) * 0.5f, Out) < 0f) Out = -Out;
                Up = Vector3.ProjectOnPlane(knuckles - wrist, Out).normalized;
                Across = Vector3.Cross(Out, Up);
                if (Vector3.Dot(Joints[0, 0].position - Joints[3, 0].position, Across) < 0f) Across = -Across;
            }

            public Vector3 Local(Vector3 world)
            {
                var d = world - Wrist.position;
                return new Vector3(Vector3.Dot(d, Across), Vector3.Dot(d, Up), Vector3.Dot(d, Out));
            }
        }

        /// <summary>The nearest of a set of points, looked up in cells.</summary>
        private sealed class Near
        {
            private const float Cell = 0.004f;
            private readonly Dictionary<Vector3Int, List<int>> _cells = new Dictionary<Vector3Int, List<int>>();
            private readonly Vector3[] _points;

            public Near(Vector3[] points, IEnumerable<int> members)
            {
                _points = points;
                foreach (var v in members)
                {
                    var c = Vector3Int.FloorToInt(points[v] / Cell);
                    if (!_cells.TryGetValue(c, out var list)) _cells[c] = list = new List<int>();
                    list.Add(v);
                }
            }

            public int Find(Vector3 p, float reach, System.Func<int, bool> keep, out float distance)
            {
                var c = Vector3Int.FloorToInt(p / Cell);
                var n = Mathf.CeilToInt(reach / Cell);
                var best = reach * reach;
                var found = -1;
                for (var x = -n; x <= n; x++)
                for (var y = -n; y <= n; y++)
                for (var z = -n; z <= n; z++)
                {
                    if (!_cells.TryGetValue(c + new Vector3Int(x, y, z), out var list)) continue;
                    foreach (var v in list)
                    {
                        var d = (_points[v] - p).sqrMagnitude;
                        if (d >= best || !keep(v)) continue;
                        best = d;
                        found = v;
                    }
                }

                distance = Mathf.Sqrt(best);
                return found;
            }
        }

        private static (Vector3[] points, Vector3[] normals) Bake(SkinnedMeshRenderer skin)
        {
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var points = mesh.vertices;
            var normals = mesh.normals;
            Object.DestroyImmediate(mesh);
            var place = skin.transform.localToWorldMatrix;
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = place.MultiplyPoint3x4(points[i]);
                normals[i] = place.MultiplyVector(normals[i]).normalized;
            }

            return (points, normals);
        }

        /// <summary>
        /// How many times the skin of the hand goes round a point: near 0 outside it, 1 inside. The hand is open at the
        /// wrist, which from the fingers is a hundredth of the view.
        /// </summary>
        private static float Winding(Vector3 p, Vector3[] points, List<int> triangles)
        {
            double sum = 0d;
            for (var t = 0; t < triangles.Count; t += 3)
            {
                Vector3 a = points[triangles[t]] - p, b = points[triangles[t + 1]] - p, c = points[triangles[t + 2]] - p;
                float la = a.magnitude, lb = b.magnitude, lc = c.magnitude;
                sum += 2d * System.Math.Atan2(Vector3.Dot(a, Vector3.Cross(b, c)),
                    la * lb * lc + Vector3.Dot(a, b) * lc + Vector3.Dot(b, c) * la + Vector3.Dot(c, a) * lb);
            }

            return Mathf.Abs((float)(sum / (4d * System.Math.PI)));
        }

        private static float Weight(BoneWeight w, bool[] on) =>
            (on[w.boneIndex0] ? w.weight0 : 0f) + (on[w.boneIndex1] ? w.weight1 : 0f) +
            (on[w.boneIndex2] ? w.weight2 : 0f) + (on[w.boneIndex3] ? w.weight3 : 0f);

        private static Hand Read(CharacterRig rig, KayaRig kaya, SkinnedMeshRenderer skin, Vector3[] rest, bool left)
        {
            var hand = new Hand { Side = left ? "Left" : "Right", Wrist = left ? rig.WristL : rig.WristR, Fold = left ? rig.FingersL : rig.FingersR };
            var bones = skin.bones;
            var weights = skin.sharedMesh.boneWeights;
            // The half joints of a finger are its own bones too ("LeftHandIndex2Half").
            var on = new bool[6][];
            for (var d = 0; d < 5; d++)
            {
                var name = hand.Side + "Hand" + Digits[d];
                on[d] = bones.Select(b => b.name.StartsWith(name)).ToArray();
                for (var k = 0; k < 4; k++) hand.Joints[d, k] = kaya.Bones[name + (k + 1)];
            }

            on[Palm] = bones.Select(b => b.name == hand.Side + "Hand").ToArray();
            hand.Owner = new int[rest.Length];
            hand.Along = new float[rest.Length];
            for (var v = 0; v < rest.Length; v++)
            {
                hand.Owner[v] = -1;
                float total = 0f, top = 0f;
                for (var d = 0; d < 6; d++)
                {
                    var share = Weight(weights[v], on[d]);
                    total += share;
                    if (share <= top) continue;
                    top = share;
                    hand.Owner[v] = d;
                }

                if (total < 0.5f)
                {
                    hand.Owner[v] = -1;
                    continue;
                }

                hand.Skin.Add(v);
                if (hand.Owner[v] == Palm) continue;
                var best = float.MaxValue;
                for (var k = 0; k < 3; k++)
                {
                    var a = hand.Joints[hand.Owner[v], k].position;
                    var step = hand.Joints[hand.Owner[v], k + 1].position - a;
                    var t = Vector3.Dot(rest[v] - a, step) / step.sqrMagnitude;
                    var off = (rest[v] - a - step * Mathf.Clamp(t, k == 0 ? -1f : 0f, k == 2 ? 2f : 1f)).sqrMagnitude;
                    if (off >= best) continue;
                    best = off;
                    hand.Along[v] = k + t;
                }
            }

            return hand;
        }

        /// <summary>What one hand looks like at one fold, in millimetres and degrees.</summary>
        private sealed class Shape
        {
            // By finger: where its tip is and how far it came from the open hand (across, up, out of the palm), how far
            // the knuckle folded, how deep its skin sinks into the rest of the hand, and how far its end is from the palm (30: that or more).
            public readonly Vector3[] Tip = new Vector3[5], Moved = new Vector3[5];
            public readonly float[] Knuckle = new float[5], Sunk = new float[5], Clear = new float[5];
            public readonly string[] Into = new string[5];
            public readonly float[] Apart = new float[3];
            public float ThumbFold, ThumbOver;
        }

        /// <summary>
        /// Closes both hands fold by fold, as the animator does, and measures them on the skin drawn. <paramref name="see"/>
        /// receives the fold, the hand (0 left, 1 right) and its shape.
        /// </summary>
        private static IEnumerator Close(float[] folds, System.Action<float, int, Shape> see)
        {
            var holder = new GameObject("Mãos do Kaya");
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Kaya));
                var kaya = rig.GetComponent<KayaRig>();
                var skin = kaya.Renderer("corpo");
                rig.FingersL.localRotation = rig.FingersR.localRotation = Quaternion.identity;
                yield return null;
                yield return null;
                var (rest, _) = Bake(skin);
                var all = skin.sharedMesh.triangles;
                var hands = new[] { Read(rig, kaya, skin, rest, true), Read(rig, kaya, skin, rest, false) };
                var channels = new[] { kaya.Socket("Encaixe_MaoE"), kaya.Socket("Encaixe_MaoD") };
                var tips = new List<int>[2, 5];
                var open = new Vector3[2, 5];
                var stretched = new Vector3[2, 5];
                var thumb = new Quaternion[2];
                var triangles = new[] { new List<int>(), new List<int>() };
                for (var h = 0; h < 2; h++)
                {
                    var hand = hands[h];
                    hand.Frame(channels[h].position);
                    thumb[h] = Quaternion.Inverse(hand.Wrist.rotation) * hand.Joints[Thumb, 2].rotation;
                    for (var t = 0; t < all.Length; t += 3)
                        if (hand.Owner[all[t]] >= 0 && hand.Owner[all[t + 1]] >= 0 && hand.Owner[all[t + 2]] >= 0)
                            triangles[h].AddRange(new[] { all[t], all[t + 1], all[t + 2] });
                    for (var d = 0; d < 5; d++)
                    {
                        var own = hand.Skin.Where(v => hand.Owner[v] == d).ToList();
                        Assert.That(own.Count, Is.GreaterThan(300), $"{hand.Side} {Digits[d]} skin");
                        var end = hand.Joints[d, 3].position;
                        var along = (end - hand.Joints[d, 2].position).normalized;
                        var far = own.Max(v => Vector3.Dot(rest[v] - end, along));
                        tips[h, d] = own.Where(v => Vector3.Dot(rest[v] - end, along) >= far - 0.004f).ToList();
                        open[h, d] = hand.Local(Centre(rest, tips[h, d]));
                        stretched[h, d] = hand.Local(hand.Joints[d, 1].position) - hand.Local(hand.Joints[d, 0].position);
                    }
                }

                foreach (var fold in folds)
                {
                    rig.FingersL.localRotation = rig.FingersR.localRotation = Quaternion.Euler(-fold, 0f, 0f);
                    yield return null;
                    yield return null;
                    var (now, normals) = Bake(skin);
                    for (var h = 0; h < 2; h++)
                    {
                        var hand = hands[h];
                        hand.Frame(channels[h].position);
                        var near = new Near(now, hand.Skin);
                        var shape = new Shape { ThumbFold = Quaternion.Angle(thumb[h], Quaternion.Inverse(hand.Wrist.rotation) * hand.Joints[Thumb, 2].rotation) };
                        for (var d = 0; d < 5; d++)
                        {
                            shape.Tip[d] = hand.Local(Centre(now, tips[h, d])) * 1000f;
                            shape.Moved[d] = shape.Tip[d] - open[h, d] * 1000f;
                            shape.Knuckle[d] = Vector3.Angle(stretched[h, d], hand.Local(hand.Joints[d, 1].position) - hand.Local(hand.Joints[d, 0].position));
                            Sink(hand, d, now, normals, near, triangles[h], shape);
                            shape.Clear[d] = 30f;
                            foreach (var p in hand.Skin)
                            {
                                if (hand.Owner[p] != d || hand.Along[p] < 2.3f) continue;
                                var q = near.Find(now[p], 0.03f, v => hand.Owner[v] == Palm, out var gap);
                                if (q < 0) continue;
                                var side = Vector3.Dot(now[p] - now[q], normals[q]);
                                shape.Clear[d] = Mathf.Min(shape.Clear[d], (side < 0f ? side : gap) * 1000f);
                            }
                        }

                        for (var d = 0; d < 3; d++)
                            shape.Apart[d] = Gap(hand, now, near, v => hand.Owner[v] == d && hand.Along[v] > 2.2f, v => hand.Owner[v] == d + 1 && hand.Along[v] > 2.2f);
                        shape.ThumbOver = Gap(hand, now, near, v => hand.Owner[v] == Thumb && hand.Along[v] > 2f, v => hand.Owner[v] < 2);
                        Debug.Log($"Kaya hand {hand.Side} at {fold}: " + string.Join("; ", Enumerable.Range(0, 5).Select(d =>
                                      $"{Digits[d]} tip {shape.Tip[d].ToString("F1")}, knuckle {shape.Knuckle[d]:F1}, sunk {shape.Sunk[d]:F2} {shape.Into[d]}, off the palm {shape.Clear[d]:F1}")) +
                                  $"; ends apart {string.Join(" ", shape.Apart.Select(a => a.ToString("F1")))}; thumb fold {shape.ThumbFold:F1}, over the fingers {shape.ThumbOver:F1}");
                        see(fold, h, shape);
                    }
                }
            }
            finally
            {
                Object.Destroy(holder);
            }
        }

        /// <summary>The narrowest gap between two parts of a hand (mm), or 20 when they are farther apart than that.</summary>
        private static float Gap(Hand hand, Vector3[] now, Near near, System.Func<int, bool> from, System.Func<int, bool> to)
        {
            var least = 0.02f;
            foreach (var p in hand.Skin)
                if (from(p) && near.Find(now[p], least, to, out var gap) >= 0)
                    least = Mathf.Min(least, gap);
            return least * 1000f;
        }

        /// <summary>
        /// How deep a finger's skin lies under the skin nearest to it that is not its own, or is its own two phalanges
        /// back. The nearest skin of a fold can face away from a point that is outside all of it, so a depth counts only
        /// if the hand's skin really goes round the point.
        /// </summary>
        private static void Sink(Hand hand, int d, Vector3[] now, Vector3[] normals, Near near, List<int> triangles, Shape shape)
        {
            // Past the middle of the first phalanx, clear of the web. The thumb's first bone is its metacarpal, inside the palm.
            var start = d == Thumb ? 1.5f : 0.5f;
            var deep = new List<(float depth, int p, int q)>();
            foreach (var p in hand.Skin)
            {
                if (hand.Owner[p] != d || hand.Along[p] < start) continue;
                var q = near.Find(now[p], 0.008f, v => hand.Owner[v] != d || hand.Along[v] < hand.Along[p] - 1.5f, out _);
                if (q < 0) continue;
                var depth = -Vector3.Dot(now[p] - now[q], normals[q]) * 1000f;
                if (depth > 0.5f) deep.Add((depth, p, q));
            }

            deep.Sort((x, y) => y.depth.CompareTo(x.depth));
            // A hundred tries, from the deepest.
            for (var k = 0; k < deep.Count; k += Mathf.Max(1, deep.Count / 100))
            {
                var (depth, p, q) = deep[k];
                if (Winding(now[p] + normals[p] * 0.0002f, now, triangles) < 0.5f) continue;
                shape.Sunk[d] = depth;
                shape.Into[d] = "into " + (hand.Owner[q] == Palm ? "palm" : Digits[hand.Owner[q]]);
                return;
            }
        }

        [UnityTest]
        public IEnumerator FingersFoldTowardThePalmAndBothHandsAlike()
        {
            var path = new[] { new List<Shape>(), new List<Shape>() };
            yield return Close(new[] { 0f, 18f, 45f, 75f, 95f }, (fold, h, shape) =>
            {
                var side = h == 0 ? "Left" : "Right";
                var before = path[h].LastOrDefault();
                path[h].Add(shape);
                for (var d = 0; d < 5; d++)
                {
                    // 18 is the hand at rest, 75 the grip: nothing may show through anything. The closed fist, whose pads
                    // press on the palm, is FistRestsOnThePalm's.
                    if (fold < 90f) Assert.That(shape.Sunk[d], Is.LessThan(2f), $"{side} {Digits[d]} {shape.Into[d]} at {fold} (mm)");
                    if (d == Thumb || fold <= 0f) continue;
                    if (fold < 90f) Assert.That(shape.Moved[d].z, Is.GreaterThan(5f), $"{side} {Digits[d]} folds toward the palm at {fold} (mm)");
                    if (fold >= 45f) Assert.That(-shape.Moved[d].y, Is.GreaterThan(30f), $"{side} {Digits[d]} folds back toward the wrist at {fold} (mm)");
                }

                for (var d = 0; d < 3; d++)
                {
                    Assert.That(shape.Tip[d].x - shape.Tip[d + 1].x, Is.GreaterThan(5f), $"{side} {Digits[d]} and {Digits[d + 1]} tips in order at {fold} (mm)");
                    // Up to the grip the ends stay apart; in the fist they lie against each other, as fingers do.
                    Assert.That(shape.Apart[d], Is.GreaterThan(fold < 90f ? 2f : 0.5f), $"{side} {Digits[d]} and {Digits[d + 1]} ends apart at {fold} (mm)");
                }

                if (before != null) Assert.That(shape.ThumbFold, Is.GreaterThan(before.ThumbFold - 0.5f), $"{side} thumb opens again at {fold} (degrees)");
                if (fold >= 75f) Assert.That(shape.ThumbFold, Is.GreaterThan(25f), $"{side} thumb fold at {fold} (degrees)");
                if (h == 0) return;
                for (var d = 0; d < 5; d++)
                {
                    var left = path[0][^1];
                    Assert.That((left.Tip[d] - shape.Tip[d]).magnitude, Is.LessThan(2f), $"{Digits[d]} tips, left against right, at {fold} (mm)");
                    Assert.That(Mathf.Abs(left.Knuckle[d] - shape.Knuckle[d]), Is.LessThan(0.5f), $"{Digits[d]} knuckle fold, left against right, at {fold} (degrees)");
                }
            });

            for (var h = 0; h < 2; h++)
                for (var d = 0; d < 4; d++)
                {
                    var points = path[h].Select(s => s.Tip[d]).ToArray();
                    var normal = Vector3.Cross(points[2] - points[0], points[^1] - points[0]).normalized;
                    var off = points.Max(p => Mathf.Abs(Vector3.Dot(p - points[0], normal)));
                    Debug.Log($"Kaya {(h == 0 ? "Left" : "Right")} {Digits[d]}: path {off:F2} mm off one plane, {Mathf.Asin(Mathf.Abs(normal.z)) * Mathf.Rad2Deg:F1} degrees off square to the palm");
                    // The old hero's fingers kept to a plane within 1 mm. Kaya's turn up to 15 degrees toward the middle one as
                    // they close (kaya_punho.py), which bends the path of the little finger by 3.7 mm.
                    Assert.That(off, Is.LessThan(5f), $"{Digits[d]} folds in its own plane (mm)");
                    Assert.That(Mathf.Abs(normal.z), Is.LessThan(Mathf.Sin(10f * Mathf.Deg2Rad)), $"{Digits[d]} folds square to the palm");
                }
        }

        /// <summary>The closed fist: every pad comes to rest on the palm without sinking into it, the thumb over the fingers.</summary>
        [UnityTest]
        public IEnumerator FistRestsOnThePalm() => Close(new[] { 95f }, (fold, h, shape) =>
        {
            var side = h == 0 ? "Left" : "Right";
            for (var d = 0; d < 4; d++)
                Assert.That(shape.Knuckle[d] / (0.85f * 95f), Is.InRange(0.65f, 1.2f), $"{side} {Digits[d]} knuckle fold in a fist, share of a full fold");
            Assert.That(shape.ThumbOver, Is.LessThan(4f), $"{side} thumb's end over the index and middle in a fist (mm)");
            Assert.That(shape.Sunk[Thumb], Is.LessThan(2f), $"{side} thumb {shape.Into[Thumb]} in a fist (mm)");
            for (var d = 0; d < 4; d++)
                Assert.That(shape.Clear[d], Is.InRange(-2f, 8f), $"{side} {Digits[d]} fingertip against the palm in a fist (mm)");
        });

        private static Vector3 Centre(Vector3[] points, List<int> of) => of.Aggregate(Vector3.zero, (a, v) => a + points[v]) / of.Count;
    }
}
