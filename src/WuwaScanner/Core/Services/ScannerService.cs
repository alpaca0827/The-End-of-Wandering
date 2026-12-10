using System.Drawing;
using WuwaScanner.Capture;
using WuwaScanner.Core;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Models;
using WuwaScanner.Core.Services;
using WuwaScanner.Data;
using WuwaScanner.Ocr;

namespace WuwaScanner.Core.Services;

public sealed class ScanResult : IDisposable
{
    public required ScanAnalysis Analysis { get; init; }
    public required Bitmap Screenshot { get; init; }
    public Bitmap? Portrait { get; init; }
    public string Mode { get; set; } = "manual";
    public DateTime CapturedAt { get; init; } = DateTime.Now;

    public bool CanSave => Analysis.HasUsableData && !string.IsNullOrWhiteSpace(Analysis.Name);

    public void Dispose()
    {
        Portrait?.Dispose();
        Screenshot.Dispose();
    }
}

public enum AutoScanState
{
    Stopped,
    Watching,
    Paused
}

public sealed record AutoScanProgress(
    AutoScanState State,
    int Detected,
    int Success,
    int Failed,
    string? CurrentName,
    DateTime? LastSavedAt,
    string Message)
{
    public static AutoScanProgress Idle { get; } = new(AutoScanState.Stopped, 0, 0, 0, null, null, "대기 중");
}

public sealed record AutoScanUpdate(
    ScanAnalysis Analysis,
    ScanSaveResult? Saved,
    string? Error,
    AutoScanProgress Progress);

/// <summary>
/// Owns the monitor, OCR and save pipeline. Scan results are saved immediately and in a transaction;
/// an auto-scan failure never touches an existing resonator row.
/// </summary>
public sealed class ScannerService : IDisposable
{
    private readonly AppPaths _paths;
    private readonly SettingsService _settingsService;
    private readonly ResonatorRepository _repository;
    private readonly ImageStorage _images;
    private readonly RosterService _roster;
    private readonly IOcrEngine _ocr;
    private readonly GameProcessService _games = new();
    private readonly SemaphoreSlim _analysisLock = new(1, 1);
    private FrameMonitor? _monitor;
    private AutoScanState _autoState = AutoScanState.Stopped;
    private CancellationTokenSource? _autoCts;
    private Task? _autoTask;
    private readonly HashSet<string> _detectedNames = new(StringComparer.OrdinalIgnoreCase);
    private int _successCount;
    private int _failureCount;
    private string? _currentName;
    private DateTime? _lastSavedAt;
    private string _progressMessage = "대기 중";
    private FrameSignature? _lastProcessed;
    private FrameSignature? _candidate;
    private int _stableCount;
    private readonly object _autoSync = new();

    public ScannerService(AppPaths paths, SettingsService settingsService, ResonatorRepository repository,
        ImageStorage images, RosterService roster, IOcrEngine ocr)
    {
        _paths = paths;
        _settingsService = settingsService;
        _repository = repository;
        _images = images;
        _roster = roster;
        _ocr = ocr;
    }

    public event Action<AutoScanUpdate>? AutoScanUpdated;
    public event Action<AutoScanProgress>? ProgressChanged;

    public IOcrEngine Ocr => _ocr;
    public bool IsAutoRunning => _autoState is AutoScanState.Watching or AutoScanState.Paused;

    public GameStatus GetGameStatus() => _games.Detect(_settingsService.Current);

    /// <summary>Brings the game window forward so the user can open the character screen themselves.</summary>
    public bool ActivateGameWindow()
    {
        var status = GetGameStatus();
        return status.Window is not null && _games.ActivateWindow(status.Window);
    }

    /// <summary>Applies changed capture settings to the running monitor without restarting it.</summary>
    public void ApplySettings() => _monitor?.UpdateSettings(_settingsService.Current);

    public void StartMonitoring()
    {
        if (_monitor is not null) return;
        _monitor = new FrameMonitor(_settingsService.Current);
        _monitor.Start();
    }

    public void StopMonitoring()
    {
        if (_autoState != AutoScanState.Stopped) StopAutoScan();
        _monitor?.Dispose();
        _monitor = null;
    }

    public FrameMonitorSnapshot? GetLatestFrame() => _monitor?.TakeLatest();

    /// <summary>Uses a fresh live capture when possible, otherwise the latest frame captured while the game was foreground.</summary>
    public (Bitmap? Image, DateTime CapturedAt, string? Error) CaptureCurrent()
    {
        var status = _games.Detect(_settingsService.Current);
        if (!status.IsRunning)
        {
            return (null, DateTime.MinValue, status.Message);
        }

        StartMonitoring();
        var latest = _monitor?.TakeLatest();
        if (latest is not null && status.State == GameConnectionState.RunningForeground &&
            DateTime.Now - latest.CapturedAt < TimeSpan.FromSeconds(3))
        {
            return (latest.Image, latest.CapturedAt, null);
        }

        if (status.State == GameConnectionState.RunningForeground && status.Window is not null)
        {
            var image = _games.CaptureClient(status.Window);
            if (image is not null)
            {
                latest?.Image.Dispose();
                return (image, DateTime.Now, null);
            }
        }

        if (latest is not null && DateTime.Now - latest.CapturedAt < TimeSpan.FromSeconds(20))
        {
            return (latest.Image, latest.CapturedAt, null);
        }

        latest?.Image.Dispose();
        return (null, DateTime.MinValue,
            status.State == GameConnectionState.RunningBackground
                ? "게임 창이 앞에 있을 때 캡처한 화면이 없습니다. 게임 화면을 한 번 열어주세요."
                : status.Message);
    }

    public async Task<ScanResult?> AnalyzeCurrentAsync(CancellationToken cancellationToken)
    {
        var (image, capturedAt, error) = CaptureCurrent();
        if (image is null)
        {
            AppLog.Warn($"수동 스캔 캡처 실패: {error}");
            return null;
        }

        try
        {
            var analyzer = CreateAnalyzer();
            await _analysisLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            ScanAnalysis analysis;
            try
            {
                analysis = await analyzer.AnalyzeAsync(image, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _analysisLock.Release();
            }

            analysis.CapturedAt = capturedAt;
            var settings = _settingsService.Current;
            var portrait = PortraitExtractor.Extract(image, settings.PortraitX, settings.PortraitY,
                settings.PortraitWidth, settings.PortraitHeight);
            return new ScanResult
            {
                Analysis = analysis,
                Screenshot = image,
                Portrait = portrait,
                CapturedAt = capturedAt,
                Mode = "manual"
            };
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    public async Task<ScanResult> AnalyzeBitmapAsync(Bitmap image, CancellationToken cancellationToken)
    {
        var owned = (Bitmap)image.Clone();
        try
        {
            var analyzer = CreateAnalyzer();
            await _analysisLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            ScanAnalysis analysis;
            try
            {
                analysis = await analyzer.AnalyzeAsync(owned, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _analysisLock.Release();
            }

            var settings = _settingsService.Current;
            var portrait = PortraitExtractor.Extract(owned, settings.PortraitX, settings.PortraitY,
                settings.PortraitWidth, settings.PortraitHeight);
            return new ScanResult
            {
                Analysis = analysis,
                Screenshot = owned,
                Portrait = portrait,
                CapturedAt = DateTime.Now
            };
        }
        catch
        {
            owned.Dispose();
            throw;
        }
    }

    public async Task<ScanSaveResult> SaveResultAsync(ScanResult result, string mode, CancellationToken cancellationToken = default)
    {
        if (!result.CanSave)
        {
            throw new InvalidOperationException(result.Analysis.FailureReason ??
                                                "저장할 수 있는 스캔 결과가 아닙니다. 이름과 능력치를 확인해주세요.");
        }

        await Task.Yield();
        var key = TextUtil.NameKey(result.Analysis.Name);
        var existing = _repository.GetByKey(key);
        var settings = _settingsService.Current;
        string? portraitPath = null;
        string? screenshotPath = null;

        try
        {
            if (result.Portrait is not null)
            {
                portraitPath = _images.SavePortrait(result.Portrait, key);
            }

            if (settings.SaveScreenshots)
            {
                screenshotPath = _images.SaveScreenshot(result.Screenshot, key);
            }

            var saved = _repository.SaveScan(result.Analysis, portraitPath, screenshotPath, mode, result.Analysis.RawText);
            if (existing?.PortraitPath is not null && !string.IsNullOrWhiteSpace(portraitPath) &&
                !string.Equals(existing.PortraitPath, portraitPath, StringComparison.OrdinalIgnoreCase))
            {
                _images.DeleteStoredFile(existing.PortraitPath);
            }

            if (settings.SaveScreenshots)
            {
                _images.CleanupOldScreenshots(settings.ScreenshotRetentionDays);
            }

            return saved;
        }
        catch
        {
            _images.DeleteStoredFile(portraitPath);
            _images.DeleteStoredFile(screenshotPath);
            throw;
        }
    }

    public void RecordFailure(ScanAnalysis analysis, string mode, Bitmap? screenshot = null)
    {
        string? screenshotPath = null;
        var settings = _settingsService.Current;
        if (settings.SaveScreenshots && screenshot is not null)
        {
            try
            {
                var key = TextUtil.NameKey(analysis.Name);
                screenshotPath = _images.SaveScreenshot(screenshot, string.IsNullOrWhiteSpace(key) ? "unknown" : key);
                _images.CleanupOldScreenshots(settings.ScreenshotRetentionDays);
            }
            catch (Exception ex)
            {
                AppLog.Warn("실패 스크린샷을 저장하지 못했습니다: " + ex.Message);
            }
        }

        _repository.RecordFailure(analysis.Name, mode,
            analysis.FailureReason ?? "알 수 없는 인식 오류",
            analysis.Stats.Count, analysis.Confidence, screenshotPath, analysis.RawText, null);
    }

    private ResonatorAnalyzer CreateAnalyzer() => new(_ocr, new ResonatorParser(_roster), _settingsService.Current.Clone());

    public void StartAutoScan()
    {
        if (_autoState != AutoScanState.Stopped) return;
        StartMonitoring();
        lock (_autoSync)
        {
            _autoState = AutoScanState.Watching;
            _progressMessage = "게임 화면에서 공명자 정보를 기다리는 중입니다.";
            _lastProcessed = null;
            _candidate = null;
            _stableCount = 0;
            _autoCts = new CancellationTokenSource();
            _autoTask = Task.Run(() => AutoLoopAsync(_autoCts.Token));
        }

        AppLog.Info("자동 보조 수집을 시작했습니다.");
        RaiseProgress();
    }

    public void PauseAutoScan()
    {
        lock (_autoSync)
        {
            if (_autoState != AutoScanState.Watching) return;
            _autoState = AutoScanState.Paused;
            _progressMessage = "일시 일시정지되었습니다.";
        }

        AppLog.Info("자동 보조 수집을 일시정지했습니다.");
        RaiseProgress();
    }

    public void ResumeAutoScan()
    {
        lock (_autoSync)
        {
            if (_autoState != AutoScanState.Paused) return;
            _autoState = AutoScanState.Watching;
            _progressMessage = "화면 변화를 감지하는 중입니다.";
        }

        AppLog.Info("자동 보조 수집을 재개했습니다.");
        RaiseProgress();
    }

    public void StopAutoScan()
    {
        CancellationTokenSource? cts;
        Task? task;
        lock (_autoSync)
        {
            _autoState = AutoScanState.Stopped;
            _progressMessage = "자동 수집이 중지되었습니다.";
            cts = _autoCts;
            task = _autoTask;
            _autoCts = null;
            _autoTask = null;
        }

        try
        {
            cts?.Cancel();
            task?.Wait(2000);
        }
        catch
        {
            // Ignore shutdown races.
        }
        finally
        {
            cts?.Dispose();
        }

        AppLog.Info("자동 보조 수집을 중지했습니다.");
        RaiseProgress();
    }

    /// <summary>Clears the processed fingerprint so the current screen can be read again.</summary>
    public void AllowRetryCurrentScreen()
    {
        lock (_autoSync)
        {
            _lastProcessed = null;
            _candidate = null;
            _stableCount = 0;
            _progressMessage = "현재 화면을 다시 인식합니다.";
        }
    }

    private async Task AutoLoopAsync(CancellationToken cancellationToken)
    {
        var settings = _settingsService.Current.Clone();
        while (!cancellationToken.IsCancellationRequested)
        {
            AutoScanState state;
            lock (_autoSync) state = _autoState;
            if (state == AutoScanState.Stopped) break;

            try
            {
                if (state == AutoScanState.Watching)
                {
                    await AutoTickAsync(settings, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                AppLog.Exception("자동 수집 루프 오류", ex);
                lock (_autoSync) _progressMessage = "자동 수집 중 오류가 발생했습니다. 로그를 확인해주세요.";
                RaiseProgress();
            }

            try
            {
                await Task.Delay(Math.Clamp(settings.CaptureIntervalMs, 250, 5000), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task AutoTickAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var latest = _monitor?.TakeLatest();
        if (latest is null)
        {
            return;
        }

        try
        {
            if (DateTime.Now - latest.CapturedAt > TimeSpan.FromMilliseconds(Math.Max(2500, settings.CaptureIntervalMs * 4)))
            {
                return;
            }

            bool isNewScreen;
            lock (_autoSync)
            {
                if (_candidate is null)
                {
                    _candidate = latest.Signature;
                    _stableCount = 0;
                    return;
                }

                var difference = latest.Signature.Difference(_candidate);
                if (difference <= settings.ChangeThreshold)
                {
                    _stableCount++;
                }
                else
                {
                    _candidate = latest.Signature;
                    _stableCount = 0;
                    return;
                }

                if (_stableCount < Math.Max(1, settings.StableSamples)) return;
                isNewScreen = _lastProcessed is null || latest.Signature.Difference(_lastProcessed) > settings.ChangeThreshold;
                if (!isNewScreen) return;
                _lastProcessed = latest.Signature;
            }

            lock (_autoSync) _progressMessage = "화면을 인식하는 중입니다...";
            RaiseProgress();

            var analysis = await AnalyzeBitmapAsync(latest.Image, cancellationToken).ConfigureAwait(false);
            try
            {
                var nameKey = TextUtil.NameKey(analysis.Analysis.Name);
                lock (_autoSync)
                {
                    if (!string.IsNullOrWhiteSpace(nameKey)) _detectedNames.Add(nameKey);
                    _currentName = analysis.Analysis.Name;
                }

                if (!analysis.Analysis.IsResonatorScreen)
                {
                    if (analysis.Analysis.Stats.Count == 0)
                    {
                        lock (_autoSync)
                        {
                            _progressMessage = "공명자 정보 화면을 기다리는 중입니다.";
                        }

                        return;
                    }

                    RecordFailure(analysis.Analysis, "automatic", analysis.Screenshot);
                    lock (_autoSync)
                    {
                        _failureCount++;
                        _progressMessage = analysis.Analysis.FailureReason ?? "인식에 실패했습니다.";
                    }

                    RaiseUpdate(new AutoScanUpdate(analysis.Analysis, null,
                        analysis.Analysis.FailureReason ?? "인식 실패", SnapshotProgress()));
                    return;
                }

                if (!analysis.Analysis.HasUsableData)
                {
                    RecordFailure(analysis.Analysis, "automatic", analysis.Screenshot);
                    lock (_autoSync)
                    {
                        _failureCount++;
                        _progressMessage = "이름 또는 능력치가 부족해 저장하지 않았습니다.";
                    }

                    RaiseUpdate(new AutoScanUpdate(analysis.Analysis, null,
                        "이름 또는 능력치가 부족해 저장하지 않았습니다.", SnapshotProgress()));
                    return;
                }

                var minConfidence = Math.Clamp(settings.AutoSaveMinConfidence, 0, 1);
                if (!settings.AutoSaveEnabled)
                {
                    lock (_autoSync) _progressMessage = "자동 저장이 꺼져 있어 결과를 저장하지 않았습니다.";
                    RaiseUpdate(new AutoScanUpdate(analysis.Analysis, null, "자동 저장이 꺼져 있습니다.", SnapshotProgress()));
                    return;
                }

                if (analysis.Analysis.Confidence < minConfidence ||
                    analysis.Analysis.Stats.Count < Math.Max(1, settings.AutoSaveMinStats))
                {
                    RecordFailure(analysis.Analysis, "automatic", analysis.Screenshot);
                    lock (_autoSync)
                    {
                        _failureCount++;
                        _progressMessage = "신뢰도가 낮아 자동 저장하지 않았습니다. 수동 스캔으로 확인해주세요.";
                    }

                    RaiseUpdate(new AutoScanUpdate(analysis.Analysis, null,
                        "신뢰도가 낮아 자동 저장하지 않았습니다.", SnapshotProgress()));
                    return;
                }

                var saved = await SaveResultAsync(analysis, "automatic", cancellationToken).ConfigureAwait(false);
                lock (_autoSync)
                {
                    _successCount++;
                    _lastSavedAt = DateTime.Now;
                    _currentName = saved.Name;
                    _progressMessage = $"{saved.Name} 저장 완료";
                }

                RaiseUpdate(new AutoScanUpdate(analysis.Analysis, saved, null, SnapshotProgress()));
                AppLog.Info($"자동 수집 저장: {saved.Name}");
            }
            finally
            {
                analysis.Dispose();
            }
        }
        finally
        {
            latest.Image.Dispose();
        }
    }

    private AutoScanProgress SnapshotProgress()
    {
        lock (_autoSync)
        {
            return new AutoScanProgress(_autoState, _detectedNames.Count, _successCount, _failureCount,
                _currentName, _lastSavedAt, _progressMessage);
        }
    }

    private void RaiseProgress()
    {
        try
        {
            ProgressChanged?.Invoke(SnapshotProgress());
        }
        catch
        {
            // UI subscribers must not break scanning.
        }
    }

    private void RaiseUpdate(AutoScanUpdate update)
    {
        try
        {
            AutoScanUpdated?.Invoke(update);
        }
        catch
        {
            // UI subscribers must not break scanning.
        }

        RaiseProgress();
    }

    public void Dispose()
    {
        StopAutoScan();
        StopMonitoring();
        _analysisLock.Dispose();
    }
}
