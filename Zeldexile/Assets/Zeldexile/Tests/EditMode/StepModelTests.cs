using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    public sealed class StepModelTests
    {
        private static readonly float[] Angles = { 0f, 45f, 90f, 135f, 180f, -45f, -90f, -135f, -180f };

        [TestCase(0f, 0f)]
        [TestCase(20f, 0f)]
        [TestCase(30f, 45f)]
        [TestCase(-100f, -90f)]
        [TestCase(170f, 180f)]
        [TestCase(-120f, -135f)]
        public void TheNearestTurnIsTaken(float asked, float expected) => Assert.That(Angles[StepModel.Nearest(Angles, asked)], Is.EqualTo(expected));

        [Test]
        public void TheShortWayGoesOverTheBack()
        {
            Assert.That(StepModel.Between(170f, -170f), Is.EqualTo(20f).Within(1e-3f));
            Assert.That(StepModel.Between(-170f, 170f), Is.EqualTo(-20f).Within(1e-3f));
        }

        [Test]
        public void EachFootStopsTheStrideItEnds()
        {
            Assert.That(StepModel.LeftIsNext(0.1f), Is.True);
            Assert.That(StepModel.LeftIsNext(0.5f), Is.False);
            Assert.That(StepModel.LeftIsNext(0.9f), Is.True);
            Assert.That(StepModel.LeftIsNext(1.5f), Is.False);
        }

        [Test]
        public void AStrollOrAHurryIsNotForTheseSteps()
        {
            Assert.That(StepModel.Rate(1.3f, 1.3f), Is.EqualTo(1f));
            Assert.That(StepModel.Rate(0.6f, 1.3f), Is.Zero);
            Assert.That(StepModel.Rate(4f, 1.3f), Is.Zero);
            Assert.That(StepModel.Rate(0f, 1.3f), Is.Zero);
        }
    }
}
