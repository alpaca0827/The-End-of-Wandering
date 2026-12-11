namespace TheEndOfWandering.Domain.Models;

public sealed class ResonatorItem
{
    public long Id { get; init; }
    public string GameKey { get; init; } = "";
    public string Name { get; init; } = "";
    public string? ElementKey { get; init; }
    public string? WeaponTypeKey { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public bool IsManual => GameKey.StartsWith("manual:", StringComparison.Ordinal);
}