using System.Globalization;
using System.Text;

namespace TheEndOfWandering.Domain.Rules;

public sealed record NumericValueParseResult(
    bool Success,
    double? NumericValue,
    string Unit,
    string? Error);

public static class OcrValueParsingRules
{
    public static NumericValueParseResult ParseNumericValue(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return Failure("인식된 값이 비어 있습니다.");

        var normalized = rawValue.Trim()
            .Replace('％', '%')
            .Replace("\u00A0", " ", StringComparison.Ordinal);
        var unit = normalized.EndsWith('%') ? "%" : string.Empty;
        if (unit.Length > 0)
            normalized = normalized[..^1].TrimEnd();

        normalized = string.Concat(normalized.Where(c => !char.IsWhiteSpace(c)));
        if (normalized.Length == 0 ||
            normalized.Any(c => !char.IsDigit(c) && c is not ',' and not '.' and not '-' and not '+') ||
            normalized.Skip(1).Any(c => c is '-' or '+'))
            return Failure("숫자와 소수점 구분 기호만 포함해야 합니다.", unit);

        var commaCount = normalized.Count(c => c == ',');
        var dotCount = normalized.Count(c => c == '.');
        string invariantValue;

        if (commaCount > 0 && dotCount > 0)
        {
            var decimalSeparator = normalized.LastIndexOf(',') > normalized.LastIndexOf('.') ? ',' : '.';
            var groupingSeparator = decimalSeparator == ',' ? '.' : ',';
            var decimalIndex = normalized.LastIndexOf(decimalSeparator);
            var integerPart = normalized[..decimalIndex];
            var fractionalPart = normalized[(decimalIndex + 1)..];
            if (normalized.Count(c => c == decimalSeparator) != 1 ||
                fractionalPart.Length == 0 || !fractionalPart.All(char.IsDigit) ||
                !HasValidGrouping(integerPart, groupingSeparator))
                return Failure("천 단위 및 소수점 구분 기호 형식이 올바르지 않습니다.", unit);

            invariantValue = integerPart.Replace(groupingSeparator.ToString(), string.Empty, StringComparison.Ordinal) +
                "." + fractionalPart;
        }
        else
        {
            var separator = commaCount > 0 ? ',' : dotCount > 0 ? '.' : '\0';
            var separatorCount = commaCount + dotCount;
            if (separator == '\0')
            {
                invariantValue = normalized;
            }
            else if (separatorCount > 1)
            {
                if (!HasValidGrouping(normalized, separator))
                    return Failure("반복된 구분 기호의 형식이 올바르지 않습니다.", unit);
                invariantValue = normalized.Replace(separator.ToString(), string.Empty, StringComparison.Ordinal);
            }
            else
            {
                var digitsAfterSeparator = normalized.Length - normalized.LastIndexOf(separator) - 1;
                if (digitsAfterSeparator == 3)
                    return Failure("소수점과 천 단위 구분 기호를 구분할 수 없습니다.", unit);
                if (digitsAfterSeparator is < 1 or > 2)
                    return Failure("소수점 뒤 숫자는 1~2자리여야 합니다.", unit);
                invariantValue = normalized.Replace(separator, '.');
            }
        }

        if (!double.TryParse(invariantValue, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            return Failure("숫자 값으로 변환할 수 없습니다.", unit);

        return new NumericValueParseResult(true, value, unit, null);
    }

    private static bool HasValidGrouping(string value, char separator)
    {
        var unsigned = value.TrimStart('+', '-');
        var groups = unsigned.Split(separator);
        return groups.Length > 1 &&
            groups[0].Length is >= 1 and <= 3 &&
            groups[0].All(char.IsDigit) &&
            groups.Skip(1).All(group => group.Length == 3 && group.All(char.IsDigit));
    }

    private static NumericValueParseResult Failure(string error, string unit = "") =>
        new(false, null, unit, error);
}
