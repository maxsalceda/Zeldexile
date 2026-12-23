using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    public sealed class AndiraTests
    {
        [Test]
        public void TheyAreOutOnlyInTheDark()
        {
            foreach (var haunt in AndiraSites.Of("vale_inicial"))
            {
                Assert.That(AndiraSites.IsOut(haunt, new GameClock(12)), Is.EqualTo(haunt.Cave), haunt.Id);
                Assert.That(AndiraSites.IsOut(haunt, new GameClock(17.9)), Is.EqualTo(haunt.Cave), haunt.Id);
                Assert.That(AndiraSites.IsOut(haunt, new GameClock(18.1)), Is.True, haunt.Id);
                Assert.That(AndiraSites.IsOut(haunt, new GameClock(26)), Is.True, haunt.Id);
            }
        }

        [Test]
        public void TheNightKeepsItsNumberPastMidnight()
        {
            var evening = AndiraSites.NightOf(new GameClock(24 + 19));
            Assert.That(AndiraSites.NightOf(new GameClock(48 + 4)), Is.EqualTo(evening));
            Assert.That(AndiraSites.NightOf(new GameClock(48 + 19)), Is.EqualTo(evening + 1));
        }

        [Test]
        public void AShieldOfAnyTierStopsAWaveAndAnyBlowKillsOne()
        {
            Assert.That(AndiraSites.Life, Is.EqualTo(1));
            Assert.That(AndiraSites.Bite, Is.LessThan(10), "the pot lid guards 10");
            Assert.That(AndiraSites.WaveSize * AndiraSites.Bite, Is.LessThan(40), "one whole wave does not kill the first hero");
        }

        [Test]
        public void SwarmsHaveTheirOwnNamesAndSizes()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var haunt in AndiraSites.Of("vale_inicial"))
            {
                Assert.That(seen.Add(haunt.Id), haunt.Id);
                Assert.That(haunt.Count, Is.GreaterThan(AndiraSites.WaveSize));
            }
        }
    }
}
