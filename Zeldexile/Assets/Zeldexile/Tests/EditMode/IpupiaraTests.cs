using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    public sealed class IpupiaraTests
    {
        [Test]
        public void ItComesOutWhereTheOwnerSaid()
        {
            // cds 455.34, -1292.19 and 423.23, -1294.98, in metres of the Mata da Juçara.
            Assert.That(IpupiaraFight.RiseU, Is.EqualTo(455.34f + 480f).Within(0.01f));
            Assert.That(IpupiaraFight.RiseV, Is.EqualTo(-1292.19f + 540f + 1500f).Within(0.01f));
            Assert.That(IpupiaraFight.RiseYaw, Is.EqualTo(360f - 92.5f).Within(0.01f));
            Assert.That(IpupiaraFight.DiveU, Is.EqualTo(423.23f + 480f).Within(0.01f));
            Assert.That(IpupiaraFight.DiveV, Is.EqualTo(-1294.98f + 540f + 1500f).Within(0.01f));
            Assert.That(IpupiaraFight.DiveYaw, Is.EqualTo(360f - 93.1f).Within(0.01f));
        }

        [Test]
        public void ItsPlacesAreWhatTheyMustBe()
        {
            RegionData Load(string id) => JsonUtility.FromJson<RegionData>(File.ReadAllText(Path.Combine(Application.dataPath, "Zeldexile/Resources/World/Regions/" + id + ".json")));
            var field = new HeightField(RegionTerrain.Beside(Load(RegionIds.South), new HeightField(new RegionTerrain(Load(RegionIds.Valley)))));
            Assert.That(field.Height(IpupiaraFight.HomeU, IpupiaraFight.HomeV), Is.LessThan(-2.8f), "it waits in deep water");
            Assert.That(field.Height(IpupiaraFight.RiseU, IpupiaraFight.RiseV), Is.InRange(-2.2f, -0.8f), "it stands up in the shallows");
            Assert.That(field.Height(IpupiaraFight.DiveU, IpupiaraFight.DiveV), Is.InRange(-0.3f, 1.2f), "it goes under at the edge of the sand");
            Assert.That(field.Height(IpupiaraFight.ArenaU, IpupiaraFight.ArenaV), Is.InRange(0f, IpupiaraFight.Highest), "it fights on the beach");
            Assert.That(IpupiaraFight.InArena(IpupiaraFight.DiveU, IpupiaraFight.DiveV, 3), Is.True);
            Assert.That(IpupiaraFight.InArena(IpupiaraFight.HomeU, IpupiaraFight.HomeV), Is.False);
            Assert.That(IpupiaraFight.Leash, Is.GreaterThan(IpupiaraFight.Arena + 5f));
        }

        [Test]
        public void EveryDistanceHasAnAnswer()
        {
            foreach (var furious in new[] { false, true })
            for (var roll = 0.0; roll < 1.0; roll += 0.07)
            {
                for (var d = 0f; d <= IpupiaraFight.Blow(DeepMove.Bite).Far; d += 0.1f)
                    Assert.That(IpupiaraFight.Choose(d, 5f, null, 1f, furious, roll), Is.Not.Null, "a " + d + " m");
                for (var angle = 61f; angle <= 180f; angle += 7f)
                    Assert.That(IpupiaraFight.Choose(4f, angle, null, 1f, furious, roll), Is.EqualTo(DeepPlan.Tail).Or.EqualTo(DeepPlan.TailTwice));
                Assert.That(IpupiaraFight.Choose(4f, 0f, null, 99f, furious, roll), Is.EqualTo(DeepPlan.Ambush).Or.EqualTo(DeepPlan.Breach));
                Assert.That(IpupiaraFight.Choose(4f, 0f, DeepPlan.Breach, 99f, furious, roll), Is.EqualTo(DeepPlan.Ambush), "the show never comes twice in a row");
                if (!furious) Assert.That(IpupiaraFight.Choose(3f, 90f, null, 1f, false, roll), Is.EqualTo(DeepPlan.Tail), "two turns only when furious");
            }
        }

        [Test]
        public void EveryBlowWarnsFirstAndFitsItsClip()
        {
            foreach (DeepMove move in Enum.GetValues(typeof(DeepMove)))
            {
                var blow = IpupiaraFight.Blow(move);
                Assert.That(blow.Move, Is.EqualTo(move));
                Assert.That(blow.From, Is.GreaterThanOrEqualTo(0.55f), "time to answer");
                Assert.That(blow.To, Is.GreaterThan(blow.From).And.LessThan(blow.Seconds));
                Assert.That(blow.Far, Is.GreaterThan(blow.Near));
                Assert.That(IpupiaraFight.MoveOf((DeepPlan)(int)move), Is.EqualTo(move));
            }

            Assert.That(IpupiaraFight.MoveOf(DeepPlan.Ambush), Is.Null);
            Assert.That(IpupiaraFight.MoveOf(DeepPlan.Breach), Is.Null);
            foreach (var furious in new[] { false, true })
            {
                Assert.That(IpupiaraFight.Trembles(furious), Is.GreaterThan(IpupiaraFight.Settles + 0.4f));
                // Once the place is settled, a run of 6 m/s clears the hole before it bursts.
                Assert.That((IpupiaraFight.Settles + IpupiaraFight.BurstBreaks) * 6f, Is.GreaterThan(IpupiaraFight.BurstReach));
            }
        }

        [Test]
        public void ItIsTheStrongestAfterTheMapinguari()
        {
            Assert.That((int)EnemyFamily.Ipupiara, Is.GreaterThan((int)EnemyFamily.Troll), "saved journeys count families by number");
            Assert.That(EnemyStats.FamilyName(EnemyFamily.Ipupiara), Is.EqualTo("Ipupiara"));
            foreach (EnemyTier tier in Enum.GetValues(typeof(EnemyTier)))
            {
                foreach (var family in new[] { EnemyFamily.Goblin, EnemyFamily.Bugio, EnemyFamily.Slime, EnemyFamily.Flamirubu, EnemyFamily.Troll })
                    Assert.That(EnemyStats.HealthOf(family, tier), Is.LessThan(EnemyStats.HealthOf(EnemyFamily.Ipupiara, tier)), family + " " + tier);
                Assert.That(EnemyStats.HealthOf(EnemyFamily.Ipupiara, tier), Is.LessThan(EnemyStats.HealthOf(EnemyFamily.Mapinguari, tier)));
            }

            Assert.That(MaterialCatalog.Find("garra_de_ipupiara"), Is.Not.Null);
        }
    }
}
