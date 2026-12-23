using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The air of a diver: how long it lasts, what running out costs and how fast it comes back.</summary>
    public sealed class BreathTests
    {
        [Test]
        public void AFullBreathLastsItsTimeAndThenChokes()
        {
            var breath = new BreathModel();
            var hits = 0;
            for (var t = 0f; t < BreathModel.Seconds - 1f; t += 0.1f) hits += breath.Tick(0.1f, true);
            Assert.That(hits, Is.EqualTo(0));
            Assert.That(breath.Low, Is.True);
            Assert.That(breath.Choking, Is.False);
            for (var t = 0f; t < 1f + BreathModel.ChokeInterval * 2f + 0.5f; t += 0.1f) hits += breath.Tick(0.1f, true);
            Assert.That(breath.Choking, Is.True);
            Assert.That(hits, Is.EqualTo(3), "One hit when the air ends and one more every interval.");
        }

        [Test]
        public void BreathingAtTheSurfaceRefillsAndStopsTheHits()
        {
            var breath = new BreathModel();
            breath.Tick(BreathModel.Seconds + 1f, true);
            Assert.That(breath.Choking, Is.True);
            Assert.That(breath.Tick(BreathModel.RefillSeconds * 0.5f, false), Is.EqualTo(0));
            Assert.That(breath.Air, Is.EqualTo(0.5f).Within(0.01f));
            breath.Tick(BreathModel.RefillSeconds, false);
            Assert.That(breath.IsFull, Is.True);
        }

        [Test]
        public void TheRateOfTheFramesDoesNotChangeTheBreath()
        {
            BreathModel fine = new BreathModel(), coarse = new BreathModel();
            int a = 0, b = 0;
            for (var i = 0; i < 8700; i++) a += fine.Tick(0.01f, true);
            for (var i = 0; i < 174; i++) b += coarse.Tick(0.5f, true);
            Assert.That(a, Is.EqualTo(b));
        }
    }
}
