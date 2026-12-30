using System.Collections;
using System.Collections.Generic;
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
    /// <summary>The hands stay out of the body and of every garment there is (BodyClearance), measured on the drawn meshes. A new set is tested by being in the catalogue.</summary>
    public sealed class HandRoomTests
    {
        [UnityTest]
        public IEnumerator KayaHandsStayOutOfEveryGarment() => HeroRunway.Run(0f, false, Wardrobe, 6000);

        [UnityTest]
        public IEnumerator AnahiHandsStayOutOfEveryGarment() => HeroRunway.Run(0f, false, Wardrobe, 6000, HeroRunway.Anahi);

        private static IEnumerator Wardrobe(PlayerMotor motor, CharacterRig rig)
        {
            var hero = motor.Character;
            var kaya = rig.GetComponent<KayaRig>();
            foreach (var kind in new[] { GearKind.Weapon, GearKind.Shield }) hero.Unequip(kind);
            var gauge = new HandGauge(kaya);
            HandGauge.Reading[] now = null;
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
            var bad = new List<string>();
            foreach (var set in ArmorCatalog.All.Where(s => ArmorCatalog.SlotsOf(s).Any(slot => KayaBody.Garment(kaya.Hero, slot, new ArmorPiece(s, slot)) != null)))
            {
                foreach (var slot in ArmorCatalog.SlotsOf(set)) hero.Wear(new ArmorPiece(set, slot));
                yield return null;
                yield return null;
                gauge.Look();
                foreach (var (name, tilt, run, settle) in new[] { ("parado", 0f, false, 70), ("anda", 0.5f, false, 50), ("corre", 1f, true, 50), ("volta", 0f, false, 0) })
                {
                    // The runway is short: every pace starts from the same place.
                    motor.GetComponent<CharacterController>().enabled = false;
                    motor.transform.position = motor.transform.parent.position + Vector3.up * 0.03f;
                    motor.GetComponent<CharacterController>().enabled = true;
                    Pilot.ScriptedMove = Vector2.up * tilt;
                    Pilot.ScriptedSprint = run;
                    for (var i = 0; i < settle; i++) yield return null;
                    look = true;
                    yield return null;
                    var deep = 0f;
                    var inside = "";
                    for (var i = 0; i < 40; i++)
                    {
                        deep = Mathf.Max(deep, Mathf.Max(now[0].Deep, now[1].Deep));
                        for (var h = 0; h < 2; h++)
                            if (now[h].In) inside += $" {i}{(h == 0 ? "e" : "d")} {now[h].Deep * 1000f:F0} mm {now[h].Share * 100f:F0}% {now[h].Where};";
                        yield return null;
                    }

                    look = false;
                    // The proof the gauge rests on: the middle of a thigh is inside whatever he wears.
                    foreach (var leg in new[] { "Left", "Right" })
                    {
                        var middle = gauge.Winding(Vector3.Lerp(kaya.Bones[leg + "UpLeg"].position, kaya.Bones[leg + "Leg"].position, 0.4f));
                        if (middle < 0.7f) bad.Add($"{set.Id} {name}: the {leg} thigh does not close ({middle:F2})");
                    }

                    Debug.Log($"[folga] {kaya.Hero.Id} {set.Id} {name}: {deep * 1000f:F1} mm");
                    if (inside != "") bad.Add($"{set.Id} {name}:{inside}");
                }
            }

            Assert.That(bad, Is.Empty);
        }
    }
}
