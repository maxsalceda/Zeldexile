using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;

namespace Zeldexile.Tests
{
    /// <summary>The scarecrows of the fields: what each one wears, when another takes its place and when it lets go of moon rust.</summary>
    public sealed class ScarecrowTests
    {
        [Test]
        public void ASeedAlwaysMakesTheSameScarecrow()
        {
            for (var seed = 1; seed < 400; seed++)
            {
                ScarecrowLook a = ScarecrowLook.Of(seed), b = ScarecrowLook.Of(seed);
                Assert.That((a.Head, a.Hat, a.Clothes, a.Arms, a.Mouth, a.Eyes, a.Nose, a.Main, a.Second, a.Trim, a.Extras, a.Size, a.Lean),
                    Is.EqualTo((b.Head, b.Hat, b.Clothes, b.Arms, b.Mouth, b.Eyes, b.Nose, b.Main, b.Second, b.Trim, b.Extras, b.Size, b.Lean)));
                Assert.That(new[] { a.Main, a.Second, a.Trim }.Distinct().Count(), Is.EqualTo(3), "Its colours must not repeat.");
                Assert.That(a.Size, Is.InRange(0.93f, 1.07f));
                Assert.That(Math.Abs(a.Lean), Is.LessThan(5f));
            }
        }

        [Test]
        public void EveryKindOfPartTurnsUp()
        {
            var looks = Enumerable.Range(1, 3000).Select(ScarecrowLook.Of).ToArray();
            foreach (ScarecrowHead one in Enum.GetValues(typeof(ScarecrowHead))) Assert.That(looks.Any(l => l.Head == one), $"never {one}");
            foreach (ScarecrowHat one in Enum.GetValues(typeof(ScarecrowHat))) Assert.That(looks.Any(l => l.Hat == one), $"never {one}");
            foreach (ScarecrowClothes one in Enum.GetValues(typeof(ScarecrowClothes))) Assert.That(looks.Any(l => l.Clothes == one), $"never {one}");
            foreach (ScarecrowArms one in Enum.GetValues(typeof(ScarecrowArms))) Assert.That(looks.Any(l => l.Arms == one), $"never {one}");
            foreach (ScarecrowMouth one in Enum.GetValues(typeof(ScarecrowMouth))) Assert.That(looks.Any(l => l.Mouth == one), $"never {one}");
        }

        [Test]
        public void TheNextOneIsNeverLikeTheLast()
        {
            var state = new ScarecrowState(5878724);
            var seen = new HashSet<int> { state.Seed };
            for (var i = 0; i < 300; i++)
            {
                var before = ScarecrowLook.Of(state.Seed);
                state.Fall(i * 200.0);
                state.Rise();
                Assert.That(ScarecrowLook.Of(state.Seed).Unlike(before), $"the {i + 2}nd looks like the one before");
                seen.Add(state.Seed);
            }
            Assert.That(seen.Count, Is.GreaterThan(295), "They soon come back in a circle.");
        }

        [Test]
        public void AnotherComesAfterSevenDays()
        {
            var state = new ScarecrowState(9);
            Assert.That(state.Standing);
            Assert.That(state.Due(1e6), Is.False, "One that stands needs no other.");
            state.Fall(50.0);
            Assert.That(state.Standing, Is.False);
            state.Fall(90.0);
            Assert.That(state.FelledAt, Is.EqualTo(50.0), "It cannot fall twice.");
            Assert.That(state.Due(50.0 + 7.0 * 24.0 - 0.1), Is.False);
            Assert.That(state.Due(50.0 + 7.0 * 24.0));
            state.Rise();
            Assert.That(state.Standing);
            Assert.That(state.Seed, Is.Not.EqualTo(9));
        }

        [Test]
        public void MoonRustOnlyEveryTwoPlayedHours()
        {
            var state = new ScarecrowState(9);
            Assert.That(state.Shake(100.0), Is.EqualTo(2));
            Assert.That(state.Shake(101.0), Is.Zero);
            Assert.That(state.Shake(100.0 + 7199.0), Is.Zero);
            Assert.That(state.Shake(100.0 + 7200.0), Is.EqualTo(2));
            Assert.That(state.Shake(100.0 + 7300.0), Is.Zero, "The two hours start again.");
            state.Fall(3.0);
            Assert.That(state.Shake(1e6), Is.Zero, "In pieces it gives nothing.");
            state.Rise();
            Assert.That(state.Shake(100.0 + 7400.0), Is.Zero, "Cutting it down is no way around the wait.");
        }

        [Test]
        public void OnlyABladeCuts()
        {
            Assert.That(WeaponCatalog.ForTier(WeaponClass.OneHanded, 0).Cuts, Is.False, "a dry branch");
            Assert.That(WeaponCatalog.ForTier(WeaponClass.TwoHanded, 0).Cuts, Is.False, "a log");
            Assert.That(WeaponCatalog.ForTier(WeaponClass.Spear, 0).Cuts, "the weakest lance has its point");
            for (var tier = 1; tier < 4; tier++)
            {
                Assert.That(WeaponCatalog.ForTier(WeaponClass.OneHanded, tier).Cuts);
                Assert.That(WeaponCatalog.ForTier(WeaponClass.TwoHanded, tier).Cuts);
                Assert.That(WeaponCatalog.ForTier(WeaponClass.Spear, tier).Cuts);
                Assert.That(WeaponCatalog.ForTier(WeaponClass.Bow, tier).Cuts, Is.False);
            }
        }
    }
}
