using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Tests
{
    /// <summary>The owner's rule for the Serra da Quebra-Cangalha: there are only two ways through it, and no way over it.</summary>
    public sealed class SouthRangeFlowTests
    {
        private RegionWorld _valley, _south;
        private PlayerMotor _motor;
        private Camera _view;

        // What lives and is drawn around has no part in where the rock lets him stand, and took most of the time.
        private static readonly HashSet<string> Around = new HashSet<string>
        {
            "GameHud", "HeroStage", "VillageLife", "VillagerActor", "CorralHerd", "TameAnimal", "CampDog", "DogBody", "GoblinActor", "BugioActor", "TrollActor",
            "GelecaActor", "FlamirubuActor", "MapinguariActor", "AndiraSwarm", "CrabColony", "ValleyBirds", "ValleySwifts", "MeadowSwarms", "LakeLife", "LakeBed",
            "BlossomPetals", "WeatherEffects", "AirMotes", "ValleySound", "Footprints", "StreamedGrass", "CampfireLook", "HouseWindows"
        };
        private readonly List<MonoBehaviour> _resting = new List<MonoBehaviour>();

        [UnitySetUp]
        public IEnumerator LoadRegions()
        {
            if (RegionWorld.Current == null)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }
            _valley = RegionWorld.Current;
            foreach (var one in RegionWorld.All) if (one.Data.id == RegionIds.South) _south = one;
            Assert.That(_south, Is.Not.Null, "The mata is not beside the valley.");
            _motor = _valley.Motor;
            foreach (var other in new List<Zeldexile.Combat.EnemyBrain>(Zeldexile.Combat.EnemyBrain.Active)) other.enabled = false;
            Time.captureFramerate = 60;
            // Nothing here is judged by eye.
            _view = Camera.main;
            if (_view != null) _view.enabled = false;
            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            foreach (var one in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (one.enabled && Around.Contains(one.GetType().Name) && !one.transform.IsChildOf(_motor.transform))
                {
                    one.enabled = false;
                    _resting.Add(one);
                }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Rest()
        {
            PlayerInputReader.ScriptedMove = null;
            PlayerInputReader.ScriptedSprint = PlayerInputReader.ScriptedJump = false;
            Time.captureFramerate = 0;
            if (_view != null) _view.enabled = true;
            foreach (var one in _resting) if (one != null) one.enabled = true;
            _resting.Clear();
            _motor.StandAt(_valley.SpawnPoint, 0f);
            yield return null;
        }

        private void Head(Vector3 way)
        {
            var angle = Mathf.DeltaAngle(_motor.CameraRig.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            PlayerInputReader.ScriptedMove = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        private P2 Here => new P2(_motor.transform.position.x - _south.Origin.x, _motor.transform.position.z - _south.Origin.z);

        /// <summary>Closed rock all around, not only the first of it beside the foot.</summary>
        private bool Inside(P2 p) => _south.Shed.Inside(p.u, p.v);

        private string Touching()
        {
            var text = "";
            foreach (var one in Physics.OverlapSphere(_motor.transform.position + Vector3.up * 0.9f, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                if (!one.transform.IsChildOf(_motor.transform)) text += " " + one.name;
            return text;
        }

        /// <summary>First closed rock met when walking at the range from the valley (step -1) or from the mata (step 1).</summary>
        private float FootOf(float u, int step)
        {
            for (var v = step > 0 ? 1240f : 1499f; v > 1240f - 1f && v < 1500f; v += step)
                if (_south.Shed.Near(u, v)) return v;
            return float.NaN;
        }

        /// <summary>From both sides, running, jumping and grabbing at it, he gets no farther than the foot of the rock.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator NobodyClimbsTheRange()
        {
            var trouble = new StringBuilder();
            foreach (var step in new[] { 1, -1 })
            foreach (var u in new[] { 40f, 150f, 260f, 370f, 560f, 660f, 740f, 880f, 960f })
            {
                var foot = FootOf(u, step);
                if (float.IsNaN(foot)) { trouble.AppendLine($"no rock at u = {u}"); continue; }
                _motor.StandAt(_south.WorldAt(u, foot - step * 5f, 0.1f), step > 0 ? 0f : 180f);
                _motor.Character.Stamina.Refill();
                _motor.Character.Health.HealFully();
                float deepest = 0f, highest = 0f;
                var held = 0;
                for (var i = 0; i < 600; i++)
                {
                    // Not only straight at it: along the foot as well, looking for a way up.
                    Head(Quaternion.Euler(0f, 50f * Mathf.Sin(i * 0.02f), 0f) * new Vector3(0f, 0f, step));
                    PlayerInputReader.ScriptedSprint = i % 200 < 120;
                    if (i > 40 && i % 45 == 0) PlayerInputReader.ScriptedJump = true;
                    if (i % 200 == 0) _motor.Character.Stamina.Refill();
                    yield return null;
                    var p = Here;
                    if (!Inside(p)) { held = 0; continue; }
                    deepest = Mathf.Max(deepest, step * (p.v - FootOf(p.u, step)));
                    highest = Mathf.Max(highest, _motor.transform.position.y - _south.WorldAt(p.u, FootOf(p.u, step)).y);
                    held = _motor.Current is PlayerMotor.State.Climbing or PlayerMotor.State.Grounded ? held + 1 : 0;
                    if (held <= 20) continue;
                    trouble.AppendLine($"{_motor.Current} on the rock at {p} (u = {u}, from the {(step > 0 ? "south" : "north")})");
                    break;
                }

                Debug.Log($"[serra] u {u} passo {step}: entrou {deepest:0.0} m, subiu {highest:0.0} m");
                if (deepest > 14f) trouble.AppendLine($"got {deepest:0.0} m into the range at u = {u} from the {(step > 0 ? "south" : "north")}");
            }

            Assert.That(trouble.ToString(), Is.Empty);
        }

        /// <summary>Wherever he comes down on it (a glider from anywhere, a wave, a developer's jump), he ends on open land on the same side.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator WhoeverLandsOnTheRangeEndsOnHisOwnSide()
        {
            var trouble = new StringBuilder();
            var drops = 0;
            var slowest = 0f;
            foreach (var crest in _south.Shed.Crests)
            for (var k = 1; k < crest.Length; k += 14)
            foreach (var side in new[] { 4f, -4f, 22f, -22f })
            {
                var from = new P2(crest[k].u, crest[k].v + side);
                if (!_south.Shed.Near(from.u, from.v)) continue;
                drops++;
                PlayerInputReader.ScriptedMove = Vector2.zero;
                _motor.StandAt(_south.WorldAt(from.u, from.v, 7f), side > 0f ? 0f : 180f);
                _motor.Character.Health.HealFully();
                var time = 0f;
                var steady = 0;
                while (time < 60f && steady < 12)
                {
                    yield return null;
                    time += Time.deltaTime;
                    // He keeps trying to go back over the ridge, nearly the whole way down.
                    if (_south.Shed.Way(Here.u, Here.v, out _, out var left) && left > 12f) Head(new Vector3(0f, 0f, -Mathf.Sign(side)));
                    else PlayerInputReader.ScriptedMove = Vector2.zero;
                    steady = _motor.Current is PlayerMotor.State.Grounded && !Inside(Here) ? steady + 1 : 0;
                }

                slowest = Mathf.Max(slowest, time);
                Debug.Log($"[serra] queda {from} -> {Here}: {time:0.0} s");
                if (steady < 12) trouble.AppendLine($"still on the rock after {time:0} s: {from} -> {Here}, {_motor.Current}, sliding {_motor.Sliding}, among{Touching()}");
                else if (_south.Terrain.Ranges.All(range => !range.InCleft(Here)) && _south.Shed.SideOf(Here.u, Here.v) == -_south.Shed.SideOf(from.u, from.v)) trouble.AppendLine($"came out on the other side: {from} -> {Here}");
            }

            Debug.Log($"[serra] {drops} quedas, a mais demorada {slowest:0.0} s\n{trouble}");
            Assert.That(drops, Is.GreaterThan(20));
            Assert.That(trouble.ToString(), Is.Empty);
        }

        /// <summary>The name of a region is said once he has really come into it, and turning back inside a cleft says nothing.</summary>
        [UnityTest]
        public IEnumerator TheNameOfARegionIsSaidOncePerCrossing()
        {
            var said = new List<string>();
            void Hear(string text) => said.Add(text);
            IEnumerator Stand(float u, float v)
            {
                _motor.StandAt(_south.WorldAt(u, v, 0.1f), 0f);
                for (var i = 0; i < 90; i++) yield return null;
            }

            yield return Stand(346f, 940f);
            _motor.Character.Announced += Hear;
            try
            {
                yield return Stand(470f, 1378f);
                Assert.That(said, Is.Empty, "Inside the cleft.");
                yield return Stand(346f, 940f);
                Assert.That(said, Is.Empty, "He turned back.");
                _motor.StandAt(_valley.WorldAt(480f, 60f, 0.1f), 0f);
                for (var i = 0; i < 90; i++) yield return null;
                Assert.That(said, Is.EqualTo(new[] { _valley.Data.name }));
                yield return Stand(470f, 1378f);
                yield return Stand(346f, 940f);
                Assert.That(said, Is.EqualTo(new[] { _valley.Data.name, _south.Data.name }));
            }
            finally
            {
                _motor.Character.Announced -= Hear;
            }
        }

        /// <summary>Both clefts, in both directions, on foot and without a jump.</summary>
        [UnityTest]
        public IEnumerator BothCleftsAreWalkedEndToEnd()
        {
            var trouble = new StringBuilder();
            foreach (var cleft in _south.Data.ranges[0].clefts)
            foreach (var back in new[] { false, true })
            {
                var line = new Polyline(cleft.points);
                var length = line.Length;
                P2 Along(float s) => line.At(Mathf.Clamp(back ? length - s : s, 0f, length), out _);
                var start = Along(0f);
                var next = Along(4f);
                _motor.StandAt(_south.WorldAt(start.u, start.v, 0.1f), Mathf.Atan2(next.u - start.u, next.v - start.v) * Mathf.Rad2Deg);
                _motor.Character.Health.HealFully();
                float s = 0f, time = 0f, still = 0f;
                var slid = false;
                while (s < length - 2f && time < 180f && still < 6f)
                {
                    var target = Along(s + 4f);
                    var here = Here;
                    Head(new Vector3(target.u - here.u, 0f, target.v - here.v).normalized);
                    yield return null;
                    time += Time.deltaTime;
                    still += Time.deltaTime;
                    slid |= _motor.Sliding;
                    here = Here;
                    while (s < length && P2.Distance(here, Along(s + 0.5f)) < P2.Distance(here, Along(s)))
                    {
                        s += 0.5f;
                        still = 0f;
                    }
                }

                var name = $"{cleft.name}{(back ? " (volta)" : "")}";
                Debug.Log($"[serra] {name}: {s:0} de {length:0} m em {time:0} s");
                if (s < length - 2f) trouble.AppendLine($"{name}: stopped at {Here}, {s:0} of {length:0} m, {_motor.Current}");
                if (slid) trouble.AppendLine($"{name}: the wall shed him on the way");
            }

            Assert.That(trouble.ToString(), Is.Empty);
        }
    }
}
