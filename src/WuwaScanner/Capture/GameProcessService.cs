using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Services;

namespace WuwaScanner.Capture;

public enum GameConnectionState
{
    NotRunning,
    NoWindow,
    Minimized,
    RunningBackground,
    RunningForeground
}

public sealed record GameWindowInfo(
    IntPtr Handle,
    int ProcessId,
    string ProcessName,
    string Title,
    Rectangle WindowRect,
    Rectangle ClientRect,
    bool IsForeground,
    bool IsMinimized);

public sealed record GameStatus(GameConnectionState State, GameWindowInfo? Window, string Message)
{
    public bool IsRunning => State is GameConnectionState.RunningBackground or GameConnectionState.RunningForeground;
    public bool CanCapture => Window is not null && State is GameConnectionState.RunningForeground && !Window.IsMinimized;
}

/// <summary>
/// Read-only process/window discovery. Only window handles and screen pixels are used; no process
/// memory is read and nothing is injected into the game.
/// </summary>
public sealed class GameProcessService
{
    private const int DwmwaExtendedFrameBounds = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int command);

    public GameStatus Detect(AppSettings settings)
    {
        try
        {
            var names = settings.GetProcessNames();
            var candidates = new List<(Process Process, string Name)>();
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    var processName = process.ProcessName;
                    if (names.Any(n => processName.Contains(n, StringComparison.OrdinalIgnoreCase)))
                    {
                        candidates.Add((process, processName));
                    }
                }
                catch
                {
                    // Processes can exit between enumeration and property access.
                }
            }

            if (candidates.Count == 0)
            {
                return new GameStatus(GameConnectionState.NotRunning, null,
                    "명조가 실행 중이 아닙니다. 게임을 실행한 뒤 다시 확인해주세요.");
            }

            GameWindowInfo? best = null;
            foreach (var candidate in candidates)
            {
                var handle = FindBestWindow(candidate.Process.Id);
                if (handle == IntPtr.Zero) continue;
                var info = Describe(handle, candidate.Process.Id, candidate.Name);
                if (info is null) continue;
                if (best is null || info.ClientRect.Width * (long)info.ClientRect.Height >
                    best.ClientRect.Width * (long)best.ClientRect.Height)
                {
                    best = info;
                }
            }

            foreach (var candidate in candidates) candidate.Process.Dispose();

            if (best is null)
            {
                return new GameStatus(GameConnectionState.NoWindow, null,
                    "게임 프로세스는 찾았지만 캡처할 창을 찾지 못했습니다.");
            }

            if (best.IsMinimized)
            {
                return new GameStatus(GameConnectionState.Minimized, best,
                    "게임 창이 최소화되어 있습니다. 게임 창을 복원해주세요.");
            }

            return new GameStatus(
                best.IsForeground ? GameConnectionState.RunningForeground : GameConnectionState.RunningBackground,
                best,
                best.IsForeground
                    ? "명조가 실행 중이며 화면 캡처가 가능합니다."
                    : "명조가 실행 중입니다. 캡처하려면 게임 창을 앞으로 가져와주세요.");
        }
        catch (Exception ex)
        {
            AppLog.Exception("게임 프로세스를 확인하지 못했습니다.", ex);
            return new GameStatus(GameConnectionState.NotRunning, null,
                "게임 상태를 확인하는 중 오류가 발생했습니다. 로그를 확인해주세요.");
        }
    }

    private static IntPtr FindBestWindow(int processId)
    {
        IntPtr best = IntPtr.Zero;
        long bestArea = 0;
        EnumWindows((hWnd, _) =>
        {
            try
            {
                GetWindowThreadProcessId(hWnd, out var pid);
                if (pid != processId || !IsWindowVisible(hWnd)) return true;
                if (!GetWindowRect(hWnd, out var rect)) return true;
                var area = (long)Math.Max(0, rect.Width) * Math.Max(0, rect.Height);
                if (area <= bestArea) return true;
                bestArea = area;
                best = hWnd;
            }
            catch
            {
                // Continue enumerating.
            }

            return true;
        }, IntPtr.Zero);
        return best;
    }

    private static GameWindowInfo? Describe(IntPtr handle, int processId, string processName)
    {
        try
        {
            var title = new StringBuilder(512);
            GetWindowText(handle, title, title.Capacity);

            RECT windowRect;
            if (DwmGetWindowAttribute(handle, DwmwaExtendedFrameBounds, out var dwmRect, Marshal.SizeOf<RECT>()) == 0)
            {
                windowRect = dwmRect;
            }
            else if (!GetWindowRect(handle, out windowRect))
            {
                return null;
            }

            if (!GetClientRect(handle, out var clientRect)) return null;
            var origin = new POINT { X = 0, Y = 0 };
            if (!ClientToScreen(handle, ref origin)) return null;

            if (clientRect.Width <= 0 || clientRect.Height <= 0) return null;

            return new GameWindowInfo(
                handle,
                processId,
                processName,
                title.ToString(),
                Rectangle.FromLTRB(windowRect.Left, windowRect.Top, windowRect.Right, windowRect.Bottom),
                new Rectangle(origin.X, origin.Y, clientRect.Width, clientRect.Height),
                GetForegroundWindow() == handle,
                IsIconic(handle));
        }
        catch
        {
            return null;
        }
    }

    public Bitmap? CaptureClient(GameWindowInfo window)
    {
        try
        {
            if (window.IsMinimized || window.ClientRect.Width <= 0 || window.ClientRect.Height <= 0) return null;
            var bitmap = new Bitmap(window.ClientRect.Width, window.ClientRect.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(window.ClientRect.Location, Point.Empty, window.ClientRect.Size,
                CopyPixelOperation.SourceCopy);
            return bitmap;
        }
        catch (Exception ex)
        {
            AppLog.Exception("게임 화면을 캡처하지 못했습니다.", ex);
            return null;
        }
    }

    public bool ActivateWindow(GameWindowInfo window)
    {
        try
        {
            if (window.IsMinimized) ShowWindow(window.Handle, 9); // SW_RESTORE
            return SetForegroundWindow(window.Handle);
        }
        catch (Exception ex)
        {
            AppLog.Exception("게임 창을 활성화하지 못했습니다.", ex);
            return false;
        }
    }
}
