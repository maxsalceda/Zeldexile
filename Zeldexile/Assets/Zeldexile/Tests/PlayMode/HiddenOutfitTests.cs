using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>The hidden pieces standing in the valley: where they lie, the petals around them, the one of the night, and the finding.</summary>
    public sealed class HiddenOutfitTests
    {
        private RegionWorld _world;
        private HiddenOutfit _all;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            yield return null;
            for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            _world = RegionWorld.Current;
            _all = HiddenOutfit.Current;
            Assert.That(_all, Is.Not.Null, "Nothing is hidden in the valley.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheFivePiecesLieWhereTheyWereHidden()
        {
            Assert.That(_all.Pieces.Count, Is.EqualTo(5));
            var lake = _world.Origin.y;
            foreach (var piece in _all.Pieces)
            {
                var at = piece.transform.position - _world.Origin;
                Assert.That(new Vector2(at.x - piece.Site.U, at.z - piece.Site.V).magnitude, Is.LessThan(3f), piece.name + " strayed");
                Assert.That(piece.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh != null && f.sharedMesh.vertexCount > 100), piece.name + " has no body");
                Assert.That(piece.GetComponentInChildren<LootBeam>(), Is.Null, piece.name + " gives itself away");
            }
            float Height(string id) => _all.Pieces.First(p => p.Site.Id == id).transform.position.y - lake;
            Assert.That(Height(HiddenSites.OnGuardian), Is.InRange(-4f, -1f), "the statue's head is under water");
            Assert.That(Height(HiddenSites.InHand), Is.InRange(1f, 3.5f), "the palm is over the water");
            Assert.That(Height(HiddenSites.UnderBridge), Is.InRange(0.2f, 3f), "on the bank, over the river and under the deck");
            Assert.That(Height(HiddenSites.OnRock), Is.InRange(35f, 38f), "on top of the rock");
            Assert.That(_all.Lying, Is.GreaterThan(110));
            Assert.That(_all.Afloat, Is.GreaterThan(50));
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheOneOfTheAltarIsOnlyThereByNight()
        {
            var piece = _all.Pieces.First(p => p.Site.Id == HiddenSites.OnAltar);
            var sky = AtmosphereController.Current;
            sky.Set(12f, WeatherKind.Clear);
            for (var t = 0f; t < 2.5f; t += Time.deltaTime) yield return null;
            Assert.That(piece.Here, Is.False);
            Assert.That(Interactable.Nearest(piece.transform.position + Vector3.forward * 0.3f), Is.Not.SameAs(piece));
            piece.Interact(_world.Player);
            Assert.That(_all.Found, Is.Empty, "taken by day");
            sky.Set(22f, WeatherKind.Clear);
            for (var t = 0f; t < 2.5f; t += Time.deltaTime) yield return null;
            Assert.That(piece.Here);
            Assert.That(Interactable.Nearest(piece.transform.position), Is.SameAs(piece));
        }

        [UnityTest]
        public IEnumerator APieceIsFoundOnceAndTheJourneyKnows()
        {
            var hero = _world.Player;
            ArmorPiece[] Mine() => hero.Wardrobe.Concat(Armor.Slots.Select(hero.Worn)).Where(p => p != null && p.Set == ArmorCatalog.CoralTree).ToArray();
            Assert.That(Mine(), Is.Empty);
            var boots = _all.Pieces.First(p => p.Site.Id == HiddenSites.OnRock);
            boots.Interact(hero);
            boots.Interact(hero);
            yield return null;
            Assert.That(Mine().Select(p => p.Slot), Is.EqualTo(new[] { ArmorSlot.Feet }));
            var journey = _world.Journey.Collect();
            Assert.That(journey.hidden, Is.EqualTo(new[] { HiddenSites.OnRock }));
            Assert.That(journey.drops.Any(d => d.armor.set == "corticeira"), Is.False, "a hidden piece was saved as something dropped");

            _all.Restore(new System.Collections.Generic.List<string> { HiddenSites.OnRock, HiddenSites.OnGuardian });
            yield return null;
            Assert.That(_all.Pieces.Select(p => p.Site.Id), Is.EquivalentTo(new[] { HiddenSites.OnAltar, HiddenSites.InHand, HiddenSites.UnderBridge }));
        }
    }
}
