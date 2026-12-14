using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IBuildRepository
{
    Task<long> CreateDraftAsync(
        long resonatorId,
        DateTimeOffset? capturedAt = null,
        string? gameVersion = null,
        int? level = null,
        int? ascension = null,
        int? resonanceChain = null,
        string collectionMethod = "Manual",
        string? userNote = null,
        IReadOnlyCollection<BuildStatInput>? stats = null,
        CancellationToken cancellationToken = default);

    Task<long> CloneDraftAsync(long sourceBuildId, CancellationToken cancellationToken = default);
    Task ConfirmDraftAsync(long buildId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BuildRecord>> GetHistoryAsync(long resonatorId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BuildStatInput>> GetStatsAsync(long buildId, CancellationToken cancellationToken = default);
    Task UpdateStatsAsync(long buildId, IReadOnlyCollection<BuildStatInput> stats, CancellationToken cancellationToken = default);
    Task UpdateMetadataAsync(long buildId, string? gameVersion, int? level, int? ascension, int? resonanceChain, string? userNote, CancellationToken cancellationToken = default);
}
