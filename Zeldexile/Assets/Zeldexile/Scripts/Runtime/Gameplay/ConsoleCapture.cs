using System.Collections;
using System.IO;
using UnityEngine;
using Zeldexile.Player;
using Zeldexile.UI;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxcds": opens the developer console, travels to the milestone zero and around it, and saves
    /// path-ajuda, path-zero and path-norte|leste. "-zxespera N" first leaves it open N seconds for someone to type.
    /// </summary>
    internal static class ConsoleCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Enlist();

        private static void Enlist()
        {
            BuildCapture.Register("-zxcds", Run);
            BuildCapture.Register("-zxnc", Fly);
        }

        /// <summary>
        /// "-zxshot path.png -zxnc": the free camera from the bridge. Saves path-inicio, path-voo-1..4 (with Shift), path-alto and
        /// path-volta, and leaves with code 1 if the hero shows, the view does not move or the hero does not come back standing.
        /// </summary>
        private static IEnumerator Fly(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var console = Object.FindAnyObjectByType<DevConsole>();
            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            var eye = Camera.main.transform;

            IEnumerator Shot(string name)
            {
                yield return null;
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return new WaitForSecondsRealtime(0.3f);
            }

            console.Toggle();
            console.Submit("tp 0,0,100,35");
            yield return new WaitForSecondsRealtime(1f);
            console.Submit("nc");
            yield return new WaitForSecondsRealtime(0.5f);
            var hidden = true;
            foreach (var part in motor.GetComponentsInChildren<Renderer>()) hidden &= part.forceRenderingOff;
            yield return Shot("inicio");
            PlayerInputReader.ScriptedMove = Vector2.zero;

            IEnumerator Travel(Vector2 move, float lift, bool fast, float seconds)
            {
                PlayerInputReader.ScriptedMove = move;
                PlayerInputReader.ScriptedLift = lift;
                PlayerInputReader.ScriptedSprint = fast;
                yield return new WaitForSecondsRealtime(seconds);
                PlayerInputReader.ScriptedMove = null;
                PlayerInputReader.ScriptedLift = 0f;
                PlayerInputReader.ScriptedSprint = false;
                yield return new WaitForSecondsRealtime(0.8f);
            }

            var from = eye.position;
            yield return Travel(Vector2.up, 0f, false, 2f);
            var slow = (eye.position - from).magnitude;
            from = eye.position;
            yield return Travel(Vector2.zero, 1f, false, 2f);
            var rise = eye.position.y - from.y;
            from = eye.position;
            yield return Travel(Vector2.down, 0f, true, 2f);
            var quick = (eye.position - from).magnitude;
            for (var i = 1; i <= 4; i++)
            {
                yield return Travel(Vector2.up, 0f, true, 1.5f);
                yield return Shot("voo-" + i);
            }

            yield return Travel(Vector2.zero, 1f, true, 2f);
            yield return Shot("alto");
            console.Toggle();
            console.Submit("nc");
            yield return new WaitForSecondsRealtime(2.5f);
            var shown = true;
            foreach (var part in motor.GetComponentsInChildren<Renderer>()) shown &= !part.forceRenderingOff;
            yield return Shot("volta");
            var ok = hidden && shown && slow > 15f && quick > slow * 3f && rise > 15f && motor.enabled &&
                     motor.Current is PlayerMotor.State.Grounded or PlayerMotor.State.Swimming;
            Debug.Log($"Exzel: nc escondido={hidden} voltou={shown} normal={slow:F1} m shift={quick:F1} m subida={rise:F1} m estado={motor.Current} em {console.HeroCds()}, confere = {ok}");
            Application.Quit(ok ? 0 : 1);
        }

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(4f);
            var console = Object.FindAnyObjectByType<DevConsole>();
            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            var clipboard = GUIUtility.systemCopyBuffer;
            console.Toggle();
            Debug.Log("Exzel: console aberto");

            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return new WaitForSecondsRealtime(0.4f);
            }

            var args = System.Environment.GetCommandLineArgs();
            var wait = System.Array.IndexOf(args, "-zxespera");
            if (wait >= 0 && wait + 1 < args.Length && float.TryParse(args[wait + 1], out var seconds))
            {
                yield return new WaitForSecondsRealtime(seconds);
                yield return Shot("digitado");
            }

            console.Submit("ajuda");
            yield return Shot("ajuda");
            console.Submit("tp 0,0,100,35");
            yield return new WaitForSecondsRealtime(1f);
            console.Submit("cds");
            var c = console.HeroCds();
            var ok = motor.IsGrounded && new Vector3(c.X, c.Y, c.Z.Value - 100f).magnitude < 0.1f && Mathf.Abs(c.H.Value - 35f) < 0.5f;
            yield return Shot("zero");
            // Twenty-five meters north, then east, of the same spot.
            foreach (var (name, line) in new[] { ("norte", "tp 0,25"), ("leste", "tp 25,0") })
            {
                console.Submit(line);
                yield return new WaitForSecondsRealtime(1f);
                console.Submit("cds");
                yield return Shot(name);
            }

            console.Toggle();
            yield return Shot("fechado");
            GUIUtility.systemCopyBuffer = clipboard;
            Debug.Log($"Exzel: marco zero em {c}, confere = {ok}");
            Application.Quit(ok && !DevConsole.IsOpen ? 0 : 1);
        }
    }
}
