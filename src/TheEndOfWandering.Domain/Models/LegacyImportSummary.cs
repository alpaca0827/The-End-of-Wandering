namespace TheEndOfWandering.Domain.Models;

public sealed record LegacyImportSummary(
    int ImportedResonators,
    int SkippedResonators,
    int ImportedBuilds,
    int ImportedStats);
