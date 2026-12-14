namespace TheEndOfWandering.Domain.Models;

public sealed class EchoSlotRecord
{
    public long Id { get; init; }
    public long BuildId { get; init; }
    public int SlotIndex { get; init; }
    public string NameRaw { get; init; } = "";
    public int? Cost { get; init; }
    public string? SetKey { get; init; }
    public int? Level { get; init; }
    public string Source { get; init; } = "";
    public bool IsVerified { get; init; }
    public EchoStatInput? MainStat { get; set; }
    public List<EchoStatInput> SubStats { get; set; } = new();
}