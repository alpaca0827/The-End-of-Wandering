using System.Drawing;

namespace WuwaScanner.Ocr;

public sealed record OcrWord(string Text, Rectangle Box, double Confidence);

public sealed class OcrLine
{
    public required string Text { get; init; }
    public required Rectangle Box { get; init; }
    public double Confidence { get; init; }
    public List<OcrWord> Words { get; init; } = new();
}

public sealed class OcrPage
{
    public required string Text { get; init; }
    public required double Confidence { get; init; }
    public required List<OcrLine> Lines { get; init; }
    public int ImageWidth { get; init; }
    public int ImageHeight { get; init; }
    public bool Binarized { get; init; }

    public static OcrPage Empty { get; } = new()
    {
        Text = string.Empty,
        Confidence = 0,
        Lines = new List<OcrLine>()
    };
}

public interface IOcrEngine : IDisposable
{
    bool IsAvailable { get; }
    string? UnavailableReason { get; }
    string Languages { get; }
    void Configure(string languages);
    Task<OcrPage> ReadAsync(Bitmap source, bool binarize, CancellationToken cancellationToken);
}
