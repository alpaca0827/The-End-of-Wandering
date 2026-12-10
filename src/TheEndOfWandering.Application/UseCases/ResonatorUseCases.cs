using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class ResonatorUseCases
{
    private readonly IResonatorRepository _repository;

    public ResonatorUseCases(IResonatorRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<ResonatorItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return _repository.GetAllAsync(cancellationToken);
    }

    public Task AddManualAsync(string name, string? elementKey, string? weaponTypeKey, CancellationToken cancellationToken = default)
    {
        return _repository.AddManualAsync(name, elementKey, weaponTypeKey, cancellationToken);
    }

    public Task UpdateManualAsync(long id, string name, string? elementKey, string? weaponTypeKey, CancellationToken cancellationToken = default)
    {
        return _repository.UpdateManualAsync(id, name, elementKey, weaponTypeKey, cancellationToken);
    }

    public Task DeactivateAsync(long id, CancellationToken cancellationToken = default)
    {
        return _repository.DeactivateAsync(id, cancellationToken);
    }
}
