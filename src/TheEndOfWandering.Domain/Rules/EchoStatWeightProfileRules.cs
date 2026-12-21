using System.Globalization;

namespace TheEndOfWandering.Domain.Rules;

public static class EchoStatWeightProfileRules
{
    public static IReadOnlyDictionary<string, double> Parse(string? profile)
    {
        if (string.IsNullOrWhiteSpace(profile))
            throw new ArgumentException("스탯 가중치를 한 개 이상 입력해 주세요.", nameof(profile));

        var weights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var entries = profile.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var entry in entries)
        {
            var separator = entry.IndexOf('=');
            if (separator <= 0 || separator != entry.LastIndexOf('='))
                throw new FormatException($"가중치 형식이 올바르지 않습니다: {entry.Trim()}");

            var key = EchoStatCatalogRules.NormalizeKey(entry[..separator]);
            var rawWeight = entry[(separator + 1)..].Trim();
            if (key.Length == 0 ||
                !double.TryParse(rawWeight, NumberStyles.Float, CultureInfo.InvariantCulture, out var weight) ||
                !double.IsFinite(weight))
                throw new FormatException($"스탯 키 또는 가중치가 올바르지 않습니다: {entry.Trim()}");

            if (!weights.TryAdd(key, weight))
                throw new FormatException($"중복된 스탯 가중치가 있습니다: {key}");
        }

        if (weights.Count == 0)
            throw new ArgumentException("스탯 가중치를 한 개 이상 입력해 주세요.", nameof(profile));

        return weights;
    }
}
