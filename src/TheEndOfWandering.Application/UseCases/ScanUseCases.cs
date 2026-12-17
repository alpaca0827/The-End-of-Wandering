using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Application.UseCases;

public sealed record ScanFieldResult(ScanFieldCandidate Candidate, string? StatKey);

public sealed record ScanResult(
    bool Success,
    string? FailureReason,
    CapturedFrame? Frame,
    IReadOnlyList<OcrTextBlock> TextBlocks,
    IReadOnlyList<ScanFieldResult> Fields)
{
    public static ScanResult Fail(string reason, CapturedFrame? frame = null) =>
        new(false, reason, frame, Array.Empty<OcrTextBlock>(), Array.Empty<ScanFieldResult>());
}

/// <summary>캡처 → OCR → 라벨/값 파싱 → 스탯 키 매핑. 결과는 검토 대상이며 여기서 저장하지 않는다.</summary>
public sealed class ScanUseCases
{
    private readonly IScreenCapture _capture;
    private readonly IOcrProvider _ocr;
    private readonly IScanFieldParser _parser;

    public ScanUseCases(IScreenCapture capture, IOcrProvider ocr, IScanFieldParser parser)
    {
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _ocr = ocr ?? throw new ArgumentNullException(nameof(ocr));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    }

    public async Task<ScanResult> ScanGameWindowAsync(ScanScreenType screenType, CancellationToken cancellationToken)
    {
        ValidateScreenType(screenType);
        cancellationToken.ThrowIfCancellationRequested();
        var capture = _capture.CaptureGameWindow();
        if (!capture.Success)
            return ScanResult.Fail(capture.FailureReason ?? "화면을 캡처하지 못했습니다.");
        return await ScanImageAsync(screenType, capture.Frame!, cancellationToken);
    }

    public async Task<ScanResult> ScanImageAsync(ScanScreenType screenType, CapturedFrame frame, CancellationToken cancellationToken)
    {
        ValidateScreenType(screenType);
        ArgumentNullException.ThrowIfNull(frame);
        cancellationToken.ThrowIfCancellationRequested();
        if (frame.PngBytes is null || frame.PngBytes.Length == 0)
            return ScanResult.Fail("캡처 이미지 데이터가 비어 있습니다.", frame);
        if (frame.Width <= 0 || frame.Height <= 0)
            return ScanResult.Fail("캡처 이미지 크기가 올바르지 않습니다.", frame);
        if (!_ocr.IsAvailable)
            return ScanResult.Fail(_ocr.UnavailableReason ?? "OCR 엔진을 사용할 수 없습니다.", frame);

        var blocks = await _ocr.RecognizeAsync(frame.PngBytes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var fields = _parser.Parse(screenType, blocks)
            .Select(c => new ScanFieldResult(c, OcrStatLabelRules.TryMapStatKey(c.FieldKey, c.Unit)))
            .ToArray();
        return fields.Length == 0
            ? new ScanResult(false, "인식된 스탯이 없습니다. 게임 화면과 화면 유형을 확인해주세요.", frame, blocks, fields)
            : new ScanResult(true, null, frame, blocks, fields);
    }

    private static void ValidateScreenType(ScanScreenType screenType)
    {
        if (screenType == ScanScreenType.Unknown || !Enum.IsDefined(screenType))
            throw new ArgumentOutOfRangeException(nameof(screenType), screenType, "지원하지 않는 스캔 화면 유형입니다.");
    }
}
