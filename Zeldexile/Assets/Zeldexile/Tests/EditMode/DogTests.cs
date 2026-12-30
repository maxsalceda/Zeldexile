using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Doing = Zeldexile.Domain.DogMind.Doing;

namespace Zeldexile.Tests
{
    /// <summary>Sereno, the dog of the camp: a day of his has everything he knows, he sleeps at night, welcomes whoever comes back,
    /// brings the stick to the feet of whoever threw it and changes posture only through the clips that do it.</summary>
    public sealed class DogTests
    {
        // As long as the clips of Tools/Cachorro/cao_gestos.py, in the order of DogMind.Doing.
        internal static readonly float[] Lengths = { 16f, 1f, 0.567f, 0.5f, 0.6f, 1.1f, 14f, 1f, 1.35f, 16f, 1.3f, 18f, 6.4f, 2.6f, 1.8f, 7.2f, 1.7f, 4.6f, 2.3f, 6f, 1.5f, 1.3f, 6f, 3f };
        private const float Dt = 1f / 30f;

        private sealed class Field : IDogGround
        {
            public IReadOnlyList<P2> Way(P2 from, P2 to) => new[] { to };
            public P2 Slide(P2 from, P2 to) => to;
        }

        private static DogMind Dog(int seed = 77) => new DogMind(Lengths, new Field(), new P2(5f, 0f), seed);

        private static void Run(DogMind dog, float seconds, float hour, P2? hero, Func<DogMind, bool> until = null)
        {
            for (var t = 0f; t < seconds && (until == null || !until(dog)); t += Dt) dog.Step(Dt, hour, hero, null);
        }

        [Test]
        public void ADayHasEverythingHeKnowsAndNoJump()
        {
            var dog = Dog();
            var hour = 5f;
            var did = new HashSet<Doing>();
            var hero = new P2(1.5f, 2.5f);
            dog.Step(Dt, hour, null, null);
            // Six days: he gives a paw about once a day, so in two of them he may well not.
            for (var k = 0; k < 30 * 60 * 24 * 6; k++)
            {
                hour = (hour + Dt / 60f) % 24f;
                P2 at = dog.At;
                float yaw = dog.Yaw;
                // The hero spends one half hour in three with him.
                dog.Step(Dt, hour, hour % 1.5f < 0.5f ? hero : (P2?)null, null);
                did.Add(dog.Now);
                Assert.That(P2.Distance(at, dog.At), Is.LessThan(DogMind.RunPace * Dt * 1.6f), $"jumps at {hour:F2} ({dog.Now})");
                Assert.That(Math.Abs(dog.Yaw - yaw - 360f * (float)Math.Round((dog.Yaw - yaw) / 360f)), Is.LessThan(360f * Dt), $"spins at {hour:F2} ({dog.Now})");
                Assert.That(dog.Time, Is.LessThanOrEqualTo(dog.Moves ? float.MaxValue : Lengths[(int)dog.Now] + 0.001f));
                Assert.That(dog.At.Length, Is.LessThan(22f), "leaves the camp");
                Assert.That(float.IsNaN(dog.At.u + dog.Yaw + dog.Speed), Is.False);
            }
            // The caress is only for whoever asks.
            Assert.That(Enum.GetValues(typeof(Doing)).Cast<Doing>().Except(did).Except(new[] { Doing.Caress }), Is.Empty);
        }

        [Test]
        public void EveryPostureIsReachedThroughItsClip()
        {
            var dog = Dog(5);
            var low = new[] { Doing.Sit, Doing.Caress, Doing.Paw };
            var hour = 6f;
            dog.Step(Dt, hour, null, null);
            var was = dog.Now;
            for (var k = 0; k < 30 * 60 * 40; k++)
            {
                hour = (hour + Dt / 60f) % 24f;
                dog.Step(Dt, hour, k % 9000 < 4000 ? new P2(0f, 3f) : (P2?)null, null);
                if (k % 2500 == 2499) dog.Pet(new P2(0f, 3f));
                var now = dog.Now;
                if (now != was && !dog.Jumped)
                {
                    if (low.Contains(now)) Assert.That(low.Contains(was) || was == Doing.SitDown, $"{was} -> {now}");
                    if (now == Doing.Lie) Assert.That(was, Is.EqualTo(Doing.LieDown));
                    if (now == Doing.Sleep) Assert.That(was, Is.EqualTo(Doing.Lie).Or.EqualTo(Doing.LieDown));
                    if (dog.Moves) Assert.That(low.Contains(was) || was == Doing.Lie || was == Doing.Sleep, Is.False, $"{was} -> {now}");
                }
                was = now;
            }
        }

        [TestCase(2f, true)]
        [TestCase(23f, true)]
        [TestCase(10f, false)]
        public void HeIsFoundAsTheHourFindsHim(float hour, bool asleep)
        {
            var dog = Dog();
            dog.Step(Dt, 14f, null, null);
            dog.Step(Dt, hour, null, null);
            Assert.That(dog.Asleep, Is.EqualTo(asleep));
            Assert.That(P2.Distance(dog.At, new P2(Encampment.Den.East, Encampment.Den.North)), Is.LessThan(0.5f));
        }

        [Test]
        public void HeLiesDownAtNightAndWakesUpInTheMorning()
        {
            var dog = Dog();
            Run(dog, 3f, 20f, null);
            var hour = 20f;
            var stretched = false;
            while (hour < 24f + 8f)
            {
                dog.Step(Dt, hour % 24f, null, null);
                stretched |= dog.Now == Doing.Wake;
                if (hour > 24.5f && hour < 29f) Assert.That(dog.Asleep, $"awake at {hour % 24f:F1}: {dog.Now}");
                hour += Dt / 60f;
            }
            Assert.That(stretched);
            Assert.That(dog.Asleep, Is.False);
        }

        [Test]
        public void HeRunsToWhoeverComesBack()
        {
            var dog = Dog();
            Run(dog, 90f, 10f, null);
            var hero = new P2(dog.At.u + 9f, dog.At.v + 2f);
            Run(dog, 12f, 10f, hero, d => d.Now == Doing.Leap);
            Assert.That(dog.Now, Is.EqualTo(Doing.Leap));
            Assert.That(P2.Distance(dog.At, hero), Is.InRange(1f, 1.7f), "greets from here");
            Assert.That(dog.Joy, Is.GreaterThan(0.8f));
        }

        [Test]
        public void TheStickComesBackToTheFeetOfWhoeverThrewIt()
        {
            for (var seed = 1; seed < 9; seed++)
            {
                var dog = Dog(seed);
                var hero = new P2(-1f, -5f);
                Run(dog, 25f, 10f, hero);
                var landing = new P2(6f, -9f);
                dog.Thrown(landing);
                Run(dog, 1.2f, 10f, hero);
                dog.Landed(new P2(6.4f, -9.3f));
                Run(dog, 12f, 10f, hero, d => d.Carrying);
                Assert.That(dog.Carrying, $"seed {seed}: never takes it ({dog.Now})");
                Run(dog, 14f, 10f, hero, d => d.Expects);
                Assert.That(dog.Expects, $"seed {seed}: never gives it back ({dog.Now})");
                Assert.That(P2.Distance(dog.Stick.Value, hero), Is.LessThan(1.6f), $"seed {seed}: leaves it far away");
                Assert.That(dog.Watches || dog.Now == Doing.Release || dog.Now == Doing.Bark || dog.Now == Doing.Bow, "does not look at him");
                Run(dog, 60f, 10f, hero);
                Assert.That(dog.Expects, Is.False, "waits for ever");
            }
        }

        [Test]
        public void HeSitsForACaressAndSleepsThroughOne()
        {
            var dog = Dog();
            var hero = new P2(dog.At.u + 1f, dog.At.v + 1f);
            Run(dog, 20f, 10f, hero);
            dog.Put(new P2(0f, -3f), 0f);
            hero = new P2(0.9f, -3f);
            dog.Pet(hero);
            Run(dog, 6f, 10f, hero, d => d.Now == Doing.Caress);
            Assert.That(dog.Now, Is.EqualTo(Doing.Caress));
            Assert.That(dog.Yaw, Is.EqualTo(90f).Within(14f), "turns to whoever pets him");

            dog.Step(Dt, 2f, hero, null);
            Assert.That(dog.Asleep);
            dog.Pet(hero);
            Run(dog, 5f, 2f, hero);
            Assert.That(dog.Asleep, "a caress does not wake him");
        }

        [Test]
        public void HeStopsBeforeWhoeverStandsInHisWay()
        {
            var hero = new P2(1.8f, 1.6f);
            var friends = new[] { new P2(-2.9f, 2.1f), new P2(-4.6f, -1.2f), new P2(0.5f, 9.4f) };
            // Many days: whoever stands beside one of his places is swept only now and then.
            for (var seed = 1; seed <= 24; seed++)
            {
                var dog = Dog(seed);
                var hour = 9f;
                float closest = 99f, toHero = 99f;
                Run(dog, 1f, hour, null);
                for (var k = 0; k < 30 * 60 * 9; k++)
                {
                    hour += Dt / 60f;
                    dog.Step(Dt, hour, hero, friends);
                    if (!dog.Moves) continue;
                    foreach (var p in friends) closest = Math.Min(closest, dog.Reach(p));
                    toHero = Math.Min(toHero, dog.Reach(hero));
                }
                Assert.That(closest, Is.GreaterThan(0.25f), $"walks through somebody ({seed})");
                // To the hero he goes on purpose, as near as a caress asks.
                Assert.That(toHero, Is.GreaterThan(0.15f), $"walks through the hero ({seed})");
            }
        }

        [Test]
        public void HeKeepsAwayFromWhereTheHairIsShown()
        {
            var (east, north) = Encampment.Braider.Out(Encampment.BraidShow.right, Encampment.BraidShow.front);
            var show = new P2(east, north);
            foreach (var place in DogMind.Places) Assert.That(P2.Distance(place, show), Is.GreaterThan(DogMind.Apart), $"({place.u}, {place.v})");
            for (var seed = 1; seed < 4; seed++)
            {
                var dog = Dog(seed);
                var closest = 99f;
                void Watch(float seconds, P2? hero)
                {
                    for (var k = 0; k < seconds / Dt; k++) { dog.Step(Dt, 10f, hero, null); closest = Math.Min(closest, dog.Reach(show)); }
                }
                // He is back, right there: greeted, petted, and the stick goes over the place and is asked for there.
                Watch(120f, null);
                Watch(20f, show);
                dog.Pet(show);
                Watch(15f, show);
                dog.Put(new P2(show.u + 4.6f, show.v + 0.1f), 270f);
                var landing = new P2(show.u - 5f, show.v);
                Assert.That(DogMind.Clear(landing));
                dog.Thrown(landing);
                Watch(1f, show);
                dog.Landed(landing);
                var took = false;
                for (var k = 0; k < 40; k++) { Watch(1f, show); took |= dog.Carrying; }
                Assert.That(took, $"seed {seed}: never gets round to it ({dog.Now} at {dog.At.u:F1}, {dog.At.v:F1})");
                Assert.That(closest, Is.GreaterThan(2.5f), $"seed {seed}");
            }
        }

        [Test]
        public void HeGetsOutOfTheWay()
        {
            var dog = Dog();
            Run(dog, 25f, 10f, new P2(0f, 12f));
            dog.Put(new P2(0f, -6f), 90f);
            var hero = new P2(0f, -6.6f);
            dog.HeroWish = new P2(0f, 1.4f);
            Run(dog, 3f, 10f, hero);
            Assert.That(dog.Reach(hero), Is.GreaterThan(0.9f));
        }
    }
}
