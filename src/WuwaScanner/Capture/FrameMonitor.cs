using System.Drawing;
using System.Drawing.Imaging;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Services;

namespace WuwaScanner.Capture;

/// <summary>Tiny grayscale fingerprint used to detect screen transitions and OCR only stable frames.</summary>
public sealed class FrameSignature
{
    public const int Width = 32;
    public const int Height = 18;

    private readonly byte[] _pixels;

    private FrameSignature(byte[] pixels)
    {
        _pixels = pixels;
    }

    public static FrameSignature FromBitmap(Bitmap bitmap)
    {
        var pixels = new byte[Width * Height];
        using var small = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(small))
        {
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            graphics.DrawImage(bitmap, new Rectangle(0, 0, Width, Height));
        }

        var data = small.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var buffer = new byte[data.Stride * Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var offset = y * data.Stride + x * 3;
                    var b = buffer[offset];
                    var g = buffer[offset + 1];
                    var r = buffer[offset + 2];
                    pixels[y * Width + x] = (byte)((r * 299 + g * 587 + b * 114) / 1000);
                }
            }
        }
        finally
        {
            small.UnlockBits(data);
        }

        return new FrameSignature(pixels);
    }

    public double Difference(FrameSignature other)
    {
        if (other._pixels.Length != _pixels.Length) return 255;
        var total = 0;
        for (var i = 0; i < _pixels.Length; i++) total += Math.Abs(_pixels[i] - other._pixels[i]);
        return (double)total / _pixels.Length;
    }

    public bool IsMostlyBlack(double threshold = 4.0)
    {
        var total = 0;
        foreach (var pixel in _pixels) total += pixel;
        return (double)total / _pixels.Length < threshold;
    }
}

public sealed class CapturedFrame : IDisposable
{
    public required Bitmap Image { get; init; }
    public required FrameSignature Signature { get; init; }
    public required DateTime CapturedAt { get; init; }

    public void Dispose() => Image.Dispose();
}

public sealed class FrameMonitorSnapshot
{
    public required Bitmap Image { get; init; }
    public required DateTime CapturedAt { get; init; }
    public required FrameSignature Signature { get; init; }
    public required bool IsGameForeground { get; init; }
}

/// <summary>
/// Polls the game client area while the game is foreground. Capturing only the foreground window
/// avoids ever storing another application's pixels in place of the game.
/// </summary>
public sealed class FrameMonitor : IDisposable
{
    private readonly GameProcessService _games = new();
    private readonly object _sync = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;
    private CapturedFrame? _latest;
    private AppSettings _settings;
    private GameStatus? _lastStatus;
    private DateTime _lastStatusLog = DateTime.MinValue;

    public FrameMonitor(AppSettings settings)
    {
        _settings = settings;
    }

    public event Action? Updated;

    public GameStatus? LastGameStatus
    {
        get { lock (_sync) return _lastStatus; }
    }

    public FrameMonitorSnapshot? TakeLatest()
    {
        lock (_sync)
        {
            if (_latest is null) return null;
            return new FrameMonitorSnapshot
            {
                Image = (Bitmap)_latest.Image.Clone(),
                CapturedAt = _latest.CapturedAt,
                Signature = _latest.Signature,
                IsGameForeground = _lastStatus?.State == GameConnectionState.RunningForeground
            };
        }
    }

    public DateTime? LatestCapturedAt
    {
        get { lock (_sync) return _latest?.CapturedAt; }
    }

    public void UpdateSettings(AppSettings settings)
    {
        lock (_sync) _settings = settings.Clone();
    }

    public void Start()
    {
        if (_loop is not null) return;
        _loop = Task.Run(() => LoopAsync(_cts.Token));
        AppLog.Info("게임 화면 모니터를 시작했습니다.");
    }

    public void Stop()
    {
        _cts.Cancel();
        try
        {
            _loop?.Wait(1500);
        }
        catch
        {
            // Ignore shutdown races.
        }

        _loop = null;
        AppLog.Info("게임 화면 모니터를 중지했습니다.");
    }

    private async Task LoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            AppSettings settings;
            lock (_sync) settings = _settings.Clone();

            try
            {
                var status = _games.Detect(settings);
                var previousStatus = LastGameStatus;
                lock (_sync) _lastStatus = status;

                if (status.State == GameConnectionState.RunningForeground && status.Window is not null)
                {
                    var bitmap = _games.CaptureClient(status.Window);
                    if (bitmap is not null)
                    {
                        var signature = FrameSignature.FromBitmap(bitmap);
                        if (signature.IsMostlyBlack())
                        {
                            if (DateTime.Now - _lastStatusLog > TimeSpan.FromSeconds(15))
                            {
                                _lastStatusLog = DateTime.Now;
                                AppLog.Warn("캡처 화면이 검게 나옵니다. 테두리 없는 창 모드인지 확인해주세요.");
                            }

                            bitmap.Dispose();
                        }
                        else
                        {
                            var frame = new CapturedFrame
                            {
                                Image = bitmap,
                                Signature = signature,
                                CapturedAt = DateTime.Now
                            };
                            lock (_sync)
                            {
                                var old = _latest;
                                _latest = frame;
                                old?.Dispose();
                            }
                        }
                    }
                }

                if (previousStatus?.State != status.State)
                {
                    AppLog.Info($"게임 상태: {status.State} - {status.Message}");
                    Updated?.Invoke();
                }
            }
            catch (Exception ex)
            {
                AppLog.Exception("화면 모니터 루프에서 오류가 발생했습니다.", ex);
            }

            try
            {
                await Task.Delay(Math.Clamp(settings.CaptureIntervalMs, 250, 5000), token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public void Dispose()
    {
        Stop();
        _cts.Dispose();
        lock (_sync)
        {
            _latest?.Dispose();
            _latest = null;
        }
    }
}
