using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Gameplay;
using Zeldexile.World;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>Barrels, pots, crates and baskets of the valley: at rest until touched, then heavy, rolling and breakable.</summary>
    public sealed class LoosePropTests
    {
        [UnitySetUp]
        public IEnumerator LoadRegion()
        {
            // A fresh valley: other tests may have broken what stood here.
            UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
            yield return null;
            for (var i = 0; i < 5 && RegionWorld.Current == null; i++) yield return null;
            Assert.That(RegionWorld.Current, Is.Not.Null, "RegionWorld did not start.");
            yield return null;
        }

        private static LooseProp Outdoors(LooseKind kind, bool full) => LooseProp.All.First(p =>
            p.Thing.Kind == kind && (!full || p.Thing.Spills || kind == LooseKind.Barrel && p.Thing.Full) &&
            !Physics.Raycast(p.Solid.bounds.center + Vector3.up * 0.9f, Vector3.up, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));

        [UnityTest]
        public IEnumerator TheyRestUntilSomebodyTouchesThem()
        {
            foreach (LooseKind kind in System.Enum.GetValues(typeof(LooseKind)))
                Assert.That(LooseProp.All.Count(p => p.Thing.Kind == kind), Is.GreaterThan(3), $"Too few of {kind}");
            for (var i = 0; i < 60; i++) yield return null;
            foreach (var prop in LooseProp.All)
            {
                Assert.That(prop.Stirred, Is.False, $"{prop.name} moved by itself at {prop.transform.position}");
                Assert.That(prop.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(100));
            }
        }

        [UnityTest]
        public IEnumerator ClayFallsAtAFistAndBreaksAtAWeapon()
        {
            var pot = Outdoors(LooseKind.Pot, false);
            Vector3 middle = pot.Solid.bounds.center, chest = middle - Vector3.forward * 0.9f + Vector3.up * 0.7f;
            Assert.That(LooseProp.Swing(chest, Vector3.forward, middle - Vector3.forward * 0.2f, 0.6f, false, 1f), Is.GreaterThan(0));
            yield return new WaitForSeconds(0.8f);
            Assert.That(pot != null && pot.Stirred, "A fist should only knock the pot over.");
            var broken = LooseProps.Current.Broken;
            pot.Struck(Vector3.forward, true, 1f);
            yield return null;
            Assert.That(pot == null, "A weapon should break the pot.");
            Assert.That(LooseProps.Current.Broken, Is.EqualTo(broken + 1));
            Assert.That(LooseProps.Current.Pieces, Is.GreaterThan(6));
        }

        [UnityTest]
        public IEnumerator ABarrelTakenAtARunGoesOverAndLosesItsWater()
        {
            var barrel = Outdoors(LooseKind.Barrel, true);
            var start = barrel.transform.position;
            for (var i = 0; i < 40; i++)
            {
                var at = barrel.Solid.ClosestPoint(barrel.Body.worldCenterOfMass - Vector3.forward);
                barrel.Shove(at, Vector3.forward, Vector3.forward * 5f, 5f, 0f);
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(1f);
            Assert.That(Vector3.Angle(barrel.transform.up, Vector3.up), Is.GreaterThan(45f), "It did not tip over.");
            Assert.That(barrel.Spent, "It kept the water lying down.");
            Assert.That(Vector3.Distance(start, barrel.transform.position), Is.InRange(0.4f, 40f));
        }

        [UnityTest]
        public IEnumerator AJarTakenAtARunLiesDownAndRollsWithoutBreaking()
        {
            var jar = Outdoors(LooseKind.Jar, false);
            var start = jar.transform.position;
            var turned = 0f;
            for (var i = 0; i < 90; i++)
            {
                if (i < 12) jar.Shove(jar.Solid.ClosestPoint(jar.Body.worldCenterOfMass - Vector3.forward), Vector3.forward, Vector3.forward * 5f, 5f, 0f);
                yield return new WaitForFixedUpdate();
                Assert.That(jar != null, "The fall alone broke it.");
                if (Mathf.Abs(jar.transform.up.y) < 0.7f) turned += Mathf.Abs(Vector3.Dot(jar.Body.angularVelocity, jar.transform.up)) * Time.fixedDeltaTime * Mathf.Rad2Deg;
            }
            Assert.That(turned, Is.GreaterThan(90f), "It did not roll.");
            Assert.That(Vector3.Distance(start, jar.transform.position), Is.InRange(0.4f, 15f));
        }

        [UnityTest]
        public IEnumerator ACrateGivesWayAndItsFruitCanBePickedUp()
        {
            var crate = Outdoors(LooseKind.Crate, true);
            for (var blow = 0; blow < crate.Thing.Blows; blow++)
            {
                Assert.That(crate != null, $"It broke after {blow} blows.");
                crate.Struck(Vector3.forward, true, 0.8f);
                yield return new WaitForSeconds(0.3f);
            }
            Assert.That(crate == null, "It did not break.");
            var fruit = LooseProps.Current.GetComponentsInChildren<MaterialPickup>();
            Assert.That(fruit.Length, Is.GreaterThanOrEqualTo(4));
            yield return new WaitForSeconds(3f);
            foreach (var one in fruit) Assert.That(one != null && one.transform.childCount > 0 && one.transform.position.y > crateFloor(one), "A fruit fell through the ground.");
            float crateFloor(MaterialPickup one) => RegionWorld.Current.WorldAt(one.transform.position.x - RegionWorld.Current.Origin.x, one.transform.position.z - RegionWorld.Current.Origin.z).y - 0.5f;
        }
    }
}
