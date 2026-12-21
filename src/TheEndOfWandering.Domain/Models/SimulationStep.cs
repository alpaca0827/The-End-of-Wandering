namespace TheEndOfWandering.Domain.Models;

public sealed class SimulationStep
{
    public int StepOrder { get; init; }
    public long? ResonatorId { get; init; }
    public string? ResonatorName { get; init; }
    public double? UserEnteredScore { get; init; }
    public string? UserNote { get; init; }
}
