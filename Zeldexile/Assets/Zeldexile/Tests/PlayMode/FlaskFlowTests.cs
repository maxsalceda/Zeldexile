using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Tests
{
    /// <summary>The two places of the belt: any flask in any of them, or none; the bag, the ground and the journey.</summary>
    public sealed class FlaskFlowTests
    {
        private GameObject _root;
        private PlayerCharacter _hero;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Herói em teste");
            _root.AddComponent<Health>();
            _hero = _root.AddComponent<PlayerCharacter>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            foreach (var left in Object.FindObjectsByType<FlaskPickup>()) Object.DestroyImmediate(left.gameObject);
        }

        [Test]
        public void TheHeroStartsWithLifeAndMana()
        {
            Assert.That((_hero.Belt(0).Definition, _hero.Belt(1).Definition), Is.EqualTo((FlaskCatalog.Life, FlaskCatalog.Mana)));
            Assert.That(_hero.Flasks, Is.Empty);
        }

        [Test]
        public void BothPlacesMayBeEmptyAndThenTheKeysDoNothing()
        {
            FlaskItem life = _hero.Belt(0), mana = _hero.Belt(1);
            _hero.Health.TakeDamage(20f, Element.None, true);
            _hero.Mana.Spend(20f);
            _hero.Loosen(0);
            _hero.Loosen(1);
            Assert.That((_hero.Belt(0), _hero.Belt(1)), Is.EqualTo(((FlaskItem)null, (FlaskItem)null)));
            Assert.That(_hero.Flasks, Is.EquivalentTo(new[] { life, mana }));
            Assert.That(_hero.Drink(0) || _hero.Drink(1), Is.False);
            Assert.DoesNotThrow(() =>
            {
                _hero.GainFlasks();
                _hero.RefillFlasks();
                _hero.Recalculate();
                _hero.Loosen(0);
            });
            _hero.Fasten(life, 1);
            Assert.That(_hero.Drink(1), Is.True, "Any flask in any place.");
        }

        [Test]
        public void FlasksTradePlacesAndTheOldOneGoesToTheBag()
        {
            FlaskItem life = _hero.Belt(0), mana = _hero.Belt(1), honey = new FlaskItem(FlaskCatalog.Find("cabaca_mel"));
            _hero.GiveFlask(honey);
            Assert.That(_hero.Flasks, Is.EqualTo(new[] { honey }), "Nothing found takes the place of what is in use.");
            _hero.Fasten(honey, 0);
            Assert.That((_hero.Belt(0), _hero.Flasks.Single()), Is.EqualTo((honey, life)));
            _hero.Fasten(honey, 1);
            Assert.That((_hero.Belt(0), _hero.Belt(1), _hero.Flasks.Single()), Is.EqualTo((mana, honey, life)));
            _hero.Fasten(honey, 1);
            Assert.That(_hero.Belt(1), Is.SameAs(honey));
            _hero.Loosen(0);
            _hero.Fasten(honey, 0);
            Assert.That((_hero.Belt(0), _hero.Belt(1)), Is.EqualTo((honey, (FlaskItem)null)));
            var stranger = new FlaskItem(FlaskCatalog.Mana);
            _hero.Fasten(stranger, 1);
            Assert.That(_hero.Belt(1), Is.Null, "Only what he carries.");
            _hero.GiveFlask(stranger);
            Assert.That(_hero.Belt(1), Is.SameAs(stranger), "What is found goes to an empty place.");
        }

        [Test]
        public void OnlyTheFlasksInUseFill()
        {
            var spare = new FlaskItem(FlaskCatalog.Life);
            spare.Set(0f);
            _hero.GiveFlask(spare);
            _hero.Belt(0).Set(0f);
            _hero.GainFlasks();
            Assert.That((_hero.Belt(0).Stored, spare.Stored), Is.EqualTo((0.5f, 0f)));
            _hero.RefillFlasks();
            Assert.That((_hero.Belt(0).Full, spare.Stored), Is.EqualTo((true, 0f)));
        }

        [Test]
        public void AFlaskLeftOnTheGroundIsTheSameOneWhenTaken()
        {
            var flask = _hero.Belt(0);
            flask.Set(1f);
            Assert.That(_hero.DiscardFlask(flask), Is.True);
            Assert.That((_hero.Belt(0), _hero.Flasks.Count), Is.EqualTo(((FlaskItem)null, 0)));
            var pickup = FlaskPickup.Spawn(flask, Vector3.zero);
            Assert.That(pickup.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(100));
            pickup.Interact(_hero);
            Assert.That((_hero.Belt(0), flask.Stored, pickup.Taken), Is.EqualTo((flask, 1f, true)));
        }

        [Test]
        public void TheBottleOfTheSaciIsWorthASipEvenWithManaWhole()
        {
            var saci = Uniques.Find("garrafa_do_saci").Forge().Flask;
            _hero.GiveFlask(saci);
            Assert.That(_hero.UniquesFound, Does.Contain("garrafa_do_saci"));
            _hero.Fasten(saci, 1);
            Assert.That(_hero.Mana.IsFull, Is.True);
            Assert.That(_hero.Drink(1), Is.True, "Its rush is worth a sip by itself.");
            Assert.That(saci.Lingers, Is.True);
            Assert.That(_hero.Drink(0), Is.False, "A plain flask with nothing to give back stays closed.");
            Assert.That(_hero.Raise(saci), Is.False);
        }

        [Test]
        public void EveryFlaskHasItsModel()
        {
            foreach (var kind in FlaskCatalog.All)
            {
                var bounds = FlaskArt.For(new FlaskItem(kind)).bounds;
                Assert.That(bounds.min.z, Is.EqualTo(0f).Within(0.002f), kind.Id + " does not stand on the ground.");
                Assert.That(bounds.size.z, Is.InRange(0.18f, 0.27f), kind.Id);
            }
            Assert.That(FlaskArt.For(Uniques.Find("garrafa_do_saci").Forge().Flask), Is.Not.SameAs(FlaskArt.For(new FlaskItem(FlaskCatalog.Mana))));
        }

        [Test]
        public void TheJourneyKeepsFlasksAndEmptyPlaces()
        {
            var honey = new FlaskItem(FlaskCatalog.Find("cabaca_mel"), 1);
            ItemForge.Raise(honey, ItemRarity.Rare, new System.Random(4), 1);
            honey.Set(2.5f);
            _hero.GiveFlask(honey);
            _hero.Fasten(honey, 1);
            _hero.Loosen(0);
            var saved = new SavedHero();
            _hero.Save(saved);
            var text = JsonUtility.ToJson(saved);
            _hero.Fasten(_hero.Flasks[0], 0);
            _hero.Restore(JsonUtility.FromJson<SavedHero>(text));
            Assert.That(_hero.Belt(0), Is.Null, "An empty place stays empty.");
            Assert.That((_hero.Belt(1).Name, _hero.Belt(1).Stored), Is.EqualTo((honey.Name, 2.5f)));
            Assert.That(_hero.Flasks.Select(f => f.Definition), Is.EquivalentTo(new[] { FlaskCatalog.Life, FlaskCatalog.Mana }));

            // A journey from before flasks were items.
            var old = System.Text.RegularExpressions.Regex.Replace(text, "\"flasks\":\\[.*?\\],\"leftFlask\":-?\\d+,\"rightFlask\":-?\\d+,", "");
            Assert.That(old, Does.Not.Contain("cabaca_mel"));
            old = old.Replace("\"lifeFlask\":-1.0", "\"lifeFlask\":2.5").Replace("\"manaFlask\":-1.0", "\"manaFlask\":0.0");
            _hero.Restore(JsonUtility.FromJson<SavedHero>(old));
            Assert.That((_hero.Belt(0).Definition, _hero.Belt(0).Stored), Is.EqualTo((FlaskCatalog.Life, 2.5f)));
            Assert.That((_hero.Belt(1).Definition, _hero.Belt(1).Stored), Is.EqualTo((FlaskCatalog.Mana, 0f)));
            Assert.That(_hero.Flasks, Is.Empty);
        }
    }
}
