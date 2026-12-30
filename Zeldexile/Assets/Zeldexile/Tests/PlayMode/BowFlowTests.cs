using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class BowFlowTests
    {
        private Gamepad _pad, _previous;
        private Projectile _shot;

        [UnityTest]
        public IEnumerator DrawStrafeShootAndLowerTheBow()
        {
            _previous = Gamepad.current;
            _pad = InputSystem.AddDevice<Gamepad>();
            return HeroRunway.Run(0f, false, Drive, maxFrames: 300);
        }

        [TearDown]
        public void CleanUp()
        {
            if (_shot != null) Object.Destroy(_shot.gameObject);
            if (_pad != null && _pad.added) InputSystem.RemoveDevice(_pad);
            if (_previous != null && _previous.added) _previous.MakeCurrent();
        }

        // The nock sits above the left hand. Measure indexed cord vertices
        // beside the arrow in local bow space, independent of string tension.
        private static float StringDepth(Mesh mesh)
        {
            var points = mesh.vertices;
            var depth = 0f;
            foreach (var i in mesh.triangles)
            {
                var p = points[i];
                if (Mathf.Abs(p.x + 0.021f) < 0.006f && Mathf.Abs(p.y - 0.046f) < 0.006f)
                    depth = Mathf.Max(depth, -p.z);
            }
            return depth;
        }

        private IEnumerator Drive(PlayerMotor motor, CharacterRig rig)
        {
            // Let the new device drive the stick as well as the trigger. HeroRunway restores
            // the original scripted input and advances this enumerator after LateUpdate.
            PlayerInputReader.ScriptedMove = null;
            var hero = motor.Character;
            var combat = motor.GetComponent<PlayerCombat>();
            var animator = motor.GetComponent<CharacterAnimator>();
            combat.Acted += kind => animator.Play(kind);
            var bow = new WeaponInstance(WeaponCatalog.ForTier(WeaponClass.Bow, 0));
            Assert.That(hero.GiveWeapon(bow, equip: true, silent: true), Is.True);
            Assert.That(hero.Bow, Is.SameAs(bow));
            Assert.That(motor.CameraRig, Is.Null);
            Assert.That(motor.Targeting, Is.Null);
            Assert.That(combat.ViewCamera, Is.Null);
            for (var i = 0; i < 30; i++) yield return null;
            var parts = rig.GetComponentsInChildren<MeshRenderer>(true);
            var hand = parts.Single(r => CharacterRig.Classify(r.name) == GearPart.BowHand && r.transform.Find("Flecha") != null);
            var arrow = hand.transform.Find("Flecha").GetComponent<MeshRenderer>();
            var limbs = hand.GetComponent<MeshFilter>().sharedMesh;
            bool Visible(Renderer r) => r.enabled && r.gameObject.activeInHierarchy;
            bool OnBack() => rig.GetComponentsInChildren<Renderer>(true).Any(r => Visible(r) && CharacterRig.Classify(r.name) == GearPart.BowBack);
            float HipYaw() => Mathf.DeltaAngle(0f, rig.Hips.localEulerAngles.y);
            var rest = HipYaw();
            var brace = StringDepth(limbs);
            Assert.That(!OnBack() && !Visible(hand) && !Visible(arrow), Is.True, "He carries no bow until he aims.");
            Assert.That(brace, Is.InRange(0.10f, 0.23f));

            var aim = new GamepadState { rightTrigger = 1f };
            InputSystem.QueueStateEvent(_pad, aim);
            for (var i = 0; i < 50; i++) yield return null;
            Assert.That(combat.Aiming && animator.Aiming, Is.True);
            Assert.That(Visible(hand) && Visible(arrow) && !OnBack(), Is.True);
            var draw = StringDepth(limbs);
            Assert.That(draw - brace, Is.GreaterThan(0.16f), "The string never moved towards the cheek.");
            Assert.That(-arrow.transform.localPosition.z, Is.EqualTo(draw).Within(0.01f));
            Assert.That(arrow.localBounds.size.z, Is.GreaterThan(0.5f));

            var worstAim = 0f;
            var worstGap = 0f;
            var worstBend = 0f;
            var skeleton = rig.Direct.Skeleton;
            var knuckle = skeleton.Bones[skeleton.IndexOf("RightHandMiddle1")];
            var high = float.MinValue;
            var low = float.MaxValue;
            foreach (var sign in new[] { 1f, -1f })
            {
                var start = motor.transform.position;
                var strafe = aim;
                strafe.leftStick = Vector2.right * (sign * 0.56f);
                InputSystem.QueueStateEvent(_pad, strafe);
                for (var i = 0; i < 44; i++)
                {
                    yield return null;
                    Assert.That(motor.IsGrounded && combat.Aiming, Is.True);
                    Assert.That(Vector3.Angle(motor.transform.forward, Vector3.forward), Is.LessThan(2f), "Strafing steered the shot.");
                    Assert.That(Visible(hand) && Visible(arrow) && !OnBack(), Is.True);
                    Assert.That(Vector3.Distance(hand.transform.position, rig.WristL.position), Is.LessThan(0.11f));
                    Assert.That(Vector3.Distance(arrow.transform.position, rig.WristR.position), Is.LessThan(0.12f));
                    Assert.That(Vector3.Distance(rig.WristR.position, rig.Head.position), Is.LessThan(0.18f));
                    Assert.That(rig.WristL.position.z - rig.WristR.position.z, Is.GreaterThan(0.24f));
                    // At level aim the arrow should be pinched between the fingers,
                    // not hovering above the draw hand at forehead height.
                    var hook = rig.WristR.TransformPoint(rig.BowHook);
                    worstGap = Mathf.Max(worstGap, Vector3.Distance(hook, arrow.transform.position));
                    worstBend = Mathf.Max(worstBend, Vector3.Angle(rig.WristR.position - rig.ElbowR.position,
                        knuckle.position - rig.WristR.position));
                    var grip = rig.WristL.TransformPoint(rig.BowGrip);
                    Assert.That(Vector3.Distance(grip, hand.transform.position), Is.LessThan(0.012f));
                    worstAim = Mathf.Max(worstAim, Vector3.Angle(arrow.transform.forward, Vector3.forward));
                    low = Mathf.Min(low, HipYaw());
                    high = Mathf.Max(high, HipYaw());
                }
                var travel = motor.transform.position - start;
                Assert.That(sign * travel.x, Is.GreaterThan(0.45f), "The gamepad did not produce a side step.");
                Assert.That(Mathf.Abs(travel.z), Is.LessThan(0.05f));
            }
            Debug.Log($"Bow draw={draw:F3} m, hip yaw={low:F1}..{high:F1} deg, max arrow deviation={worstAim:F1} deg, nock gap={worstGap:F4} m, wrist bend={worstBend:F1} deg");
            Assert.That(worstGap, Is.LessThan(0.012f), "The nock left the string hand.");
            Assert.That(worstBend, Is.LessThan(48f), "The string hand bent across the forearm.");
            Assert.That(low, Is.GreaterThan(6f));
            Assert.That(high, Is.LessThan(39f));
            Assert.That(high - low, Is.GreaterThan(2f), "The hips never transferred weight across the stance.");
            Assert.That(worstAim, Is.LessThan(3f));

            // Fire while moving left, then keep aiming. The same shot must unload the
            // string, release the hand and send one arrow down the runway.
            var arrows = hero.Arrows;
            var durability = bow.Durability;
            var anchor = rig.WristR.position - rig.Head.position;
            var existing = Object.FindObjectsByType<Projectile>();
            var fire = new GamepadState(GamepadButton.West) { rightTrigger = 1f, leftStick = Vector2.left * 0.56f };
            InputSystem.QueueStateEvent(_pad, fire);
            yield return null;
            InputSystem.QueueStateEvent(_pad, aim);
            for (var i = 0; i < 3; i++) yield return null;
            _shot = Object.FindObjectsByType<Projectile>().Except(existing)
                .Single(p => Vector3.Distance(p.transform.position, motor.transform.position) < 5f);
            Assert.That(hero.Arrows, Is.EqualTo(arrows - 1));
            Assert.That(bow.Durability, Is.EqualTo(durability - 1f));
            Assert.That(combat.Aiming && Visible(hand) && !Visible(arrow), Is.True);
            Assert.That(StringDepth(limbs), Is.EqualTo(brace).Within(0.025f), "The cord did not snap back.");
            Assert.That((rig.WristR.position - rig.Head.position - anchor).magnitude, Is.GreaterThan(0.025f));
            Assert.That(_shot.transform.Find("Flecha em voo"), Is.Not.Null);
            var origin = _shot.transform.position;
            for (var i = 0; i < 6; i++) yield return null;
            var flight = _shot.transform.position - origin;
            Assert.That(flight.z, Is.GreaterThan(2f));
            Assert.That(Vector3.Angle(flight, Vector3.forward), Is.LessThan(2f));
            for (var i = 0; i < 20; i++) yield return null;
            Assert.That(Visible(arrow) && Visible(hand), Is.True, "Keeping the trigger down should nock a fresh arrow.");
            Assert.That(StringDepth(limbs), Is.EqualTo(draw).Within(0.065f));
            Assert.That(hero.Arrows, Is.EqualTo(arrows - 1));

            InputSystem.QueueStateEvent(_pad, default(GamepadState));
            for (var i = 0; i < 45; i++) yield return null;
            Assert.That(combat.Aiming || animator.Aiming || combat.ClipRunning, Is.False);
            Assert.That(!OnBack() && !Visible(hand) && !Visible(arrow), Is.True, "It is gone when he lowers it.");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(rest, HipYaw())), Is.LessThan(14f));
            Assert.That(Mathf.Max(rig.WristR.position.y, rig.WristL.position.y), Is.LessThan(rig.Head.position.y - 0.25f));
        }
    }
}
