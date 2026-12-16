using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class EchoLibraryScoringRules
{
    public static IReadOnlyList<EchoLibraryScore> Rank(
        IReadOnlyCollection<EchoLibraryRecord> echoes,
        IReadOnlyDictionary<string, double> weights)
    {
        ArgumentNullException.ThrowIfNull(echoes);
        ArgumentNullException.ThrowIfNull(weights);

        if (echoes.Any(echo => echo is null))
            throw new ArgumentException("에코 목록에 null 항목이 포함되어 있습니다.", nameof(echoes));

        var scored = echoes.Select(echo =>
        {
            if (echo.MainStat is null)
                throw new ArgumentException("에코 주옵션이 누락되었습니다.", nameof(echoes));

            var stats = new List<EchoStatInput> { echo.MainStat };
            if (echo.SubStats is not null)
                stats.AddRange(echo.SubStats);

            return new EchoLibraryScore(
                echo,
                EchoStatScoringRules.Calculate(stats, weights));
        });

        return scored
            .OrderByDescending(item => item.Score.TotalScore)
            .ThenBy(item => item.Echo.NameRaw, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Echo.Id)
            .ToArray();
    }
}
