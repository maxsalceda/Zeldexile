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
    /// "anda name seconds yaw [corre|boia] [hud]" (he goes that way by himself, or only floats, and is photographed at the end), "esconde object" (off),
    /// "portas abertas|fechadas", "janelas abertas|fechadas",
    /// "rocha name hour n side" (the n-th largest boulder on gentle ground, seen from a side in degrees),
    /// "solta id u h v" (a material on the ground there),
    /// "apaga object name" (switches off what has that name in the scene, to measure a view without it),
    /// "bando name hour n metres" (the n-th flock of birds of the region the hero is in, seen from below at that distance),
    /// "medir name" (milliseconds of a frame at the last photograph), "cantos fora|dentro" (the shade of corners off or on),
    /// "perfil name" (that same frame split by engine marker, in a development build).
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
                // South of the valley v is negative, and heights count from the water of the region the point falls in.
                var at = world.Origin + new Vector3(x, 0f, z);
                at.y = h[0] == '~' ? world.GroundY(at) + Number(h.Substring(1)) : RegionWorld.At(at).Origin.y + Number(h);
                return at;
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
                    case "solta":
                        World.MaterialPickup.Spawn(MaterialCatalog.Find(w[1]), Point(w[2], w[3], w[4]));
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
                    case "anda":
                        // He walks, swims or runs by himself towards a heading; the log says where he is every second.
                        rig.enabled = true;
                        rig.Face(Number(w[3]));
                        if (System.Array.IndexOf(w, "hud") >= 0) Object.FindAnyObjectByType<UI.GameHud>(FindObjectsInactive.Include).enabled = true;
                        PlayerInputReader.ScriptedMove = System.Array.IndexOf(w, "boia") >= 0 ? Vector2.zero : Vector2.up;
                        PlayerInputReader.ScriptedSprint = System.Array.IndexOf(w, "corre") >= 0;
                        for (var i = 0; i <= Number(w[2]) * 60f; i++)
                        {
                            if (i % 60 == 0)
                            {
                                var at = world.Motor.transform.position;
                                Debug.Log(string.Format(CultureInfo.InvariantCulture, "Anda {0} {1} s: {2:0.0} {3:0.0} {4:0.0} {5} corrente {6:0.00}", w[1], i / 60, at.x, at.y, at.z, world.Motor.Current, World.Region.SeaCurrent.Hold));
                            }
                            yield return null;
                        }
                        yield return end;
                        ScreenCapture.CaptureScreenshot(stem + "-" + w[1] + ".png");
                        yield return null;
                        PlayerInputReader.ScriptedMove = null;
                        PlayerInputReader.ScriptedSprint = false;
                        break;
                    case "esconde":
                        // A thing of the scene by name, to see or measure the same view without it.
                        var hidden = GameObject.Find(string.Join(" ", w, 1, w.Length - 1));
                        if (hidden != null) hidden.SetActive(false);
                        else Debug.Log("Esconde: não achei " + line);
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
                        if (FrameTimingManager.IsFeatureEnabled()) yield return FrameCost.Split(w[1]);
                        Debug.Log(string.Format(CultureInfo.InvariantCulture, "Custo {0}: {1:0.00} ms (95%: {2:0.00})", w[1], times[times.Count / 2], times[(int)(times.Count * 0.95f)]));
                        Time.captureFramerate = 60;
                        break;
                    case "perfil":
                        // Where the time of that view goes, marker by marker. Only a development build knows them all.
                        QualitySettings.vSyncCount = 0;
                        Application.targetFrameRate = -1;
                        Time.captureFramerate = 0;
                        yield return FrameCost.Markers(w[1]);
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
                    case "apaga":
                        // Every object of that name, to measure a view without it.
                        var named = string.Join(" ", w, 1, w.Length - 1);
                        var gone = 0;
                        foreach (var t in Object.FindObjectsByType<Transform>())
                            if (t.name == named) { t.gameObject.SetActive(false); gone++; }
                        Debug.Log($"Apagado {named}: {gone}.");
                        yield return null;
                        break;
                    case "bando":
                        rig.enabled = false;
                        if (!Mathf.Approximately(Number(w[2]), hour)) sky.Set(hour = Number(w[2]), weather);
                        var ground = RegionWorld.At(world.Motor.transform.position);
                        var birds = System.Array.Find(Object.FindObjectsByType<World.Region.ValleyBirds>(), b => b.World == ground);
                        if (birds == null) break;
                        var flock = birds.Flocks[(int)Number(w[3]) % birds.Flocks.Count];
                        cam.fieldOfView = 45f;
                        for (var i = 0; i < 40; i++)
                        {
                            // Beside them and a little lower, following: a flock is never where it was.
                            var there = flock.Seen ? flock.Middle : flock.About;
                            cam.transform.position = there + new Vector3(0.8f, -0.45f, -0.4f).normalized * Number(w[4]);
                            cam.transform.LookAt(there);
                            yield return null;
                        }
                        Debug.Log($"Bando {w[1]}: {flock.Kind} em {flock.Middle - ground.Origin}, {birds.Flocks.Count} bandos.");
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
