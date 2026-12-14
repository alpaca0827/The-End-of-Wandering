using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IEchoLibraryRepository
{
    Task<long> AddAsync(
        string name,
        int? cost,
        string? setKey,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default);
    Task UpdateAsync(
        long echoId,
        string name,
        int? cost,
        string? setKey,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default);
    Task AddManyAsync(IReadOnlyCollection<EchoLibraryRecord> echoes, CancellationToken cancellationToken = default);
    Task DeleteAsync(long echoId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EchoLibraryRecord>> GetAllAsync(CancellationToken cancellationToken = default);
}
