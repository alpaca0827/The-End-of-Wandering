using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class EchoUseCases
{
    private readonly IEchoRepository _repository;

    public EchoUseCases(IEchoRepository repository)
    {
        _repository = repository;
    }

    public Task SaveSlotAsync(
        long buildId,
        int slotIndex,
        string name,
        int? cost,
        string? setKey,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default)
    {
        return _repository.SaveSlotAsync(buildId, slotIndex, name, cost, setKey, level, mainStat, subStats, cancellationToken);
    }

    public Task RemoveSlotAsync(long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        return _repository.RemoveSlotAsync(buildId, slotIndex, cancellationToken);
    }

    public Task<IReadOnlyList<EchoSlotRecord>> GetSlotsAsync(long buildId, CancellationToken cancellationToken = default)
    {
        return _repository.GetSlotsAsync(buildId, cancellationToken);
    }
}
