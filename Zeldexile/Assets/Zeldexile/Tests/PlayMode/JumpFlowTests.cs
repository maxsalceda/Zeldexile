using System.Collections;
using System.Linq;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Combat;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    internal static class HeroRunway
    {
        /// <summary>The hero in the game, and the first, test version, whose code still ships with it.</summary>
        internal const string Kaya = KayaBody.Model, Meshy = "heroi_meshy", Anahi = "anahi";

        /// <summary>
        /// The hero's style with another skinned model. The tests of what only the old body has (HeroAnatomy, HeroInk,
        /// HeroLocks, the sculpted portrait) build <see cref="Meshy"/> by name, so they go on guarding that code.
        /// </summary>
        internal static RigStyle Style(string model)
        {
            var style = RigStyle.Hero;
            style.SkinnedModel = model;
            return style;
        }

        internal static IEnumerator Run(float tilt, bool sprint, System.Func<PlayerMotor, CharacterRig, IEnumerator> drive,
            int maxFrames = 240, string model = null)
        {
            var fps = Time.captureFramerate;
            var move = PlayerInputReader.ScriptedMove;
            var run = PlayerInputReader.ScriptedSprint;
            var jump = PlayerInputReader.ScriptedJump;
            // ScriptedJump is consumed by the first reader. Keep any existing scene and its player intact.
            var readers = Object.FindObjectsByType<PlayerInputReader>().Where(r => r.enabled).ToArray();
            var floor = new GameObject("Movement test runway");
            try
            {
                foreach (var reader in readers) reader.enabled = false;
                Time.captureFramerate = 60;
                PlayerInputReader.ScriptedMove = Vector2.up * tilt;
                PlayerInputReader.ScriptedSprint = sprint;
                PlayerInputReader.ScriptedJump = false;

                // The four valley boundary colliders meet at (0,0) and top out at
                // y = 500. A descending test track must also clear their upper face.
                floor.transform.position = Vector3.up * 560f;
                var box = floor.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, -0.5f, 10f);
                box.size = new Vector3(8f, 1f, 30f);
                var motor = BuildHero(floor.transform, model, out var rig);
                Physics.SyncTransforms();
                var sampler = floor.AddComponent<MovementPoseSampler>();
                sampler.Frames = drive(motor, rig);
                for (var i = 0; i < maxFrames && sampler != null && sampler.Frames != null; i++) yield return null;
                Assert.That(sampler != null, Is.True, "The test scene disappeared during movement.");
                if (sampler.Error != null) ExceptionDispatchInfo.Capture(sampler.Error).Throw();
                Assert.That(sampler.Frames, Is.Null, "LateUpdate did not finish the movement test.");
            }
            finally
            {
                if (floor != null)
                {
                    floor.SetActive(false);
                    Object.Destroy(floor);
                }
                PlayerInputReader.ScriptedMove = move;
                PlayerInputReader.ScriptedSprint = run;
                PlayerInputReader.ScriptedJump = jump;
                foreach (var reader in readers) if (reader != null) reader.enabled = true;
                Time.captureFramerate = fps;
            }
            yield return null;
        }

        private static PlayerMotor BuildHero(Transform parent, string model, out CharacterRig rig)
        {
            var hero = new GameObject("Movement test hero") { layer = 2 };
            hero.transform.SetParent(parent, false);
            hero.transform.localPosition = Vector3.up * 0.1f;
            var controller = hero.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = Vector3.up * 0.9f;
            controller.slopeLimit = 50f;
            controller.stepOffset = 0.4f;
            rig = CharacterRig.Build(hero.transform, model == null ? RigStyle.Hero : Style(model));
            hero.AddComponent<Health>();
            var input = hero.AddComponent<PlayerInputReader>();
            var character = hero.AddComponent<PlayerCharacter>();
            var motor = hero.AddComponent<PlayerMotor>();
            motor.Character = character;
            motor.Input = input;
            var combat = hero.AddComponent<PlayerCombat>();
            combat.Input = input;
            combat.Character = character;
            combat.Motor = motor;
            combat.Rig = rig;
            motor.Rooted = () => combat.ClipRunning;
            var animator = hero.AddComponent<CharacterAnimator>();
            animator.Rig = rig;
            animator.Source = motor;
            animator.AdaptFeet = true;
            var presenter = hero.AddComponent<HeroPresenter>();
            presenter.Rig = rig;
            presenter.Character = character;
            presenter.Combat = combat;
            presenter.Animator = animator;
            presenter.Sprinting = () => motor.Sprinting;
            combat.StaffInHand = () => presenter.StaffReach >= 1f;
            return motor;
        }
    }

    public sealed class JumpFlowTests
    {
        [UnityTest]
        public IEnumerator WalkJumpAndKeepWalking() => Run(0.5f, false, false);

        [UnityTest]
        public IEnumerator SprintReleasesTheBodyUntilTouchdown() => Run(1f, true, false);

        [UnityTest]
        public IEnumerator OpenGliderAndLandRunning() => Run(1f, false, true);

        [UnityTest]
        public IEnumerator CloseGliderAndResumeFalling() => Run(1f, false, true, close: true);

        private static IEnumerator Run(float tilt, bool sprint, bool glide, bool close = false) =>
            HeroRunway.Run(tilt, sprint, (motor, rig) => Drive(motor, rig, sprint, glide, close));

        private static IEnumerator Drive(PlayerMotor motor, CharacterRig rig, bool sprint, bool glide, bool close)
        {
            var controller = motor.GetComponent<CharacterController>();
            var body = motor.transform;
            var stamina = motor.Character.Stamina;
            var health = motor.Character.Health.Current;
            var pace = sprint ? 7f : glide ? 4f : 1.6f;
            Assert.That(rig.RunningJump, Is.Not.Null);
            Assert.That(rig.Direct, Is.Not.Null);
            Assert.That(rig.Sprint, Is.Not.Null);
            for (var i = 0; i < 48; i++) yield return null;
            Assert.That(controller.isGrounded && motor.IsGrounded, Is.True);
            Assert.That(motor.Velocity.z, Is.EqualTo(pace).Within(0.15f));
            Assert.That(motor.Sprinting, Is.EqualTo(sprint));
            Assert.That(rig.Direct.Weight, Is.EqualTo(pace > 2f ? 1f : 0f).Within(0.01f), "The jog and the sprint are clips; Kaya's walk is not.");
            Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);

            var landings = 0;
            var fall = 0f;
            motor.Landed += height => { landings++; fall = height; };
            var start = body.position;
            PlayerInputReader.ScriptedJump = true;
            for (var i = 0; i < 4 && motor.IsGrounded; i++) yield return null;
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
            Assert.That(controller.isGrounded, Is.False);
            Assert.That(motor.Velocity.y, Is.GreaterThan(6f));
            var energy = stamina.Current;
            // Observe the final skinned bones, including any override left behind by the sprint.
            var skeleton = rig.Direct.Skeleton;
            var kneeL = skeleton.Bones[skeleton.IndexOf("LeftLeg")];
            var kneeR = skeleton.Bones[skeleton.IndexOf("RightLeg")];
            var left = kneeL.localRotation;
            var right = kneeR.localRotation;
            var peak = 0f;
            var kneeTravel = 0f;
            var opened = false;
            var glidingFrames = 0;
            var fellAfterClosing = false;
            for (var i = 0; i < 100 && !motor.IsGrounded; i++)
            {
                Assert.That(motor.Sprinting, Is.False);
                var gliding = motor.Current == PlayerMotor.State.Gliding;
                Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.EqualTo(gliding));
                if (gliding)
                {
                    Assert.That(opened, Is.True, "The takeoff press must not also deploy the glider.");
                    glidingFrames++;
                    if (close && glidingFrames == 18) PlayerInputReader.ScriptedJump = true;
                }
                else
                {
                    Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
                    if (glidingFrames > 0)
                    {
                        Assert.That(close, Is.True, "Glider closed before touchdown.");
                        fellAfterClosing = motor.Velocity.y < -2.5f;
                    }
                }
                peak = Mathf.Max(peak, body.position.y - start.y);
                kneeTravel = Mathf.Max(kneeTravel, Quaternion.Angle(left, kneeL.localRotation),
                    Quaternion.Angle(right, kneeR.localRotation));
                if (motor.Velocity.y <= 0f && !opened)
                {
                    Assert.That(rig.Direct.Weight, Is.LessThan(0.05f), "Sprint still owns the descending pose.");
                    Assert.That(stamina.Current, Is.EqualTo(energy).Within(0.01f));
                    if (glide) opened = PlayerInputReader.ScriptedJump = true;
                }
                var z = body.position.z;
                yield return null;
                Assert.That(body.position.z - z, Is.EqualTo(motor.Velocity.z * Time.deltaTime).Within(0.005f),
                    "Opening or closing the glider must not skip or double a frame of movement.");
            }

            Assert.That(motor.IsGrounded && controller.isGrounded, Is.True, "No physical touchdown.");
            Assert.That(peak, Is.InRange(1.1f, 1.5f));
            Assert.That(kneeTravel, Is.GreaterThan(10f), "Both legs stayed frozen in flight.");
            Assert.That(body.position.y, Is.EqualTo(start.y).Within(0.03f));
            Assert.That(body.position.z - start.z, Is.GreaterThan(pace * 0.55f));
            Assert.That(landings, Is.EqualTo(1));
            if (glide)
            {
                Assert.That(glidingFrames, Is.GreaterThanOrEqualTo(close ? 18 : 25));
                Assert.That(fellAfterClosing, Is.EqualTo(close));
                Assert.That(stamina.Current, Is.LessThan(energy - 5f));
            }
            else
            {
                Assert.That(fall, Is.EqualTo(peak).Within(0.05f));
            }

            var touchdown = body.position.z;
            for (var i = 0; i < 30; i++)
            {
                yield return null;
                Assert.That(motor.IsGrounded && controller.isGrounded, Is.True, "Rebounded after landing.");
                Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);
            }
            Assert.That(body.position.z - touchdown, Is.GreaterThan(pace * 0.4f));
            Assert.That(motor.Character.Health.Current, Is.EqualTo(health));
            Assert.That(motor.Velocity.z, Is.EqualTo(pace).Within(0.15f));
            Assert.That(motor.Sprinting, Is.EqualTo(sprint));
            if (sprint) Assert.That(rig.Direct.Current, Is.SameAs(rig.Sprint));
            Assert.That(rig.Direct.Weight, Is.EqualTo(pace > 2f ? 1f : 0f).Within(0.01f), "The jog and the sprint are clips; Kaya's walk is not.");
        }
    }
}
