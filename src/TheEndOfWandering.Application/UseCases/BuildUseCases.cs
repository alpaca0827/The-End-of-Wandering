using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class BuildUseCases
{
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
        return _repository.CreateDraftAsync(
            resonatorId, capturedAt, gameVersion, level, ascension,
            resonanceChain, collectionMethod, userNote, stats, cancellationToken);
    }

    public Task ConfirmAsync(long buildId, CancellationToken cancellationToken = default)
    {
        return _repository.ConfirmDraftAsync(buildId, cancellationToken);
    }

    public Task<IReadOnlyList<BuildRecord>> GetHistoryAsync(
        long resonatorId, CancellationToken cancellationToken = default)
    {
        return _repository.GetHistoryAsync(resonatorId, cancellationToken);
    }

    public Task<IReadOnlyList<BuildStatInput>> GetStatsAsync(
        long buildId, CancellationToken cancellationToken = default)
    {
        return _repository.GetStatsAsync(buildId, cancellationToken);
    }
}
