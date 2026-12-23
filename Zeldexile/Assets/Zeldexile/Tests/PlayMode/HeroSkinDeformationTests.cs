using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class HeroSkinDeformationTests
    {
        // Test the surface Unity actually skins, including blend shapes and the
        // scaled FBX transform. The shared mesh is still in the import pose.
        private static Vector3[] Sample(SkinnedMeshRenderer skin, Mesh snapshot, Transform root)
        {
            // Remove the renderer scale from the baked vertices before
            // applying it once via the renderer's local-to-world matrix.
            skin.BakeMesh(snapshot, true);
            var points = snapshot.vertices;
            var toBody = root.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            for (int i = 0; i < points.Length; ++i)
            {
                points[i] = toBody.MultiplyPoint3x4(points[i]);
                if (!(points[i].sqrMagnitude < 9f)) Assert.Fail($"Invalid skinned vertex {i} at {points[i]}");
            }
            return points;
        }

        [UnityTest]
        public IEnumerator WeightedHingesRetainTheirOuterContour()
        {
            var holder = new GameObject("Flexion");
            var copy = new Mesh();
            try
            {
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skeleton = rig.Direct.Skeleton;
                var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                var weights = skin.sharedMesh.boneWeights;
                var bones = skin.bones;
                var rest = Sample(skin, copy, holder.transform);
                Assert.That(rest.Max(p => p.y) - rest.Min(p => p.y), Is.EqualTo(SkinnedHero.TargetHeight).Within(0.01f));
                Assert.That(weights.Length, Is.EqualTo(rest.Length));
                int shared = 0;
                foreach (var w in weights)
                {
                    if (w.weight1 > 0.01f) shared++;
                    bool Valid(int index, float weight) => weight == 0f ||
                        (weight > 0f && index >= 0 && index < bones.Length && bones[index] != null);
                    if (!Valid(w.boneIndex0, w.weight0) || !Valid(w.boneIndex1, w.weight1) ||
                        !Valid(w.boneIndex2, w.weight2) || !Valid(w.boneIndex3, w.weight3) ||
                        Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.001f)
                        Assert.Fail("Invalid bone weights on the fitted hero");
                }

                Debug.Log($"Skin audit: {rest.Length} vertices, {shared} blended, {skeleton.Bones.Count} joints, {bones.Length} skin bones");
                var lengths = skeleton.Bones.Select(b => b.localPosition).ToArray();
                for (var i = 0; i < skeleton.Bones.Count; ++i)
                    if (skeleton.Parents[i] >= 0)
                        Assert.That(skeleton.Bones[i].parent, Is.EqualTo(skeleton.Bones[skeleton.Parents[i]]), skeleton.Names[i]);

                // Follow the same strip of vertices across the outside of each
                // bend. The direction rotates by half the angle of the hinge.
                var hinges = new[] { "LeftLeg", "RightLeg", "LeftForeArm", "RightForeArm" };
                foreach (var angle in new[] { 60f, 95f, 125f, 0f })
                {
                    rig.KneeL.localRotation = rig.KneeR.localRotation = Quaternion.Euler(angle, 0f, 0f);
                    rig.ElbowL.localRotation = rig.ElbowR.localRotation = Quaternion.Euler(-angle, 0f, 0f);
                    yield return null;
                    var bent = Sample(skin, copy, holder.transform);
                    // Remove just the four corrections to compare against
                    // linear skinning on exactly the same pose and vertices.
                    foreach (var name in hinges)
                    {
                        int index = skin.sharedMesh.GetBlendShapeIndex(name + "Bend");
                        Assert.That(index, Is.GreaterThanOrEqualTo(0), name);
                        skin.SetBlendShapeWeight(index, 0f);
                    }
                    var linear = Sample(skin, copy, holder.transform);
                    for (int i = 0; i < lengths.Length; ++i)
                        Assert.That((lengths[i] - skeleton.Bones[i].localPosition).magnitude,
                            Is.LessThan(0.0005f), skeleton.Names[i]);
                    foreach (var name in hinges)
                    {
                        bool knee = name.EndsWith("Leg");
                        var joint = skeleton.Bones[skeleton.IndexOf(name)];
                        var centre = joint.position;
                        var outward = knee ? Vector3.forward : Vector3.back;
                        var moved = Quaternion.Euler((knee ? 0.5f : -0.5f) * angle, 0f, 0f) * outward;
                        float before = 0f, baseline = 0f, after = 0f;
                        int count = 0;
                        for (var v = 0; v < rest.Length; ++v)
                        {
                            var primary = bones[weights[v].boneIndex0];
                            if (primary != joint && primary != joint.parent) continue;
                            var p = rest[v] - centre;
                            if (Mathf.Abs(p.y) > 0.015f || Vector3.Dot(p, outward) < 0.018f) continue;
                            before += Vector3.Dot(p, outward);
                            baseline += Vector3.Dot(linear[v] - centre, moved);
                            after += Vector3.Dot(bent[v] - centre, moved);
                            count++;
                        }
                        Assert.That(count, Is.GreaterThan(5), name);
                        Debug.Log($"Skin contour {name} {angle}° n={count} radius={before / count:F4} linear={baseline / before:F3} corrected={after / before:F3}");
                        if (angle >= 95f) Assert.That((after - baseline) / before, Is.GreaterThan(0.15f), name);
                        float minimum = angle == 0f ? 0.99f : angle <= 60f ? 0.88f : angle <= 95f ? 0.78f : 0.68f;
                        Assert.That(after / before, Is.InRange(minimum, angle == 0f ? 1.01f : 1.10f), name);
                    }
                }
            }
            finally
            {
                Object.Destroy(copy);
                Object.Destroy(holder);
            }
        }

        [UnityTest]
        public IEnumerator SurfaceDuringGaitAndJump() => HeroRunway.Run(0f, false, Drive, 460, HeroRunway.Meshy);

        private static IEnumerator Drive(PlayerMotor motor, CharacterRig rig)
        {
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            var copy = new Mesh();
            try
            {
                for (int i = 0; i < 20; ++i) yield return null;
                var idle = Sample(skin, copy, rig.transform);
                var triangles = skin.sharedMesh.triangles;
                var areas = new float[triangles.Length / 3];
                // Track both sides together. Attribute each corner's share
                // to its dominant bone, retaining separate bins at the neck
                // and shoulders where the global surface can hide a pinch.
                var bones = skin.bones.Select(b => RestPose.Bare(b.name).Replace("Left", "").Replace("Right", ""))
                    .Select(n => n.StartsWith("Hand") ? "Hand" : n).ToArray();
                var regions = bones.Distinct().ToArray();
                var group = skin.sharedMesh.boneWeights.Select(w => System.Array.IndexOf(regions, bones[w.boneIndex0])).ToArray();
                var regionArea = new float[regions.Length];
                var change = new float[regions.Length];
                var maximumChange = new float[regions.Length];
                float Area(Vector3[] p, int t)
                {
                    int a = triangles[3 * t], b = triangles[3 * t + 1], c = triangles[3 * t + 2];
                    return Vector3.Cross(p[b] - p[a], p[c] - p[a]).magnitude * 0.5f;
                }
                float total = 0f;
                for (int t = 0; t < areas.Length; ++t) total += areas[t] = Area(idle, t);
                for (int c = 0; c < triangles.Length; ++c) regionArea[group[triangles[c]]] += areas[c / 3] / 3f;
                Assert.That(total, Is.GreaterThan(1f));

                bool airborne = false;
                var presenter = motor.GetComponent<HeroPresenter>();
                foreach (var (gait, tilt) in new[] { ("walk", 0.5f), ("run", 1f), ("sprint", 1f),
                    ("jump", 1f), ("stop", 0f), ("crouch", 0.28f), ("kneel", 0f) })
                {
                    // Select the visual states directly, leaving capsule
                    // resizing and input-device tests to CrouchFlowTests.
                    presenter.Crouching = () => gait == "crouch";
                    presenter.Kneeling = () => gait == "kneel";
                    PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                    PlayerInputReader.ScriptedSprint = gait == "sprint";
                    PlayerInputReader.ScriptedJump = gait == "jump";
                    float peakCollapse = 0f, peakStretch = 0f;
                    for (int frame = 1; frame <= 60; ++frame)
                    {
                        yield return null;
                        if (gait == "jump" && !motor.IsGrounded) airborne = true;
                        if (frame % 5 != 0) continue;
                        var pose = Sample(skin, copy, rig.transform);
                        float collapse = 0f, stretch = 0f;
                        System.Array.Clear(change, 0, change.Length);
                        for (int t = 0; t < areas.Length; ++t)
                        {
                            float a = Area(pose, t);
                            if (a < areas[t] * 0.2f) collapse += areas[t];
                            if (a > areas[t] * 3f) stretch += a;
                            float delta = Mathf.Abs(a - areas[t]) / 3f;
                            for (int j = 0; j < 3; j++) change[group[triangles[t * 3 + j]]] += delta;
                        }
                        for (int i = 0; i < regions.Length; ++i)
                            if (regionArea[i] > 0f) maximumChange[i] = Mathf.Max(maximumChange[i], change[i] / regionArea[i]);
                        peakCollapse = Mathf.Max(peakCollapse, collapse / total);
                        peakStretch = Mathf.Max(peakStretch, stretch / total);
                    }
                    Debug.Log($"Skin surface {gait} peak collapsed={peakCollapse:P3} stretched={peakStretch:P3}");
                    Assert.That(peakCollapse, Is.LessThan(0.02f), gait);
                    Assert.That(peakStretch, Is.LessThan(0.03f), gait);
                }
                Debug.Log("Skin area change " + string.Join(", ", regions.Select((name, i) => $"{name}={maximumChange[i]:P1}")));
                Assert.That(airborne && motor.IsGrounded, Is.True, "Missing jump or landing");
            }
            finally { Object.Destroy(copy); }
        }
    }
}
