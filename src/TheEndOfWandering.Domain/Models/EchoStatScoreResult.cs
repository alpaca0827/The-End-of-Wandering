namespace TheEndOfWandering.Domain.Models;

public sealed record EchoStatScoreContribution(
    string StatKey,
    double NumericValue,
    double Weight,
    double WeightedValue);

public sealed record EchoStatScoreResult(
    double TotalScore,
    IReadOnlyList<EchoStatScoreContribution> Contributions,
    IReadOnlyList<string> UnweightedStatKeys,
    IReadOnlyList<string> UnscoredStatKeys,
    IReadOnlyList<string> UnusedWeightKeys);
