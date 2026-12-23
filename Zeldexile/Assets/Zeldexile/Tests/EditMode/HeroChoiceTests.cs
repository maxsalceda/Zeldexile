using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>Who may be played, who is being played, and whose a saved journey is.</summary>
    public sealed class HeroChoiceTests
    {
        [SetUp, TearDown]
        public void FirstHero() => Heroes.Reset();

        private static JourneyData Again(JourneyData journey) => JsonUtility.FromJson<JourneyData>(JsonUtility.ToJson(journey));

        [Test]
        public void TheIdsNeverChange()
        {
            // They are written in the players' journeys and are the names of the models' files.
            Assert.That(Heroes.All.Select(h => h.Id), Is.EqualTo(new[] { "kaya", "anahi" }));
            Assert.That(Heroes.All.Select(h => h.Name), Is.EqualTo(new[] { "Kaya", "Anahí" }));
            Assert.That(Heroes.All.Select(h => h.Feminine), Is.EqualTo(new[] { false, true }));
            foreach (var hero in Heroes.All) Assert.That(hero.About, Is.Not.Empty, hero.Id + " has nothing to say on the choice page");
        }

        [Test]
        public void AnUnknownHeroIsKaya()
        {
            foreach (var hero in Heroes.All)
            {
                Assert.That(Heroes.Find(hero.Id), Is.SameAs(hero));
                Assert.That(Heroes.Find(hero.Id.ToUpperInvariant()), Is.SameAs(hero));
                Assert.That(Heroes.Has(hero.Id), Is.True);
            }

            foreach (var nobody in new[] { null, "", " ", "heroi_meshy", "Anahí" })
            {
                Assert.That(Heroes.Find(nobody), Is.SameAs(Heroes.Kaya), $"\"{nobody}\"");
                Assert.That(Heroes.Has(nobody), Is.False, $"\"{nobody}\"");
            }
        }

        [Test]
        public void PickingLastsUntilTheReset()
        {
            Assert.That(Heroes.Current, Is.SameAs(Heroes.Kaya));
            Heroes.Pick("anahi");
            Assert.That(Heroes.Current, Is.SameAs(Heroes.Anahi));
            Heroes.Pick("anahi");
            Assert.That(Heroes.Current, Is.SameAs(Heroes.Anahi));
            Heroes.Pick(null);
            Assert.That(Heroes.Current, Is.SameAs(Heroes.Kaya), "nobody was picked and somebody else stayed");
            Heroes.Pick("anahi");
            Heroes.Reset();
            Assert.That(Heroes.Current, Is.SameAs(Heroes.Kaya));
        }

        [Test]
        public void AJourneyFromBeforeTheChoiceIsKayas()
        {
            var json = JsonUtility.ToJson(new JourneyData { region = "vale_inicial", hero = new SavedHero { solares = 137 } });
            Assert.That(json, Does.Contain("\"body\":\"kaya\","));
            var old = JsonUtility.FromJson<JourneyData>(json.Replace("\"body\":\"kaya\",", ""));
            Assert.That(old.version, Is.EqualTo(JourneyData.CurrentVersion), "the new field made old journeys unreadable");
            Assert.That(old.hero.solares, Is.EqualTo(137));
            Assert.That(old.hero.body, Is.EqualTo("kaya"));
            Assert.That(Heroes.Find(old.hero.body), Is.SameAs(Heroes.Kaya));
        }

        [Test]
        public void TheHeroOfAJourneyComesBack()
        {
            Assert.That(JourneyData.CurrentVersion, Is.EqualTo(1), "a hero in the journey is no reason for a new version: older games would refuse it");
            foreach (var hero in Heroes.All)
            {
                Heroes.Pick(hero.Id);
                var journey = new JourneyData { region = "vale_inicial" };
                journey.hero.body = Heroes.Current.Id;
                Heroes.Reset();
                var back = Again(journey);
                Heroes.Pick(back.hero.body);
                Assert.That(Heroes.Current, Is.SameAs(hero));
            }
        }
    }
}
