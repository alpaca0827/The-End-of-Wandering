namespace TheEndOfWandering.Domain.Models;

public sealed class EchoSubstatProbabilityResult
{
    public string ModelVersion { get; init; } = "";
    public double ProbabilityAtLeastRequired { get; init; }
    public double ExpectedAdditionalTargetHits { get; init; }
    public IReadOnlyList<EchoSubstatProbabilityOutcome> Distribution { get; init; } =
        Array.Empty<EchoSubstatProbabilityOutcome>();
}
