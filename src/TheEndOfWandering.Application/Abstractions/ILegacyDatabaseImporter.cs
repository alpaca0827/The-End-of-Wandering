using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface ILegacyDatabaseImporter
{
    Task<LegacyImportSummary> ImportAsync(string sourceDatabasePath, CancellationToken cancellationToken = default);
}
