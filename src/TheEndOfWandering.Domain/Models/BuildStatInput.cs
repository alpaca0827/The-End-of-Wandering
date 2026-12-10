namespace TheEndOfWandering.Domain.Models;

public sealed class BuildStatInput
{
    public string StatKey { get; set; } = "";
    public double? NumericValue { get; set; }
    public string RawValue { get; set; } = "";
    public string Unit { get; set; } = "";
}