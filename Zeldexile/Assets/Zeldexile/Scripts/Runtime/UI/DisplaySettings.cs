using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.UI
{
    /// <summary>
    /// The screen the game opens on and how much of the picture it draws: window or full screen, resolution, quality and
    /// frame rate, kept between launches. Captures and benchmarks never read what the player chose, so they stay comparable:
    /// they run in a window of 1600 x 900, or the one asked for with -screen-width, at the highest quality. "-zxqualidade 1"
    /// (0 highest, 1 high, 2 medium) and "-zxlinhas 2160" (full screen at that height) try the others in a capture.
    /// </summary>
    internal sealed class DisplaySettings : MonoBehaviour
    {
        internal enum Row { Screen, Size, Quality, Pace }
        internal static readonly Row[] Rows = { Row.Screen, Row.Size, Row.Quality, Row.Pace };

        private const string Keep = "video.";
        private static readonly int[] Heights = { 720, 900, 1080, 1440, 1800, 2160 };
        private static readonly string[] Qualities = { "Máxima", "Alta", "Média" };
        /// <summary>0 follows the monitor, -1 has no limit.</summary>
        private static readonly int[] Paces = { 0, 60, 120, 144, -1 };

        private static bool _window;
        /// <summary>Lines of the picture; 0 is the monitor's own.</summary>
        private static int _lines;
        private static int _quality, _pace;
        private static bool _capture;
        private int _tuned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            bool Has(string flag) => Array.IndexOf(args, flag) >= 0;
            int Asked(string flag, int otherwise)
            {
                var i = Array.IndexOf(args, flag);
                return i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var value) ? value : otherwise;
            }

            _capture = Has("-zxshot") || Has("-zxbench");
            if (_capture)
            {
                _quality = Mathf.Clamp(Asked("-zxqualidade", 0), 0, Qualities.Length - 1);
                _lines = Asked("-zxlinhas", 0);
                if (_lines > 0) Resize();
                else if (!Has("-screen-fullscreen")) Screen.SetResolution(Asked("-screen-width", 1600), Asked("-screen-height", 900), FullScreenMode.Windowed);
            }
            else
            {
                _window = PlayerPrefs.GetInt(Keep + "janela", 0) == 1;
                _lines = PlayerPrefs.GetInt(Keep + "linhas", 0);
                _quality = Mathf.Clamp(PlayerPrefs.GetInt(Keep + "qualidade", 0), 0, Qualities.Length - 1);
                _pace = PlayerPrefs.GetInt(Keep + "quadros", 0);
                if (Array.IndexOf(Paces, _pace) < 0) _pace = 0;
                // Whoever gives a size on the command line knows what they want.
                if (!Has("-screen-width") && !Has("-screen-height") && !Has("-screen-fullscreen")) Resize();
                Run();
            }
            var keeper = new GameObject("Vídeo") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(keeper);
            keeper.AddComponent<DisplaySettings>().Tune();
        }

        // A window that is dragged, or another monitor, changes how fine the picture is.
        private void Update()
        {
            if (Screen.height != _tuned) Tune();
        }

        private void Tune()
        {
            _tuned = Screen.height;
            // Four samples are enough where the pixels are small. At 1080 lines ropes and wires a pixel wide came out dashed.
            var fine = Screen.width * (long)Screen.height > 2600000L;
            QualitySettings.antiAliasing = _quality == 0 ? fine ? 4 : 8 : _quality == 1 ? 4 : 2;
            QualitySettings.shadowDistance = _quality == 0 ? 150f : _quality == 1 ? 120f : 85f;
            QualitySettings.shadowCascades = _quality == 2 ? 2 : 4;
            QualitySettings.shadowResolution = _quality == 2 ? ShadowResolution.Medium : ShadowResolution.High;
            QualitySettings.pixelLightCount = _quality == 2 ? 2 : 4;
            // The simpler models take over by their share of the screen: on a finer one that same share has more pixels to show it in.
            QualitySettings.lodBias = (_quality == 0 ? 2f : _quality == 1 ? 1.7f : 1.4f) * Mathf.Clamp(Mathf.Sqrt(Screen.height / 1080f), 1f, 1.42f);
        }

        private static Vector2Int Monitor => new Vector2Int(Mathf.Max(640, Display.main.systemWidth), Mathf.Max(360, Display.main.systemHeight));

        private static Vector2Int Size(int lines)
        {
            var monitor = Monitor;
            if (lines <= 0) return monitor;
            return new Vector2Int(Mathf.RoundToInt(lines * monitor.x / (float)monitor.y / 2f) * 2, lines);
        }

        private static void Resize()
        {
            var size = Size(_lines);
            if (_window)
            {
                // The frame of the window and the task bar need room.
                var most = Mathf.RoundToInt(Monitor.y * 0.9f);
                if (size.y > most) size = Size(_lines == 0 ? Mathf.RoundToInt(Monitor.y * 0.75f) : most);
            }
            Screen.SetResolution(size.x, size.y, _window ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
        }

        private static void Run()
        {
            QualitySettings.vSyncCount = _pace == 0 ? 1 : 0;
            Application.targetFrameRate = _pace == 0 ? -1 : _pace;
        }

        // ---------------------------------------------------------------- the page

        internal static string Name(Row row) => row == Row.Screen ? "Tela" : row == Row.Size ? "Resolução" : row == Row.Quality ? "Qualidade" : "Quadros";

        internal static string Value(Row row)
        {
            switch (row)
            {
                case Row.Screen: return _window ? "Janela" : "Tela cheia";
                case Row.Quality: return Qualities[_quality];
                case Row.Pace: return _pace == 0 ? "No ritmo do monitor" : _pace < 0 ? "Sem limite" : "Até " + _pace + " por segundo";
                default:
                    if (_window && _lines == 0) return "Automática";
                    var size = Size(_lines);
                    return size.x + " × " + size.y + (_lines == 0 ? " (do monitor)" : "");
            }
        }

        /// <summary>What the choice costs or gives, in one line.</summary>
        internal static string About(Row row)
        {
            switch (row)
            {
                case Row.Screen: return "A tela cheia usa todos os pontos do monitor.";
                case Row.Size:
                    return _lines == 0 ? "A imagem mais nítida que este monitor mostra." : _lines > Monitor.y && !_window
                        ? "Mais fina que o monitor: contornos ainda mais limpos, e muito mais peso na placa de vídeo." : "Menor que a do monitor: mais leve e menos nítida.";
                case Row.Quality:
                    return _quality == 0 ? "Tudo ligado: o jogo como foi pintado." : _quality == 1 ? "Sombras um pouco mais curtas. Quase não se nota." : "Para placas de vídeo modestas: sombras mais curtas e simples.";
                default: return _pace == 0 ? "Nunca rasga a imagem." : "Responde mais rápido, mas a imagem pode rasgar.";
            }
        }

        internal static void Change(Row row, int step)
        {
            switch (row)
            {
                case Row.Screen:
                    _window = !_window;
                    // What is finer than the monitor only exists on the full screen.
                    if (_window && _lines > Monitor.y) _lines = 0;
                    break;
                case Row.Size:
                    var sizes = new List<int>();
                    foreach (var lines in Heights) if (lines < Monitor.y || !_window && lines > Monitor.y && lines <= Monitor.y * 2) sizes.Add(lines);
                    sizes.Add(0);
                    int Order(int lines) => lines == 0 ? Monitor.y : lines;
                    sizes.Sort((a, b) => Order(a).CompareTo(Order(b)));
                    _lines = sizes[Turn(Mathf.Max(0, sizes.IndexOf(_lines)), step, sizes.Count)];
                    break;
                case Row.Quality: _quality = Turn(_quality, step, Qualities.Length); break;
                default: _pace = Paces[Turn(Array.IndexOf(Paces, _pace), step, Paces.Length)]; break;
            }
            if (row == Row.Screen || row == Row.Size) Resize();
            else if (row == Row.Pace) Run();
            var keeper = FindAnyObjectByType<DisplaySettings>();
            if (keeper != null) keeper.Tune();
            // A capture that turns the pages must not leave its choices to the player.
            if (_capture) return;
            PlayerPrefs.SetInt(Keep + "janela", _window ? 1 : 0);
            PlayerPrefs.SetInt(Keep + "linhas", _lines);
            PlayerPrefs.SetInt(Keep + "qualidade", _quality);
            PlayerPrefs.SetInt(Keep + "quadros", _pace);
            PlayerPrefs.Save();
        }

        private static int Turn(int at, int step, int count) => ((at + step) % count + count) % count;
    }
}
