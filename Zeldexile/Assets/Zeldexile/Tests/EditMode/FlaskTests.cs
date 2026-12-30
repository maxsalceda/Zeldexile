using System;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>Flasks as items: every kind, its modifiers, and what they do to that flask alone.</summary>
    public sealed class FlaskTests
    {
        private static FlaskItem With(FlaskDefinition kind, params StatModifier[] gives) =>
            new FlaskItem(kind) { Traits = new ItemTraits(ItemRarity.Magic, "", gives) };

        [Test]
        public void EveryKindIsAChoice()
        {
            Assert.That(FlaskCatalog.All.Select(f => f.Id), Is.Unique);
            Assert.That(FlaskCatalog.All.Select(f => f.Name), Is.Unique);
            foreach (var one in FlaskCatalog.All)
            {
                Assert.That(FlaskCatalog.Find(one.Id), Is.SameAs(one));
                Assert.That(one.Life + one.Mana, Is.GreaterThan(0f), one.Id);
                Assert.That((one.Seconds > 0f, one.Sips > 0, one.Note.Length > 0), Is.EqualTo((true, true, true)), one.Id);
                // No kind is better than another in everything.
                foreach (var other in FlaskCatalog.All)
                    if (other != one)
                        Assert.That(one.Life >= other.Life && one.Mana >= other.Mana && one.Seconds <= other.Seconds && one.Sips >= other.Sips, Is.False, $"{one.Id} beats {other.Id} in everything.");
            }
        }

        [Test]
        public void OneCreatureFillsTheSamePartOfAnyFlask()
        {
            foreach (var one in FlaskCatalog.All)
            {
                var flask = new FlaskItem(one);
                Assert.That(flask.KillGain / flask.Sips, Is.EqualTo(FlaskItem.KillPart).Within(0.001f), one.Id);
            }
        }

        [Test]
        public void ModifiersChangeTheFlaskThatCarriesThem()
        {
            var plain = new FlaskItem(FlaskCatalog.Life);
            var rich = With(FlaskCatalog.Life, new StatModifier(StatId.FlaskAmount, 50f), new StatModifier(StatId.FlaskSpeed, 100f), new StatModifier(StatId.FlaskSips, 1f), new StatModifier(StatId.FlaskKillCharge, 100f));
            Assert.That(rich.LifeShare, Is.EqualTo(plain.LifeShare * 1.5f).Within(0.001f));
            Assert.That(rich.Seconds, Is.EqualTo(plain.Seconds * 0.5f).Within(0.001f));
            Assert.That(rich.Sips, Is.EqualTo(plain.Sips + 1));
            Assert.That(rich.KillGain, Is.EqualTo(plain.KillGain * 2f).Within(0.001f));

            // The spring fills it by itself, but never over the top.
            var spring = With(FlaskCatalog.Life, new StatModifier(StatId.FlaskSpring, 50f));
            spring.Set(0f);
            for (var i = 0; i < 60; i++) spring.Tick(1f);
            Assert.That(spring.Stored, Is.EqualTo(0.5f).Within(0.01f));
            for (var i = 0; i < 1000; i++) spring.Tick(1f);
            Assert.That(spring.Stored, Is.EqualTo(spring.Sips));

            // Haste and guard outlive the sip for a moment.
            var haste = With(FlaskCatalog.Find("cabaca_mel"), new StatModifier(StatId.FlaskHaste, 10f));
            Assert.That(haste.Lingers, Is.False);
            haste.Use();
            haste.Tick(1f);
            Assert.That((haste.Active, haste.Lingers), Is.EqualTo((false, true)));
            haste.Tick(FlaskItem.LingerSeconds);
            Assert.That(haste.Lingers, Is.False);
            haste.Use();
            haste.Stop();
            Assert.That((haste.Active, haste.Lingers), Is.EqualTo((false, false)), "Nothing goes on from inside the bag.");
        }

        [Test]
        public void FlasksRiseLikeAnyItemWithModifiersOfTheirOwn()
        {
            var dice = new Random(6);
            var seen = new System.Collections.Generic.HashSet<StatId>();
            for (var i = 0; i < 400; i++)
            {
                var flask = new FlaskItem(FlaskCatalog.All[i % FlaskCatalog.All.Count], i % 4);
                Assert.That(ItemForge.Raise(flask, ItemRarity.Magic, dice, ItemCraft.PowerOf(flask)), Is.True);
                Assert.That(flask.Traits.Rolled.Count, Is.InRange(1, 2));
                Assert.That(ItemForge.Raise(flask, ItemRarity.Rare, dice, ItemCraft.PowerOf(flask)), Is.True);
                Assert.That(flask.Traits.Rolled.Count, Is.InRange(ItemForge.FewestInRare, 6));
                Assert.That(ItemForge.Raise(flask, ItemRarity.Rare, dice, 3), Is.False);
                Assert.That(flask.Full, Is.True, "A full flask that grew stays full.");
                foreach (var m in flask.Traits.Rolled)
                {
                    seen.Add(m.Stat);
                    Assert.That(m.Stat.ToString(), Does.StartWith("Flask"), "What a flask rolls is about the flask.");
                    Assert.That(StatBlock.Describe(m.Stat, m.Value), Does.Not.StartWith(m.Stat.ToString()));
                }
            }

            Assert.That(seen.Count, Is.EqualTo(7));
            for (var i = 0; i < 400; i++)
            {
                var sword = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 3));
                ItemForge.Raise(sword, ItemRarity.Rare, dice, 3);
                Assert.That(sword.Traits.Rolled.Any(m => seen.Contains(m.Stat)), Is.False, "No other item rolls them.");
            }
        }

        [Test]
        public void NamesAgreeWithTheFlask()
        {
            string Named(string id) => With(FlaskCatalog.Find(id), new StatModifier(StatId.FlaskKillCharge, 20f), new StatModifier(StatId.FlaskAmount, 10f)).Name;
            Assert.That(Named("frasco_vida"), Is.EqualTo("Frasco de vida farto da Benzedeira"));
            Assert.That(Named("cabaca_mel"), Is.EqualTo("Cabaça de mel farta da Benzedeira"));
            Assert.That(Named("garrafada_raizes"), Is.EqualTo("Garrafada de raízes farta da Benzedeira"));
        }

        [Test]
        public void FlasksAreSaved()
        {
            var dice = new Random(2);
            foreach (var one in FlaskCatalog.All)
            {
                var flask = new FlaskItem(one, 2);
                ItemForge.Raise(flask, ItemRarity.Magic, dice, 2);
                flask.Set(1.25f);
                var back = SavedFlask.Of(flask).Back();
                Assert.That((back.Definition, back.Level, back.Name, back.Rarity), Is.EqualTo((flask.Definition, flask.Level, flask.Name, flask.Rarity)));
                Assert.That(back.Stored, Is.EqualTo(1.25f));
                Assert.That(back.Traits.Rolled, Is.EqualTo(flask.Traits.Rolled));
            }

            var saci = SavedFlask.Of(Uniques.Find("garrafa_do_saci").Forge().Flask).Back();
            Assert.That((saci.Name, saci.WorthAnytime), Is.EqualTo(("Garrafa do Saci", true)));
            Assert.That(new SavedFlask { id = "frasco_que_nao_existe" }.Back(), Is.Null);
            Assert.That(new SavedFlask().Back(), Is.Null, "Nothing is saved in the drop of another thing.");
        }
    }
}
