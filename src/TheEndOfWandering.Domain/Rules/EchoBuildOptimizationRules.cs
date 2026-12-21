using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Finds the highest weighted-stat-score combination under caller-supplied
/// cost and set-piece constraints. Set bonuses themselves are not estimated.
/// </summary>
public static class EchoBuildOptimizationRules
{
    public const string ModelVersion = "user-assumption-weights-v1";
    private const int MaximumEchoCount = 5;
    private const int MaximumEchoCost = 4;

    private readonly record struct StateKey(int Count, int Cost, int RequiredSetPieces);
    private sealed record State(double Score, IReadOnlyList<EchoLibraryScore> Selected);

    public static EchoBuildOptimizationResult? Optimize(
        IReadOnlyCollection<EchoLibraryRecord> echoes,
        EchoBuildOptimizationRequest request)
    {
        ArgumentNullException.ThrowIfNull(echoes);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.StatWeights);

        if (request.EchoCount is < 1 or > MaximumEchoCount)
            throw new ArgumentOutOfRangeException(nameof(request), "에코 개수는 1~5개여야 합니다.");
        if (request.MaximumTotalCost is < 0 or > MaximumEchoCount * MaximumEchoCost)
            throw new ArgumentOutOfRangeException(nameof(request), "총 코스트 제한은 0~20 범위여야 합니다.");
        if (request.StatWeights.Count == 0)
            throw new ArgumentException("스탯 가중치를 한 개 이상 지정해 주세요.", nameof(request));

        var requiredSetKey = string.IsNullOrWhiteSpace(request.RequiredSetKey)
            ? null
            : request.RequiredSetKey.Trim();
        if (requiredSetKey is null && request.MinimumRequiredSetPieces != 0)
            throw new ArgumentException("세트 키 없이 최소 세트 개수를 지정할 수 없습니다.", nameof(request));
        if (requiredSetKey is not null &&
            (request.MinimumRequiredSetPieces < 1 || request.MinimumRequiredSetPieces > request.EchoCount))
            throw new ArgumentOutOfRangeException(nameof(request), "최소 세트 개수는 1부터 선택 에코 개수까지 지정해 주세요.");

        // Validate weight keys and values even when there are no usable candidates.
        _ = EchoStatScoringRules.Calculate(Array.Empty<EchoStatInput>(), request.StatWeights);

        if (echoes.Any(echo => echo is null))
            throw new ArgumentException("에코 목록에 null 항목이 포함되어 있습니다.", nameof(echoes));

        var duplicateId = echoes
            .GroupBy(echo => echo.Id)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateId is not null)
            throw new ArgumentException("에코 ID는 중복될 수 없습니다.", nameof(echoes));
        if (echoes.Any(echo => echo.Id <= 0))
            throw new ArgumentException("최적화 대상 에코는 저장된 양수 ID가 필요합니다.", nameof(echoes));

        var excludedUnknownCostCount = echoes.Count(echo => !echo.Cost.HasValue);
        var candidates = echoes
            .Where(echo => echo.Cost.HasValue)
            .OrderBy(echo => echo.Id)
            .Select(echo =>
            {
                if (echo.Cost is < 0 or > MaximumEchoCost)
                    throw new ArgumentOutOfRangeException(nameof(echoes), "에코 코스트는 0~4 범위여야 합니다.");

                var stats = new List<EchoStatInput> { echo.MainStat };
                if (echo.SubStats is not null)
                    stats.AddRange(echo.SubStats);

                return new EchoLibraryScore(
                    echo,
                    EchoStatScoringRules.Calculate(stats, request.StatWeights));
            })
            .ToArray();

        var requiredSetPieces = request.MinimumRequiredSetPieces;
        var states = new Dictionary<StateKey, State>
        {
            [new StateKey(0, 0, 0)] = new State(0, Array.Empty<EchoLibraryScore>())
        };

        foreach (var candidate in candidates)
        {
            // Snapshot prevents selecting the same echo more than once.
            foreach (var entry in states.ToArray())
            {
                var key = entry.Key;
                if (key.Count >= request.EchoCount)
                    continue;

                var cost = key.Cost + candidate.Echo.Cost!.Value;
                if (cost > request.MaximumTotalCost)
                    continue;

                var matchesRequiredSet = requiredSetKey is not null &&
                    string.Equals(candidate.Echo.SetKey?.Trim(), requiredSetKey, StringComparison.OrdinalIgnoreCase);
                var setPieces = Math.Min(requiredSetPieces, key.RequiredSetPieces + (matchesRequiredSet ? 1 : 0));
                var nextKey = new StateKey(key.Count + 1, cost, setPieces);
                var selected = entry.Value.Selected.Append(candidate).ToArray();
                var next = new State(entry.Value.Score + candidate.Score.TotalScore, selected);
                if (!double.IsFinite(next.Score))
                    throw new ArgumentException("최적화 총점이 유효한 숫자 범위를 벗어났습니다.", nameof(request));

                if (!states.TryGetValue(nextKey, out var current) || IsBetter(next, current))
                    states[nextKey] = next;
            }
        }

        var best = states
            .Where(pair => pair.Key.Count == request.EchoCount &&
                pair.Key.RequiredSetPieces == requiredSetPieces)
            .Select(pair => (pair.Key, pair.Value))
            .OrderByDescending(pair => pair.Value.Score)
            .ThenBy(pair => pair.Key.Cost)
            .ThenBy(pair => string.Join(",", pair.Value.Selected.Select(item => item.Echo.Id).Order()))
            .FirstOrDefault();

        if (best.Value is null)
            return null;

        var selectedEchoes = best.Value.Selected
            .OrderBy(item => item.Echo.Id)
            .ToArray();
        return new EchoBuildOptimizationResult(
            selectedEchoes,
            best.Value.Score,
            best.Key.Cost,
            requiredSetKey,
            requiredSetKey is null ? 0 : selectedEchoes.Count(item =>
                string.Equals(item.Echo.SetKey?.Trim(), requiredSetKey, StringComparison.OrdinalIgnoreCase)),
            excludedUnknownCostCount);
    }

    /// <summary>
    /// Orders recommended library echoes for build slots: higher cost first,
    /// then lower library id first for deterministic tie-breaking.
    /// </summary>
    public static IReadOnlyList<EchoLibraryRecord> OrderForSlots(
        IReadOnlyCollection<EchoLibraryRecord> echoes)
    {
        ArgumentNullException.ThrowIfNull(echoes);
        if (echoes.Count is < 1 or > MaximumEchoCount)
            throw new ArgumentOutOfRangeException(nameof(echoes), "빌드에 적용할 추천 에코는 1~5개여야 합니다.");
        if (echoes.Any(echo => echo is null))
            throw new ArgumentException("에코 목록에 null 항목이 포함되어 있습니다.", nameof(echoes));
        if (echoes.Any(echo => echo.Id <= 0))
            throw new ArgumentException("빌드에 적용할 에코는 저장된 양수 ID가 필요합니다.", nameof(echoes));
        if (echoes.GroupBy(echo => echo.Id).Any(group => group.Count() > 1))
            throw new ArgumentException("에코 ID는 중복될 수 없습니다.", nameof(echoes));
        if (echoes.Any(echo => !echo.Cost.HasValue))
            throw new ArgumentException("코스트가 확인되지 않은 에코는 빌드에 적용할 수 없습니다.", nameof(echoes));
        if (echoes.Any(echo => echo.Cost is < 0 or > MaximumEchoCost))
            throw new ArgumentOutOfRangeException(nameof(echoes), "에코 코스트는 0~4 범위여야 합니다.");

        return echoes
            .OrderByDescending(echo => echo.Cost!.Value)
            .ThenBy(echo => echo.Id)
            .ToArray();
    }

    private static bool IsBetter(State candidate, State current)
    {
        var scoreComparison = candidate.Score.CompareTo(current.Score);
        if (scoreComparison != 0)
            return scoreComparison > 0;

        var candidateIds = candidate.Selected.Select(item => item.Echo.Id).Order().ToArray();
        var currentIds = current.Selected.Select(item => item.Echo.Id).Order().ToArray();
        for (var index = 0; index < candidateIds.Length; index++)
        {
            if (candidateIds[index] != currentIds[index])
                return candidateIds[index] < currentIds[index];
        }

        return false;
    }
}
