using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Application.UseCases;

namespace TheEndOfWandering.Application.Abstractions;

public interface IScanSessionRepository
{
    Task<long> SaveAsync(
        long? targetResonatorId,
        string entityType,
        IReadOnlyCollection<ScanFieldResult> fields,
        string? errorMessage = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScanSessionRecord>> GetRecentAsync(
        int limit = 50,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScanFieldRecord>> GetFieldsAsync(
        long sessionId,
        CancellationToken cancellationToken = default);

    Task ReviewFieldAsync(
        long fieldId,
        string reviewStatus,
        string? correctedRawValue = null,
        double? correctedValue = null,
        string? correctedUnit = null,
        string? correctedEntityKey = null,
        CancellationToken cancellationToken = default);
}
