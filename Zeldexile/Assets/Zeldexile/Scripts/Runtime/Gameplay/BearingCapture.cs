using System.Collections;
using System.IO;
using UnityEngine;
using Zeldexile.Characters;
using Zeldexile.Player;
using Zeldexile.UI;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxjeito": how the hero carries himself and what the view does when nobody touches anything.
    /// Empty hands, on the milestone zero: path-parado-frente|lado|costas-1..3 (the weight changes legs between them), path-andar-1..8 from behind and
    /// path-frente-1..8, path-parou-andar|frente (three seconds after each walk), then the play camera at rest: path-calma-0 (at once), -1 (halfway), -2 (as far as it goes) and
    /// -volta (one second after the first step). Leaves with code 1 if the view does not draw back about two metres,
    /// jumps on the way or does not return.
    /// </summary>
    internal static class BearingCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxjeito", Run);

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            const int Rate = 30;
            yield return new WaitForSecondsRealtime(4f);
            var console = Object.FindAnyObjectByType<DevConsole>();
            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            var rig = Object.FindAnyObjectByType<ThirdPersonCamera>();
            var view = rig.GetComponent<Camera>();
            console.Toggle();
            console.Submit("tp 0,0,100,0");
            console.Toggle();
            PlayerInputReader.ScriptedMove = Vector2.zero;
            Time.captureFramerate = Rate;
            var hero = motor.transform;

            IEnumerator Wait(float seconds)
            {
                for (var i = 0; i < seconds * Rate; i++) yield return null;
            }

            // The lens of the pictures: beside the hero, whatever the play camera does.
            float around = 0f, far = 2.9f;
            var own = false;
            void Place(Camera camera)
            {
                if (!own || camera != view) return;
                var middle = hero.position + Vector3.up * 0.95f;
                var eye = middle + Quaternion.Euler(0f, hero.eulerAngles.y + around, 0f) * (Vector3.forward * far) + Vector3.up * 0.15f;
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));
            }

            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot($"{stem}-{name}.png");
                yield return null;
            }

            Camera.onPreCull += Place;
            own = true;
            for (var i = 1; i <= 3; i++)
            {
                yield return Wait(i == 1 ? 2.5f : 5f);
                foreach (var (name, angle) in new[] { ("frente", 0f), ("lado", 90f), ("costas", 180f) })
                {
                    around = angle;
                    yield return null;
                    yield return Shot($"parado-{name}-{i}");
                }
            }

            far = 3.4f;
            foreach (var (name, angle) in new[] { ("andar", 180f), ("frente", 0f) })
            {
                around = angle;
                PlayerInputReader.ScriptedMove = Vector2.up * 0.5f;
                yield return Wait(1.6f);
                for (var i = 1; i <= 8; i++)
                {
                    yield return Shot($"{name}-{i}");
                    yield return Wait(0.1f);
                }

                PlayerInputReader.ScriptedMove = Vector2.zero;
                yield return Wait(3f);
                yield return Shot("parou-" + name);
            }

            own = false;
            Camera.onPreCull -= Place;
            console.Toggle();
            console.Submit("tp 0,-60,100,0");
            console.Toggle();
            yield return Wait(2f);
            ThirdPersonCamera.CalmInCaptures = true;
            float Gap() => (view.transform.position - hero.position).magnitude;
            float near = Gap(), jump = 0f, last = near, longest = near;
            yield return Shot("calma-0");
            var trace = "";
            var when = 0f;
            for (var i = 0; i < 29 * Rate; i++)
            {
                yield return null;
                var speed = Mathf.Abs(Gap() - last) * Rate;
                if (speed > jump) { jump = speed; when = i / (float)Rate; }
                last = Gap();
                if (i % Rate == 0) trace += $" {last:F2}";
                longest = Mathf.Max(longest, last);
                if (i == 17 * Rate) yield return Shot("calma-1");
            }

            yield return Shot("calma-2");
            PlayerInputReader.ScriptedMove = Vector2.up * 0.5f;
            var back = 0f;
            for (var i = 0; i < 2 * Rate; i++)
            {
                yield return null;
                back = Mathf.Max(back, Mathf.Abs(Gap() - last) * Rate);
                last = Gap();
                if (i == Rate) yield return Shot("volta");
            }

            PlayerInputReader.ScriptedMove = null;
            var ok = longest - near > 1.4f && jump < 0.35f && last < near + 0.4f;
            Debug.Log($"Exzel: jeito de {HeroModel.Current.Name}; câmera em calma de {near:F2} a {longest:F2} m, no máximo {jump:F2} m/s aos {when:F1} s (por segundo:{trace}); de volta a {last:F2} m com até {back:F1} m/s, confere = {ok}");
            Application.Quit(ok ? 0 : 1);
        }
    }
}
