using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class HeroAnatomyTests
    {
        [Test]
        public void StandingMeasurementsAndBootContact()
        {
            var holder = new GameObject("Anatomy");
            try
            {
                var source = ModelLibrary.Load("Skinned/heroi_meshy").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
                var original = source.bindposes;
                var rig = CharacterRig.Build(holder.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skeleton = rig.Direct.Skeleton;
                Transform Bone(string name) => skeleton.Bones[skeleton.IndexOf(name)];
                float Length(string a, string b) => Vector3.Distance(Bone(a).position, Bone(b).position);

                Assert.That(rig.HipsHeight, Is.EqualTo(0.955f).Within(0.002f));
                Assert.That(Length("Hips", "Neck"), Is.EqualTo(0.481f).Within(0.002f));
                Assert.That(Length("LeftArm", "RightArm"), Is.EqualTo(0.334f).Within(0.002f));
                foreach (var side in new[] { "Left", "Right" })
                {
                    Assert.That(Length(side + "Arm", side + "ForeArm"), Is.EqualTo(0.255f).Within(0.002f));
                    Assert.That(Length(side + "ForeArm", side + "Hand"), Is.EqualTo(0.238f).Within(0.002f));
                    Assert.That(Length(side + "UpLeg", side + "Leg"), Is.EqualTo(0.421f).Within(0.002f));
                    Assert.That(Length(side + "Leg", side + "Foot"), Is.EqualTo(0.391f).Within(0.002f));
                    var hand = side + "Hand";
                    float reach = Length(hand, hand + "Middle1");
                    for (int j = 1; j < 4; ++j) reach += Length(hand + "Middle" + j, hand + "Middle" + (j + 1));
                    Assert.That(reach, Is.EqualTo(0.183f).Within(0.002f));

                    // A plausible length per bone can still put the fingertips
                    // too close to the knee when the shoulder is set low.
                    var hip = Bone(side + "UpLeg").position.y;
                    var knee = Bone(side + "Leg").position.y;
                    var tip = Bone(hand + "Middle4").position.y;
                    var wrist = Bone(hand).position.y;
                    var drop = (hip - tip) / (hip - knee);
                    Debug.Log($"Arm fit {side} wrist below hip={hip - wrist:F3} m, fingertip along thigh={drop:P1}");
                    Assert.That(hip - wrist, Is.InRange(0.025f, 0.075f), side + " wrist height");
                    Assert.That(drop, Is.InRange(0.44f, 0.56f), side + " fingertips at mid-thigh");
                }

                // Measure the weighted surface. The imported FBX has a scaled root and
                // its mesh-space bounds do not represent the standing height.
                var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = skin.sharedMesh;
                Assert.That(mesh, Is.Not.SameAs(source));
                CollectionAssert.AreEqual(original, source.bindposes);
                var bones = skin.bones;
                var weights = mesh.boneWeights;
                var matrix = mesh.bindposes.Select((b, i) => bones[i].localToWorldMatrix * b).ToArray();
                var verts = mesh.vertices;
                var head = Bone("Head");
                var headBase = float.MaxValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    var p = verts[i];
                    var w = weights[i];
                    verts[i] = matrix[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0 +
                        matrix[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1 +
                        matrix[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2 +
                        matrix[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;
                    if (bones[w.boneIndex0] == head) headBase = Mathf.Min(headBase, verts[i].y);
                }
                // Inspect the coat itself: a high, square cap can obscure a
                // correctly placed joint. The seam must fall towards the sleeve.
                foreach (int side in new[] { -1, 1 })
                {
                    var joint = side < 0 ? rig.ArmL : rig.ArmR;
                    var collar = side < 0 ? rig.ClavicleL : rig.ClavicleR;
                    Assert.That(collar.position.y - joint.position.y, Is.InRange(0.024f, 0.036f));
                    Assert.That(joint.position.y, Is.EqualTo(1.359f).Within(0.002f));
                    float Cap(float low, float high) => verts
                        .Where(p => p.x * side > low && p.x * side < high && p.y < 1.51f).Max(p => p.y);
                    float width = verts.Where(p => p.y > 1.32f && p.y < 1.46f).Max(p => p.x * side);
                    var inner = Cap(0.115f, 0.14f);
                    var outer = Cap(0.208f, 0.229f);
                    Debug.Log($"Shoulder {side} outer width from centre={width:F4} inner={inner:F4} outer={outer:F4}");
                    Assert.That(width, Is.InRange(0.22f, 0.246f));
                    Assert.That(inner - outer, Is.InRange(0.019f, 0.05f));
                }
                var top = verts.Max(p => p.y);
                var height = top - verts.Min(p => p.y);
                Debug.Log($"Anatomy n={verts.Length} height={height:F5} head={top - headBase:F5}");
                Assert.That(height, Is.EqualTo(SkinnedHero.TargetHeight).Within(0.006f));
                Assert.That(height / (top - headBase), Is.InRange(6.9f, 7.3f));
                foreach (int side in new[] { -1, 1 })
                {
                    var sole = verts.Where(p => p.x * side > 0f);
                    Assert.That(sole.Where(p => p.z < 0f).Min(p => p.y), Is.EqualTo(0f).Within(0.003f), "Heel");
                    Assert.That(sole.Where(p => p.z > 0.13f).Min(p => p.y), Is.EqualTo(0f).Within(0.003f), "Forefoot");
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        [UnityTest]
        public IEnumerator ArmSwingAndEquipmentFollowTheVisibleSkeleton() =>
            HeroRunway.Run(0.5f, false, Measure);

        private static IEnumerator Measure(PlayerMotor motor, CharacterRig rig)
        {
            var skeleton = rig.Direct.Skeleton;
            Transform Bone(string name) => skeleton.Bones[skeleton.IndexOf(name)];
            var joints = new[] { rig.Head, rig.WristL, rig.WristR, rig.AnkleL, rig.AnkleR };
            var bones = new[] { Bone("Head"), Bone("LeftHand"), Bone("RightHand"), Bone("LeftFoot"), Bone("RightFoot") };
            var arms = new List<float>();
            var legs = new List<float>();
            float gap = 0f, pitch = 0f, worstStep = 0f;
            var previous = Vector3.zero;
            var ran = false;
            for (int i = 0; i < 223; ++i)
            {
                if (i == 120) PlayerInputReader.ScriptedMove = Vector2.up;
                if (i == 135) PlayerInputReader.ScriptedSprint = true;
                if (i == 178)
                {
                    PlayerInputReader.ScriptedSprint = false;
                    PlayerInputReader.ScriptedMove = Vector2.zero;
                }
                yield return null;
                ran |= rig.Direct.Weight > 0.95f && rig.Direct.Current == rig.Sprint;
                for (int j = 0; j < joints.Length; ++j)
                    gap = Mathf.Max(gap, Vector3.Distance(joints[j].position, bones[j].position));

                if (i < 30 || i >= 120) continue;
                var forward = motor.transform.forward;
                arms.Add(Vector3.Dot(rig.WristL.position - rig.WristR.position, forward));
                legs.Add(Vector3.Dot(rig.KneeR.position - rig.KneeL.position, forward));
                pitch += rig.Head.forward.y;
                var wrist = rig.WristL.position - rig.Hips.position;
                if (i > 30) worstStep = Mathf.Max(worstStep, (wrist - previous).magnitude);
                previous = wrist;
            }

            // The left wrist should advance with the right knee, with a little
            // lag at the turnaround. A static elbow cannot pass this check.
            float a = arms.Average(), b = legs.Average();
            float covariance = arms.Zip(legs, (x, y) => (x - a) * (y - b)).Sum();
            float coupling = covariance / Mathf.Sqrt(arms.Sum(x => (x - a) * (x - a)) * legs.Sum(y => (y - b) * (y - b)));
            Debug.Log($"Swing coupling={coupling:F3} reach={arms.Max() - arms.Min():F3} maxStep={worstStep:F4} gaze={pitch / arms.Count:F3} offset={gap:F5} sprint={ran}");
            Assert.That(ran && rig.Direct.Weight < 0.01f, Is.True, "Must exercise both animation layers.");
            Assert.That(gap, Is.LessThan(0.002f), "Gear and the underlying skin diverged.");
            Assert.That(arms.Max() - arms.Min(), Is.InRange(0.42f, 1.35f));
            Assert.That(coupling, Is.GreaterThan(0.65f));
            Assert.That(worstStep, Is.LessThan(0.07f));
            Assert.That(pitch / arms.Count, Is.InRange(-0.22f, 0.08f), "Gaze should follow the trail.");
            var hilt = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "Empunhadura");
            var hand = Bone("LeftHandMiddle1");
            Assert.That(Vector3.Distance(hand.position, hilt.position), Is.GreaterThan(0.085f), "Palm on the stowed sword.");
            var across = rig.ArmR.position - rig.ArmL.position;
            Assert.That(Mathf.Abs(across.y), Is.LessThan(0.029f), "The shield-side shoulder stayed raised.");
            Assert.That(Mathf.Abs(Vector3.Dot(across, motor.transform.forward)), Is.LessThan(0.075f), "Still in the combat stance.");
            foreach (var wrist in new[] { rig.WristL, rig.WristR })
            {
                var fore = Vector3.Dot(wrist.position - rig.Hips.position, motor.transform.forward);
                Assert.That(fore, Is.InRange(-0.07f, 0.10f), "A resting hand is held behind the hip.");
            }
        }
    }
}
