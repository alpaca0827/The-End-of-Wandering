namespace TheEndOfWandering.Domain.Models;

public sealed class PartyPresetRecord
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyList<PartyPresetMember> Members { get; init; } = Array.Empty<PartyPresetMember>();
}
