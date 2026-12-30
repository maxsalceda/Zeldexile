using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Tests
{
    public sealed class RainFlowTests
    {
        private const int Hz = 30;
        private static float Exposure => Shader.GetGlobalFloat("_ZxExposure");

        private static void Place(PlayerMotor motor, Vector3 point)
        {
            var capsule = motor.GetComponent<CharacterController>();
            capsule.enabled = false;
            motor.transform.position = point;
            capsule.enabled = true;
            Physics.SyncTransforms();
        }

        private static IEnumerator RegainCover(CharacterAnimator actor)
        {
            // A sprint can end the previous gesture during its natural cooldown.
            for (int i = 0; i < 7 * Hz && actor.RainGuard < 0.99f; i++) yield return null;
            Assert.That(actor.RainGuard, Is.GreaterThan(0.98f), "No response to the continuing storm at rest.");
        }

        private static float LoopLevel(Component weather)
        {
            // Batch mode may have no audio device. Observe the actual loop mix,
            // including the canvas layer, independently of hardware playback.
            float volume = 0f;
            foreach (var source in weather.GetComponentsInChildren<AudioSource>())
                if (source.loop && source.clip != null) volume += source.volume;
            return volume;
        }

        private static List<(AudioSource voice, AudioClip clip)> Loops(Component weather)
        {
            var loops = new List<(AudioSource, AudioClip)>();
            foreach (var source in weather.GetComponentsInChildren<AudioSource>())
                if (source.loop && source.clip != null) loops.Add((source, source.clip));
            return loops;
        }

        private static void CheckLoops(List<(AudioSource voice, AudioClip clip)> loops, bool dry)
        {
            foreach (var (voice, clip) in loops)
            {
                Assert.That(voice != null && clip != null, Is.True, "The weather change discarded a recording or its source.");
                Assert.That(voice.clip, Is.SameAs(clip), "A weather loop was regenerated.");
                if (dry)
                {
                    Assert.That(voice.volume, Is.Zero);
                    Assert.That(voice.isPlaying, Is.False, "A muted weather loop still occupies an audio voice.");
                }
                else Assert.That(voice.volume, Is.Positive, "The cached weather source did not fade back in.");
            }
        }

        [UnityTest]
        public IEnumerator StormGuardFollowsWalkingShelterActionsAndClearing()
        {
            var previousDt = Time.captureDeltaTime;
            var move = PlayerInputReader.ScriptedMove;
            var sprint = PlayerInputReader.ScriptedSprint;
            WeatherEffects weather = null;
            RegionWorld world = null;
            try
            {
                Time.captureFramerate = Hz;
                PlayerInputReader.ScriptedMove = Vector2.zero;
                PlayerInputReader.ScriptedSprint = false;
                // Start with the sheathed hero, a fresh weather clock and the actual entrance camp.
                SceneManager.LoadScene("ValeInicial");
                for (int i = 0; i < 15; i++) yield return null;
                world = RegionWorld.Current;
                Assert.That(world, Is.Not.Null);
                var motor = world.Motor;
                var actor = motor.GetComponent<CharacterAnimator>();
                weather = Object.FindAnyObjectByType<WeatherEffects>();
                Assert.That(weather, Is.Not.Null);
                Assert.That(weather.Target, Is.EqualTo(motor.transform));
                Assert.That(actor.Armed, Is.False);
                var ambience = GameObject.Find("Sons da paisagem");
                Assert.That(ambience, Is.Not.Null);
                var sky = weather.Atmosphere;
                var ridge = Shader.GetGlobalVector("_ZxCanopy");
                Assert.That(ridge.w, Is.Positive, "The entrance canopy must be registered.");

                var start = motor.transform.position;
                var heading = (Vector3)ridge - start;
                heading.y = 0f;
                heading.Normalize();
                sky.Set(16.5f, WeatherKind.Storm);
                float slowest = float.PositiveInfinity;
                float furthest = 0f;
                int shaded = 0;
                var flow = Shader.GetGlobalVector("_ZxAirTravel");
                for (int i = 0; i < 75; i++)
                {
                    var stick = Quaternion.Euler(0f, -motor.CameraRig.Yaw, 0f) * heading;
                    PlayerInputReader.ScriptedMove = new Vector2(stick.x, stick.z) * 0.5f;
                    yield return null;
                    var now = Shader.GetGlobalVector("_ZxAirTravel");
                    var delta = now - flow;
                    flow = now;
                    if (i < 10) continue;
                    var breeze = Shader.GetGlobalVector("_ZxWind");
                    Assert.That(delta.magnitude * Hz, Is.InRange(0.80f, 1.65f));
                    Assert.That(delta.x * breeze.x + delta.y * breeze.y, Is.GreaterThan(delta.magnitude * 0.99f));
                    var v = motor.Velocity;
                    slowest = Mathf.Min(slowest, new Vector2(v.x, v.z).magnitude);
                    if (actor.RainGuard < 0.98f) continue;
                    shaded++;
                    furthest = Mathf.Max(furthest, Vector3.Distance(actor.Rig.WristR.position, actor.Rig.Head.position));
                }

                float travelled = Vector3.Dot(motor.transform.position - start, heading);
                Debug.Log($"RainFlow 30 Hz, walked {travelled:F2} m, min {slowest:F2} m/s, raised {shaded} frames, wrist {furthest:F3} m.");
                Assert.That(Exposure, Is.GreaterThan(0.98f));
                Assert.That(LoopLevel(weather), Is.GreaterThan(0.02f));
                var outdoor = Loops(weather);
                Assert.That(outdoor.Count, Is.GreaterThanOrEqualTo(2));
                Assert.That(LoopLevel(ambience.transform), Is.Zero, "Dry ambience continued under the storm.");
                Assert.That(travelled, Is.GreaterThan(3.3f));
                Assert.That(slowest, Is.GreaterThan(1.1f), "The hand gesture interrupted the walk.");
                Assert.That(shaded, Is.GreaterThanOrEqualTo(6));
                Assert.That(furthest, Is.LessThan(0.38f));
                Assert.That(actor.RainGuard, Is.GreaterThan(0.98f));

                PlayerInputReader.ScriptedMove = PlayerInputReader.ScriptedMove.Value.normalized;
                PlayerInputReader.ScriptedSprint = true;
                for (int i = 0; i < 16; i++) yield return null;
                Assert.That(motor.Sprinting, Is.True);
                Assert.That(actor.RainGuard, Is.LessThan(0.01f));
                PlayerInputReader.ScriptedSprint = false;
                PlayerInputReader.ScriptedMove = Vector2.zero;
                yield return RegainCover(actor);
                actor.Play(ActionKind.Throw);
                yield return null;
                yield return null;
                Assert.That(actor.ActionPlaying, Is.True);
                Assert.That(actor.RainGuard, Is.Zero, "A throw must take the hand back immediately.");
                yield return RegainCover(actor);

                // Change to clear skies while the arm is still up in the open.
                Assert.That(Exposure, Is.GreaterThan(0.98f));
                sky.Set(16.5f, WeatherKind.Clear);
                for (int i = 0; i < 2 * Hz; i++) yield return null;
                Assert.That(Exposure, Is.Zero);
                Assert.That(actor.RainGuard, Is.Zero);
                Assert.That(LoopLevel(weather), Is.Zero);
                CheckLoops(outdoor, true);
                Assert.That(LoopLevel(ambience.transform), Is.Positive, "Fair-weather ambience failed to return.");

                // Enter the physical canvas in the same storm as outside.
                sky.Set(16.5f, WeatherKind.Storm);
                yield return RegainCover(actor);
                Assert.That(Exposure, Is.GreaterThan(0.98f));
                Place(motor, world.WorldAt(ridge.x - world.Origin.x, ridge.z - world.Origin.z, 0.12f));
                for (int i = 0; i < 72; i++) yield return null;
                Assert.That(sky.RainIntensity, Is.GreaterThan(0.98f));
                Assert.That(Exposure, Is.Zero, "Rain reached the hero under the centre of the canvas.");
                Assert.That(actor.RainGuard, Is.Zero);
                Assert.That(LoopLevel(weather), Is.Positive, "The storm continues outside the canopy.");
                CheckLoops(outdoor, false);

                // A second dry spell checks the lazily generated roof recording too.
                var covered = Loops(weather);
                Assert.That(covered.Count, Is.EqualTo(3), "Expected rain, gusts and the canvas, without duplicates.");
                CheckLoops(covered, false);
                sky.Set(16.5f, WeatherKind.Clear);
                for (int i = 0; i < 2 * Hz; i++) yield return null;
                CheckLoops(covered, true);
                Assert.That(LoopLevel(ambience.transform), Is.Positive);
                sky.Set(16.5f, WeatherKind.Rain);
                for (int i = 0; i < Hz; i++) yield return null;
                Assert.That(Loops(weather).Count, Is.EqualTo(covered.Count));
                CheckLoops(covered, false);

                // The cache belongs to the weather object, not the process.
                weather.gameObject.SetActive(false);
                yield return null;
                foreach (var (voice, clip) in covered)
                    Assert.That(voice == null && clip == null, Is.True, "Disabling weather leaked a recording or its source.");
            }
            finally
            {
                if (weather != null && weather.Atmosphere != null) weather.Atmosphere.Set(10f, WeatherKind.Clear);
                if (weather != null && !weather.gameObject.activeSelf) weather.gameObject.SetActive(true);
                if (world != null && world.Motor != null) Place(world.Motor, world.SpawnPoint);
                PlayerInputReader.ScriptedMove = move;
                PlayerInputReader.ScriptedSprint = sprint;
                Time.captureDeltaTime = previousDt;
            }
        }
    }
}
