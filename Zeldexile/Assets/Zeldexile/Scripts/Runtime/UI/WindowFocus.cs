using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>
    /// The game never stops because another window came to the front: Windows gives the front to whatever opens, and a journey
    /// that froze there looked like a hang. Runs that only take photos ("-zxshot", "-zxbench") give the front back at once to
    /// whoever had it, so that they do not disturb somebody who is playing. "-zxcarga" stays: it photographs the monitor.
    /// </summary>
    internal static class WindowFocus
    {
        /// <summary>Unity takes the front when it makes the window and again when it changes its size.</summary>
        private const int Watch = 20000, Step = 20;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Launch()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || Application.isBatchMode) return;
            Application.runInBackground = true;
            var args = Environment.GetCommandLineArgs();
            bool Has(string flag) => Array.IndexOf(args, flag) >= 0;
            if ((!Has("-zxshot") && !Has("-zxbench")) || Has("-zxcarga")) return;
            new Thread(StepAside) { IsBackground = true, Name = "Foco da janela" }.Start();
        }

        private static void StepAside()
        {
            for (var spent = 0; spent < Watch; spent += Step)
            {
                var front = GetForegroundWindow();
                if (front != IntPtr.Zero && Mine(front))
                {
                    var before = Behind(front);
                    if (before != IntPtr.Zero) SetForegroundWindow(before);
                }

                Thread.Sleep(Step);
            }
        }

        private static bool Mine(IntPtr window)
        {
            GetWindowThreadProcessId(window, out var owner);
            return owner == GetCurrentProcessId();
        }

        /// <summary>The next window in depth that a person could have been using.</summary>
        private static IntPtr Behind(IntPtr window)
        {
            const uint next = 2;
            const int extendedStyle = -20, toolWindow = 0x80, noActivate = 0x08000000, cloaked = 14;
            for (var w = GetWindow(window, next); w != IntPtr.Zero; w = GetWindow(w, next))
            {
                if (!IsWindowVisible(w) || IsIconic(w) || Mine(w)) continue;
                if ((GetWindowLong(w, extendedStyle) & (toolWindow | noActivate)) != 0) continue;
                if (DwmGetWindowAttribute(w, cloaked, out var hidden, sizeof(int)) == 0 && hidden != 0) continue;
                return w;
            }

            return IntPtr.Zero;
        }

        [DllImport("user32")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32")] private static extern IntPtr GetWindow(IntPtr window, uint which);
        [DllImport("user32", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int which);
        [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();
        [DllImport("dwmapi")] private static extern int DwmGetWindowAttribute(IntPtr window, int which, out int value, int size);
    }
}
