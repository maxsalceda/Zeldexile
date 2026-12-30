using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>The days of the villagers: always somewhere to be, never two in the same place, rain or not.</summary>
    public sealed class VillagerDayTests
    {
        [Test]
        public void EveryVillagerHasADayInOrder()
        {
            Assert.That(Villagers.All.Select(v => v.Id).Distinct().Count(), Is.EqualTo(Villagers.All.Count));
            foreach (var who in Villagers.All)
            {
                Assert.That(who.Day, Is.Not.Empty, who.Id);
                for (var i = 0; i < who.Day.Length; i++)
                {
                    Assert.That(who.Day[i].Posts, Is.Not.Empty, who.Id);
                    Assert.That(who.Day[i].From, Is.InRange(0f, 24f), who.Id);
                    if (i > 0) Assert.That(who.Day[i].From, Is.GreaterThan(who.Day[i - 1].From), who.Id + " has a day out of order");
                }

                Assert.That(who.Shelter.Covered, Is.True, who.Id + " would wait for the rain to stop in the rain");
                Assert.That(who.PostAt(2f).Duty, Is.EqualTo(Duty.Sleep), who.Id + " never sleeps");
                Assert.That(who.PostAt(11f).Duty, Is.Not.EqualTo(Duty.Sleep), who.Id + " sleeps through the day");
                Assert.That(who.Pace, Is.InRange(0.8f, 1.6f), who.Id);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NobodyTakesThePlaceOfAnother(bool rain)
        {
            for (var hour = 0f; hour < 24f; hour += 0.05f)
            {
                var taken = new Dictionary<string, string>();
                foreach (var who in Villagers.All)
                {
                    var post = who.PostAt(hour);
                    if (rain && !post.Covered) post = who.Shelter;
                    Assert.That(taken.TryGetValue(post.Key, out var other), Is.False, $"{who.Id} and {other} share {post.Key} at {hour:0.00}");
                    taken[post.Key] = who.Id;
                }
            }
        }

        [Test]
        public void LeftAtCountsToTheNextStretchEvenOverMidnight()
        {
            foreach (var who in Villagers.All)
                for (var hour = 0.1f; hour < 24f; hour += 0.5f)
                {
                    var left = who.LeftAt(hour);
                    Assert.That(left, Is.GreaterThan(0f).And.LessThanOrEqualTo(24f), who.Id);
                    var then = (hour + left + 0.01f) % 24f;
                    if (who.Day.Length > 1) Assert.That(who.At(then), Is.Not.SameAs(who.At(hour)), $"{who.Id} at {hour:0.0}");
                }
        }

        [Test]
        public void TicoIsTheOnlyOneOutOfTheCount() =>
            Assert.That(Villagers.All.Where(v => !v.Counted).Select(v => v.Id), Is.EqualTo(new[] { "tico" }));

        [TestCase("Ha ha ha!", Mood.Laugh)]
        [TestCase("… É triste, se pensar bem.", Mood.Sad)]
        [TestCase("Bom dia, flor!", Mood.Joy)]
        [TestCase("Boa noite.", Mood.Warm)]
        [TestCase("Não pisa no canteiro.", Mood.Stern)]
        [TestCase("E goblin na estrada, de chapéu de folha.", Mood.Worry)]
        [TestCase("Ué.", Mood.Surprise)]
        [TestCase("Você não esquece?", Mood.Sad)]
        [TestCase("O tacho é de cobre e foi da minha avó.", Mood.Calm)]
        [TestCase("Quem é?", Mood.Think)]
        public void TheFaceFollowsTheSentence(string sentence, Mood mood) => Assert.That(Tone.Of(sentence), Is.EqualTo(mood));

        [Test]
        public void SentencesAreFoundWhileTheLineIsWritten()
        {
            const string line = "Oi! Eu sou a Cida. E o goblin: “Então me vê uma nova!” Ha ha ha! … É triste.";
            var seen = new List<string>();
            var last = -1;
            for (var i = 0; i <= line.Length; i++)
            {
                var start = Tone.SentenceAt(line, i);
                Assert.That(start, Is.GreaterThanOrEqualTo(last));
                if (start == last) continue;
                seen.Add(Tone.Sentence(line, last = start));
            }
            Assert.That(seen, Is.EqualTo(new[] { "Oi!", "Eu sou a Cida.", "E o goblin: “Então me vê uma nova!", "Ha ha ha!", "… É triste." }));
        }

        [Test]
        public void EveryTemperIsWithinBounds()
        {
            foreach (var who in Villagers.All) Assert.That(who.Cheer, Is.InRange(-1f, 1f), who.Id);
        }

        [Test]
        public void EverybodyHasSomethingToSay()
        {
            foreach (var who in Villagers.All)
            {
                var lines = Dialogues.Of(who.Id);
                Assert.That(lines, Is.Not.Null, who.Id + " is mute");
                foreach (var line in new[] { lines.Intro, lines.Morning, lines.Afternoon, lines.Night, lines.Farewell })
                    Assert.That(line, Is.Not.Null.And.Not.Empty, who.Id);
                if (who.Counted) Assert.That(lines.Forgot, Is.Not.Null.And.Not.Empty, who.Id + " has nothing to say after the blood moon");
                Assert.That(lines.Topics.Length, Is.GreaterThanOrEqualTo(2), who.Id);
                foreach (var (ask, answer) in lines.Topics)
                {
                    Assert.That(ask, Is.Not.Empty, who.Id);
                    Assert.That(answer, Is.Not.Empty, who.Id + ": " + ask);
                }

                Assert.That(lines.GreetingAt(8f), Is.EqualTo(lines.Morning));
                Assert.That(lines.GreetingAt(15f), Is.EqualTo(lines.Afternoon));
                Assert.That(lines.GreetingAt(1f), Is.EqualTo(lines.Night));
            }
        }
    }

    /// <summary>Solares buy armour, arrows and a bed; nothing can be bought to be sold at a profit.</summary>
    public sealed class TradeTests
    {
        [Test]
        public void ShopsBelongToVillagersAndSellOnlyArmourAndArrows()
        {
            foreach (var shop in Trade.Shops)
            {
                Assert.That(Villagers.Find(shop.Villager), Is.Not.Null, shop.Villager);
                foreach (var ware in shop.Wares)
                {
                    Assert.That(ware.IsArmor || ware.Arrows > 0, Is.True, ware.Name);
                    Assert.That(ware.Price, Is.GreaterThan(0), ware.Name);
                }

                if (shop.Lodging != null) Assert.That(Trade.BedPrice(shop.Lodging), Is.GreaterThan(0), shop.Lodging);
            }
        }

        [Test]
        public void BiggerQuiversAreNeverWorseDeals()
        {
            foreach (var shop in Trade.Shops)
            {
                var quivers = shop.Wares.Where(w => w.Arrows > 0).OrderBy(w => w.Arrows).ToArray();
                for (var i = 1; i < quivers.Length; i++)
                    Assert.That((float)quivers[i].Price / quivers[i].Arrows, Is.LessThanOrEqualTo((float)quivers[i - 1].Price / quivers[i - 1].Arrows), shop.Title);
            }
        }
    }

    /// <summary>The five people of the first camp and what each of them does for whoever arrives.</summary>
    public sealed class EncampmentTests
    {
        private static readonly string[] People = { "matinta", "justino", "carmem", "jorge", "cosme" };

        [Test]
        public void FivePeopleLiveInTheCampAndNeverLeaveIt()
        {
            foreach (var id in People)
            {
                var who = Villagers.Find(id);
                Assert.That(who, Is.Not.Null, id);
                Assert.That(QuestCatalog.Of(id), Is.Not.Null, id + " asks for nothing");
                Assert.That(Story.AnswerOf(id), Is.Not.Null, id + " says nothing about Maren");
                foreach (var post in who.Day.SelectMany(s => s.Posts).Append(who.Shelter))
                    Assert.That(Math.Sqrt(Math.Pow(post.U - Encampment.U, 2) + Math.Pow(post.V - Encampment.V, 2)), Is.LessThan(20.0), id);
            }
        }

        [TestCase("matinta", Duty.Brew)]
        [TestCase("justino", Duty.Smoke)]
        [TestCase("carmem", Duty.Fan)]
        [TestCase("jorge", Duty.Smith)]
        [TestCase("cosme", Duty.Lick)]
        [TestCase("chiquinha", Duty.Braid)]
        public void EachIsAtTheirWorkWhenTheHeroWakesUp(string id, Duty duty) => Assert.That(Villagers.Find(id).PostAt(9f).Duty, Is.EqualTo(duty));

        [Test]
        public void TheSmithAsksMoreForBetterSteelAndDeeperWear()
        {
            var weapon = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 1));
            var better = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.OneHanded, 4));
            Assert.That(Trade.MendPrice(null), Is.Zero);
            Assert.That(Trade.MendPrice(weapon), Is.Zero, "Nothing to mend in a new one.");
            Wear(weapon, 0.3f);
            var little = Trade.MendPrice(weapon);
            Wear(weapon, 0.7f);
            Assert.That(little, Is.GreaterThan(0));
            Assert.That(Trade.MendPrice(weapon), Is.GreaterThan(little));
            Wear(better, 0.7f);
            Assert.That(Trade.MendPrice(better), Is.GreaterThan(Trade.MendPrice(weapon)));
            weapon.Mend();
            Assert.That(weapon.DurabilityNormalized, Is.EqualTo(1f));
            Assert.That(Trade.MendPrice(weapon), Is.Zero);
        }

        /// <summary>The tent of the hero stands by itself across the road: nobody drives over its ropes and no floor leans.</summary>
        [Test]
        public void TheTentOfTheHeroStandsClearOfTheRoadOnLevelGround()
        {
            var json = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Zeldexile/Resources/World/Regions/vale_inicial.json"));
            var terrain = new RegionTerrain(UnityEngine.JsonUtility.FromJson<RegionData>(json));
            float low = float.MaxValue, high = float.MinValue;
            for (var right = -3.2f; right <= 3.21f; right += 0.8f)
                for (var front = -2.4f; front <= 2.81f; front += 0.65f)
                {
                    var (u, v, _) = Encampment.Hero.At(right, front);
                    var ground = terrain.Sample(u, v);
                    Assert.That(ground.PathDistance, Is.GreaterThan(3f), $"{right}, {front} is on the road");
                    if (Math.Abs(right) > 2.2f) continue;
                    low = Math.Min(low, ground.H);
                    high = Math.Max(high, ground.H);
                }
            Assert.That(high - low, Is.LessThan(0.03f), "The floor leans.");
            foreach (var other in new[] { Encampment.Witch, Encampment.Forge, Encampment.Wagon, Encampment.Stump, Encampment.Fruit, Encampment.Family, Encampment.Solo })
                Assert.That(Math.Sqrt(Math.Pow(other.East - Encampment.Hero.East, 2) + Math.Pow(other.North - Encampment.Hero.North, 2)), Is.GreaterThan(6.0));
            Assert.That(Trade.BedPrice(Encampment.HeroBed), Is.Zero, "His own bed costs nothing.");
        }

        /// <summary>The tent of the braider: level, off both roads, clear of the ropes of the hero's, and her life within reach of the camp.</summary>
        [Test]
        public void TheTentOfTheBraiderStandsBesideTheHeros()
        {
            var json = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Zeldexile/Resources/World/Regions/vale_inicial.json"));
            var terrain = new RegionTerrain(UnityEngine.JsonUtility.FromJson<RegionData>(json));
            float low = float.MaxValue, high = float.MinValue;
            for (var right = -1.8f; right <= 1.81f; right += 0.6f)
                for (var front = -1.6f; front <= 2.21f; front += 0.55f)
                {
                    var (u, v, _) = Encampment.Braider.At(right, front);
                    var ground = terrain.Sample(u, v);
                    Assert.That(ground.PathDistance, Is.GreaterThan(2.6f), $"{right}, {front} is on the road");
                    if (front > 1.4f) continue;
                    low = Math.Min(low, ground.H);
                    high = Math.Max(high, ground.H);
                }
            Assert.That(high - low, Is.LessThan(0.03f), "The floor leans.");
            Assert.That(Math.Sqrt(Math.Pow(Encampment.Braider.East - Encampment.Hero.East, 2) + Math.Pow(Encampment.Braider.North - Encampment.Hero.North, 2)), Is.GreaterThan(6.0));
            var who = Villagers.Find("chiquinha");
            Assert.That(Story.AnswerOf("chiquinha"), Is.Not.Null);
            foreach (var post in who.Day.SelectMany(s => s.Posts).Append(who.Shelter))
                Assert.That(Math.Sqrt(Math.Pow(post.U - Encampment.U, 2) + Math.Pow(post.V - Encampment.V, 2)), Is.LessThan(20.0), post.Key);
        }

        internal static void Wear(WeaponInstance weapon, float gone)
        {
            for (var i = 0; i < 2000 && weapon.DurabilityNormalized > 1f - gone; i++) weapon.Strike();
        }

        [Test]
        public void CarmemPaysMoreForWhatCreaturesLeaveAndTheSameForFruit()
        {
            var carmem = Trade.Of("carmem");
            var others = Trade.Shops.First(s => s.Buys && s != carmem);
            foreach (var id in new[] { "pena_de_flamirubu", "gota_de_geleca", "ourico_castanha" })
                Assert.That(carmem.PriceOf(MaterialCatalog.Find(id)), Is.GreaterThan(others.PriceOf(MaterialCatalog.Find(id))), id);
            Assert.That(carmem.PriceOf(MaterialCatalog.Find("laranja_vale")), Is.EqualTo(others.PriceOf(MaterialCatalog.Find("laranja_vale"))));
        }

        [Test]
        public void ThePotionsGiveFourDifferentThingsAndNeverLife()
        {
            Assert.That(Trade.Potions.Select(p => p.effect).Distinct().Count(), Is.EqualTo(Trade.Potions.Count));
            Assert.That(Trade.Potions.Any(p => p.effect == FoodEffect.None || p.effect == FoodEffect.Hearty), Is.False);
            Assert.That(Trade.PotionPrice, Is.GreaterThan(0));
        }
    }

    public sealed class QuestTests
    {
        private readonly Dictionary<string, int> _bag = new Dictionary<string, int>();
        private QuestLog Log() => new QuestLog(id => _bag.TryGetValue(id, out var n) ? n : 0);

        [SetUp]
        public void EmptyTheBag() => _bag.Clear();

        [Test]
        public void EveryQuestCanBeAskedDoneAndThanked()
        {
            Assert.That(QuestCatalog.All.Select(q => q.Id).Distinct().Count(), Is.EqualTo(QuestCatalog.All.Count));
            Assert.That(QuestCatalog.All.Select(q => q.Giver).Distinct().Count(), Is.EqualTo(QuestCatalog.All.Count), "One request at a time for each villager.");
            foreach (var quest in QuestCatalog.All)
            {
                Assert.That(Villagers.Find(quest.Giver), Is.Not.Null, quest.Id);
                Assert.That(QuestCatalog.Of(quest.Giver), Is.SameAs(quest));
                foreach (var line in new[] { quest.Name, quest.Ask, quest.Accept, quest.Reminder, quest.Thanks, quest.After, quest.Journal, quest.RewardText })
                    Assert.That(line, Is.Not.Null.And.Not.Empty, quest.Id);
                Assert.That(quest.Total, Is.GreaterThan(0), quest.Id);
                if (quest.Goal == QuestGoal.Bring)
                    foreach (var (id, _) in quest.Needs) Assert.That(MaterialCatalog.Find(id), Is.Not.Null, quest.Id + " asks for " + id);
            }
        }

        [Test]
        public void BringingTheGoodsMakesItReadyAndSpendingThemUndoesIt()
        {
            var log = Log();
            var quest = QuestCatalog.Of("zefa");
            Assert.That(log.StateOf(quest), Is.EqualTo(QuestState.Unknown));
            Assert.That(log.Finish(quest), Is.False, "Nobody asked yet.");
            Assert.That(log.Accept(quest), Is.True);
            Assert.That(log.Accept(quest), Is.False);
            Assert.That(log.StateOf(quest), Is.EqualTo(QuestState.Active));
            foreach (var (id, count) in quest.Needs) _bag[id] = count + 3;
            Assert.That(log.StateOf(quest), Is.EqualTo(QuestState.Ready));
            Assert.That(log.Progress(quest), Is.EqualTo(quest.Total), "More than asked does not count twice.");
            _bag[quest.Needs[0].id] = quest.Needs[0].count - 1;
            Assert.That(log.StateOf(quest), Is.EqualTo(QuestState.Active));
            Assert.That(log.Finish(quest), Is.False);
            _bag[quest.Needs[0].id] = quest.Needs[0].count;
            Assert.That(log.Finish(quest), Is.True);
            _bag.Clear();
            Assert.That(log.StateOf(quest), Is.EqualTo(QuestState.Done), "Done stays done with an empty bag.");
            Assert.That(log.Finish(quest), Is.False, "Thanked only once.");
        }

        [Test]
        public void OnlyGoblinsDefeatedAfterTheRequestCount()
        {
            var log = Log();
            var quest = QuestCatalog.Of("bento");
            log.Defeated(QuestCatalog.Goblin);
            log.Accept(quest);
            Assert.That(log.Progress(quest), Is.Zero);
            log.Defeated("bugio");
            for (var i = 0; i < quest.Total + 2; i++) log.Defeated(QuestCatalog.Goblin);
            Assert.That(log.Progress(quest), Is.EqualTo(quest.Total));
            Assert.That(log.StateOf(quest), Is.EqualTo(QuestState.Ready));
        }

        [Test]
        public void SightsAndBellsFoundEarlyAreRemembered()
        {
            var log = Log();
            Assert.That(log.Witnessed(QuestCatalog.Bell), Is.True);
            Assert.That(log.Witnessed(QuestCatalog.Bell), Is.False);
            for (var i = 0; i < QuestCatalog.VillageBells; i++) log.FoundBell();
            var moved = 0;
            log.Moved += (_, state) => { if (state == QuestState.Ready) moved++; };
            log.Accept(QuestCatalog.Of("jurema"));
            log.Accept(QuestCatalog.Of("tico"));
            Assert.That(moved, Is.EqualTo(2), "Both are ready the moment they are asked for.");
            Assert.That(log.Started.Count(), Is.EqualTo(2));
            Assert.That(log.Describe(QuestCatalog.Of("jurema")), Does.Contain("Vó Jurema"));
        }
    }
}
