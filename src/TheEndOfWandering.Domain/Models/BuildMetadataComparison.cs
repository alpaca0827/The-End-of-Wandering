namespace TheEndOfWandering.Domain.Models;

public sealed record BuildMetadataComparison(
    string Field,
    string ImportedValue,
    string ConfirmedValue,
    string Result);
