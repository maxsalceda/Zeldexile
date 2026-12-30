using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>Anahí with one hair and with the other: one head of hair at a time, under every hat, and nothing of her moves for it.</summary>
    public sealed class HairstyleSwitchTests
    {
        private string _before;

        /// <summary>A hairstyle belongs to a hero: the one being played has to be her.</summary>
        [SetUp]
        public void PlayHer()
        {
            _before = Heroes.Current.Id;
            Heroes.Pick(Heroes.Anahi.Id);
        }

        [TearDown]
        public void GiveBack() => Heroes.Pick(_before);

        [UnityTest]
        public IEnumerator OneHeadOfHairAtATimeWithEverySet() => HeroRunway.Run(0f, false, Sets, 500, HeroRunway.Anahi);

        private static IEnumerator Sets(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            string[] Drawn(string place) => kaya.Pieces.Where(id => id.Contains(place) && kaya.Renderer(id).enabled).ToArray();
            var tail = kaya.Hair;
            Assert.That(Drawn("cabelo"), Is.EqualTo(new[] { "cabelo" }), "She comes with the horse tail.");

            hero.TryHair(Hairstyles.Loose);
            yield return null;
            yield return null;
            Assert.That(Drawn("cabelo"), Is.EqualTo(new[] { "cabelo_solto" }));
            Assert.That(kaya.Hair, Is.Not.SameAs(tail));
            Assert.That(kaya.Hair.enabled && !tail.enabled, "Only the hair that is seen moves.");
            Assert.That(kaya.Hair.Bones, Is.GreaterThan(100));

            void Dress(ArmorSetDefinition set, params ArmorSlot[] slots)
            {
                foreach (var slot in slots) hero.Wear(new ArmorPiece(set, slot));
            }

            foreach (var (set, slots, hair, hat) in new[]
            {
                (ArmorCatalog.Find("vaqueiro"), new[] { ArmorSlot.Head }, "vaqueiro_cabelo_solto", (string)null),
                (ArmorCatalog.BlueMacaw, new[] { ArmorSlot.Body }, "araraazul_cabelo_solto_vaqueiro_chapeu", null),
                (ArmorCatalog.Find("corticeira"), new[] { ArmorSlot.Head, ArmorSlot.Body }, "cabelo_solto", "corticeira_diadema_solto"),
                (ArmorCatalog.Jacaranda, new[] { ArmorSlot.Head, ArmorSlot.Body }, "cabelo_solto", "jacaranda_chapeu_solto"),
            })
            {
                Dress(set, slots);
                for (var i = 0; i < 3; i++) yield return null;
                Assert.That(Drawn("cabelo"), Is.EqualTo(new[] { hair }), set.Id);
                if (hat != null) Assert.That(Drawn(hat.Replace("_solto", "")), Is.EqualTo(new[] { hat }), set.Id + ": the one fitted to this hair.");
                Assert.That(kaya.TailHeld, Is.Zero, "No hat holds a tail she does not have.");
            }

            hero.TryHair(null);
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(kaya.Hair, Is.SameAs(tail));
            Assert.That(tail.enabled);
            Assert.That(Drawn("cabelo"), Is.EqualTo(new[] { "jacaranda_cabelo" }), "The tail is back, under the hat of the moment.");
            Assert.That(Drawn("jacaranda_chapeu"), Is.EqualTo(new[] { "jacaranda_chapeu" }));
        }

        [UnityTest]
        public IEnumerator HangingItMovesNothingOfHers() => HeroRunway.Run(1f, true, Still, 500, HeroRunway.Anahi);

        private static IEnumerator Still(PlayerMotor motor, CharacterRig rig)
        {
            var kaya = rig.GetComponent<KayaRig>();
            // In the middle of a run, far from the pose the hair is measured on.
            for (var i = 0; i < 40; i++) yield return null;
            var bones = kaya.Bones.Values.Where(b => b != null).ToArray();
            var before = bones.Select(b => (b.position, b.rotation)).ToArray();
            kaya.WearHair(Hairstyles.Loose);
            for (var i = 0; i < bones.Length; i++)
            {
                Assert.That((bones[i].position - before[i].position).magnitude, Is.LessThan(1e-4f), bones[i].name);
                Assert.That(Quaternion.Angle(bones[i].rotation, before[i].rotation), Is.LessThan(0.1f), bones[i].name);
            }

            var head = kaya.Bones["Head"];
            foreach (var name in new[] { "SoltoFranja1_1", "SoltoLateralE_1" })
                Assert.That((kaya.Bones[name].position - head.position).magnitude, Is.LessThan(0.3f), name + " hangs from the head.");
        }
    }
}
