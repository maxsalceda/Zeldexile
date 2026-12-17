using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;
using Zeldexile.World;

namespace Zeldexile.Tests
{
    public sealed class SwimFlowTests
    {
        [UnityTest]
        public IEnumerator WadeInTreadWaterAndWalkOut() =>
            HeroRunway.Run(0f, false, Shore, maxFrames: 760);

        [UnityTest]
        public IEnumerator CrawlRecoversBothHandsAndResumesAfterDash() =>
            HeroRunway.Run(0f, false, Crawl, maxFrames: 420);

        [UnityTest]
        public IEnumerator LookingUpWhileSwimmingKeepsTheCameraAboveWater() =>
            HeroRunway.Run(0f, false, Orbit, maxFrames: 180);

        // A real trigger and controller on the isolated runway. The beach slopes down
        // one metre every four metres. Water continues under the dry end as on the lake.
        private static WaterVolume Pool(PlayerMotor motor, bool beach)
        {
            var floor = motor.transform.parent;
            var water = new GameObject("Swimming test pool");
            water.transform.SetParent(floor, false);
            var volume = water.AddComponent<BoxCollider>();
            volume.center = new Vector3(0f, 0.8f, 10f);
            volume.size = new Vector3(8f, 3f, 30f);
            var lake = water.AddComponent<WaterVolume>();
            if (beach)
            {
                var slope = new GameObject("Swimming test beach");
                slope.transform.SetParent(floor, false);
                slope.transform.localPosition = Vector3.up * 2.6f;
                slope.transform.localRotation = Quaternion.Euler(Mathf.Atan(0.25f) * Mathf.Rad2Deg, 0f, 0f);
                var box = slope.AddComponent<BoxCollider>();
                box.center = Vector3.down * 0.5f;
                box.size = new Vector3(8f, 1f, 30f);
            }
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.localPosition = Vector3.up * (beach ? 2.75f : 0.9f);
            controller.enabled = true;
            Physics.SyncTransforms();
            return lake;
        }

        private static IEnumerator Shore(PlayerMotor motor, CharacterRig rig)
        {
            var water = Pool(motor, beach: true);
            var body = motor.transform;
            var health = motor.Character.Health.Current;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(motor.IsGrounded && body.position.y > water.SurfaceY, Is.True);
            PlayerInputReader.ScriptedMove = Vector2.up;
            var waded = false;
            for (var i = 0; i < 150 && motor.Current != PlayerMotor.State.Swimming; i++)
            {
                yield return null;
                if (motor.IsGrounded && water.SurfaceY - body.position.y > 0.5f) waded = true;
            }
            var entry = water.SurfaceY - body.position.y;
            Assert.That(waded, Is.True, "The shallow shelf should remain walkable.");
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
            // Continue beyond the submerged end of the sloping floor before treading.
            for (var i = 0; i < 115; i++) yield return null;

            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 30; i++) yield return null;
            var still = body.position;
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            for (var i = 0; i < 90; i++)
            {
                yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
                var head = rig.Head.position.y - water.SurfaceY;
                low = Mathf.Min(low, head);
                high = Mathf.Max(high, head);
            }
            var drift = Vector3.ProjectOnPlane(body.position - still, Vector3.up).magnitude;
            PlayerInputReader.ScriptedMove = Vector2.down;
            var exits = 0;
            var previousState = motor.Current;
            var previousHead = rig.Head.position.y;
            var previousFeet = body.position.y;
            float peakRise = 0f, peakWorld = 0f;
            var peakFrame = string.Empty;
            for (var i = 0; i < 300 && body.localPosition.z > 0.4f; i++)
            {
                yield return null;
                if (previousState == PlayerMotor.State.Swimming && motor.Current != previousState) exits++;
                // Keep the first frame outside Swimming. A one-frame Airborne pose on
                // the way out can lift the chin even when the capsule hasn't moved.
                var head = rig.Head.position.y;
                var feet = body.position.y;
                var rise = (head - feet) - (previousHead - previousFeet);
                peakWorld = Mathf.Max(peakWorld, head - previousHead);
                if (rise > peakRise)
                {
                    peakRise = rise;
                    peakFrame = $"return frame {i + 1}, {previousState} -> {motor.Current}, head/feet dy={head - previousHead:F4}/{feet - previousFeet:F4} m, depth={water.SurfaceY - feet:F3} m";
                }
                previousState = motor.Current;
                previousHead = head;
                previousFeet = feet;
            }
            PlayerInputReader.ScriptedMove = Vector2.zero;
            for (var i = 0; i < 24; i++) yield return null;
            Debug.Log($"Swim shore entry depth={entry:F3} m, resting head={low:F3}..{high:F3} m, drift={drift:F3} m, exits={exits}, final height={body.position.y - water.SurfaceY:F3} m");
            Debug.Log($"Swim shore peak upward dy at 60 Hz: world={peakWorld:F4} m, relative={peakRise:F4} m ({peakFrame})");
            Assert.That(peakRise, Is.LessThanOrEqualTo(0.12f), $"Chin rose abruptly relative to the capsule on {peakFrame}.");
            Assert.That(entry, Is.InRange(0.9f, 1.55f));
            Assert.That(exits, Is.EqualTo(1), "Swimming toggled repeatedly along a smooth bank.");
            Assert.That(motor.IsGrounded && body.position.y > water.SurfaceY, Is.True, "Failed to walk back onto dry land.");
            Assert.That(motor.Character.Health.Current, Is.EqualTo(health));
            Assert.That(drift, Is.LessThan(0.1f));
            Assert.That(low, Is.GreaterThan(0.01f), "The resting swimmer's chin went under.");
            Assert.That(high, Is.LessThan(0.21f), "The swimmer rises out of the water.");
        }

        private static IEnumerator Orbit(PlayerMotor motor, CharacterRig rig)
        {
            var water = Pool(motor, beach: false);
            var follow = new GameObject("Swimming test camera");
            follow.transform.SetParent(motor.transform.parent, false);
            // Run the production orbit and collision logic without rendering another view.
            follow.AddComponent<Camera>().enabled = false;
            var camera = follow.AddComponent<ThirdPersonCamera>();
            camera.Target = motor.transform;
            camera.Input = motor.Input;
            motor.CameraRig = camera;
            var look = PlayerInputReader.ScriptedLook;
            var locked = Cursor.lockState;
            var visible = Cursor.visible;
            try
            {
                PlayerInputReader.ScriptedLook = Vector2.zero;
                for (var i = 0; i < 30; i++) yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
                PlayerInputReader.ScriptedLook = Vector2.up * 2f;
                var clearance = float.PositiveInfinity;
                for (var i = 0; i < 60; i++)
                {
                    if (i == 20) PlayerInputReader.ScriptedLook = Vector2.zero;
                    if (i == 30) PlayerInputReader.ScriptedMove = Vector2.up;
                    yield return null;
                    Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
                    clearance = Mathf.Min(clearance, follow.transform.position.y - water.SurfaceY);
                }
                // Distinguish the requested pitch from the water-limited physical orbit.
                var actualPitch = Mathf.DeltaAngle(0f, follow.transform.eulerAngles.x);
                Debug.Log($"Swim camera requested={camera.Pitch:F2} deg, actual={actualPitch:F2} deg, min clearance={clearance:F3} m");
                Assert.That(camera.Pitch, Is.LessThan(-25f), "The look input never reached a low orbit.");
                Assert.That(clearance, Is.GreaterThanOrEqualTo(0.15f), "The camera dipped into the wave crests.");
                Assert.That(actualPitch, Is.InRange(-6f, 2f), "The constrained orbit should still frame the swimmer.");
                PlayerInputReader.ScriptedLook = Vector2.down * 2f;
                for (var i = 0; i < 20; i++) yield return null;
                Assert.That(follow.transform.position.y - water.SurfaceY, Is.GreaterThan(1f), "The camera stuck to the surface.");
            }
            finally
            {
                camera.enabled = false;
                PlayerInputReader.ScriptedLook = look;
                Cursor.lockState = locked;
                Cursor.visible = visible;
            }
        }

        private static IEnumerator Crawl(PlayerMotor motor, CharacterRig rig)
        {
            var water = Pool(motor, beach: false);
            var body = motor.transform;
            var animator = motor.GetComponent<CharacterAnimator>();
            var bursts = 0;
            // Match PrototypeWorld's event binding so the dash also drives its arm pose.
            motor.SwimDashed += () => { bursts++; animator.Play(ActionKind.SwimDash); };
            for (var i = 0; i < 45; i++) yield return null;
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
            PlayerInputReader.ScriptedMove = Vector2.up;
            for (var i = 0; i < 40; i++) yield return null;
            var start = body.position.z;
            var low = Vector3.one * float.PositiveInfinity;
            var high = Vector3.one * float.NegativeInfinity;
            var ankles = Vector2.one * float.NegativeInfinity;
            int recoverL = 0, recoverR = 0;
            // Sample the final chin and wrists in metres above the actual waterline.
            for (var i = 0; i < 150; i++)
            {
                yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
                var levels = new Vector3(rig.Head.position.y, rig.WristL.position.y,
                    rig.WristR.position.y) - Vector3.one * water.SurfaceY;
                low = Vector3.Min(low, levels);
                high = Vector3.Max(high, levels);
                ankles = Vector2.Max(ankles, new Vector2(rig.AnkleL.position.y, rig.AnkleR.position.y)
                    - Vector2.one * water.SurfaceY);
                if (levels.y > 0.04f && levels.z < -0.04f) recoverL++;
                if (levels.z > 0.04f && levels.y < -0.04f) recoverR++;
            }
            var speed = (body.position.z - start) / 2.5f;
            var energy = motor.Character.Stamina.Current;
            var launch = body.position.z;
            PlayerInputReader.ScriptedSprint = true;
            yield return null;
            PlayerInputReader.ScriptedSprint = false;
            var lowestDash = float.PositiveInfinity;
            for (var i = 0; i < 35; i++)
            {
                yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
                lowestDash = Mathf.Min(lowestDash, rig.Head.position.y - water.SurfaceY);
            }
            var burstSpeed = (body.position.z - launch) / 0.6f;
            var cost = energy - motor.Character.Stamina.Current;
            for (var i = 0; i < 42; i++) yield return null;
            Debug.Log($"Swim crawl head/L/R={low:F3}..{high:F3} m, ankle peaks={ankles:F3} m, recovery frames={recoverL}/{recoverR}, speed={speed:F2} m/s, dash={burstSpeed:F2} m/s, dash head min={lowestDash:F3} m, cost={cost:F1}");
            Assert.That(speed, Is.InRange(2.1f, 2.7f));
            Assert.That(bursts, Is.EqualTo(1));
            Assert.That(burstSpeed, Is.GreaterThan(speed * 1.6f));
            Assert.That(cost, Is.GreaterThan(180f));
            Assert.That(motor.Velocity.z, Is.EqualTo(speed).Within(0.2f), "Dash did not return to crawl speed.");
            Assert.That(rig.Head.position.y - water.SurfaceY, Is.GreaterThan(-0.02f), "Did not resurface after the dash.");
            Assert.That(low.x, Is.GreaterThan(-0.02f), "The swimmer's chin went under during the stroke.");
            Assert.That(high.x, Is.LessThan(0.20f));
            Assert.That(Mathf.Min(ankles.x, ankles.y), Is.GreaterThan(-0.65f), "Both legs must float up during the kick.");
            Assert.That(Mathf.Max(low.y, low.z), Is.LessThan(-0.10f), "Both hands must pull below the surface.");
            Assert.That(Mathf.Min(recoverL, recoverR), Is.GreaterThan(2), "Each hand must clear the surface while the other pulls.");
        }
    }
}
