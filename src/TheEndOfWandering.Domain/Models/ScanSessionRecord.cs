namespace TheEndOfWandering.Domain.Models;

public sealed record ScanSessionRecord(
    long Id,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string Provider,
    string Status,
    long? TargetResonatorId,
    int FieldCount,
    int PendingCount,
    string? ErrorMessage)
{
    public ScanScreenType ScreenType { get; init; } = ScanScreenType.Unknown;
    public string ScreenTypeLabel => ScreenType switch
    {
        ScanScreenType.ResonatorDetails => "공명자 상세",
        ScanScreenType.EchoDetails => "에코 상세",
        ScanScreenType.EchoLoadout => "에코 장착",
        _ => "화면 미확인"
    };
}

public sealed record ScanFieldRecord(
    long Id,
    long ScanSessionId,
    string EntityType,
    string? EntityKey,
    string FieldKey,
    string RawValue,
    double? ParsedValue,
    double? Confidence,
    string Source,
    string ReviewStatus,
    DateTimeOffset? ReviewedAt,
    string? Unit)
{
    public ScanScreenType ScreenType { get; init; } = ScanScreenType.Unknown;
}
