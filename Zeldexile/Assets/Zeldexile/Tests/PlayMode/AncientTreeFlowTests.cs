using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>The owner's rule: nobody climbs the ancient tree or stands on it, he always slides to the soil.</summary>
    public sealed class AncientTreeFlowTests
    {
        private RegionWorld _world;
        private PlayerMotor _motor;
        private Vector3 _foot;
        private Camera _view;

        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            if (RegionWorld.Current == null)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }
            _world = RegionWorld.Current;
            _motor = _world.Motor;
            foreach (var other in new List<Zeldexile.Combat.EnemyBrain>(Zeldexile.Combat.EnemyBrain.Active)) other.enabled = false;
            var poi = System.Array.Find(_world.Data.pois, p => p.kind == "arvore_ancia");
            _foot = _world.WorldAt(poi.u, poi.v);
            Time.captureFramerate = 60;
            // Nothing here is judged by eye, and drawing the valley is most of the time.
            _view = Camera.main;
            if (_view != null) _view.enabled = false;
            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Rest()
        {
            PlayerInputReader.ScriptedMove = null;
            PlayerInputReader.ScriptedSprint = false;
            Time.captureFramerate = 0;
            if (_view != null) _view.enabled = true;
            _motor.StandAt(_world.SpawnPoint, 0f);
            yield return null;
        }

        private static Vector3 Way(float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;

        private void Head(Vector3 way)
        {
            var angle = Mathf.DeltaAngle(_motor.CameraRig.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            PlayerInputReader.ScriptedMove = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        /// <summary>Height of the soles over the soil, straight through any wood.</summary>
        private float Lift()
        {
            var feet = _motor.Feet;
            var soil = _world.WorldAt(feet.x - _world.Origin.x, feet.z - _world.Origin.z).y;
            foreach (var hit in Physics.RaycastAll(feet + Vector3.up * 0.4f, Vector3.down, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider.name == "arvore_ancia_solo") soil = Mathf.Max(soil, hit.point.y);
            return feet.y - soil;
        }

        private float Out() => Vector3.Distance(new Vector3(_motor.transform.position.x, 0f, _motor.transform.position.z), new Vector3(_foot.x, 0f, _foot.z));

        /// <summary>From every side, running and jumping at it, he never takes hold and never ends up on it.</summary>
        [UnityTest]
        public IEnumerator NobodyClimbsIt()
        {
            for (var side = 0; side < 16; side++)
            {
                var way = Way(side * 22.5f);
                var at = _foot + way * 21.5f;
                at = _world.WorldAt(at.x - _world.Origin.x, at.z - _world.Origin.z, 0.05f);
                _motor.StandAt(at, side * 22.5f + 180f);
                _motor.Character.Stamina.Refill();
                var worst = 0;
                var up = 0;
                for (var i = 0; i < 300; i++)
                {
                    Head(-way);
                    PlayerInputReader.ScriptedSprint = i < 160;
                    if (i > 60 && i % 50 == 0) PlayerInputReader.ScriptedJump = true;
                    yield return null;
                    Assert.That(_motor.Current, Is.Not.EqualTo(PlayerMotor.State.Climbing), $"climbed it from {side * 22.5f} degrees");
                    up = _motor.Current == PlayerMotor.State.Grounded && Lift() > SlideModel.Foothold + 0.12f ? up + 1 : 0;
                    worst = Mathf.Max(worst, up);
                }
                Assert.That(worst, Is.LessThan(4), $"stood on it from {side * 22.5f} degrees, at {_motor.transform.position - _foot}");
            }
        }

        /// <summary>Dropped all over it he always reaches the soil, soon and unhurt by the slide, and can walk away from there.</summary>
        [UnityTest]
        public IEnumerator WhoeverLandsOnItSlidesToTheSoilAndWalksAway()
        {
            var tree = GameObject.Find("arvore_ancia").GetComponent<MeshCollider>();
            var trouble = new StringBuilder();
            var spots = new List<Vector3>();
            for (var r = 7f; r <= 18f; r += 1.2f)
            for (var a = 0f; a < 360f; a += 360f / Mathf.Round(r * 1.6f))
            {
                var over = _foot + Way(a + r * 13f) * r + Vector3.up * 16f;
                if (tree.Raycast(new Ray(over, Vector3.down), out var hit, 30f) &&
                    hit.point.y > _world.WorldAt(over.x - _world.Origin.x, over.z - _world.Origin.z).y + 0.5f) spots.Add(hit.point);
            }
            // The three hollows between roots, on purpose.
            foreach (Transform lid in tree.transform) spots.Add(lid.position + Vector3.up * 0.3f);
            Assert.That(spots.Count, Is.GreaterThan(60), "too few places to fall on");
            float slowest = 0f, fastest = 0f;
            foreach (var spot in spots)
            {
                PlayerInputReader.ScriptedMove = Vector2.zero;
                _motor.StandAt(spot + Vector3.up * 0.5f, 0f);
                _motor.Character.Health.HealFully();
                var whole = _motor.Character.Health.Current;
                var time = 0f;
                var steady = 0;
                while (time < 12f && steady < 12)
                {
                    yield return null;
                    time += Time.deltaTime;
                    fastest = Mathf.Max(fastest, _motor.Sliding ? _motor.Velocity.magnitude : 0f);
                    steady = _motor.Current == PlayerMotor.State.Grounded && Lift() < SlideModel.Foothold + 0.12f ? steady + 1 : 0;
                }
                slowest = Mathf.Max(slowest, time);
                var where = $"{spot - _foot} -> {_motor.transform.position - _foot}, {time:F1} s";
                if (steady < 12) { trouble.AppendLine("never reached the soil: " + where); continue; }
                if (_motor.Character.Health.Current < whole) trouble.AppendLine("the slide hurt: " + where);
                for (time = 0f; time < 12f && Out() < 19.5f; time += Time.deltaTime)
                {
                    var way = _motor.transform.position - _foot;
                    way.y = 0f;
                    Head(way.normalized);
                    PlayerInputReader.ScriptedSprint = true;
                    yield return null;
                }
                PlayerInputReader.ScriptedSprint = false;
                if (Out() < 19.5f) trouble.AppendLine("shut in: " + where + $", stopped at {_motor.transform.position - _foot}");
            }
            Debug.Log($"Árvore Anciã: {spots.Count} quedas, a mais demorada {slowest:F1} s, escorregão mais rápido {fastest:F1} m/s\n{trouble}");
            Assert.That(trouble.ToString(), Is.Empty);
        }
    }
}
