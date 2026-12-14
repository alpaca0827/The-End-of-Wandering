using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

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
        var validStats = BuildRules.ValidateDraft(
            resonatorId, level, ascension, resonanceChain, collectionMethod, stats);

        return _repository.CreateDraftAsync(
            resonatorId, capturedAt, gameVersion, level, ascension,
            resonanceChain, collectionMethod, userNote, validStats, cancellationToken);
    }

    public Task<long> CloneDraftAsync(long sourceBuildId, CancellationToken cancellationToken = default)
    {
        BuildRules.ValidateBuildId(sourceBuildId);
        return _repository.CloneDraftAsync(sourceBuildId, cancellationToken);
    }

    public Task ConfirmAsync(long buildId, CancellationToken cancellationToken = default)
    {
        BuildRules.ValidateBuildId(buildId);

        return _repository.ConfirmDraftAsync(buildId, cancellationToken);
    }

    public Task<IReadOnlyList<BuildRecord>> GetHistoryAsync(
        long resonatorId, CancellationToken cancellationToken = default)
    {
        BuildRules.ValidateResonatorId(resonatorId);

        return _repository.GetHistoryAsync(resonatorId, cancellationToken);
    }

    public Task UpdateStatsAsync(
        long buildId,
        IReadOnlyCollection<BuildStatInput> stats,
        CancellationToken cancellationToken = default)
    {
        BuildRules.ValidateBuildId(buildId);
        var validStats = BuildRules.ValidateStats(stats);
        return _repository.UpdateStatsAsync(buildId, validStats, cancellationToken);
    }

    public Task UpdateMetadataAsync(
        long buildId, string? gameVersion, int? level, int? ascension, int? resonanceChain,
        string? userNote, CancellationToken cancellationToken = default)
    {
        BuildRules.ValidateBuildId(buildId);
        BuildRules.ValidateMetadata(level, ascension, resonanceChain);
        return _repository.UpdateMetadataAsync(buildId, gameVersion, level, ascension, resonanceChain, userNote, cancellationToken);
    }

    public Task<IReadOnlyList<BuildStatInput>> GetStatsAsync(
        long buildId, CancellationToken cancellationToken = default)
    {
        BuildRules.ValidateBuildId(buildId);

        return _repository.GetStatsAsync(buildId, cancellationToken);
    }
}
