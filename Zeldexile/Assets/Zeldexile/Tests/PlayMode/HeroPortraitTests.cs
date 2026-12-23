using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    public sealed class HeroPortraitTests
    {
        [Test]
        public void DrawnLocksStayOnTheHeadAndFollowTheHairMotion()
        {
            var root = new GameObject("Hair contours");
            try
            {
                var rig = CharacterRig.Build(root.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = rig.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                var mesh = skin.sharedMesh;
                var uv = mesh.uv;
                var weights = mesh.boneWeights;
                var bones = skin.bones;
                var normals = mesh.normals;
                var locks = new List<int>();
                for (int i = 0; i < uv.Length; i++)
                {
                    if (uv[i].x >= -4f) continue;
                    var w = weights[i];
                    if (w.weight0 < 0.999f || !bones[w.boneIndex0].name.EndsWith("Head") ||
                        !(Mathf.Abs(normals[i].magnitude - 1f) < 0.02f))
                        Assert.Fail($"Invalid lock at vertex {i}.");
                    locks.Add(i);
                }
                Assert.That(locks, Is.Not.Empty);
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    bool drawn = uv[triangles[i]].x < -4f;
                    if ((uv[triangles[i+1]].x < -4f) != drawn || (uv[triangles[i+2]].x < -4f) != drawn)
                        Assert.Fail("A triangle crosses from the painted atlas to the drawn hair.");
                }
                var delta = new Vector3[uv.Length];
                foreach (string section in new[] { "Fringe", "TempleL", "TempleR", "Locks", "Crown" })
                {
                    int shape = mesh.GetBlendShapeIndex(section + "Lift");
                    mesh.GetBlendShapeFrameVertices(shape, 0, delta, null, null);
                    Assert.That(locks.Exists(i => delta[i].sqrMagnitude > 0f), Is.True, section);
                }
                mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex("JawOpen"), 0, delta, null, null);
                Assert.That(locks.Exists(i => delta[i].sqrMagnitude > 0f), Is.False, "Jaw drives hair.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SculptedFeaturesKeepPortraitCoordinatesAndSkinning()
        {
            var root = new GameObject("Portrait fit");
            try
            {
                // Use the FBX bounds. The fitted hair can change the rendered bounds.
                var source = ModelLibrary.Load("Skinned/heroi_meshy").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh;
                var bounds = source.bounds;
                float mm = 1640f / bounds.size.y;
                var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                var rig = CharacterRig.Build(root.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = rig.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                var mesh = skin.sharedMesh;
                Assert.That(mesh, Is.Not.SameAs(source));
                var rest = new List<Vector3>();
                mesh.GetUVs(2, rest);
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var weights = mesh.boneWeights;
                var bones = skin.bones;
                Assert.That(rest.Count, Is.EqualTo(vertices.Length));
                Assert.That(normals.Length, Is.EqualTo(vertices.Length));
                Assert.That(weights.Length, Is.EqualTo(vertices.Length));
                Assert.That(mesh.bindposes.Length, Is.EqualTo(bones.Length));

                bool Valid(int bone, float weight) => weight >= 0f && weight <= 1.001f &&
                    (weight == 0f || (uint)bone < bones.Length && bones[bone] != null);
                // Stay inside the cheeks and below the fringe. UV3 is the unmodified
                // paint surface in millimetres, including at newly split edges.
                bool Face(Vector3 p) => p.y > 1402f && p.y < 1488f && Mathf.Abs(p.x) < 38f &&
                    p.z > 25f && p.z < (p.y > 1475f ? 51f - 0.0046f * p.x * p.x : 57f);
                float nose = 0f, lips = 0f, left = 0f, right = 0f;
                int samples = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var p = rest[i];
                    if (!Face(p)) continue;
                    samples++;
                    var w = weights[i];
                    if (!Valid(w.boneIndex0, w.weight0) || !Valid(w.boneIndex1, w.weight1) ||
                        !Valid(w.boneIndex2, w.weight2) || !Valid(w.boneIndex3, w.weight3) ||
                        Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.002f)
                        Assert.Fail($"Invalid skinning at portrait vertex {i} ({p}).");
                    if (!(Mathf.Abs(normals[i].magnitude - 1f) < 0.02f))
                        Assert.Fail($"Invalid normal at portrait vertex {i} ({p}).");
                    var delta = (vertices[i] - origin) * mm - p;
                    if (!(Mathf.Abs(delta.x) < 0.1f && Mathf.Abs(delta.y) < 0.1f && delta.z >= -5f && delta.z <= 9f))
                        Assert.Fail($"Unstable portrait coordinates at vertex {i} ({p}), offset {delta} mm.");
                    float x = Mathf.Abs(p.x);
                    if (x < 5f && Mathf.Abs(p.y - 1454f) < 5f) nose = Mathf.Max(nose, delta.z);
                    if (x < 7f && Mathf.Abs(p.y - 1430f) < 5f) lips = Mathf.Max(lips, delta.z);
                    if (Mathf.Abs(x - 28f) < 8f && Mathf.Abs(p.y - 1483f) < 5f)
                    {
                        if (p.x < 0f) left = Mathf.Min(left, delta.z);
                        else right = Mathf.Min(right, delta.z);
                    }
                }

                Debug.Log($"Portrait {samples} vertices, nose {nose:F2}, lips {lips:F2}, orbits {left:F2}/{right:F2} mm.");
                Assert.That(samples, Is.GreaterThan(300), "Insufficient facial geometry.");
                Assert.That(nose, Is.InRange(4.75f, 9f), "Nasal projection.");
                Assert.That(lips, Is.InRange(1.5f, 6f), "Lip projection.");
                Assert.That(left, Is.InRange(-5f, -1f), "Left socket depth.");
                Assert.That(right, Is.InRange(-5f, -1f), "Right socket depth.");
                Assert.That(Mathf.Abs(left - right), Is.LessThan(0.6f), "Unequal socket depth.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
