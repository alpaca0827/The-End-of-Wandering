namespace TheEndOfWandering.Domain.Models;

public sealed class EchoSubstatRerollResult
{
    public string ModelVersion { get; init; } = "";
    public int KeptTargetCount { get; init; }
    public int RerollCount { get; init; }
    public double ProbabilityAtLeastRequiredFinalTargets { get; init; }
    public double ExpectedFinalTargetCount { get; init; }
    public double ExpectedNetTargetChange { get; init; }
    public IReadOnlyList<EchoSubstatRerollOutcome> FinalTargetDistribution { get; init; } =
        Array.Empty<EchoSubstatRerollOutcome>();
}
