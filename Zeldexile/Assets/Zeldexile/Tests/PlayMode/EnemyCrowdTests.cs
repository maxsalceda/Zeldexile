using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Gameplay;

namespace Zeldexile.Tests
{
    /// <summary>Many creatures at once: how many may cling to the hero, and how the far ones rest.</summary>
    public sealed class EnemyCrowdTests
    {
        private GameObject _root;
        private Health _prey;

        private void Stage(float distance)
        {
            _root = new GameObject("Crowd stage");
            _root.transform.position = new Vector3(-900f, 200f, 900f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(_root.transform, false);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            floor.transform.localPosition = Vector3.down * 0.5f;
            var prey = new GameObject("Prey");
            prey.transform.SetParent(_root.transform, false);
            prey.transform.localPosition = Vector3.forward * distance;
            _prey = prey.AddComponent<Health>();
            _prey.SetMax(5000f, true);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.Destroy(_root);
        }

        [UnityTest]
        public IEnumerator OnlyTwoGelecasClingAtOnce()
        {
            Stage(0f);
            var all = new List<EnemyBrain>();
            for (var i = 0; i < 5; i++)
            {
                var side = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
                all.Add(GelecaPools.Spawn(_root.transform, _root.transform.position + side * 1.6f + Vector3.up * 0.02f, i * 72f + 180f, _prey.transform, EnemyTier.Red));
            }

            var most = 0;
            var limit = Time.time + 14f;
            while (Time.time < limit)
            {
                var now = all.Where(g => g.IsLatched).ToList();
                most = Mathf.Max(most, now.Count);
                if (now.Count == 2) Assert.That(Vector3.Distance(now[0].transform.position, now[1].transform.position), Is.GreaterThan(0.5f), "One on each side.");
                yield return null;
            }

            Assert.That(most, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator FarCreaturesRestAndWakeAtOnce()
        {
            Stage(300f);
            var goblin = GoblinCamp.Spawn(_root.transform, _root.transform.position + Vector3.up * 0.02f, 0f, _prey.transform, EnemyTier.Red);
            var head = goblin.GetComponentsInChildren<Transform>().First(t => t.name == "cabeca");
            yield return new WaitForSeconds(0.5f);
            Assert.That(goblin.IsFar, Is.True);

            int frames = 0, changes = 0;
            float reach = 0f;
            var start = head.position;
            var last = head.position;
            var began = Time.time;
            while (Time.time < began + 2f)
            {
                yield return null;
                frames++;
                if ((head.position - last).sqrMagnitude > 1e-12f) changes++;
                last = head.position;
                reach = Mathf.Max(reach, Vector3.Distance(last, start));
            }

            Assert.That(reach, Is.GreaterThan(0.002f), "It still breathes.");
            Assert.That(changes, Is.LessThanOrEqualTo(12), $"Five steps a second, not one in each of the {frames} frames.");

            // Near enough to be heard, wherever it looks.
            _prey.transform.position = goblin.transform.position + Vector3.forward * 2.5f;
            yield return null;
            yield return null;
            Assert.That(goblin.IsFar, Is.False);
            Assert.That(goblin.IsAware, Is.True, "It notices the hero the moment it is near.");

            var away = GoblinCamp.Spawn(_root.transform, _root.transform.position + new Vector3(20f, 0.02f, -20f), 0f, null, EnemyTier.Red);
            _prey.transform.localPosition = Vector3.forward * 300f;
            away.Target = _prey.transform;
            yield return new WaitForSeconds(0.3f);
            Assert.That(away.IsFar, Is.True);
            away.Health.TakeDamage(1f, Element.None);
            yield return null;
            Assert.That(away.IsFar, Is.False, "A blow from afar wakes it.");
        }
    }
}
