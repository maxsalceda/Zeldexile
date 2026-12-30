using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    /// <summary>
    /// The end of a stop from the run, let go of at any point of the stride: with the body already standing, the boot left behind
    /// used to be 12 cm further on from one frame to the next, and its knee with it (29 December 2026).
    /// </summary>
    public sealed class StopFeetTests
    {
        [UnityTest]
        public IEnumerator NoFootLeapsOnceHeStands([Values(HeroRunway.Kaya, HeroRunway.Anahi)] string hero) =>
            HeroRunway.Run(0f, false, Stops, 4000, hero);

        private static IEnumerator Stops(PlayerMotor motor, CharacterRig rig)
        {
            var start = motor.transform.position;
            var stood = 0;
            for (var stop = 0; stop < 24; stop++)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                motor.StandAt(start, 0f);
                // Two dozen runs in a row empty the bar, and without it he only walks.
                motor.Character.Stamina.Refill();
                for (var i = 0; i < 45; i++) yield return null;
                PlayerInputReader.ScriptedMove = Vector2.up;
                PlayerInputReader.ScriptedSprint = true;
                for (var i = 0; i < 50 + stop; i++) yield return null;
                Assert.That(motor.Velocity.z, Is.GreaterThan(5f), $"Stop {stop} is not from a run.");
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                Vector3 place = motor.transform.position, left = rig.AnkleL.position, right = rig.AnkleR.position, paceL = Vector3.zero, paceR = Vector3.zero;
                for (var i = 0; i < 60; i++)
                {
                    yield return null;
                    Vector3 goneL = rig.AnkleL.position - left, goneR = rig.AnkleR.position - right;
                    if (i > 1 && Vector3.Distance(motor.transform.position, place) < 0.004f)
                    {
                        stood++;
                        Assert.That((goneL - paceL).magnitude, Is.LessThan(0.065f), $"The left foot leaps, stop {stop}, frame {i}.");
                        Assert.That((goneR - paceR).magnitude, Is.LessThan(0.065f), $"The right foot leaps, stop {stop}, frame {i}.");
                    }

                    (place, left, right, paceL, paceR) = (motor.transform.position, rig.AnkleL.position, rig.AnkleR.position, goneL, goneR);
                }
            }

            Assert.That(stood, Is.GreaterThan(400), "He does come to a stand.");
        }
    }
}
