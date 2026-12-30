using NUnit.Framework;
using UnityEngine;
using Zeldexile.World.Region;

namespace Zeldexile.Tests.PlayMode
{
    /// <summary>
    /// The curtain of the great tent as cloth: a body goes through it and it stays whole, parts and comes back. Known limit: at full
    /// sprint (7 m/s) grazing a post (0.6 m off the middle) it slips through him for a frame or two, half a metre past the doorway.
    /// </summary>
    public class HungClothTests
    {
        private const float Frame = 1f / 60f;

        private static HungCloth[] Pair()
        {
            var pair = new[] { new HungCloth(-1f, 0.955f, 1.94f, 1.855f, 0.115f), new HungCloth(1f, 0.955f, 1.94f, 1.855f, 0.115f) };
            foreach (var cloth in pair)
                for (var k = 0; k < 120; k++) cloth.Advance(Frame, new HungCloth.Limb[1], 0, Vector3.zero);
            return pair;
        }

        private static float Longest(HungCloth cloth)
        {
            var most = 0f;
            for (var i = 0; i <= HungCloth.Cols; i++)
            {
                var length = 0f;
                for (var j = 1; j <= HungCloth.Rows; j++) length += Vector3.Distance(cloth.At[j * HungCloth.Wide + i], cloth.At[(j - 1) * HungCloth.Wide + i]);
                most = Mathf.Max(most, length);
            }
            return most;
        }

        [TestCase(1.6f, 0f), TestCase(4f, 0.25f), TestCase(7.5f, -0.4f), TestCase(1.6f, -0.6f), TestCase(4f, -0.6f), TestCase(7f, -0.45f), TestCase(9f, 0.1f)]
        public void WhoeverGoesThroughPartsItAndItComesBack(float speed, float x)
        {
            var pair = Pair();
            var before = pair[1].At[12 * HungCloth.Wide + HungCloth.Cols];
            float deepest = 0f, longest = 0f, carried = 0f, highest = 0f;
            var worst = "";
            Vector3 low = new Vector3(x, 0.3f, 1.8f), high = new Vector3(x, 1.45f, 1.8f);
            for (var f = 0; f < Mathf.CeilToInt(3.6f / speed / Frame); f++)
            {
                var step = Vector3.back * (speed * Frame);
                var part = HungCloth.Aside(low.z, speed);
                foreach (var cloth in pair) cloth.Haste = speed > 3.5f ? 22f : 8f;
                var body = new[] { new HungCloth.Limb { WasA = low, WasB = high, A = low + step, B = high + step, Radius = 0.22f, Part = part } };
                low += step;
                high += step;
                float left = 0.115f, right = 0.115f;
                HungCloth.Room(low, speed, ref left, ref right);
                pair[0].Open = Mathf.Min(pair[0].Widest, left);
                pair[1].Open = Mathf.Min(pair[1].Widest, right);
                HungCloth.Part(pair[0], pair[1]);
                foreach (var cloth in pair)
                {
                    cloth.Advance(Frame, body, 1, Vector3.zero);
                    longest = Mathf.Max(longest, Longest(cloth));
                    foreach (var p in cloth.At)
                    {
                        Assert.IsFalse(float.IsNaN(p.x + p.y + p.z), "o pano se desfez");
                        carried = Mathf.Max(carried, Mathf.Abs(p.z));
                        highest = Mathf.Max(highest, p.y);
                        var t = Mathf.Clamp01((p.y - low.y) / (high.y - low.y));
                        var sunk = 0.22f - Vector3.Distance(p, Vector3.Lerp(low, high, t));
                        if (sunk > deepest) (deepest, worst) = (sunk, $"{p:F2}, corpo {low:F2}");
                    }
                }
            }
            Assert.Less(highest, 1.97f, "não passa por cima do varão");
            Assert.Greater(carried, 0.12f, "o pano acompanha quem passa");
            Assert.Less(longest, 1.855f * 1.05f, "o pano não estica");
            Assert.Less(deepest, speed > 5f ? 0.11f : 0.05f, $"o corpo não atravessa o pano (fundo a {worst})");
            foreach (var cloth in pair) cloth.Open = cloth.Edge;
            var crossed = 0f;
            for (var f = 0; f < 60 * 9; f++)
            {
                HungCloth.Part(pair[0], pair[1]);
                foreach (var cloth in pair)
                {
                    cloth.Advance(Frame, new HungCloth.Limb[1], 0, Vector3.zero);
                    foreach (var p in cloth.At) Assert.Less(p.y, 1.97f, "não passa por cima do varão");
                    Assert.Greater(cloth.At[HungCloth.Count - 1].y, 0f);
                }
                for (var k = HungCloth.Wide + HungCloth.Cols; k < HungCloth.Count; k += HungCloth.Wide) crossed = Mathf.Max(crossed, pair[0].At[k].x - pair[1].At[k].x);
            }
            Assert.Less(crossed, 0.04f, "uma folha não atravessa a outra");
            Assert.Less(Vector3.Distance(before, pair[1].At[12 * HungCloth.Wide + HungCloth.Cols]), 0.06f, "volta para onde estava");
            Assert.Less(Mathf.Max(pair[0].Pace, pair[1].Pace), 0.12f, "e sossega");
        }

        [Test]
        public void DrawnOpenItGathersAtTheJambAndClosesAgain()
        {
            var pair = Pair();
            foreach (var cloth in pair) cloth.Open = 0.74f;
            for (var f = 0; f < 90; f++) foreach (var cloth in pair) cloth.Advance(Frame, new HungCloth.Limb[1], 0, Vector3.zero);
            Assert.Greater(pair[1].At[10 * HungCloth.Wide + HungCloth.Cols].x, 0.60f);
            Assert.Less(pair[0].At[10 * HungCloth.Wide + HungCloth.Cols].x, -0.60f);
            foreach (var cloth in pair) cloth.Open = cloth.Edge;
            for (var f = 0; f < 60 * 7; f++) foreach (var cloth in pair) cloth.Advance(Frame, new HungCloth.Limb[1], 0, Vector3.zero);
            Assert.Less(pair[1].At[10 * HungCloth.Wide + HungCloth.Cols].x, 0.17f);
        }

        [Test]
        public void SlowFramesDoNotTearIt()
        {
            var pair = Pair();
            for (var f = 0; f < 40; f++)
            {
                var z = 1.2f - f * 0.09f;
                var body = new[] { new HungCloth.Limb { WasA = new Vector3(0f, 0.3f, z + 0.09f), WasB = new Vector3(0f, 1.4f, z + 0.09f), A = new Vector3(0f, 0.3f, z), B = new Vector3(0f, 1.4f, z), Radius = 0.22f, Part = 1f } };
                HungCloth.Part(pair[0], pair[1]);
                foreach (var cloth in pair)
                {
                    cloth.Advance(0.05f, body, 1, Vector3.zero);
                    Assert.Less(Longest(cloth), 1.855f * 1.12f);
                    Assert.Less(cloth.Pace, 4f);
                }
            }
        }
    }
}
