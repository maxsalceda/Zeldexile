using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zeldexile.Domain.Regions;
using Zeldexile.Gameplay;

namespace Zeldexile.Tests
{
    /// <summary>The roads of the valley have beds, crown and banks, and everything that asks for the ground gets the same answer.</summary>
    public sealed class RoadReliefTests
    {
        private RegionWorld _world;

        [UnitySetUp]
        public IEnumerator Load()
        {
            if (RegionWorld.Current == null)
            {
                SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }

            _world = RegionWorld.Current;
            Assert.That(_world, Is.Not.Null);
            Physics.SyncTransforms();
        }

        /// <summary>The earth of the roads under a point, if there is any.</summary>
        private bool Earth(float u, float v, out float height)
        {
            var from = _world.Origin + new Vector3(u, _world.Field.Bare(u, v) + 0.6f, v);
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider.name == "Terra da estrada")
                {
                    height = hit.point.y - _world.Origin.y;
                    return true;
                }
            height = 0f;
            return false;
        }

        [UnityTest]
        public IEnumerator FeetPrintsAndEyesAgreeOnTheGroundOfTheRoads()
        {
            int seen = 0, raised = 0;
            for (var path = 0; path < _world.Terrain.PathCount; path++)
            {
                var line = _world.Terrain.PathLineOf(path);
                for (var s = 5f; s < line.Length - 5f; s += 7.3f)
                {
                    var p = line.At(s, out var dir);
                    for (var x = -1.6f; x <= 1.6f; x += 0.4f)
                    {
                        var at = p + dir.Left * x;
                        if (!Earth(at.u, at.v, out var height)) continue;
                        seen++;
                        // Two strips share a crossroads: the ray may meet the lower one first in its list, never a higher ground than the field tells.
                        Assert.That(height, Is.LessThanOrEqualTo(_world.Field.Height(at.u, at.v) + 0.004f), $"{_world.Terrain.PathDataOf(path).name}, {s:0} m, {x:0.0}");
                        if (_world.Field.Height(at.u, at.v) - _world.Field.Bare(at.u, at.v) > 0.05f) raised++;
                    }
                }
            }

            Assert.That(seen, Is.GreaterThan(4000), "The roads have no ground of their own.");
            Assert.That(raised, Is.GreaterThan(seen / 4), "The roads are flat.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WhereRoadsMeetTheCartsThatTurnLeaveRealMarks()
        {
            int meetings = 0, looked = 0, carved = 0;
            foreach (var meeting in RoadJunction.Find(_world.Terrain))
            {
                if (meeting.Courses.Count == 0) continue;
                meetings++;
                foreach (var course in meeting.Courses)
                    for (var i = 2; i < course.Length - 2; i += 3)
                    {
                        if (P2.Distance(course[i], meeting.Node) > meeting.Inner - 1.5f) continue;
                        var wheel = course[i] + (course[i + 1] - course[i - 1]).Normalized.Left * (RoadProfile.Gauge * 0.5f);
                        if (_world.Field.Nearest(wheel.u, wheel.v).Water != WaterKind.None) continue;
                        looked++;
                        Assert.That(Earth(wheel.u, wheel.v, out var height), Is.True, $"No ground at {wheel.u:0.0}, {wheel.v:0.0}.");
                        Assert.That(height, Is.LessThanOrEqualTo(_world.Field.Height(wheel.u, wheel.v) + 0.004f));
                        // The mark lies under the earth beside it.
                        var beside = 0f;
                        for (var k = 0; k < 8; k++)
                        {
                            float u = wheel.u + 0.4f * Mathf.Cos(k * Mathf.PI / 4f), v = wheel.v + 0.4f * Mathf.Sin(k * Mathf.PI / 4f);
                            beside = Mathf.Max(beside, _world.Field.Height(u, v) - _world.Field.Bare(u, v));
                        }

                        if (beside - (_world.Field.Height(wheel.u, wheel.v) - _world.Field.Bare(wheel.u, wheel.v)) > 0.02f) carved++;
                    }
            }

            Assert.That(meetings, Is.GreaterThan(8));
            Assert.That(looked, Is.GreaterThan(300));
            Assert.That(carved, Is.GreaterThan(looked * 0.6f), "The courses of the carts are only painted.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheMainRoadHasTwoBedsAndAHighCrownAndNoneOnTheBridges()
        {
            var line = _world.Terrain.PathLineOf(0);
            var profile = RoadProfile.Of(_world.Terrain, 0);
            int found = 0, looked = 0;
            for (var s = 20f; s < line.Length - 20f; s += 11f)
            {
                var p = line.At(s, out var dir);
                var alone = true;
                foreach (var bridge in _world.Terrain.Bridges)
                    alone &= P2.Distance(p, bridge.A) > 12f && P2.Distance(p, bridge.B) > 12f;
                for (var other = 1; other < _world.Terrain.PathCount; other++) alone &= _world.Terrain.PathLineOf(other).Nearest(p, out _) > 11f;
                if (!alone || !Earth(p.u, p.v, out _)) continue;
                looked++;
                var c = profile.At(s, _world.Terrain.PathHalfWidth(0, s), 0f);
                float Over(float x)
                {
                    var at = p + dir.Left * x;
                    return _world.Field.Height(at.u, at.v) - _world.Field.Bare(at.u, at.v);
                }

                var crown = Over((c.Plus + c.Minus) * 0.5f);
                if (crown - Over(c.Plus) > 0.045f && crown - Over(c.Minus) > 0.045f) found++;
            }

            Assert.That(looked, Is.GreaterThan(80));
            Assert.That(found, Is.GreaterThan(looked * 0.8f), "The wheel beds are missing.");
            foreach (var bridge in _world.Terrain.Bridges)
                Assert.That(_world.Field.Height(bridge.A.u, bridge.A.v) - _world.Field.Bare(bridge.A.u, bridge.A.v), Is.LessThan(0.02f), "A step at the mouth of a bridge.");
            yield return null;
        }
    }
}
