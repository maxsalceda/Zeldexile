using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Tests
{
    /// <summary>The journey on disk and in the valley: written, read, damaged, put away and continued.</summary>
    public sealed class JourneyFlowTests
    {
        private string _before, _folder;

        [SetUp]
        public void OwnFolder()
        {
            _before = JourneyFile.Folder;
            _folder = Path.Combine(Application.temporaryCachePath, "jornada-teste-" + System.Guid.NewGuid().ToString("N"));
            JourneyFile.Folder = _folder;
        }

        [TearDown]
        public void Clean()
        {
            JourneyKeeper.Forget();
            JourneyFile.Folder = _before;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static string Json(string place) => JsonUtility.ToJson(new JourneyData { region = "vale_inicial", place = place });
        private string Main => Path.Combine(_folder, "jornada.json");

        [Test]
        public void ADamagedFileFallsBackToTheOneBefore()
        {
            Assert.That(JourneyFile.Read(out var state), Is.Null);
            Assert.That(state, Is.EqualTo(JourneyState.None));
            Assert.That(JourneyFile.Write(Json("um"), _folder), Is.Null);
            Assert.That(JourneyFile.Write(Json("dois"), _folder), Is.Null);
            Assert.That(JourneyFile.Read(out state).place, Is.EqualTo("dois"));
            Assert.That(state, Is.EqualTo(JourneyState.Good));
            Assert.That(File.Exists(Path.Combine(_folder, "jornada.tmp")), Is.False);

            // Cut in half, all zeros, empty: each one is a power cut somewhere.
            var whole = File.ReadAllBytes(Main);
            foreach (var broken in new[] { whole.Take(whole.Length / 2).ToArray(), new byte[whole.Length], new byte[0] })
            {
                File.WriteAllBytes(Main, broken);
                var journey = JourneyFile.Read(out state);
                Assert.That(journey, Is.Not.Null);
                Assert.That(journey.place, Is.EqualTo("um"));
                Assert.That(state, Is.EqualTo(JourneyState.Recovered));
            }

            File.WriteAllText(Path.Combine(_folder, "jornada-anterior.json"), "{");
            Assert.That(JourneyFile.Read(out state), Is.Null);
            Assert.That(state, Is.EqualTo(JourneyState.Unreadable));
        }

        [Test]
        public void ALaterVersionIsNotOpenedAndNothingIsLost()
        {
            JourneyFile.Write(Json("antes"), _folder);
            JourneyFile.Write(JsonUtility.ToJson(new JourneyData { region = "vale_inicial", version = JourneyData.CurrentVersion + 1 }), _folder);
            Assert.That(JourneyFile.Read(out var state), Is.Null);
            Assert.That(state, Is.EqualTo(JourneyState.Newer));

            Assert.That(JourneyFile.Shelve(), Is.True);
            Assert.That(JourneyFile.Read(out state), Is.Null);
            Assert.That(state, Is.EqualTo(JourneyState.None), "the old journey came back on its own");
            Assert.That(Directory.GetFiles(Path.Combine(_folder, "jornadas-antigas")).Length, Is.EqualTo(2));
        }

        [Test]
        public void AFileInUseIsReportedAndKeepsTheOldOne()
        {
            JourneyFile.Write(Json("um"), _folder);
            using (new FileStream(Main, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.That(JourneyFile.Write(Json("dois"), _folder), Is.Not.Null, "it said the journey was safe");
            Assert.That(JourneyFile.Read(out _).place, Is.EqualTo("um"));
            Assert.That(JourneyFile.Write(Json("tres"), _folder), Is.Null);
            Assert.That(JourneyFile.Read(out _).place, Is.EqualTo("tres"));
        }

        private static IEnumerator Open(JourneyData journey)
        {
            JourneyKeeper.Begin(journey);
            SceneManager.LoadScene("ValeInicial");
            yield return null;
            for (var i = 0; i < 10 && RegionWorld.Current == null; i++) yield return null;
            Assert.That(RegionWorld.Current, Is.Not.Null);
            for (var i = 0; i < 3; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator AJourneyContinuesWhereItStopped()
        {
            yield return Open(null);
            var world = RegionWorld.Current;
            yield return JourneyProof.Live(world);
            for (var i = 0; i < 90; i++) yield return null;
            Assert.That(world.Journey.WriteNow(), Is.Null);
            var written = JourneyFile.Read(out var state);
            Assert.That(state, Is.EqualTo(JourneyState.Good));
            Assert.That(written.chests.Count, Is.EqualTo(1));
            Assert.That(written.fallen.Count, Is.EqualTo(3));
            Assert.That(written.drawn, Is.EqualTo(new[] { SwordInStone.Id }));
            Assert.That(written.gathered.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(written.bells.Count, Is.EqualTo(1));
            Assert.That(written.quests.accepted, Is.EqualTo(new[] { QuestCatalog.All[0].Id }));
            Assert.That(written.drops, Is.Not.Empty);
            var stood = world.Motor.Feet;
            var attack = world.Player.Weapon.Attack;

            yield return Open(written);
            Assert.That(RegionWorld.Current, Is.Not.SameAs(world));
            world = RegionWorld.Current;
            Assert.That(JourneyProof.Differences(written, world.Journey.Collect()), Is.Empty);
            Assert.That(World.Region.StoneSword.Current.Blade, Is.Null, "the sword went back to its stone");
            Assert.That(Vector3.Distance(world.Motor.Feet, stood), Is.LessThan(0.3f));
            Assert.That(world.Player.Weapon.Attack, Is.EqualTo(attack));
            Assert.That(world.Player.Log, Is.Empty, "opening the journey told old news");
            // It holds: nobody falls through the floor, no reward is given twice.
            for (var i = 0; i < 120; i++) yield return null;
            Assert.That(JourneyProof.Differences(written, world.Journey.Collect()), Is.Empty);
            var chest = Object.FindObjectsByType<TrialChest>().Single(c => c.Opened);
            var solares = world.Player.Gear.Items(GearKind.Weapon).Count;
            chest.Interact(world.Player);
            Assert.That(world.Player.Gear.Items(GearKind.Weapon).Count, Is.EqualTo(solares));

            // The Blood Moon brings back what it always did.
            var fallen = world.Journey.Collect().fallen.Count;
            Assert.That(fallen, Is.EqualTo(3));
            var sky = AtmosphereController.Current;
            sky.Sleep((float)(BloodMoon.PeriodDays * 24.0 - sky.Clock.TotalHours) + 10f);
            yield return null;
            var after = world.Journey.Collect();
            Assert.That(after.fallen, Is.Empty);
            Assert.That((after.drawn.Count, World.Region.StoneSword.Current.Blade == null), Is.EqualTo((1, true)));
            Assert.That(after.gathered, Is.Empty);
            Assert.That(after.chests.Count, Is.EqualTo(1));
            Assert.That(after.bells.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ClosingTheGameAfterAFallDoesNotOpenDead()
        {
            yield return Open(null);
            var world = RegionWorld.Current;
            world.Motor.StandAt(world.SpawnPoint + new Vector3(9f, 1f, 9f), 0f);
            world.Player.AddSolares(21);
            yield return new WaitForSeconds(1f);
            world.Player.Health.TakeDamage(9999f, Element.None, true);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(world.Journey.WriteNow(), Is.Null);

            yield return Open(JourneyFile.Read(out _));
            var hero = RegionWorld.Current.Player;
            Assert.That(hero.Health.IsDead, Is.False);
            Assert.That(hero.Health.Current, Is.EqualTo(hero.Health.Max).Within(0.01f));
            Assert.That(hero.Solares, Is.EqualTo(21));
            Assert.That(Vector3.Distance(RegionWorld.Current.Motor.Feet, RegionWorld.Current.SpawnPoint), Is.LessThan(1.5f));
        }

        [UnityTest]
        public IEnumerator ASessionOpenedForATestWritesNothing()
        {
            JourneyKeeper.Forget();
            SceneManager.LoadScene("ValeInicial");
            for (var i = 0; i < 5; i++) yield return null;
            RegionWorld.Current.Journey.Ask();
            yield return new WaitForSeconds(2.5f);
            Assert.That(Directory.Exists(_folder), Is.False);
        }

        [UnityTest]
        public IEnumerator APlaceThatNoLongerExistsLeadsToSolidGround()
        {
            yield return Open(null);
            var home = RegionWorld.Current.Journey.Collect();
            // In the air over the meadow, under the ground and outside the map.
            foreach (var (x, y, z) in new[] { (30f, -400f, 400f), (30f, -400f, 20f), (90000f, 5f, 100f) })
            {
                home.hero.x = x;
                home.hero.y = y;
                home.hero.z = z;
                yield return Open(home);
                for (var i = 0; i < 60; i++) yield return null;
                var world = RegionWorld.Current;
                Assert.That(world.Motor.IsGrounded, Is.True, $"{x}, {y}, {z} left the hero in the air");
                Assert.That(world.Motor.Feet.y, Is.EqualTo(world.GroundY(world.Motor.Feet)).Within(1.5f));
            }
        }
    }
}
