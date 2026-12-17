using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;

namespace Zeldexile.Tests
{
    public sealed class DuelFootworkTests
    {
        private sealed class Source : IAnimationSource
        {
            public Locomotion Locomotion => Locomotion.Grounded;
            public Vector3 Velocity { get; set; }
            public float MaxGroundSpeed => 7f;
        }

        [UnityTest]
        public IEnumerator BothBootsCarryWeightWhileCirclingAndRetreating()
        {
            var actor = new GameObject("Teste de guarda");
            actor.transform.position = new Vector3(0f, 90f, 0f);
            var rig = CharacterRig.Build(actor.transform, RigStyle.Hero);
            var animator = actor.AddComponent<CharacterAnimator>();
            var source = new Source();
            animator.Source = source;
            animator.Rig = rig;
            animator.AdaptFeet = animator.Tracking = animator.Armed = animator.ShieldInHand = true;
            var previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 60;
                foreach (var velocity in new[] { Vector3.right * 1.9f, Vector3.left * 4f, Vector3.back * 1.6f,
                             new Vector3(1.4f, 0f, -1.4f), new Vector3(-2.8f, 0f, 2.8f) })
                {
                    source.Velocity = velocity;
                    animator.Guarding = velocity.x <= 0f;
                    var slide = new List<float>();
                    int left = 0, right = 0;
                    float shortest = 10f, longest = 0f;
                    var lastL = Vector3.zero;
                    var lastR = Vector3.zero;
                    for (var i = 0; i < 145; i++)
                    {
                        actor.transform.position += velocity / 60f;
                        yield return null;
                        var l = rig.AnkleL.position;
                        var r = rig.AnkleR.position;
                        if (i >= 25)
                        {
                            shortest = Mathf.Min(shortest, r.x - l.x);
                            longest = Mathf.Max(longest, r.x - l.x);
                            // A lateral bound includes time in the air with one boot lower
                            // than the other. Measure load only near the floor.
                            if (rig.LowestContactHeight() < 0.022f && l.y < r.y - 0.05f)
                            {
                                left++;
                                slide.Add(Vector3.ProjectOnPlane(l - lastL, Vector3.up).magnitude * 60f);
                            }
                            if (rig.LowestContactHeight() < 0.022f && r.y < l.y - 0.05f)
                            {
                                right++;
                                slide.Add(Vector3.ProjectOnPlane(r - lastR, Vector3.up).magnitude * 60f);
                            }
                        }
                        lastL = l;
                        lastR = r;
                    }
                    Assert.That(left, Is.GreaterThan(15), $"Left leg never loaded at {velocity}");
                    Assert.That(right, Is.GreaterThan(15), $"Right leg never loaded at {velocity}");
                    slide.Sort();
                    var median = slide[slide.Count / 2];
                    Debug.Log($"Duel speed {velocity} width {shortest:F3}..{longest:F3} m, support {left}/{right}, median slip {median:F3} m/s");
                    Assert.That(shortest, Is.GreaterThan(0.075f), "The feet cross");
                    Assert.That(longest, Is.LessThan(0.95f), "The stance opens too far");
                    Assert.That(median, Is.LessThan(velocity.magnitude * 0.3f), "The loaded boot slides");
                }
                source.Velocity = Vector3.zero;
                animator.Guarding = true;
                for (var i = 0; i < 60; i++) yield return null;
                var start = rig.Chest.rotation;
                Vector3 bootL = rig.AnkleL.position, bootR = rig.AnkleR.position;
                float movement = 0f, drift = 0f;
                for (var i = 0; i < 195; i++)
                {
                    yield return null;
                    movement = Mathf.Max(movement, Quaternion.Angle(rig.Chest.rotation, start));
                    drift = Mathf.Max(drift, Mathf.Max((rig.AnkleL.position - bootL).magnitude,
                        (rig.AnkleR.position - bootR).magnitude));
                }
                Assert.That(movement, Is.InRange(0.6f, 5f), "The guard should breathe subtly.");
                Assert.That(drift, Is.LessThan(0.025f), "Resting guard moves the boots.");
            }
            finally
            {
                Time.captureFramerate = previousRate;
                Object.Destroy(actor);
            }
        }
    }
}
