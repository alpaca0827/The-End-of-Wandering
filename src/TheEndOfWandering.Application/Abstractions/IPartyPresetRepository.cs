using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IPartyPresetRepository
{
    Task<IReadOnlyList<PartyPresetRecord>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<long> SaveAsync(long? presetId, string name, string? description,
        IReadOnlyCollection<PartyPresetMember> members, CancellationToken cancellationToken = default);
    Task DeleteAsync(long presetId, CancellationToken cancellationToken = default);
}
