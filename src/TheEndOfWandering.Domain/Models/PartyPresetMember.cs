namespace TheEndOfWandering.Domain.Models;

public sealed class PartyPresetMember
{
    public int SlotIndex { get; init; }
    public long? ResonatorId { get; init; }
    public long? BuildId { get; init; }
    public string? ResonatorName { get; init; }
}
