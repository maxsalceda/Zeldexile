using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using Zeldexile.Player;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// Performance measurement of a region in the real build: "Exzel.exe -zxbench C:\out" opens the valley,
    /// holds the camera at every documented spot for a few seconds, flies along the main circuit at gameplay
    /// height, then writes frame times (average, 95th percentile, worst), memory and build times to
    /// bench.csv / bench.txt, plus a screenshot per spot, and quits. VSync is turned off while measuring.
    /// </summary>
    public sealed class RegionBenchmark : MonoBehaviour
    {
        private string _dir;
        private readonly StringBuilder _csv = new StringBuilder("trecho;quadros;media_ms;p95_ms;pior_ms;fps_medio;lotes_natureza;instancias_natureza\n");
        private readonly StringBuilder _txt = new StringBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-zxbench");
            if (index < 0 || index + 1 >= args.Length) return;
            Application.runInBackground = true;
            var go = new GameObject("Benchmark da região");
            DontDestroyOnLoad(go);
            var bench = go.AddComponent<RegionBenchmark>();
            bench._dir = args[index + 1];
            bench.StartCoroutine(bench.Run());
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(_dir);
            if (RegionWorld.Current == null)
            {
                var start = Time.realtimeSinceStartup;
                UnityEngine.SceneManagement.SceneManager.LoadScene("ValeInicial");
                while (RegionWorld.Current == null) yield return null;
                _txt.AppendLine($"Carregamento da cena + montagem da região: {(Time.realtimeSinceStartup - start) * 1000f:0} ms");
            }

            var world = RegionWorld.Current;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            for (var i = 0; i < 60; i++) yield return null;

            var cam = Camera.main;
            var rig = cam.GetComponent<ThirdPersonCamera>();
            if (rig != null) rig.enabled = false;

            _txt.AppendLine($"Máquina: {SystemInfo.processorType} ({SystemInfo.processorCount} threads), {SystemInfo.systemMemorySize} MB RAM");
            _txt.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsMemorySize} MB)");
            _txt.AppendLine($"Resolução: {Screen.width}x{Screen.height}, qualidade '{QualitySettings.names[QualitySettings.GetQualityLevel()]}', sombras até {QualitySettings.shadowDistance} m, VSync desligado");
            _txt.AppendLine($"Montagem da região por etapa (ms acumulados): {string.Join(", ", world.Timings.Select(t => $"{t.stage} {t.ms}"))}");
            _txt.AppendLine($"Objetos instanciados: {world.Nature.InstanceCount} em {world.Nature.BatchCount} lotes; colisores {world.ColliderCount}; coletáveis {world.PickupCount}");

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zxcusto") >= 0)
            {
                yield return Costs(world, cam);
                Application.Quit();
                yield break;
            }

            // Documented spots.
            foreach (var s in world.Data.shots)
            {
                cam.fieldOfView = s.fov;
                cam.transform.SetPositionAndRotation(world.WorldAt(s.u, s.v, s.above), Quaternion.Euler(s.pitch, s.yaw, 0f));
                for (var i = 0; i < 30; i++) yield return null;
                yield return Measure("ponto:" + s.id, 3f, null);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"bench-{s.id}.png"));
                yield return null;
            }

            // Gameplay-height flight along the main circuit (camera 2 m above ground, 6.5 m behind the eye line).
            var line = world.Terrain.PathLineOf(0);
            var along = 0f;
            yield return Measure("sobrevoo do circuito principal (6 m/s)", 60f, dt =>
            {
                along = (along + dt * 6f) % line.Length;
                var p = line.At(along, out _);
                var q = line.At((along + 8f) % line.Length, out _);
                var eye = world.WorldAt(p.u, p.v, 3.2f);
                var look = world.WorldAt(q.u, q.v, 1.5f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            });

            _txt.AppendLine($"Memória: alocada {Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)} MB, reservada {Profiler.GetTotalReservedMemoryLong() / (1024 * 1024)} MB, mono {Profiler.GetMonoUsedSizeLong() / (1024 * 1024)} MB");
            File.WriteAllText(Path.Combine(_dir, "bench.csv"), _csv.ToString());
            File.WriteAllText(Path.Combine(_dir, "bench.txt"), _txt.ToString());
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        /// <summary>"-zxcusto": what each living or built group costs, by turning one off at a time in front of a
        /// still camera. Every group is measured against its own "all on" neighbour, so slow drifts cancel out.</summary>
        private IEnumerator Costs(RegionWorld world, Camera cam)
        {
            // The graphics card may be busy with something else: the work of the main thread is timed on its own.
            TimeMainThread();
            var root = GameObject.Find("Região").transform;
            var groups = new List<(string name, GameObject[] parts)>();
            foreach (var name in new[] { "Beira do caminho", "Aves do vale", "Borboletas e vaga-lumes" })
                if (root.Find(name) is Transform found) groups.Add((name, new[] { found.gameObject }));
            groups.Add(("Inimigos", FindObjectsByType<Zeldexile.Combat.EnemyBrain>(FindObjectsSortMode.None).Select(e => e.gameObject).ToArray()));
            foreach (var s in world.Data.shots.Where(s => s.id == "entrada" || s.id == "vale_amplo" || s.id == "mirante"))
            {
                cam.fieldOfView = s.fov;
                cam.transform.SetPositionAndRotation(world.WorldAt(s.u, s.v, s.above), Quaternion.Euler(s.pitch, s.yaw, 0f));
                for (var i = 0; i < 120; i++) yield return null;
                // The same view with the far creatures at full pace and at their slower steps.
                for (var round = 1; round <= 4; round++)
                foreach (var rests in new[] { false, true })
                {
                    Zeldexile.Combat.EnemyBrain.RestsAfar = rests;
                    for (var i = 0; i < 20; i++) yield return null;
                    yield return Measure($"{s.id};{(rests ? "inimigos em repouso" : "inimigos a todo quadro")};{round}", 2f, null);
                }

                // Inside a creature: which piece weighs.
                var foes = FindObjectsByType<Zeldexile.Combat.EnemyBrain>(FindObjectsSortMode.None);
                var pieces = new (string name, Action<GameObject, bool> set)[]
                {
                    ("cérebro", (g, on) => g.GetComponent<Zeldexile.Combat.EnemyBrain>().enabled = on),
                    ("corpo (script)", (g, on) => { foreach (var m in g.GetComponents<MonoBehaviour>()) if (m.GetType().Name.EndsWith("Actor")) m.enabled = on; }),
                    ("Animator", (g, on) => { foreach (var a in g.GetComponentsInChildren<Animator>(true)) a.enabled = on; }),
                    ("desenho", (g, on) => { foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !on; }),
                    ("colisor", (g, on) => g.GetComponent<CharacterController>().enabled = on)
                };
                for (var round = 1; round <= 2; round++)
                foreach (var piece in pieces)
                {
                    yield return Measure($"{s.id};todos;{round}", 1.5f, null);
                    foreach (var foe in foes) piece.set(foe.gameObject, false);
                    for (var i = 0; i < 20; i++) yield return null;
                    yield return Measure($"{s.id};inimigos sem {piece.name};{round}", 1.5f, null);
                    foreach (var foe in foes) piece.set(foe.gameObject, true);
                    for (var i = 0; i < 20; i++) yield return null;
                }

                for (var round = 1; round <= 2; round++)
                foreach (var group in groups)
                {
                    yield return Measure($"{s.id};tudo;{round}", 2f, null);
                    foreach (var part in group.parts) if (part != null) part.SetActive(false);
                    for (var i = 0; i < 20; i++) yield return null;
                    yield return Measure($"{s.id};sem {group.name};{round}", 2f, null);
                    foreach (var part in group.parts) if (part != null) part.SetActive(true);
                    for (var i = 0; i < 20; i++) yield return null;
                }
            }

            File.WriteAllText(Path.Combine(_dir, "custo.csv"), _csv.ToString());
        }

        private static readonly System.Diagnostics.Stopwatch Work = new System.Diagnostics.Stopwatch();
        private static double _workMs;
        private static bool _timing;

        private struct WorkBegins { }
        private struct WorkEnds { }

        /// <summary>From the first script of a frame to the end of its rendering commands; waiting for the card is left out.</summary>
        private static void TimeMainThread()
        {
            var loop = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            for (var i = 0; i < loop.subSystemList.Length; i++)
            {
                var stage = loop.subSystemList[i];
                var steps = stage.subSystemList.ToList();
                if (stage.type == typeof(UnityEngine.PlayerLoop.EarlyUpdate))
                    steps.Insert(0, new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(WorkBegins), updateDelegate = () => Work.Restart() });
                else if (stage.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate))
                {
                    var at = steps.FindIndex(x => x.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate.FinishFrameRendering));
                    steps.Insert(at + 1, new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(WorkEnds), updateDelegate = () => _workMs = Work.Elapsed.TotalMilliseconds });
                }

                stage.subSystemList = steps.ToArray();
                loop.subSystemList[i] = stage;
            }

            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
            _timing = true;
        }

        private IEnumerator Measure(string name, float seconds, Action<float> step)
        {
            var times = new List<float>();
            var batches = 0;
            var instances = 0;
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                step?.Invoke(Time.unscaledDeltaTime);
                yield return null;
                times.Add(_timing ? (float)_workMs : Time.unscaledDeltaTime * 1000f);
                var nature = RegionWorld.Current.Nature;
                batches = Mathf.Max(batches, nature.DrawnBatches);
                instances = Mathf.Max(instances, nature.DrawnInstances);
            }

            times.Sort();
            // Timed on the main thread, the middle frame says more than the average: a stutter of the machine is not work.
            var avg = _timing ? times[times.Count / 2] : times.Average();
            var p95 = times[Mathf.Clamp((int)(times.Count * 0.95f), 0, times.Count - 1)];
            var worst = times[times.Count - 1];
            _csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:0.00};{3:0.00};{4:0.00};{5:0.0};{6};{7}", name, times.Count, avg, p95, worst, 1000f / avg, batches, instances));
        }
    }
}
