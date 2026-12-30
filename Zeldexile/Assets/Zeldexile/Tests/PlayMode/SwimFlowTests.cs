using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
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
        public IEnumerator CrawlRecoversBothHandsAndHoldingTheButtonIsFaster() =>
            HeroRunway.Run(0f, false, Crawl, maxFrames: 520);

        [UnityTest]
        public IEnumerator WithoutStaminaHeFloatsUnharmedUntilTheBarIsFull() =>
            HeroRunway.Run(0f, false, WornOut, maxFrames: 700);

        [UnityTest]
        public IEnumerator WithoutStaminaADiverComesUpUnharmed() =>
            HeroRunway.Run(0f, false, WornOutBelow, maxFrames: 700);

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

        // Empties the bar with the button held, keeps asking for more and comes back to swim when it is full.
        private static IEnumerator WornOut(PlayerMotor motor, CharacterRig rig)
        {
            var water = Pool(motor, beach: false);
            var stamina = motor.Character.Stamina;
            var life = motor.Character.Health.Current;
            for (var i = 0; i < 45; i++) yield return null;
            PlayerInputReader.ScriptedMove = Vector2.up;
            PlayerInputReader.ScriptedSprint = true;
            stamina.Drain(stamina.Current - 12f);
            for (var i = 0; i < 90; i++) yield return null;
            Assert.That(motor.Spent, Is.True);
            var rest = motor.transform.position;
            // Diving is swimming too.
            try
            {
                PlayerInputReader.ScriptedLift = -1f;
                for (var i = 0; i < 60; i++) yield return null;
            }
            finally
            {
                PlayerInputReader.ScriptedLift = 0f;
            }
            stamina.Restore(stamina.Max * 0.95f - stamina.Current);
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(motor.Spent, Is.True, "Almost full is not full.");
            Assert.That(motor.Diving, Is.False);
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
            Assert.That(Vector3.ProjectOnPlane(motor.transform.position - rest, Vector3.up).magnitude, Is.LessThan(0.1f), "He swims without stamina.");
            Assert.That(rig.Head.position.y - water.SurfaceY, Is.GreaterThan(0f), "The chin of the resting hero goes under.");
            for (var i = 0; motor.Spent && i < 120; i++) yield return null;
            Assert.That(motor.Spent, Is.False);
            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(motor.Velocity.z, Is.EqualTo(SwimRules.FastSpeed).Within(0.2f));
            Assert.That(motor.Character.Health.Current, Is.EqualTo(life));
        }

        private static IEnumerator WornOutBelow(PlayerMotor motor, CharacterRig rig)
        {
            var water = Pool(motor, beach: false);
            // The pool on the runway is shallow: a deeper one, and he starts at its bottom.
            var volume = water.GetComponent<BoxCollider>();
            volume.center = new Vector3(0f, 7.8f, 10f);
            volume.size = new Vector3(8f, 17f, 30f);
            Physics.SyncTransforms();
            var stamina = motor.Character.Stamina;
            var life = motor.Character.Health.Current;
            PlayerInputReader.ScriptedMove = Vector2.zero;
            try
            {
                PlayerInputReader.ScriptedLift = -1f;
                for (var i = 0; i < 30; i++) yield return null;
                Assert.That(motor.Diving, Is.True);
                // Neither stamina nor air left, and he still holds the button that goes down.
                stamina.Drain(5000f);
                motor.Breath.Tick(BreathModel.Seconds - 1f, true);
                for (var i = 0; motor.Diving && i < 600; i++) yield return null;
                Assert.That(motor.Diving, Is.False, "He did not come up.");
                Assert.That(motor.Spent, Is.True);
                Assert.That(motor.Character.Health.Current, Is.EqualTo(life));
            }
            finally
            {
                PlayerInputReader.ScriptedLift = 0f;
            }
        }

        private static IEnumerator Crawl(PlayerMotor motor, CharacterRig rig)
        {
            var water = Pool(motor, beach: false);
            var body = motor.transform;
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
            var stamina = motor.Character.Stamina;
            // The pool of the runway is short: turn back for the two other strokes.
            PlayerInputReader.ScriptedMove = Vector2.down;
            PlayerInputReader.ScriptedSprint = true;
            for (var i = 0; i < 40; i++) yield return null;
            var energy = stamina.Current;
            var launch = body.position.z;
            var lowestFast = float.PositiveInfinity;
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
                lowestFast = Mathf.Min(lowestFast, rig.Head.position.y - water.SurfaceY);
            }
            var fast = launch - body.position.z;
            var fastCost = energy - stamina.Current;
            PlayerInputReader.ScriptedSprint = false;
            PlayerInputReader.ScriptedMove = Vector2.up * 0.5f;
            for (var i = 0; i < 40; i++) yield return null;
            energy = stamina.Current;
            launch = body.position.z;
            for (var i = 0; i < 60; i++) yield return null;
            var slow = body.position.z - launch;
            var slowCost = energy - stamina.Current;
            Debug.Log($"Swim crawl head/L/R={low:F3}..{high:F3} m, ankle peaks={ankles:F3} m, recovery frames={recoverL}/{recoverR}, slow/brisk/fast={slow:F2}/{speed:F2}/{fast:F2} m/s, fast head min={lowestFast:F3} m, cost slow/fast={slowCost:F1}/{fastCost:F1}");
            Assert.That(slow, Is.EqualTo(SwimRules.SlowSpeed).Within(0.15f));
            Assert.That(speed, Is.EqualTo(SwimRules.BriskSpeed).Within(0.15f));
            Assert.That(fast, Is.EqualTo(SwimRules.FastSpeed).Within(0.2f));
            Assert.That(slowCost, Is.EqualTo(SwimRules.SlowCost).Within(1f));
            Assert.That(fastCost, Is.EqualTo(SwimRules.SlowCost * 4f).Within(2f));
            Assert.That(lowestFast, Is.GreaterThan(-0.03f), "The fast stroke drags the chin under.");
            Assert.That(low.x, Is.GreaterThan(-0.02f), "The swimmer's chin went under during the stroke.");
            Assert.That(high.x, Is.LessThan(0.20f));
            Assert.That(Mathf.Min(ankles.x, ankles.y), Is.GreaterThan(-0.65f), "Both legs must float up during the kick.");
            Assert.That(Mathf.Max(low.y, low.z), Is.LessThan(-0.10f), "Both hands must pull below the surface.");
            Assert.That(Mathf.Min(recoverL, recoverR), Is.GreaterThan(2), "Each hand must clear the surface while the other pulls.");
        }
    }
}
