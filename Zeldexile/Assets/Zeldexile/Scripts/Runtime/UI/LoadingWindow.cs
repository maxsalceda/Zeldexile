using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Zeldexile.UI
{
    /// <summary>
    /// The loading logo in a small transparent window of Windows, painted by a thread of its own: it keeps moving while the
    /// game's main thread builds a scene and cannot draw. The window belongs to nobody (an owner on another thread would tie
    /// both threads together), takes neither focus nor mouse, is not on the task bar and sits right above the game's window
    /// and below whatever covers the game: after Alt+Tab it stays behind the other programs. One object is one showing; when it
    /// ends, thread and window end with it. Nothing here touches Unity.
    /// </summary>
    internal sealed class LoadingWindow
    {
        /// <summary>Of the 1600 x 900 the interface is composed in: width of the logo, and its distance from the corner.</summary>
        private const float Wide = 196f, Right = 26f, Bottom = 18f;
        private const double Fade = 0.32, Least = 0.9, Longest = 180;

        /// <summary>What was on the screen, for captures; or, where another program covered the game, only what the logo painted.</summary>
        internal readonly struct Photo
        {
            internal readonly double At;
            internal readonly int Width, Height;
            internal readonly int[] Points;
            internal readonly bool Whole, Covered;
            internal Photo(double at, int width, int height, int[] points, bool whole, bool covered) { At = at; Width = width; Height = height; Points = points; Whole = whole; Covered = covered; }
        }

        private readonly string _file;
        private readonly Func<IntPtr> _anchor;
        private readonly object _gate = new object();
        private readonly Thread _thread;
        /// <summary>When each picture reached the window.</summary>
        private readonly long[] _shown = new long[65536];
        private readonly long _begun = Stopwatch.GetTimestamp();
        private int _count;
        private bool _wanted = true, _over;
        private volatile bool _cut;
        private readonly double _after;
        private double _paint;

        /// <summary>Seconds between two photos of the screen; 0 takes none.</summary>
        internal double PhotoEvery;
        internal readonly List<Photo> Photos = new List<Photo>();
        internal volatile Exception Trouble;
        internal IntPtr Handle { get; private set; }
        internal bool Over { get { lock (_gate) return _over; } }
        internal bool Gone => !_thread.IsAlive;
        internal int Count => Volatile.Read(ref _count);
        /// <summary>Milliseconds each picture took to paint, on average.</summary>
        internal double PaintMs => _paint / Math.Max(1, Count) * 1000;
        /// <summary>Seconds from the request to the first picture, or -1.</summary>
        internal double FirstAfter => Count > 0 ? Seconds(_shown[0] - _begun) : -1;

        /// <param name="anchor">The game's window, or zero while there is none. Asked from the thread of the logo.</param>
        /// <param name="after">Seconds to wait before it appears: what ends before that never shows it.</param>
        internal LoadingWindow(string file, Func<IntPtr> anchor, double after, double photoEvery = 0)
        {
            _file = file;
            _anchor = anchor;
            _after = after;
            PhotoEvery = photoEvery;
            _thread = new Thread(Run) { IsBackground = true, Name = "Logo do carregamento", Priority = ThreadPriority.Highest };
            _thread.Start();
        }

        private static double Seconds(long ticks) => ticks / (double)Stopwatch.Frequency;

        /// <summary>Stays, even if it was fading. False when it has already ended: another one is needed.</summary>
        internal bool Keep()
        {
            lock (_gate)
            {
                if (_over) return false;
                return _wanted = true;
            }
        }

        /// <summary>Fades and ends by itself.</summary>
        internal void Leave()
        {
            lock (_gate) _wanted = false;
        }

        /// <summary>Ends now: the game is closing.</summary>
        internal void Cut()
        {
            _cut = true;
            Leave();
            _thread.Join(400);
        }

        /// <summary>Pictures between two moments of the Stopwatch, and the longest the logo stood still between them, edges included (ms).</summary>
        internal (int count, double longest) Between(long from, long to)
        {
            var n = Math.Min(Count, _shown.Length);
            var seen = 0;
            var longest = 0L;
            var last = from;
            for (var i = 0; i < n; i++)
            {
                if (_shown[i] < from || _shown[i] > to) continue;
                seen++;
                longest = Math.Max(longest, _shown[i] - last);
                last = _shown[i];
            }

            return (seen, Seconds(Math.Max(longest, to - last)) * 1000);
        }

        /// <summary>A moment of the Stopwatch in seconds since this logo was asked for, as in Photo.At.</summary>
        internal double At(long moment) => Seconds(moment - _begun);

        /// <summary>First and last picture so far.</summary>
        internal (long first, long last) Span => Count == 0 ? (0, 0) : (_shown[0], _shown[Math.Min(Count, _shown.Length) - 1]);

        // ------------------------------------------------------------------------------------------------ the thread

        private void Run()
        {
            IntPtr window = IntPtr.Zero, canvas = IntPtr.Zero, bitmap = IntPtr.Zero, bits = IntPtr.Zero, old = IntPtr.Zero;
            int[] points = null;
            try
            {
                var art = LoadingArt.Read(_file);
                var game = IntPtr.Zero;
                double alpha = 0, last = 0, appeared = -1, photo = 0;
                var visible = false;
                while (!_cut)
                {
                    var now = Seconds(Stopwatch.GetTimestamp() - _begun);
                    var step = Math.Min(0.05, now - last);
                    last = now;
                    bool wanted;
                    lock (_gate)
                    {
                        // Once seen it stays a moment: coming and going at once would be a blink.
                        wanted = now < Longest && (_wanted || appeared >= 0 && now - appeared < Least);
                        if (!wanted && alpha <= 0) _over = true;
                        if (_over) return;
                    }

                    while (PeekMessage(out var message, IntPtr.Zero, 0, 0, 1)) DispatchMessage(ref message);
                    if (game == IntPtr.Zero) game = _anchor();
                    else if (!IsWindow(game)) return;
                    var corner = new Point();
                    var there = game != IntPtr.Zero && now >= _after && IsWindowVisible(game) && !IsIconic(game)
                        && GetClientRect(game, out var client) && ClientToScreen(game, ref corner)
                        && client.Right >= 160 && client.Bottom >= 90 ? new Point { X = client.Right, Y = client.Bottom } : new Point();
                    if (there.X == 0)
                    {
                        if (visible) ShowWindow(window, 0);
                        visible = false;
                        if (!wanted) alpha = 0;
                        Thread.Sleep(15);
                        continue;
                    }

                    var unit = Math.Min(there.X / 1600f, there.Y / 900f);
                    var width = Math.Max(32, Math.Min(art.Widest, (int)Math.Round(Wide * unit)));
                    if (width != art.Width)
                    {
                        art.Resize(width);
                        points = new int[art.Width * art.Height];
                        if (canvas == IntPtr.Zero) canvas = CreateCompatibleDC(IntPtr.Zero);
                        else
                        {
                            SelectObject(canvas, old);
                            DeleteObject(bitmap);
                        }

                        var shape = new BitmapHeader { Size = 40, Width = art.Width, Height = -art.Height, Planes = 1, BitCount = 32 };
                        bitmap = CreateDIBSection(canvas, ref shape, 0, out bits, IntPtr.Zero, 0);
                        if (bitmap == IntPtr.Zero) throw new InvalidOperationException("sem memória para o logo do carregamento");
                        old = SelectObject(canvas, bitmap);
                    }

                    if (window == IntPtr.Zero)
                    {
                        // Layered, transparent to the mouse, never active, not on the task bar. "Static" needs no code of ours to answer its messages.
                        window = CreateWindowEx(0x00080000 | 0x00000020 | 0x08000000 | 0x00000080, "Static", "", 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                        if (window == IntPtr.Zero) throw new InvalidOperationException("o Windows não abriu a janela do logo: " + Marshal.GetLastWin32Error());
                        Handle = window;
                    }

                    alpha = Math.Max(0, Math.Min(1, alpha + (wanted ? step : -step) / Fade));
                    var painting = Stopwatch.GetTimestamp();
                    art.Compose(now, points);
                    Marshal.Copy(points, 0, bits, points.Length);
                    _paint += Seconds(Stopwatch.GetTimestamp() - painting);
                    var place = new Point { X = corner.X + there.X - art.Width - (int)(Right * unit), Y = corner.Y + there.Y - art.Height - (int)(Bottom * unit) };
                    var size = new Point { X = art.Width, Y = art.Height };
                    var origin = new Point();
                    var ease = alpha * alpha * (3 - 2 * alpha);
                    var blend = new Blend { Alpha = (byte)Math.Round(255 * ease), Format = 1 };
                    if (!UpdateLayeredWindow(window, IntPtr.Zero, ref place, ref size, canvas, ref origin, 0, ref blend, 2))
                        throw new InvalidOperationException("o Windows recusou a imagem do logo: " + Marshal.GetLastWin32Error());
                    if (!visible) ShowWindow(window, 4);
                    visible = true;
                    Above(window, game);

                    DwmFlush();
                    var shown = Stopwatch.GetTimestamp();
                    if (_count < _shown.Length) _shown[_count] = shown;
                    Volatile.Write(ref _count, _count + 1);
                    if (appeared < 0) appeared = Seconds(shown - _begun);
                    if (PhotoEvery > 0 && now >= photo && Photos.Count < 60)
                    {
                        photo = now + PhotoEvery;
                        // One in six is of the whole window of the game.
                        var whole = Photos.Count % 6 == 3 && !Covered(window, game, corner, there);
                        // Whatever else is open on this computer is nobody's business: then the photo is of the logo alone.
                        if (whole || !Covered(window, game, place, size)) Take(now, whole ? corner : place, whole ? there : size, whole);
                        else Photos.Add(new Photo(now, size.X, size.Y, (int[])points.Clone(), false, true));
                    }

                    // Sixty pictures a second are enough, also on a screen of 144; and without the compositor there is no wait at all.
                    while (Seconds(Stopwatch.GetTimestamp() - _begun) - now < 0.0125)
                        if (DwmFlush() != 0) Thread.Sleep(8);
                }
            }
            catch (Exception e)
            {
                Trouble = e;
            }
            finally
            {
                if (window != IntPtr.Zero) DestroyWindow(window);
                Handle = IntPtr.Zero;
                if (canvas != IntPtr.Zero)
                {
                    SelectObject(canvas, old);
                    if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                    DeleteDC(canvas);
                }

                lock (_gate) _over = true;
            }
        }

        /// <summary>Right over the game's window, under whatever is over it.</summary>
        private static void Above(IntPtr window, IntPtr game)
        {
            var over = GetWindow(game, 3);
            if (over == window) return;
            // After a window that is always on top it would become one of them: the top of the common ones is the place then.
            if (over != IntPtr.Zero && (GetWindowLong(over, -20) & 8) != 0) over = IntPtr.Zero;
            SetWindowPos(window, over, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200);
        }

        /// <summary>Another window is over this part of the game.</summary>
        private static bool Covered(IntPtr window, IntPtr game, Point from, Point size)
        {
            for (var w = GetWindow(game, 3); w != IntPtr.Zero; w = GetWindow(w, 3))
            {
                if (w == window || !IsWindowVisible(w) || IsIconic(w)) continue;
                // Hidden by Windows itself: suspended apps, other desktops.
                if (DwmGetWindowAttribute(w, 14, out var cloaked, 4) == 0 && cloaked != 0) continue;
                // The empty sheets that recorders and drivers keep over everything.
                if ((GetWindowLong(w, -20) & 0x00080020) == 0x00080020) continue;
                if (GetWindowRect(w, out var box) && box.Left < from.X + size.X && box.Right > from.X && box.Top < from.Y + size.Y && box.Bottom > from.Y) return true;
            }

            return false;
        }

        private void Take(double at, Point from, Point size, bool whole)
        {
            var screen = GetDC(IntPtr.Zero);
            var copy = CreateCompatibleDC(screen);
            var shape = new BitmapHeader { Size = 40, Width = size.X, Height = -size.Y, Planes = 1, BitCount = 32 };
            var bitmap = CreateDIBSection(copy, ref shape, 0, out var bits, IntPtr.Zero, 0);
            var old = SelectObject(copy, bitmap);
            BitBlt(copy, 0, 0, size.X, size.Y, screen, from.X, from.Y, 0x40CC0020);
            var points = new int[size.X * size.Y];
            Marshal.Copy(bits, points, 0, points.Length);
            SelectObject(copy, old);
            DeleteObject(bitmap);
            DeleteDC(copy);
            ReleaseDC(IntPtr.Zero, screen);
            Photos.Add(new Photo(at, size.X, size.Y, points, whole, false));
        }

        // ------------------------------------------------------------------------------------------------ Windows

        /// <summary>The window of the game that is running, or zero. Any thread.</summary>
        internal static IntPtr OfThisGame()
        {
            var mine = GetCurrentProcessId();
            for (var w = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "UnityWndClass", null); w != IntPtr.Zero; w = FindWindowEx(IntPtr.Zero, w, "UnityWndClass", null))
            {
                GetWindowThreadProcessId(w, out var owner);
                if (owner == mine) return w;
            }

            return IntPtr.Zero;
        }

        /// <summary>
        /// A window that does not answer for five seconds is traded by Windows for a pale copy that says "not responding" and
        /// would cover the logo. The valley takes longer than that: this game asks not to be traded.
        /// </summary>
        internal static void StayWhole() => DisableProcessWindowsGhosting();

        internal static bool Exists(IntPtr window) => window != IntPtr.Zero && IsWindow(window);

        [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct Box { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Blend { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr Window; public uint Id; public IntPtr W, L; public uint Time; public Point At; public uint More; }
        [StructLayout(LayoutKind.Sequential)] private struct BitmapHeader { public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPels, YPels, Used, Important; public int Colour; }

        [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateWindowEx(uint extra, string kind, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr data);
        [DllImport("user32")] private static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32")] private static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point place, ref Point size, IntPtr from, ref Point origin, int key, ref Blend blend, int flags);
        [DllImport("user32")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32")] private static extern IntPtr GetWindow(IntPtr window, uint which);
        [DllImport("user32", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int which);
        [DllImport("user32")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32")] private static extern bool GetClientRect(IntPtr window, out Box box);
        [DllImport("user32")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32", EntryPoint = "PeekMessageW")] private static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32", EntryPoint = "DispatchMessageW")] private static extern IntPtr DispatchMessage(ref Message message);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string name);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32")] private static extern void DisableProcessWindowsGhosting();
        [DllImport("user32")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();
        [DllImport("gdi32")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
        [DllImport("gdi32")] private static extern bool DeleteObject(IntPtr what);
        [DllImport("gdi32")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader shape, uint use, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32")] private static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fromX, int fromY, uint how);
        [DllImport("user32")] private static extern bool GetWindowRect(IntPtr window, out Box box);
        [DllImport("dwmapi")] private static extern int DwmFlush();
        [DllImport("dwmapi")] private static extern int DwmGetWindowAttribute(IntPtr window, int which, out int value, int size);
    }
}
