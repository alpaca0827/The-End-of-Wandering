using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class BuildMetadataComparisonRules
{
    public static IReadOnlyList<BuildMetadataComparison> Compare(BuildRecord imported, BuildRecord confirmed)
    {
        ArgumentNullException.ThrowIfNull(imported);
        ArgumentNullException.ThrowIfNull(confirmed);

        BuildRules.ValidateMetadata(imported.Level, imported.Ascension, imported.ResonanceChain);
        BuildRules.ValidateMetadata(confirmed.Level, confirmed.Ascension, confirmed.ResonanceChain);

        return new[]
        {
            Create("게임 버전", imported.GameVersion, confirmed.GameVersion),
            Create("레벨", Format(imported.Level), Format(confirmed.Level)),
            Create("돌파", Format(imported.Ascension), Format(confirmed.Ascension)),
            Create("공명 체인", Format(imported.ResonanceChain), Format(confirmed.ResonanceChain))
        };
    }

    private static BuildMetadataComparison Create(string field, string? imported, string? confirmed)
    {
        var left = string.IsNullOrWhiteSpace(imported) ? "—" : imported.Trim();
        var right = string.IsNullOrWhiteSpace(confirmed) ? "—" : confirmed.Trim();
        var result = string.Equals(left, right, StringComparison.OrdinalIgnoreCase) ? "일치" : "값 차이";
        return new BuildMetadataComparison(field, left, right, result);
    }

    private static string? Format(int? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
