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
        ValidateName(name);
        return _repository.AddManualAsync(name.Trim(), elementKey, weaponTypeKey, cancellationToken);
    }

    public Task UpdateManualAsync(long id, string name, string? elementKey, string? weaponTypeKey, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));
        ValidateName(name);
        return _repository.UpdateManualAsync(id, name.Trim(), elementKey, weaponTypeKey, cancellationToken);
    }

    public Task DeactivateAsync(long id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));
        return _repository.DeactivateAsync(id, cancellationToken);
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("공명자 이름을 입력해 주세요.", nameof(name));
    }
}
