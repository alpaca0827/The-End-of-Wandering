using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IOcrProvider
{
    bool IsAvailable { get; }
    string? UnavailableReason { get; }

    /// <summary>PNG 이미지에서 줄 단위 텍스트 블록을 읽는다. 좌표는 원본 이미지 픽셀 기준.</summary>
    Task<IReadOnlyList<OcrTextBlock>> RecognizeAsync(byte[] pngBytes, CancellationToken cancellationToken);
}
