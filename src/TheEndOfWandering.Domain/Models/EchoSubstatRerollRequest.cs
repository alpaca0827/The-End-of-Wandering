namespace TheEndOfWandering.Domain.Models;

/// <summary>
/// Caller-supplied assumptions for a hypothetical substat reroll simulation.
/// No official tuner or enhancement rule is embedded in the domain.
/// </summary>
public sealed class EchoSubstatRerollRequest
{
    /// <summary>Total number of distinct candidate substat types in the pool.</summary>
    public int CandidateTypeCount { get; init; }

    /// <summary>Number of candidate types considered as target substats.</summary>
    public int TargetTypeCount { get; init; }

    /// <summary>Number of substats currently observed on the echo.</summary>
    public int ExistingSubstatCount { get; init; }

    /// <summary>Number of currently observed substats that are targets.</summary>
    public int ExistingTargetCount { get; init; }

    /// <summary>Number of target substats that remain untouched.</summary>
    public int KeptTargetCount { get; init; }

    /// <summary>Number of non-target substats that remain untouched.</summary>
    public int KeptOtherCount { get; init; }

    /// <summary>Minimum final target substat count required after the hypothetical reroll.</summary>
    public int RequiredFinalTargetCount { get; init; }

    /// <summary>
    /// True means rerolled draws are independent and may repeat a type.
    /// False means the rerolled slots are drawn without replacement from the
    /// remaining candidate pool after kept substats are excluded.
    /// </summary>
    public bool AllowDuplicateTypes { get; init; }

    /// <summary>Relative weight of each target type. Defaults to equal weighting.</summary>
    public double TargetTypeWeight { get; init; } = 1;

    /// <summary>Relative weight of each non-target type. Defaults to equal weighting.</summary>
    public double OtherTypeWeight { get; init; } = 1;
}
