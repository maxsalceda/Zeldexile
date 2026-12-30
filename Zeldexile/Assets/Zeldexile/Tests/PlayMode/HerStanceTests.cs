using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Tests
{
    /// <summary>Anahí standing with empty hands (HeroBearing.StandClip), and how every shoe of hers meets the ground: the drawn mesh is measured, not the bones.</summary>
    public sealed class HerStanceTests
    {
        private const float Fair = 0.006f;

        [UnityTest]
        public IEnumerator SheStandsHerOwnWayWithEmptyHands() => HeroRunway.Run(0f, false, Stands, 900, HeroRunway.Anahi);

        private static IEnumerator Stands(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) hero.Unequip(kind);
            for (var i = 0; i < 120; i++) yield return null;
            var direct = rig.Direct;
            Assert.That(direct.AtRest && direct.Weight > 0.99f, Is.True, "She settles into it by herself.");
            Assert.That(direct.Acting, Is.False, "Any gesture may interrupt it.");
            Assert.That(direct.Stand.Clip.Duration, Is.EqualTo(5.1f).Within(0.05f));

            // No waiting for the stance to end: the first frames of the stick already move her.
            var from = motor.transform.position;
            Pilot.ScriptedMove = Vector2.up * 0.5f;
            var frames = 0;
            while ((motor.transform.position - from).magnitude < 0.02f && frames < 60)
            {
                frames++;
                yield return null;
            }

            Assert.That(frames * Time.deltaTime, Is.LessThan(0.2f));
            for (var i = 0; i < 60; i++) yield return null;
            Assert.That(direct.Moving, Is.EqualTo(direct.Walk));
            Pilot.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 150; i++) yield return null;
            Assert.That(direct.AtRest, Is.True, "And back into it.");
        }

        /// <summary>A blow without a weapon has no clip of its own: the stance went on over it, and she hit without moving an arm.</summary>
        [UnityTest]
        public IEnumerator ABareHandedBlowTakesHerOutOfIt() => HeroRunway.Run(0f, false, Strikes, 600, HeroRunway.Anahi);

        private static IEnumerator Strikes(PlayerMotor motor, CharacterRig rig)
        {
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) motor.Character.Unequip(kind);
            for (var i = 0; i < 120; i++) yield return null;
            Assert.That(rig.Direct.AtRest && rig.Direct.Weight > 0.99f, Is.True, "She stands her own way first.");
            var animator = rig.GetComponentInParent<HeroPresenter>().Animator;
            var bones = rig.GetComponentInChildren<KayaRig>().Bones;
            float reach = 0f, at = 0f;
            animator.Play(ActionKind.Punch);
            Assert.That(animator.ActionPlaying, Is.True);
            while (animator.ActionPlaying)
            {
                foreach (var hand in new[] { "LeftHand", "RightHand" })
                {
                    var ahead = Vector3.Dot(bones[hand].position - motor.transform.position, motor.transform.forward);
                    if (ahead > reach) (reach, at) = (ahead, animator.ActionProgress);
                }

                yield return null;
            }

            Assert.That(reach, Is.GreaterThan(0.55f), "The fist never went out.");
            Assert.That(at, Is.EqualTo(0.37f).Within(0.14f), "The fist and the damage come apart.");
            for (var i = 0; i < 240; i++) yield return null;
            Assert.That(rig.Direct.AtRest, Is.True, "And back into it.");
        }

        [UnityTest]
        public IEnumerator KayaKeepsHisOwnStance() => HeroRunway.Run(0f, false, Keeps, 300);

        private static IEnumerator Keeps(PlayerMotor motor, CharacterRig rig)
        {
            for (var i = 0; i < 120; i++) yield return null;
            Assert.That(rig.Direct.Stand, Is.Null);
            Assert.That(rig.Direct.AtRest, Is.False);
        }

        /// <summary>The scabbard of a long blade and the shield hang from a cradle that is no child of the hips: they go up with the heels all the same.</summary>
        [UnityTest]
        public IEnumerator WhatHangsOnTheBackGoesUpWithTheHeels([Values("velha", "araraazul")] string shoes) =>
            HeroRunway.Run(0f, false, (motor, rig) => Hangs(motor, rig, shoes), 300, HeroRunway.Anahi);

        private static IEnumerator Hangs(PlayerMotor motor, CharacterRig rig, string shoes)
        {
            motor.Character.Wear(new ArmorPiece(ArmorCatalog.Find(shoes), ArmorSlot.Feet));
            var rest = rig.GetComponentInChildren<BackRest>(true);
            var lift = rig.GetComponentInChildren<HeelLift>(true);
            Assert.That(rest != null && lift != null, Is.True);
            float off = 0f, high = 0f;
            IEnumerator Read()
            {
                while (true)
                {
                    // Where the chest has it, once every pose is done.
                    var at = rest.transform.position;
                    var turn = rest.transform.rotation;
                    rest.Settle();
                    off = Mathf.Max(off, Vector3.Distance(at, rest.transform.position));
                    high = Mathf.Max(high, Mathf.Abs(lift.Raises));
                    rest.transform.SetPositionAndRotation(at, turn);
                    yield return null;
                }
            }

            for (var i = 0; i < 20; i++) yield return null;
            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            for (var i = 0; i < 60; i++) yield return null;
            Debug.Log($"COSTAS {shoes}: o corpo sobe ou desce {high * 1000f:F1} mm, as costas ficam a {off * 1000f:F2} mm do lugar");
            Assert.That(high, Is.GreaterThan(0.004f), "The shoe moves the body, or there is nothing to follow.");
            Assert.That(off, Is.LessThan(0.001f), "What is on the back stays behind.");
        }

        [UnityTest]
        public IEnumerator EveryShoeStandsOnItsHeelAndItsBall() => HeroRunway.Run(0f, false, Shoes, 1600, HeroRunway.Anahi);

        private static IEnumerator Shoes(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) hero.Unequip(kind);
            var gauge = new SoleGauge(kaya);
            SoleGauge.Reading[] now = null;
            var look = false;
            IEnumerator Read()
            {
                while (true)
                {
                    if (look) now = gauge.Read();
                    yield return null;
                }
            }

            rig.gameObject.AddComponent<MovementPoseSampler>().Frames = Read();
            foreach (var id in new[] { "velha", "basico", "vaqueiro", "frio", "corticeira", "jacaranda", "araraazul", "velha" })
            {
                hero.Wear(new ArmorPiece(ArmorCatalog.Find(id), ArmorSlot.Feet));
                yield return null;
                yield return null;
                gauge.Look();
                look = true;
                yield return null;
                yield return null;
                foreach (var foot in now) Assert.That(foot.Lowest, Is.EqualTo(0f).Within(0.012f), id + ": no hover and no sinking right after the change.");
                for (var i = 0; i < 90; i++) yield return null;
                for (var i = 0; i < 40; i++)
                {
                    foreach (var (foot, side) in new[] { (now[0], " esquerdo"), (now[1], " direito") })
                    {
                        Assert.That(foot.Heel, Is.EqualTo(0f).Within(Fair), id + side + ": salto");
                        Assert.That(foot.Front, Is.EqualTo(0f).Within(Fair), id + side + ": frente");
                    }

                    yield return null;
                }

                look = false;
            }
        }
    }
}
