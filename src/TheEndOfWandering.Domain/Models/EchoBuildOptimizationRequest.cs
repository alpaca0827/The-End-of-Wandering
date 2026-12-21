namespace TheEndOfWandering.Domain.Models;

public sealed record EchoBuildOptimizationRequest(
    int EchoCount,
    int MaximumTotalCost,
    IReadOnlyDictionary<string, double> StatWeights,
    string? RequiredSetKey = null,
    int MinimumRequiredSetPieces = 0);
