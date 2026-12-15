using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class EchoRules
{
    public static string ValidateSlot(
        long buildId,
        int slotIndex,
        string name,
        int? cost,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats)
    {
        ValidateBuildId(buildId);
        ValidateSlotIndex(slotIndex);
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

        var validSubStats = suppliedSubStats
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) ||
                x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
            .OrderBy(x => x.DisplayOrder)
            .ToList();

        foreach (var stat in validSubStats)
            ValidateStat(stat, nameof(subStats));

        var mainStatKey = mainStat.StatKey.Trim();
        if (validSubStats.Any(stat =>
            string.Equals(stat.StatKey.Trim(), mainStatKey, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("주옵션과 부옵션에 같은 스탯 키를 중복 입력할 수 없습니다.", nameof(subStats));

        if (validSubStats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new ArgumentException("같은 부옵션 키를 중복 입력할 수 없습니다.", nameof(subStats));

        return name.Trim();
    }

    public static void ValidateBuildId(long buildId)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));
    }

    public static void ValidateSlotIndex(int slotIndex)
    {
        if (slotIndex is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slotIndex), "에코 슬롯은 1~5만 사용할 수 있습니다.");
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
