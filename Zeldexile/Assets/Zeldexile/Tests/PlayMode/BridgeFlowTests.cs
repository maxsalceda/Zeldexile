using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zeldexile.Gameplay;
using Zeldexile.World.Region;
using Bridge = Zeldexile.World.Region.BridgeBuilder.Built;

namespace Zeldexile.Tests
{
    public sealed class BridgeFlowTests
    {
        [UnityTest]
        public IEnumerator EveryDeckClearsTheBanksAndCarriesTrafficInBothDirections()
        {
            if (RegionWorld.Current == null)
            {
                SceneManager.LoadScene("ValeInicial");
                for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            }
            var world = RegionWorld.Current;
            Assert.That(world, Is.Not.Null);
            Assert.That(world.Bridges.Count, Is.EqualTo(world.Terrain.Bridges.Count));
            Assert.That(world.Bridges.Count, Is.GreaterThanOrEqualTo(4));
            var paths = GameObject.Find("Trilhas").GetComponentsInChildren<MeshFilter>();
            var hero = world.Player.GetComponent<CharacterController>();
            var walker = new GameObject("Teste de travessia") { layer = world.Player.gameObject.layer };
            try
            {
                var capsule = walker.AddComponent<CharacterController>();
                capsule.height = hero.height;
                capsule.radius = hero.radius;
                capsule.center = hero.center;
                capsule.slopeLimit = hero.slopeLimit;
                capsule.stepOffset = hero.stepOffset;
                capsule.skinWidth = hero.skinWidth;
                Physics.SyncTransforms();
                foreach (var bridge in world.Bridges)
                {
                    var heading = (bridge.B - bridge.A).normalized;
                    var right = Vector3.Cross(Vector3.up, heading);
                    var a = bridge.A - heading * BridgeBuilder.Overlap;
                    var b = bridge.B + heading * BridgeBuilder.Overlap;
                    VerifyPaths(bridge, a, b, right, paths);
                    VerifyFloor(world, bridge, a, b, right);

                    var lane = bridge.Width * 0.5f - capsule.radius - 0.20f;
                    var covered = 0;
                    foreach (var side in new[] { -lane, 0f, lane })
                    {
                        var shift = right * side;
                        covered += Cross(capsule, bridge, a + shift, b + shift, 4f);
                        covered += Cross(capsule, bridge, b + shift, a + shift, 7f);
                    }
                    Debug.Log($"{bridge.Name}: six crossings at 4/7 m/s, lanes 0 and ±{lane:F2} m, {covered} grounded samples on deck.");
                }
            }
            finally
            {
                walker.SetActive(false);
                Object.Destroy(walker);
            }
            yield return null;
        }

        // The ribbons have no colliders. Check the actual rendered triangles against the plank
        // footprint, including the overlap beyond the rails. A missing trail must also fail.
        private static void VerifyPaths(Bridge bridge, Vector3 a, Vector3 b, Vector3 right, MeshFilter[] paths)
        {
            var length = Vector3.Distance(a, b);
            var axis = (b - a) / length;
            var half = bridge.Width * 0.5f;
            var joins = new int[2];
            foreach (var filter in paths)
            {
                var mesh = filter.sharedMesh;
                var points = mesh.vertices;
                for (var k = 0; k < points.Length; k++)
                {
                    var delta = filter.transform.TransformPoint(points[k]) - a;
                    var x = Vector3.Dot(delta, right);
                    var z = Vector3.Dot(delta, axis);
                    points[k] = new Vector3(x, delta.y, z);
                    if (Mathf.Abs(delta.y) > 0.18f) continue;
                    var end = z < length * 0.5f ? 0 : 1;
                    if (Mathf.Abs(z - end * length) > 0.012f) continue;
                    if (Mathf.Abs(x) < 0.02f) joins[end] |= 1;
                    if (Mathf.Abs(x - half) < 0.02f) joins[end] |= 2;
                    if (Mathf.Abs(x + half) < 0.02f) joins[end] |= 4;
                }

                var faces = mesh.triangles;
                for (var k = 0; k < faces.Length; k += 3)
                {
                    var p = points[faces[k]];
                    var q = points[faces[k + 1]];
                    var r = points[faces[k + 2]];
                    if (p.z < 0.01f && q.z < 0.01f && r.z < 0.01f) continue;
                    if (p.z > length - 0.01f && q.z > length - 0.01f && r.z > length - 0.01f) continue;
                    if (p.x < -half && q.x < -half && r.x < -half) continue;
                    if (p.x > half && q.x > half && r.x > half) continue;
                    Assert.Fail($"{bridge.Name}: {mesh.name} over the boards at {p}, {q}, {r}");
                }
            }
            Assert.That(joins, Is.EqualTo(new[] { 7, 7 }), bridge.Name + ": path missing a corner or the middle of a bank");
        }

        private static void VerifyFloor(RegionWorld world, Bridge bridge, Vector3 a, Vector3 b, Vector3 right)
        {
            var hits = new RaycastHit[16];
            var steps = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.16f);
            var minGap = float.PositiveInfinity;
            var maxStep = 0f;
            var maxError = 0f;
            var axis = (b - a).normalized;
            // Sample almost to each rail, and within 2 cm of the first and last planks.
            for (var lane = -3; lane <= 3; lane++)
            for (var i = 0; i <= steps; i++)
            {
                var p = Vector3.Lerp(a + axis * 0.02f, b - axis * 0.02f, (float)i / steps);
                p += right * (lane / 3f * (bridge.Width * 0.5f - 0.05f));
                var count = Physics.RaycastNonAlloc(p + Vector3.up * 4f, Vector3.down, hits, 100f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var deck = float.NegativeInfinity;
                var soil = float.NegativeInfinity;
                var top = float.NegativeInfinity;
                for (var j = 0; j < count; j++)
                {
                    var hit = hits[j];
                    top = Mathf.Max(top, hit.point.y);
                    if (hit.collider.gameObject == bridge.Root) deck = Mathf.Max(deck, hit.point.y);
                    if (IsGround(hit.collider)) soil = Mathf.Max(soil, hit.point.y);
                }
                if (count == hits.Length || Mathf.Abs(deck - bridge.DeckY) > 0.003f || top > deck + 0.003f || float.IsInfinity(soil))
                    Assert.Fail($"{bridge.Name}: invalid floor at {p}, deck {deck}, ground {soil}, top {top}");
                minGap = Mathf.Min(minGap, deck - soil);
                if (i == 0 || i == steps) maxStep = Mathf.Max(maxStep, deck - soil);
                var baked = world.Field.WorldY(p.x - world.Origin.x, p.z - world.Origin.z);
                maxError = Mathf.Max(maxError, Mathf.Abs(baked - soil));
            }
            Debug.Log($"{bridge.Name}: {7 * (steps + 1)} rays, minimum clearance {minGap:F3} m, largest bank step {maxStep:F3} m, height error {maxError:F4} m.");
            Assert.That(maxError, Is.LessThan(0.005f), bridge.Name + ": collider differs from height field");
            Assert.That(minGap, Is.GreaterThan(0.012f), bridge.Name + ": soil at plank surface");
            Assert.That(maxStep, Is.LessThan(0.20f), bridge.Name + ": excessive last step");
        }

        /// <summary>The terrain, or the earth of a road over it.</summary>
        private static bool IsGround(Collider c) => c is MeshCollider && (c.name.StartsWith("Setor ") || c.name == "Terra da estrada");

        private static int Cross(CharacterController capsule, Bridge bridge, Vector3 a, Vector3 b, float speed)
        {
            var forward = (b - a).normalized;
            var distance = Vector3.Distance(a, b);
            var start = a - forward * 1.5f;
            Assert.That(Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out var floor, 6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, bridge.Name);
            Assert.That(IsGround(floor.collider), Is.True, bridge.Name + ": " + floor.collider.name);
            capsule.enabled = false;
            capsule.transform.position = floor.point + Vector3.up * 0.15f;
            capsule.enabled = true;
            Physics.SyncTransforms();
            capsule.Move(Vector3.down * 0.4f);
            var stride = speed / 60f;
            var frames = Mathf.CeilToInt((distance + 3f) / stride) + 12;
            var samples = 0;
            var lowest = float.PositiveInfinity;
            var highest = float.NegativeInfinity;
            for (var i = 0; i < frames; i++)
            {
                var previous = capsule.transform.position;
                capsule.Move(forward * stride + Vector3.down * (2f / 60f));
                if (!capsule.isGrounded) capsule.Move(Vector3.down * capsule.stepOffset);
                var p = capsule.transform.position;
                var progress = Vector3.Dot(p - a, forward);
                var drift = Vector3.Cross(forward, p - a).y;
                if (!capsule.isGrounded || Mathf.Abs(p.y - previous.y) > 0.21f || Mathf.Abs(drift) > 0.18f)
                    Assert.Fail($"{bridge.Name}: broken stride at {p}, from {a} at {speed} m/s");
                if (progress > 0.35f && progress < distance - 0.35f)
                {
                    // Skin is a contact margin. The capsule may sit anywhere within it, but
                    // should not bob over the seams or strike details on the flat deck.
                    var gap = p.y + capsule.center.y - capsule.height * 0.5f - bridge.DeckY;
                    if (gap < -0.015f || gap > capsule.skinWidth + 0.015f)
                        Assert.Fail($"{bridge.Name}: capsule left the boards at {p}");
                    lowest = Mathf.Min(lowest, gap);
                    highest = Mathf.Max(highest, gap);
                    samples++;
                }
                if (progress >= distance + 1.4f)
                {
                    Assert.That(samples * stride, Is.GreaterThan(distance - 1f), bridge.Name);
                    Assert.That(highest - lowest, Is.LessThan(0.02f), bridge.Name + ": vertical jitter on deck");
                    Assert.That(Physics.Raycast(p + Vector3.up, Vector3.down, out var landing, 2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, bridge.Name);
                    Assert.That(IsGround(landing.collider), Is.True, bridge.Name + ": did not exit onto the bank");
                    return samples;
                }
            }
            Assert.Fail($"{bridge.Name}: stalled at {capsule.transform.position} crossing from {a} to {b}");
            return 0;
        }
    }
}
