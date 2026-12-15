using System.Globalization;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class BuildStatComparisonRules
{
    public static IReadOnlyList<BuildStatComparison> Compare(
        IReadOnlyCollection<BuildStatInput> importedStats,
        IReadOnlyCollection<BuildStatInput> confirmedStats)
    {
        ArgumentNullException.ThrowIfNull(importedStats);
        ArgumentNullException.ThrowIfNull(confirmedStats);

        ValidateStats(importedStats, nameof(importedStats));
        ValidateStats(confirmedStats, nameof(confirmedStats));

        var imported = importedStats.ToDictionary(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase);
        var confirmed = confirmedStats.ToDictionary(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase);
        var keys = imported.Keys.Concat(confirmed.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase);

        return keys.Select(key =>
        {
            imported.TryGetValue(key, out var importedStat);
            confirmed.TryGetValue(key, out var confirmedStat);

            var result = importedStat is null
                ? "가져온 기록에 없음"
                : confirmedStat is null
                    ? "확정 빌드에 없음"
                    : AreEqual(importedStat, confirmedStat) ? "일치" : "값 차이";

            return new BuildStatComparison(
                key,
                FormatValue(importedStat),
                FormatValue(confirmedStat),
                result);
        }).ToArray();
    }

    private static void ValidateStats(IReadOnlyCollection<BuildStatInput> stats, string parameterName)
    {
        if (stats.Any(x => x is null))
            throw new ArgumentException("스탯 목록에 null 항목이 포함되어 있습니다.", parameterName);
        if (stats.Any(x => string.IsNullOrWhiteSpace(x.StatKey)))
            throw new ArgumentException("스탯 키는 비어 있을 수 없습니다.", parameterName);
        if (stats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new ArgumentException("스탯 키는 중복될 수 없습니다.", parameterName);
        if (stats.Any(x => x.NumericValue.HasValue &&
            (double.IsNaN(x.NumericValue.Value) || double.IsInfinity(x.NumericValue.Value))))
            throw new ArgumentException("스탯 숫자 값은 유한한 값이어야 합니다.", parameterName);
    }

    private static bool AreEqual(BuildStatInput left, BuildStatInput right)
    {
        if (left.NumericValue.HasValue && right.NumericValue.HasValue)
            return Math.Abs(left.NumericValue.Value - right.NumericValue.Value) < 0.000001 &&
                   string.Equals(left.Unit, right.Unit, StringComparison.Ordinal);

        return string.Equals(left.RawValue.Trim(), right.RawValue.Trim(), StringComparison.Ordinal) &&
               string.Equals(left.Unit, right.Unit, StringComparison.Ordinal);
    }

    private static string FormatValue(BuildStatInput? stat)
    {
        if (stat is null)
            return "—";

        var value = stat.NumericValue?.ToString("G", CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(value))
            value = stat.RawValue;

        if (string.IsNullOrWhiteSpace(value))
            return "—";

        return string.IsNullOrWhiteSpace(stat.Unit) ? value : value + stat.Unit;
    }
}
