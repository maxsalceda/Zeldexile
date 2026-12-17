using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class TravelGearTests
    {
        [UnityTest]
        public IEnumerator TravelKitFollowsWalkSprintDrawAndReturn()
        {
            var attack = PlayerInputReader.ScriptedAttackPress;
            var sheathe = PlayerInputReader.ScriptedSheathePress;
            try
            {
                PlayerInputReader.ScriptedAttackPress = PlayerInputReader.ScriptedSheathePress = false;
                yield return HeroRunway.Run(0.5f, false, Drive, maxFrames: 900);
            }
            finally
            {
                PlayerInputReader.ScriptedAttackPress = attack;
                PlayerInputReader.ScriptedSheathePress = sheathe;
            }
        }

        // HeroRunway samples after the final skeleton, presenter and secondary motion at 60 Hz.
        private static IEnumerator Drive(PlayerMotor motor, CharacterRig rig)
        {
            var presenter = motor.GetComponent<HeroPresenter>();
            var combat = presenter.Combat;
            combat.DrawGrabTime = () => presenter.DrawGrab;
            combat.SheatheReleaseTime = () => presenter.SheatheRelease;
            for (var i = 0; i < 45; i++) yield return null;
            Assert.That(combat.UsesSheath, Is.True);
            Assert.That(rig.Bag, Is.Not.Null, "The skinned hero has no satchel.");
            var pouch = rig.Bag.GetComponentInChildren<MeshRenderer>();
            var grip = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "Empunhadura");
            var socket = grip.parent;
            var sheath = socket.Find("Bainha");
            Assert.That(sheath, Is.Not.Null, "The hip socket needs a permanent scabbard alongside the sword.");
            var leather = sheath.GetComponentInChildren<MeshRenderer>();
            var rim = rig.GetComponentsInChildren<Renderer>().Single(r =>
                CharacterRig.Classify(r.name) == GearPart.ShieldBack && r.name.Contains("Aro"));
            Assert.That(pouch, Is.Not.Null);
            Assert.That(leather, Is.Not.Null);
            Assert.That(pouch.bounds.size.magnitude, Is.InRange(0.12f, 0.45f));
            var assembly = leather.bounds;
            foreach (var part in sheath.GetComponentsInChildren<MeshRenderer>()) assembly.Encapsulate(part.bounds);
            Assert.That(assembly.size.magnitude, Is.GreaterThan(0.35f));

            // The hips translate, pitch and twist in the sprint clip. Measure attachment drift
            // in their moving frame, including the frames where the hand changes parents.
            var belt = rig.Hips;
            var pin = belt.InverseTransformPoint(rig.Bag.position);
            var mount = belt.InverseTransformPoint(sheath.position);
            var direction = belt.InverseTransformDirection(sheath.forward);
            Assert.That(pin.x, Is.InRange(0.05f, 0.26f));
            Assert.That(mount.x, Is.InRange(-0.35f, -0.06f));
            var previous = rig.Bag.localRotation;
            var bagStep = 0f;
            var shieldGap = float.MaxValue;
            var beltGap = float.MaxValue;
            var seatError = 0f;
            var drift = 0f;
            Vector3 Center(Renderer part) => part.transform.TransformPoint(part.localBounds.center);
            void Sample()
            {
                Assert.That(pouch.enabled && pouch.gameObject.activeInHierarchy, Is.True, "Satchel disappeared.");
                Assert.That(leather.enabled && leather.gameObject.activeInHierarchy, Is.True, "Scabbard disappeared.");
                Assert.That(sheath.parent, Is.SameAs(socket));
                drift = Mathf.Max(drift, Vector3.Distance(belt.TransformPoint(pin), rig.Bag.position));
                drift = Mathf.Max(drift, Vector3.Distance(belt.TransformPoint(mount), sheath.position));
                Assert.That(Vector3.Angle(belt.TransformDirection(direction), sheath.forward), Is.LessThan(2f));
                bagStep = Mathf.Max(bagStep, Quaternion.Angle(previous, rig.Bag.localRotation));
                previous = rig.Bag.localRotation;
                Assert.That(grip.parent == socket, Is.EqualTo(!combat.SwordInHand), "Wrong grip parent.");
                if (combat.SwordInHand) return;
                seatError = Mathf.Max(seatError, Vector3.Distance(grip.position, sheath.position));
                Assert.That(Quaternion.Angle(grip.rotation, socket.rotation), Is.LessThan(0.2f));
                if (combat.Sword != PlayerCombat.SwordState.Sheathed) return;
                Assert.That(rim.enabled && rim.gameObject.activeInHierarchy, Is.True);
                // Distances between the visible pieces' centres, independent of character travel.
                var bag = Center(pouch);
                shieldGap = Mathf.Min(shieldGap, Vector3.Distance(rim.transform.position, bag));
                beltGap = Mathf.Min(beltGap, Vector3.Distance(Center(leather), bag));
            }

            foreach (var sprint in new[] { false, true })
            {
                PlayerInputReader.ScriptedMove = Vector2.up * (sprint ? 1f : 0.5f);
                PlayerInputReader.ScriptedSprint = sprint;
                var start = Quaternion.identity;
                var swing = 0f;
                for (var i = 0; i < 138; i++)
                {
                    yield return null;
                    Sample();
                    if (i < 42) continue;
                    if (i == 42) start = rig.Bag.localRotation;
                    swing = Mathf.Max(swing, Quaternion.Angle(start, rig.Bag.localRotation));
                    Assert.That(motor.IsGrounded && motor.Sprinting == sprint, Is.True);
                    Assert.That(motor.Velocity.z, Is.EqualTo(sprint ? 7f : 1.6f).Within(0.15f));
                    if (sprint) Assert.That(rig.Direct.Current, Is.SameAs(rig.Sprint));
                }
                Debug.Log($"Travel gear sprint={sprint} satchel swing={swing:F2} deg shield/bag={shieldGap:F3} m sheath/bag={beltGap:F3} m");
                Assert.That(swing, Is.InRange(0.2f, 34f), "The satchel should swing relative to its loops at steady speed.");
            }

            PlayerInputReader.ScriptedMove = Vector2.zero;
            PlayerInputReader.ScriptedSprint = false;
            for (var i = 0; i < 36; i++) { yield return null; Sample(); }
            PlayerInputReader.ScriptedAttackPress = true;
            for (var i = 0; i < 2; i++) { yield return null; Sample(); }
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Draw));
            while (combat.ClipRunning) { yield return null; Sample(); }
            Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Drawn));
            Assert.That(grip.IsChildOf(rig.WristR), Is.True);
            // Recover the weapon axis while exposed. The starter weapon may hide its blade
            // inside the scabbard and the old FBX can still contain disabled meshes.
            var weapon = grip.GetComponentsInChildren<Renderer>().Where(r => r.enabled)
                .Select(r => grip.InverseTransformPoint(Center(r)))
                .OrderByDescending(p => p.sqrMagnitude).First();
            Assert.That(grip.TransformVector(weapon).magnitude, Is.GreaterThan(0.15f));
            PlayerInputReader.ScriptedSheathePress = true;
            for (var i = 0; i < 2; i++) { yield return null; Sample(); }
            Assert.That(combat.CurrentClip, Is.EqualTo(PlayerCombat.ClipAction.Sheathe));
            while (combat.ClipRunning) { yield return null; Sample(); }
            Assert.That(combat.Sword, Is.EqualTo(PlayerCombat.SwordState.Sheathed));
            Assert.That(Vector3.Angle(grip.TransformVector(weapon), sheath.forward), Is.LessThan(8f), "Weapon misses the scabbard axis.");
            Assert.That(seatError, Is.LessThan(0.005f), "Hilt does not seat at the mouth.");
            Assert.That(drift, Is.LessThan(0.01f), "A belt attachment slipped off the hips.");
            Assert.That(bagStep, Is.LessThan(8f), "Satchel snapped between adjacent frames.");
            Assert.That(shieldGap, Is.GreaterThan(0.23f), "Shield centre too close to the pouch.");
            Assert.That(beltGap, Is.GreaterThan(0.21f), "Pouch and scabbard occupy the same hip.");
        }
    }
}
