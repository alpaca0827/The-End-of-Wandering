namespace TheEndOfWandering.Domain.Models;

public sealed record LegacyImportSummary(
    int SourceResonators,
    int EligibleResonators,
    int IgnoredResonators,
    int ImportedResonators,
    int SkippedResonators,
    int ImportedBuilds,
    int ImportedStats);
