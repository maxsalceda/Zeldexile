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
    /// The arms over the walk, the trot and the run (<see cref="LooseLimbs"/>). Before them, one swing differed from the next by
    /// 0.0 to 0.6% of its length ("-zxgait", 29 December 2026): the owner saw a single movement played over and over.
    /// </summary>
    public sealed class LooseLimbsTests
    {
        private static readonly string[] Heroes = { HeroRunway.Kaya, HeroRunway.Anahi };
        private static readonly float[] Tilts = { 0.5f, 0.75f, 1f };

        [UnityTest]
        public IEnumerator NoTwoSwingsAreAlike([ValueSource(nameof(Heroes))] string hero, [ValueSource(nameof(Tilts))] float tilt) =>
            HeroRunway.Run(tilt, false, (motor, rig) => Swings(rig, tilt), 700, hero);

        private static IEnumerator Swings(CharacterRig rig, float tilt)
        {
            Assert.That(rig.Direct.Limbs, Is.Not.Null, "The body has arms to let loose.");
            for (var i = 0; i < 100; i++) yield return null;
            List<float> left = new(), right = new();
            for (var i = 0; i < 230; i++)
            {
                yield return null;
                left.Add(Pitch(rig, rig.ArmL, rig.ElbowL));
                right.Add(Pitch(rig, rig.ArmR, rig.ElbowR));
            }

            foreach (var (name, arm) in new[] { ("left", left), ("right", right) })
            {
                var lengths = Lengths(arm);
                Assert.That(lengths.Count, Is.GreaterThan(4), $"The {name} arm swings.");
                var mean = lengths.Average();
                var spread = Mathf.Sqrt(lengths.Average(l => (l - mean) * (l - mean))) / mean;
                Assert.That(spread, Is.InRange(0.02f, 0.4f), $"The {name} arm's swings differ, and are still one gait: {string.Join(" ", lengths.Select(l => l.ToString("0")))}");
                // Loose is not shaken: no frame turns the arm faster than a run does.
                for (var i = 1; i < arm.Count; i++) Assert.That(Mathf.Abs(arm[i] - arm[i - 1]), Is.LessThan(12f), $"The {name} arm jumps at frame {i}.");
            }
        }

        /// <summary>
        /// The owner, 29 December 2026: at the trot her elbows moved too much. They were thrown 48 degrees out and opened and
        /// shut by 55 at each step ("-zxgait").
        /// </summary>
        [UnityTest]
        public IEnumerator HerElbowsAreQuietAtTheTrot() => HeroRunway.Run(1f, false, Quiet, 700, HeroRunway.Anahi);

        private static IEnumerator Quiet(Zeldexile.Player.PlayerMotor motor, CharacterRig rig)
        {
            for (var i = 0; i < 100; i++) yield return null;
            foreach (var (name, shoulder, elbow, wrist, side) in new[] { ("left", rig.ArmL, rig.ElbowL, rig.WristL, -1f), ("right", rig.ArmR, rig.ElbowR, rig.WristR, 1f) })
            {
                List<float> bend = new(), open = new();
                for (var i = 0; i < 110; i++)
                {
                    yield return null;
                    Vector3 upper = (elbow.position - shoulder.position).normalized, lower = wrist.position - elbow.position;
                    bend.Add(Vector3.Angle(upper, lower));
                    open.Add(Mathf.Asin(Vector3.Dot(upper, motor.transform.right) * side) * Mathf.Rad2Deg);
                }

                Assert.That(bend.Max() - bend.Min(), Is.LessThan(48f), $"The {name} elbow bends from {bend.Min():0} to {bend.Max():0}.");
                Assert.That(open.Average(), Is.LessThan(30f), $"The {name} elbow is carried in, not out like a wing.");
            }
        }

        /// <summary>What is laid over the pose must not become part of the next one.</summary>
        [UnityTest]
        public IEnumerator NothingIsLeftOnTheBodyWhenTheArmsAreHeld() => HeroRunway.Run(1f, false, Held, 700);

        private static IEnumerator Held(Zeldexile.Player.PlayerMotor motor, CharacterRig rig)
        {
            for (var i = 0; i < 200; i++) yield return null;
            Zeldexile.Player.PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 260; i++) yield return null;
            Assert.That(rig.Direct.Limbs.Awake, Is.False, "Long after the last step the arms are left alone.");
            Vector3 first = rig.transform.InverseTransformPoint(rig.WristL.position), last = first;
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                last = rig.transform.InverseTransformPoint(rig.WristL.position);
            }

            Assert.That(Vector3.Distance(first, last), Is.LessThan(0.04f), "Standing, the hand only breathes.");
        }

        [Test]
        public void AHangingWeightSwingsTheSameAtAnyFrameRate()
        {
            float At(float rate, float second)
            {
                var weight = new Pendulum();
                var frames = Mathf.RoundToInt(rate * second);
                for (var i = 0; i <= frames; i++) weight.Trail(35f * Mathf.Sin(i / rate * 7f), 21f, 0.5f, 1f / rate);
                return weight.Lag;
            }

            for (var second = 1f; second < 2f; second += 0.1f)
                Assert.That(At(30f, second), Is.EqualTo(At(150f, second)).Within(1.2f), $"At {second:0.0} s.");
        }

        [Test]
        public void ASpellNeverComesTwiceRunning()
        {
            var variety = new SwingVariety(5);
            var (before, now) = (SwingVariety.Spell.Plain, SwingVariety.Spell.Plain);
            var seen = new HashSet<SwingVariety.Spell>();
            for (var i = 0; i < 60 * 240; i++)
            {
                if (i % 30 == 0) variety.Turned(i % 60 == 0);
                variety.Tick(7f, 1f, 1f / 60f, out var left, out var right, out _);
                Assert.That(Mathf.Max(Mathf.Abs(left.Reach), Mathf.Abs(right.Reach)), Is.LessThan(0.75f), "An arm never stops, nor doubles its swing.");
                if (variety.Now == now) continue;
                now = variety.Now;
                if (now == SwingVariety.Spell.Plain) continue;
                Assert.That(now, Is.Not.EqualTo(before));
                before = now;
                seen.Add(now);
            }

            Assert.That(seen.Count, Is.EqualTo(6), "In four minutes every way of carrying the arms has come.");
        }

        private static float Pitch(CharacterRig rig, Transform shoulder, Transform elbow)
        {
            var upper = elbow.position - shoulder.position;
            return Mathf.Atan2(Vector3.Dot(upper, Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized), -upper.y) * Mathf.Rad2Deg;
        }

        /// <summary>The length of each swing, in degrees, from one end to the other.</summary>
        private static List<float> Lengths(List<float> arm)
        {
            const float sure = 4f;
            var ends = new List<float>();
            float edge = arm[0], way = 0f;
            foreach (var at in arm)
            {
                if (way == 0f)
                {
                    if (Mathf.Abs(at - edge) > sure) (way, edge) = (Mathf.Sign(at - edge), at);
                }
                else if ((at - edge) * way > 0f) edge = at;
                else if (Mathf.Abs(at - edge) > sure)
                {
                    ends.Add(edge);
                    (way, edge) = (-way, at);
                }
            }

            var lengths = new List<float>();
            for (var i = 1; i < ends.Count; i++) lengths.Add(Mathf.Abs(ends[i] - ends[i - 1]));
            return lengths;
        }
    }
}
