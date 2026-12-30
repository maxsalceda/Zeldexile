using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The owner's rule for walking, trotting and running with one button (28 December 2026).</summary>
    public sealed class PaceTests
    {
        private const float Frame = 1f / 60f;

        private static Pace Hold(PaceModel model, float seconds, bool button, bool moving = true, bool able = true, bool paced = true, float frame = Frame)
        {
            var pace = Pace.Walk;
            for (var t = 0f; t < seconds - frame * 0.5f; t += frame) pace = model.Tick(button, moving, able, paced, frame);
            return pace;
        }

        [Test]
        public void MovingAloneWalks() => Assert.That(Hold(new PaceModel(), 5f, false), Is.EqualTo(Pace.Walk));

        [TestCase(30), TestCase(60), TestCase(144)]
        public void ATapTrotsAndAnotherTapWalks(int rate)
        {
            var (m, frame) = (new PaceModel(), 1f / rate);
            Hold(m, 0.1f, true, frame: frame);
            Assert.That(Hold(m, 20f, false, frame: frame), Is.EqualTo(Pace.Trot));
            Hold(m, 0.1f, true, frame: frame);
            Assert.That(Hold(m, 1f, false, frame: frame), Is.EqualTo(Pace.Walk));
        }

        [Test]
        public void TheButtonAnswersOnItsFirstFrameAndRunsAtTheEndOfATap()
        {
            var m = new PaceModel();
            Assert.That(m.Tick(true, true, true, true, Frame), Is.EqualTo(Pace.Trot));
            Assert.That(Hold(m, PaceModel.TapSeconds + Frame, true), Is.EqualTo(Pace.Run));
        }

        [TestCase(false, Pace.Walk), TestCase(true, Pace.Trot)]
        public void LettingGoOfTheRunReturnsToThePaceBefore(bool trotting, Pace before)
        {
            var m = new PaceModel();
            if (trotting)
            {
                Hold(m, 0.1f, true);
                Hold(m, 0.5f, false);
            }

            Assert.That(Hold(m, 2f, true), Is.EqualTo(Pace.Run));
            Assert.That(m.Tick(false, true, true, true, Frame), Is.EqualTo(before));
            Assert.That(Hold(m, 3f, false), Is.EqualTo(before));
        }

        [Test]
        public void StandingStillEndsTheTrotButChangingKeysDoesNot()
        {
            var m = new PaceModel();
            Hold(m, 0.1f, true);
            Hold(m, 0.2f, false, moving: false);
            Assert.That(Hold(m, 1f, false), Is.EqualTo(Pace.Trot));
            Hold(m, 0.5f, false, moving: false);
            Assert.That(Hold(m, 1f, false), Is.EqualTo(Pace.Walk));
        }

        [Test]
        public void ExhaustedNothingButTheWalkUntilTheBarIsFull()
        {
            var (m, s) = (new PaceModel(), new StaminaModel());
            Hold(m, 0.1f, true);
            Assert.That(Hold(m, 0.5f, false), Is.EqualTo(Pace.Trot));
            s.Drain(5000f);
            var walked = 0f;
            for (var i = 0; s.Exhausted && i < 6000; i++)
            {
                // Tapping and holding by turns all the way.
                var button = i % 100 < 6 || i % 100 > 50;
                Assert.That(m.Tick(button, true, !s.Exhausted, true, Frame), Is.EqualTo(Pace.Walk));
                s.Tick(Frame);
                walked += Frame;
            }

            Assert.That(s.Current, Is.EqualTo(s.Max));
            Assert.That(walked, Is.EqualTo(20.5f).Within(0.2f));
            Assert.That(Hold(m, 1f, false), Is.EqualTo(Pace.Walk), "The trot of before does not come back by itself.");
            Hold(m, 0.1f, true);
            Assert.That(Hold(m, 1f, false), Is.EqualTo(Pace.Trot));
            Assert.That(Hold(m, 1f, true), Is.EqualTo(Pace.Run));
        }

        [Test]
        public void ThePressOfAClimberIsNoTap()
        {
            var m = new PaceModel();
            Hold(m, 0.1f, true, paced: false);
            Assert.That(Hold(m, 1f, false), Is.EqualTo(Pace.Walk));
        }

        [Test]
        public void AButtonHeldThroughAScreenIsNoTap()
        {
            var m = new PaceModel();
            Hold(m, 0.1f, true);
            m.Drop();
            Hold(m, 0.1f, true);
            Assert.That(Hold(m, 0.1f, false), Is.EqualTo(Pace.Walk));
            Hold(m, 0.1f, true);
            Assert.That(Hold(m, 0.1f, false), Is.EqualTo(Pace.Trot));
        }
    }
}
