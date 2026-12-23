using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot x.png -zxponto list.txt": one image per line of a text file, to look at any place without a new build.
    /// Lines: "foto name hour eyeU eyeH eyeV atU atH atV fov" (metres of the region, height over the lake, "~2" = over the
    /// ground), "heroi u h v yaw", "tempo Clear|Rain|Storm", "vivos" keeps the creatures awake, "espera seconds",
    /// "portas abertas|fechadas", "janelas abertas|fechadas",
    /// "rocha name hour n side" (the n-th largest boulder on gentle ground, seen from a side in degrees),
    /// "medir name" (milliseconds of a frame at the last photograph), "cantos fora|dentro" (the shade of corners off or on).
    /// </summary>
    internal static class PlacesCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxponto", Sequence);

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            var args = System.Environment.GetCommandLineArgs();
            var lines = System.IO.File.ReadAllLines(args[System.Array.IndexOf(args, "-zxponto") + 1]);
            yield return new WaitForSecondsRealtime(3f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var alive = System.Array.IndexOf(lines, "vivos") >= 0;
            if (!alive) foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            Object.FindAnyObjectByType<UI.GameHud>().enabled = false;
            var rig = world.Motor.CameraRig;
            var sky = World.Atmosphere.AtmosphereController.Current;
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();
            var weather = WeatherKind.Clear;
            var hour = -1f;

            float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            Vector3 Point(string u, string h, string v)
            {
                float x = Number(u), z = Number(v);
                return world.Origin + new Vector3(x, h[0] == '~' ? world.Field.Height(x, z) + Number(h.Substring(1)) : Number(h), z);
            }

            foreach (var line in lines)
            {
                var w = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (w.Length == 0 || w[0][0] == '#') continue;
                switch (w[0])
                {
                    case "heroi":
                        world.Motor.StandAt(Point(w[1], w[2], w[3]), Number(w[4]));
                        yield return null;
                        break;
                    case "portas":
                        foreach (var house in world.Houses)
                            if (house.Door != null) house.Door.Set(w[1] == "abertas");
                        break;
                    case "janelas":
                        foreach (var house in world.Houses)
                            if (house.Windows != null)
                                foreach (var window in house.Windows.All)
                                    if (window.Latch != null) window.Set(w[1] == "abertas");
                        yield return null;
                        break;
                    case "tempo":
                        weather = (WeatherKind)System.Enum.Parse(typeof(WeatherKind), w[1]);
                        hour = -1f;
                        break;
                    case "espera":
                        for (var i = 0; i < Number(w[1]) * 60f; i++) yield return null;
                        break;
                    case "jogo":
                        // The game's own camera behind the hero.
                        rig.enabled = true;
                        for (var i = 0; i < 90; i++) yield return null;
                        yield return end;
                        ScreenCapture.CaptureScreenshot(stem + "-" + w[1] + ".png");
                        yield return null;
                        break;
                    case "cantos":
                        World.Atmosphere.NookShade.Asleep = w[1] == "fora";
                        break;
                    case "medir":
                        // The view of the last photograph, as fast as the machine goes.
                        QualitySettings.vSyncCount = 0;
                        Application.targetFrameRate = -1;
                        Time.captureFramerate = 0;
                        for (var i = 0; i < 30; i++) yield return null;
                        var times = new List<float>();
                        for (var until = Time.realtimeSinceStartup + 2f; Time.realtimeSinceStartup < until;)
                        {
                            yield return null;
                            times.Add(Time.unscaledDeltaTime * 1000f);
                        }
                        times.Sort();
                        Debug.Log(string.Format(CultureInfo.InvariantCulture, "Custo {0}: {1:0.00} ms (95%: {2:0.00})", w[1], times[times.Count / 2], times[(int)(times.Count * 0.95f)]));
                        Time.captureFramerate = 60;
                        break;
                    case "rocha":
                        var blocks = new List<Domain.Regions.ScatterInstance>();
                        foreach (var r in world.Scatter)
                            if (r.Layer == 0 && r.H > 2f && world.GroundNormal(r.U, r.V).y > 0.85f) blocks.Add(r);
                        blocks.Sort((p, q) => q.Scale.CompareTo(p.Scale));
                        var block = blocks[(int)Number(w[3]) % blocks.Count];
                        var off = Quaternion.Euler(0f, Number(w[4]), 0f) * Vector3.back * (block.Scale * 1.25f + 1.8f);
                        rig.enabled = false;
                        if (!Mathf.Approximately(Number(w[2]), hour)) sky.Set(hour = Number(w[2]), weather);
                        var stand = world.WorldAt(block.U + off.x, block.V + off.z, 1.8f);
                        cam.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(world.WorldAt(block.U, block.V, block.Scale * 0.42f) - stand));
                        cam.fieldOfView = 60f;
                        Debug.Log($"Rocha {w[1]}: {block.U:0.0} {block.V:0.0} escala {block.Scale:0.0}");
                        for (var i = 0; i < 24; i++) yield return null;
                        yield return end;
                        ScreenCapture.CaptureScreenshot(stem + "-" + w[1] + ".png");
                        yield return null;
                        break;
                    case "foto":
                        rig.enabled = false;
                        var clock = Number(w[2]);
                        if (!Mathf.Approximately(clock, hour)) sky.Set(hour = clock, weather);
                        var eye = Point(w[3], w[4], w[5]);
                        cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Point(w[6], w[7], w[8]) - eye));
                        cam.fieldOfView = w.Length > 9 ? Number(w[9]) : 60f;
                        for (var i = 0; i < 24; i++) yield return null;
                        yield return end;
                        ScreenCapture.CaptureScreenshot(stem + "-" + w[1] + ".png");
                        yield return null;
                        break;
                }
            }

            for (var i = 0; i < 5; i++) yield return null;
            Application.Quit(0);
        }
    }
}
