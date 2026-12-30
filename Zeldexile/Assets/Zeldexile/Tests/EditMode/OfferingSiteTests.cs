using NUnit.Framework;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>The offering at the crossroads: where the owner put it, by night only, its candles lit one by one.</summary>
    public sealed class OfferingSiteTests
    {
        [Test]
        public void ItIsWhereTheOwnerWroteIt()
        {
            var place = OfferingSite.Place;
            Assert.That((place.X, place.Y, place.Z, place.H), Is.EqualTo((-130.89f, -273.58f, (float?)106.22f, (float?)5.4f)));
        }

        [TestCase(12f, false)]
        [TestCase(17.9f, false)]
        [TestCase(18.5f, true)]
        [TestCase(0f, true)]
        [TestCase(5.5f, true)]
        [TestCase(6.1f, false)]
        public void ItBelongsToTheNight(float hour, bool there)
        {
            // The sun rises at six and sets at eighteen.
            var height = (float)System.Math.Sin((hour - 6f) / 24f * 2f * System.Math.PI);
            Assert.That(OfferingSite.IsNight(height), Is.EqualTo(there));
        }

        [Test]
        public void TheCandlesAreLitOneByOneAndAllEndUpBurning()
        {
            Assert.That(OfferingSite.Burning(0, 0f), Is.Zero);
            Assert.That(OfferingSite.Burning(0, 0.5f), Is.GreaterThan(OfferingSite.Burning(1, 0.5f)));
            for (var i = 0; i < 8; i++) Assert.That(OfferingSite.Burning(i, OfferingSite.AllLit(8)), Is.EqualTo(1f).Within(0.0001f));
        }
    }
}
