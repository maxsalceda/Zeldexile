using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Village;

namespace Zeldexile.Tests
{
    /// <summary>The villagers in the valley: every change of the day can be walked, nobody stands inside a thing, rain sends
    /// them home, and talking, handing over a request and sleeping do what they say.</summary>
    public sealed class VillageFlowTests
    {
        private RegionWorld _world;
        private VillageLife _life;
        private AtmosphereController _sky;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            if (RegionWorld.Current == null)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }
            _world = RegionWorld.Current;
            Assert.That(_world, Is.Not.Null, "RegionWorld did not start.");
            _life = _world.Village;
            _sky = AtmosphereController.Current;
            Assert.That(_life, Is.Not.Null, "Nobody lives here.");
            for (var i = 0; i < 3000 && !_life.Paths.AllReady; i++) yield return null;
            Assert.That(_life.Paths.AllReady, Is.True, "The paths were never ready.");
            Time.captureFramerate = 60;
            _sky.Set(10.2f, WeatherKind.Clear);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Rest()
        {
            _life.Leave();
            _sky.Set(10f, WeatherKind.Clear);
            Time.captureFramerate = 0;
            _world.Motor.StandAt(_world.SpawnPoint, 0f);
            yield return null;
        }

        private IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++) yield return null;
        }

        /// <summary>Near enough to keep them awake, high enough to be out of their way.</summary>
        private void Watch(Vector3 near) => _world.Motor.StandAt(new Vector3(near.x + 9f, _world.GroundY(near) + 40f, near.z + 9f), 0f);

        [Test]
        public void EveryChangeOfTheDayCanBeWalked()
        {
            Assert.That(_life.People.Count, Is.EqualTo(Villagers.All.Count));
            Assert.That(_life.BrokenWays(), Is.Empty);
        }

        [Test]
        public void NobodyStandsInsideAThingOrInTheAir()
        {
            var hits = new Collider[8];
            foreach (var who in Villagers.All)
            {
                var posts = new List<Post> { who.Shelter };
                foreach (var stop in who.Day) posts.AddRange(stop.Posts);
                foreach (var post in posts)
                {
                    var spot = _life.SpotOf(post);
                    Assert.That(Physics.Raycast(spot.At + Vector3.up * 0.4f, Vector3.down, out var floor, 1f, ~(1 << 2), QueryTriggerInteraction.Ignore) || spot.Seat > 0f, Is.True, $"{who.Id} at {post.Key} has no floor");
                    if (spot.Seat > 0f) continue;
                    Assert.That(Mathf.Abs(floor.point.y - spot.At.y), Is.LessThan(0.12f), $"{who.Id} at {post.Key} floats or sinks");
                    var n = Physics.OverlapCapsuleNonAlloc(spot.At + Vector3.up * 0.55f, spot.At + Vector3.up * 1.45f, 0.13f, hits, ~(1 << 2), QueryTriggerInteraction.Ignore);
                    Assert.That(n, Is.Zero, $"{who.Id} at {post.Key} stands inside {(n > 0 ? hits[0].name : "")}");
                }
            }
        }

        /// <summary>A journey opened at night: whoever is on a bed got there before the paths were ready, and still by the open side.</summary>
        [UnityTest]
        public IEnumerator ANightOpenedBeforeThePathsFindsThemOnTheRightSideOfTheBed()
        {
            foreach (var (id, hour) in new[] { ("jorge", 21f), ("cosme", 21f), ("justino", 3f), ("carmem", 3f), ("jorge", 3f), ("cosme", 3f), ("matinta", 3f) })
            {
                var who = _life.Find(id);
                _sky.Set(hour, WeatherKind.Clear);
                var post = who.Definition.PostAt(hour);
                var spot = _life.SpotOf(post);
                Watch(spot.At);
                yield return Frames(20);
                who.Put(post, spot);
                yield return Frames(5);
                Vector3 at = who.transform.position, edge = who.Edge;
                var yaw = who.transform.eulerAngles.y;
                try
                {
                    _life.Paths.Blind = true;
                    who.Put(post, spot);
                    yield return Frames(5);
                    Assert.That(Vector3.Distance(at, who.transform.position), Is.LessThan(0.05f), $"{id} at {hour} h is in another place before the paths");
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, who.transform.eulerAngles.y)), Is.LessThan(4f), $"{id} at {hour} h looks elsewhere before the paths");
                    Assert.That(Vector3.Distance(edge, who.Edge), Is.LessThan(0.05f), $"{id} at {hour} h would leave the bed by the other side");
                }
                finally { _life.Paths.Blind = false; }
                yield return Frames(5);
                Assert.That(Vector3.Distance(at, who.transform.position), Is.LessThan(0.05f), $"{id} at {hour} h moved when the paths were ready");
                Assert.That(Vector3.Distance(edge, who.Edge), Is.LessThan(0.05f));
            }
        }

        [UnityTest]
        public IEnumerator TheHourPutsThemAtTheirPostsAndRainSendsThemHome()
        {
            var tiao = _life.Find("tiao");
            Watch(_life.SpotOf(tiao.Definition.PostAt(10.2f)).At);
            yield return Frames(30);
            Assert.That(tiao.Dormant, Is.False);
            Assert.That(tiao.Goal, Is.SameAs(tiao.Definition.PostAt(_sky.Clock.Hour)));
            Assert.That(tiao.Step, Is.EqualTo(VillagerActor.Phase.Settled));
            _sky.Set(null, WeatherKind.Rain);
            yield return Frames(17 * 60);
            Assert.That(tiao.Goal, Is.SameAs(tiao.Definition.Shelter), "He kept picking in the rain.");
            var from = tiao.transform.position;
            yield return Frames(120);
            Assert.That(Vector3.Distance(from, tiao.transform.position), Is.GreaterThan(1.2f), "He did not walk.");
            Assert.That(tiao.Lost, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FacesRestWithTheMouthShutAndAnswerToMoodsAndSpeech()
        {
            Characters.VillagerFace.Always = true;
            try
            {
                foreach (var who in _life.People) Assert.That(who.Face.Ready, Is.True, who.Definition.Id + " has no face");
                foreach (var id in new[] { "cida", "tico", "hideo", "bento" })
                {
                    var who = _life.Find(id);
                    Watch(_life.SpotOf(who.Definition.PostAt(10.2f)).At);
                    yield return Frames(90);
                    who.Face.Hold(Mood.Calm);
                    yield return Frames(90);
                    Assert.That(who.Face.Open, Is.LessThan(0.03f), id + " rests with the mouth open");
                    var rest = who.Face.Corner;
                    who.Face.Hold(null);
                    who.Feel(Mood.Joy, 3f);
                    yield return Frames(60);
                    Assert.That(who.Face.Corner, Is.GreaterThan(rest + 0.5f), id + " does not smile");
                    who.Feel(Mood.Sad, 3f);
                    yield return Frames(60);
                    Assert.That(who.Face.Corner, Is.LessThan(rest - 0.4f), id + " does not get sad");

                    float least = 1f, most = 0f, shut = 0f;
                    var eyes = new HashSet<int>();
                    for (var i = 0; i < 480; i++)
                    {
                        who.Speech = i < 240 ? 1f : 0f;
                        yield return null;
                        if (i > 30 && i < 240) { least = Mathf.Min(least, who.Face.Open); most = Mathf.Max(most, who.Face.Open); }
                        shut = Mathf.Max(shut, who.Face.Shut);
                        eyes.Add(Mathf.RoundToInt(who.Face.Eyes.x) * 100 + Mathf.RoundToInt(who.Face.Eyes.y));
                    }
                    who.Speech = 0f;
                    // One blink in six stops halfway, never two in a row: a whole one comes within two of the longest waits.
                    for (var i = 480; i < 780 && shut <= 0.9f; i++) { yield return null; shut = Mathf.Max(shut, who.Face.Shut); }
                    Assert.That(most, Is.GreaterThan(0.25f), id + " speaks with the mouth shut");
                    Assert.That(least, Is.LessThan(0.12f), id + " never closes the mouth while speaking");
                    Assert.That(shut, Is.GreaterThan(0.9f), id + " did not close the eyes in thirteen seconds");
                    Assert.That(eyes.Count, Is.GreaterThan(3), id + " stares");
                }
            }
            finally { Characters.VillagerFace.Always = false; }
        }

        [UnityTest]
        public IEnumerator TheCameraComesToTheFaceDuringATalkAndGoesBack()
        {
            var rig = _world.Motor.CameraRig;
            Assert.That(rig, Is.Not.Null);
            var view = rig.GetComponent<Camera>();
            foreach (var id in new[] { "zefa", "hideo", "tico" })
            {
                var who = _life.Find(id);
                var spot = _life.SpotOf(who.Definition.PostAt(10.2f));
                var feet = spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * Vector3.forward * 1.8f;
                if (_life.Paths.Nearest(feet, out var free, 1.6f)) feet = free;
                _world.Motor.StandAt(feet + Vector3.up * 0.05f, spot.Yaw + 180f);
                yield return Frames(60);
                var open = view.fieldOfView;
                var away = (view.transform.position - who.Head.position).magnitude;
                _life.Meet(who, _world.Player);
                Assert.That(_life.Talk, Is.Not.Null, id);
                yield return Frames(110);
                var at = view.WorldToViewportPoint(who.Head.position + Vector3.up * 0.085f);
                Assert.That(at.z, Is.InRange(0.8f, 1.8f), id + " is not seen from close by");
                Assert.That(at.x, Is.InRange(0.25f, 0.48f), id + " is behind the panel or out of the picture");
                Assert.That(at.y, Is.InRange(0.40f, 0.74f), id + " is out of the picture");
                _life.Leave();
                yield return Frames(120);
                Assert.That((view.transform.position - who.Head.position).magnitude, Is.GreaterThan(Mathf.Min(away * 0.7f, 2.6f)), id + " kept the camera");
                Assert.That(view.fieldOfView, Is.EqualTo(open).Within(1.5f), id + " kept the lens");
            }
        }

        [UnityTest]
        public IEnumerator TalkingAcceptsAndPaysARequest()
        {
            var zefa = _life.Find("zefa");
            var spot = _life.SpotOf(zefa.Definition.PostAt(10.2f));
            var feet = spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * Vector3.forward * 1.9f;
            _world.Motor.StandAt(feet + Vector3.up * 0.05f, spot.Yaw + 180f);
            yield return Frames(60);
            var hero = _world.Player;
            zefa.Interact(hero);
            Assert.That(_life.Talk, Is.Not.Null);
            Assert.That(_life.Talk.Who, Is.SameAs(zefa));
            var quest = QuestCatalog.Of("zefa");
            yield return Say("Precisa");
            yield return Say("Pode contar");
            Assert.That(_life.Quests.StateOf(quest), Is.EqualTo(QuestState.Active).Or.EqualTo(QuestState.Ready));
            _life.Leave();
            yield return Frames(20);
            Assert.That(_life.Talk, Is.Null);
            Assert.That(_world.Motor.RestAt, Is.Null, "The hero is still held by the conversation.");
            foreach (var (id, count) in quest.Needs) hero.AddMaterial(MaterialCatalog.Find(id), count);
            var coins = hero.Solares;
            zefa.Interact(hero);
            yield return Say("Trouxe");
            Assert.That(hero.Solares, Is.EqualTo(coins + quest.Solares));
            Assert.That(_life.Quests.StateOf(quest), Is.EqualTo(QuestState.Done));
        }

        private IEnumerator Visit(string id)
        {
            _life.Leave();
            var who = _life.Find(id);
            var spot = _life.SpotOf(who.Definition.PostAt(10.2f));
            _world.Motor.StandAt(spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * Vector3.forward * 1.9f + Vector3.up * 0.05f, spot.Yaw + 180f);
            yield return Frames(50);
            who.Interact(_world.Player);
            Assert.That(_life.Talk != null && _life.Talk.Who == who, Is.True, "No talk with " + id);
        }

        /// <summary>The five of the first camp: a potion, a rest, a better price, mended arms and a fruit a day.</summary>
        [UnityTest]
        public IEnumerator TheFirstCampServesWhoArrives()
        {
            var hero = _world.Player;
            hero.AddSolares(400);

            yield return Visit("matinta");
            var coins = hero.Solares;
            yield return Say("Quero um gole");
            yield return Say("Caldo de onça");
            Assert.That(hero.ActiveEffect, Is.EqualTo(FoodEffect.Mighty));
            Assert.That(hero.Solares, Is.EqualTo(coins - Trade.PotionPrice));

            yield return Visit("jorge");
            hero.TakeUpArms();
            var weapon = hero.Weapon;
            Assert.That(weapon, Is.Not.Null);
            for (var i = 0; i < 400 && weapon.DurabilityNormalized > 0.5f; i++) weapon.Strike();
            yield return Visit("jorge");
            coins = hero.Solares;
            var price = Trade.MendPrice(weapon);
            yield return Say("Conserte");
            Assert.That(weapon.DurabilityNormalized, Is.EqualTo(1f));
            Assert.That(hero.Solares, Is.LessThanOrEqualTo(coins - price));

            yield return Visit("cosme");
            int Fruits() { var n = 0; foreach (var id in new[] { "banana", "laranja_vale", "maca", "melancia" }) n += hero.Count(MaterialCatalog.Find(id)); return n; }
            _life.FruitDay = -1;
            var had = Fruits();
            yield return Say("Posso pegar");
            Assert.That(Fruits(), Is.EqualTo(had + 1));
            yield return Say("Posso pegar");
            Assert.That(Fruits(), Is.EqualTo(had + 1), "One a day.");

            yield return Visit("carmem");
            Assert.That(_life.Talk.Shop, Is.Not.Null);
            hero.AddMaterial(MaterialCatalog.Find("pena_de_flamirubu"), 1);
            coins = hero.Solares;
            _life.Talk.Sell(MaterialCatalog.Find("pena_de_flamirubu"), 1);
            Assert.That(hero.Solares - coins, Is.GreaterThan(MaterialCatalog.Find("pena_de_flamirubu").SellPrice));

            yield return Visit("justino");
            yield return Say("O senhor me dá");
            yield return Say("Posso descansar");
            yield return Say("Até o anoitecer");
            yield return Frames(420);
            Assert.That(_life.Sleeping, Is.False);
            Assert.That(_sky.Clock.Hour, Is.GreaterThan(16f));
        }

        /// <summary>What they do with their hands is done where the thing is.</summary>
        [UnityTest]
        public IEnumerator TheHandsOfTheCampReachTheirWork()
        {
            foreach (var id in new[] { "matinta", "justino", "carmem", "jorge", "cosme", "chiquinha" })
            {
                var who = _life.Find(id);
                var spot = _life.SpotOf(who.Definition.PostAt(10.2f));
                _world.Motor.StandAt(spot.At + Quaternion.Euler(0f, spot.Yaw, 0f) * Vector3.forward * 3.2f + Vector3.up * 0.05f, spot.Yaw + 180f);
                yield return Frames(60);
                var worst = 0f;
                for (var i = 0; i < 420; i++) { yield return null; worst = Mathf.Max(worst, who.Slack); }
                Assert.That(worst, Is.LessThan(0.05f), id);
            }
        }

        private IEnumerator Say(string starts)
        {
            for (var i = 0; i < 900 && !_life.Talk.Complete; i++) yield return null;
            var k = _life.Talk.Choices.FindIndex(c => c.label.StartsWith(starts));
            Assert.That(k, Is.GreaterThanOrEqualTo(0), "No answer starts with " + starts);
            _life.Talk.Choose(k);
            yield return null;
        }

        /// <summary>Two neighbours within reach at once: the key serves the one under the dot, and nobody when it is on neither.</summary>
        [UnityTest]
        public IEnumerator TheDotInTheMiddleOfTheViewPicksWhoTalks()
        {
            var use = _world.Motor.GetComponent<PlayerInteractor>();
            var view = use.ViewCamera;
            Assert.That(view, Is.Not.Null);
            VillagerActor one = null, other = null;
            foreach (var hour in new[] { 10.2f, 16f, 19.6f, 12.5f })
            {
                _sky.Set(hour, WeatherKind.Clear);
                yield return Frames(10);
                foreach (var a in _life.People)
                    foreach (var b in _life.People)
                    {
                        if (one != null || a == b || a.IsSleeping || b.IsSleeping) continue;
                        Vector3 p = _life.SpotOf(a.Definition.PostAt(hour)).At, q = _life.SpotOf(b.Definition.PostAt(hour)).At;
                        var apart = Vector3.ProjectOnPlane(q - p, Vector3.up);
                        if (Mathf.Abs(p.y - q.y) > 0.4f || apart.magnitude < 0.9f || apart.magnitude > 3f) continue;
                        foreach (var side in new[] { 1f, -1f })
                        {
                            var stand = (p + q) * 0.5f + Vector3.Cross(Vector3.up, apart.normalized) * (side * 1.5f);
                            if (one != null || !_life.Paths.Nearest(stand, out var free, 0.3f)) continue;
                            if (Vector3.Distance(free, p) > 2.3f || Vector3.Distance(free, q) > 2.3f) continue;
                            one = a;
                            other = b;
                            _world.Motor.StandAt(free + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.ProjectOnPlane((p + q) * 0.5f - free, Vector3.up)).eulerAngles.y);
                        }
                    }
                if (one != null) break;
            }
            Assert.That(one, Is.Not.Null, "No two neighbours stand together.");
            yield return Frames(60);
            foreach (var who in new[] { one, other, one })
            {
                var name = who.Definition.Id;
                Assert.That(Vector3.Distance(who.transform.position, _world.Motor.transform.position), Is.LessThan(who.Range), name + " is out of reach");
                yield return Aim(view.transform, who);
                Assert.That(use.Current, Is.SameAs(who), $"{one.Definition.Id} and {other.Definition.Id}: the dot is on {name}");
                Assert.That(use.Prompt, Does.Contain(who.Definition.Name));
                PlayerInputReader.ScriptedInteractPress = true;
                yield return Frames(2);
                Assert.That(_life.Talk != null && _life.Talk.Who == who, Is.True, "No talk with " + name);
                _life.Leave();
                yield return Frames(120);
            }

            // Turned aside: both still within reach, neither under the dot.
            _world.Motor.CameraRig.Face(_world.Motor.CameraRig.Yaw + 90f);
            yield return Frames(30);
            Assert.That(use.Current == null || !use.Current.ByAim, Is.True, "Somebody is served without being aimed at.");
        }

        private IEnumerator Aim(Transform view, VillagerActor who)
        {
            for (var i = 0; i < 24; i++)
            {
                PlayerInputReader.ScriptedLook = VillagersCapture.Toward(view, who);
                yield return null;
                PlayerInputReader.ScriptedLook = Vector2.zero;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ANightInTheTavernPassesTheHours()
        {
            var hero = _world.Player;
            hero.AddSolares(20);
            var coins = hero.Solares;
            _sky.Set(20f, WeatherKind.Clear);
            RestSpot free = null;
            foreach (var house in _world.Houses)
            {
                if (house.Site.Id != "taberna_do_tacho") continue;
                foreach (var bed in house.Beds) if (bed.Sleeper == null) free = bed;
                _world.Motor.StandAt(free.transform.position + house.transform.TransformVector(new Vector3(0.9f, 0.1f, 0.3f)), 0f);
            }

            yield return Frames(40);
            free.Interact(hero);
            Assert.That(_life.Talk, Is.Not.Null);
            yield return Say("Até o amanhecer");
            yield return Frames(420);
            Assert.That(_life.Sleeping, Is.False);
            Assert.That(_sky.Clock.Hour, Is.EqualTo(6f).Within(0.4f));
            Assert.That(hero.Solares, Is.EqualTo(coins - Trade.BedPrice("taberna_do_tacho")));
        }
    }
}
