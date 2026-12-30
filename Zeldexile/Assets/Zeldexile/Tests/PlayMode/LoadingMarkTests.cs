using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using Zeldexile.UI;

namespace Zeldexile.Tests
{
    /// <summary>The logo of the loadings: it is painted without Unity, moves while the main thread is stopped and leaves nothing behind.</summary>
    public sealed class LoadingMarkTests
    {
        private static string Art => Path.Combine(Application.streamingAssetsPath, LoadingArt.File);

        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowEx(uint extra, string kind, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr data);
        [DllImport("user32")] private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32")] private static extern IntPtr GetForegroundWindow();

        /// <summary>A window in the place of the game's, outside every monitor, that never takes the focus.</summary>
        private static IntPtr Stand() => CreateWindowEx(0x08000080, "Static", "", 0x90000000, -9000, -9000, 1600, 900, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);

        [TestCase(196)]
        [TestCase(235)]
        [TestCase(470)]
        public void EveryPictureIsValidAndDifferentFromTheOneBefore(int width)
        {
            var art = LoadingArt.Read(Art);
            art.Resize(width);
            Assert.That(art.Width, Is.EqualTo(width));
            var points = new int[art.Width * art.Height];
            var before = new int[points.Length];
            for (var k = 0; k < 12; k++)
            {
                art.Compose(k * 0.25, points);
                int seen = 0, moved = 0;
                for (var i = 0; i < points.Length; i++)
                {
                    int p = points[i], a = p >> 24 & 255;
                    // Above its alpha a colour would glow in the hands of Windows.
                    Assert.That((p >> 16 & 255) <= a && (p >> 8 & 255) <= a && (p & 255) <= a, $"ponto {i} do quadro {k}: {p:X8}");
                    if (a > 128) seen++;
                    if (Mathf.Abs((p >> 8 & 255) - (before[i] >> 8 & 255)) > 8) moved++;
                }

                Assert.That(seen, Is.GreaterThan(points.Length / 5), "o logo está na imagem");
                Assert.That(moved, Is.GreaterThan(points.Length / 100), $"quadro {k} é igual ao anterior");
                Array.Copy(points, before, points.Length);
            }
        }

        [Test]
        public void NothingJumpsBetweenTwoPictures()
        {
            var art = LoadingArt.Read(Art);
            art.Resize(235);
            int[] a = new int[art.Width * art.Height], b = new int[a.Length];
            for (var t = 0.0; t < 11; t += 0.37)
            {
                art.Compose(t, a);
                art.Compose(t + 1 / 60.0, b);
                var sum = 0L;
                for (var i = 0; i < a.Length; i++) sum += Mathf.Abs((a[i] >> 8 & 255) - (b[i] >> 8 & 255));
                Assert.That(sum / (double)a.Length, Is.LessThan(2.5), $"aos {t:0.00} s a imagem muda de repente: isso pisca");
            }
        }

        [Test]
        public void ItMovesWhileTheMainThreadIsStoppedAndThenGoesAway()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) Assert.Ignore("janela do Windows");
            var game = Stand();
            var front = GetForegroundWindow();
            LoadingWindow logo = null;
            try
            {
                logo = new LoadingWindow(Art, () => game, 0);
                Thread.Sleep(1500);
                Assert.That(logo.Trouble, Is.Null);
                Assert.That(logo.Count, Is.GreaterThan(30), "quadros com a thread principal parada");
                var window = logo.Handle;
                Assert.That(LoadingWindow.Exists(window), Is.True);
                Assert.That(GetForegroundWindow(), Is.Not.EqualTo(window), "o logo não toma o foco");
                logo.Leave();
                Assert.That(logo.Keep(), Is.True, "pedido de volta enquanto some, ele fica");
                logo.Leave();
                Thread.Sleep(1200);
                Assert.That(logo.Gone, Is.True);
                Assert.That(LoadingWindow.Exists(window), Is.False, "a janela fechou");
                Assert.That(logo.Keep(), Is.False);
            }
            finally
            {
                logo?.Cut();
                DestroyWindow(game);
            }
        }

        [Test]
        public void AShortWaitNeverShowsItAndAClosedGameTakesItAlong()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) Assert.Ignore("janela do Windows");
            var game = Stand();
            var quick = new LoadingWindow(Art, () => game, 0.5);
            Thread.Sleep(150);
            quick.Leave();
            Thread.Sleep(300);
            Assert.That(quick.Gone, Is.True);
            Assert.That(quick.Count, Is.Zero);

            var orphan = new LoadingWindow(Art, () => game, 0);
            Thread.Sleep(600);
            Assert.That(orphan.Count, Is.GreaterThan(5));
            var window = orphan.Handle;
            DestroyWindow(game);
            Thread.Sleep(300);
            Assert.That(orphan.Gone, Is.True, "sem a janela do jogo o logo acaba");
            Assert.That(LoadingWindow.Exists(window), Is.False);
        }

        [Test]
        public void WithoutTheArtTheGameGoesOn()
        {
            var logo = new LoadingWindow(Art + ".falta", () => IntPtr.Zero, 0);
            Thread.Sleep(200);
            Assert.That(logo.Gone, Is.True);
            Assert.That(logo.Trouble, Is.Not.Null);
        }
    }
}
