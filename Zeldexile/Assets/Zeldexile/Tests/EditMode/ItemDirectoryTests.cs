using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The names the console gives items by: one for each, all of them working, and easy to guess.</summary>
    public sealed class ItemDirectoryTests
    {
        [TearDown]
        public void BackToTheFirstHero() => Heroes.Reset();

        [Test]
        public void EveryItemHasOneNameOfItsOwn()
        {
            Assert.That(ItemDirectory.All.Select(e => e.Drop), Is.Unique);
            foreach (var entry in ItemDirectory.All)
            {
                Assert.That(entry.Drop, Does.Match("^[a-z0-9_]+$"));
                Assert.That(ItemDirectory.Find(entry.Drop), Is.SameAs(entry), entry.Drop);
                if (entry.OtherDrop != null) Assert.That(ItemDirectory.Find(entry.OtherDrop), Is.SameAs(entry), entry.OtherDrop);
                foreach (var hero in Heroes.All)
                    if (entry.Only == null || entry.Only == hero) Assert.That(ItemDirectory.Find(entry.NameFor(hero)), Is.SameAs(entry), entry.NameFor(hero));
            }
        }

        [Test]
        public void NothingOfTheCataloguesIsMissing()
        {
            var made = ItemDirectory.All.Where(e => e.Kind == ItemKind.Gear).Select(e => e.Make()).ToList();
            foreach (var weapon in WeaponCatalog.All) Assert.That(made.Count(i => i.Weapon?.Definition == weapon && i.Weapon.Traits == null), Is.EqualTo(1), weapon.Id);
            foreach (var set in ArmorCatalog.All)
                foreach (var slot in ArmorCatalog.SlotsOf(set))
                    Assert.That(made.Count(i => i.Armor?.Set == set && i.Armor.Slot == slot && i.Armor.Traits == null), Is.EqualTo(1), set.Id + slot);
            foreach (var flask in FlaskCatalog.All) Assert.That(made.Count(i => i.Flask?.Definition == flask && i.Flask.Traits == null), Is.EqualTo(1), flask.Id);
            foreach (var unique in Uniques.All) Assert.That(made.Count(i => i.Traits?.Unique == unique), Is.EqualTo(1), unique.Id);
            foreach (var goods in MaterialCatalog.All) Assert.That(ItemDirectory.All.Count(e => e.Goods == goods), Is.EqualTo(1), goods.Id);
        }

        [Test]
        public void ItAnswersToWhatSomeoneWouldType()
        {
            Assert.That(ItemDirectory.Find("Machado de lenhador").Drop, Is.EqualTo("machado_lenhador"));
            Assert.That(ItemDirectory.Find("maçã silvestre").Drop, Is.EqualTo("maca_silvestre"));
            Assert.That(ItemDirectory.Find("espada_1").Drop, Is.EqualTo("espada"));
            Assert.That(ItemDirectory.Find("saia_corticeira"), Is.SameAs(ItemDirectory.Find("casaca_corticeira")));
            var jumpsuit = ItemDirectory.Find("macacao_arara_azul_anahi");
            Assert.That(jumpsuit.Only, Is.SameAs(Heroes.Anahi));
            Assert.That(ItemDirectory.Find("macacao arara azul"), Is.SameAs(jumpsuit));
            Assert.That(ItemDirectory.Find("camisa_velha_anahi").Drop, Is.EqualTo("camisa_velha"));
            Assert.That(ItemDirectory.Find("corpete_jacaranda_anahi"), Is.SameAs(ItemDirectory.Find("gibao_jacaranda")));
            Assert.That(ItemDirectory.Find("nada_disso"), Is.Null);
            Assert.That(ItemDirectory.Near("espda")[0].Drop, Is.EqualTo("espada"));
            Assert.That(ItemDirectory.Near("luvas").Count, Is.EqualTo(6));
            Assert.That(ItemDirectory.Near("xyzxyzxyz"), Is.Empty);
        }

        [Test]
        public void EachCallMakesAnotherOne()
        {
            var entry = ItemDirectory.Find("espada");
            Assert.That(entry.Make().Weapon, Is.Not.SameAs(entry.Make().Weapon));
        }
    }
}
