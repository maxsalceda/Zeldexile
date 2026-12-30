using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The horse of the drover: a day of it has every gesture, none twice in a row, and no loop is left in the middle of a movement.</summary>
    public sealed class HorseTests
    {
        // As long as the clips of Tools/Curral/cur_cavalo.py, in the order of HorseMind.Doing.
        private static readonly float[] Lengths = { 26f, 33f, 4.8f, 6.4f, 22f, 2.6f, 2.5f, 8.4f, 19f, 14f, 5.4f, 6f, 5f };

        [Test]
        public void ADayHasEveryGestureAndNoneTwiceInARow()
        {
            var mind = new HorseMind(Lengths, 2207);
            var hour = 5.5f;
            const float dt = 1f / 30f;
            var spent = new Dictionary<HorseMind.Doing, float>();
            var gestures = new List<HorseMind.Doing>();
            var was = (HorseMind.Doing)(-1);
            var at = 0f;
            int dips = 0;
            for (var k = 0; k < 30 * 60 * 24 * 2; k++)
            {
                hour = (hour + dt / 60f) % 24f;
                mind.Step(dt, hour, null);
                Assert.That(mind.Time, Is.InRange(0f, Lengths[(int)mind.Now]));
                if (mind.Now != was)
                {
                    if (was == HorseMind.Doing.Stand) Assert.That(HorseMind.StandCalm.Append(Lengths[0]).Min(c => Math.Abs(c - at)), Is.LessThan(0.12f), "leaves standing in the middle of a movement");
                    if (was == HorseMind.Doing.Eat) Assert.That(HorseMind.EatCalm.Append(Lengths[1]).Min(c => Math.Abs(c - at)), Is.LessThan(0.12f), "leaves the hay in the middle of a movement");
                    if (mind.Now == HorseMind.Doing.Eat && k > 0 && !mind.Jumped) Assert.That(was, Is.EqualTo(HorseMind.Doing.Lower));
                    if (mind.Now == HorseMind.Doing.Lower) dips++;
                    if (mind.Now >= HorseMind.Doing.Look && mind.Now <= HorseMind.Doing.Fly || mind.Now == HorseMind.Doing.Shake || mind.Now == HorseMind.Doing.Paw) gestures.Add(mind.Now);
                    was = mind.Now;
                }
                at = mind.Time;
                spent[mind.Now] = (spent.TryGetValue(mind.Now, out var s) ? s : 0f) + dt;
            }

            Assert.That(spent.Count, Is.EqualTo(Lengths.Length), string.Join(", ", spent.Keys));
            for (var i = 1; i < gestures.Count; i++) Assert.That(gestures[i], Is.Not.EqualTo(gestures[i - 1]));
            // It goes down to the hay less than once a minute of the day, and spends a good part of it there.
            Assert.That(dips, Is.LessThan(17 * 2), "bobs up and down");
            Assert.That(spent[HorseMind.Doing.Eat], Is.GreaterThan(spent[HorseMind.Doing.Sleep] * 0.4f));
        }

        [TestCase(2f, true)]
        [TestCase(11f, false)]
        public void ItIsFoundAsTheHourFindsIt(float hour, bool asleep)
        {
            var mind = new HorseMind(Lengths, 9);
            mind.Step(0.02f, 14f, null);
            mind.Step(0.02f, hour, null);
            Assert.That(mind.Now == HorseMind.Doing.Sleep, Is.EqualTo(asleep));
        }

        [Test]
        public void ItLooksAtTheHeroAndTiresOfHim()
        {
            var mind = new HorseMind(Lengths, 31);
            float watched = 0f, alone = 0f;
            for (var k = 0; k < 30 * 600; k++)
            {
                mind.Step(1f / 30f, 10f, 80f);
                Assert.That(mind.Listens, Is.True);
                Assert.That(mind.Gaze, Is.InRange(-HorseMind.MostLeft, HorseMind.MostRight));
                if (mind.Watches) { Assert.That(mind.Now, Is.EqualTo(HorseMind.Doing.Stand)); watched += 1f / 30f; }
                else if (mind.Now == HorseMind.Doing.Stand) alone += 1f / 30f;
            }
            Assert.That(watched, Is.GreaterThan(20f));
            Assert.That(alone, Is.GreaterThan(20f));
        }
    }
}
