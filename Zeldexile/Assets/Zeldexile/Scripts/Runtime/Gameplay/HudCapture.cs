using System.Collections;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.Player;
using Pilot = Zeldexile.Player.PlayerInputReader;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot hud.png -zxhud": the bar of orbs, flasks and skill keys in four moments. hud-1 is the hero
    /// whole; hud-2 after a hit and two runes (shield gone, life and mana down, runes recharging); hud-3 in the
    /// middle of a sip of each flask; hud-4 with the skill screen open.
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
            Pilot.ScriptedRune = 0;
            yield return new WaitForSecondsRealtime(0.25f);
            Pilot.ScriptedRune = 2;
            yield return new WaitForSecondsRealtime(0.3f);
            float spent = mana - hero.Mana.Current;
            Debug.Log($"HUD hit: life {life}->{hero.Health.Current}, shield {hero.Health.Ward.Current}/{hero.Health.Ward.Max}, mana {mana}->{hero.Mana.Current}");
            ScreenCapture.CaptureScreenshot(stem + "-2.png");
            yield return new WaitForSecondsRealtime(0.4f);

            bool drankLife = hero.DrinkLife(), drankMana = hero.DrinkMana();
            yield return new WaitForSecondsRealtime(0.7f);
            Debug.Log($"HUD flasks: life {drankLife} {hero.LifeFlask.Charges}, mana {drankMana} {hero.ManaFlask.Charges}; life {hero.Health.Current}, mana {hero.Mana.Current}");
            ScreenCapture.CaptureScreenshot(stem + "-3.png");
            yield return new WaitForSecondsRealtime(0.4f);

            hud.ShowSkills(true);
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(stem + "-4.png");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit(drankLife && drankMana && spent > 15f ? 0 : 1);
        }
    }
}
