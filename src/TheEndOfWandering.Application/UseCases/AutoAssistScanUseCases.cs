using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Application.UseCases;

public sealed record AutoAssistSettings(
    double ChangeThreshold = FrameChangeRules.DefaultChangeThreshold,
    int StableSamples = FrameChangeRules.DefaultStableSamples)
{
    public void Validate()
    {
        FrameChangeRules.ValidateThreshold(ChangeThreshold);
        FrameChangeRules.ValidateStableSamples(StableSamples);
    }
}

public enum AutoAssistDecision
{
    WaitingForStableScreen,
    AlreadyProcessed,
    ReadyToProcess,
    CaptureFailed,
    Processed
}

public sealed record AutoAssistPollResult(
    AutoAssistDecision Decision,
    string Message,
    ScanResult? Scan = null);

/// <summary>
/// Tracks recent frame signatures so a captured screen is only OCR-processed
/// once it stopped changing and differs from the last processed screen.
/// </summary>
public sealed class AutoAssistScanSession
{
    private readonly Queue<FrameSignature> _recent = new();
    private FrameSignature? _previous;
    private FrameSignature? _lastProcessed;

    public AutoAssistScanSession(AutoAssistSettings? settings = null)
    {
        Settings = settings ?? new AutoAssistSettings();
        Settings.Validate();
    }

    public AutoAssistSettings Settings { get; }
    public int RecentSampleCount => _recent.Count;
    public bool HasProcessedScreen => _lastProcessed is not null;

    public AutoAssistDecision Evaluate(FrameSignature signature)
    {
        FrameChangeRules.Validate(signature);

        var stable = _previous is not null &&
            FrameChangeRules.Difference(_previous, signature) <= Settings.ChangeThreshold;
        _previous = signature;

        if (stable)
        {
            _recent.Enqueue(signature);
            while (_recent.Count > Settings.StableSamples)
                _recent.Dequeue();
        }
        else
        {
            _recent.Clear();
            _recent.Enqueue(signature);
        }

        if (_recent.Count < Settings.StableSamples)
            return AutoAssistDecision.WaitingForStableScreen;
        if (!FrameChangeRules.IsNewScreen(signature, _lastProcessed, Settings.ChangeThreshold))
            return AutoAssistDecision.AlreadyProcessed;
        return AutoAssistDecision.ReadyToProcess;
    }

    public void MarkProcessed(FrameSignature signature)
    {
        FrameChangeRules.Validate(signature);
        _lastProcessed = signature;
    }

    public void Reset()
    {
        _recent.Clear();
        _previous = null;
        _lastProcessed = null;
    }
}

/// <summary>
/// One auto-assist poll: capture the game window, decide from the frame
/// signature, and run OCR only for a stable, not-yet-processed screen.
/// </summary>
public sealed class AutoAssistScanUseCases
{
    private readonly IScreenCapture _capture;
    private readonly ScanUseCases _scanUseCases;

    public AutoAssistScanUseCases(IScreenCapture capture, ScanUseCases scanUseCases)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _scanUseCases = scanUseCases ?? throw new ArgumentNullException(nameof(scanUseCases));
    }

    public async Task<AutoAssistPollResult> PollAsync(
        AutoAssistScanSession session,
        ScanScreenType screenType,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();

        var capture = _capture.CaptureGameWindow();
        if (!capture.Success)
            return new AutoAssistPollResult(
                AutoAssistDecision.CaptureFailed,
                capture.FailureReason ?? "화면을 캡처하지 못했습니다.");

        var frame = capture.Frame!;
        if (frame.Signature is null)
            return new AutoAssistPollResult(
                AutoAssistDecision.CaptureFailed,
                "화면 변화 감지를 위한 프레임 정보를 받지 못했습니다.");

        var decision = session.Evaluate(frame.Signature);
        if (decision != AutoAssistDecision.ReadyToProcess)
        {
            return new AutoAssistPollResult(decision, decision switch
            {
                AutoAssistDecision.WaitingForStableScreen => "화면이 안정될 때까지 기다리는 중입니다.",
                AutoAssistDecision.AlreadyProcessed => "이미 처리한 화면입니다. 화면이 바뀌면 다시 인식합니다.",
                _ => "자동 보조 상태를 확인했습니다."
            });
        }

        var scan = await _scanUseCases.ScanImageAsync(screenType, frame, cancellationToken);
        // Mark processed even on failure so an unreadable screen is not OCR-retried forever.
        session.MarkProcessed(frame.Signature);
        return new AutoAssistPollResult(
            AutoAssistDecision.Processed,
            scan.Success
                ? $"자동 인식 완료 · {scan.Fields.Count}개 후보"
                : scan.FailureReason ?? "자동 인식에 실패했습니다.",
            scan);
    }
}
