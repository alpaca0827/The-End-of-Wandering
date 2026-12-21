namespace TheEndOfWandering.Domain.Models;

public sealed record EchoBuildOptimizationResult(
    IReadOnlyList<EchoLibraryScore> SelectedEchoes,
    double TotalScore,
    int TotalCost,
    string? RequiredSetKey,
    int RequiredSetPieceCount,
    int ExcludedUnknownCostCount);
