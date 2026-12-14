using System.Globalization;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class BuildEchoComparisonRules
{
    public static IReadOnlyList<BuildEchoComparison> Compare(
        IReadOnlyCollection<EchoSlotRecord> selected,
        IReadOnlyCollection<EchoSlotRecord> compared)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(compared);

        var left = selected.ToDictionary(x => x.SlotIndex);
        var right = compared.ToDictionary(x => x.SlotIndex);

        return Enumerable.Range(1, 5).Select(slot =>
        {
            left.TryGetValue(slot, out var a);
            right.TryGetValue(slot, out var b);
            var leftText = FormatEcho(a);
            var rightText = FormatEcho(b);
            var result = a is null ? (b is null ? "비어 있음" : "비교 빌드에만 존재")
                : b is null ? "선택 빌드에만 존재"
                : EchoEquals(a, b) ? "일치" : "값 차이";
            return new BuildEchoComparison(slot, leftText, rightText, result);
        }).ToArray();
    }

    private static bool EchoEquals(EchoSlotRecord left, EchoSlotRecord right)
    {
        return string.Equals(left.NameRaw.Trim(), right.NameRaw.Trim(), StringComparison.Ordinal) &&
            left.Cost == right.Cost &&
            string.Equals(left.SetKey?.Trim(), right.SetKey?.Trim(), StringComparison.Ordinal) &&
            left.Level == right.Level &&
            StatEquals(left.MainStat, right.MainStat) &&
            left.SubStats.OrderBy(x => x.DisplayOrder).SequenceEqual(
                right.SubStats.OrderBy(x => x.DisplayOrder), EchoStatComparer.Instance);
    }

    private static bool StatEquals(EchoStatInput? left, EchoStatInput? right)
    {
        if (left is null || right is null) return left is null && right is null;
        return string.Equals(left.StatKey, right.StatKey, StringComparison.OrdinalIgnoreCase) &&
            left.NumericValue == right.NumericValue &&
            string.Equals(left.RawValue.Trim(), right.RawValue.Trim(), StringComparison.Ordinal) &&
            string.Equals(left.Unit, right.Unit, StringComparison.Ordinal);
    }

    private static string FormatEcho(EchoSlotRecord? echo)
    {
        if (echo is null) return "—";
        var main = echo.MainStat is null ? "주옵션 없음"
            : $"{echo.MainStat.StatKey}: {FormatValue(echo.MainStat)}";
        var sub = string.Join(", ", echo.SubStats.OrderBy(x => x.DisplayOrder)
            .Select(x => $"{x.StatKey}: {FormatValue(x)}"));
        return $"{echo.NameRaw} | 코스트 {echo.Cost?.ToString() ?? "—"} | {echo.SetKey ?? "세트 없음"} | Lv.{echo.Level?.ToString() ?? "—"} | {main} | 부옵션: {(string.IsNullOrWhiteSpace(sub) ? "없음" : sub)}";
    }

    private static string FormatValue(EchoStatInput stat)
    {
        var value = stat.NumericValue?.ToString("G", CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(value)) value = stat.RawValue;
        return $"{value}{stat.Unit}";
    }

    private sealed class EchoStatComparer : IEqualityComparer<EchoStatInput>
    {
        public static EchoStatComparer Instance { get; } = new();
        public bool Equals(EchoStatInput? x, EchoStatInput? y) => StatEquals(x, y);
        public int GetHashCode(EchoStatInput obj) => HashCode.Combine(obj.StatKey, obj.NumericValue, obj.RawValue, obj.Unit);
    }
}
