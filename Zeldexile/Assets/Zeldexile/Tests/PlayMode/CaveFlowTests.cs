using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Domain;
using Zeldexile.Gameplay;
using Zeldexile.Player;
using Zeldexile.World;
using Zeldexile.World.Atmosphere;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>On foot through the cave: the hero walks over dry rock and never sinks into it.</summary>
    public sealed class CaveFlowTests
    {
        private RegionWorld _world;
        private PlayerMotor _motor;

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
            Time.captureFramerate = 60;
            AtmosphereController.Current.Set(10f, WeatherKind.Clear);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Rest()
        {
            PlayerInputReader.ScriptedMove = null;
            Time.captureFramerate = 0;
            _motor.StandAt(_world.SpawnPoint, 0f);
            yield return null;
        }

        private static float Floor(Vector3 p, float above) =>
            Physics.Raycast(p + Vector3.up * above, Vector3.down, out var hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : float.NegativeInfinity;

        private void Head(Vector3 goal)
        {
            var to = goal - _motor.transform.position;
            var angle = Mathf.DeltaAngle(_motor.CameraRig.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            PlayerInputReader.ScriptedMove = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        /// <summary>On a fast computer the body sank into the slope to the waist when a downhill run ran out of breath.</summary>
        [UnityTest]
        public IEnumerator RunningOutOfBreathDownTheCaveKeepsTheBodyAboveTheRock([Values(60, 240, 500)] int rate)
        {
            var hips = _motor.GetComponentsInChildren<Transform>().First(t => t.name == "Hips");
            _motor.Character.TakeUpArms();
            var way = SettlementCapture.WayDown;
            var at = _world.Origin + new Vector3(way[1].x, 27f, way[1].y);
            at.y = _world.Cave.FloorY(at, 1.5f) + 0.05f;
            _motor.StandAt(at, 0f);
            _motor.Character.Stamina.Refill();
            yield return null;
            Time.captureFramerate = rate;
            int next = 2, dir = 1;
            var lowest = 9f;
            var tired = false;
            for (var time = 0f; time < 9.5f; time += Time.deltaTime)
            {
                var goal = _world.Origin + new Vector3(way[next].x, _motor.transform.position.y - _world.Origin.y, way[next].y);
                if ((goal - _motor.transform.position).magnitude < 1.2f && (next += dir) >= way.Length) next += 2 * (dir = -1);
                Head(goal);
                PlayerInputReader.ScriptedSprint = true;
                yield return null;
                tired |= _motor.Character.Stamina.Exhausted;
                if (time > 0.3f && _motor.Current == PlayerMotor.State.Grounded) lowest = Mathf.Min(lowest, hips.position.y - Floor(hips.position, 1.1f));
            }
            PlayerInputReader.ScriptedSprint = false;
            Assert.That(tired, Is.True, "The run was too short to tire the hero.");
            Assert.That(lowest, Is.GreaterThan(0.55f), "The body sank into the rock.");
        }

        /// <summary>Real windows: seen through, opened by hand from inside and from outside, clear for the arrows and never
        /// for the body, with nothing in the way of their leaves.</summary>
        [UnityTest]
        public IEnumerator WindowsOpenByHandAndLetTheArrowsThrough()
        {
            var report = new StringBuilder();
            foreach (var house in _world.Houses.Where(h => h.Site.Kind != Zeldexile.Domain.Regions.BuildingKind.Barn))
            {
                var reached = house.Windows.All.Where(w => w.Latch != null).ToList();
                report.Append($"{house.Site.Id}: {reached.Count} de {house.Windows.All.Count}; ");
                Assert.That(reached.Count, Is.GreaterThanOrEqualTo(4), $"{house.Site.Name}: too few windows to open. {report}");
                var window = reached[0];
                var gap = window.GetComponent<BoxCollider>();
                var outward = window.transform.forward;
                // The hand reaches the latch from both sides of the wall, and it is the nearest thing there.
                foreach (var side in new[] { 1f, -1f })
                {
                    var at = window.transform.position + outward * (side * (gap.size.z * 0.5f + 0.5f));
                    at.y = Floor(at, 0.4f) + 0.05f;
                    _motor.StandAt(at, Mathf.Atan2(-outward.x * side, -outward.z * side) * Mathf.Rad2Deg);
                    for (var i = 0; i < 5; i++) yield return null;
                    Assert.That(Interactable.Nearest(_motor.transform.position), Is.SameAs(window.Latch), $"{house.Site.Name}: the latch is out of reach, side {side}.");
                    Assert.That(window.Latch.Prompt, Is.EqualTo(window.Open ? "Fechar a janela" : "Abrir a janela"));
                    var before = window.Swing;
                    window.Latch.Interact(_motor.Character);
                    for (var i = 0; i < 180; i++) yield return null;
                    Assert.That(window.Swing, Is.EqualTo(1f - before).Within(0.001f), $"{house.Site.Name}: the leaves did not turn.");
                }

                window.Set(true);
                var middle = window.transform.TransformPoint(gap.center);
                Assert.That(Physics.Raycast(middle + outward * 1.2f, -outward, out var hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider == gap, Is.True, $"{house.Site.Name}: something stands in the window ({hit.collider}).");
                Assert.That(HouseWindow.IsAir(gap), Is.True);
                window.Set(false);
                Assert.That(HouseWindow.IsAir(gap), Is.False);
            }

            Debug.Log("Janelas ao alcance: " + report);
        }

        /// <summary>No tent, cart, stall, pole or stake of a camp gives a hold: from the ground, at a run or with a jump.</summary>
        [UnityTest]
        public IEnumerator NothingACampIsMadeOfCanBeClimbed()
        {
            var tried = 0;
            foreach (var mark in Object.FindObjectsByType<NoHolds>(FindObjectsInactive.Exclude))
            {
                var solid = mark.GetComponent<Collider>();
                if (solid == null || solid.bounds.size.y < 1.4f) continue;
                var box = solid.bounds;
                foreach (var way in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    var chest = new Vector3(box.center.x, box.min.y + 1.1f, box.center.z);
                    var from = chest - way * (Mathf.Abs(Vector3.Dot(box.extents, way)) + 1.1f);
                    var at = new Vector3(from.x, Floor(from, 0.6f) + 0.05f, from.z);
                    if (Mathf.Abs(at.y + 1.1f - from.y) > 0.5f) continue;
                    if (Physics.CheckCapsule(at + Vector3.up * 0.45f, at + Vector3.up * 1.4f, 0.32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(at + Vector3.up * 1.1f, way, out var hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider != solid) continue;
                    tried++;
                    _motor.StandAt(at, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
                    _motor.Character.Stamina.Refill();
                    for (var i = 0; i < 45; i++)
                    {
                        Head(at + way * 4f);
                        if (i == 25) PlayerInputReader.ScriptedJump = true;
                        yield return null;
                        Assert.That(_motor.Current, Is.Not.EqualTo(PlayerMotor.State.Climbing), $"Climbed {mark.transform.parent.parent?.name}/{mark.name} at {at}.");
                    }
                    break;
                }
                if (tried >= 60) break;
            }
            Debug.Log($"Estruturas tentadas: {tried}");
            Assert.That(tried, Is.GreaterThanOrEqualTo(15), "Too few structures were reached.");
        }

        /// <summary>Walls can be climbed; a door never, closed or open, from the front, from the side or from above.</summary>
        [UnityTest]
        public IEnumerator WallsAreClimbedButNeverTheDoors()
        {
            foreach (var house in _world.Houses.Where(h => h.Door != null))
            {
                var front = house.transform.forward;
                var side = house.transform.right;
                var door = house.Door.transform.position;
                foreach (var open in new[] { false, true })
                foreach (var shift in new[] { -0.7f, 0f, 0.7f })
                {
                    house.Door.Set(open);
                    var at = door + front * 1.5f + side * shift;
                    at.y = Floor(at, 1.2f) + 0.05f;
                    _motor.StandAt(at, house.Site.Yaw + 180f);
                    _motor.Character.Stamina.Refill();
                    for (var i = 0; i < 70; i++)
                    {
                        Head(at - front * 3f);
                        if (i == 40) PlayerInputReader.ScriptedJump = true;
                        yield return null;
                        Assert.That(_motor.Current, Is.Not.EqualTo(PlayerMotor.State.Climbing), $"{house.Site.Name}: climbed the door (open {open}, {shift}).");
                    }
                }
                house.Door.Set(false);

                // Up the plain wall next to it, then across towards the door: the hands stop at the frame.
                var climbed = false;
                foreach (var shift in new[] { 2.2f, -2.2f, 3.1f, -3.1f, 3.9f, -3.9f })
                {
                    var at = door + front * 1.3f + side * shift;
                    at.y = Floor(at, 1.2f) + 0.05f;
                    if (Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.4f, 0.36f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    _motor.StandAt(at, house.Site.Yaw + 180f);
                    for (var i = 0; i < 70 && _motor.Current != PlayerMotor.State.Climbing; i++)
                    {
                        Head(at - front * 3f);
                        yield return null;
                    }
                    if (_motor.Current != PlayerMotor.State.Climbing) continue;
                    climbed = true;
                    for (var i = 0; i < 200 && _motor.Current == PlayerMotor.State.Climbing; i++)
                    {
                        // On a wall the stick is up and across, whatever the camera sees.
                        PlayerInputReader.ScriptedMove = new Vector2(i < 25 ? 0f : Mathf.Sign(shift), i < 25 ? 0.6f : 0f);
                        yield return null;
                        Assert.That(Zeldexile.World.Region.Doorways.Bars(_motor.transform.position, 0f), Is.False, $"{house.Site.Name}: hangs over the door.");
                    }
                    break;
                }
                PlayerInputReader.ScriptedMove = null;
                Debug.Log($"{house.Site.Name}: parede ao lado da porta {(climbed ? "escalada" : "sem lugar livre")}");
            }
        }
    }
}
