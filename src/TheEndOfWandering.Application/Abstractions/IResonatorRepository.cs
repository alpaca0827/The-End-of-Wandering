using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IResonatorRepository
{
    Task<IReadOnlyList<ResonatorItem>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddManualAsync(string name, string? elementKey, string? weaponTypeKey, CancellationToken cancellationToken = default);
    Task UpdateManualAsync(long id, string name, string? elementKey, string? weaponTypeKey, CancellationToken cancellationToken = default);
    Task DeactivateAsync(long id, CancellationToken cancellationToken = default);
}
