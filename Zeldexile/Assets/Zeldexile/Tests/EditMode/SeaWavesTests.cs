using System;
using NUnit.Framework;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Tests
{
    /// <summary>The sea is flat where the region ends, never jumps, comes in to the sand and does not swallow whoever swims in it.</summary>
    public sealed class SeaWavesTests
    {
        [Test]
        public void TheSeaIsFlatAtTheBorder()
        {
            Assert.That(SeaWaves.Calm(0f), Is.EqualTo(0f));
            Assert.That(SeaWaves.Calm(60f), Is.EqualTo(1f));
            for (var t = 0f; t < 20f; t += 0.7f) Assert.That(SeaWaves.Height(300f, -1500f, 90f, SeaWaves.Calm(0f), 0f, t), Is.EqualTo(0f));
        }

        [Test]
        public void TheSurfaceNeverJumps()
        {
            for (var off = -12f; off < 130f; off += 3.7f)
            for (var x = 0f; x < 300f; x += 71f)
            {
                var before = SeaWaves.Height(x, -1200f, off, 1f, 0f, 0f);
                for (var t = 0.02f; t < 24f; t += 0.02f)
                {
                    var now = SeaWaves.Height(x, -1200f, off, 1f, 0f, t);
                    Assert.That(Math.Abs(now - before), Is.LessThan(0.03f), $"At {off} m from the sand, {t} s.");
                    before = now;
                }
            }
        }

        [Test]
        public void WavesComeInToTheSand()
        {
            // The crest over one place is, a little later, over a place nearer to the sand.
            float Crest(float off, float from)
            {
                float best = -1f, at = 0f;
                for (var t = from; t < from + SeaWaves.Period; t += 0.05f)
                {
                    var h = SeaWaves.Height(200f, -1200f, off, 1f, 0f, t);
                    if (h > best) (best, at) = (h, t);
                }
                return at;
            }
            var far = Crest(46f, 100f);
            var near = Crest(42f, far);
            Assert.That(near - far, Is.InRange(0.3f, 3f));
        }

        [Test]
        public void ItStaysBetweenItsLimits()
        {
            float low = 9f, high = -9f, sand = 0f;
            for (var t = 0f; t < 200f; t += 0.31f)
            for (var off = -10f; off < 130f; off += 2.3f)
            {
                var h = SeaWaves.Height(410f, -1190f, off, 1f, 0f, t);
                low = Math.Min(low, h);
                high = Math.Max(high, h);
                if (off < 0f) sand = Math.Max(sand, h);
            }
            Assert.That(low, Is.GreaterThan(-0.3f));
            Assert.That(high, Is.InRange(0.25f, 0.6f));
            Assert.That(sand, Is.InRange(0.25f, SeaWaves.RunUp + 0.01f), "It runs up the sand.");
        }
    }
}
