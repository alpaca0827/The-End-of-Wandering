using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Wpf.Services;

/// <summary>
/// 게임 창 클라이언트 영역의 화면 픽셀만 복사한다. 프로세스 메모리 읽기, 주입, 입력 전송은 하지 않는다.
/// 다른 창이 게임을 가리면 잘못된 화면이 찍히므로 게임 창이 맨 앞에 있을 때만 캡처한다.
/// </summary>
public sealed class GameWindowScreenCapture : IScreenCapture
{
    public static readonly string[] DefaultProcessNames = { "Client-Win64-Shipping", "Wuthering Waves", "WutheringWaves" };
    private readonly string[] _processNames;

    public GameWindowScreenCapture(IEnumerable<string>? processNames = null) =>
        _processNames = (processNames ?? DefaultProcessNames).ToArray();

    public ScreenCaptureResult CaptureGameWindow()
    {
        var handle = FindGameWindow();
        if (handle == IntPtr.Zero)
            return new ScreenCaptureResult(null, "명조 게임 창을 찾지 못했습니다. 게임을 실행해주세요.");
        if (IsIconic(handle))
            return new ScreenCaptureResult(null, "게임 창이 최소화되어 있습니다.");
        if (GetForegroundWindow() != handle)
            return new ScreenCaptureResult(null, "게임 창이 맨 앞에 있지 않습니다. 게임 창을 활성화한 뒤 다시 시도해주세요.");
        if (!GetClientRect(handle, out var client) || client.Right <= 0 || client.Bottom <= 0)
            return new ScreenCaptureResult(null, "게임 창 크기를 확인하지 못했습니다.");
        var origin = new POINT();
        if (!ClientToScreen(handle, ref origin))
            return new ScreenCaptureResult(null, "게임 창 위치를 확인하지 못했습니다.");

        try
        {
            var (png, signature) = CaptureScreenRegion(origin.X, origin.Y, client.Right, client.Bottom);
            return new ScreenCaptureResult(
                new CapturedFrame(png, client.Right, client.Bottom, DateTimeOffset.Now, signature), null);
        }
        catch (Exception ex)
        {
            return new ScreenCaptureResult(null, $"화면 캡처 중 오류가 발생했습니다: {ex.Message}");
        }
    }

    private static (byte[] PngBytes, FrameSignature Signature) CaptureScreenRegion(int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "캡처 영역의 크기는 양수여야 합니다.");

        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
            throw new InvalidOperationException("화면 장치 컨텍스트를 가져오지 못했습니다.");

        var memoryDc = IntPtr.Zero;
        var bitmap = IntPtr.Zero;
        var previous = IntPtr.Zero;
        var bitmapSelected = false;
        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
                throw new InvalidOperationException("메모리 장치 컨텍스트를 만들지 못했습니다.");

            bitmap = CreateCompatibleBitmap(screenDc, width, height);
            if (bitmap == IntPtr.Zero)
                throw new InvalidOperationException("캡처 비트맵을 만들지 못했습니다.");

            previous = SelectObject(memoryDc, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1))
                throw new InvalidOperationException("캡처 비트맵을 선택하지 못했습니다.");
            bitmapSelected = true;

            if (!BitBlt(memoryDc, 0, 0, width, height, screenDc, x, y, SrcCopy | CaptureBlt))
                throw new InvalidOperationException("BitBlt 실패");

            var restored = SelectObject(memoryDc, previous);
            if (restored == IntPtr.Zero || restored == new IntPtr(-1))
                throw new InvalidOperationException("캡처 비트맵을 복원하지 못했습니다.");
            bitmapSelected = false;

            var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            var signature = CreateSignature(source);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            return (stream.ToArray(), signature);
        }
        finally
        {
            if (bitmapSelected)
                SelectObject(memoryDc, previous);
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
            if (memoryDc != IntPtr.Zero)
                DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>
    /// 16x16 grayscale average used only to detect screen changes. The full
    /// frame is still passed to OCR unchanged.
    /// </summary>
    private static FrameSignature CreateSignature(BitmapSource source)
    {
        const int target = 16;
        var gray = new FormatConvertedBitmap(source, PixelFormats.Gray8, null, 0);
        var scaled = new TransformedBitmap(gray, new ScaleTransform(
            (double)target / source.PixelWidth,
            (double)target / source.PixelHeight));
        var columns = scaled.PixelWidth;
        var rows = scaled.PixelHeight;
        var pixels = new byte[columns * rows];
        scaled.CopyPixels(pixels, columns, 0);
        return new FrameSignature(columns, rows, pixels);
    }

    private IntPtr FindGameWindow()
    {
        var pids = new HashSet<uint>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (_processNames.Any(n => process.ProcessName.Contains(n, StringComparison.OrdinalIgnoreCase)))
                        pids.Add((uint)process.Id);
                }
                catch
                {
                    // 열거 중 종료된 프로세스는 무시한다.
                }
            }
        }

        if (pids.Count == 0)
            return IntPtr.Zero;

        var best = IntPtr.Zero;
        long bestArea = 0;
        EnumWindows((hWnd, _) =>
        {
            GetWindowThreadProcessId(hWnd, out var pid);
            if (!pids.Contains(pid) || !IsWindowVisible(hWnd) || !GetClientRect(hWnd, out var rect))
                return true;
            var area = (long)rect.Right * rect.Bottom;
            if (area > bestArea)
            {
                bestArea = area;
                best = hWnd;
            }
            return true;
        }, IntPtr.Zero);
        return best;
    }

    private const int SrcCopy = 0x00CC0020;
    private const int CaptureBlt = 0x40000000;

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dest, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
}
