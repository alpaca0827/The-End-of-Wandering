namespace TheEndOfWandering.Domain.Models;

public sealed class SimulationPlanRecord
{
    public long Id { get; init; }
    public long? PartyPresetId { get; init; }
    public string? PartyPresetName { get; init; }
    public string Name { get; init; } = "";
    public string? UserNote { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public IReadOnlyList<SimulationStep> Steps { get; init; } = Array.Empty<SimulationStep>();
}
