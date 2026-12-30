using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The owner's rule for swimming with one button (29 December 2026).</summary>
    public sealed class SwimRulesTests
    {
        [Test]
        public void ATapCostsTwiceAndHoldingFourTimes()
        {
            var slow = SwimRules.Cost(Pace.Walk);
            Assert.That(SwimRules.Cost(Pace.Trot), Is.EqualTo(slow * 2f));
            Assert.That(SwimRules.Cost(Pace.Run), Is.EqualTo(slow * 4f));
            Assert.That(StaminaModel.WheelUnits / slow, Is.GreaterThan(60f), "The slow swim costs next to nothing.");
        }

        [TestCase(false), TestCase(true)]
        public void EachPaceIsFasterThanTheOneBefore(bool under)
        {
            float slow = SwimRules.Speed(Pace.Walk, 1f, under), brisk = SwimRules.Speed(Pace.Trot, 1f, under), fast = SwimRules.Speed(Pace.Run, 1f, under);
            Assert.That(brisk, Is.GreaterThan(slow * 1.3f));
            Assert.That(fast, Is.GreaterThan(brisk * 1.3f));
        }

        [Test]
        public void TheSlowerHeSwimsTheFartherABarTakesHim()
        {
            float Reach(Pace pace) => SwimRules.Speed(pace, 1f, false) / SwimRules.Cost(pace);
            Assert.That(Reach(Pace.Walk), Is.GreaterThan(Reach(Pace.Trot)));
            Assert.That(Reach(Pace.Trot), Is.GreaterThan(Reach(Pace.Run)));
        }

        [Test]
        public void ALightTiltIsNeverMoreThanSlowAndPaysForSlow()
        {
            Assert.That(SwimRules.Stroke(Pace.Trot, 0.4f), Is.EqualTo(Pace.Walk));
            Assert.That(SwimRules.Stroke(Pace.Trot, 1f), Is.EqualTo(Pace.Trot));
            Assert.That(SwimRules.Speed(Pace.Walk, 0.25f, false), Is.EqualTo(SwimRules.SlowSpeed * 0.5f).Within(0.001f));
        }

        [Test]
        public void TheSlowDiverReachesTheBottomOfTheLakeAndComesBackOnOneBreath() =>
            Assert.That(2f * 39f / SwimRules.SlowDive, Is.LessThan(BreathModel.Seconds));
    }
}
