using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class GlideFlowTests
    {
        [UnityTest]
        public IEnumerator LaunchBankRightAndLand() =>
            HeroRunway.Run(0f, false, (motor, rig) => Flight(motor, rig, false), maxFrames: 750);

        [UnityTest]
        public IEnumerator FoldInFlightReopenAndBankLeft() =>
            HeroRunway.Run(0f, false, (motor, rig) => Flight(motor, rig, true), maxFrames: 750);

        [UnityTest]
        public IEnumerator CatchAndLeaveUpdraft() =>
            HeroRunway.Run(0f, false, Thermal, maxFrames: 390);

        [UnityTest]
        public IEnumerator WarmSilentlyAndReleaseWithoutFlying()
        {
            AudioClip wind = null;
            IEnumerator Rest(PlayerMotor motor, CharacterRig rig)
            {
                for (int i = 0; i < 3; i++) yield return null;
                var air = motor.GetComponentInChildren<GliderAir>(true);
                Assert.That(air, Is.Not.Null);
                var sources = air.GetComponents<AudioSource>();
                Assert.That(sources.Length, Is.EqualTo(2));
                var loop = System.Array.Find(sources, s => s.loop);
                Assert.That(loop, Is.Not.Null);
                Assert.That(loop.clip, Is.Null, "The entire wind loop was generated at startup.");
                for (int i = 0; i < 30; i++)
                {
                    foreach (var source in sources)
                    {
                        Assert.That(source.playOnAwake, Is.False);
                        Assert.That(source.isPlaying, Is.False);
                    }
                    Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);
                    yield return null;
                }
                Assert.That(air.GetComponentInChildren<TrailRenderer>(true), Is.Null);
                Assert.That(air.gameObject.activeSelf, Is.False);
                wind = loop.clip;
                Assert.That(wind, Is.Not.Null);
                Assert.That(wind.samples, Is.EqualTo(3 * wind.frequency));
            }
            yield return HeroRunway.Run(0f, false, Rest);
            yield return null;
            Assert.That(wind == null, Is.True, "Wind clip leaked after the player was destroyed.");
        }

        private static IEnumerator Thermal(PlayerMotor motor, CharacterRig rig)
        {
            var body = motor.transform;
            var floor = body.parent;
            var draft = World.UpdraftZone.Create(floor.position + Vector3.forward * 5f, 7f, 14f, 9f);
            draft.transform.SetParent(floor, true);
            var wing = rig.Glider.GetComponent<WindGlider>();
            for (int i = 0; i < 18; i++) yield return null;
            var hp = motor.Character.Health.Current;
            PlayerInputReader.ScriptedJump = true;
            for (int i = 0; i < 18; i++) yield return null;
            Assert.That(motor.Locomotion, Is.EqualTo(Locomotion.Airborne));
            PlayerInputReader.ScriptedJump = true;
            float peak = 0f, speed = 0f, grip = 0f, pitch = 0f, freePitch = 0f;
            for (int i = 0; i < 194; i++)
            {
                yield return null;
                if (i == 0) continue;
                Assert.That(motor.Locomotion, Is.EqualTo(Locomotion.Gliding));
                speed = Mathf.Max(speed, motor.Velocity.y);
                peak = Mathf.Max(peak, body.localPosition.y);
                if (wing.Open < 0.98f) continue;
                var left = Vector3.Distance(rig.WristL.position, wing.LeftGrip.position);
                var right = Vector3.Distance(rig.WristR.position, wing.RightGrip.position);
                grip = Mathf.Max(grip, Mathf.Max(left, right));
                var gaze = Vector3.Dot(rig.Head.forward, Vector3.up);
                if (i == 77) pitch = gaze;
                if (i == 193) freePitch = gaze;
            }
            Debug.Log($"Thermal peak={peak:F2}m, ascent={speed:F2}m/s, grip={grip:F3}m, gaze={pitch:F2}/{freePitch:F2}");
            Assert.That(speed, Is.EqualTo(9f).Within(0.1f));
            Assert.That(peak, Is.InRange(14f, 18f));
            Assert.That(motor.Velocity.y, Is.EqualTo(-1.8f).Within(0.1f));
            Assert.That(grip, Is.LessThan(0.13f));
            Assert.That(pitch, Is.GreaterThan(freePitch + 0.05f));
            Assert.That(motor.Character.Health.Current, Is.EqualTo(hp));
        }

        private static void Plateau(PlayerMotor motor)
        {
            const float height = 14f;
            var floor = motor.transform.parent;
            // A full glide travels well beyond the original 30 m runway.
            var landing = floor.GetComponent<BoxCollider>();
            landing.size = new Vector3(150f, 1f, 100f);
            landing.center = new Vector3(0f, -0.5f, 35f);
            var cliff = new GameObject("Glider launch");
            cliff.transform.SetParent(floor, false);
            cliff.transform.localPosition = new Vector3(0f, height * 0.5f, -1f);
            cliff.AddComponent<BoxCollider>().size = new Vector3(10f, height, 8f);
            var controller = motor.GetComponent<CharacterController>();
            controller.enabled = false;
            motor.transform.localPosition = Vector3.up * (height + 0.15f);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static IEnumerator Flight(PlayerMotor motor, CharacterRig rig, bool reopen)
        {
            Plateau(motor);
            var body = motor.transform;
            Assert.That(rig.Glider, Is.Not.Null);
            var wing = rig.Glider.GetComponent<WindGlider>();
            Assert.That(wing, Is.Not.Null);
            for (var i = 0; i < 18; i++) yield return null;
            PlayerInputReader.ScriptedMove = Vector2.up;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(motor.IsGrounded && body.localPosition.y > 13.9f, Is.True);
            Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);
            Assert.That(wing.Open, Is.LessThan(0.05f));
            var landings = 0;
            motor.Landed += _ => landings++;
            var health = motor.Character.Health.Current;
            var stamina = motor.Character.Stamina;
            var energy = stamina.Current;
            PlayerInputReader.ScriptedJump = true;
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
            Assert.That(motor.Velocity.y, Is.Positive);
            for (var i = 0; i < 40 && motor.Velocity.y > 0f; i++) yield return null;
            Assert.That(body.localPosition.y, Is.GreaterThan(14.8f));
            Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);

            for (var pass = 0; pass < (reopen ? 2 : 1); pass++)
            {
                if (pass == 1)
                {
                    var height = body.position.y;
                    PlayerInputReader.ScriptedJump = true;
                    var closing = 0;
                    for (var i = 0; i < 17; i++)
                    {
                        yield return null;
                        if (wing.Open > 0.05f && wing.Open < 0.95f) closing++;
                    }
                    Assert.That(closing, Is.GreaterThanOrEqualTo(2), "The fabric vanished on the release frame.");
                    Assert.That(wing.Open, Is.LessThan(0.05f));
                    Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Airborne));
                    Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);
                    Assert.That(height - body.position.y, Is.GreaterThan(0.75f));
                    Assert.That(motor.Velocity.y, Is.LessThan(-4f));
                }

                PlayerInputReader.ScriptedJump = true;
                var partial = 0;
                float previous = 0f, biggest = 0f, narrow = float.PositiveInfinity;
                for (var i = 0; i < 45; i++)
                {
                    yield return null;
                    if (i == 0 && motor.Current == PlayerMotor.State.Airborne) continue;
                    Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Gliding));
                    Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.True);
                    Assert.That(wing.Open, Is.InRange(0f, 1f));
                    biggest = Mathf.Max(biggest, Mathf.Abs(wing.Open - previous));
                    if (wing.Open > 0.05f && wing.Open < 0.95f) partial++;
                    if (wing.Open < 0.65f)
                        narrow = Mathf.Min(narrow, Vector3.Distance(wing.LeftTip, wing.RightTip));
                    previous = wing.Open;
                }
                var span = Vector3.Distance(wing.LeftTip, wing.RightTip);
                Debug.Log($"Glide opening {pass + 1}: intermediate frames={partial}, largest step={biggest:F3}, span={narrow:F3}..{span:F3} m");
                Assert.That(partial, Is.GreaterThanOrEqualTo(3), "The glider popped into view fully open.");
                Assert.That(biggest, Is.LessThan(0.35f));
                Assert.That(wing.Open, Is.GreaterThan(0.97f));
                Assert.That(span, Is.GreaterThan(1.6f));
                Assert.That(span - narrow, Is.GreaterThan(0.2f), "The tips did not spread during deployment.");
                Assert.That(wing.LeftGrip, Is.Not.Null);
                Assert.That(wing.RightGrip, Is.Not.Null);
                Assert.That(motor.Velocity.y, Is.InRange(-2.4f, -1.2f));
            }

            float worstL = 0f, worstR = 0f;
            float SampleBank()
            {
                Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Gliding));
                Assert.That(wing.Open, Is.GreaterThan(0.95f));
                worstL = Mathf.Max(worstL, Vector3.Distance(rig.WristL.position, wing.LeftGrip.position));
                worstR = Mathf.Max(worstR, Vector3.Distance(rig.WristR.position, wing.RightGrip.position));
                var across = wing.RightTip - wing.LeftTip;
                Assert.That(Vector3.Dot(across, body.right), Is.GreaterThan(1.3f), "Wing reversed or folded in flight.");
                return Mathf.Abs(Mathf.Asin(across.normalized.y) * Mathf.Rad2Deg);
            }

            // Measure flex relative to the two grip points, independent of descent.
            float low = float.PositiveInfinity, high = float.NegativeInfinity, straight = 0f;
            for (var i = 0; i < 90; i++)
            {
                yield return null;
                straight = Mathf.Max(straight, SampleBank());
                var lift = 0.5f * ((wing.LeftTip.y - wing.LeftGrip.position.y) + (wing.RightTip.y - wing.RightGrip.position.y));
                low = Mathf.Min(low, lift);
                high = Mathf.Max(high, lift);
            }
            var side = reopen ? -1f : 1f;
            PlayerInputReader.ScriptedMove = Vector2.right * side;
            var start = body.position.x;
            var bank = 0f;
            for (var i = 0; i < 120; i++)
            {
                yield return null;
                bank = Mathf.Max(bank, SampleBank());
            }
            Debug.Log($"Glide turn={side:F0} bank straight/turn={straight:F2}/{bank:F2} deg, flex={high - low:F4} m, peak wrist gaps={worstL:F3}/{worstR:F3} m");
            Assert.That((body.position.x - start) * side, Is.GreaterThan(4f));
            Assert.That(Vector3.Angle(body.forward, Vector3.right * side), Is.LessThan(15f));
            Assert.That(bank, Is.GreaterThan(straight + 1f), "The canopy stayed level through the turn.");
            Assert.That(high - low, Is.GreaterThan(0.002f), "The deployed wing stayed rigid.");
            Assert.That(Mathf.Max(worstL, worstR), Is.LessThan(0.13f), "A hand slipped off the glider.");

            for (var i = 0; i < 380 && !motor.IsGrounded; i++) yield return null;
            Assert.That(motor.IsGrounded && motor.GetComponent<CharacterController>().isGrounded, Is.True);
            Assert.That(body.localPosition.y, Is.LessThan(0.2f), "The hero never reached the lower runway.");
            Assert.That(landings, Is.EqualTo(1));
            Assert.That(stamina.Current, Is.LessThan(energy - 30f));
            Assert.That(motor.Character.Health.Current, Is.EqualTo(health), "The glide did not break the fall.");
            Assert.That(rig.Glider.gameObject.activeInHierarchy, Is.False);
            for (var i = 0; i < 18; i++) yield return null;
            Assert.That(wing.Open, Is.LessThan(0.05f), "The glider remained deployed on the ground.");
        }
    }
}
