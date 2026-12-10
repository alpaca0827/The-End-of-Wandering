using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Tesseract;
using WuwaScanner.Core.Logging;

namespace WuwaScanner.Ocr;

/// <summary>
/// Tesseract wrapper. Preprocessing stays here so the OCR engine can later be replaced by a
/// different implementation without touching the parser or the UI.
/// </summary>
public sealed class TesseractOcrEngine : IOcrEngine
{
    private readonly string _tessdataDirectory;
    private readonly object _sync = new();
    private TesseractEngine? _engine;
    private string _languages;
    private bool _initializationFailed;
    private string? _unavailableReason;

    public TesseractOcrEngine(string tessdataDirectory, string languages)
    {
        _tessdataDirectory = tessdataDirectory;
        _languages = languages;
        EnsureEngine();
    }

    public bool IsAvailable { get; private set; }
    public string? UnavailableReason => _unavailableReason;
    public string Languages => _languages;

    public void Configure(string languages)
    {
        if (string.Equals(languages, _languages, StringComparison.OrdinalIgnoreCase)) return;
        lock (_sync)
        {
            _engine?.Dispose();
            _engine = null;
            _languages = string.IsNullOrWhiteSpace(languages) ? "kor+eng" : languages;
            _initializationFailed = false;
            _unavailableReason = null;
        }

        EnsureEngine();
    }

    private void EnsureEngine()
    {
        lock (_sync)
        {
            if (_engine is not null || _initializationFailed) return;
            try
            {
                if (!Directory.Exists(_tessdataDirectory))
                {
                    _initializationFailed = true;
                    _unavailableReason = $"OCR 데이터 폴더를 찾지 못했습니다: {_tessdataDirectory}";
                    AppLog.Error(_unavailableReason);
                    return;
                }

                var available = new List<string>();
                var requested = _languages.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var language in requested)
                {
                    if (File.Exists(Path.Combine(_tessdataDirectory, language + ".traineddata")))
                    {
                        available.Add(language);
                    }
                }

                if (available.Count == 0)
                {
                    _initializationFailed = true;
                    _unavailableReason =
                        $"OCR 언어 데이터를 찾지 못했습니다. tessdata 폴더에 {string.Join(", ", requested.Select(r => r + ".traineddata"))} 파일이 필요합니다.";
                    AppLog.Error(_unavailableReason);
                    return;
                }

                var actualLanguages = string.Join("+", available);
                _engine = new TesseractEngine(_tessdataDirectory, actualLanguages, EngineMode.LstmOnly);
                TrySet("preserve_interword_spaces", "1");
                TrySet("user_defined_dpi", "96");
                TrySet("textord_tablefind_trim_length", "0");
                IsAvailable = true;
                _unavailableReason = null;
                AppLog.Info($"Tesseract OCR 엔진을 초기화했습니다. 언어={actualLanguages}");
            }
            catch (Exception ex)
            {
                _initializationFailed = true;
                _unavailableReason = "OCR 엔진을 초기화하지 못했습니다. tessdata 파일과 x64 빌드인지 확인해주세요.";
                IsAvailable = false;
                AppLog.Exception("Tesseract 초기화 실패", ex);
            }
        }
    }

    private void TrySet(string key, string value)
    {
        try
        {
            _engine?.SetVariable(key, value);
        }
        catch
        {
            // Optional tuning variables differ between Tesseract builds.
        }
    }

    public Task<OcrPage> ReadAsync(Bitmap source, bool binarize, CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureEngine();
            if (_engine is null)
            {
                return OcrPage.Empty;
            }

            Bitmap? prepared = null;
            try
            {
                prepared = ImagePreprocessor.Prepare(source, binarize, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                lock (_sync)
                {
                    if (_engine is null) return OcrPage.Empty;
                    using var pix = ToPix(prepared);
                    using var page = _engine.Process(pix, PageSegMode.Auto);
                    var result = BuildPage(page, prepared.Width, prepared.Height, binarize);
                    AppLog.Debug($"OCR 완료: 신뢰도 {result.Confidence:P0}, 줄 {result.Lines.Count}개, 이진화={binarize}");
                    return result;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLog.Exception("OCR 인식 중 오류가 발생했습니다.", ex);
                return OcrPage.Empty;
            }
            finally
            {
                prepared?.Dispose();
            }
        }, cancellationToken);
    }

    private static OcrPage BuildPage(Page page, int width, int height, bool binarized)
    {
        var lines = new List<OcrLine>();
        using var iterator = page.GetIterator();
        iterator.Begin();

        List<OcrWord>? words = null;
        var lineConfidenceSum = 0.0;
        var lineConfidenceCount = 0;

        void FlushLine()
        {
            if (words is null || words.Count == 0)
            {
                words = null;
                lineConfidenceSum = 0;
                lineConfidenceCount = 0;
                return;
            }

            var left = words.Min(w => w.Box.Left);
            var top = words.Min(w => w.Box.Top);
            var right = words.Max(w => w.Box.Right);
            var bottom = words.Max(w => w.Box.Bottom);
            lines.Add(new OcrLine
            {
                Text = string.Join(" ", words.Select(w => w.Text)),
                Box = Rectangle.FromLTRB(left, top, right, bottom),
                Confidence = lineConfidenceCount > 0 ? lineConfidenceSum / lineConfidenceCount : 0,
                Words = words
            });

            words = null;
            lineConfidenceSum = 0;
            lineConfidenceCount = 0;
        }

        // Next(Word) walks every word on the page; IsAtBeginningOf(TextLine) groups them back into lines.
        do
        {
            if (iterator.IsAtBeginningOf(PageIteratorLevel.TextLine))
            {
                FlushLine();
                words = new List<OcrWord>();
            }

            var text = iterator.GetText(PageIteratorLevel.Word);
            if (string.IsNullOrWhiteSpace(text)) continue;
            if (!iterator.TryGetBoundingBox(PageIteratorLevel.Word, out var rect)) continue;

            words ??= new List<OcrWord>();
            var confidence = SafeConfidence(iterator.GetConfidence(PageIteratorLevel.Word));
            words.Add(new OcrWord(text.Trim(), new Rectangle(rect.X1, rect.Y1, rect.X2 - rect.X1, rect.Y2 - rect.Y1), confidence));
            lineConfidenceSum += confidence;
            lineConfidenceCount++;
        } while (iterator.Next(PageIteratorLevel.Word));

        FlushLine();

        return new OcrPage
        {
            Text = page.GetText() ?? string.Empty,
            Confidence = SafeConfidence(page.GetMeanConfidence()),
            Lines = lines,
            ImageWidth = width,
            ImageHeight = height,
            Binarized = binarized
        };
    }

    private static double SafeConfidence(float value) =>
        float.IsNaN(value) || float.IsInfinity(value) ? 0 : Math.Clamp(value, 0, 1);

    /// <summary>Group Tesseract's netstandard build does not ship PixConverter, so encode via PNG.</summary>
    private static Pix ToPix(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        return Pix.LoadFromMemory(stream.ToArray());
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _engine?.Dispose();
            _engine = null;
        }
    }
}

public static class ImagePreprocessor
{
    /// <summary>
    /// Scales UI text into Tesseract's comfortable range, then either boosts contrast or isolates
    /// bright glyphs. The second pass is deliberately cheap and only runs when parsing is weak.
    /// </summary>
    public static Bitmap Prepare(Bitmap source, bool binarize, CancellationToken cancellationToken)
    {
        var targetWidth = source.Width;
        if (targetWidth < 1600) targetWidth = 1600;
        else if (targetWidth > 2560) targetWidth = 2560;
        var scale = (double)targetWidth / source.Width;
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));

        const int padding = 24;
        var canvas = new Bitmap(width + padding * 2, height + padding * 2, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(canvas))
        {
            graphics.Clear(Color.Black);
            graphics.InterpolationMode = scale > 1
                ? InterpolationMode.HighQualityBicubic
                : InterpolationMode.HighQualityBilinear;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(source, new Rectangle(padding, padding, width, height));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var grayscale = binarize ? Binarize(canvas) : Enhance(canvas);
        if (!ReferenceEquals(grayscale, canvas)) canvas.Dispose();
        return grayscale;
    }

    private static Bitmap Enhance(Bitmap source)
    {
        var output = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(output);
        using var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix(new[]
        {
            new[] { 0.30f, 0.30f, 0.30f, 0f, 0f },
            new[] { 0.59f, 0.59f, 0.59f, 0f, 0f },
            new[] { 0.11f, 0.11f, 0.11f, 0f, 0f },
            new[] { 0f, 0f, 0f, 1f, 0f },
            new[] { 0f, 0f, 0f, 0f, 1f }
        }));
        attributes.SetGamma(1.15f);
        graphics.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height),
            0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        return output;
    }

    private static Bitmap Binarize(Bitmap source)
    {
        var output = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(output);
        graphics.DrawImage(source, 0, 0);
        var data = output.LockBits(new Rectangle(0, 0, output.Width, output.Height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        try
        {
            var stride = data.Stride;
            var bytes = new byte[stride * output.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (var y = 0; y < output.Height; y++)
            {
                for (var x = 0; x < output.Width; x++)
                {
                    var offset = y * stride + x * 3;
                    var luminance = (bytes[offset + 2] * 299 + bytes[offset + 1] * 587 + bytes[offset] * 114) / 1000;
                    var value = luminance >= 132 ? (byte)255 : (byte)0;
                    bytes[offset] = value;
                    bytes[offset + 1] = value;
                    bytes[offset + 2] = value;
                }
            }

            System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally
        {
            output.UnlockBits(data);
        }

        return output;
    }
}
