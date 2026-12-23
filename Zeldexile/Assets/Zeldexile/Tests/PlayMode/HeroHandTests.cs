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
    /// The hero's fingers through the old "Dedos" joint: each finger folds in one plane, square to the palm and along
    /// its own modelled skin, the skin of a finger moves with that finger alone and bends at its joints, the hands
    /// are mirror images, the fingertips never cross, the knuckles bend more toward the little finger, the thumb
    /// closes with the hand without ever opening again and stays out of the fingers (and they out of it), and a closed
    /// fist brings the fingertips to rest on the palm.
    /// </summary>
    public sealed class HeroHandTests
    {
        private static readonly string[] Digits = { "Index", "Middle", "Ring", "Pinky" };

        private sealed class Hand
        {
            public string Side;
            public Transform Wrist, Thumb;
            public int WristBone;
            // Thumb1 to Thumb3 and their skin indices.
            public readonly Transform[] Thumbs = new Transform[3];
            public readonly int[] ThumbBones = new int[3];
            public readonly Transform[,] Joints = new Transform[4, 4];
            public readonly int[,] Bones = new int[4, 3];
            public Vector3 Palm, Along, Across;
        }

        private static string Bare(string name) => name.Substring(name.LastIndexOf(':') + 1);

        private static int Dominant(BoneWeight w)
        {
            var best = w.boneIndex0;
            var top = w.weight0;
            if (w.weight1 > top) { best = w.boneIndex1; top = w.weight1; }
            if (w.weight2 > top) { best = w.boneIndex2; top = w.weight2; }
            if (w.weight3 > top) best = w.boneIndex3;
            return best;
        }

        private static float WeightOn(BoneWeight w, int bone) =>
            (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f) +
            (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);

        private static (SkinnedMeshRenderer skin, Hand[] hands) Read(CharacterRig rig)
        {
            var skin = rig.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(s => s.sharedMesh.vertexCount).First();
            var bones = skin.bones;
            int Index(string name) => System.Array.FindIndex(bones, b => b != null && Bare(b.name) == name);
            var hands = new Hand[2];
            for (var h = 0; h < 2; h++)
            {
                var side = h == 0 ? "Left" : "Right";
                var hand = new Hand { Side = side, WristBone = Index(side + "Hand") };
                Assert.That(hand.WristBone, Is.GreaterThanOrEqualTo(0), side + "Hand in the skin");
                hand.Wrist = bones[hand.WristBone];
                hand.Thumb = hand.Wrist.GetComponentsInChildren<Transform>().First(t => Bare(t.name) == side + "HandThumb4");
                for (var k = 0; k < 3; k++)
                {
                    var name = side + "HandThumb" + (k + 1);
                    hand.Thumbs[k] = hand.Wrist.GetComponentsInChildren<Transform>().First(t => Bare(t.name) == name);
                    hand.ThumbBones[k] = Index(name);
                }
                for (var f = 0; f < 4; f++)
                    for (var k = 0; k < 4; k++)
                    {
                        var name = side + "Hand" + Digits[f] + (k + 1);
                        hand.Joints[f, k] = hand.Wrist.GetComponentsInChildren<Transform>().First(t => Bare(t.name) == name);
                        if (k < 3)
                        {
                            hand.Bones[f, k] = Index(name);
                            Assert.That(hand.Bones[f, k], Is.GreaterThanOrEqualTo(0), name + " in the skin");
                        }
                    }
                hands[h] = hand;
            }
            return (skin, hands);
        }

        /// <summary>
        /// The hand's frame as the executable's bench (-zxmaos) reads it: out of the palm, along toward the middle of
        /// the four knuckles, across toward the index on either hand. Read again at every pose from the knuckles, which
        /// the fingers' fold does not move: the hand itself may turn a little between frames while the rig idles, and a
        /// frame kept from the first pose read that turn as the fingers' (2.8 mm at the little fingertip).
        /// </summary>
        private static void Frame(Hand hand)
        {
            var wrist = hand.Wrist.position;
            var palm = Vector3.Cross(hand.Joints[0, 0].position - wrist, hand.Joints[3, 0].position - wrist).normalized;
            if (hand.Palm == Vector3.zero ? Vector3.Dot(hand.Thumb.position - wrist, palm) < 0f : Vector3.Dot(palm, hand.Palm) < 0f) palm = -palm;
            hand.Palm = palm;
            var knuckles = Vector3.zero;
            for (var f = 0; f < 4; f++) knuckles += hand.Joints[f, 0].position;
            hand.Along = Vector3.ProjectOnPlane(knuckles * 0.25f - wrist, palm).normalized;
            hand.Across = Vector3.Cross(palm, hand.Along);
            if (Vector3.Dot(hand.Joints[0, 0].position - hand.Joints[3, 0].position, hand.Across) < 0f) hand.Across = -hand.Across;
        }

        private static Vector3 Local(Hand hand, Vector3 world)
        {
            var d = world - hand.Wrist.position;
            return new Vector3(Vector3.Dot(d, hand.Across), Vector3.Dot(d, hand.Along), Vector3.Dot(d, hand.Palm));
        }

        private static Vector3[] Bake(SkinnedMeshRenderer skin) => Bake(skin, out _);

        private static Vector3[] Bake(SkinnedMeshRenderer skin, out Vector3[] normals)
        {
            var baked = new Mesh();
            skin.BakeMesh(baked, false);
            var frame = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            var v = baked.vertices;
            normals = baked.normals;
            for (var i = 0; i < v.Length; i++) v[i] = frame.MultiplyPoint3x4(v[i]);
            for (var i = 0; i < normals.Length; i++) normals[i] = frame.MultiplyVector(normals[i]).normalized;
            Object.Destroy(baked);
            return v;
        }

        /// <summary>A point in the hand's frame with "across" toward the index on either hand, so mirrored hands agree.</summary>
        private static Vector3 Mirrored(Hand hand, Vector3 world)
        {
            var p = Local(hand, world);
            var index = Local(hand, hand.Joints[0, 0].position).x - Local(hand, hand.Joints[3, 0].position).x;
            if (index < 0f) p.x = -p.x;
            return p;
        }

        /// <summary>The main axis of points in a plane, signed like the hint.</summary>
        private static Vector3 MainAxis(List<Vector3> points, Vector3 hint)
        {
            var c = points.Aggregate(Vector3.zero, (a, p) => a + p) / points.Count;
            var m = new float[3, 3];
            foreach (var p in points)
            {
                var d = p - c;
                for (var a = 0; a < 3; a++)
                    for (var b = 0; b < 3; b++) m[a, b] += d[a] * d[b];
            }
            var axis = hint.normalized;
            for (var i = 0; i < 64; i++)
                axis = new Vector3(
                    m[0, 0] * axis.x + m[0, 1] * axis.y + m[0, 2] * axis.z,
                    m[1, 0] * axis.x + m[1, 1] * axis.y + m[1, 2] * axis.z,
                    m[2, 0] * axis.x + m[2, 1] * axis.y + m[2, 2] * axis.z).normalized;
            return Vector3.Dot(axis, hint) < 0f ? -axis : axis;
        }

        /// <summary>
        /// The line through the surface-weighted centres of 2 mm slices of the points across the hint, the two end
        /// slices left out: a finger's axis that does not lean toward its more densely meshed side, as the plain main
        /// axis of its vertices does (by vertices, the two index fingers read 4 degrees apart).
        /// </summary>
        private static Vector3 SliceAxis(List<Vector3> points, List<float> mass, Vector3 hint)
        {
            var along = hint.normalized;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in points)
            {
                lo = Mathf.Min(lo, Vector3.Dot(p, along));
                hi = Mathf.Max(hi, Vector3.Dot(p, along));
            }
            var count = Mathf.Max(1, Mathf.CeilToInt((hi - lo) / 0.002f));
            var sum = new Vector3[count];
            var weight = new float[count];
            for (var i = 0; i < points.Count; i++)
            {
                var b = Mathf.Clamp((int)((Vector3.Dot(points[i], along) - lo) / 0.002f), 0, count - 1);
                sum[b] += points[i] * mass[i];
                weight[b] += mass[i];
            }
            var centres = new List<Vector3>();
            for (var b = 1; b < count - 1; b++)
                if (weight[b] > 0f) centres.Add(sum[b] / weight[b]);
            return MainAxis(centres.Count >= 3 ? centres : points, hint);
        }

        [UnityTest]
        public IEnumerator FingersFoldInTheirOwnPlanesAndCloseOnThePalm()
        {
            // The old hero: the fitted hands of HeroHands. Kaya's sculpted hands are measured by KayaHandTests.
            var holder = new GameObject("Mãos do herói");
            try
            {
                // Built at the origin, where the game's hero is built: 600 m up, the fitted hand came out different
                // (finger joints up to 3 mm off before HeroHands even ran), and so did its mirror.
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var (skin, hands) = Read(rig);
                var mesh = skin.sharedMesh;
                var weights = mesh.boneWeights;
                var rest = mesh.vertices;
                var binds = mesh.bindposes;
                var surface = new float[rest.Length];
                var triangles = mesh.triangles;
                for (var t = 0; t + 2 < triangles.Length; t += 3)
                {
                    var third = Vector3.Cross(rest[triangles[t + 1]] - rest[triangles[t]], rest[triangles[t + 2]] - rest[triangles[t]]).magnitude / 6f;
                    for (var c = 0; c < 3; c++) surface[triangles[t + c]] += third;
                }

                rig.FingersL.localRotation = rig.FingersR.localRotation = Quaternion.identity;
                // The skin driver poses the fingers in LateUpdate.
                yield return null;
                yield return null;
                var flat = Bake(skin);

                var planes = new Vector3[2, 4];
                var tips = new List<int>[2, 4];
                var pads = new List<int>[2, 4];
                var tipRest = new Vector3[2, 4];
                var palmSkin = new List<int>[2];
                var thumbSkin = new List<int>[2];
                var thumbOuter = new List<int>[2];
                var thumbRest = new Quaternion[2];
                var thumbFold = new float[2];
                var fingerSkin = new List<int>[2, 4];
                var knuckleRest = new Vector3[2, 4];
                var tipLocal = new Vector3[2, 4];
                // Each fingertip through the curls, in its hand's mirrored frame.
                var path = new List<Vector3>[2, 4];
                for (var h = 0; h < 2; h++)
                {
                    var hand = hands[h];
                    Frame(hand);
                    var modelled = hand.Wrist.localToWorldMatrix * binds[hand.WristBone];
                    var thumbs = new HashSet<int>();
                    for (var i = 0; i < skin.bones.Length; i++)
                        if (skin.bones[i] != null && skin.bones[i].IsChildOf(hand.Wrist) && skin.bones[i].name.Contains("Thumb")) thumbs.Add(i);
                    // The palm by place alone (normals are recomputed by later passes): what the hand bone carries
                    // past 30 mm from the wrist on the palm's side, the ball of the thumb included.
                    palmSkin[h] = new List<int>();
                    for (var v = 0; v < rest.Length; v++)
                    {
                        if (Dominant(weights[v]) != hand.WristBone) continue;
                        var at = Local(hand, flat[v]);
                        if (at.y > 0.03f && at.z > 0f) palmSkin[h].Add(v);
                    }
                    // The thumb's skin, and the part its two outer bones carry.
                    thumbSkin[h] = Enumerable.Range(0, rest.Length).Where(v => thumbs.Contains(Dominant(weights[v]))).ToList();
                    thumbOuter[h] = thumbSkin[h].Where(v => Dominant(weights[v]) == hand.ThumbBones[1] || Dominant(weights[v]) == hand.ThumbBones[2]).ToList();
                    thumbRest[h] = Quaternion.Inverse(hand.Wrist.rotation) * hand.Thumbs[2].rotation;

                    for (var f = 0; f < 4; f++)
                    {
                        var own = Enumerable.Range(0, rest.Length).Where(v =>
                        {
                            var d = Dominant(weights[v]);
                            return d == hand.Bones[f, 0] || d == hand.Bones[f, 1] || d == hand.Bones[f, 2];
                        }).ToList();
                        Assert.That(own.Count, Is.GreaterThan(30), $"{hand.Side} {Digits[f]} skin");
                        fingerSkin[h, f] = own;
                        knuckleRest[h, f] = Local(hand, hand.Joints[f, 1].position) - Local(hand, hand.Joints[f, 0].position);

                        // A finger's skin carries nothing of the other fingers: bending one cannot drag another.
                        foreach (var v in own)
                            for (var g = 0; g < 4; g++)
                            {
                                if (g == f) continue;
                                for (var k = 0; k < 3; k++)
                                    Assert.That(WeightOn(weights[v], hand.Bones[g, k]), Is.LessThan(0.01f),
                                        $"{hand.Side} {Digits[f]} vertex {v} carries {Digits[g]}{k + 1}");
                            }

                        // The plane of the finger as modelled: the line of its middle and end phalanges' skin at rest,
                        // flattened onto the palm, and the palm normal.
                        var outer = own.Where(v => Dominant(weights[v]) != hand.Bones[f, 0]).ToList();
                        var distal = outer.Select(v => Vector3.ProjectOnPlane(modelled.MultiplyPoint3x4(rest[v]) - hand.Wrist.position, hand.Palm)).ToList();
                        var dir = SliceAxis(distal, outer.Select(v => surface[v]).ToList(),
                            Vector3.ProjectOnPlane(hand.Joints[f, 3].position - hand.Joints[f, 1].position, hand.Palm));
                        var plane = Vector3.Cross(dir, hand.Palm).normalized;
                        planes[h, f] = new Vector3(Vector3.Dot(plane, hand.Across), Vector3.Dot(plane, hand.Along), Vector3.Dot(plane, hand.Palm));
                        var far = own.Max(v => Vector3.Dot(flat[v] - hand.Joints[f, 1].position, dir));
                        tips[h, f] = own.Where(v => Vector3.Dot(flat[v] - hand.Joints[f, 1].position, dir) >= far - 0.004f).ToList();
                        pads[h, f] = own.Where(v => Vector3.Dot(flat[v] - hand.Joints[f, 1].position, dir) >= far - 0.009f).ToList();
                        tipRest[h, f] = tips[h, f].Aggregate(Vector3.zero, (a, v) => a + flat[v]) / tips[h, f].Count;
                        tipLocal[h, f] = Local(hand, tipRest[h, f]);
                        path[h, f] = new List<Vector3> { Mirrored(hand, tipRest[h, f]) };
                    }
                }
                CheckMirror(path, 0f);

                foreach (var curl in new[] { -18f, -45f, -75f, -95f })
                {
                    rig.FingersL.localRotation = rig.FingersR.localRotation = Quaternion.Euler(curl, 0f, 0f);
                    yield return null;
                    yield return null;
                    var now = Bake(skin, out var bent);
                    for (var h = 0; h < 2; h++)
                    {
                        var hand = hands[h];
                        Frame(hand);
                        for (var f = 0; f < 4; f++)
                        {
                            var tip = tips[h, f].Aggregate(Vector3.zero, (a, v) => a + now[v]) / tips[h, f].Count;
                            path[h, f].Add(Mirrored(hand, tip));
                            var moved = Local(hand, tip) - tipLocal[h, f];
                            // A light curl lifts the tip toward the palm side; a strong one draws it back toward the wrist,
                            // where it ends near the palm's own level.
                            if (curl > -60f)
                                Assert.That(moved.z, Is.GreaterThan(0.005f), $"{hand.Side} {Digits[f]} folds toward the palm at {curl}");
                            else
                                Assert.That(-moved.y, Is.GreaterThan(0.03f), $"{hand.Side} {Digits[f]} folds back toward the wrist at {curl}");
                            // Both hands fold in the mirrored mean of their two fingers' lines. Read by their sections the
                            // two index fingers still lie 2.5 degrees apart (their skin is not quite a mirror image near
                            // the web), so up to 3 mm at the index's tip, the acceptance bound; within 2 mm on the others.
                            Assert.That(Mathf.Abs(Vector3.Dot(moved, planes[h, f])) * 1000f, Is.LessThan(f == 0 ? 3f : 2f),
                                $"{hand.Side} {Digits[f]} tip leaves its plane (mm) at {curl}");
                        }

                        // The knuckles bend more toward the little finger, as in a natural grip and fist (1 degree of
                        // slack): never most at the index.
                        if (curl <= -45f)
                        {
                            var knuckle = new float[4];
                            for (var f = 0; f < 4; f++)
                                knuckle[f] = Vector3.Angle(knuckleRest[h, f], Local(hand, hand.Joints[f, 1].position) - Local(hand, hand.Joints[f, 0].position));
                            for (var f = 0; f < 3; f++)
                                Assert.That(knuckle[f + 1], Is.GreaterThan(knuckle[f] - 1f),
                                    $"{hand.Side} {Digits[f + 1]} knuckle bends at least as far as the {Digits[f]}'s at {curl} (degrees)");
                        }

                        // The thumb closes with the hand and never opens again; in a grip it is well bent.
                        var fold = Quaternion.Angle(thumbRest[h], Quaternion.Inverse(hand.Wrist.rotation) * hand.Thumbs[2].rotation);
                        Assert.That(fold, Is.GreaterThan(thumbFold[h] - 0.5f), $"{hand.Side} thumb opens again at {curl} (degrees)");
                        thumbFold[h] = fold;
                        if (curl <= -75f) Assert.That(fold, Is.GreaterThan(25f), $"{hand.Side} thumb fold at {curl} (degrees)");

                        // Across the hand the fingertips keep their order, index to little finger, and their pads stay
                        // apart.
                        var across = new float[4];
                        for (var f = 0; f < 4; f++) across[f] = path[h, f][path[h, f].Count - 1].x;
                        for (var f = 0; f < 3; f++)
                        {
                            Assert.That(across[f] - across[f + 1], Is.GreaterThan(0.005f), $"{hand.Side} {Digits[f]} and {Digits[f + 1]} tips in order at {curl} (m)");
                            var apart = pads[h, f].Min(v => pads[h, f + 1].Min(q => (now[v] - now[q]).magnitude)) * 1000f;
                            Assert.That(apart, Is.GreaterThan(2f), $"{hand.Side} {Digits[f]} and {Digits[f + 1]} pads apart at {curl} (mm)");
                        }

                        // The thumb does not sink into the fingers: below the nearest finger skin's normal.
                        var sunk = 0f;
                        foreach (var p in thumbOuter[h])
                        {
                            var nearest = -1;
                            var best = 0.008f * 0.008f;
                            for (var f = 0; f < 4; f++)
                                foreach (var q in fingerSkin[h, f])
                                {
                                    var d2 = (now[p] - now[q]).sqrMagnitude;
                                    if (d2 >= best) continue;
                                    best = d2;
                                    nearest = q;
                                }
                            if (nearest >= 0) sunk = Mathf.Max(sunk, -Vector3.Dot(now[p] - now[nearest], bent[nearest]));
                        }
                        Assert.That(sunk * 1000f, Is.LessThan(2f), $"{hand.Side} thumb into the fingers at {curl} (mm)");

                        // Nor the fingers' middle and end phalanges into the thumb, below its skin's normal.
                        var cut = 0f;
                        for (var f = 0; f < 4; f++)
                            foreach (var q in fingerSkin[h, f])
                            {
                                var d = Dominant(weights[q]);
                                if (d != hand.Bones[f, 1] && d != hand.Bones[f, 2]) continue;
                                var nearest = -1;
                                var best = 0.008f * 0.008f;
                                foreach (var p in thumbSkin[h])
                                {
                                    var d2 = (now[q] - now[p]).sqrMagnitude;
                                    if (d2 >= best) continue;
                                    best = d2;
                                    nearest = p;
                                }
                                if (nearest >= 0) cut = Mathf.Max(cut, -Vector3.Dot(now[q] - now[nearest], bent[nearest]));
                            }
                        Assert.That(cut * 1000f, Is.LessThan(2f), $"{hand.Side} fingers into the thumb at {curl} (mm)");

                        // In a fist the thumb's end rests over the curled index and middle fingers.
                        if (curl < -90f)
                        {
                            var rests = thumbOuter[h].Where(v => Dominant(weights[v]) == hand.ThumbBones[2])
                                .Min(p => fingerSkin[h, 0].Concat(fingerSkin[h, 1]).Min(q => (now[p] - now[q]).magnitude)) * 1000f;
                            Assert.That(rests, Is.LessThan(ThumbRest), $"{hand.Side} thumb's end over the index and middle in a fist (mm)");
                        }
                    }
                    CheckMirror(path, curl);
                    if (curl < -90f) CheckPlanes(path);

                    if (curl > -90f) continue;
                    // Both hands close alike, as far as the palm lets each finger: between 0.65 and 1.2 of a full fold.
                    for (var f = 0; f < 4; f++)
                    {
                        var fold = new float[2];
                        for (var h = 0; h < 2; h++)
                            fold[h] = Vector3.Angle(knuckleRest[h, f], Local(hands[h], hands[h].Joints[f, 1].position) - Local(hands[h], hands[h].Joints[f, 0].position));
                        Assert.That(Mathf.Abs(fold[0] - fold[1]), Is.LessThan(0.5f), $"{Digits[f]} knuckle fold, left against right (degrees)");
                        Assert.That(fold[0] / (0.85f * 95f), Is.InRange(0.65f, 1.2f), $"{Digits[f]} knuckle fold in a fist, share of a full fold");
                    }
                    // The closed fist: every pad comes to rest on the palm, without sinking into it.
                    for (var h = 0; h < 2; h++)
                    {
                        var hand = hands[h];
                        var palm = palmSkin[h].Select(q => Local(hand, now[q])).ToList();
                        for (var f = 0; f < 4; f++)
                        {
                            var clearance = pads[h, f].Min(v =>
                            {
                                var p = Local(hand, now[v]);
                                var over = palm.Where(q => (p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y) < 0.006f * 0.006f).ToList();
                                if (over.Count == 0)
                                {
                                    var nearest = palm.OrderBy(q => (p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y)).First();
                                    var flatGap = new Vector2(p.x - nearest.x, p.y - nearest.y).magnitude;
                                    return flatGap < 0.01f ? p.z - nearest.z : palm.Min(q => (p - q).magnitude);
                                }
                                return p.z - over.Max(q => q.z);
                            }) * 1000f;
                            Assert.That(clearance, Is.InRange(-2f, 8f), $"{hand.Side} {Digits[f]} fingertip against the palm in a fist (mm)");
                        }
                    }
                }
            }
            finally
            {
                Object.Destroy(holder);
            }
        }

        // How far the thumb's end may stay off the index and middle fingers in a fist, in mm.
        private const float ThumbRest = 4f;

        /// <summary>
        /// The hands as mirror images: in each hand's own frame, the centres of the two hands' fingertips (their last
        /// 4 mm of skin) within 2 mm of each other, as the executable's bench (-zxmaos) reads them.
        /// </summary>
        private static void CheckMirror(List<Vector3>[,] path, float curl)
        {
            for (var f = 0; f < 4; f++)
            {
                var gap = (path[0, f][path[0, f].Count - 1] - path[1, f][path[1, f].Count - 1]).magnitude * 1000f;
                Assert.That(gap, Is.LessThan(2f), $"{Digits[f]} tips, left against right, at {curl} (mm): {path[0, f][path[0, f].Count - 1] * 1000f} {path[1, f][path[1, f].Count - 1] * 1000f}");
            }
        }

        /// <summary>
        /// Each tip's path through the curls lies in one plane (within 1 mm) square to the palm (within 10 degrees).
        /// The path is read from the posed skin alone, not from how the fold axis was chosen.
        /// </summary>
        private static void CheckPlanes(List<Vector3>[,] path)
        {
            for (var h = 0; h < 2; h++)
                for (var f = 0; f < 4; f++)
                {
                    var points = path[h, f];
                    var normal = Vector3.Cross(points[2] - points[0], points[points.Count - 1] - points[0]).normalized;
                    foreach (var p in points)
                        Assert.That(Mathf.Abs(Vector3.Dot(p - points[0], normal)) * 1000f, Is.LessThan(1f),
                            $"{(h == 0 ? "Left" : "Right")} {Digits[f]} tip path out of one plane (mm)");
                    Assert.That(Mathf.Abs(normal.z), Is.LessThan(Mathf.Sin(10f * Mathf.Deg2Rad)),
                        $"{(h == 0 ? "Left" : "Right")} {Digits[f]} fold plane square to the palm");
                }
        }

        /// <summary>
        /// The finger's skin turns at its joints, as far as the mesh can show it. The Meshy fingers have no modelled
        /// crease: a smooth tapered tube with full edge loops 6 to 8 mm apart where the remesher left them. A joint is
        /// the anatomical place HeroHands gave it, so the skin must turn there whatever loops lie around it: between
        /// the nearest loop on either side of each middle and end joint (when both are within 9 mm), the place where
        /// the skin has turned halfway with the outer bone (read linearly between the two loops' weights) lies within
        /// 3 mm of the joint. The knuckle sits inside the palm, where there are no loops: there, the weighted centre
        /// of the skin both bones share. A loop is at least 6 of the finger's vertices within 1.6 mm along it that go
        /// at least 240 degrees around it.
        /// </summary>
        [Test]
        public void FingerSkinBendsAtItsJoints([Values(HeroRunway.Kaya, HeroRunway.Meshy)] string model)
        {
            var holder = new GameObject("Mãos do herói");
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(model));
                var (skin, hands) = Read(rig);
                var mesh = skin.sharedMesh;
                var weights = mesh.boneWeights;
                var binds = mesh.bindposes;
                var rest = mesh.vertices;
                var checkedLoops = 0;
                foreach (var hand in hands)
                {
                    Frame(hand);
                    var modelled = hand.Wrist.localToWorldMatrix * binds[hand.WristBone];
                    for (var f = 0; f < 4; f++)
                    {
                        // The knuckle: where the skin passes from the hand to the finger, against the joint.
                        {
                            var joint = hand.Joints[f, 0].position;
                            var dir = (hand.Joints[f, 1].position - joint).normalized;
                            float sum = 0f, total = 0f;
                            for (var v = 0; v < rest.Length; v++)
                            {
                                var d = modelled.MultiplyPoint3x4(rest[v]) - joint;
                                var along = Vector3.Dot(d, dir);
                                if (Mathf.Abs(along) > 0.015f || (d - dir * along).magnitude > 0.018f) continue;
                                var a = WeightOn(weights[v], hand.WristBone);
                                var c = WeightOn(weights[v], hand.Bones[f, 0]);
                                if (a < 0.1f || c < 0.1f) continue;
                                sum += along * Mathf.Min(a, c);
                                total += Mathf.Min(a, c);
                            }
                            Assert.That(total, Is.GreaterThan(0f), $"{hand.Side} {Digits[f]} knuckle has skin shared by both bones");
                            Assert.That(Mathf.Abs(sum / total) * 1000f, Is.LessThan(3f), $"{hand.Side} {Digits[f]} knuckle blend centre (mm)");
                        }

                        // The finger's own skin, by its place along the joint line and its angle around it.
                        var j = new Vector3[4];
                        for (var k = 0; k < 4; k++) j[k] = hand.Joints[f, k].position;
                        var lengths = new[] { Vector3.Distance(j[0], j[1]), Vector3.Distance(j[1], j[2]), Vector3.Distance(j[2], j[3]) };
                        var at = new List<(float arc, float angle, int v)>();
                        for (var v = 0; v < rest.Length; v++)
                        {
                            var top = Dominant(weights[v]);
                            if (top != hand.Bones[f, 0] && top != hand.Bones[f, 1] && top != hand.Bones[f, 2]) continue;
                            var p = modelled.MultiplyPoint3x4(rest[v]);
                            float best = float.MaxValue, arc = 0f, angle = 0f, run = 0f;
                            for (var k = 0; k < 3; k++)
                            {
                                var dir = (j[k + 1] - j[k]) / lengths[k];
                                var t = Vector3.Dot(p - j[k], dir);
                                var r = p - (j[k] + dir * Mathf.Clamp(t, k == 0 ? -1f : 0f, k == 2 ? 1f : lengths[k]));
                                if (r.magnitude < best)
                                {
                                    best = r.magnitude;
                                    arc = run + t;
                                    var radial = r - dir * Vector3.Dot(r, dir);
                                    angle = Mathf.Atan2(Vector3.Dot(radial, Vector3.Cross(dir, hand.Palm)), Vector3.Dot(radial, hand.Palm)) * Mathf.Rad2Deg;
                                }
                                run += lengths[k];
                            }
                            at.Add((arc * 1000f, angle, v));
                        }
                        at.Sort((x, y) => x.arc.CompareTo(y.arc));
                        var loops = new List<(float arc, List<int> members)>();
                        for (var i = 0; i < at.Count;)
                        {
                            var last = i;
                            while (last + 1 < at.Count && at[last + 1].arc - at[i].arc <= 1.6f) last++;
                            var angles = at.Skip(i).Take(last - i + 1).Select(x => x.angle).OrderBy(x => x).ToList();
                            var gap = angles[0] + 360f - angles[angles.Count - 1];
                            for (var n = 1; n < angles.Count; n++) gap = Mathf.Max(gap, angles[n] - angles[n - 1]);
                            if (last - i + 1 >= 6 && 360f - gap >= 240f)
                            {
                                var members = at.Skip(i).Take(last - i + 1).ToList();
                                loops.Add((members.Average(x => x.arc), members.Select(x => x.v).ToList()));
                                i = last + 1;
                            }
                            else i++;
                        }

                        for (var k = 1; k < 3; k++)
                        {
                            var joint = (lengths[0] + (k == 2 ? lengths[1] : 0f)) * 1000f;
                            var inner = loops.Where(l => l.arc <= joint && joint - l.arc <= 9f).OrderBy(l => joint - l.arc).ToList();
                            var outer = loops.Where(l => l.arc > joint && l.arc - joint <= 9f).OrderBy(l => l.arc - joint).ToList();
                            if (inner.Count == 0 || outer.Count == 0) continue;
                            float Turned((float arc, List<int> members) loop) => loop.members.Average(v =>
                            {
                                var w = 0f;
                                for (var m = k; m < 3; m++) w += WeightOn(weights[v], hand.Bones[f, m]);
                                return w;
                            });
                            float wa = Turned(inner[0]), wb = Turned(outer[0]);
                            Assert.That(wa, Is.LessThan(0.5f), $"{hand.Side} {Digits[f]} joint {k + 1}: the loop {joint - inner[0].arc:F1} mm before it has turned half already");
                            Assert.That(wb, Is.GreaterThan(0.5f), $"{hand.Side} {Digits[f]} joint {k + 1}: the loop {outer[0].arc - joint:F1} mm past it has not turned half yet");
                            var half = inner[0].arc + (0.5f - wa) / (wb - wa) * (outer[0].arc - inner[0].arc) - joint;
                            Assert.That(Mathf.Abs(half), Is.LessThan(3f), $"{hand.Side} {Digits[f]} joint {k + 1}: the skin turns halfway this far off it (mm)");
                            checkedLoops++;
                        }
                    }
                }
                // Most joints have full loops on both sides (the bench reads 7 of 16).
                Assert.That(checkedLoops, Is.GreaterThanOrEqualTo(6), "joints with an edge loop on either side");
            }
            finally
            {
                Object.Destroy(holder);
            }
        }
    }
}
