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
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));
        if (slotIndex is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slotIndex), "에코 슬롯은 1~5만 사용할 수 있습니다.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("에코 이름을 입력해 주세요.", nameof(name));
        if (cost is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(cost), "코스트는 0~4 범위로 입력해 주세요.");
        if (level is < 0)
            throw new ArgumentOutOfRangeException(nameof(level));

        ValidateStat(mainStat, nameof(mainStat));
        var suppliedSubStats = (subStats ?? Array.Empty<EchoStatInput>()).ToList();
        if (suppliedSubStats.Any(x => x is null))
            throw new ArgumentException("부옵션 항목은 null일 수 없습니다.", nameof(subStats));

        suppliedSubStats = suppliedSubStats
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) ||
                x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
            .OrderBy(x => x.DisplayOrder)
            .ToList();
        foreach (var stat in suppliedSubStats)
            ValidateStat(stat, nameof(subStats));
        if (suppliedSubStats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new ArgumentException("같은 부옵션 키를 중복 입력할 수 없습니다.", nameof(subStats));

        return _repository.SaveSlotAsync(
            buildId, slotIndex, name.Trim(), cost, setKey, level, mainStat, suppliedSubStats, cancellationToken);
    }

    public Task RemoveSlotAsync(long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));
        if (slotIndex is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slotIndex));

        return _repository.RemoveSlotAsync(buildId, slotIndex, cancellationToken);
    }

    public Task<IReadOnlyList<EchoSlotRecord>> GetSlotsAsync(long buildId, CancellationToken cancellationToken = default)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));

        return _repository.GetSlotsAsync(buildId, cancellationToken);
    }

    private static void ValidateStat(EchoStatInput? stat, string parameterName)
    {
        if (stat is null || string.IsNullOrWhiteSpace(stat.StatKey))
            throw new ArgumentException("스탯 키를 입력해 주세요.", parameterName);
        if (!stat.NumericValue.HasValue && string.IsNullOrWhiteSpace(stat.RawValue))
            throw new ArgumentException("스탯 값 또는 원본 값을 입력해 주세요.", parameterName);
        if (stat.NumericValue.HasValue &&
            (double.IsNaN(stat.NumericValue.Value) || double.IsInfinity(stat.NumericValue.Value)))
            throw new ArgumentException("스탯 값은 유효한 숫자여야 합니다.", parameterName);
    }
}
