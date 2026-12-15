namespace TheEndOfWandering.Domain.Models;

public sealed record EchoStatNormalizationResult(
    EchoStatInput? Stat,
    bool NumericValueParsed,
    string? Error)
{
    public bool Success => Stat is not null;
}
