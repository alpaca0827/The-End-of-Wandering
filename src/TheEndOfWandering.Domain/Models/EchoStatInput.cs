namespace TheEndOfWandering.Domain.Models;

public sealed class EchoStatInput
{
    public string StatKey { get; set; } = "";
    public double? NumericValue { get; set; }
    public string RawValue { get; set; } = "";
    public string Unit { get; set; } = "";
    public int DisplayOrder { get; set; }
}