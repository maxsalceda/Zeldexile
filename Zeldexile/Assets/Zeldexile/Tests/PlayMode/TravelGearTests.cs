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
        public IEnumerator TravelKitFollowsWalkSprintDrawAndReturn([Values(HeroRunway.Kaya, HeroRunway.Meshy)] string model)
        {
            var attack = PlayerInputReader.ScriptedAttackPress;
            var sheathe = PlayerInputReader.ScriptedSheathePress;
            try
            {
                PlayerInputReader.ScriptedAttackPress = PlayerInputReader.ScriptedSheathePress = false;
                yield return HeroRunway.Run(0.5f, false, (motor, rig) => Drive(motor, rig, model == HeroRunway.Meshy), maxFrames: 900, model: model);
            }
            finally
            {
                PlayerInputReader.ScriptedAttackPress = attack;
                PlayerInputReader.ScriptedSheathePress = sheathe;
            }
        }

        // HeroRunway samples after the final skeleton, presenter and secondary motion at 60 Hz.
        private static IEnumerator Drive(PlayerMotor motor, CharacterRig rig, bool satchel)
        {
            var presenter = motor.GetComponent<HeroPresenter>();
            var combat = presenter.Combat;
            combat.DrawGrabTime = () => presenter.DrawGrab;
            combat.SheatheReleaseTime = () => presenter.SheatheRelease;
            motor.Character.TakeUpArms();
            for (var i = 0; i < 45; i++) yield return null;
            Assert.That(combat.UsesSheath, Is.True);
            // The old body always has its satchel; Kaya starts without accessories, with only the arms he takes up.
            Assert.That(rig.Bag != null, Is.EqualTo(satchel), "Satchel on the body.");
            var pouch = satchel ? rig.Bag.GetComponentInChildren<MeshRenderer>() : null;
            var grip = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "Empunhadura");
            var socket = grip.parent;
            var sheath = socket.Find("Bainha");
            Assert.That(sheath, Is.Not.Null, "The hip socket needs a permanent scabbard alongside the sword.");
            var leather = sheath.GetComponentInChildren<MeshRenderer>();
            var rim = rig.GetComponentsInChildren<Renderer>().Single(r =>
                CharacterRig.Classify(r.name) == GearPart.ShieldBack && r.name.Contains("Aro"));
            Assert.That(leather, Is.Not.Null);
            if (satchel)
            {
                Assert.That(pouch, Is.Not.Null);
                Assert.That(pouch.bounds.size.magnitude, Is.InRange(0.12f, 0.45f));
            }
            var assembly = leather.bounds;
            foreach (var part in sheath.GetComponentsInChildren<MeshRenderer>()) assembly.Encapsulate(part.bounds);
            Assert.That(assembly.size.magnitude, Is.GreaterThan(0.35f));

            // The hips translate, pitch and twist in the sprint clip. Measure attachment drift
            // in their moving frame, including the frames where the hand changes parents.
            var belt = rig.Hips;
            var pin = satchel ? belt.InverseTransformPoint(rig.Bag.position) : Vector3.zero;
            var mount = belt.InverseTransformPoint(sheath.position);
            var direction = belt.InverseTransformDirection(sheath.forward);
            if (satchel) Assert.That(pin.x, Is.InRange(0.05f, 0.26f));
            Assert.That(mount.x, Is.InRange(-0.35f, -0.06f));
            var previous = satchel ? rig.Bag.localRotation : Quaternion.identity;
            var bagStep = 0f;
            var shieldGap = float.MaxValue;
            var beltGap = float.MaxValue;
            var seatError = 0f;
            float drift = 0f, aside = 0f;
            var met = 0f;
            Vector3 Center(Renderer part) => part.transform.TransformPoint(part.localBounds.center);
            void Sample()
            {
                Assert.That(leather.enabled && leather.gameObject.activeInHierarchy, Is.True, "Scabbard disappeared.");
                Assert.That(sheath.parent, Is.SameAs(socket));
                var off = Vector3.Distance(belt.TransformPoint(mount), sheath.position);
                var lean = Vector3.Angle(belt.TransformDirection(direction), sheath.forward);
                // Kaya's swings out from the hip to the hand that draws or sheathes (HeroPresenter.FollowSheath), and only then.
                if (!satchel && combat.ClipRunning && combat.CurrentClip is PlayerCombat.ClipAction.Draw or PlayerCombat.ClipAction.Sheathe)
                {
                    met = Mathf.Max(met, off);
                    Assert.That(off, Is.LessThan(0.12f), "The scabbard leaves the belt.");
                    Assert.That(lean, Is.LessThan(35f), "The scabbard turns off the belt.");
                }
                else
                {
                    // In a run the hilt is held a little out, clear of the thigh that comes up (HiltAside), and settles after it.
                    if (motor.Sprinting || Mathf.Abs(motor.Velocity.z) > 2f) aside = Mathf.Max(aside, off);
                    else if (aside == 0f) drift = Mathf.Max(drift, off);
                    Assert.That(lean, Is.LessThan(4f));
                }
                if (satchel)
                {
                    Assert.That(pouch.enabled && pouch.gameObject.activeInHierarchy, Is.True, "Satchel disappeared.");
                    drift = Mathf.Max(drift, Vector3.Distance(belt.TransformPoint(pin), rig.Bag.position));
                    bagStep = Mathf.Max(bagStep, Quaternion.Angle(previous, rig.Bag.localRotation));
                    previous = rig.Bag.localRotation;
                }
                Assert.That(grip.parent == socket, Is.EqualTo(!combat.SwordInHand), "Wrong grip parent.");
                if (combat.SwordInHand) return;
                seatError = Mathf.Max(seatError, Vector3.Distance(grip.position, sheath.position));
                Assert.That(Quaternion.Angle(grip.rotation, socket.rotation), Is.LessThan(0.2f));
                if (combat.Sword != PlayerCombat.SwordState.Sheathed) return;
                Assert.That(rim.enabled && rim.gameObject.activeInHierarchy, Is.True);
                if (!satchel) return;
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
                    if (satchel)
                    {
                        if (i == 42) start = rig.Bag.localRotation;
                        swing = Mathf.Max(swing, Quaternion.Angle(start, rig.Bag.localRotation));
                    }
                    Assert.That(motor.IsGrounded && motor.Sprinting == sprint, Is.True);
                    Assert.That(motor.Velocity.z, Is.EqualTo(sprint ? 7f : 1.6f).Within(0.15f));
                    if (sprint) Assert.That(rig.Direct.Current, Is.SameAs(rig.Sprint));
                }
                if (!satchel) continue;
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
            Debug.Log($"Travel gear: hilt off its seat {seatError * 1000f:F2} mm, drift off the hips {drift * 1000f:F2} mm, out to the hand {met * 1000f:F0} mm, satchel {satchel}");
            Assert.That(seatError, Is.LessThan(0.005f), "Hilt does not seat at the mouth.");
            Assert.That(drift, Is.LessThan(0.01f), "A belt attachment slipped off the hips.");
            Assert.That(aside, Is.LessThan(0.025f), "The scabbard flaps off the hip in the run.");
            if (!satchel)
            {
                Assert.That(met, Is.GreaterThan(0.02f), "The scabbard does not come out to the hand.");
                yield break;
            }

            Assert.That(bagStep, Is.LessThan(8f), "Satchel snapped between adjacent frames.");
            Assert.That(shieldGap, Is.GreaterThan(0.23f), "Shield centre too close to the pouch.");
            Assert.That(beltGap, Is.GreaterThan(0.21f), "Pouch and scabbard occupy the same hip.");
        }
    }
}
