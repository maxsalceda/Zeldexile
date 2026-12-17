using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    // Companion to Tools/Blender/import_walk.py. Capture the actual fitted body and
    // the final deform bones (including IK), independently of the source FBX axes.
    [Explicit("Export the playable walk to Blender. Select WalkBlenderExportTests by name.")]
    public sealed class WalkBlenderExportTests
    {
        [UnityTest]
        public IEnumerator Export() => HeroRunway.Run(0.5f, false, Capture, 320);

        static void Point(BinaryWriter writer, Vector3 point)
        {
            writer.Write(point.x);
            writer.Write(point.y);
            writer.Write(point.z);
        }

        static void Label(BinaryWriter writer, string name)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(name);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }

        static void Pose(BinaryWriter writer, HeroSkeleton skeleton, Vector3 origin)
        {
            foreach (var bone in skeleton.Bones)
            {
                Point(writer, bone.position - origin);
                var q = bone.rotation;
                writer.Write(q.w);
                writer.Write(q.x);
                writer.Write(q.y);
                writer.Write(q.z);
            }
        }

        static Vector3[] Surface(SkinnedMeshRenderer skin, Mesh scratch)
        {
            skin.BakeMesh(scratch, true);
            var points = scratch.vertices;
            var world = skin.localToWorldMatrix;
            for (int i = 0; i < points.Length; ++i) points[i] = world.MultiplyPoint3x4(points[i]);
            return points;
        }

        static void Rest(BinaryWriter writer, HeroSkeleton animated, Mesh scratch)
        {
            // A fresh build still has the rest pose and all size adjustments.
            var holder = new GameObject("Walk export rest");
            try
            {
                var rig = CharacterRig.Build(holder.transform, RigStyle.Hero);
                var bones = rig.Direct.Skeleton;
                CollectionAssert.AreEqual(animated.Names, bones.Names);
                writer.Write(bones.Bones.Count);
                for (int i = 0; i < bones.Bones.Count; ++i)
                {
                    Label(writer, bones.Names[i]);
                    writer.Write(bones.Parents[i]);
                }
                Pose(writer, bones, Vector3.zero);

                var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = skin.sharedMesh;
                var map = skin.bones.Select(b => bones.Bones.IndexOf(b)).ToArray();
                Assert.That(map.All(i => i >= 0), Is.True);
                for (int s = 0; s < mesh.blendShapeCount; s++) skin.SetBlendShapeWeight(s, 0f);
                var rest = Surface(skin, scratch);
                writer.Write(rest.Length);
                foreach (var p in rest) Point(writer, p);
                foreach (var uv in mesh.uv) { writer.Write(uv.x); writer.Write(uv.y); }
                foreach (var w in mesh.boneWeights)
                {
                    writer.Write(map[w.boneIndex0]); writer.Write(w.weight0);
                    writer.Write(map[w.boneIndex1]); writer.Write(w.weight1);
                    writer.Write(map[w.boneIndex2]); writer.Write(w.weight2);
                    writer.Write(map[w.boneIndex3]); writer.Write(w.weight3);
                }
                var indices = mesh.triangles;
                writer.Write(indices.Length);
                foreach (var i in indices) writer.Write(i);

                // Bake the deltas to the same metric, neutral pose as the mesh.
                writer.Write(mesh.blendShapeCount);
                for (int s = 0; s < mesh.blendShapeCount; ++s)
                {
                    Label(writer, mesh.GetBlendShapeName(s));
                    skin.SetBlendShapeWeight(s, 100f);
                    foreach (var p in Surface(skin, scratch)) Point(writer, p);
                    skin.SetBlendShapeWeight(s, 0f);
                }
            }
            finally
            {
                Object.Destroy(holder);
            }
        }

        static IEnumerator Capture(PlayerMotor motor, CharacterRig rig)
        {
            const int frames = 150;
            var tag = Path.GetFileName(System.Environment.GetEnvironmentVariable("ZX_TAG") ?? "walk");
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Anatomia/Caminhada"));
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, tag + ".zxwalk");
            var scratch = new Mesh();
            try
            {
                using var writer = new BinaryWriter(File.Open(file, FileMode.CreateNew));
                writer.Write(1);
                var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones = rig.Direct.Skeleton;
                Rest(writer, bones, scratch);
                var animator = motor.GetComponent<CharacterAnimator>();
                for (int i = 0; i < 90; i++) yield return null;

                writer.Write(frames);
                writer.Write(Time.captureFramerate);
                for (int i = 0; i < frames; i++)
                {
                    yield return null;
                    var origin = motor.transform.position;
                    origin.y = motor.transform.parent.position.y;
                    writer.Write(Mathf.Repeat(animator.SprintStart - 0.26f, 1f));
                    Pose(writer, bones, origin);
                    for (int s = 0; s < skin.sharedMesh.blendShapeCount; ++s)
                        writer.Write(skin.GetBlendShapeWeight(s) / 100f);
                    // Sparse surface witnesses check the Blender reconstruction.
                    if (i == 0)
                    {
                        var points = Surface(skin, scratch);
                        for (int v = 0; v < points.Length; v += 31) Point(writer, points[v] - origin);
                    }
                }
                Debug.Log($"Blender walk exported to {file}");
            }
            finally
            {
                Object.Destroy(scratch);
            }
        }
    }
}
