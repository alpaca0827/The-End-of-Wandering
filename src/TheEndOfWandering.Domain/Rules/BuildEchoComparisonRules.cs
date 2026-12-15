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

        ValidateSlots(selected, nameof(selected));
        ValidateSlots(compared, nameof(compared));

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

    private static void ValidateSlots(IReadOnlyCollection<EchoSlotRecord> slots, string parameterName)
    {
        if (slots.Any(x => x is null))
            throw new ArgumentException("에코 슬롯 목록에 null 항목이 포함되어 있습니다.", parameterName);
        if (slots.Any(x => x.SlotIndex is < 1 or > 5))
            throw new ArgumentOutOfRangeException(parameterName, "에코 슬롯 번호는 1~5여야 합니다.");
        if (slots.GroupBy(x => x.SlotIndex).Any(x => x.Count() > 1))
            throw new ArgumentException("에코 슬롯 번호는 중복될 수 없습니다.", parameterName);

        foreach (var echo in slots)
        {
            if (string.IsNullOrWhiteSpace(echo.NameRaw))
                throw new ArgumentException("에코 이름은 비어 있을 수 없습니다.", parameterName);
            if (echo.Cost is < 0 or > 4)
                throw new ArgumentOutOfRangeException(parameterName, "에코 코스트는 0~4 범위여야 합니다.");
            if (echo.Level is < 0)
                throw new ArgumentOutOfRangeException(parameterName, "에코 레벨은 음수일 수 없습니다.");
            if (echo.SubStats is null || echo.SubStats.Any(x => x is null))
                throw new ArgumentException("에코 부옵션 목록은 null 항목을 포함할 수 없습니다.", parameterName);
            if (echo.MainStat is not null)
                ValidateStat(echo.MainStat, parameterName);
            foreach (var stat in echo.SubStats)
                ValidateStat(stat, parameterName);

            var subStatKeys = echo.SubStats
                .Select(x => x.StatKey.Trim())
                .ToList();
            if (subStatKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != subStatKeys.Count)
                throw new ArgumentException("에코 부옵션 스탯 키는 중복될 수 없습니다.", parameterName);
            if (echo.MainStat is not null &&
                subStatKeys.Contains(echo.MainStat.StatKey.Trim(), StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException("에코 주옵션과 부옵션의 스탯 키는 중복될 수 없습니다.", parameterName);
        }
    }

    private static void ValidateStat(EchoStatInput stat, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(stat.StatKey))
            throw new ArgumentException("에코 스탯 키는 비어 있을 수 없습니다.", parameterName);
        if (stat.NumericValue.HasValue &&
            (double.IsNaN(stat.NumericValue.Value) || double.IsInfinity(stat.NumericValue.Value)))
            throw new ArgumentException("에코 스탯 숫자 값은 유한한 값이어야 합니다.", parameterName);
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
        return string.Equals(left.StatKey.Trim(), right.StatKey.Trim(), StringComparison.OrdinalIgnoreCase) &&
            left.NumericValue == right.NumericValue &&
            string.Equals(left.RawValue.Trim(), right.RawValue.Trim(), StringComparison.Ordinal) &&
            string.Equals(left.Unit, right.Unit, StringComparison.Ordinal);
    }

    private static string FormatEcho(EchoSlotRecord? echo)
    {
        if (echo is null) return "—";
        var main = echo.MainStat is null ? "주옵션 없음"
            : $"{echo.MainStat.StatKey.Trim()}: {FormatValue(echo.MainStat)}";
        var sub = string.Join(", ", echo.SubStats.OrderBy(x => x.DisplayOrder)
            .Select(x => $"{x.StatKey.Trim()}: {FormatValue(x)}"));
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
