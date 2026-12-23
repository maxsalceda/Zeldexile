using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    public sealed class HeroLocksTests
    {
        private sealed class Motion : IAnimationSource
        {
            public Locomotion Locomotion { get; set; }
            public Vector3 Velocity => Vector3.zero;
            public float MaxGroundSpeed => 4f;
        }

        [Test]
        public void OnlyExposedLocksMove()
        {
            var root = new GameObject("Hair fit");
            try
            {
                var rig = CharacterRig.Build(root.transform, HeroRunway.Style(HeroRunway.Meshy));
                var locks = rig.GetComponentInChildren<HeroLocks>();
                Assert.That(locks, Is.Not.Null);
                var mesh = locks.GetComponent<SkinnedMeshRenderer>().sharedMesh;
                var rest = new List<Vector3>();
                mesh.GetUVs(2, rest);
                Assert.That(rest.Count, Is.EqualTo(mesh.vertexCount));
                float mm = 1640f / mesh.bounds.size.y;
                var delta = new Vector3[mesh.vertexCount];
                foreach (var section in new[] { "Locks", "Fringe", "Crown", "TempleL", "TempleR" })
                foreach (var axis in new[] { "Side", "Lift", "Trail" })
                {
                    int index = mesh.GetBlendShapeIndex(section + axis);
                    Assert.That(index, Is.GreaterThanOrEqualTo(0), section + axis);
                    mesh.GetBlendShapeFrameVertices(index, 0, delta, null, null);
                    float peak = 0f;
                    int affected = 0;
                    for (int i = 0; i < delta.Length; i++)
                    {
                        float travel = delta[i].magnitude * mm;
                        if (travel < 0.001f) continue;
                        peak = Mathf.Max(peak, travel);
                        affected++;
                        var p = rest[i];
                        bool face = p.z > 0f && Mathf.Abs(p.x) < 62f &&
                            (p.y < 1488f || p.y < 1549f && p.z < 52.6f - 0.0046f * p.x * p.x);
                        if (face || p.y < 1424f)
                            Assert.Fail($"{section}{axis} pulls vertex {i} on the face or body ({p}).");
                    }
                    Assert.That(affected, Is.GreaterThan(30), section + axis);
                    Assert.That(peak, Is.InRange(2f, 12f), section + axis);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator SwimmingWeighsDownTheNapeAndItDriesGradually()
        {
            var root = new GameObject("Hair immersion");
            int fps = Time.captureFramerate;
            var weather = Shader.GetGlobalFloat("_ZxWetness");
            var wind = Shader.GetGlobalVector("_ZxWind");
            try
            {
                Time.captureFramerate = 30;
                Shader.SetGlobalFloat("_ZxWetness", 0f);
                Shader.SetGlobalVector("_ZxWind", Vector4.zero);
                var motion = new Motion();
                var actor = root.AddComponent<CharacterAnimator>();
                actor.enabled = false; // Hold the head still to isolate the water response.
                actor.Source = motion;
                actor.Rig = CharacterRig.Build(root.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = actor.Rig.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                int lift = skin.sharedMesh.GetBlendShapeIndex("LocksLift");
                for (int i = 0; i < 15; i++) yield return null;
                float dry = skin.GetBlendShapeWeight(lift);
                motion.Locomotion = Locomotion.Swimming;
                for (int i = 0; i < 30; i++) yield return null;
                float wet = skin.GetBlendShapeWeight(lift);
                motion.Locomotion = Locomotion.Grounded;
                for (int i = 0; i < 15; i++) yield return null;
                float ashore = skin.GetBlendShapeWeight(lift);
                for (int i = 0; i < 90; i++) yield return null;
                float drying = skin.GetBlendShapeWeight(lift);
                Assert.That(wet, Is.LessThan(dry - 30f));
                Assert.That(ashore, Is.EqualTo(wet).Within(5f));
                Assert.That(drying, Is.InRange(ashore + 5f, dry - 5f));
            }
            finally
            {
                Time.captureFramerate = fps;
                Shader.SetGlobalVector("_ZxWind", wind);
                Shader.SetGlobalFloat("_ZxWetness", weather);
                Object.Destroy(root);
            }
        }

        [UnityTest]
        public IEnumerator TurningSeparatesFrontAndBackAndWarpClearsMotion()
        {
            int fps = Time.captureFramerate;
            var root = new GameObject("Hair turn");
            try
            {
                Time.captureFramerate = 60;
                var rig = CharacterRig.Build(root.transform, HeroRunway.Style(HeroRunway.Meshy));
                var skin = rig.GetComponentInChildren<HeroLocks>().GetComponent<SkinnedMeshRenderer>();
                int front = skin.sharedMesh.GetBlendShapeIndex("FringeSide");
                int back = skin.sharedMesh.GetBlendShapeIndex("LocksSide");
                int depth = skin.sharedMesh.GetBlendShapeIndex("FringeTrail");
                int height = skin.sharedMesh.GetBlendShapeIndex("FringeLift");
                float Separation() => skin.GetBlendShapeWeight(back) - skin.GetBlendShapeWeight(front);
                for (int i = 0; i < 30; i++) yield return null;

                float start = Separation(), min = start, max = start;
                // The individual arm velocities should pull the nape and the
                // fringe apart in both directions, even in a steady crosswind.
                for (int i = 0; i < 48; i++)
                {
                    float yaw = i < 8 ? 8f * (i + 1) : i < 20 ? 64f :
                        i < 36 ? 64f - 8f * (i - 19) : -64f;
                    rig.Head.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    yield return null;
                    min = Mathf.Min(min, Separation());
                    max = Mathf.Max(max, Separation());
                    Assert.That(skin.GetBlendShapeWeight(depth), Is.InRange(-25.01f, 100.01f));
                    Assert.That(skin.GetBlendShapeWeight(height), Is.InRange(-26.01f, 100.01f));
                }
                Debug.Log($"Hair turn, nape minus fringe {min:F1}..{max:F1}, rest {start:F1}.");
                Assert.That(max - start, Is.GreaterThan(5f));
                Assert.That(start - min, Is.GreaterThan(5f));

                root.transform.position += Vector3.up * 18f;
                yield return null;
                Assert.That(skin.GetBlendShapeWeight(front), Is.Zero);
                Assert.That(skin.GetBlendShapeWeight(back), Is.Zero);
            }
            finally
            {
                Time.captureFramerate = fps;
                Object.Destroy(root);
            }
        }
    }
}
