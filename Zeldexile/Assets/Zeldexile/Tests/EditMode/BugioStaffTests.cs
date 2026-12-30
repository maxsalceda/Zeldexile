using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    public sealed class BugioStaffTests
    {
        [Test]
        public void EveryFormWarnsStrikesWithinItsClipAndEndsOnGuard()
        {
            foreach (var move in BugioStaff.All)
            {
                var last = 0f;
                foreach (var contact in move.Contacts)
                {
                    Assert.That(contact.At - last, Is.GreaterThanOrEqualTo(0.4f), move.Form + ": time to see it coming");
                    Assert.That(contact.At, Is.LessThan(move.Seconds - 0.5f), move.Form + ": time to answer it");
                    Assert.That(contact.Reach, Is.InRange(1.8f, 2.8f), move.Form.ToString());
                    last = contact.At;
                }

                Assert.That(move.Contacts.Sum(c => c.Force), Is.LessThanOrEqualTo(2f), move.Form.ToString());
                Assert.That(move.Advance(0f), Is.EqualTo(0f));
                Assert.That(move.Advance(move.Seconds + 1f), Is.EqualTo(move.Travel).Within(1e-4f));
            }

            Assert.That(BugioStaff.Of(StaffForm.Flip).Travel, Is.EqualTo(-1.9f * BugioStaff.Scale).Within(1e-3f));
            Assert.That(BugioStaff.Of(StaffForm.Vault).Travel, Is.EqualTo(2.6f * BugioStaff.Scale).Within(1e-3f));
        }

        [Test]
        public void ItNeverRepeatsAFormAndTheVaultNeedsAnOpenWay()
        {
            StaffForm last = StaffForm.None, before = StaffForm.None;
            var seen = new System.Collections.Generic.HashSet<StaffForm>();
            for (var i = 0; i < 400; i++)
            {
                var distance = 1f + i % 45 * 0.1f;
                var form = BugioStaff.Choose(distance, last, before, i % 3 != 0, i % 10 / 10f);
                if (distance <= 5.1f) Assert.That(form, Is.Not.EqualTo(StaffForm.None), "nothing to do at " + distance);
                if (form == StaffForm.None) continue;
                Assert.That(form, Is.Not.EqualTo(last).And.Not.EqualTo(before));
                Assert.That(BugioStaff.Within(form, distance, i % 3 != 0), Is.True, form + " at " + distance);
                if (i % 3 == 0) Assert.That(form, Is.Not.EqualTo(StaffForm.Vault));
                before = last;
                last = form;
                seen.Add(form);
            }

            Assert.That(seen.Count, Is.EqualTo(5));
        }

        [Test]
        public void EachFormReachesWhoeverStandsWhereItIsChosen()
        {
            for (var distance = 1.3f; distance < 5.1f; distance += 0.1f)
                foreach (var move in BugioStaff.All)
                {
                    if (!BugioStaff.Suits(move.Form, distance)) continue;
                    var contact = move.Contacts[0];
                    var share = move.Form == StaffForm.Vault ? BugioStaff.VaultShare(distance) : 1f;
                    var left = Math.Max(BugioStaff.Closest, distance - move.Advance(contact.At) * share);
                    Assert.That(left, Is.LessThanOrEqualTo(contact.Reach), move.Form + " from " + distance);
                }
        }

        [Test]
        public void EveryBandLivesInClosedWoods()
        {
            var data = JsonUtility.FromJson<RegionData>(File.ReadAllText("Assets/Zeldexile/Resources/World/Regions/vale_inicial.json"));
            var terrain = new RegionTerrain(data);
            var layers = ScatterCatalog.Default();
            var trees = new Scatterer(terrain, new HeightField(terrain), layers, Scatterer.ReservesOf(data)).Run().Where(p => ScatterCatalog.IsTree(layers[p.Layer].Id)).ToArray();
            foreach (var band in BugioSites.Of("vale_inicial"))
            {
                var here = terrain.Sample(band.U, band.V);
                Assert.That(here.Jungle, Is.GreaterThan(0.8f), band.Id);
                Assert.That(here.PathDistance, Is.GreaterThan(9f), band.Id + ": off the trail");
                var around = trees.Count(p => Math.Sqrt((p.U - band.U) * (p.U - band.U) + (p.V - band.V) * (p.V - band.V)) < 25);
                Assert.That(around, Is.GreaterThanOrEqualTo(24), band.Id + ": trees within 25 m");
                for (var a = 0; a < 12; a++)
                {
                    var h = terrain.Sample(band.U + (float)Math.Sin(a * Math.PI / 6) * 6f, band.V + (float)Math.Cos(a * Math.PI / 6) * 6f).H;
                    Assert.That(Math.Abs(h - here.H), Is.LessThan(2f), band.Id + ": level ground to fight on");
                }
            }
        }
    }
}
