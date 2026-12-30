using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The owner's rule for the ancient tree (29 December 2026): nobody climbs it, nobody stands on it.</summary>
    public sealed class SlideModelTests
    {
        [Test]
        public void OnlyTheTipOfARootIsFloor()
        {
            Assert.That(SlideModel.Sheds(0.1f), Is.False);
            Assert.That(SlideModel.Sheds(0.3f), Is.True);
            Assert.That(SlideModel.Sheds(12f), Is.True);
        }

        [Test]
        public void AWalkerIsStoppedBeforeHeSlides()
        {
            Assert.That(SlideModel.Refusal(0f), Is.EqualTo(0f));
            Assert.That(SlideModel.Refusal(SlideModel.Foothold), Is.EqualTo(1f));
            Assert.That(SlideModel.Refusal(SlideModel.Foothold * 0.75f), Is.EqualTo(1f), "he would walk up, slide back and walk up again");
        }

        /// <summary>The end of the slide is no fall: at its fastest it is the speed of a drop well under the 6 m that hurt.</summary>
        [Test]
        public void SteeperIsFasterAndTheEndNeverHurts()
        {
            Assert.That(SlideModel.TopSpeed(0f), Is.GreaterThan(1.5f), "he would stand on a flat crest");
            Assert.That(SlideModel.TopSpeed(1f), Is.GreaterThan(SlideModel.TopSpeed(0.4f)));
            var drop = SlideModel.TopSpeed(1f) * SlideModel.TopSpeed(1f) / (2f * 22f);
            Assert.That(DamageRules.FallDamage(drop), Is.EqualTo(0));
            Assert.That(DamageRules.FallDamage(14f - SlideModel.Eased), Is.EqualTo(0), "off the shoulder of a root");
            Assert.That(DamageRules.FallDamage(45f - SlideModel.Eased), Is.GreaterThan(0), "off the crown");
        }
    }
}
