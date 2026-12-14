namespace TheEndOfWandering.Domain.Models;

public sealed class ScanFieldCandidate
{
    public string FieldKey { get; init; } = "";
    public string RawValue { get; init; } = "";
    public double? ParsedValue { get; init; }
    public string Unit { get; init; } = "";
    public TextBounds? Bounds { get; init; }
    public double? Confidence { get; init; }
    public IReadOnlyList<string> ValidationMessages { get; init; } = Array.Empty<string>();
}
