using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>"-zxshot path.png -zxmapa": opens the map with its key, hovers a place, looks closer, goes over to the mata and closes it with the key.</summary>
    internal static class MapCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxmapa", Run);

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(3f);
            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var input = Object.FindAnyObjectByType<PlayerInputReader>();
            var hud = Object.FindAnyObjectByType<UI.GameHud>();

            IEnumerator Tap(Key key)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return new WaitForSecondsRealtime(0.9f);
            }

            IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return new WaitForSecondsRealtime(0.4f);
            }

            void Point(Vector2 at, float wheel = 0f) =>
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at, scroll = new Vector2(0f, wheel) });

            Point(new Vector2(2f, 2f));
            yield return Tap(Key.M);
            var ok = input != null && hud != null && hud.Map != null && hud.Map.Ready && hud.MapOpen && input.GameplayBlocked;
            yield return Shot("inteiro");
            if (ok)
            {
                var ruin = hud.Map.ToScreen(new Vector2(574.6f, 699.8f));
                var at = new Vector2(ruin.x, Screen.height - ruin.y);
                Point(at);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("nota");
                for (var i = 0; i < 4; i++)
                {
                    Point(at, 1f);
                    yield return null;
                    Point(at);
                    yield return null;
                }

                Point(new Vector2(2f, 2f));
                yield return new WaitForSecondsRealtime(0.9f);
                yield return Shot("perto");
                yield return Tap(Key.Space);
                yield return Shot("heroi");
                // The sheet of the neighbour, as whoever stands on it opens the map, and the line where both meet.
                hud.Map.Open(new Vector3(500f, 0f, -750f));
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("mata");
                var line = hud.Map.ToScreen(new Vector2(470f, -20f));
                at = new Vector2(line.x, Screen.height - line.y);
                for (var i = 0; i < 5; i++)
                {
                    Point(at, 1f);
                    yield return null;
                    Point(at);
                    yield return null;
                }

                yield return new WaitForSecondsRealtime(0.9f);
                yield return Shot("divisa");
            }

            yield return Tap(Key.M);
            ok &= input != null && !input.GameplayBlocked;
            yield return Shot("fechado");
            Debug.Log($"Exzel: mapa abriu e fechou = {ok}");
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            Application.Quit(ok ? 0 : 1);
        }
    }
}
