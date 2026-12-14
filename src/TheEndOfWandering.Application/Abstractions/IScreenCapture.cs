namespace TheEndOfWandering.Application.Abstractions;

/// <summary>캡처된 프레임. 플랫폼 독립성을 위해 PNG 바이트로 전달한다.</summary>
public sealed record CapturedFrame(byte[] PngBytes, int Width, int Height, DateTimeOffset CapturedAt);

public sealed record ScreenCaptureResult(CapturedFrame? Frame, string? FailureReason)
{
    public bool Success => Frame is not null;
}

/// <summary>읽기 전용 화면 캡처. 게임 프로세스 메모리나 입력은 건드리지 않는다.</summary>
public interface IScreenCapture
{
    ScreenCaptureResult CaptureGameWindow();
}
