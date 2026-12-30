using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Zeldexile.Domain;
using Debug = UnityEngine.Debug;

namespace Zeldexile.EditorTools
{
    /// <summary>
    /// Keeps Docs/Itens-do-jogo.html and .pdf up to date by itself: after a build, when the items of the game are not the
    /// ones in the document, the new game takes the pictures and the document is made again (Tools/Itens/refaz.sh, about a
    /// minute). With the same items it costs nothing. A failure does not spoil the build: the next one tries again.
    /// </summary>
    internal static class ItemCatalogue
    {
        private const string Shell = @"C:\Program Files\Git\bin\bash.exe";
        private const int MostMilliseconds = 300000;

        internal static void Follow(string game)
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            var page = Path.Combine(root, "Docs/Itens-do-jogo.html");
            if (Written(page)) return;

            Debug.Log("[itens] a lista de itens mudou: refazendo Docs/Itens-do-jogo.html e .pdf.");
            string said;
            try
            {
                using (var work = Process.Start(new ProcessStartInfo(Shell, $"Tools/Itens/refaz.sh \"{Path.GetDirectoryName(Path.GetFullPath(game)).Replace('\\', '/')}\"")
                       { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    var output = work.StandardOutput.ReadToEndAsync();
                    if (work.WaitForExit(MostMilliseconds)) said = output.Result.Trim();
                    else
                    {
                        // With the game it opened.
                        Process.Start(new ProcessStartInfo("taskkill", $"/T /F /PID {work.Id}") { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(10000);
                        said = "passou do tempo.";
                    }
                }
            }
            catch (Exception e)
            {
                said = e.Message;
            }

            if (Written(page)) Debug.Log($"[itens] documento atualizado: {ItemDirectory.All.Count} itens.");
            else Debug.LogWarning("[itens] FALHOU: o documento dos itens ficou desatualizado. Rode Tools/Itens/refaz.sh. " + said.Replace("\n", " / "));
        }

        /// <summary>The document was made from the items there are now.</summary>
        private static bool Written(string page) =>
            File.Exists(page) && File.ReadAllText(page).Contains($"<meta name=\"itens\" content=\"{ItemDirectory.Signature}\">");
    }
}
