using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>
    /// A window drawn and pumped by a thread of its own, placed exactly over the game window.
    ///
    /// Why: while a colony loads, the game's main thread does not return to Unity for many seconds, so
    /// Unity can neither draw nor read input. A Win32 window belongs to the thread that created it;
    /// one created on another thread keeps repainting whatever the main thread
    /// is doing.
    ///
    /// The window must have NO owner or parent. A cross-thread owner or parent makes Windows attach the
    /// two threads' input queues, and the overlay then stalls with the game's frozen thread (its cursor
    /// among others) until the load is over. So the window is a
    /// top-most tool window that never activates, and it hides itself while another program is in the
    /// foreground (it would otherwise float above it).
    ///
    /// Windows only. Everything here is plain Win32 through P/Invoke; nothing touches Unity.
    /// </summary>
    internal sealed class NativeOverlay
    {
        private const int FadeOutMs = 300;
        private const int FrameMs = 16;
        private const int MaxMessagesPerFrame = 64;
        /// <summary>How often to check which program is in the foreground.</summary>
        private const int ForegroundCheckMs = 100;
        /// <summary>A load that never ends (the game crashed into its error screen, say) must not leave the window up.</summary>
        private const int MaxLifetimeMs = 15 * 60 * 1000;

        private readonly IntPtr game;
        private readonly LoadingScene scene;
        private Thread thread;
        private volatile bool closeRequested;
        private volatile bool shown;
        private volatile bool finished;

        // Owned by the overlay thread.
        private bool repaintAll;
        private IntPtr arrowCursor;
        private bool ownArrow;
        private WndProc wndProc; // kept referenced: the window class holds only a native pointer to it
        private uint processId;
        private IntPtr lastForeground;
        private bool foregroundOurs = true;
        private readonly StringBuilder className = new StringBuilder(32);
        private string windowClass;
        private IntPtr module;
        private bool registered;
        private IntPtr hwnd;
        private IntPtr windowDc;
        private IntPtr memoryDc;
        private IntPtr bitmap;
        private IntPtr oldBitmap;
        private bool visible;

        public NativeOverlay(IntPtr game, LoadingScene scene)
        {
            this.game = game;
            this.scene = scene;
        }

        /// <summary>The window has been put on screen (it may still be fading out later).</summary>
        public bool Shown => shown;

        public bool Finished => finished;

        public void Start()
        {
            thread = new Thread(Run) { IsBackground = true, Name = "GravitasToolkit loading screen" };
            // As the game does for its own threads (Cluster, JobManager): numbers format the same in every locale.
            Util.ApplyInvariantCultureToThread(thread);
            thread.Start();
        }

        /// <summary>Asks the window to fade out and go away. Returns at once.</summary>
        public void Close()
        {
            closeRequested = true;
        }

        /// <summary>The game's main window: the Unity window of the calling (main) thread.</summary>
        public static IntPtr FindGameWindow()
        {
            IntPtr found = IntPtr.Zero;
            StringBuilder name = new StringBuilder(64);
            EnumThreadWindows(GetCurrentThreadId(), (hwnd, _) =>
            {
                name.Length = 0;
                if (GetClassName(hwnd, name, name.Capacity) > 0 && name.ToString() == "UnityWndClass" && IsWindowVisible(hwnd))
                {
                    found = hwnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private void Run()
        {
            try
            {
                processId = (uint)Process.GetCurrentProcess().Id;
                MatchGameDpiAwareness();
                if (!GetClientRect(game, out RECT client))
                {
                    return;
                }
                int width = client.Right - client.Left, height = client.Bottom - client.Top;
                if (width < 320 || height < 240)
                {
                    return; // minimised or tiny: nothing worth showing
                }
                CreateCursor();
                if (!CreateWindow(width, height) || !CreateBackBuffer(width, height, out IntPtr pixels))
                {
                    return;
                }
                Canvas canvas = new Canvas(pixels, width, height);
                ShowFirstFrame(canvas);
                FrameLoop(canvas);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NativeOverlay.Run", e);
            }
            finally
            {
                ReleaseWindow();
                finished = true;
            }
        }

        /// <summary>Registers the window class and creates the hidden window over the game's client area.</summary>
        private bool CreateWindow(int width, int height)
        {
            POINT origin = default;
            ClientToScreen(game, ref origin);
            windowClass = "GravitasToolkitLoading" + processId + "_" + Environment.TickCount;
            module = GetModuleHandle(null);
            wndProc = WindowProc;
            WNDCLASSEX classInfo = new WNDCLASSEX
            {
                cbSize = Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(wndProc),
                hInstance = module,
                lpszClassName = windowClass, // no class cursor: WM_SETCURSOR chooses
            };
            if (RegisterClassEx(ref classInfo) == 0)
            {
                return false;
            }
            registered = true;

            hwnd = CreateWindowEx(WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST, windowClass, "", WS_POPUP,
                origin.X, origin.Y, width, height, IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }
            SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
            return true;
        }

        /// <summary>The 32-bit top-down bitmap the canvas draws into, selected into a memory DC for BitBlt.</summary>
        private bool CreateBackBuffer(int width, int height, out IntPtr pixels)
        {
            windowDc = GetDC(hwnd);
            memoryDc = CreateCompatibleDC(windowDc);
            BITMAPINFOHEADER header = new BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // top-down
                biPlanes = 1,
                biBitCount = 32,
            };
            bitmap = CreateDIBSection(memoryDc, ref header, 0, out pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || pixels == IntPtr.Zero)
            {
                return false;
            }
            oldBitmap = SelectObject(memoryDc, bitmap);
            return true;
        }

        private void ShowFirstFrame(Canvas canvas)
        {
            scene.Begin(canvas);
            canvas.ClearDirty();
            repaintAll = true;
            visible = ForegroundIsOurs();
            if (visible)
            {
                ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            }
            shown = true;
        }

        /// <summary>Pumps messages, draws and presents one frame every <see cref="FrameMs"/> until the fade-out ends.</summary>
        private void FrameLoop(Canvas canvas)
        {
            Stopwatch clock = Stopwatch.StartNew();
            long last = 0, closeStart = -1, nextForegroundCheck = ForegroundCheckMs;
            while (true)
            {
                PumpMessages();

                long now = clock.ElapsedMilliseconds;
                float dt = Math.Min(0.1f, (now - last) / 1000f);
                last = now;

                if ((closeRequested || now > MaxLifetimeMs) && closeStart < 0)
                {
                    closeStart = now;
                }
                if (closeStart >= 0 && FadeOutEnded(now - closeStart))
                {
                    break;
                }

                if (now >= nextForegroundCheck)
                {
                    nextForegroundCheck = now + ForegroundCheckMs;
                    FollowForeground();
                }

                scene.Frame(canvas, dt);
                Present(canvas);

                int spare = FrameMs - (int)(clock.ElapsedMilliseconds - now);
                Thread.Sleep(spare > 1 ? spare : 1);
            }
        }

        private static void PumpMessages()
        {
            // Bounded, so that a message that keeps coming back can never stall the frame loop.
            for (int i = 0; i < MaxMessagesPerFrame && PeekMessage(out MSG message, IntPtr.Zero, 0, 0, PM_REMOVE); i++)
            {
                DispatchMessage(ref message);
            }
        }

        /// <summary>Lowers the window's opacity for <paramref name="fade"/> ms into the fade-out; true once it is over.</summary>
        private bool FadeOutEnded(long fade)
        {
            if (fade >= FadeOutMs || !visible)
            {
                return true;
            }
            SetLayeredWindowAttributes(hwnd, 0, (byte)(255 - 255 * fade / FadeOutMs), LWA_ALPHA);
            return false;
        }

        /// <summary>Hides the window while another program is in the foreground, shows it again when the game is back.</summary>
        private void FollowForeground()
        {
            bool wanted = ForegroundIsOurs();
            if (wanted != visible)
            {
                visible = wanted;
                ShowWindow(hwnd, visible ? SW_SHOWNOACTIVATE : SW_HIDE);
                repaintAll = visible;
            }
        }

        /// <summary>Copies the canvas's dirty areas (all of it after a repaint request) to the window.</summary>
        private void Present(Canvas canvas)
        {
            if (visible)
            {
                if (repaintAll)
                {
                    repaintAll = false;
                    canvas.MarkAllDirty();
                }
                for (int i = 0; i < canvas.DirtyCount; i++)
                {
                    Canvas.DirtyRect rect = canvas.GetDirty(i);
                    BitBlt(windowDc, rect.X0, rect.Y0, rect.X1 - rect.X0, rect.Y1 - rect.Y0,
                        memoryDc, rect.X0, rect.Y0, SRCCOPY);
                }
            }
            canvas.ClearDirty();
        }

        private void ReleaseWindow()
        {
            // Only ever a warning: a leaked GDI handle is harmless next to an exception on this thread.
            try
            {
                if (oldBitmap != IntPtr.Zero) SelectObject(memoryDc, oldBitmap);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
                if (windowDc != IntPtr.Zero) _ = ReleaseDC(hwnd, windowDc);
                if (hwnd != IntPtr.Zero) DestroyWindow(hwnd);
                if (registered) UnregisterClass(windowClass, module);
                if (ownArrow) DestroyCursor(arrowCursor);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NativeOverlay.Cleanup", e);
            }
        }

        /// <summary>
        /// Window coordinates must mean the same on both threads. A new thread starts with the process's
        /// default DPI awareness, which need not be what the game's window was created with.
        /// </summary>
        private void MatchGameDpiAwareness()
        {
            try
            {
                IntPtr context = GetWindowDpiAwarenessContext(game);
                if (context != IntPtr.Zero)
                {
                    SetThreadDpiAwarenessContext(context);
                }
            }
            catch (Exception)
            {
                // Before Windows 10 1607 there is only the process-wide setting, which both threads share.
            }
        }

        /// <summary>A copy of whatever cursor the game shows now, so the cursor does not change over the window.</summary>
        private void CreateCursor()
        {
            CURSORINFO info = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
            if (GetCursorInfo(ref info) && info.hCursor != IntPtr.Zero)
            {
                // A copy: the game may destroy its own while it loads.
                arrowCursor = CopyImage(info.hCursor, IMAGE_CURSOR, 0, 0, 0);
                ownArrow = arrowCursor != IntPtr.Zero;
            }
            if (!ownArrow)
            {
                arrowCursor = LoadCursor(IntPtr.Zero, (IntPtr)IDC_ARROW);
            }
        }

        /// <summary>
        /// Whether the game (or Windows' stand-in for it while it does not respond) is the foreground
        /// window. When the player switches to another program, a top-most window must not stay over it.
        /// </summary>
        private bool ForegroundIsOurs()
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || foreground == lastForeground)
            {
                return foregroundOurs && !IsIconic(game); // between two windows: keep the last answer
            }
            lastForeground = foreground;
            _ = GetWindowThreadProcessId(foreground, out uint owner);
            if (owner == processId)
            {
                foregroundOurs = true;
            }
            else
            {
                className.Length = 0;
                _ = GetClassName(foreground, className, className.Capacity);
                foregroundOurs = className.Length == 5 && className.ToString() == "Ghost";
            }
            return foregroundOurs && !IsIconic(game);
        }

        private IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                switch (message)
                {
                    case WM_MOUSEACTIVATE:
                        return (IntPtr)MA_NOACTIVATE; // a click must not take focus from the game
                    case WM_ERASEBKGND:
                        return (IntPtr)1;
                    case WM_PAINT:
                        // BeginPaint, not ValidateRect: for a hidden layered window only BeginPaint stops
                        // WM_PAINT from being sent again at once, forever.
                        BeginPaint(hwnd, out PAINTSTRUCT paint);
                        EndPaint(hwnd, ref paint);
                        repaintAll = true;
                        return IntPtr.Zero;
                    case WM_SETCURSOR:
                        if (((long)lParam & 0xFFFF) == HTCLIENT)
                        {
                            SetCursor(arrowCursor);
                            return (IntPtr)1;
                        }
                        break;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NativeOverlay.WindowProc", e);
            }
            return DefWindowProc(hwnd, message, wParam, lParam);
        }

        #region Win32

        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int LWA_ALPHA = 0x2;
        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;
        private const int PM_REMOVE = 1;
        private const int SRCCOPY = 0x00CC0020;
        private const int IDC_ARROW = 32512;
        private const uint IMAGE_CURSOR = 2;
        private const int MA_NOACTIVATE = 3;
        private const int HTCLIENT = 1;
        private const uint WM_PAINT = 0x000F;
        private const uint WM_ERASEBKGND = 0x0014;
        private const uint WM_SETCURSOR = 0x0020;
        private const uint WM_MOUSEACTIVATE = 0x0021;

        private delegate IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        private delegate bool EnumThreadWndProc(IntPtr hwnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam, lParam;
            public uint time;
            public POINT pt;
            public uint lPrivate;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public int cbSize;
            public int style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            public string lpszMenuName, lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct PAINTSTRUCT
        {
            public IntPtr hdc;
            public int fErase;
            public RECT rcPaint;
            public int fRestore, fIncUpdate;
            public fixed byte rgbReserved[32];
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CURSORINFO
        {
            public int cbSize, flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX windowClass);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool UnregisterClass(string className, IntPtr instance);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, int style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PeekMessage(out MSG message, IntPtr hwnd, uint min, uint max, int remove);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DispatchMessage(ref MSG message);
        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint colorKey, byte alpha, int flags);
        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);
        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT paint);
        [DllImport("user32.dll")]
        private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT paint);
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("user32.dll")]
        private static extern IntPtr LoadCursor(IntPtr instance, IntPtr name);
        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr cursor);
        [DllImport("user32.dll")]
        private static extern bool GetCursorInfo(ref CURSORINFO info);
        [DllImport("user32.dll")]
        private static extern IntPtr CopyImage(IntPtr image, uint type, int width, int height, uint flags);
        [DllImport("user32.dll")]
        private static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(uint threadId, EnumThreadWndProc callback, IntPtr lParam);
        // CA1838 is about speed: this runs when the foreground window changes, with one StringBuilder reused, and
        // changing the marshalling of this thread's only text call cannot be checked outside the original player.
#pragma warning disable CA1838
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int maxCount);
#pragma warning restore CA1838
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dc, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, int rop);

        #endregion
    }
}
