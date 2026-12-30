using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot hud.png -zxhud": the round map with the sun and the heat, the two circles of flasks, the bars. hud-1 is the hero
    /// whole; hud-2 after a hit, with mana spent and the old rune keys and pad buttons pressed for nothing; hud-3 in the
    /// middle of a sip of each flask; hud-4 with the screen of keys open; hud-5 with two flasks of other kinds, half drunk; hud-6
    /// with the left place empty and the unique flask in the right one; hud-7 the screen of keys like that; hud-8 the pouch on the tab of the screen;
    /// hud-9 the night of the Blood Moon with little life, no breath left in the legs and almost no mana; hud-10 dusk, with a shield of energy and golden life.
    /// </summary>
    internal static class HudCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxhud", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5.5f);
            var hero = Object.FindAnyObjectByType<PlayerCharacter>();
            var hud = Object.FindAnyObjectByType<UI.GameHud>();
            if (hero == null || hud == null)
            {
                Debug.LogError("HUD capture requires the hero and the HUD.");
                Application.Quit(1);
                yield break;
            }
            ScreenCapture.CaptureScreenshot(stem + "-1.png");
            yield return new WaitForSecondsRealtime(0.4f);

            float life = hero.Health.Current, mana = hero.Mana.Current;
            hero.Health.TakeDamage(13f, Element.None, fixedDamage: true);
            var spent = hero.Mana.Spend(18f);

            // Where the runes used to be: the numbers, the left trigger and the sides of the pad. Nothing may answer.
            var animator = hero.GetComponent<Characters.CharacterAnimator>();
            var keys = InputSystem.AddDevice<Keyboard>();
            var pad = InputSystem.AddDevice<Gamepad>();
            var quiet = true;
            for (var i = 0; i < 7; i++)
            {
                var before = hero.Mana.Current;
                if (i < 4) InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Digit1 + i));
                else if (i == 4) InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
                else InputSystem.QueueStateEvent(pad, new GamepadState(i == 5 ? GamepadButton.DpadLeft : GamepadButton.DpadRight));
                for (var f = 0; f < 4; f++)
                {
                    yield return null;
                    quiet &= !animator.ActionPlaying && Object.FindAnyObjectByType<Combat.Projectile>() == null && hero.Mana.Current >= before;
                }

                InputSystem.QueueStateEvent(keys, new KeyboardState());
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
            }

            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(pad);
            Debug.Log($"HUD: the old rune keys do nothing={quiet}");
            Debug.Log($"HUD hit: life {life}->{hero.Health.Current}, shield {hero.Health.Ward.Current}/{hero.Health.Ward.Max}, mana {mana}->{hero.Mana.Current}");
            ScreenCapture.CaptureScreenshot(stem + "-2.png");
            yield return new WaitForSecondsRealtime(0.4f);

            bool drankLife = hero.Drink(0), drankMana = hero.Drink(1);
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log($"HUD flasks: life {drankLife} {hero.Belt(0).Charges}, mana {drankMana} {hero.Belt(1).Charges}; life {hero.Health.Current}, mana {hero.Mana.Current}");
            ScreenCapture.CaptureScreenshot(stem + "-3.png");
            yield return new WaitForSecondsRealtime(0.4f);

            hud.ShowKeys(true);
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(stem + "-4.png");
            yield return new WaitForSecondsRealtime(0.4f);
            hud.ShowKeys(false);

            FlaskItem Other(string id, float stored)
            {
                var flask = new FlaskItem(FlaskCatalog.Find(id));
                flask.Set(stored);
                hero.GiveFlask(flask, silent: true);
                return flask;
            }

            hero.Fasten(Other("cabaca_mel", 3.4f), 0);
            hero.Fasten(Other("garrafada_luar", 1.2f), 1);
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(stem + "-5.png");
            yield return new WaitForSecondsRealtime(0.4f);

            // An empty place does nothing; the bottle of the saci is worth a sip even with the mana whole, for its rush.
            var unique = Uniques.Find("garrafa_do_saci").Forge().Flask;
            hero.GiveFlask(unique, silent: true);
            hero.Loosen(0);
            hero.Fasten(unique, 1);
            hero.Mana.Refill();
            var pace = hero.Stats.Get(StatId.MoveSpeedPercent);
            var nothing = !hero.Drink(0);
            var drank = hero.Drink(1);
            yield return new WaitForSecondsRealtime(0.5f);
            var rush = drank && hero.Stats.Get(StatId.MoveSpeedPercent) > pace;
            Debug.Log($"HUD flasks: empty place does nothing={nothing}, rush after the sip={rush}");
            ScreenCapture.CaptureScreenshot(stem + "-6.png");
            yield return new WaitForSecondsRealtime(0.4f);
            hud.ShowKeys(true);
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(stem + "-7.png");
            yield return new WaitForSecondsRealtime(0.4f);
            hud.ShowKeys(false);
            hud.ShowVideo();
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(stem + "-8.png");
            yield return new WaitForSecondsRealtime(1f);
            hud.CloseScreen();
            hud.ShowControls(false);
            var clock = World.Atmosphere.AtmosphereController.Current.Clock;
            clock.Set(BloodMoon.PeriodDays - 1, 23.6f);
            hero.Health.TakeDamage(hero.Health.Current - hero.Health.Max * 0.22f, Element.None, fixedDamage: true);
            yield return new WaitForSecondsRealtime(1.5f);
            while (hero.Stamina.CanSpend) hero.Stamina.Drain(500f);
            hero.Stamina.Restore(260f);
            if (!hero.Mana.Spend(hero.Mana.Current - 3f)) Debug.LogError("HUD: mana was not spent.");
            yield return new WaitForSecondsRealtime(0.15f);
            ScreenCapture.CaptureScreenshot(stem + "-9.png");
            yield return new WaitForSecondsRealtime(0.4f);
            clock.Set(2, 17.7f);
            hero.Health.Ward.SetMax(30f, true);
            hero.Health.AddTemporary(8f);
            yield return new WaitForSecondsRealtime(2f);
            ScreenCapture.CaptureScreenshot(stem + "-10.png");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(drankLife && drankMana && spent && quiet && nothing && rush ? 0 : 1);
        }
    }
}
