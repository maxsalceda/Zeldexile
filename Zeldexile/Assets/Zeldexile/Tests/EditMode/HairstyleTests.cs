using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The hairstyles a hero may wear, and how a journey remembers the one that was chosen.</summary>
    public sealed class HairstyleTests
    {
        [Test]
        public void EveryHeroHasAtLeastTheOneOfTheStartAndNoTwoShareAnId()
        {
            foreach (var hero in Heroes.All)
            {
                var ids = Hairstyles.Of(hero).Select(s => s.Id).ToArray();
                Assert.That(ids, Is.Not.Empty, hero.Name);
                Assert.That(ids, Is.Unique, hero.Name);
                Assert.That(Hairstyles.Of(hero).First().File, Is.Null, hero.Name + ": the first is the one the body came with.");
            }

            // These ids are in saved journeys.
            Assert.That(Hairstyles.Of(Heroes.Anahi).Select(s => s.Id), Is.EqualTo(new[] { "rabo", "solto" }));
            Assert.That(Hairstyles.HasChoice(Heroes.Anahi), Is.True);
            Assert.That(Hairstyles.HasChoice(Heroes.Kaya), Is.False);
        }

        [Test]
        public void WhatIsNotTheirsIsTheHairOfTheStart()
        {
            Assert.That(Hairstyles.Find(Heroes.Anahi, "solto"), Is.SameAs(Hairstyles.Loose));
            foreach (var id in new[] { null, "", "curto", "moicano" }) Assert.That(Hairstyles.Find(Heroes.Anahi, id), Is.SameAs(Hairstyles.Tail), id);
            Assert.That(Hairstyles.Find(Heroes.Kaya, "solto").Hero, Is.SameAs(Heroes.Kaya));
        }

        [Test]
        public void AJourneyFromBeforeTheChoiceHasNone()
        {
            var json = JsonUtility.ToJson(new JourneyData { region = "vale_inicial", hero = new SavedHero { body = "anahi", solares = 137 } });
            var old = JsonUtility.FromJson<JourneyData>(json.Replace("\"hair\":\"\",", ""));
            Assert.That(old.hero.solares, Is.EqualTo(137));
            Assert.That(Hairstyles.Find(Heroes.Find(old.hero.body), old.hero.hair), Is.SameAs(Hairstyles.Tail));

            old.hero.hair = Hairstyles.Loose.Id;
            var back = JsonUtility.FromJson<JourneyData>(JsonUtility.ToJson(old));
            Assert.That(Hairstyles.Find(Heroes.Find(back.hero.body), back.hero.hair), Is.SameAs(Hairstyles.Loose));
        }
    }
}
