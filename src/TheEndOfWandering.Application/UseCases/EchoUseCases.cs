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

    public Task ReplaceSlotsAsync(
        long buildId,
        IReadOnlyCollection<EchoSlotInput> slots,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(slots);
        EchoRules.ValidateBuildId(buildId);
        if (slots.Count is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slots), "빌드에 저장할 에코는 1~5개여야 합니다.");
        if (slots.Any(slot => slot is null))
            throw new ArgumentException("에코 슬롯 목록에 null 항목이 포함되어 있습니다.", nameof(slots));

        var normalizedSlots = slots.Select(slot =>
        {
            var normalizedName = EchoRules.ValidateSlot(
                buildId, slot.SlotIndex, slot.NameRaw, slot.Cost, slot.Level, slot.MainStat, slot.SubStats);
            IReadOnlyCollection<EchoStatInput> sourceSubStats =
                slot.SubStats is null ? Array.Empty<EchoStatInput>() : slot.SubStats;
            var suppliedSubStats = sourceSubStats
                .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) ||
                    x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
                .OrderBy(x => x.DisplayOrder)
                .ToList();

            return new EchoSlotInput
            {
                SlotIndex = slot.SlotIndex,
                NameRaw = normalizedName,
                Cost = slot.Cost,
                SetKey = slot.SetKey,
                Level = slot.Level,
                MainStat = slot.MainStat,
                SubStats = suppliedSubStats
            };
        }).ToList();

        if (normalizedSlots.GroupBy(slot => slot.SlotIndex).Any(group => group.Count() > 1))
            throw new ArgumentException("같은 에코 슬롯 번호를 중복 지정할 수 없습니다.", nameof(slots));

        return _repository.ReplaceSlotsAsync(buildId, normalizedSlots, cancellationToken);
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
