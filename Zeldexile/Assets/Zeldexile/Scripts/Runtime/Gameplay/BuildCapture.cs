using System;
using Pilot = Zeldexile.Player.PlayerInputReader;
using System.Collections;
using UnityEngine;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Build check: "Zeldexile.exe -zxshot C:\path\shot.png" saves one screenshot after a few seconds
    /// and quits. Lets a test pipeline see what the real build renders. Does nothing otherwise.
    /// With "-zxdev" the shot shows the developer menu open, playing a clip.
    /// </summary>
    public sealed class BuildCapture : MonoBehaviour
    {
        /// <summary>
        /// The game opens in the open world (Vale dos Pomares). "Zeldexile.exe -ilha" opens the trial island,
        /// "-vitrine" the hero showcase; "-vale" stays accepted.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OpenShowcase()
        {
            var args = Environment.GetCommandLineArgs();
            var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            string wanted = null;
            if (Array.IndexOf(args, "-vitrine") >= 0) wanted = "Showcase";
            else if (Array.IndexOf(args, "-ilha") >= 0) wanted = "Prototype";
            else if (Array.IndexOf(args, "-vale") >= 0) wanted = "ValeInicial";
            if (wanted != null && wanted != current) UnityEngine.SceneManagement.SceneManager.LoadScene(wanted);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-zxshot");
            if (index < 0 || index + 1 >= args.Length) return;
            // A capture must keep running even if its window never gets focus.
            Application.runInBackground = true;
            var go = new GameObject("Captura de build");
            DontDestroyOnLoad(go);
            var routine = Array.IndexOf(args, "-zxfield") >= 0 ? FieldSequence(args[index + 1])
                : Array.IndexOf(args, "-zxvistas") >= 0 ? ViewSequence(args[index + 1])
                : Array.IndexOf(args, "-zxclips") >= 0 ? ClipSequence(args[index + 1])
                : Array.IndexOf(args, "-zxwalk") >= 0 ? WalkSequence(args[index + 1])
                : Array.IndexOf(args, "-zxdev") >= 0 ? DevMenuShot(args[index + 1])
                : Capture(args[index + 1]);
            go.AddComponent<BuildCapture>().StartCoroutine(routine);
        }

        /// <summary>
        /// "-zxshot path.png -zxwalk": six frames of the heavy attack seen from the side (path-pesado-1..6), then the
        /// hero walks sideways to the camera by itself: six frames of the walk (path-andar-1..6), two standing still a
        /// half-breath apart (path-parado-1..2), six sprinting (path-correr-1..6); then the game quits.
        /// </summary>
        private static IEnumerator WalkSequence(string path)
        {
            var stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? "", System.IO.Path.GetFileNameWithoutExtension(path));
            yield return new WaitForSecondsRealtime(4f);

            // Heavy attack first, standing in the open at the spawn, seen from the side: a tap of the right button,
            // then six frames over its duration.
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedHeavyPress = true;
            yield return null;
            Zeldexile.Player.PlayerInputReader.ScriptedHeavyRelease = true;
            for (var i = 1; i <= 6; i++)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                ScreenCapture.CaptureScreenshot(stem + "-pesado-" + i + ".png");
            }

            yield return new WaitForSecondsRealtime(1f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(-1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            // Sideways (camera-relative), so the camera sees the gait in profile.
            Zeldexile.Player.PlayerInputReader.ScriptedMove = new Vector2(1f, 0f);
            yield return new WaitForSecondsRealtime(2.5f);
            for (var i = 1; i <= 6; i++)
            {
                ScreenCapture.CaptureScreenshot(stem + "-andar-" + i + ".png");
                yield return new WaitForSecondsRealtime(0.15f);
            }

            Zeldexile.Player.PlayerInputReader.ScriptedMove = Vector2.zero;
            // Hold the profile through deceleration and the trailing foot's last step.
            Time.captureFramerate = 30;
            for (int i = 1; i <= 12; i++)
            {
                yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-frear-" + i.ToString("D2") + ".png");
                yield return null;
            }
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(0.35f);
            // Standing: swing the camera round to the hero's front, so stance and breathing show.
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            yield return new WaitForSecondsRealtime(1.5f);
            ScreenCapture.CaptureScreenshot(stem + "-parado-1.png");
            yield return new WaitForSecondsRealtime(1.4f); // half a breath later
            ScreenCapture.CaptureScreenshot(stem + "-parado-2.png");
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(-1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            Zeldexile.Player.PlayerInputReader.ScriptedMove = new Vector2(1f, 0f);
            Zeldexile.Player.PlayerInputReader.ScriptedSprint = true;
            yield return new WaitForSecondsRealtime(1.5f);
            for (var i = 1; i <= 6; i++)
            {
                ScreenCapture.CaptureScreenshot(stem + "-correr-" + i + ".png");
                yield return new WaitForSecondsRealtime(0.1f);
            }

            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        /// <summary>
        /// "-zxshot path.png -zxclips": the bone-for-bone clips seen from the side. The left button draws the sword from
        /// the waist (path-sacar-1..6) and the first basic swing follows (path-ataque1-1..6); a second press chains the
        /// second swing (path-ataque2-1..6); the sheathe button puts the sword back (path-guardar-1..6); then the hero
        /// sprints sideways to the camera (path-correr-1..6) and the game quits.
        /// </summary>
        private static IEnumerator ClipSequence(string path)
        {
            var stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? "", System.IO.Path.GetFileNameWithoutExtension(path));
            yield return new WaitForSecondsRealtime(4f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.5f);

            var combat = FindFirstObjectByType<Zeldexile.Player.PlayerCombat>();
            var rig = combat != null ? combat.Rig : null;
            float Length(Zeldexile.Characters.DirectClip clip) => clip != null ? clip.Duration : 1.2f;

            Zeldexile.Player.PlayerInputReader.ScriptedAttackPress = true;
            yield return Frames(stem + "-sacar-", Length(rig?.DrawSword));
            // Into the first swing: press again so the second one follows it.
            var first = Length(rig?.BasicAttack1);
            yield return Frames(stem + "-ataque1-", first * 0.5f, 3);
            Zeldexile.Player.PlayerInputReader.ScriptedAttackPress = true;
            yield return Frames(stem + "-ataque1-", first * 0.5f, 3, 4);
            yield return Frames(stem + "-ataque2-", Length(rig?.BasicAttack2));
            yield return new WaitForSecondsRealtime(0.6f);
            Zeldexile.Player.PlayerInputReader.ScriptedSheathePress = true;
            yield return Frames(stem + "-guardar-", Length(rig?.SheatheSword));

            yield return new WaitForSecondsRealtime(0.8f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = new Vector2(-1.6f, 0f);
            yield return new WaitForSecondsRealtime(0.5f);
            Zeldexile.Player.PlayerInputReader.ScriptedLook = Vector2.zero;
            Zeldexile.Player.PlayerInputReader.ScriptedMove = new Vector2(1f, 0f);
            Zeldexile.Player.PlayerInputReader.ScriptedSprint = true;
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Frames(stem + "-correr-", Length(rig?.Sprint));
            Zeldexile.Player.PlayerInputReader.ScriptedMove = null;
            Zeldexile.Player.PlayerInputReader.ScriptedSprint = false;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        /// <summary>
        /// "-zxshot path.png -zxvistas": every documented camera spot of the open-world region (entrance, valley,
        /// woods, lookout...) at 10 h with clear sky, saved as path-{id}.png at 1600 x 900, then the game quits.
        /// </summary>
        private static IEnumerator ViewSequence(string path)
        {
            var stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? "", System.IO.Path.GetFileNameWithoutExtension(path));
            yield return new WaitForSecondsRealtime(4f);
            var world = RegionWorld.Current;
            var main = Camera.main;
            if (world != null && main != null)
            {
                Zeldexile.World.Atmosphere.AtmosphereController.Current?.Set(10f, Zeldexile.Domain.WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(0.5f);
                var cam = Instantiate(main.gameObject).GetComponent<Camera>();
                foreach (var b in cam.GetComponents<MonoBehaviour>())
                    if (b.GetType().Name != "PostProcessLayer")
                        Destroy(b);
                foreach (var l in cam.GetComponents<AudioListener>()) Destroy(l);
                cam.enabled = false;
                cam.farClipPlane = 3000f;
                yield return null;
                var rt = new RenderTexture(1600, 900, 24);
                var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                foreach (var s in world.Data.shots)
                {
                    cam.fieldOfView = s.fov;
                    cam.transform.SetPositionAndRotation(world.WorldAt(s.u, s.v, s.above), Quaternion.Euler(s.pitch, s.yaw, 0f));
                    cam.targetTexture = rt;
                    world.RenderFor(cam);
                    cam.targetTexture = null;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(stem + "-" + s.id + ".png", tex.EncodeToPNG());
                    yield return null;
                }

                rt.Release();
            }

            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        /// <summary>Frames numbered from <paramref name="first"/>, spread evenly over <paramref name="seconds"/>.</summary>
        private static IEnumerator Frames(string prefix, float seconds, int count = 6, int first = 1)
        {
            for (var i = 0; i < count; i++)
            {
                yield return new WaitForSecondsRealtime(seconds / count);
                ScreenCapture.CaptureScreenshot(prefix + (first + i) + ".png");
            }
        }

        /// <summary>"-zxshot path.png -zxdev": opens the developer menu and plays the captured run in it, then saves the shot.</summary>
        private static IEnumerator DevMenuShot(string path)
        {
            yield return new WaitForSecondsRealtime(5f);
            var menu = FindFirstObjectByType<Zeldexile.UI.DevMenu>();
            if (menu != null)
            {
                menu.Toggle();
                menu.Play("Correr");
            }

            yield return new WaitForSecondsRealtime(1.2f);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }

        // A reproducible pass through the meadow. Measure real frame times before
        // switching to fixed-step recording so PNG encoding never pollutes the sample.
        private static IEnumerator FieldSequence(string path)
        {
            yield return new WaitForSecondsRealtime(5f);
            var stem = System.IO.Path.ChangeExtension(path, null);
            var times = new System.Collections.Generic.List<float>(512);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 4f)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000f);
            }
            times.Sort();
            Debug.Log($"Vale 4s: {times.Count / (Time.realtimeSinceStartup - start):F1} FPS, mediana {times[times.Count/2]:F1} ms, p95 {times[(times.Count-1)*95/100]:F1} ms");
            Time.captureFramerate = 24;
            Pilot.ScriptedMove = new Vector2(-0.14f, 0.48f);
            for (int i = 0; i < 192; i++)
            {
                if (i == 48) Pilot.ScriptedMove = new Vector2(-0.28f, 1f);
                if (i == 82) Pilot.ScriptedSprint = true;
                if (i == 112) Pilot.ScriptedJump = true;
                if (i == 145) Pilot.ScriptedSprint = false;
                if (i == 152) Pilot.ScriptedMove = Vector2.right;
                if (i == 173) Pilot.ScriptedMove = Vector2.zero;
                yield return null;
                ScreenCapture.CaptureScreenshot(stem + "-" + i.ToString("D3") + ".png");
            }
            yield return null;
            Pilot.ScriptedMove = null;
            Pilot.ScriptedSprint = false;
            Time.captureFramerate = 0;
            var sky = Zeldexile.World.Atmosphere.AtmosphereController.Current;
            foreach (var hour in new[] { 17.5f, 23f, 12f })
            {
                sky?.Set(hour, hour == 12f ? Domain.WeatherKind.Rain : Domain.WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(1.5f);
                ScreenCapture.CaptureScreenshot(stem + "-hora" + (int)hour + ".png");
            }
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        private static IEnumerator Capture(string path)
        {
            yield return new WaitForSecondsRealtime(6f);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit();
        }
    }
}
