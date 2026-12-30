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
    /// <summary>The Traje da Corticeira on both heroes (Tools/Anahi/corticeira, Tools/Kaya/corticeira): five pieces, a skirt or coat tails that move and, on Anahí, its own skin at the neckline.</summary>
    public sealed class CoralTreeOutfitTests
    {
        private static readonly string[] Five = { "corticeira_botas", "corticeira_calca", "corticeira_diadema", "corticeira_luvas", "corticeira_peitoral" };

        [UnityTest]
        public IEnumerator FivePiecesGoOnMoveAndComeOff() => HeroRunway.Run(0f, false, (motor, rig) => OnAndOff(motor, rig, true), 400, HeroRunway.Anahi);

        [UnityTest]
        public IEnumerator FivePiecesOfKayaGoOnMoveAndComeOff() => HeroRunway.Run(0f, false, (motor, rig) => OnAndOff(motor, rig, false), 400, HeroRunway.Kaya);

        private static IEnumerator OnAndOff(PlayerMotor motor, CharacterRig rig, bool anahi)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            for (var i = 0; i < 10; i++) yield return null;
            string Skin() => string.Join(" ", kaya.Renderer("corpo").sharedMaterials.Select(m => m.mainTexture.name).OrderBy(n => n));
            string[] Drawn() => kaya.Pieces.Where(id => kaya.Renderer(id).enabled && id.StartsWith("corticeira")).OrderBy(id => id).ToArray();
            var own = Skin();
            Assert.That(Drawn(), Is.Empty);
            Assert.That(kaya.Skirt, Is.Null);

            foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot))) hero.GiveArmor(new ArmorPiece(ArmorCatalog.CoralTree, slot), true);
            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(Drawn(), Is.EqualTo(Five), "The strap only comes with a shield.");
            if (anahi) Assert.That(Skin(), Does.Contain("anahi_corpo_lisa_cor"), "The neckline shows skin, not her underclothes.");
            else Assert.That(Skin(), Is.EqualTo(own), "His vest is open on his own chest.");
            foreach (var id in Five)
            {
                var skin = kaya.Renderer(id);
                Assert.That(skin.bones.All(b => b != null && kaya.Bones[b.name] == b), Is.True, id + " hangs on the hero's own bones.");
                Assert.That(skin.sharedMaterials.All(m => m != null && m.mainTexture != null), Is.True, id + " has its texture.");
                var weights = skin.sharedMesh.boneWeights;
                Assert.That(weights.Count(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.01f), Is.Zero, id);
            }

            Assert.That(kaya.Skirt, Is.Not.Null, "The skirt moves.");
            var tip = kaya.Bones["Saia05_4"];
            var hips = kaya.Bones["Hips"];
            Assert.That(hips.position.y - tip.position.y, Is.InRange(0.25f, 0.8f), "It hangs below the belt.");
            Assert.That(kaya.Skirt.Resets, Is.Zero);

            foreach (ArmorSlot slot in new[] { ArmorSlot.Head, ArmorSlot.Hands, ArmorSlot.Feet }) hero.TakeOff(slot);
            hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Body));
            hero.Wear(new ArmorPiece(ArmorCatalog.OldClothes, ArmorSlot.Legs));
            yield return null;
            yield return null;
            Assert.That(Drawn(), Is.Empty);
            Assert.That(Skin(), Is.EqualTo(own), "The everyday skin comes back.");
        }
    }
}
