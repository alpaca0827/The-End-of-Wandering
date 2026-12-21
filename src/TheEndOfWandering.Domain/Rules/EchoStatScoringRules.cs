using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Calculates a transparent weighted score from caller-supplied stat weights.
/// This rule intentionally contains no game-balance assumptions.
/// </summary>
public static class EchoStatScoringRules
{
    public static EchoStatScoreResult Calculate(
        IReadOnlyCollection<EchoStatInput> stats,
        IReadOnlyDictionary<string, double> weights)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(weights);

        if (stats.Any(stat => stat is null))
            throw new ArgumentException("스탯 목록에 null 항목이 포함되어 있습니다.", nameof(stats));

        var normalizedStats = stats
            .Select(stat =>
            {
                if (string.IsNullOrWhiteSpace(stat.StatKey))
                    throw new ArgumentException("스탯 키는 비어 있을 수 없습니다.", nameof(stats));
                return (Key: EchoStatCatalogRules.NormalizeKey(stat.StatKey), Stat: stat);
            })
            .ToArray();

        if (normalizedStats.GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ArgumentException("스탯 키는 중복될 수 없습니다.", nameof(stats));

        var normalizedWeights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in weights)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                throw new ArgumentException("가중치 스탯 키는 비어 있을 수 없습니다.", nameof(weights));
            if (!double.IsFinite(pair.Value))
                throw new ArgumentException("가중치는 유한한 숫자여야 합니다.", nameof(weights));

            var key = EchoStatCatalogRules.NormalizeKey(pair.Key);
            if (key.Length == 0)
                throw new ArgumentException("가중치 스탯 키는 비어 있을 수 없습니다.", nameof(weights));
            if (!normalizedWeights.TryAdd(key, pair.Value))
                throw new ArgumentException("정규화 후 중복되는 가중치 스탯 키가 있습니다.", nameof(weights));
        }

        var contributions = new List<EchoStatScoreContribution>();
        var unweighted = new List<string>();
        var unscored = new List<string>();
        var usedWeights = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in normalizedStats)
        {
            if (!item.Stat.NumericValue.HasValue)
            {
                unscored.Add(item.Key);
                continue;
            }

            var value = item.Stat.NumericValue.Value;
            if (!double.IsFinite(value))
                throw new ArgumentException("스탯 숫자 값은 유한한 숫자여야 합니다.", nameof(stats));

            if (!normalizedWeights.TryGetValue(item.Key, out var weight))
            {
                unweighted.Add(item.Key);
                continue;
            }

            var weightedValue = value * weight;
            if (!double.IsFinite(weightedValue))
                throw new ArgumentException("가중치 적용 결과가 유효한 숫자 범위를 벗어났습니다.", nameof(weights));

            contributions.Add(new EchoStatScoreContribution(item.Key, value, weight, weightedValue));
            usedWeights.Add(item.Key);
        }

        var total = contributions.Sum(item => item.WeightedValue);
        if (!double.IsFinite(total))
            throw new ArgumentException("총점이 유효한 숫자 범위를 벗어났습니다.", nameof(weights));

        var unusedWeights = normalizedWeights.Keys
            .Where(key => !usedWeights.Contains(key))
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new EchoStatScoreResult(
            total,
            contributions,
            unweighted,
            unscored,
            unusedWeights);
    }
}
