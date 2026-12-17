using Tesseract;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Infrastructure.Ocr;

/// <summary>
/// Tesseract 5 기반 OCR. 줄 단위로 텍스트/영역/신뢰도를 반환한다.
/// 작은 이미지는 확대 후 인식하고, 좌표는 원본 픽셀 기준으로 되돌린다.
/// </summary>
public sealed class TesseractOcrProvider : IOcrProvider, IDisposable
{
    private const int MinimumWidth = 1600;
    private readonly object _sync = new();
    private readonly TesseractEngine? _engine;

    public TesseractOcrProvider(string tessdataDirectory, string languages = "kor+eng")
    {
        try
        {
            if (!Directory.Exists(tessdataDirectory))
            {
                UnavailableReason = $"OCR 데이터 폴더를 찾지 못했습니다: {tessdataDirectory}";
                return;
            }

            var requested = languages.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var available = requested.Where(l => File.Exists(Path.Combine(tessdataDirectory, l + ".traineddata"))).ToArray();
            if (available.Length == 0)
            {
                UnavailableReason = $"OCR 언어 데이터가 없습니다: {string.Join(", ", requested.Select(r => r + ".traineddata"))}";
                return;
            }

            _engine = new TesseractEngine(tessdataDirectory, string.Join("+", available), EngineMode.LstmOnly);
            _engine.SetVariable("preserve_interword_spaces", "1");
        }
        catch (Exception ex)
        {
            UnavailableReason = $"OCR 엔진을 초기화하지 못했습니다(x64 빌드와 tessdata 확인): {ex.Message}";
            _engine = null;
        }
    }

    public bool IsAvailable => _engine is not null;
    public string? UnavailableReason { get; }

    public Task<IReadOnlyList<OcrTextBlock>> RecognizeAsync(byte[] pngBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pngBytes);
        return Task.Run<IReadOnlyList<OcrTextBlock>>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_engine is null)
                return Array.Empty<OcrTextBlock>();

            using var source = Pix.LoadFromMemory(pngBytes);
            var scale = source.Width < MinimumWidth ? (float)MinimumWidth / source.Width : 1f;
            using var gray = source.Depth == 32 ? source.ConvertRGBToGray() : source.Clone();
            using var prepared = scale > 1f ? gray.Scale(scale, scale) : gray.Clone();
            cancellationToken.ThrowIfCancellationRequested();

            lock (_sync)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var page = _engine.Process(prepared, PageSegMode.SparseText);
                return ReadLines(page, scale);
            }
        }, cancellationToken);
    }

    private static IReadOnlyList<OcrTextBlock> ReadLines(Page page, float scale)
    {
        var blocks = new List<OcrTextBlock>();
        using var iterator = page.GetIterator();
        iterator.Begin();
        do
        {
            var text = iterator.GetText(PageIteratorLevel.TextLine)?.Trim();
            if (string.IsNullOrEmpty(text))
                continue;

            TextBounds? bounds = null;
            if (iterator.TryGetBoundingBox(PageIteratorLevel.TextLine, out var rect))
            {
                bounds = new TextBounds(
                    (int)Math.Round(rect.X1 / scale), (int)Math.Round(rect.Y1 / scale),
                    (int)Math.Round(rect.Width / scale), (int)Math.Round(rect.Height / scale));
            }

            var confidence = iterator.GetConfidence(PageIteratorLevel.TextLine);
            blocks.Add(new OcrTextBlock
            {
                Text = text,
                Bounds = bounds,
                // Tesseract는 0~100 범위를 반환한다. 값이 없으면 임의 점수를 만들지 않는다.
                Confidence = float.IsFinite(confidence) && confidence >= 0 ? Math.Clamp(confidence / 100.0, 0, 1) : null
            });
        } while (iterator.Next(PageIteratorLevel.TextLine));

        return blocks;
    }

    public void Dispose()
    {
        lock (_sync)
            _engine?.Dispose();
    }
}
