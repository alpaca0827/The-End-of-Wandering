using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface ISimulationPlanRepository
{
    Task<IReadOnlyList<SimulationPlanRecord>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<long> SaveAsync(long? planId, long? partyPresetId, string name, string? userNote,
        IReadOnlyCollection<SimulationStep> steps, CancellationToken cancellationToken = default);
    Task DeleteAsync(long planId, CancellationToken cancellationToken = default);
}
