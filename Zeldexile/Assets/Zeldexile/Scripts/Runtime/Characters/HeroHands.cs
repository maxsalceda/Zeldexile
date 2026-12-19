using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// The Meshy hero's finger joints and finger skin. The auto-rig put each knuckle near the web, where the finger
    /// leaves the palm, so the proximal phalanx came out no longer than the middle one and a closed hand folded from
    /// the edge of the palm, burying the fingertips in it. The two hands also differed by up to 5 mm, in their joints,
    /// in their fingers as modelled and in the scale HeroAnatomy gave each, and the skin blended each joint several
    /// millimetres off its pivot, with stray weights from the neighbouring finger.
    /// Here the finger skin of both hands is moved onto the mirrored mean of the two and both hands take the same
    /// size, the knuckles move back along the metacarpals until the proximal phalanx has its adult proportion to the
    /// middle one, both hands take the mirrored mean of their joints, and the finger skin is weighted again from
    /// those joints: each finger's skin on its own phalanges only, every blend centred on its joint, and a soft share
    /// between neighbouring knuckles only where the palm dominates. Joints move per instance; vertices, weights and
    /// bind matrices change once per fitted mesh, which all instances share.
    /// </summary>
    internal static class HeroHands
    {
        private static readonly string[] Digits = { "Index", "Middle", "Ring", "Pinky" };
        // Proximal over middle phalanx in adult hands, kept so the knuckles still arc down from the middle finger.
        private static readonly float[] Proportion = { 1.75f, 1.62f, 1.62f, 1.81f };
        // Half widths of the skin blend at the knuckle, middle and end joints, in metres.
        private const float KnuckleBlend = 0.009f, MiddleBlend = 0.006f, EndBlend = 0.005f;
        // Palm skin within this of two fingers' lines follows both knuckles, in metres.
        private const float ShareBand = 0.012f;
        // Skin carried this much by the thumb stays on the palm: it must not follow the index.
        private const float ThumbSkin = 0.25f;
        // Fractions of a finger's length, from the imported knuckle at the web to the tip, where the two hands'
        // cross-sections are matched; the move fades in over the first tenth, where the finger leaves the palm.
        private const int Stations = 22;
        private const int AcrossRounds = 3;
        private const float FirstStation = 0.06f, LastStation = 0.92f, FadeIn = 0.1f;
        private static readonly HashSet<Mesh> Done = new();
        private static readonly Dictionary<Mesh, Plan> Plans = new();
        private static readonly Dictionary<Transform, (float scale, int finger)> Fists = new();
        // Each finger's share of its fold at the knuckle, middle and end joints, index to little finger. In a fist the
        // knuckles bend more toward the little finger (its metacarpal is the freest) and the middle joints less; with
        // one share for all, the index's knuckle bent most because its pad lands furthest out, on the ball of the
        // thumb. Each sums to the driver's 2.7, so a finger's whole curl is unchanged.
        internal static readonly float[][] Shares =
        {
            new[] { 0.7f, 1.22f, 0.78f }, new[] { 0.82f, 1.12f, 0.76f }, new[] { 0.9f, 1.06f, 0.74f }, new[] { 0.98f, 1f, 0.72f },
        };
        private static readonly Dictionary<Transform, (Vector3[] axes, float[] angles, float[] progress)> Thumbs = new();

        private sealed class Plan
        {
            // Joint targets in each hand's own mesh space, and how far each finger folds in a fist.
            public readonly Vector3[,,] Target = new Vector3[2, 4, 4];
            // The imported finger joints and wrist, mean of both hands, in the left hand's mesh space.
            public readonly Vector3[,] Base = new Vector3[4, 4];
            // The same for Thumb1 to Thumb4, when both hands have them.
            public Vector3[] Thumb;
            public Vector3 Wrist;
            // Each hand's scale against the mean of the two, and the wrist to middle fingertip path both keep.
            public readonly float[] Scale = { 1f, 1f };
            public float Reach;
            public float[,] Fist;
            // Both hands have a thumb, moved onto the mean of the two: it takes the fist pose below.
            public bool ThumbPose;
        }

        private sealed class Side
        {
            public string Name;
            public Transform Hand;
            public readonly Transform[,] Joints = new Transform[4, 4];
            public readonly Vector3[,] Target = new Vector3[4, 4];
            // Thumb1 to Thumb4, when the rig has them.
            public Transform[] Thumb;
        }

        public static void Fit(Transform root, Dictionary<string, Transform> bones, SkinnedMeshRenderer[] skins, HeroSkeleton skeleton)
        {
            var sides = new Side[2];
            for (var s = 0; s < 2; s++)
            {
                var side = new Side { Name = s == 0 ? "Left" : "Right" };
                if (!bones.TryGetValue(side.Name + "Hand", out side.Hand)) return;
                for (var f = 0; f < 4; f++)
                    for (var k = 0; k < 4; k++)
                    {
                        if (!bones.TryGetValue(side.Name + "Hand" + Digits[f] + (k + 1), out var joint)) return;
                        side.Joints[f, k] = joint;
                    }
                var thumb = new Transform[4];
                for (var k = 0; k < 4; k++) bones.TryGetValue(side.Name + "HandThumb" + (k + 1), out thumb[k]);
                if (Array.IndexOf(thumb, null) < 0) side.Thumb = thumb;
                sides[s] = side;
            }

            // The mesh space is the one place where the two hands are mirror images (x = 0 is the body's middle).
            SkinnedMeshRenderer reference = null;
            foreach (var skin in skins)
                if (skin.sharedMesh != null && Array.IndexOf(skin.bones, sides[0].Hand) >= 0 && Array.IndexOf(skin.bones, sides[1].Hand) >= 0)
                {
                    reference = skin;
                    break;
                }
            if (reference == null) return;

            var toMesh = new Matrix4x4[2];
            var toWorld = new Matrix4x4[2];
            for (var s = 0; s < 2; s++)
            {
                toWorld[s] = MeshToWorld(reference, sides[s].Hand);
                toMesh[s] = toWorld[s].inverse;
            }

            Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);
            Vector3 InMesh(int s, Vector3 world) => s == 0 ? toMesh[0].MultiplyPoint3x4(world) : Mirror(toMesh[1].MultiplyPoint3x4(world));
            float Reach(int s)
            {
                var sum = 0f;
                var last = InMesh(s, sides[s].Hand.position);
                for (var k = 0; k < 4; k++)
                {
                    var next = InMesh(s, sides[s].Joints[1, k].position);
                    sum += Vector3.Distance(last, next);
                    last = next;
                }
                return sum;
            }

            var fitted = reference.sharedMesh;
            var first = !Plans.TryGetValue(fitted, out var plan);
            if (first)
            {
                // Planned once per fitted mesh, before its weights change, so every instance gets the same joints.
                plan = new Plan();
                var reach = new[] { Reach(0), Reach(1) };
                plan.Wrist = (InMesh(0, sides[0].Hand.position) + InMesh(1, sides[1].Hand.position)) * 0.5f;
                var mean = new Vector3[4, 3];
                for (var f = 0; f < 4; f++)
                {
                    for (var k = 0; k < 4; k++)
                        plan.Base[f, k] = (InMesh(0, sides[0].Joints[f, k].position) + InMesh(1, sides[1].Joints[f, k].position)) * 0.5f;
                    for (var k = 0; k < 3; k++) mean[f, k] = plan.Base[f, k];
                    // Slide the knuckle back along the metacarpal: |knuckle - J2| = proportion * |J2 - J3|.
                    var along = (mean[f, 0] - plan.Wrist).normalized;
                    var e = mean[f, 0] - mean[f, 1];
                    var length = Proportion[f] * Vector3.Distance(mean[f, 1], mean[f, 2]);
                    var b = Vector3.Dot(along, e);
                    var c = e.sqrMagnitude - length * length;
                    var back = b + Mathf.Sqrt(Mathf.Max(0f, b * b - c));
                    if (back > 0f) mean[f, 0] -= along * back;
                }
                if (sides[0].Thumb != null && sides[1].Thumb != null)
                {
                    plan.Thumb = new Vector3[4];
                    for (var k = 0; k < 4; k++)
                        plan.Thumb[k] = (InMesh(0, sides[0].Thumb[k].position) + InMesh(1, sides[1].Thumb[k].position)) * 0.5f;
                }

                for (var s = 0; s < 2; s++)
                    for (var f = 0; f < 4; f++)
                    {
                        for (var k = 0; k < 3; k++) plan.Target[s, f, k] = s == 0 ? mean[f, k] : Mirror(mean[f, k]);
                        // For now; the end joint goes to the modelled fingertip once the skin is weighted again.
                        plan.Target[s, f, 3] = s == 0 ? plan.Base[f, 3] : Mirror(plan.Base[f, 3]);
                    }
                // HeroAnatomy scaled each hand to its own reach, so the right hand came out 0.7% larger than the left:
                // both now share the mean finger, at the size that keeps HeroAnatomy's reach.
                plan.Reach = 0.5f * (reach[0] + reach[1]);
                for (var s = 0; s < 2; s++) plan.Scale[s] = reach[s] / plan.Reach;
                Plans[fitted] = plan;
            }

            // Each hand grows about its wrist by its scale. The fitted mesh keeps that in its bind matrices, so on later
            // instances the map from the mesh already has it.
            var grow = new Matrix4x4[2];
            for (var s = 0; s < 2; s++)
            {
                var hand = sides[s].Hand;
                grow[s] = hand.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * plan.Scale[s]) * hand.worldToLocalMatrix;
                if (!first) continue;
                toWorld[s] = grow[s] * toWorld[s];
                toMesh[s] = toWorld[s].inverse;
            }

            var before = new Dictionary<Transform, (Matrix4x4 was, int side)>();
            for (var s = 0; s < 2; s++)
            {
                var side = sides[s];
                before[side.Hand] = (side.Hand.localToWorldMatrix, s);
                foreach (var digit in SkinnedHero.Fingers)
                    for (var k = 1; k <= 4; k++)
                        if (bones.TryGetValue(side.Name + "Hand" + digit + k, out var joint))
                            before[joint] = (joint.localToWorldMatrix, s);
                // Chains nest, so scaling every offset scales the whole hand about the wrist (thumb included).
                foreach (var digit in SkinnedHero.Fingers)
                    for (var k = 1; k <= 4; k++)
                        if (bones.TryGetValue(side.Name + "Hand" + digit + k, out var joint))
                            joint.localPosition *= plan.Scale[s];
                for (var f = 0; f < 4; f++)
                {
                    // In chain order, so each child is placed after its parent has moved.
                    for (var k = 0; k < 4; k++)
                    {
                        side.Target[f, k] = toWorld[s].MultiplyPoint3x4(plan.Target[s, f, k]);
                        side.Joints[f, k].position = side.Target[f, k];
                    }
                    // Not the knuckles: the clips aim the hand at the Index1 and Ring1 offsets (DirectClip), and the
                    // sheath is placed from the draw clip; the knuckles only slid along their own line from the wrist.
                    for (var k = 1; k < 4; k++)
                        skeleton?.Rest?.ReorientOffset(side.Name + "Hand" + Digits[f] + (k + 1), side.Joints[f, k].localPosition);
                }
                if (side.Thumb == null || plan.Thumb == null) continue;
                // The thumbs differed by up to 1.5 mm too: both take the mirrored mean, like the fingers.
                for (var k = 0; k < 4; k++)
                    side.Thumb[k].position = toWorld[s].MultiplyPoint3x4(s == 0 ? plan.Thumb[k] : Mirror(plan.Thumb[k]));
                for (var k = 0; k < 4; k++)
                    skeleton?.Rest?.ReorientOffset(side.Name + "HandThumb" + (k + 1), side.Thumb[k].localPosition);
            }

            var processed = new List<(Mesh mesh, Transform[] bones, Matrix4x4[] binds)>();
            foreach (var skin in skins)
            {
                var mesh = skin.sharedMesh;
                if (mesh == null || !mesh.isReadable || Done.Contains(mesh)) continue;
                var joints = skin.bones;
                if (Array.IndexOf(joints, sides[0].Hand) < 0 && Array.IndexOf(joints, sides[1].Hand) < 0) continue;
                Done.Add(mesh);
                var binds = mesh.bindposes;
                processed.Add((mesh, joints, binds));
                // The skin keeps its place but grows with its hand: each bone's bind matrix takes the inverse of its
                // move, after the hand's growth.
                for (var i = 0; i < binds.Length; i++)
                    if (joints[i] != null && before.TryGetValue(joints[i], out var old))
                        binds[i] = joints[i].worldToLocalMatrix * grow[old.side] * old.was * binds[i];
                mesh.bindposes = binds;
                var weights = mesh.boneWeights;
                if (weights.Length != mesh.vertexCount) continue;
                if (mesh == fitted) Symmetrize(mesh, sides, joints, weights, plan, 1f / Mathf.Max(1e-6f, toWorld[0].lossyScale.x));
                var vertices = mesh.vertices;
                foreach (var side in sides) Reweight(side, joints, binds, vertices, weights);
                mesh.boneWeights = weights;
            }

            if (plan.Fist == null)
            {
                var vertices = fitted.vertices;
                var weights = fitted.boneWeights;
                var joints = reference.bones;
                var area = VertexAreas(fitted.triangles, vertices);
                // The finger's line is read from its own skin: the middle and end joints move across onto it, and the
                // end joint into the modelled fingertip, so that the fold axis SkinnedHero reads from them stands square
                // to the finger as modelled. Both hands read nearly the same line now; they take the mirrored mean.
                // The line is read from the skin each joint carries, and that changes when the joints move and the
                // skin is weighted again: a few rounds, until the line the weights give is the one the joints stand on
                // (once, the index came out 2 degrees off its own skin).
                for (var pass = 0; pass < 3; pass++)
                {
                    var line = new Vector3[2, 4, 4];
                    for (var s = 0; s < 2; s++)
                        for (var f = 0; f < 4; f++)
                        {
                            var (origin, dir, tip, palm) = SkinLine(sides[s], s == 1, f, joints, toWorld[s], vertices, weights, area);
                            Vector3 Onto(Vector3 p)
                            {
                                var d = p - origin;
                                var off = d - dir * Vector3.Dot(d, dir);
                                return p - (off - palm * Vector3.Dot(off, palm));
                            }
                            for (var k = 1; k < 3; k++) line[s, f, k] = InMesh(s, Onto(toWorld[s].MultiplyPoint3x4(plan.Target[s, f, k])));
                            line[s, f, 3] = InMesh(s, Onto(tip));
                        }

                    for (var f = 0; f < 4; f++)
                    {
                        var mean = new Vector3[4];
                        mean[0] = plan.Target[0, f, 0];
                        for (var k = 1; k < 4; k++) mean[k] = 0.5f * (line[0, f, k] + line[1, f, k]);
                        if (f == 1)
                        {
                            // HeroAnatomy's contract is the wrist to middle fingertip path: the end joint takes up the difference.
                            var path = Vector3.Distance(plan.Wrist, mean[0]) + Vector3.Distance(mean[0], mean[1]) + Vector3.Distance(mean[1], mean[2]);
                            var last = mean[3] - mean[2];
                            mean[3] = mean[2] + last.normalized * Mathf.Max(0.5f * last.magnitude, plan.Reach - path);
                        }
                        for (var k = 1; k < 4; k++)
                        {
                            plan.Target[0, f, k] = mean[k];
                            plan.Target[1, f, k] = Mirror(mean[k]);
                        }
                    }

                    for (var s = 0; s < 2; s++)
                        for (var f = 0; f < 4; f++)
                        {
                            var side = sides[s];
                            var was = new Matrix4x4[4];
                            for (var k = 1; k < 4; k++) was[k] = side.Joints[f, k].localToWorldMatrix;
                            for (var k = 1; k < 4; k++)
                            {
                                side.Target[f, k] = toWorld[s].MultiplyPoint3x4(plan.Target[s, f, k]);
                                side.Joints[f, k].position = side.Target[f, k];
                            }
                            for (var k = 1; k < 4; k++)
                            {
                                var joint = side.Joints[f, k];
                                skeleton?.Rest?.ReorientOffset(side.Name + "Hand" + Digits[f] + (k + 1), joint.localPosition);
                                foreach (var mesh in processed)
                                {
                                    var i = Array.IndexOf(mesh.bones, joint);
                                    if (i >= 0) mesh.binds[i] = joint.worldToLocalMatrix * was[k] * mesh.binds[i];
                                }
                            }
                        }
                    foreach (var mesh in processed)
                    {
                        mesh.mesh.bindposes = mesh.binds;
                        // The weights were given out from the joints before they moved onto the skin's line: again from
                        // where they are now, so each crease stays on its joint.
                        var given = mesh.mesh.boneWeights;
                        if (given.Length != mesh.mesh.vertexCount) continue;
                        var at = mesh.mesh.vertices;
                        foreach (var side in sides) Reweight(side, mesh.bones, mesh.binds, at, given);
                        mesh.mesh.boneWeights = given;
                    }
                    weights = fitted.boneWeights;
                }

                plan.Fist = new float[2, 4];
                for (var s = 0; s < 2; s++)
                    FistReach(sides[s], s == 1, joints, toWorld[s], vertices, weights, plan.Fist, s);
                // Both hands close alike: the mean of what each hand's skin asks for.
                for (var f = 0; f < 4; f++) plan.Fist[0, f] = plan.Fist[1, f] = 0.5f * (plan.Fist[0, f] + plan.Fist[1, f]);
                Contacts = new[] { plan.Fist[0, 0], plan.Fist[0, 1], plan.Fist[0, 2], plan.Fist[0, 3] };

                plan.ThumbPose = sides[0].Thumb != null && sides[1].Thumb != null;
            }

            for (var s = 0; s < 2; s++)
            {
                for (var f = 0; f < 4; f++)
                    Fists[sides[s].Joints[f, 0]] = (plan.Fist[s, f], f);
                if (!plan.ThumbPose) continue;
                Thumbs[sides[s].Thumb[0]] = (ThumbAxes(sides[s]), (float[])ThumbFist.Clone(), (float[])ThumbProgress.Clone());
            }
        }

        // The thumb's pose in a closed fist, in the left hand's frame (see ThumbFrame; x across toward the index, y along
        // the hand, z out of the palm): Thumb1 turns about the first axis, Thumb2 and Thumb3 about the second, by these
        // angles in degrees. Searched offline on the symmetrised hero hands (both at once, the fingers closed with
        // Shares) for the end phalanx lying over the backs of the curled index and middle fingers, as in a natural
        // fist, within 2 mm of them and sunk into no skin by more than 1 mm: the thumb neither buried in the fingers
        // nor left straight beside them.
        internal static readonly Vector3 ThumbBase = new Vector3(-0.3308f, -0.6412f, -0.6924f);
        internal static readonly Vector3 ThumbBend = new Vector3(0.5061f, -0.8375f, 0.2060f);
        internal static readonly float[] ThumbFist = { 16.1f, 21.8f, 60.7f };

        // How much of that pose the thumb takes at each 5 degrees of the hand's fold (0 to 95). It never goes back:
        // it closes with the hand to a third, waits from 50 to 75 degrees while the curling index and middle pass under
        // its pad (any further and they cut into it, mapped every 5 degrees and tenth of the pose on both hands), then
        // wraps over them as the fist closes.
        internal static readonly float[] ThumbProgress =
        {
            0f, 0.035f, 0.07f, 0.105f, 0.14f, 0.175f, 0.21f, 0.245f, 0.28f, 0.315f,
            0.35f, 0.36f, 0.36f, 0.36f, 0.37f, 0.4f, 0.6f, 0.75f, 0.9f, 1f,
        };

        /// <summary>
        /// The hand's frame the thumb's pose is written in, as the hand benches read it with the fingers flat:
        /// out of the palm (the side the thumb's tip is on), along toward the four knuckles' middle, across toward
        /// the index.
        /// </summary>
        internal static (Vector3 across, Vector3 along, Vector3 palm) ThumbFrame(Transform wrist, Transform[] knuckles, Transform thumbTip)
        {
            var w = wrist.position;
            var palm = Vector3.Cross(knuckles[0].position - w, knuckles[3].position - w).normalized;
            if (Vector3.Dot(thumbTip.position - w, palm) < 0f) palm = -palm;
            var middle = Vector3.zero;
            foreach (var k in knuckles) middle += k.position;
            var along = Vector3.ProjectOnPlane(middle / knuckles.Length - w, palm).normalized;
            var across = Vector3.Cross(palm, along);
            if (Vector3.Dot(knuckles[0].position - knuckles[3].position, across) < 0f) across = -across;
            return (across, along, palm);
        }

        /// <summary>
        /// The world axes Thumb1, Thumb2 and Thumb3 turn about, as the hand stands now. The right hand's frame is a
        /// mirror image of the left's, so the same axis written in it turns the other way: reversed.
        /// </summary>
        private static Vector3[] ThumbAxes(Side side)
        {
            var knuckles = new[] { side.Joints[0, 0], side.Joints[1, 0], side.Joints[2, 0], side.Joints[3, 0] };
            var (x, y, z) = ThumbFrame(side.Hand, knuckles, side.Thumb[3]);
            var mirror = Vector3.Dot(Vector3.Cross(x, y), z) < 0f ? -1f : 1f;
            Vector3 World(Vector3 u) => (mirror * (u.x * x + u.y * y + u.z * z)).normalized;
            return new[] { World(ThumbBase), World(ThumbBend), World(ThumbBend) };
        }

        /// <summary>
        /// The hand's frame at its wrist: across (toward the index on either hand), along the hand, and out of the palm.
        /// Points read in it are alike on both hands; axes of turn come out reversed on the right hand.
        /// </summary>
        private static (Vector3 across, Vector3 along, Vector3 palm) Frame(Side side, bool right)
        {
            var wrist = side.Hand.position;
            var index = side.Joints[0, 0].position;
            var little = side.Joints[3, 0].position;
            var palm = Vector3.Cross(index - wrist, little - wrist).normalized;
            if (right) palm = -palm;
            var along = Vector3.ProjectOnPlane((index + little) * 0.5f - wrist, palm).normalized;
            var across = Vector3.Cross(palm, along);
            if (Vector3.Dot(index - little, across) < 0f) across = -across;
            return (across, along, palm);
        }

        /// <summary>The last fist scales found, index to little finger (both hands share them), for the benches.</summary>
        internal static float[] Contacts { get; private set; }

        /// <summary>The fist scale <see cref="Fit"/> found for the finger that starts at this knuckle, or 1.</summary>
        internal static float TakeFist(Transform knuckle) => TakeFist(knuckle, out _);

        /// <summary>The same, with the finger's share of its fold at each joint (see <see cref="Shares"/>); null when none.</summary>
        internal static float TakeFist(Transform knuckle, out float[] share)
        {
            share = null;
            if (knuckle == null || !Fists.Remove(knuckle, out var found)) return 1f;
            share = (float[])Shares[found.finger].Clone();
            return found.scale;
        }

        /// <summary>
        /// The world axes (as the hand stands now) Thumb1 to Thumb3 turn about, their turns in a closed fist and the
        /// share of those the thumb takes at each 5 degrees of the hand's fold, that <see cref="Fit"/> left for the
        /// thumb that starts at this bone; false when there is none.
        /// </summary>
        internal static bool TakeThumb(Transform first, out Vector3[] axes, out float[] angles, out float[] progress)
        {
            axes = null;
            angles = progress = null;
            if (first == null || !Thumbs.Remove(first, out var found)) return false;
            (axes, angles, progress) = found;
            return true;
        }

        /// <summary>
        /// The Meshy hands are not mirror images of each other: the right index is thicker, the right little finger
        /// 5 mm longer, the right thumb's end 3 mm lower, and the fingertips 2.5 to 5 mm apart. Each finger and thumb
        /// of either hand is moved onto the mean of the two, in mesh space (x = 0 is the body's middle), without
        /// adding or reordering vertices. First along the digit: the centres of its cross-sections are matched at the
        /// same fraction of each hand's digit length, which evens out the lengths too. Then across it: each vertex
        /// goes halfway to the other hand's skin. The palm stays; the move fades in past the web, and on the thumb
        /// past its first joint (the ball of the thumb is the palm's). Normals turn with the surface they lie on.
        /// </summary>
        private static void Symmetrize(Mesh mesh, Side[] sides, Transform[] joints, BoneWeight[] weights, Plan plan, float unit)
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var digits = plan.Thumb != null ? 5 : 4;
            // Which hand a vertex belongs to: its main bone is that hand or one of its four fingers; the thumb's
            // bones name the thumb outright.
            var owner = new Dictionary<int, int>();
            var thumbOf = new Dictionary<int, int>();
            for (var s = 0; s < 2; s++)
            {
                var hand = Array.IndexOf(joints, sides[s].Hand);
                if (hand >= 0) owner[hand] = s;
                for (var f = 0; f < 4; f++)
                    for (var k = 0; k < 3; k++)
                    {
                        var i = Array.IndexOf(joints, sides[s].Joints[f, k]);
                        if (i >= 0) owner[i] = s;
                    }
                if (digits < 5 || sides[s].Thumb == null) continue;
                for (var k = 0; k < 3; k++)
                {
                    var i = Array.IndexOf(joints, sides[s].Thumb[k]);
                    if (i >= 0) thumbOf[i] = s;
                }
            }

            Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);
            var line = new Vector3[digits][];
            for (var f = 0; f < 4; f++) line[f] = new[] { plan.Base[f, 0], plan.Base[f, 1], plan.Base[f, 2], plan.Base[f, 3] };
            if (digits == 5) line[4] = (Vector3[])plan.Thumb.Clone();
            // Where each digit's move starts, as a fraction of its length: the web for a finger, the thumb's second
            // joint for the thumb.
            var from = new float[digits];

            // Every hand vertex, in the left hand's space, goes to the finger whose line (wrist, then joints) runs nearest.
            var finger = new int[vertices.Length];
            var arc = new float[vertices.Length];
            var at = new Vector3[vertices.Length];
            var length = new float[2, digits];
            for (var v = 0; v < vertices.Length; v++)
            {
                finger[v] = -1;
                var top = Dominant(weights[v]);
                int s, f;
                if (thumbOf.TryGetValue(top, out s)) f = 4;
                else if (owner.TryGetValue(top, out s))
                {
                    var p0 = s == 0 ? vertices[v] : Mirror(vertices[v]);
                    var best = float.MaxValue;
                    f = 0;
                    for (var g = 0; g < 4; g++)
                    {
                        var d = Segment(p0, plan.Wrist, line[g][0]);
                        for (var k = 0; k < 3; k++) d = Mathf.Min(d, Segment(p0, line[g][k], line[g][k + 1]));
                        if (d >= best) continue;
                        best = d;
                        f = g;
                    }
                }
                else continue;
                var p = s == 0 ? vertices[v] : Mirror(vertices[v]);
                finger[v] = s * digits + f;
                at[v] = p;
                arc[v] = Arc(line[f], p);
                length[s, f] = Mathf.Max(length[s, f], arc[v]);
            }
            if (digits == 5)
            {
                var span = 0.5f * (length[0, 4] + length[1, 4]);
                from[4] = span > 0f ? Vector3.Distance(line[4][0], line[4][1]) / span : 0f;
            }

            // Each digit's triangles, and the centre of its cross-section at each station.
            var own = new List<int>[2 * digits];
            for (var i = 0; i < own.Length; i++) own[i] = new List<int>();
            for (var t = 0; t < triangles.Length; t += 3)
            {
                var c = finger[triangles[t]];
                if (c >= 0 && finger[triangles[t + 1]] == c && finger[triangles[t + 2]] == c) own[c].Add(t);
            }
            var phi = new float[digits, Stations];
            for (var f = 0; f < digits; f++)
                for (var i = 0; i < Stations; i++) phi[f, i] = Mathf.Lerp(from[f] + FirstStation, LastStation, i / (Stations - 1f));
            var centre = new Vector3[2 * digits, Stations];
            var found = new bool[2 * digits, Stations];
            for (var c = 0; c < own.Length; c++)
            {
                var f = c % digits;
                if (length[c / digits, f] <= 0f) continue;
                for (var i = 0; i < Stations; i++)
                    found[c, i] = Section(own[c], triangles, at, line[f], phi[f, i] * length[c / digits, f], 0.012f * unit, out centre[c, i]);
            }

            // Along the digit: each station's centre goes to the mean of the two hands' centres there.
            var moved = (Vector3[])at.Clone();
            var usable = new List<int>();
            for (var v = 0; v < vertices.Length; v++)
            {
                if (finger[v] < 0) continue;
                var c = finger[v];
                var s = c / digits;
                var f = c % digits;
                var other = (1 - s) * digits + f;
                if (length[s, f] <= 0f || length[1 - s, f] <= 0f) continue;
                var x = arc[v] / length[s, f];
                var fade = Smooth(from[f], from[f] + FadeIn, x);
                if (fade <= 0f) continue;
                usable.Clear();
                for (var i = 0; i < Stations; i++)
                    if (found[c, i] && found[other, i]) usable.Add(i);
                if (usable.Count == 0) continue;
                // Piecewise linear between the stations both hands have, held at the first and the last.
                var lo = usable[0];
                var hi = lo;
                foreach (var i in usable)
                {
                    hi = i;
                    if (phi[f, i] >= x) break;
                    lo = i;
                }
                var t = hi == lo ? 0f : Mathf.InverseLerp(phi[f, lo], phi[f, hi], x);
                var mine = Vector3.Lerp(centre[c, lo], centre[c, hi], t);
                var mean = 0.5f * (mine + Vector3.Lerp(centre[other, lo], centre[other, hi], t));
                var target = at[v] + (mean - mine);
                if (x > phi[f, hi])
                {
                    // Past the last station, the fingertip: stretched along the finger to the mean length.
                    var tangent = Tangent(line[f], arc[v]);
                    var ahead = Vector3.Dot(at[v] - mine, tangent);
                    target += tangent * (ahead * (0.5f * (length[0, f] + length[1, f]) / length[s, f] - 1f));
                }
                moved[v] = Vector3.Lerp(at[v], target, fade);
            }

            // Across the digit: halfway to the other hand's skin, where it is near. Both hands meet in the middle;
            // a few rounds close what the first leaves, as each skin moves under the other's nearest points.
            var result = (Vector3[])moved.Clone();
            for (var round = 0; round < AcrossRounds; round++)
            {
                for (var v = 0; v < vertices.Length; v++)
                {
                    if (finger[v] < 0) continue;
                    var c = finger[v];
                    var s = c / digits;
                    var f = c % digits;
                    var other = (1 - s) * digits + f;
                    if (length[s, f] <= 0f || own[other].Count == 0) continue;
                    var fade = Smooth(from[f] + 0.05f, from[f] + 0.2f, arc[v] / length[s, f]);
                    if (fade <= 0f) continue;
                    var p = moved[v];
                    var best = float.MaxValue;
                    var near = p;
                    foreach (var t in own[other])
                    {
                        var q = Closest(p, moved[triangles[t]], moved[triangles[t + 1]], moved[triangles[t + 2]]);
                        var d = (q - p).sqrMagnitude;
                        if (d >= best) continue;
                        best = d;
                        near = q;
                    }
                    var gap = Mathf.Sqrt(best);
                    fade *= 1f - Smooth(0.003f * unit, 0.006f * unit, gap);
                    result[v] = p + (near - p) * (0.5f * fade);
                }
                Array.Copy(result, moved, moved.Length);
            }

            var before = mesh.vertices;
            for (var v = 0; v < vertices.Length; v++)
                if (finger[v] >= 0) vertices[v] = finger[v] < digits ? result[v] : Mirror(result[v]);
            // The face, the hair and the shader place themselves by the mesh's bounds: they stay as imported.
            var bounds = mesh.bounds;
            mesh.vertices = vertices;
            mesh.bounds = bounds;
            CarryNormals(mesh, before, vertices);
        }

        /// <summary>
        /// Turns the imported normals (and tangents) of moved vertices as the surface around them turned: each by the
        /// rotation from the area-weighted face normal of its neighbourhood before the move to the one after. Split
        /// vertices (UV seams) share their neighbourhood, so a seam stays closed.
        /// </summary>
        private static void CarryNormals(Mesh mesh, Vector3[] before, Vector3[] after)
        {
            var normals = mesh.normals;
            if (normals.Length != after.Length) return;
            var tangents = mesh.tangents;
            var triangles = mesh.triangles;
            var changed = new bool[after.Length];
            var any = false;
            for (var v = 0; v < after.Length; v++)
            {
                changed[v] = (after[v] - before[v]).sqrMagnitude > 1e-14f;
                any |= changed[v];
            }
            if (!any) return;
            // Welded by place: the faces around a point, whichever copy of it they use.
            var weld = new Dictionary<Vector3, int>();
            var key = new int[after.Length];
            for (var v = 0; v < after.Length; v++)
            {
                if (!weld.TryGetValue(before[v], out var id)) weld[before[v]] = id = weld.Count;
                key[v] = id;
            }
            var was = new Vector3[weld.Count];
            var now = new Vector3[weld.Count];
            var touched = new bool[weld.Count];
            for (var v = 0; v < after.Length; v++)
                if (changed[v]) touched[key[v]] = true;
            for (var t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                if (!touched[key[a]] && !touched[key[b]] && !touched[key[c]]) continue;
                var n0 = Vector3.Cross(before[b] - before[a], before[c] - before[a]);
                var n1 = Vector3.Cross(after[b] - after[a], after[c] - after[a]);
                foreach (var i in new[] { a, b, c })
                {
                    was[key[i]] += n0;
                    now[key[i]] += n1;
                }
            }
            for (var v = 0; v < after.Length; v++)
            {
                var k = key[v];
                if (!touched[k] || was[k].sqrMagnitude < 1e-24f || now[k].sqrMagnitude < 1e-24f) continue;
                var turn = Quaternion.FromToRotation(was[k], now[k]);
                normals[v] = turn * normals[v];
                if (tangents.Length == after.Length)
                {
                    var t3 = turn * (Vector3)tangents[v];
                    tangents[v] = new Vector4(t3.x, t3.y, t3.z, tangents[v].w);
                }
            }
            mesh.normals = normals;
            if (tangents.Length == after.Length) mesh.tangents = tangents;
        }

        /// <summary>Arc length along a joint line to the point nearest <paramref name="p"/>, the line run on past both ends.</summary>
        private static float Arc(Vector3[] line, Vector3 p)
        {
            var best = float.MaxValue;
            var arc = 0f;
            var run = 0f;
            for (var i = 0; i + 1 < line.Length; i++)
            {
                var ab = line[i + 1] - line[i];
                var span = ab.magnitude;
                var dir = ab / Mathf.Max(1e-9f, span);
                var t = Vector3.Dot(p - line[i], dir);
                if (i > 0) t = Mathf.Max(0f, t);
                if (i + 2 < line.Length) t = Mathf.Min(span, t);
                var d = (line[i] + dir * t - p).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    arc = run + t;
                }
                run += span;
            }
            return arc;
        }

        private static Vector3 Point(Vector3[] line, float arc, out Vector3 tangent)
        {
            var run = 0f;
            for (var i = 0; i + 1 < line.Length; i++)
            {
                var ab = line[i + 1] - line[i];
                var span = ab.magnitude;
                tangent = ab / Mathf.Max(1e-9f, span);
                if (arc <= run + span || i + 2 == line.Length) return line[i] + tangent * (arc - run);
                run += span;
            }
            tangent = Vector3.forward;
            return line[0];
        }

        private static Vector3 Tangent(Vector3[] line, float arc)
        {
            Point(line, arc, out var tangent);
            return tangent;
        }

        /// <summary>
        /// The centre of a finger's outline where the plane square to its line at <paramref name="arc"/> cuts its
        /// triangles: the mean of the cut segments, weighted by their length, within <paramref name="reach"/> of the line.
        /// </summary>
        private static bool Section(List<int> own, int[] triangles, Vector3[] at, Vector3[] line, float arc, float reach, out Vector3 centre)
        {
            var origin = Point(line, arc, out var normal);
            var sum = Vector3.zero;
            var total = 0f;
            var cut = new Vector3[3];
            foreach (var t in own)
            {
                var n = 0;
                for (var e = 0; e < 3; e++)
                {
                    var a = at[triangles[t + e]];
                    var b = at[triangles[t + (e + 1) % 3]];
                    var da = Vector3.Dot(a - origin, normal);
                    var db = Vector3.Dot(b - origin, normal);
                    if ((da > 0f) == (db > 0f)) continue;
                    if (n < 3) cut[n] = a + (b - a) * (da / (da - db));
                    n++;
                }
                if (n != 2) continue;
                var mid = 0.5f * (cut[0] + cut[1]);
                if ((mid - origin).sqrMagnitude > reach * reach) continue;
                var span = Vector3.Distance(cut[0], cut[1]);
                sum += mid * span;
                total += span;
            }
            centre = total > 0f ? sum / total : origin;
            return total > 0f;
        }

        /// <summary>The point of triangle abc nearest p.</summary>
        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            var bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            var cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            var denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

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

        /// <summary>Each vertex's share of the surface: a third of the area of every triangle it is a corner of.</summary>
        private static float[] VertexAreas(int[] triangles, Vector3[] vertices)
        {
            var area = new float[vertices.Length];
            for (var t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                var third = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).magnitude / 6f;
                area[a] += third;
                area[b] += third;
                area[c] += third;
            }
            return area;
        }

        /// <summary>
        /// A finger's line from its own skin, in world space, flattened onto the palm's plane: through the centres of
        /// the cross-sections of what its middle and end phalanges carry, with the centre of its last 4 mm (the
        /// fingertip).
        /// </summary>
        private static (Vector3 origin, Vector3 dir, Vector3 tip, Vector3 palm) SkinLine(Side side, bool right, int f,
            Transform[] joints, Matrix4x4 toWorld, Vector3[] vertices, BoneWeight[] weights, float[] area)
        {
            var wrist = side.Hand.position;
            var palm = Vector3.Cross(side.Joints[0, 0].position - wrist, side.Joints[3, 0].position - wrist).normalized;
            if (right) palm = -palm;
            var j2 = side.Joints[f, 1].position;
            var hint = Vector3.ProjectOnPlane(side.Joints[f, 3].position - j2, palm).normalized;
            var distal = new HashSet<int> { Array.IndexOf(joints, side.Joints[f, 1]), Array.IndexOf(joints, side.Joints[f, 2]) };
            var all = new HashSet<int>(distal) { Array.IndexOf(joints, side.Joints[f, 0]) };
            var flat = new List<Vector3>();
            var mass = new List<float>();
            var skin = new List<Vector3>();
            for (var v = 0; v < vertices.Length; v++)
            {
                var top = Dominant(weights[v]);
                if (!all.Contains(top)) continue;
                var p = toWorld.MultiplyPoint3x4(vertices[v]);
                skin.Add(p);
                if (!distal.Contains(top)) continue;
                flat.Add(p - palm * Vector3.Dot(p - wrist, palm));
                mass.Add(area[v]);
            }
            if (flat.Count < 6) return (j2, hint, side.Joints[f, 3].position, palm);

            // The centre of each 2 mm slice across the finger, by surface: read vertex by vertex, the side meshed more
            // densely pulled the line over (the two index fingers, mirror images, read 4 degrees apart). The end
            // slices, cut short by the knuckle and the rounded tip, are left out.
            var centres = SliceCentres(flat, mass, j2, hint);
            if (centres.Count < 3) centres = flat;
            var origin = Vector3.zero;
            foreach (var p in centres) origin += p;
            origin /= centres.Count;
            float xx = 0f, xy = 0f, xz = 0f, yy = 0f, yz = 0f, zz = 0f;
            foreach (var p in centres)
            {
                var d = p - origin;
                xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
            }
            var dir = hint;
            for (var i = 0; i < 64; i++)
            {
                var next = new Vector3(xx * dir.x + xy * dir.y + xz * dir.z, xy * dir.x + yy * dir.y + yz * dir.z, xz * dir.x + yz * dir.y + zz * dir.z);
                if (next.sqrMagnitude < 1e-20f) break;
                dir = next.normalized;
            }
            dir = Vector3.ProjectOnPlane(dir, palm).normalized;
            if (Vector3.Dot(dir, hint) < 0f) dir = -dir;

            var far = float.MinValue;
            foreach (var p in skin) far = Mathf.Max(far, Vector3.Dot(p - j2, dir));
            var sum = Vector3.zero;
            var count = 0;
            foreach (var p in skin)
                if (Vector3.Dot(p - j2, dir) >= far - 0.004f)
                {
                    sum += p;
                    count++;
                }
            return (origin, dir, count > 0 ? sum / count : side.Joints[f, 3].position, palm);
        }

        /// <summary>The surface-weighted centre of each 2 mm slice of the points along a line, the two end slices left out.</summary>
        internal static List<Vector3> SliceCentres(List<Vector3> points, List<float> mass, Vector3 start, Vector3 along)
        {
            const float slice = 0.002f;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in points)
            {
                var t = Vector3.Dot(p - start, along);
                lo = Mathf.Min(lo, t);
                hi = Mathf.Max(hi, t);
            }
            var count = Mathf.Max(1, Mathf.CeilToInt((hi - lo) / slice));
            var sum = new Vector3[count];
            var weight = new float[count];
            for (var i = 0; i < points.Count; i++)
            {
                var b = Mathf.Clamp((int)((Vector3.Dot(points[i] - start, along) - lo) / slice), 0, count - 1);
                sum[b] += points[i] * mass[i];
                weight[b] += mass[i];
            }
            var centres = new List<Vector3>();
            for (var b = 1; b < count - 1; b++)
                if (weight[b] > 0f) centres.Add(sum[b] / weight[b]);
            return centres;
        }

        /// <summary>
        /// How much each finger's fold must be scaled for its pad to come to rest on the palm in a closed fist (the
        /// "Dedos" joint at its 95 degree stop): too little and the fingertip hangs off the palm, too much and it
        /// sinks into it. Each finger folds rigidly about the axis <see cref="SkinnedHero"/> uses; the palm skin is
        /// what the hand bone carries on the palm's side, the ball of the thumb included, skinned too, since near the
        /// knuckles it follows them. It is
        /// told by place alone, not by normals, which later passes recompute: only the outermost skin over each point
        /// of the palm counts (see <see cref="Clearance"/>). The scale is searched until the pad clears the palm by
        /// 1.5 mm, twice over so that each finger sees the others' knuckles where they end up.
        /// </summary>
        private static void FistReach(Side side, bool right, Transform[] joints, Matrix4x4 toWorld, Vector3[] vertices,
            BoneWeight[] weights, float[,] fist, int s)
        {
            var hand = Array.IndexOf(joints, side.Hand);
            var knuckle = new int[4];
            for (var f = 0; f < 4; f++) knuckle[f] = Array.IndexOf(joints, side.Joints[f, 0]);

            var wrist = side.Hand.position;
            var palm = Vector3.Cross(side.Joints[0, 0].position - wrist, side.Joints[3, 0].position - wrist).normalized;
            if (right) palm = -palm;
            var along = Vector3.ProjectOnPlane((side.Joints[0, 0].position + side.Joints[3, 0].position) * 0.5f - wrist, palm).normalized;
            var across = Vector3.Cross(palm, along);
            Vector3 Local(Vector3 world)
            {
                var d = world - wrist;
                return new Vector3(Vector3.Dot(d, across), Vector3.Dot(d, along), Vector3.Dot(d, palm));
            }

            var axes = new Vector3[4];
            for (var f = 0; f < 4; f++)
            {
                var finger = Vector3.ProjectOnPlane(side.Joints[f, 3].position - side.Joints[f, 1].position, palm);
                axes[f] = Vector3.Cross(finger, palm).normalized;
                if (Vector3.Dot(Quaternion.AngleAxis(30f, axes[f]) * finger, palm) < Vector3.Dot(finger, palm)) axes[f] = -axes[f];
            }

            // Palm skin: rest position, and what each knuckle carries of it.
            var palmRest = new List<Vector3>();
            var palmKnuckle = new List<float[]>();
            var pads = new List<Vector3>[4];
            var ends = new float[4];
            for (var f = 0; f < 4; f++)
            {
                pads[f] = new List<Vector3>();
                ends[f] = float.MinValue;
            }
            var own = new int[vertices.Length];
            for (var v = 0; v < vertices.Length; v++)
            {
                var w = weights[v];
                var world = toWorld.MultiplyPoint3x4(vertices[v]);
                own[v] = -1;
                var top = Dominant(w);
                for (var f = 0; f < 4; f++)
                    for (var k = 0; k < 3; k++)
                        if (joints[top] == side.Joints[f, k]) own[v] = f;
                if (own[v] >= 0)
                {
                    var f = own[v];
                    var dir = (side.Joints[f, 3].position - side.Joints[f, 1].position).normalized;
                    ends[f] = Mathf.Max(ends[f], Vector3.Dot(world - side.Joints[f, 1].position, dir));
                }
                if (top != hand) continue;
                var p = Local(world);
                // The palm's side of the knuckle plane, away from the wrist, with the ball of the thumb: the index's
                // pad lands on it in a fist.
                if (p.y < 0.03f || p.z <= 0f) continue;
                palmRest.Add(world);
                var carried = new float[4];
                for (var f = 0; f < 4; f++) carried[f] = WeightOn(w, knuckle[f]);
                palmKnuckle.Add(carried);
            }
            for (var v = 0; v < vertices.Length; v++)
            {
                if (own[v] < 0) continue;
                var f = own[v];
                var world = toWorld.MultiplyPoint3x4(vertices[v]);
                var dir = (side.Joints[f, 3].position - side.Joints[f, 1].position).normalized;
                if (Vector3.Dot(world - side.Joints[f, 1].position, dir) >= ends[f] - 0.009f) pads[f].Add(world);
            }

            var scale = new[] { 1f, 1f, 1f, 1f };
            var palmNow = new Vector3[palmRest.Count];
            void Skin()
            {
                for (var i = 0; i < palmRest.Count; i++)
                {
                    var p = palmRest[i];
                    var moved = p;
                    for (var f = 0; f < 4; f++)
                    {
                        var w = palmKnuckle[i][f];
                        if (w <= 0f) continue;
                        var j1 = side.Joints[f, 0].position;
                        var turned = j1 + Quaternion.AngleAxis(95f * Shares[f][0] * scale[f], axes[f]) * (p - j1);
                        moved += w * (turned - p);
                    }
                    palmNow[i] = Local(moved);
                }
            }

            float Gap(int f)
            {
                Skin();
                var j1 = side.Joints[f, 0].position;
                var j2 = side.Joints[f, 1].position;
                var j3 = side.Joints[f, 2].position;
                var r1 = Quaternion.AngleAxis(95f * Shares[f][0] * scale[f], axes[f]);
                var r2 = Quaternion.AngleAxis(95f * Shares[f][1] * scale[f], axes[f]);
                var r3 = Quaternion.AngleAxis(95f * Shares[f][2] * scale[f], axes[f]);
                var gap = float.MaxValue;
                foreach (var rest in pads[f])
                {
                    var p = j3 + r3 * (rest - j3);
                    p = j2 + r2 * (p - j2);
                    p = Local(j1 + r1 * (p - j1));
                    gap = Mathf.Min(gap, Clearance(p, palmNow));
                }
                return gap;
            }

            const float clear = 0.0015f, least = 0.65f, most = 1.2f;
            for (var pass = 0; pass < 2; pass++)
                for (var f = 0; f < 4; f++)
                {
                    if (palmRest.Count == 0 || pads[f].Count == 0) continue;
                    scale[f] = most;
                    if (Gap(f) > clear) continue;
                    scale[f] = least;
                    if (Gap(f) < clear) continue;
                    float low = least, high = most;
                    for (var i = 0; i < 16; i++)
                    {
                        scale[f] = 0.5f * (low + high);
                        if (Gap(f) > clear) low = scale[f];
                        else high = scale[f];
                    }
                    scale[f] = 0.5f * (low + high);
                }
            for (var f = 0; f < 4; f++) fist[s, f] = scale[f];
        }

        /// <summary>
        /// How far a point (hand frame: x across, y along, z out of the palm) is above the palm skin: the outermost
        /// skin within 6 mm of it across the palm, or the nearest skin within 10 mm when the palm is sparse there,
        /// negative under it; the straight distance when it is not over the palm at all.
        /// </summary>
        internal static float Clearance(Vector3 p, IReadOnlyList<Vector3> palm)
        {
            var surface = float.MinValue;
            var nearest = float.MaxValue;
            var nearestZ = 0f;
            var straight = float.MaxValue;
            foreach (var q in palm)
            {
                var dx = p.x - q.x;
                var dy = p.y - q.y;
                var flat = dx * dx + dy * dy;
                if (flat < 0.006f * 0.006f) surface = Mathf.Max(surface, q.z);
                if (flat < nearest)
                {
                    nearest = flat;
                    nearestZ = q.z;
                }
                straight = Mathf.Min(straight, (p - q).sqrMagnitude);
            }
            if (surface > float.MinValue) return p.z - surface;
            return nearest < 0.01f * 0.01f ? p.z - nearestZ : Mathf.Sqrt(straight);
        }

        private static Matrix4x4 MeshToWorld(SkinnedMeshRenderer skin, Transform hand)
        {
            var index = Array.IndexOf(skin.bones, hand);
            return hand.localToWorldMatrix * skin.sharedMesh.bindposes[index];
        }

        private static float Smooth(float from, float to, float x)
        {
            var t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static float Segment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
            return (a + ab * t - p).sqrMagnitude;
        }

        /// <summary>Half width of each joint's skin blend (mm), per hand, as <see cref="Reweight"/> last chose it.</summary>
        internal static readonly float[][,] Blends = new float[2][,];

        /// <summary>
        /// The share of each vertex that the hand and the four fingers carried is given out again from the joints;
        /// what the thumb, the forearm or anything else carried stays as it was.
        /// </summary>
        private static void Reweight(Side side, Transform[] joints, Matrix4x4[] binds, Vector3[] vertices, BoneWeight[] weights)
        {
            var hand = Array.IndexOf(joints, side.Hand);
            if (hand < 0) return;
            var phalanx = new int[4, 3];
            var mine = new HashSet<int> { hand };
            for (var f = 0; f < 4; f++)
                for (var k = 0; k < 3; k++)
                {
                    phalanx[f, k] = Array.IndexOf(joints, side.Joints[f, k]);
                    if (phalanx[f, k] < 0) return;
                    mine.Add(phalanx[f, k]);
                }
            var thumbs = new HashSet<int>();
            for (var i = 0; i < joints.Length; i++)
                if (joints[i] != null && joints[i].IsChildOf(side.Hand) && joints[i].name.Contains("Thumb")) thumbs.Add(i);

            // Joints, blend planes and widths in this mesh's space.
            var toMesh = (side.Hand.localToWorldMatrix * binds[hand]).inverse;
            var unit = 1f / Mathf.Max(1e-6f, (side.Hand.localToWorldMatrix * binds[hand]).lossyScale.x);
            var wrist = toMesh.MultiplyPoint3x4(side.Hand.position);
            var j = new Vector3[4, 4];
            var n = new Vector3[4, 3];
            var end = new Vector3[4];
            for (var f = 0; f < 4; f++)
            {
                for (var k = 0; k < 4; k++) j[f, k] = toMesh.MultiplyPoint3x4(side.Target[f, k]);
                var previous = (j[f, 0] - wrist).normalized;
                for (var k = 0; k < 3; k++)
                {
                    var next = (j[f, k + 1] - j[f, k]).normalized;
                    // The bisector plane: the crease of a bent finger lies in it.
                    n[f, k] = (previous + next).normalized;
                    previous = next;
                }
                end[f] = j[f, 3] + previous * 0.02f * unit;
            }

            var knuckle = KnuckleBlend * unit;
            var band = ShareBand * unit;
            var given = new Dictionary<int, float>();
            var distance = new float[4];
            int Nearest(Vector3 p)
            {
                var best = 0;
                for (var f = 0; f < 4; f++)
                {
                    var d = Segment(p, wrist, j[f, 0]);
                    d = Mathf.Min(d, Segment(p, j[f, 0], j[f, 1]));
                    d = Mathf.Min(d, Segment(p, j[f, 1], j[f, 2]));
                    d = Mathf.Min(d, Segment(p, j[f, 2], end[f]));
                    distance[f] = Mathf.Sqrt(d);
                    if (distance[f] < distance[best]) best = f;
                }
                return best;
            }

            // The finger skin has its edge loops 6 to 8 mm apart and no modelled crease, so a middle or end joint
            // often falls between two loops, 3 to 4 mm from each. With a narrow blend the nearer loop took a small
            // share and the farther one nearly all of the turn, so the fold sat on a loop 4 mm off the joint. Where no
            // loop lies on the joint, the blend widens until both loops around it share the turn (each at least 15%),
            // centred on the joint, within 0.45 of the shorter phalanx so the next joint's loops stay whole.
            var half = new float[4, 3];
            var behind = new float[4, 3];
            var ahead = new float[4, 3];
            for (var f = 0; f < 4; f++)
                for (var k = 0; k < 3; k++)
                {
                    half[f, k] = (k == 0 ? KnuckleBlend : k == 1 ? MiddleBlend : EndBlend) * unit;
                    behind[f, k] = ahead[f, k] = float.MaxValue;
                }
            var rows = new List<(int f, int k, float d)>();
            for (var v = 0; v < vertices.Length; v++)
            {
                var p = vertices[v];
                var f = Nearest(p);
                if (distance[f] > 0.012f * unit) continue;
                for (var k = 1; k < 3; k++)
                {
                    var d = Vector3.Dot(p - j[f, k], n[f, k]);
                    if (Mathf.Abs(d) > 0.012f * unit || Segment(p, j[f, k - 1], j[f, k + 1]) > 0.011f * 0.011f * unit * unit) continue;
                    rows.Add((f, k, d));
                    if (d < 0f) behind[f, k] = Mathf.Min(behind[f, k], -d);
                    else ahead[f, k] = Mathf.Min(ahead[f, k], d);
                }
            }
            var far = new float[4, 3];
            foreach (var (f, k, d) in rows)
            {
                // The loop nearest the joint on either side: within 1.5 mm of its nearest vertex.
                var nearest = d < 0f ? behind[f, k] : ahead[f, k];
                if (Mathf.Abs(d) <= nearest + 0.0015f * unit) far[f, k] = Mathf.Max(far[f, k], Mathf.Abs(d));
            }
            var report = Blends[side.Name == "Right" ? 1 : 0] = new float[4, 3];
            for (var f = 0; f < 4; f++)
                for (var k = 1; k < 3; k++)
                {
                    if (Mathf.Min(behind[f, k], ahead[f, k]) > 0.0015f * unit && far[f, k] > 0f)
                    {
                        var shorter = Mathf.Min(Vector3.Distance(j[f, k - 1], j[f, k]), Vector3.Distance(j[f, k], j[f, k + 1]));
                        // Smoothstep reaches 15% a quarter of the way in, so the farther loop sits at half the width.
                        half[f, k] = Mathf.Clamp(2f * far[f, k], half[f, k], 0.45f * shorter);
                    }
                    report[f, k] = half[f, k] / unit * 1000f;
                }
            for (var v = 0; v < vertices.Length; v++)
            {
                var w = weights[v];
                var mass = 0f;
                var thumb = 0f;
                void Tally(int bone, float weight)
                {
                    if (weight <= 0f) return;
                    if (mine.Contains(bone)) mass += weight;
                    else if (thumbs.Contains(bone)) thumb += weight;
                }
                Tally(w.boneIndex0, w.weight0);
                Tally(w.boneIndex1, w.weight1);
                Tally(w.boneIndex2, w.weight2);
                Tally(w.boneIndex3, w.weight3);
                if (mass < 1e-4f) continue;

                var p = vertices[v];
                given.Clear();
                if (thumb >= ThumbSkin)
                {
                    given[hand] = mass;
                }
                else
                {
                    // The finger whose line (metacarpal, then phalanges) runs nearest, and the next one.
                    var first = Nearest(p);
                    var second = first == 0 ? 1 : 0;
                    for (var f = 0; f < 4; f++)
                        if (f != first && distance[f] < distance[second]) second = f;

                    float Fold(int f, int k, float half) => Smooth(-half, half, Vector3.Dot(p - j[f, k], n[f, k]));
                    var u = Fold(first, 0, knuckle);
                    var a2 = Fold(first, 1, half[first, 1]);
                    var a3 = Fold(first, 2, half[first, 2]);
                    // Between two knuckles the palm follows both, but only while the palm carries most of the vertex:
                    // skin that a finger carries most of belongs to that finger alone.
                    var share = 0.5f * (1f - Smooth(0f, band, distance[second] - distance[first]));
                    var shared = share * (1f - Smooth(0.25f, 0.5f, u));
                    var other = shared * Fold(second, 0, knuckle);
                    var own = (1f - shared) * u;
                    Add(given, phalanx[first, 0], mass * own * (1f - a2));
                    Add(given, phalanx[first, 1], mass * own * a2 * (1f - a3));
                    Add(given, phalanx[first, 2], mass * own * a2 * a3);
                    Add(given, phalanx[second, 0], mass * other);
                    Add(given, hand, mass * Mathf.Max(0f, 1f - own - other));
                }

                // Keep what the other bones carried, then the four largest influences, normalised.
                void Keep(int bone, float weight)
                {
                    if (weight > 0f && !mine.Contains(bone)) Add(given, bone, weight);
                }
                Keep(w.boneIndex0, w.weight0);
                Keep(w.boneIndex1, w.weight1);
                Keep(w.boneIndex2, w.weight2);
                Keep(w.boneIndex3, w.weight3);
                weights[v] = Pack(given);
            }
        }

        private static void Add(Dictionary<int, float> given, int bone, float weight)
        {
            if (weight <= 1e-5f) return;
            given.TryGetValue(bone, out var had);
            given[bone] = had + weight;
        }

        private static BoneWeight Pack(Dictionary<int, float> given)
        {
            var list = new List<KeyValuePair<int, float>>(given);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var count = Mathf.Min(4, list.Count);
            var total = 0f;
            for (var i = 0; i < count; i++) total += list[i].Value;
            var packed = new BoneWeight();
            for (var i = 0; i < count; i++)
            {
                var weight = list[i].Value / total;
                switch (i)
                {
                    case 0: packed.boneIndex0 = list[i].Key; packed.weight0 = weight; break;
                    case 1: packed.boneIndex1 = list[i].Key; packed.weight1 = weight; break;
                    case 2: packed.boneIndex2 = list[i].Key; packed.weight2 = weight; break;
                    default: packed.boneIndex3 = list[i].Key; packed.weight3 = weight; break;
                }
            }
            return packed;
        }
    }
}
