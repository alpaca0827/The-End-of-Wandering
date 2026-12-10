namespace TheEndOfWandering.Domain.Models;

public sealed class BuildRecord
{
    public long Id { get; init; }
    public long ResonatorId { get; init; }
    public string ResonatorName { get; init; } = "";
    public DateTimeOffset CapturedAt { get; init; }
    public string? GameVersion { get; init; }
    public int? Level { get; init; }
    public int? Ascension { get; init; }
    public int? ResonanceChain { get; init; }
    public string CollectionMethod { get; init; } = "";
    public string Status { get; init; } = "";
    public string? UserNote { get; init; }
}