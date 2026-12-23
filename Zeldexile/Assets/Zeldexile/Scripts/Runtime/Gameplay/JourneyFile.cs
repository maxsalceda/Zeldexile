using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;
using Zeldexile.Domain;

namespace Zeldexile.Gameplay
{
    /// <summary>What was found where the journey is kept.</summary>
    internal enum JourneyState
    {
        /// <summary>Nobody has played yet.</summary>
        None,
        Good,
        /// <summary>The last save is damaged; the one before it was read.</summary>
        Recovered,
        Unreadable,
        /// <summary>Written by a later version of the game.</summary>
        Newer
    }

    /// <summary>
    /// The journey on disk. A save is written whole beside the old one and only then takes its place, so losing power in
    /// the middle never costs more than the last minutes; the save before it stays as a copy. Nothing is ever deleted
    /// when a new journey starts: the old one moves to the folder of old journeys.
    /// </summary>
    internal static class JourneyFile
    {
        private const string Name = "jornada.json", Copy = "jornada-anterior.json", Draft = "jornada.tmp", Shelf = "jornadas-antigas";
        /// <summary>Old journeys kept on the shelf.</summary>
        private const int Kept = 10;

        private static readonly object Gate = new object();
        private static string _folder;

        /// <summary>Where the player's journey lives. Captures, tests and the editor keep theirs apart from it.</summary>
        internal static string Folder
        {
            get => _folder ??= DefaultFolder();
            set => _folder = value;
        }

        internal static string FilePath => Path.Combine(Folder, Name);

        private static string DefaultFolder()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-zxshot");
            if (i >= 0 && i + 1 < args.Length)
                return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[i + 1])) ?? ".", Path.GetFileNameWithoutExtension(args[i + 1]) + "-jornada");
            return Application.isEditor ? Path.Combine(Application.persistentDataPath, "Editor") : Application.persistentDataPath;
        }

        /// <summary>Writes the journey. Null when it is safely on the disk, otherwise what went wrong. Any thread.</summary>
        internal static string Write(string json, string folder)
        {
            lock (Gate)
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    var draft = Path.Combine(folder, Draft);
                    var bytes = new UTF8Encoding(false).GetBytes(json);
                    using (var file = new FileStream(draft, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        file.Write(bytes, 0, bytes.Length);
                        file.Flush(true);
                    }

                    TakePlace(draft, Path.Combine(folder, Name), Path.Combine(folder, Copy));
                    return null;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is System.Security.SecurityException)
                {
                    return e.Message;
                }
            }
        }

        /// <summary>Another program (antivirus, backup) may hold the file for a moment: insist a little.</summary>
        private static void TakePlace(string draft, string file, string copy)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(file)) File.Replace(draft, file, copy, true);
                    else File.Move(draft, file);
                    return;
                }
                catch (Exception e) when (attempt < 4 && (e is IOException || e is UnauthorizedAccessException))
                {
                    Thread.Sleep(40 << attempt);
                }
            }
        }

        internal static JourneyData Read(out JourneyState state)
        {
            lock (Gate)
            {
                var file = Path.Combine(Folder, Name);
                var copy = Path.Combine(Folder, Copy);
                bool there = File.Exists(file), before = File.Exists(copy);
                state = JourneyState.None;
                if (!there && !before) return null;
                var journey = there ? Parse(file, out state) : null;
                if (journey != null || state == JourneyState.Newer) return journey;
                journey = before ? Parse(copy, out state) : null;
                if (journey != null) state = JourneyState.Recovered;
                else if (state != JourneyState.Newer) state = JourneyState.Unreadable;
                return journey;
            }
        }

        private static JourneyData Parse(string path, out JourneyState state)
        {
            state = JourneyState.Unreadable;
            try
            {
                var journey = JsonUtility.FromJson<JourneyData>(File.ReadAllText(path, Encoding.UTF8));
                if (journey == null || journey.version < 1 || string.IsNullOrEmpty(journey.region) || journey.hero == null || journey.sky == null) return null;
                if (journey.version > JourneyData.CurrentVersion)
                {
                    state = JourneyState.Newer;
                    return null;
                }

                state = JourneyState.Good;
                return journey;
            }
            catch (Exception e)
            {
                // Half a file, a file of zeros or a locked one: the copy is next.
                Debug.LogWarning($"Jornada ilegível em {path}: {e.Message}");
                return null;
            }
        }

        /// <summary>Puts the journey away for a new one to start. False when it could not be moved: then nothing was touched.</summary>
        internal static bool Shelve()
        {
            lock (Gate)
            {
                try
                {
                    var shelf = Path.Combine(Folder, Shelf);
                    var stamp = DateTime.Now.ToString("yyyy-MM-dd-HHmmss");
                    foreach (var (name, end) in new[] { (Name, ""), (Copy, "-anterior") })
                    {
                        var from = Path.Combine(Folder, name);
                        if (!File.Exists(from)) continue;
                        Directory.CreateDirectory(shelf);
                        var to = Path.Combine(shelf, $"jornada-{stamp}{end}.json");
                        for (var n = 2; File.Exists(to); n++) to = Path.Combine(shelf, $"jornada-{stamp}{end}-{n}.json");
                        File.Move(from, to);
                    }

                    if (Directory.Exists(shelf))
                        foreach (var old in Directory.GetFiles(shelf, "jornada-*.json").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).Skip(Kept * 2))
                            File.Delete(old);
                    return true;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("Não consegui guardar a jornada antiga: " + e.Message);
                    return false;
                }
            }
        }
    }
}
