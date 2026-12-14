namespace TheEndOfWandering.Domain.Models;

public sealed class OcrTextBlock
{
    public string Text { get; init; } = "";
    public TextBounds? Bounds { get; init; }
    public double? Confidence { get; init; }
}
