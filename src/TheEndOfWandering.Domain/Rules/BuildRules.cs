using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class BuildRules
{
    private static readonly HashSet<string> AllowedCollectionMethods = new(StringComparer.Ordinal)
    {
        "OfficialApi", "Ocr", "Manual", "Mixed", "Imported"
    };

    public static IReadOnlyList<BuildStatInput> ValidateDraft(
        long resonatorId,
        int? level,
        int? ascension,
        int? resonanceChain,
        string collectionMethod,
        IReadOnlyCollection<BuildStatInput>? stats)
    {
        if (resonatorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(resonatorId));
        if (level is < 1)
            throw new ArgumentOutOfRangeException(nameof(level));
        if (ascension is < 0)
            throw new ArgumentOutOfRangeException(nameof(ascension));
        if (resonanceChain is < 0)
            throw new ArgumentOutOfRangeException(nameof(resonanceChain));
        if (string.IsNullOrWhiteSpace(collectionMethod) || !AllowedCollectionMethods.Contains(collectionMethod))
            throw new ArgumentException("지원하지 않는 수집 방식입니다.", nameof(collectionMethod));

        return ValidateStats(stats);
    }

    public static IReadOnlyList<BuildStatInput> ValidateStats(
        IReadOnlyCollection<BuildStatInput>? stats)
    {
            var suppliedStats = (stats ?? Array.Empty<BuildStatInput>()).ToList();
            if (suppliedStats.Any(x => x is null))
                throw new ArgumentException("스탯 항목은 null일 수 없습니다.", nameof(stats));
            if (suppliedStats.Any(x => string.IsNullOrWhiteSpace(x.StatKey) &&
                (x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))))
                throw new ArgumentException("값을 입력한 스탯에는 스탯 키가 필요합니다.", nameof(stats));
    
            var validStats = suppliedStats
                .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) &&
                    (x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue)))
                .ToList();
            if (validStats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                throw new ArgumentException("같은 스탯 키를 중복 입력할 수 없습니다.", nameof(stats));
            if (validStats.Any(x => x.NumericValue.HasValue &&
                (double.IsNaN(x.NumericValue.Value) || double.IsInfinity(x.NumericValue.Value))))
                throw new ArgumentException("스탯 값은 유효한 숫자여야 합니다.", nameof(stats));
    

        return validStats;
    }

    public static void ValidateMetadata(int? level, int? ascension, int? resonanceChain)
    {
        if (level is < 1)
            throw new ArgumentOutOfRangeException(nameof(level));
        if (ascension is < 0)
            throw new ArgumentOutOfRangeException(nameof(ascension));
        if (resonanceChain is < 0)
            throw new ArgumentOutOfRangeException(nameof(resonanceChain));
    }

    public static void ValidateBuildId(long buildId)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));
    }

    public static void ValidateResonatorId(long resonatorId)
    {
        if (resonatorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(resonatorId));
    }
}
