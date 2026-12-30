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
    /// <summary>The Traje do Jacarandá on Anahí (Tools/Anahi/jacaranda) and on Kaya (Tools/Kaya/jacaranda). Hers: five pieces, heels that raise her, a short skirt of its own that does not mix with the Corticeira's.</summary>
    public sealed class JacarandaOutfitTests
    {
        private static readonly string[] Five = { "jacaranda_botas", "jacaranda_calca", "jacaranda_chapeu", "jacaranda_luvas", "jacaranda_peitoral" };

        [UnityTest]
        public IEnumerator FivePiecesGoOnMoveAndComeOff() => HeroRunway.Run(0f, false, OnAndOff, 500, HeroRunway.Anahi);

        private static IEnumerator OnAndOff(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 60; i++) yield return null;
            string[] Drawn() => kaya.Pieces.Where(id => kaya.Renderer(id).enabled && id.StartsWith("jacaranda")).OrderBy(id => id).ToArray();
            var hips = kaya.Bones["Hips"];
            // The ankles, not the hips: the pose at rest breathes and settles, the feet stay. Read once the pose is finished, as drawn.
            var drawn = 0f;
            IEnumerator Read()
            {
                while (true)
                {
                    drawn = Mathf.Min(kaya.Bones["LeftFoot"].position.y, kaya.Bones["RightFoot"].position.y) - motor.transform.position.y;
                    yield return null;
                }
            }

            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            for (var i = 0; i < 2; i++) yield return null;
            var flat = drawn;
            var thin = kaya.Sole;
            Assert.That(Drawn(), Is.Empty);

            Dress(hero, ArmorCatalog.CoralTree);
            for (var i = 0; i < 20; i++) yield return null;
            var petals = kaya.Skirt;
            Assert.That(petals, Is.Not.Null);

            Dress(hero, ArmorCatalog.Jacaranda);
            for (var i = 0; i < 60; i++) yield return null;
            Assert.That(Drawn(), Is.EqualTo(Five.Append("jacaranda_cabelo").OrderBy(id => id)), "Her horse tail comes out under the brim; the strap only comes with a shield.");
            foreach (var id in Five)
            {
                var skin = kaya.Renderer(id);
                Assert.That(skin.bones.All(b => b != null && kaya.Bones[b.name] == b), Is.True, id + " hangs on the hero's own bones.");
                Assert.That(skin.sharedMaterials.All(m => m != null && m.mainTexture != null), Is.True, id + " has its texture.");
                Assert.That(skin.sharedMesh.boneWeights.Count(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f), Is.Zero, id);
            }

            Assert.That(kaya.Skirt, Is.Not.Null.And.Not.SameAs(petals), "Each skirt moves on its own bones.");
            Assert.That(kaya.Skirt.Worn, Is.True);
            Assert.That(petals.Worn, Is.False);
            Assert.That(hips.position.y - kaya.Bones["Pregas05_2"].position.y, Is.InRange(0.08f, 0.35f), "Short, and below the belt.");
            Assert.That(kaya.Skirt.Resets, Is.Zero);
            Assert.That(kaya.Sole - thin, Is.GreaterThan(0.02f), "Heels are taller than her own sandals.");
            Assert.That(drawn - flat, Is.EqualTo(kaya.Sole - thin).Within(0.012f), "The heels raise her.");

            Dress(hero, ArmorCatalog.CoralTree);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Drawn(), Is.Empty);
            Assert.That(kaya.Skirt, Is.SameAs(petals), "The first skirt comes back.");
        }

        [UnityTest]
        public IEnumerator TheMageOfKayaGoesOnMovesAndComesOff() => HeroRunway.Run(0f, false, Mage, 400, HeroRunway.Kaya);

        private static IEnumerator Mage(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            string[] Drawn() => kaya.Pieces.Where(id => kaya.Renderer(id).enabled && id.StartsWith("jacaranda")).OrderBy(id => id).ToArray();
            Dress(hero, ArmorCatalog.CoralTree);
            for (var i = 0; i < 20; i++) yield return null;
            var tails = kaya.Skirt;
            Assert.That(tails, Is.Not.Null);

            Dress(hero, ArmorCatalog.Jacaranda);
            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(Drawn(), Is.EqualTo(Five.Append("jacaranda_cabelo").OrderBy(id => id)), "The hair lies under the hat; the strap only comes with a shield.");
            Assert.That(kaya.Renderer("cabelo").enabled, Is.False, "One head of hair at a time.");
            foreach (var id in Drawn())
            {
                var skin = kaya.Renderer(id);
                Assert.That(skin.bones.All(b => b != null && kaya.Bones[b.name] == b), Is.True, id + " hangs on the hero's own bones.");
                Assert.That(skin.sharedMaterials.All(m => m != null && m.mainTexture != null), Is.True, id + " has its texture.");
                Assert.That(skin.sharedMesh.boneWeights.Count(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f), Is.Zero, id);
            }

            Assert.That(kaya.Skirt, Is.Not.Null.And.Not.SameAs(tails), "The coat moves on its own bones.");
            Assert.That(kaya.Skirt.GoesRound, Is.True, "A sheath hangs over it.");
            Assert.That(tails.Worn, Is.False);
            Assert.That(kaya.Bones["Hips"].position.y - kaya.Bones["Casaco05_4"].position.y, Is.InRange(0.25f, 0.6f), "It reaches the knees.");
            Assert.That(kaya.Skirt.Resets, Is.Zero);
            Assert.That(motor.WaveKit?.Invoke() ?? false, Is.False, "The run as a wave is Anahí's.");

            hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Head));
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(kaya.Renderer("cabelo").enabled, Is.True, "Without the hat his own hair is back.");
            Dress(hero, ArmorCatalog.CoralTree);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Drawn(), Is.Empty);
            Assert.That(kaya.Skirt, Is.SameAs(tails), "The tails come back.");
        }

        private static void Dress(PlayerCharacter hero, ArmorSetDefinition set)
        {
            foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot))) hero.Wear(new ArmorPiece(set, slot));
        }
    }
}
