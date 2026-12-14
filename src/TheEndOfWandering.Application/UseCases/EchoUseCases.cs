using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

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
        var normalizedName = EchoRules.ValidateSlot(
            buildId, slotIndex, name, cost, level, mainStat, subStats);
        var suppliedSubStats = (subStats ?? Array.Empty<EchoStatInput>())
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) ||
                x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
            .OrderBy(x => x.DisplayOrder)
            .ToList();

        return _repository.SaveSlotAsync(
            buildId, slotIndex, normalizedName, cost, setKey, level, mainStat, suppliedSubStats, cancellationToken);
    }

    public Task RemoveSlotAsync(long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        EchoRules.ValidateBuildId(buildId);
        EchoRules.ValidateSlotIndex(slotIndex);

        return _repository.RemoveSlotAsync(buildId, slotIndex, cancellationToken);
    }

    public Task<IReadOnlyList<EchoSlotRecord>> GetSlotsAsync(long buildId, CancellationToken cancellationToken = default)
    {
        EchoRules.ValidateBuildId(buildId);

        return _repository.GetSlotsAsync(buildId, cancellationToken);
    }

}
