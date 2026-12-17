namespace TheEndOfWandering.Domain.Models;

public sealed class ResonatorItem
{
    public long Id { get; init; }
    public string GameKey { get; init; } = "";
    public string Name { get; init; } = "";
    public string? ElementKey { get; init; }
    public string? WeaponTypeKey { get; init; }
    public int? Rarity { get; init; }
    public string? ReleaseDate { get; init; }
    public string ReleaseDateLabel => DateOnly.TryParse(ReleaseDate, out var date) ? date.ToString("yyyy.MM.dd") : "출시일 미정";
    public DateTimeOffset UpdatedAt { get; init; }
    public bool IsManual => GameKey.StartsWith("manual:", StringComparison.Ordinal);
    public string RarityLabel => Rarity switch { 4 => "★★★★", 5 => "★★★★★", _ => "수동 등록" };
    public string ElementDisplayName => ElementKey switch
    {
        "Glacio" or "응결" => "응결",
        "Fusion" or "용융" => "용융",
        "Electro" or "전도" => "전도",
        "Aero" or "기류" => "기류",
        "Spectro" or "회절" => "회절",
        "Havoc" or "인멸" => "인멸",
        _ when GameKey == "wuwa:rover" => "속성 변경 가능",
        _ => ElementKey ?? "미지정"
    };
}
