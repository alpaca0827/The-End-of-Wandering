namespace TheEndOfWandering.Domain.Models;

public sealed record BuildStatComparison(
    string StatKey,
    string ImportedValue,
    string ConfirmedValue,
    string Result);
