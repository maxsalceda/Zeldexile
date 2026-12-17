using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zeldexile.Characters;
using Zeldexile.Player;

namespace Zeldexile.Tests
{
    public sealed class PilgrimFlowTests
    {
        [UnityTest] public IEnumerator PrayerAndCookingAt24Hz() => Run(24, 0.10f);
        [UnityTest] public IEnumerator PrayerAndCookingAt60Hz() => Run(60, 0.055f);

        private static IEnumerator Run(int hz, float limit) =>
            HeroRunway.Run(0f, false, (motor, rig) => Observe(motor, rig, hz, limit), maxFrames: 8 * hz);

        // HeroRunway samples after the final skeleton pass, including the first
        // frame on each side of a menu change. Only the HUD callbacks are replaced.
        private static IEnumerator Observe(PlayerMotor motor, CharacterRig rig, int hz, float limit)
        {
            Time.captureFramerate = hz;
            var presenter = motor.GetComponent<HeroPresenter>();
            bool open = false, prayer = false;
            presenter.Kneeling = () => open;
            presenter.Praying = () => open && prayer;
            for (int i = 0; i < hz; i++) yield return null;
            Assert.That(motor.IsGrounded, Is.True);

            int down = Mathf.CeilToInt(0.72f * hz);
            int up = Mathf.CeilToInt(0.58f * hz);
            int hold = hz * 3 / 2;
            float widestPrayer = 0f, closestCooking = float.PositiveInfinity;
            for (int visit = 0; visit < 2; visit++)
            {
                prayer = visit == 0;
                string menu = prayer ? "prayer" : "cooking";
                var previous = rig.Hips.position;
                float standing = previous.y;
                float earlyDown = 0f, earlyUp = 0f, atDown = 0f, low = 0f, atUp = 0f;
                float stepDown = 0f, stepUp = 0f, vertical = 0f, gapSum = 0f;
                for (int frame = 1; frame <= hold + hz; frame++)
                {
                    open = frame <= hold;
                    motor.Input.GameplayBlocked = open;
                    yield return null;

                    var hips = rig.Hips.position;
                    float step = Vector3.Distance(hips, previous);
                    vertical = Mathf.Max(vertical, Mathf.Abs(hips.y - previous.y));
                    if (open) stepDown = Mathf.Max(stepDown, step);
                    else stepUp = Mathf.Max(stepUp, step);
                    previous = hips;

                    if (frame == down / 4) earlyDown = hips.y;
                    if (frame == down) atDown = hips.y;
                    if (frame == hold) low = hips.y;
                    if (frame == hold + up / 4) earlyUp = hips.y;
                    if (frame == hold + up) atUp = hips.y;
                    if (open && frame > hz)
                    {
                        float gap = Vector3.Distance(rig.WristL.position, rig.WristR.position);
                        gapSum += gap;
                        if (prayer) widestPrayer = Mathf.Max(widestPrayer, gap);
                        else closestCooking = Mathf.Min(closestCooking, gap);
                    }
                }

                Debug.Log($"PilgrimFlow {hz} Hz {menu}: hip drop {standing-low:F3} m, at 0.72 s {standing-atDown:F3} m, " +
                    $"rise at 0.58 s {atUp-low:F3} m, peak step down/up {stepDown:F4}/{stepUp:F4} m, " +
                    $"peak vertical {vertical:F4} m, mean wrist gap {gapSum/(hold-hz):F3} m.");
                Assert.That(stepDown, Is.LessThanOrEqualTo(limit), $"{menu} hip jump entering");
                Assert.That(stepUp, Is.LessThanOrEqualTo(limit), $"{menu} hip jump leaving");
                Assert.That(standing - low, Is.GreaterThan(0.25f), $"{menu} never knelt");
                // Allow the final pose filter to finish settling after the authored interval.
                float middle = (standing + low) * 0.5f;
                Assert.That(earlyDown, Is.GreaterThan(middle), $"{menu} dropped too early");
                Assert.That(earlyUp, Is.LessThan(middle), $"{menu} rose too early");
                Assert.That(atDown, Is.EqualTo(low).Within(0.10f), $"{menu} still descending at 0.72 s");
                Assert.That(atUp, Is.EqualTo(standing).Within(0.10f), $"{menu} still rising at 0.58 s");
                Assert.That(previous.y, Is.EqualTo(standing).Within(0.05f), $"{menu} did not return to standing");
                Assert.That(motor.IsGrounded, Is.True);
            }

            Assert.That(widestPrayer, Is.LessThan(0.20f), "The hands separated during prayer.");
            Assert.That(closestCooking, Is.GreaterThan(widestPrayer), "Cooking reused the prayer gesture.");
        }
    }
}
