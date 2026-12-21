namespace TheEndOfWandering.Domain.Models;

/// <summary>
/// Caller-supplied assumptions for a substat probability estimate.
/// No game probability table or enhancement rule is embedded in the domain.
/// </summary>
public sealed class EchoSubstatProbabilityRequest
{
    /// <summary>Total number of distinct candidate substat types in the pool.</summary>
    public int CandidateTypeCount { get; init; }

    /// <summary>Number of candidate types considered as target substats.</summary>
    public int TargetTypeCount { get; init; }

    /// <summary>Number of substat types already observed on the echo/state.</summary>
    public int ExistingSubstatCount { get; init; }

    /// <summary>Number of already observed substats that are targets.</summary>
    public int ExistingTargetCount { get; init; }

    /// <summary>Number of additional substats to roll/draw.</summary>
    public int AdditionalDrawCount { get; init; }

    /// <summary>Minimum number of additional target hits required.</summary>
    public int RequiredAdditionalTargetHits { get; init; }

    /// <summary>
    /// True means each draw is independent and may repeat a type (with replacement).
    /// False means draws remove the selected type from the pool (without replacement).
    /// </summary>
    public bool AllowDuplicateTypes { get; init; }

    /// <summary>Relative weight of each target type. Defaults to equal weighting.</summary>
    public double TargetTypeWeight { get; init; } = 1;

    /// <summary>Relative weight of each non-target type. Defaults to equal weighting.</summary>
    public double OtherTypeWeight { get; init; } = 1;
}
