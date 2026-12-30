using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zeldexile.Gameplay;
using Debug = UnityEngine.Debug;

namespace Zeldexile.UI
{
    /// <summary>
    /// The small logo at the lower right corner while the game loads: from the launch to the first picture of the opening,
    /// while the heroes of the choice page are built, and from the menu to the valley. Whoever starts a wait calls Begin with
    /// how to know that it ended; the logo then leaves by itself, after the first frames have run smoothly. It lives in
    /// LoadingWindow, outside Unity. Captures go without it, except "-zxcarga"; "-zxparadas" writes in the log every
    /// frame that took over a quarter of a second, in any run.
    /// </summary>
    internal sealed class LoadingMark : MonoBehaviour
    {
        /// <summary>What one loading was like. Times in milliseconds.</summary>
        internal sealed class Report
        {
            public string What;
            public double Lasted, FirstAfter, PaintMs, Longest, Stall, StallLongest;
            /// <summary>The longest stop of the main thread, in the seconds of the photos.</summary>
            public double StallFrom, StallTo;
            public int Pictures, StallPictures;
            public string Trouble;
            public List<LoadingWindow.Photo> Photos;
            public override string ToString() =>
                $"[carga] {What}: {Lasted / 1000:0.00} s de espera; logo na tela depois de {FirstAfter:0} ms, {Pictures} quadros, parado no máximo {Longest:0} ms entre dois, {PaintMs:0.0} ms para pintar cada um. " +
                $"Maior parada da thread principal: {Stall:0} ms; durante ela o logo teve {StallPictures} quadros e ficou parado no máximo {StallLongest:0} ms." + (Trouble != null ? " Problema: " + Trouble : "");
        }

        private const int SmoothFrames = 3;
        private const float Smooth = 0.12f, Patience = 4f;

        private static LoadingWindow _window;
        private static string _what, _file;
        private static Func<bool> _done;
        private static long _since, _beat, _stallFrom, _stallTo;
        private static bool _on, _watching;
        private static int _calm;
        private static float _ready;

        internal static bool Active => _what != null;
        /// <summary>What is being waited for, or null.</summary>
        internal static string What => _what;
        internal static readonly List<Report> Reports = new List<Report>();
        internal static LoadingWindow Window => _window;
        /// <summary>Captures: seconds between two photos of the screen.</summary>
        internal static double PhotoEvery;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Launch()
        {
            _window = null;
            _what = null;
            _done = null;
            Reports.Clear();
            _since = _beat = Stopwatch.GetTimestamp();
            var args = Environment.GetCommandLineArgs();
            bool Has(string flag) => Array.IndexOf(args, flag) >= 0;
            _watching = Has("-zxparadas");
            _on = Application.platform == RuntimePlatform.WindowsPlayer && !Application.isBatchMode && !Has("-zxbench") && (!Has("-zxshot") || Has("-zxcarga"));
            if (!_on) return;
            _file = Path.Combine(Application.streamingAssetsPath, LoadingArt.File);
            PhotoEvery = Has("-zxcarga") ? 0.4 : 0;
            LoadingWindow.StayWhole();
            Begin("abertura", OpeningSeen);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!_on && !_watching) return;
            var keeper = new GameObject("Logo do carregamento") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(keeper);
            keeper.AddComponent<LoadingMark>();
            Application.quitting += Close;
        }

        /// <summary>The film has a picture, or the launch went straight to a scene and it stands.</summary>
        private static bool OpeningSeen()
        {
            var title = ExzelTitle.Current;
            return title != null ? title.Showing : SceneManager.GetActiveScene().name != "Abertura";
        }

        /// <summary>A wait starts. Another one going on ends its report here, and the logo stays without a blink.</summary>
        /// <param name="done">True when what was waited for is there; asked once a frame.</param>
        /// <param name="after">Seconds before the logo appears: a wait shorter than that never shows it.</param>
        internal static void Begin(string what, Func<bool> done, float after = 0f)
        {
            if (!_on || _what == what) return;
            if (_what != null) Tell();
            _what = what;
            _done = done;
            _calm = 0;
            _ready = -1f;
            _since = _beat = Stopwatch.GetTimestamp();
            _stallFrom = _stallTo = _since;
            if (_window == null || !_window.Keep()) _window = new LoadingWindow(_file, LoadingWindow.OfThisGame, after, PhotoEvery);
        }

        private void Update()
        {
            var now = Stopwatch.GetTimestamp();
            var took = now - _beat;
            if (_what != null && took > _stallTo - _stallFrom)
            {
                _stallFrom = _beat;
                _stallTo = now;
            }

            _beat = now;
            var seconds = took / (float)Stopwatch.Frequency;
            if (_watching && seconds > 0.25f) Debug.Log($"[parada] {seconds * 1000f:0} ms aos {Time.realtimeSinceStartup:0.0} s" + (_what != null ? ", no carregamento: " + _what : ", sem o logo"));
            if (_what == null || !_done()) return;
            if (_ready < 0f) _ready = Time.unscaledTime;
            _calm = seconds < Smooth ? _calm + 1 : 0;
            if (_calm < SmoothFrames && Time.unscaledTime - _ready < Patience) return;
            Tell();
            _what = null;
            _done = null;
            _window.Leave();
        }

        private static void Tell()
        {
            var now = Stopwatch.GetTimestamp();
            double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
            var (first, last) = _window.Span;
            var all = first == 0 ? (count: 0, longest: Ms(now - _since)) : _window.Between(Math.Max(first, _since), now);
            var stall = _window.Between(Math.Max(first, _stallFrom), _stallTo);
            var report = new Report
            {
                What = _what, Lasted = Ms(now - _since), FirstAfter = first == 0 ? -1 : Math.Max(0, Ms(first - _since)), PaintMs = _window.PaintMs,
                Pictures = all.count, Longest = all.longest, Stall = Ms(_stallTo - _stallFrom), StallPictures = stall.count, StallLongest = stall.longest,
                StallFrom = _window.At(_stallFrom), StallTo = _window.At(_stallTo),
                Trouble = _window.Trouble?.ToString(), Photos = _window.Photos
            };
            Reports.Add(report);
            if (report.Trouble != null) Debug.LogWarning(report.ToString());
            else Debug.Log(report.ToString());
        }

        /// <summary>The game is closing: the logo goes first.</summary>
        private static void Close()
        {
            _what = null;
            _window?.Cut();
        }
    }
}
