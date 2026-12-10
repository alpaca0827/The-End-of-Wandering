using System.Drawing;

namespace WuwaScanner.Core.Models;

public sealed record ElementInfo(string Name, Color Color, string EnglishName, string Hex)
{
    public static readonly ElementInfo Glacio = new("응결", Color.FromArgb(122, 210, 255), "Glacio", "#7AD2FF");
    public static readonly ElementInfo Fusion = new("용융", Color.FromArgb(255, 128, 96), "Fusion", "#FF8060");
    public static readonly ElementInfo Electro = new("전도", Color.FromArgb(193, 146, 255), "Electro", "#C192FF");
    public static readonly ElementInfo Aero = new("기류", Color.FromArgb(105, 226, 178), "Aero", "#69E2B2");
    public static readonly ElementInfo Spectro = new("회절", Color.FromArgb(255, 218, 128), "Spectro", "#FFDA80");
    public static readonly ElementInfo Havoc = new("인멸", Color.FromArgb(233, 109, 235), "Havoc", "#E96DEB");

    public static IReadOnlyList<ElementInfo> All { get; } = new[] { Glacio, Fusion, Electro, Aero, Spectro, Havoc };

    public static ElementInfo? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var trimmed = name.Trim();
        return All.FirstOrDefault(e =>
            string.Equals(e.Name, trimmed, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(e.EnglishName, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public static Color ColorFor(string? name) => Find(name)?.Color ?? Color.FromArgb(138, 151, 163);
}

public static class WeaponTypes
{
    public static readonly string[] All = { "대검", "직검", "권총", "권갑", "증폭기" };

    public static string Normalize(string? weapon)
    {
        if (string.IsNullOrWhiteSpace(weapon)) return string.Empty;
        return weapon.Trim() switch
        {
            "장검" => "대검",
            "건틀릿" or "건틀렛" => "권갑",
            "음감장치" or "음감 장치" => "증폭기",
            "권총" => "권총",
            "직검" => "직검",
            "대검" => "대검",
            "증폭기" => "증폭기",
            var other => other
        };
    }
}
