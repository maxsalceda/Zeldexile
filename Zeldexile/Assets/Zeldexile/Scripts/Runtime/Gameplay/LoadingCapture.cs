using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zeldexile.Domain;
using Zeldexile.UI;

namespace Zeldexile.Gameplay
{
    /// <summary>
    /// "-zxshot path.png -zxcarga": the logo of the loadings, as the player sees it. Launch, menu, choice page, new game,
    /// valley. The logo is a window apart, which Unity's own screenshot does not see: these photos are of the monitor, taken
    /// by the logo's thread while the main one is stopped, so the game has to be uncovered: where another program is over it,
    /// the photo holds only the logo. Saves path-(loading)-tira (the
    /// corner, one photo after another during the longest stop), path-(loading)-tela-N (the whole window) and path-fim
    /// (the valley after it). The same path with "-zxparte continuar", in another run, goes in by "Continuar". Leaves with code 1
    /// if a loading went without the logo, if it stood still for over a sixth of a second while the main thread was stopped,
    /// if the photos are all alike or if the window did not go away.
    /// </summary>
    internal static class LoadingCapture
    {
        /// <summary>The longest the logo may stand still while the game is stopped (ms).</summary>
        private const double Still = 167;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => BuildCapture.Register("-zxcarga", Run);

        private static IEnumerator Run(string path)
        {
            var stem = Path.ChangeExtension(path, null);
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zxparte");
            var again = at >= 0 && at + 1 < args.Length && args[at + 1] == "continuar";
            var wrong = new List<string>();

            IEnumerator Left(string after)
            {
                yield return BuildCapture.Until(() => !LoadingMark.Active && LoadingMark.Window.Gone, 20f);
                if (LoadingMark.Active) wrong.Add($"o logo não saiu depois de {after}: ainda espera por {LoadingMark.What}");
                else if (!LoadingMark.Window.Gone || LoadingWindow.Exists(LoadingMark.Window.Handle)) wrong.Add("a janela do logo ficou aberta depois de " + after);
            }

            yield return Left("abrir");
            var title = ExzelTitle.Current;
            title.Skip();
            yield return new WaitForSecondsRealtime(1.2f);
            if (again)
            {
                if (!title.CanContinue) wrong.Add("não há jornada para continuar: rode antes sem -zxparte, com a mesma foto");
                else title.ChooseContinue();
            }

            if (!again || !title.CanContinue)
            {
                title.ChooseNew();
                if (title.Asking) title.ChooseNew();
                yield return BuildCapture.Until(() => title.Choosing, 60f);
                yield return Left("montar os heróis");
                title.ChooseHero(BuildCapture.Hero ?? Heroes.Kaya.Id);
            }

            yield return BuildCapture.Until(() => RegionWorld.Current != null, 120f);
            if (RegionWorld.Current == null) wrong.Add("o vale não abriu em 120 s");
            yield return Left("abrir o vale");
            ScreenCapture.CaptureScreenshot(stem + "-fim.png");
            yield return new WaitForSecondsRealtime(1f);
            if (!again && RegionWorld.Current != null)
            {
                RegionWorld.Current.Journey.Write();
                yield return new WaitForSecondsRealtime(1f);
            }

            var wanted = again ? new[] { "abertura", "vale" } : new[] { "abertura", "heróis", "vale" };
            foreach (var what in wanted)
            {
                var report = LoadingMark.Reports.Find(r => r.What == what);
                if (report == null)
                {
                    wrong.Add(what + ": carregou sem o logo");
                    continue;
                }

                if (report.Trouble != null) wrong.Add(what + ": " + report.Trouble);
                if (report.Pictures < 10) wrong.Add($"{what}: só {report.Pictures} quadros do logo");
                if (report.StallLongest > Still) wrong.Add($"{what}: o logo ficou parado {report.StallLongest:0} ms");
                wrong.AddRange(Album(stem + "-" + (what == "heróis" ? "herois" : what), what, report));
            }

            foreach (var line in wrong) Debug.LogError("Carregamento: " + line);
            Debug.Log($"Carregamento: captura completa, {wrong.Count} problema(s)");
            Application.Quit(wrong.Count == 0 ? 0 : 1);
        }

        private static IEnumerable<string> Album(string stem, string what, LoadingMark.Report report)
        {
            // A window that served two loadings in a row carries the photos of both.
            var photos = report.Photos.Where(p => p.At >= report.StallFrom && p.At <= report.StallTo).ToList();
            var n = 0;
            foreach (var photo in photos.Where(p => p.Whole).Take(3)) Save($"{stem}-tela-{++n}.png", photo.Points, photo.Width, photo.Height);
            var corner = photos.Where(p => !p.Whole).ToList();
            if (corner.Count == 0)
            {
                if (report.Stall > 1500) yield return what + ": nenhuma foto durante a parada";
                yield break;
            }

            int w = corner[0].Width, h = corner[0].Height, across = Mathf.Min(4, corner.Count), down = (corner.Count + across - 1) / across;
            corner = corner.Where(p => p.Width == w && p.Height == h).ToList();
            var sheet = new int[w * across * h * down];
            for (var k = 0; k < corner.Count; k++)
            for (var y = 0; y < h; y++)
                Array.Copy(corner[k].Points, y * w, sheet, (k / across * h + y) * w * across + k % across * w, w);
            Save(stem + "-tira.png", sheet, w * across, h * down);

            if (corner.Count < 2) yield break;
            var alike = 0;
            for (var k = 1; k < corner.Count; k++)
            {
                var moved = 0;
                for (var i = 0; i < corner[k].Points.Length; i++)
                    if (Mathf.Abs((corner[k].Points[i] >> 8 & 255) - (corner[k - 1].Points[i] >> 8 & 255)) > 16) moved++;
                if (moved < corner[k].Points.Length / 200) alike++;
            }

            var hidden = corner.Count(p => p.Covered);
            Debug.Log($"Carregamento: {what}, {corner.Count} fotos do canto durante a parada de {report.Stall:0} ms, {alike} iguais à anterior, {hidden} com outra janela sobre o jogo (nessas só aparece o que o logo pintou)");
            if (alike > 0) yield return $"{what}: {alike} fotos do canto iguais à anterior";
            if (hidden > 0) yield return $"{what}: {hidden} fotos com o jogo coberto por outra janela; deixe-o à vista e rode de novo";
        }

        private static void Save(string path, int[] points, int width, int height)
        {
            var colours = new Color32[points.Length];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var p = points[y * width + x];
                colours[(height - 1 - y) * width + x] = new Color32((byte)(p >> 16), (byte)(p >> 8), (byte)p, 255);
            }

            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            picture.SetPixels32(colours);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
