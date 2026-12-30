using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The Traje da Corticeira hidden in the valley: one place for each piece, remembered by the journey.</summary>
    public sealed class HiddenSitesTests
    {
        [Test]
        public void EveryPieceOfTheSetHasItsOwnPlace()
        {
            var sites = HiddenSites.Of("vale_inicial");
            Assert.That(sites.Select(s => s.Slot), Is.EquivalentTo(Armor.Slots));
            Assert.That(sites.Select(s => s.Id).Distinct().Count(), Is.EqualTo(sites.Count));
            foreach (var site in sites) Assert.That(ArmorCatalog.Find(site.Set), Is.SameAs(ArmorCatalog.CoralTree), site.Id);
            Assert.That(sites.Where(s => s.ByNight).Select(s => s.Id), Is.EqualTo(new[] { HiddenSites.OnAltar }));
            Assert.That(HiddenSites.Of("outra"), Is.Empty);
        }

        /// <summary>These names are in the journeys of the players: changing one hides the piece again.</summary>
        [Test]
        public void TheirNamesNeverChange()
        {
            Assert.That(HiddenSites.Of("vale_inicial").Select(s => s.Id),
                Is.EqualTo(new[] { "corticeira/cabeca", "corticeira/tronco", "corticeira/maos", "corticeira/pernas", "corticeira/pes" }));
        }

        [Test]
        public void AJourneyRemembersWhatWasFoundAndAnOldOneFoundNothing()
        {
            var journey = new JourneyData();
            journey.hidden.Add(HiddenSites.OnRock);
            Assert.That(JsonUtility.FromJson<JourneyData>(JsonUtility.ToJson(journey)).hidden, Is.EqualTo(new[] { HiddenSites.OnRock }));
            Assert.That(JsonUtility.FromJson<JourneyData>("{\"version\":1}").hidden, Is.Empty);
        }
    }
}
