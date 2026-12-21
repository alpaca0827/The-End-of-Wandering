using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Display names and selectable substat candidates for the stat keys
/// confirmed by OCR label mapping samples. This catalog is presentation and
/// input-helper metadata only. It does not claim to be the complete official
/// in-game substat pool and contains no probability or enhancement rules.
/// </summary>
public static class EchoStatCatalogRules
{
    public const string CatalogVersion = "ocr-label-catalog-v1";

    public static bool IsKnownKey(string? statKey) => TryNormalizeKey(statKey, out _);

    public static string NormalizeKey(string? statKey)
    {
        if (string.IsNullOrWhiteSpace(statKey))
            return "";

        return TryNormalizeKey(statKey, out var normalizedKey)
            ? normalizedKey
            : statKey.Trim();
    }

    /// <summary>
    /// Maps a canonical key, legacy key alias, or Korean display name (ignoring
    /// whitespace and case) to its canonical key. Unknown inputs return false
    /// with the trimmed input preserved so callers can keep legacy keys as-is.
    /// </summary>
    public static bool TryNormalizeKey(string? statKey, out string normalizedKey)
    {
        normalizedKey = "";
        if (string.IsNullOrWhiteSpace(statKey))
            return false;

        var trimmed = statKey.Trim();
        if (CanonicalKeys.TryGetValue(trimmed, out var canonicalKey))
        {
            normalizedKey = canonicalKey;
            return true;
        }

        var compact = RemoveWhitespace(trimmed);
        if (compact.Length > 0 && CanonicalKeys.TryGetValue(compact, out canonicalKey))
        {
            normalizedKey = canonicalKey;
            return true;
        }

        normalizedKey = trimmed;
        return false;
    }

    public static IReadOnlyList<string> GetKnownAliases(string? statKey)
    {
        if (!TryNormalizeKey(statKey, out var canonicalKey))
            return Array.Empty<string>();

        return AliasesByCanonicalKey.TryGetValue(canonicalKey, out var aliases)
            ? aliases
            : Array.Empty<string>();
    }

    private static readonly (string Key, string DisplayName)[] Definitions =
    {
        ("HP", "HP"),
        ("HP_PCT", "HP 백분율"),
        ("ATK", "공격력"),
        ("ATK_PCT", "공격력 백분율"),
        ("DEF", "방어력"),
        ("DEF_PCT", "방어력 백분율"),
        ("CRIT_RATE", "크리티컬"),
        ("CRIT_DMG", "크리티컬 피해"),
        ("ENERGY_REGEN", "공명 효율"),
        ("HEALING_BONUS", "치유 효과 보너스"),
        ("BASIC_ATK_DMG_BONUS", "일반 공격 피해 보너스"),
        ("HEAVY_ATK_DMG_BONUS", "강공격 피해 보너스"),
        ("SKILL_DMG_BONUS", "공명 스킬 피해 보너스"),
        ("LIBERATION_DMG_BONUS", "공명 해방 피해 보너스"),
        ("GLACIO_DMG_BONUS", "응결 피해 보너스"),
        ("FUSION_DMG_BONUS", "용융 피해 보너스"),
        ("ELECTRO_DMG_BONUS", "전도 피해 보너스"),
        ("AERO_DMG_BONUS", "기류 피해 보너스"),
        ("SPECTRO_DMG_BONUS", "회절 피해 보너스"),
        ("HAVOC_DMG_BONUS", "인멸 피해 보너스")
    };

    private static readonly (string Alias, string CanonicalKey)[] KeyAliases =
    {
        ("HEAL_BONUS", "HEALING_BONUS"),
        ("BASIC_ATTACK_DMG", "BASIC_ATK_DMG_BONUS"),
        ("HEAVY_ATTACK_DMG", "HEAVY_ATK_DMG_BONUS"),
        ("SKILL_DMG", "SKILL_DMG_BONUS"),
        ("LIBERATION_DMG", "LIBERATION_DMG_BONUS"),
        ("GLACIO_DMG", "GLACIO_DMG_BONUS"),
        ("FUSION_DMG", "FUSION_DMG_BONUS"),
        ("ELECTRO_DMG", "ELECTRO_DMG_BONUS"),
        ("AERO_DMG", "AERO_DMG_BONUS"),
        ("SPECTRO_DMG", "SPECTRO_DMG_BONUS"),
        ("HAVOC_DMG", "HAVOC_DMG_BONUS")
    };

    private static readonly IReadOnlyList<EchoStatDefinition> CandidateList =
        Definitions.Select(item => new EchoStatDefinition(item.Key, item.DisplayName)).ToArray();

    private static readonly IReadOnlyDictionary<string, string> DisplayNames = BuildDisplayNames();

    private static readonly IReadOnlyDictionary<string, string> CanonicalKeys = BuildCanonicalKeys();

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> AliasesByCanonicalKey =
        BuildAliasesByCanonicalKey();

    /// <summary>
    /// Known stat keys in a stable UI order. All keys must come from
    /// <see cref="OcrStatLabelRules.KnownStatKeys"/>; integration tests enforce
    /// that the two lists stay aligned.
    /// </summary>
    public static IReadOnlyList<EchoStatDefinition> SubstatCandidates => CandidateList;

    public static string Format(string? statKey)
    {
        if (string.IsNullOrWhiteSpace(statKey))
            return "";

        var key = statKey.Trim();
        return DisplayNames.TryGetValue(key, out var displayName)
            ? displayName
            : key.Replace('_', ' ');
    }

    public static string FormatSelection(IEnumerable<string>? statKeys)
    {
        if (statKeys is null)
            return "";

        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var statKey in statKeys)
        {
            if (string.IsNullOrWhiteSpace(statKey))
                continue;
            var formatted = Format(statKey);
            if (formatted.Length > 0 && seen.Add(formatted))
                names.Add(formatted);
        }

        return string.Join(", ", names);
    }

    private static IReadOnlyDictionary<string, string> BuildDisplayNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, displayName) in Definitions)
            names[key] = displayName;
        foreach (var (alias, canonicalKey) in KeyAliases)
            names[alias] = names[canonicalKey];
        return names;
    }

    private static IReadOnlyDictionary<string, string> BuildCanonicalKeys()
    {
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, displayName) in Definitions)
        {
            keys[key] = key;
            var compactDisplayName = RemoveWhitespace(displayName);
            if (compactDisplayName.Length > 0)
                keys[compactDisplayName] = key;
        }

        foreach (var (alias, canonicalKey) in KeyAliases)
            keys[alias] = canonicalKey;
        return keys;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> BuildAliasesByCanonicalKey()
    {
        var aliases = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in KeyAliases.GroupBy(item => item.CanonicalKey, StringComparer.OrdinalIgnoreCase))
            aliases[group.Key] = group.Select(item => item.Alias).ToArray();
        return aliases;
    }

    private static string RemoveWhitespace(string value) =>
        string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
}
