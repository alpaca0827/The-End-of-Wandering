using WuwaScanner.Core.Models;

namespace WuwaScanner.Data;

public sealed class ResonatorDraft
{
    public long? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Element { get; set; }
    public string? WeaponType { get; set; }
    public int? Level { get; set; }
    public int? Ascension { get; set; }
    public int? ResonanceChain { get; set; }
    public Dictionary<string, StatValue> Stats { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static ResonatorDraft FromRecord(ResonatorRecord record)
    {
        var draft = new ResonatorDraft
        {
            Id = record.Id,
            Name = record.Name,
            Element = record.Element,
            WeaponType = record.WeaponType,
            Level = record.Level,
            Ascension = record.Ascension,
            ResonanceChain = record.ResonanceChain
        };
        foreach (var pair in record.Stats) draft.Stats[pair.Key] = pair.Value.Clone();
        return draft;
    }
}
