using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WuwaScanner.Core.Models;

public static class TextUtil
{
    private static readonly Regex NumericRegex = new(
        @"[-+]?\d[\d,.\s]*\d|[-+]?\d",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Removes whitespace and punctuation for OCR label comparisons.</summary>
    public static string NormalizeLabel(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text.Normalize(NormalizationForm.FormKC))
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    /// <summary>Key used for unique resonator rows. Spaces and middle dots are ignored.</summary>
    public static string NameKey(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var builder = new StringBuilder(name.Length);
        foreach (var ch in name.Normalize(NormalizationForm.FormKC).Trim())
        {
            if (char.IsWhiteSpace(ch) || ch is '·' or '・' or '.' or '_' or '-' or '·')
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(ch));
        }

        return builder.ToString();
    }

    public static double Similarity(string? left, string? right)
    {
        var a = NormalizeLabel(left);
        var b = NormalizeLabel(right);
        if (a.Length == 0 && b.Length == 0) return 1;
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;

        // Keep the algorithm bounded; labels are short.
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) previous[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        var distance = previous[b.Length];
        return 1.0 - (double)distance / Math.Max(a.Length, b.Length);
    }

    public static bool TryParseInteger(string? raw, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var cleaned = new string(raw.Where(c => char.IsDigit(c) || c == '-').ToArray());
        return int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Parses a number exactly as displayed. Percent stats keep their decimal point; integer stats
    /// treat a single three-digit group after a dot as a thousands separator caused by OCR.
    /// </summary>
    public static bool TryParseStatNumber(string? raw, bool percentExpected, out double? numericValue, out string unit, out string cleanedRaw)
    {
        numericValue = null;
        unit = percentExpected ? "%" : string.Empty;
        cleanedRaw = raw?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var text = raw.Normalize(NormalizationForm.FormKC)
            .Replace('％', '%')
            .Replace('−', '-')
            .Replace('–', '-')
            .Trim();

        var hasPercent = text.Contains('%');
        if (hasPercent) unit = "%";
        text = text.Replace("%", string.Empty).Trim();

        var match = NumericRegex.Match(text);
        if (!match.Success) return false;
        var numericText = match.Value.Replace(" ", string.Empty).Trim();

        // Keep a leading sign only.
        var negative = numericText.StartsWith('-');
        numericText = numericText.TrimStart('+', '-');

        var commaCount = numericText.Count(c => c == ',');
        var dotCount = numericText.Count(c => c == '.');

        if (commaCount > 0 && dotCount > 0)
        {
            numericText = numericText.Replace(",", string.Empty);
        }
        else if (commaCount > 0)
        {
            // 1,048 -> 1048. A comma followed by two digits is treated as a decimal separator.
            var lastComma = numericText.LastIndexOf(',');
            var decimals = numericText.Length - lastComma - 1;
            numericText = decimals == 3 || commaCount > 1
                ? numericText.Replace(",", string.Empty)
                : numericText.Replace(',', '.');
        }
        else if (dotCount > 1)
        {
            var lastDot = numericText.LastIndexOf('.');
            numericText = numericText.Replace(".", string.Empty).Insert(lastDot, ".");
        }
        else if (dotCount == 1 && !percentExpected)
        {
            // "10.447" for HP is almost always an OCR-comma. Real integer stats have no decimals.
            var dot = numericText.IndexOf('.');
            var decimals = numericText.Length - dot - 1;
            if (decimals == 3)
            {
                numericText = numericText.Replace(".", string.Empty);
            }
        }

        if (negative) numericText = "-" + numericText;

        if (double.TryParse(numericText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            numericValue = parsed;
            if (percentExpected && unit.Length == 0) unit = "%";
            return true;
        }

        return false;
    }

    public static string FormatNumber(double value, bool percent)
    {
        return percent
            ? value.ToString("0.0##", CultureInfo.InvariantCulture) + "%"
            : value.ToString("#,0.##", CultureInfo.InvariantCulture);
    }

    public static string CleanOcrLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return string.Empty;
        var builder = new StringBuilder(line.Length);
        foreach (var ch in line.Normalize(NormalizationForm.FormKC))
        {
            if (ch is '\r' or '\n' or '\t') builder.Append(' ');
            else if (char.IsControl(ch)) continue;
            else builder.Append(ch);
        }

        return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }

    public static bool ContainsAny(string text, params string[] values) =>
        values.Any(v => text.Contains(v, StringComparison.OrdinalIgnoreCase));

    public static string Slug(string? value)
    {
        var normalized = NormalizeLabel(value);
        return string.IsNullOrEmpty(normalized) ? "stat" : normalized;
    }
}
