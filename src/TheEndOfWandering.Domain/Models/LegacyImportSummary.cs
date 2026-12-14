namespace TheEndOfWandering.Domain.Models;

public sealed record LegacyImportSummary(
    int SourceResonators,
    int EligibleResonators,
    int IgnoredResonators,
    int ImportedResonators,
    int SkippedResonators,
    int SourceStats,
    int EligibleStats,
    int IgnoredStats,
    int ImportedBuilds,
    int ImportedStats,
    int SkippedStats);
