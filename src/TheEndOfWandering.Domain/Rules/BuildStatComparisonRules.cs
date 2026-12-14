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

        var imported = importedStats.ToDictionary(x => x.StatKey, StringComparer.OrdinalIgnoreCase);
        var confirmed = confirmedStats.ToDictionary(x => x.StatKey, StringComparer.OrdinalIgnoreCase);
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
