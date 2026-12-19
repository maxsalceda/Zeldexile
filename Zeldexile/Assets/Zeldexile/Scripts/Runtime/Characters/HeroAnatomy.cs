using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// Proportions of the Meshy adventurer in metres, in the standing pose. Resize
    /// the weighted surface in each bone's bind space as well as moving its child.
    /// This leaves the FBX, facial coordinates and all animation axes intact.
    /// </summary>
    internal static class HeroAnatomy
    {
        // Preserve both the boot sole and the crown when redistributing
        // height between the legs and the torso.
        private const float Thigh = 0.421f, Shin = 0.391f;
        private const float HipJoint = 0.1054f + Shin + Thigh;
        private const float Pelvis = HipJoint + 0.0376f;
        // Measured from the lowered shoulder sockets. In the standing pose
        // the wrists clear the belt and the middle fingers reach mid-thigh.
        // The forearm is longer than the hand and nearly as long as the boot,
        // which puts the wrist about 5 cm below the hip joint.
        private const float UpperArm = 0.255f, Forearm = 0.238f;
        private const float PalmAndMiddleFinger = 0.183f;
        private const float SkullScale = 1.026f;

        // All actors use the same import. No per-frame changes or non-uniform
        // transform scales, which would shear the elbow when it bends.
        private static readonly Dictionary<Mesh, Mesh> Fitted = new();

        public static float Fit(Transform root, Dictionary<string, Transform> bones,
            SkinnedMeshRenderer[] skins, HeroSkeleton skeleton)
        {
            // This tailoring is specific to the hero. A replacement import
            // missing a link should retain its own proportions throughout.
            foreach (var name in new[] { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head" })
                if (!bones.ContainsKey(name)) return 1f;
            var sides = new[] { "Left", "Right" };
            var links = new[] { "Shoulder", "Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase",
                "HandMiddle1", "HandMiddle2", "HandMiddle3", "HandMiddle4" };
            foreach (var side in sides)
                foreach (var name in links)
                    if (!bones.ContainsKey(side + name)) return 1f;
            foreach (var skin in skins)
                if (skin.sharedMesh == null || !skin.sharedMesh.isReadable) return 1f;

            var shape = new Dictionary<Transform, Matrix4x4>();
            Transform B(string key) => bones[key];
            Vector3 At(Transform node) => root.InverseTransformPoint(node.position);
            float Length(Transform a, Transform b) => Vector3.Distance(At(a), At(b));

            // Stretch along the actual joint axis. The source bones do not all
            // point down local Y (in particular the neck and the top of the head).
            void Segment(string from, string to, float metres, float radius = 1f)
            {
                var a = B(from);
                var b = B(to);
                float ratio = metres / Length(a, b);
                var align = Quaternion.FromToRotation(Vector3.up, b.localPosition);
                shape[a] = Matrix4x4.TRS(Vector3.zero, align, new Vector3(radius, ratio, radius))
                    * Matrix4x4.Rotate(Quaternion.Inverse(align));
                b.localPosition *= ratio;
            }

            var oldReach = Length(B("LeftUpLeg"), B("LeftLeg")) + Length(B("LeftLeg"), B("LeftFoot"));
            var hips = B("Hips");
            hips.position = root.TransformPoint(Vector3.up * Pelvis);
            if (skeleton != null) skeleton.HipsHeight = hips.localPosition.y;
            Segment("Hips", "Spine", 0.097f);
            Segment("Spine", "Spine1", 0.120f, 1.035f);
            Segment("Spine1", "Spine2", 0.133f, 1.045f);
            Segment("Spine2", "Neck", 0.131f, 1.055f);
            Segment("Neck", "Head", 0.097f);
            shape[B("Head")] = Matrix4x4.Scale(Vector3.one * SkullScale);
            if (bones.TryGetValue("HeadTop_End", out var crown)) crown.localPosition *= SkullScale;

            foreach (string side in sides)
            {
                var sign = side == "Left" ? -1f : 1f;
                // The original clavicles are horizontal and the coat has an
                // oversized cap. Taper from the base of the neck down to the
                // deltoid. Keep the shoulder axis available for raising the arm.
                var clavicle = B(side + "Shoulder");
                var arm = B(side + "Arm");
                clavicle.position = root.TransformPoint(new Vector3(0.045f * sign, 1.391f, 0.008f));
                var shoulder = new Vector3(0.167f * sign, 1.359f, 0.002f);
                var socket = At(arm) - At(clavicle);
                // The right sleeve was cut higher on the imported coat.
                var taper = Matrix4x4.Scale(new Vector3(1f, side == "Left" ? 0.82f : 0.731f, 0.84f));
                taper.SetColumn(0, (shoulder - At(clavicle)) / socket.x);
                var frame = Matrix4x4.Rotate(Quaternion.Inverse(root.rotation) * clavicle.rotation);
                shape[clavicle] = frame.transpose * taper * frame;
                arm.position = root.TransformPoint(shoulder);
                // Include the new slope when the direct clips map their T-pose.
                skeleton?.Rest.ReorientOffset(side + "Arm", arm.localPosition);
                Segment(side + "Arm", side + "ForeArm", UpperArm, 0.816f);
                Segment(side + "ForeArm", side + "Hand", Forearm, 1.035f);
                var hand = B(side + "Hand");
                var last = hand;
                float reach = 0f;
                for (int j = 1; j <= 4; ++j)
                {
                    var next = B(side + "HandMiddle" + j);
                    reach += Length(last, next);
                    last = next;
                }
                var size = PalmAndMiddleFinger / reach;
                var palm = Matrix4x4.Scale(Vector3.one * size);
                shape[hand] = palm;
                foreach (var digit in SkinnedHero.Fingers)
                {
                    for (int j = 1; j <= 4; ++j)
                    {
                        if (!bones.TryGetValue(side + "Hand" + digit + j, out var joint)) continue;
                        joint.localPosition *= size;
                        shape[joint] = palm;
                    }
                }

                B(side + "UpLeg").position = root.TransformPoint(new Vector3(0.079f * sign, HipJoint, -0.004f));
                Segment(side + "UpLeg", side + "Leg", Thigh);
                Segment(side + "Leg", side + "Foot", Shin);
                var ankle = B(side + "Foot");
                var toe = B(side + "ToeBase");
                // The imported boots tip up even in the straight pose. Rotate
                // both halves about the ankle, maintaining a continuous sole
                // across the toe hinge without overwriting a clip's foot pitch.
                var pitch = side == "Left" ? 8.4f : 8.12f;
                var scale = side == "Left" ? 0.870f : 0.866f;
                var boot = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(pitch, 0f, 0f),
                    new Vector3(0.955f, scale, scale));
                // Work in the ankle's frame so the cached bind matrices do
                // not depend on where the first instance spawns in the world.
                var basis = Matrix4x4.Rotate(Quaternion.Inverse(root.rotation) * ankle.rotation);
                shape[ankle] = basis.transpose * boot * basis;
                Matrix4x4 ToeFrame() => Matrix4x4.TRS(toe.localPosition, toe.localRotation, toe.localScale);
                var oldToe = ToeFrame();
                toe.localPosition *= scale;
                if (bones.TryGetValue(side + "Toe_End", out var tip)) tip.localPosition *= scale;
                shape[toe] = ToeFrame().inverse * shape[ankle] * oldToe;
            }

            foreach (var skin in skins)
            {
                var source = skin.sharedMesh;
                if (!Fitted.TryGetValue(source, out var mesh) || mesh == null)
                {
                    var binds = source.bindposes;
                    var joints = skin.bones;
                    for (int i = 0; i < binds.Length; ++i)
                        if (joints[i] != null && shape.TryGetValue(joints[i], out var resize))
                            binds[i] = resize * binds[i];
                    mesh = Object.Instantiate(source);
                    mesh.name = source.name;
                    mesh.bindposes = binds;
                    HeroFaceMesh.Refine(mesh);
                    HeroHingeContours.Bake(root, bones, mesh, joints, binds);
                    Fitted[source] = mesh;
                }
                skin.sharedMesh = mesh;
                HeroSkinWeights.Apply(root, bones, skin);
                skin.gameObject.AddComponent<HeroHingeContours>().Bind(skin, bones);
            }
            HeroHands.Fit(root, bones, skins, skeleton);
            return (Thigh + Shin) / oldReach;
        }
    }

    // The outer fold contracts as the adjacent bone transforms are averaged.
    // Keep the normal skinning on the inside of the joint, where cloth folds.
    // Run after DirectLayer so the correction follows the final retargeted pose.
    [DefaultExecutionOrder(1190)]
    internal sealed class HeroHingeContours : MonoBehaviour
    {
        private static readonly (string hinge, string tip, bool knee)[] Hinges =
        {
            ("LeftLeg", "LeftFoot", true), ("RightLeg", "RightFoot", true),
            ("LeftForeArm", "LeftHand", false), ("RightForeArm", "RightHand", false)
        };

        private SkinnedMeshRenderer _skin;
        private readonly List<(Transform start, Transform joint, Transform end, int index)> _bends = new();

        internal static void Bake(Transform root, Dictionary<string, Transform> bones,
            Mesh mesh, Transform[] joints, Matrix4x4[] binds)
        {
            var toBody = new Matrix4x4[joints.Length];
            for (int i = 0; i < joints.Length; ++i)
                if (joints[i] != null) toBody[i] = root.worldToLocalMatrix * joints[i].localToWorldMatrix * binds[i];
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var delta = new Vector3[vertices.Length];
            foreach (var (hinge, _, knee) in Hinges)
            {
                var joint = bones[hinge];
                var centre = root.InverseTransformPoint(joint.position);
                var outward = knee ? Vector3.forward : Vector3.back;
                int a = System.Array.IndexOf(joints, joint.parent), b = System.Array.IndexOf(joints, joint);
                if (a < 0 || b < 0) continue;
                var dirA = toBody[a].inverse.MultiplyVector(outward);
                var dirB = toBody[b].inverse.MultiplyVector(outward);
                System.Array.Clear(delta, 0, delta.Length);
                for (int v = 0; v < vertices.Length; ++v)
                {
                    var w = weights[v];
                    if (w.boneIndex0 != a && w.boneIndex0 != b) continue;
                    var point = vertices[v];
                    var p = toBody[w.boneIndex0].MultiplyPoint3x4(point) * w.weight0
                          + toBody[w.boneIndex1].MultiplyPoint3x4(point) * w.weight1
                          + toBody[w.boneIndex2].MultiplyPoint3x4(point) * w.weight2
                          + toBody[w.boneIndex3].MultiplyPoint3x4(point) * w.weight3 - centre;
                    float radius = Vector3.Dot(p, outward);
                    if (radius <= 0f) continue;
                    float falloff = Mathf.SmoothStep(1f, 0f, Mathf.Abs(p.y) / (knee ? 0.093f : 0.075f));
                    float face = Mathf.SmoothStep(0f, 1f, radius / 0.026f);
                    // Use the actual share of the distal link, even near
                    // regions where the third or fourth weight is present.
                    float distal = (w.boneIndex0 == b ? w.weight0 : 0f) + (w.boneIndex1 == b ? w.weight1 : 0f)
                                 + (w.boneIndex2 == b ? w.weight2 : 0f) + (w.boneIndex3 == b ? w.weight3 : 0f);
                    var axis = Vector3.Lerp(dirA, dirB, distal);
                    delta[v] = axis * (radius * face * falloff);
                }
                mesh.AddBlendShapeFrame(hinge + "Bend", 100f, delta, null, null);
            }
        }

        internal void Bind(SkinnedMeshRenderer skin, Dictionary<string, Transform> bones)
        {
            _skin = skin;
            foreach (var (hinge, tip, _) in Hinges)
            {
                int index = skin.sharedMesh.GetBlendShapeIndex(hinge + "Bend");
                if (index >= 0) _bends.Add((bones[hinge].parent, bones[hinge], bones[tip], index));
            }
        }

        private void LateUpdate()
        {
            foreach (var (start, joint, end, index) in _bends)
            {
                Vector3 pivot = joint.position;
                float cosine = Vector3.Dot((pivot - start.position).normalized, (end.position - pivot).normalized);
                // Linear blending projects the outside radius onto the bisector
                // by cos(angle/2). Recover part of that loss, capping deep bends.
                float half = Mathf.Sqrt(Mathf.Max(0.2f, (1f + cosine) * 0.5f));
                float amount = Mathf.Clamp(0.65f * (1f / half - 1.006f), 0f, 0.70f);
                _skin.SetBlendShapeWeight(index, 100f * amount);
            }
        }
    }
}
