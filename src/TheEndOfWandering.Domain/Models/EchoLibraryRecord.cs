namespace TheEndOfWandering.Domain.Models;

public sealed class EchoLibraryRecord
{
    public long Id { get; init; }
    public string NameRaw { get; init; } = "";
    public int? Cost { get; init; }
    public string? SetKey { get; init; }
    public int? Level { get; init; }
    public EchoStatInput MainStat { get; init; } = new();
    public List<EchoStatInput> SubStats { get; init; } = new();
    public DateTimeOffset SavedAt { get; init; }
}
