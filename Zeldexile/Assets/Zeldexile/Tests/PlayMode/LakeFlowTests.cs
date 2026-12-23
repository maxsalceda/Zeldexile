using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Underwater;

namespace Zeldexile.Tests
{
    /// <summary>The Lago Espelho from inside: the hero dives to the bed and comes back, and its animals stay in the water,
    /// off the ground, and give way to him.</summary>
    public sealed class LakeFlowTests
    {
        private RegionWorld _world;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            if (RegionWorld.Current == null)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }
            _world = RegionWorld.Current;
            Assert.That(_world, Is.Not.Null, "RegionWorld did not start.");
            Time.captureFramerate = 60;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Rest()
        {
            PlayerInputReader.ScriptedLift = 0f;
            PlayerInputReader.ScriptedMove = null;
            Time.captureFramerate = 0;
            _world.Motor.StandAt(_world.SpawnPoint, 0f);
            yield return null;
        }

        private Vector3 Point(float u, float v, float h) => _world.Origin + new Vector3(u, h, v);

        [UnityTest]
        public IEnumerator TheHeroDivesToTheDeepAndSurfaces()
        {
            var motor = _world.Motor;
            var level = _world.Origin.y;
            motor.StandAt(Point(800f, 436f, -1.2f), 90f);
            for (var i = 0; i < 60; i++) yield return null;
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
            Assert.That(motor.Diving, Is.False, "He went under on his own.");
            PlayerInputReader.ScriptedLift = -1f;
            for (var i = 0; i < 420; i++) yield return null;
            Assert.That(motor.Diving, Is.True);
            var deep = level - motor.transform.position.y;
            Assert.That(deep, Is.GreaterThan(12f), "He did not get down.");
            Assert.That(motor.Breath.Air, Is.LessThan(0.95f));
            PlayerInputReader.ScriptedLift = 1f;
            for (var i = 0; i < 1200 && motor.Diving; i++) yield return null;
            PlayerInputReader.ScriptedLift = 0f;
            for (var i = 0; i < 240; i++) yield return null;
            Assert.That(motor.Diving, Is.False, "He never broke the surface.");
            Assert.That(motor.Current, Is.EqualTo(PlayerMotor.State.Swimming));
            Assert.That(motor.Breath.IsFull, Is.True);
        }

        [UnityTest]
        public IEnumerator TheAnimalsLiveInTheWaterAndGiveWay()
        {
            var life = LakeLife.Current;
            Assert.That(life, Is.Not.Null);
            Assert.That(life.Kinds.Count, Is.EqualTo(10));
            Assert.That(life.Total, Is.GreaterThan(350));
            Assert.That(_world.LakeBed.Count, Is.GreaterThan(6000), "The bed is bare.");
            var level = _world.Origin.y;
            var shoal = life.Schools.Find(s => s.Kind.Name == "lambari");
            _world.Motor.StandAt(shoal.Centre + Vector3.down * 0.9f, 0f);
            var reach = 0f;
            for (var i = 0; i < 300; i++)
            {
                yield return null;
                if (i == 80)
                    foreach (var f in shoal.Fish) reach += Vector3.Distance(f.At, _world.Motor.transform.position + Vector3.up * 0.8f) / shoal.Fish.Length;
                if (i % 30 != 0) continue;
                foreach (var s in life.Schools)
                foreach (var f in s.Fish)
                {
                    Assert.That(float.IsNaN(f.At.x + f.Nose.x + f.Phase), Is.False, s.Kind.Name);
                    Assert.That(f.At.y, Is.LessThanOrEqualTo(level + 0.01f), s.Kind.Name + " left the water");
                    Assert.That(f.At.y, Is.GreaterThan(_world.GroundY(f.At) - 0.35f), s.Kind.Name + " sank into the bed");
                }
            }
            Assert.That(life.Awake, Is.GreaterThan(0), "Nothing moved near the hero.");
            Assert.That(reach, Is.GreaterThan(1.5f), "The shoal did not open around the hero.");
        }
    }
}
