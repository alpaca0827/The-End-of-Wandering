using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class BuildUseCases
{
    private static readonly HashSet<string> AllowedCollectionMethods = new(StringComparer.Ordinal)
    {
        "OfficialApi", "Ocr", "Manual", "Mixed", "Imported"
    };

    private readonly IBuildRepository _repository;

    public BuildUseCases(IBuildRepository repository)
    {
        _repository = repository;
    }

    public Task<long> CreateDraftAsync(
        long resonatorId,
        DateTimeOffset? capturedAt = null,
        string? gameVersion = null,
        int? level = null,
        int? ascension = null,
        int? resonanceChain = null,
        string collectionMethod = "Manual",
        string? userNote = null,
        IReadOnlyCollection<BuildStatInput>? stats = null,
        CancellationToken cancellationToken = default)
    {
        if (resonatorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(resonatorId));
        if (level is < 1)
            throw new ArgumentOutOfRangeException(nameof(level));
        if (ascension is < 0)
            throw new ArgumentOutOfRangeException(nameof(ascension));
        if (resonanceChain is < 0)
            throw new ArgumentOutOfRangeException(nameof(resonanceChain));
        if (!AllowedCollectionMethods.Contains(collectionMethod))
            throw new ArgumentException("지원하지 않는 수집 방식입니다.", nameof(collectionMethod));

        var suppliedStats = (stats ?? Array.Empty<BuildStatInput>()).ToList();
        if (suppliedStats.Any(x => x is null))
            throw new ArgumentException("스탯 항목은 null일 수 없습니다.", nameof(stats));
        if (suppliedStats.Any(x => string.IsNullOrWhiteSpace(x.StatKey) &&
            (x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))))
            throw new ArgumentException("값을 입력한 스탯에는 스탯 키가 필요합니다.", nameof(stats));

        var validStats = suppliedStats
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) &&
                (x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue)))
            .ToList();
        if (validStats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new ArgumentException("같은 스탯 키를 중복 입력할 수 없습니다.", nameof(stats));
        if (validStats.Any(x => x.NumericValue.HasValue &&
            (double.IsNaN(x.NumericValue.Value) || double.IsInfinity(x.NumericValue.Value))))
            throw new ArgumentException("스탯 값은 유효한 숫자여야 합니다.", nameof(stats));

        return _repository.CreateDraftAsync(
            resonatorId, capturedAt, gameVersion, level, ascension,
            resonanceChain, collectionMethod, userNote, validStats, cancellationToken);
    }

    public Task ConfirmAsync(long buildId, CancellationToken cancellationToken = default)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));

        return _repository.ConfirmDraftAsync(buildId, cancellationToken);
    }

    public Task<IReadOnlyList<BuildRecord>> GetHistoryAsync(
        long resonatorId, CancellationToken cancellationToken = default)
    {
        if (resonatorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(resonatorId));

        return _repository.GetHistoryAsync(resonatorId, cancellationToken);
    }

    public Task<IReadOnlyList<BuildStatInput>> GetStatsAsync(
        long buildId, CancellationToken cancellationToken = default)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));

        return _repository.GetStatsAsync(buildId, cancellationToken);
    }
}
