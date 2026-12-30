using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Zeldexile.Gameplay
{
    /// <summary>Says who a frame waits for: the main thread, the render thread or the graphics card. Captures only.</summary>
    internal static class FrameCost
    {
        internal static IEnumerator Split(string name)
        {
            var main = new List<double>();
            var render = new List<double>();
            var card = new List<double>();
            var one = new FrameTiming[1];
            for (var until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, one) == 0) continue;
                main.Add(one[0].cpuMainThreadFrameTime);
                render.Add(one[0].cpuRenderThreadFrameTime);
                if (one[0].gpuFrameTime > 0) card.Add(one[0].gpuFrameTime);
            }

            Debug.Log(string.Format(CultureInfo.InvariantCulture, "Partes {0}: principal {1:0.00} ms, desenho {2:0.00} ms, placa {3:0.00} ms ({4}x{5})",
                name, Middle(main), Middle(render), Middle(card), Screen.width, Screen.height));
        }

        internal static IEnumerator Markers(string name)
        {
            var found = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(found);
            var watched = new List<(string name, bool time, ProfilerRecorder recorder)>();
            foreach (var handle in found)
            {
                var about = ProfilerRecorderHandle.GetDescription(handle);
                var time = about.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds;
                if (!time && about.Category.Name != "Render" && about.Category.Name != "Memory") continue;
                watched.Add((about.Category.Name + " / " + about.Name, time, new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.Default)));
            }

            foreach (var w in watched) w.recorder.Start();
            var sums = new double[watched.Count];
            const int frames = 90;
            for (var i = 0; i < 10; i++) yield return null;
            for (var f = 0; f < frames; f++)
            {
                yield return null;
                for (var i = 0; i < sums.Length; i++) sums[i] += watched[i].recorder.LastValue;
            }

            var text = new StringBuilder("Perfil " + name + "\n");
            foreach (var (what, total) in watched.Select((w, i) => (w, sums[i] / frames)).Where(x => x.w.time && x.Item2 > 30000).OrderByDescending(x => x.Item2).Take(110))
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,8:0.000} ms  {1}", total / 1e6, what.name));
            foreach (var (what, total) in watched.Select((w, i) => (w, sums[i] / frames)).Where(x => !x.w.time && x.Item2 > 0))
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,14:0}  {1}", total, what.name));
            Debug.Log(text.ToString());
            if (Debug.isDebugBuild)
            {
                UnityEngine.Profiling.Profiler.logFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zx-" + name);
                UnityEngine.Profiling.Profiler.enableBinaryLog = true;
                UnityEngine.Profiling.Profiler.enabled = true;
                for (var i = 0; i < 60; i++) yield return null;
                UnityEngine.Profiling.Profiler.enabled = false;
                UnityEngine.Profiling.Profiler.logFile = "";
            }

            foreach (var w in watched) w.recorder.Dispose();
        }

        private static double Middle(List<double> all)
        {
            if (all.Count == 0) return 0;
            all.Sort();
            return all[all.Count / 2];
        }
    }
}
