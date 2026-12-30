using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.World.Region;

namespace Zeldexile.Tests
{
    /// <summary>The chest of the hero: the lid opens and closes on its hinges, and only by the hand that asks.</summary>
    public sealed class HeroChestTests
    {
        private GameObject _root;

        [TearDown]
        public void Clean() => Object.Destroy(_root);

        [UnityTest]
        public IEnumerator TheLidOpensAndClosesOnItsHinges()
        {
            _root = new GameObject("Lugar");
            var chest = HeroChest.Stand(_root.transform, Vector3.zero, 0f);
            Assert.That(chest, Is.Not.Null, "The model is missing.");
            var body = chest.transform.Find("Corpo do baú").GetComponent<MeshFilter>().sharedMesh.bounds;
            Bounds Lid() => chest.Lid.GetComponentInChildren<MeshRenderer>().bounds;
            Assert.That(Lid().min.y, Is.InRange(body.max.y - 0.06f, body.max.y + 0.02f), "Shut, the lid lies on the brim.");
            Assert.That(Lid().size.y, Is.LessThan(0.12f), "Shut, the lid lies flat.");
            Assert.That(chest.Prompt, Is.EqualTo("Abrir o baú"));

            chest.Interact(null);
            Assert.That(chest.Prompt, Is.EqualTo("Fechar o baú"));
            var before = 0f;
            for (var t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                yield return null;
                Assert.That(chest.Angle, Is.GreaterThanOrEqualTo(before - 0.01f), "It never falls back while the hand lifts it.");
                before = chest.Angle;
            }
            yield return new WaitForSeconds(1.2f);
            Assert.That(chest.Still, Is.True);
            Assert.That(chest.Angle, Is.EqualTo(chest.Wide).Within(0.1f));
            Assert.That(chest.Wide, Is.InRange(90f, 110f));
            Assert.That(Lid().size.y, Is.GreaterThan(0.4f), "Open, the lid stands.");

            // Changing one's mind half way starts from where the lid is.
            chest.Interact(null);
            yield return new WaitForSeconds(0.3f);
            var half = chest.Angle;
            chest.Interact(null);
            yield return null;
            Assert.That(Mathf.Abs(chest.Angle - half), Is.LessThan(12f));
            chest.Interact(null);
            yield return new WaitForSeconds(1.3f);
            Assert.That(chest.Angle, Is.EqualTo(0f).Within(0.1f));
        }

        [Test]
        public void TheLidMovesWithoutJumps()
        {
            foreach (var open in new[] { true, false })
            {
                Assert.That(HeroChest.Way(open, 0f), Is.EqualTo(0f).Within(0.001f));
                for (var t = 0f; t < 1.6f; t += 1f / 60f)
                    Assert.That(Mathf.Abs(HeroChest.Way(open, t + 1f / 60f) - HeroChest.Way(open, t)), Is.LessThan(0.07f), $"{open} {t}");
                Assert.That(HeroChest.Way(open, 2f), Is.EqualTo(1f).Within(0.001f));
            }
        }
    }
}
