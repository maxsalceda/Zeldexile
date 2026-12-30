using NUnit.Framework;
using UnityEngine;
using Zeldexile.World.Atmosphere;

namespace Zeldexile.Tests
{
    /// <summary>The gusts of the valley: one map, that every shader and every script reads.</summary>
    public sealed class WindFieldTests
    {
        private static readonly int Wind = Shader.PropertyToID("_ZxWind");
        private Vector4 _before;

        [SetUp]
        public void Keep() => _before = Shader.GetGlobalVector(Wind);

        [TearDown]
        public void Restore()
        {
            WindField.Stop();
            Shader.SetGlobalVector(Wind, _before);
        }

        [Test]
        public void GustsKeepTheirMeanAndLeaveCalmsBetweenThem()
        {
            WindField.Advance(new Vector2(0.8f, 0.6f), 0.4f, 0f);
            float sum = 0f;
            int calm = 0, strong = 0, all = 0;
            for (var z = 0f; z < WindField.Span; z += 8f)
            for (var x = 0f; x < WindField.Span; x += 8f)
            {
                var gust = WindField.Gust(new Vector3(x, 0f, z));
                Assert.That(gust, Is.InRange(0f, 1f));
                sum += gust;
                all++;
                if (gust < 0.2f) calm++;
                if (gust > 0.7f) strong++;
            }
            TestContext.WriteLine($"mean {sum / all:0.00}, calm {100f * calm / all:0}%, strong {100f * strong / all:0}%");
            Assert.That(sum / all, Is.EqualTo(WindField.Mean).Within(0.04f));
            Assert.That(calm, Is.GreaterThan(all / 7), "The wind never rests.");
            Assert.That(strong, Is.GreaterThan(all / 14), "No gust to be seen.");
        }

        [Test]
        public void AGustArrivesQuicklyAndLeavesSlowly()
        {
            float rise = 0f, fall = 0f;
            var here = new Vector3(37f, 0f, 81f);
            WindField.Advance(new Vector2(0.8f, 0.6f), 0.4f, 0f);
            var last = WindField.Gust(here);
            for (var i = 0; i < 6000; i++)
            {
                WindField.Advance(new Vector2(0.8f, 0.6f), 0.4f, 1f / 30f);
                var now = WindField.Gust(here);
                Assert.That(Mathf.Abs(now - last), Is.LessThan(0.09f), "The wind jumps.");
                rise = Mathf.Max(rise, now - last);
                fall = Mathf.Max(fall, last - now);
                last = now;
            }
            TestContext.WriteLine($"fastest rise {rise * 30f:0.00}/s, fastest fall {fall * 30f:0.00}/s");
            Assert.That(rise, Is.GreaterThan(fall * 1.3f));
        }

        [Test]
        public void WithoutWindThereIsNoGust()
        {
            WindField.Advance(new Vector2(0.8f, 0.6f), 0.4f, 0.1f);
            Shader.SetGlobalVector(Wind, Vector4.zero);
            Assert.That(WindField.At(new Vector3(12f, 0f, 40f)), Is.EqualTo(Vector4.zero));
        }
    }
}
