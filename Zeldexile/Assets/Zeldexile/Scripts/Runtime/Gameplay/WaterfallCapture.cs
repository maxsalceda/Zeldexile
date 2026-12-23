using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Zeldexile.Combat;
using Zeldexile.Domain;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot queda.png -zxqueda": the valley's waterfalls in the built game. For each declared fall queda-N-frente,
    /// -perto, -lado, -alto, -pe and -longe; queda-mov-1..6 the first one a twelfth of a second apart; queda-tarde,
    /// queda-noite and queda-chuva the same view in other light. The log has the frame cost of a fall filling the screen.
    /// It exits with code 1 if the valley has no falls.
    /// </summary>
    internal static class WaterfallCapture
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxqueda", Sequence);

        private struct Fall
        {
            public Vector3 Top, Foot, Down;
            public float Width;
        }

        private static IEnumerator Sequence(string path)
        {
            var stem = System.IO.Path.ChangeExtension(path, null);
            yield return new WaitForSecondsRealtime(5f);
            var world = RegionWorld.Current;
            var cam = Camera.main;
            var falls = world != null ? Find(world) : new List<Fall>();
            if (cam == null || falls.Count == 0)
            {
                Debug.LogError("Waterfall capture requires the valley and its falls.");
                Application.Quit(1);
                yield break;
            }

            foreach (var other in new List<EnemyBrain>(EnemyBrain.Active)) other.enabled = false;
            Object.FindAnyObjectByType<UI.GameHud>().enabled = false;
            world.Motor.CameraRig.enabled = false;
            var sky = World.Atmosphere.AtmosphereController.Current;
            sky.Set(10.5f, WeatherKind.Clear);
            Time.captureFramerate = 60;
            var end = new WaitForEndOfFrame();

            IEnumerator Shot(string name, int settle)
            {
                for (var i = 0; i < settle; i++) yield return null;
                yield return end;
                ScreenCapture.CaptureScreenshot(stem + "-" + name + ".png");
                yield return null;
            }

            // Meters downstream of the foot, to the left and above the pool.
            void Look(Fall f, float down, float left, float up, float target, float fov)
            {
                var side = Vector3.Cross(f.Down, Vector3.up);
                var eye = f.Foot + f.Down * down + side * left + Vector3.up * up;
                var at = Vector3.Lerp(f.Foot, f.Top, target);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                cam.fieldOfView = fov;
            }

            for (var n = 0; n < falls.Count; n++)
            {
                var f = falls[n];
                var height = f.Top.y - f.Foot.y;
                Debug.Log($"Queda {n + 1}: altura {height:F1} m, largura {f.Width:F1} m, pé em {f.Foot}");
                Look(f, 9f, 2.5f, 2.2f, 0.4f, 50f);
                yield return Shot($"{n + 1}-frente", 90);
                Look(f, 4.2f, -0.6f, 1.6f, 0.45f, 46f);
                yield return Shot($"{n + 1}-perto", 12);
                Look(f, 6f, -f.Width * 0.5f - 3f, 2.6f, 0.45f, 46f);
                yield return Shot($"{n + 1}-lado", 12);
                Look(f, 5f, 1f, height + 3.5f, 0.3f, 56f);
                yield return Shot($"{n + 1}-alto", 12);
                Look(f, 5f, 1.5f, 1.5f, 0f, 40f);
                yield return Shot($"{n + 1}-pe", 12);
                Look(f, 28f, 5f, 5f, 0.5f, 42f);
                yield return Shot($"{n + 1}-longe", 12);
            }

            Look(falls[0], 7f, 1.5f, 2f, 0.45f, 46f);
            yield return null;
            for (var i = 1; i <= 6; i++) yield return Shot("mov-" + i, 3);
            foreach (var (name, hour, weather) in new[]
                     { ("tarde", 17.6f, WeatherKind.Clear), ("noite", 22.5f, WeatherKind.Clear), ("chuva", 14f, WeatherKind.Rain) })
            {
                sky.Set(hour, weather);
                yield return Shot(name, 60);
            }

            // Cost with the fall filling the screen, then the same camera turned away from all water.
            sky.Set(10.5f, WeatherKind.Clear);
            Time.captureFramerate = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Look(falls[0], 4.2f, -0.6f, 1.6f, 0.45f, 46f);
            for (var pass = 0; pass < 3; pass++)
            {
                for (var i = 0; i < 60; i++) yield return null;
                var times = new List<float>();
                for (var i = 0; i < 900; i++)
                {
                    yield return null;
                    times.Add(Time.unscaledDeltaTime * 1000f);
                }
                times.Sort();
                Debug.Log($"Queda: quadro mediano {times[450]:F3} ms, p95 {times[855]:F3} ms ({Screen.width}x{Screen.height})");
            }
            Application.Quit(0);
        }

        private static List<Fall> Find(RegionWorld world)
        {
            var falls = new List<Fall>();
            var terrain = world.Terrain;
            for (var i = 0; i < terrain.StreamCount; i++)
            {
                var line = terrain.StreamLineOf(i);
                foreach (var point in terrain.StreamDataOf(i).points)
                {
                    if (point.fall <= 0f) continue;
                    line.Nearest(new Domain.Regions.P2(point.u, point.v), out var s);
                    var foot = Mathf.Ceil(s * 0.5f) * 2f;
                    Vector3 At(float d)
                    {
                        var p = line.At(d, out _);
                        return new Vector3(world.Origin.x + p.u, world.Origin.y + terrain.StreamSurface(i, d, out _, out _), world.Origin.z + p.v);
                    }
                    terrain.StreamSurface(i, foot, out var width, out _);
                    Vector3 top = At(foot - 2f), bottom = At(foot), down = At(foot + 1f) - At(foot - 3f);
                    down.y = 0f;
                    falls.Add(new Fall { Top = top, Foot = bottom, Down = down.normalized, Width = width });
                }
            }
            return falls;
        }
    }
}
