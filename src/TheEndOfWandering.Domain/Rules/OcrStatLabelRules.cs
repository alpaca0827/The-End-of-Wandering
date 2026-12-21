namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// 한국어 게임 화면의 OCR 라벨을 스탯 키로 바꾸는 규칙.
/// 근거: 속성 상세정보 / 에코 / 에코 상세 화면 샘플(2026-12-14).
/// 부분 일치는 하지 않는다. "크리티컬"과 "크리티컬 피해"처럼 접두어가 겹치는 라벨이 있고,
/// 영상 자막 등 잡음이 섞일 수 있으므로 공백을 제거한 라벨이 정확히 일치할 때만 매핑한다.
/// </summary>
public static class OcrStatLabelRules
{
    // HP/공격력/방어력은 단위에 따라 고정값과 백분율 키가 갈린다(에코 부옵션: "공격력 150" vs "HP 10.1%").
    private static readonly Dictionary<string, (string Flat, string Percent)> UnitDependent =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["HP"] = ("HP", "HP_PCT"),
            ["생명력"] = ("HP", "HP_PCT"),
            ["공격력"] = ("ATK", "ATK_PCT"),
            ["방어력"] = ("DEF", "DEF_PCT"),
        };

    private static readonly Dictionary<string, string> PercentOnly =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["HP백분율"] = "HP_PCT",
            ["공격력백분율"] = "ATK_PCT",
            ["방어력백분율"] = "DEF_PCT",
            ["크리티컬"] = "CRIT_RATE",
            ["치명타확률"] = "CRIT_RATE",
            ["크리티컬피해"] = "CRIT_DMG",
            ["치명타피해"] = "CRIT_DMG",
            ["공명효율"] = "ENERGY_REGEN",
            ["치유보너스"] = "HEALING_BONUS",
            ["일반공격피해보너스"] = "BASIC_ATK_DMG_BONUS",
            ["강공격피해보너스"] = "HEAVY_ATK_DMG_BONUS",
            ["공명스킬피해보너스"] = "SKILL_DMG_BONUS",
            ["공명해방피해보너스"] = "LIBERATION_DMG_BONUS",
            ["응결피해보너스"] = "GLACIO_DMG_BONUS",
            ["용융피해보너스"] = "FUSION_DMG_BONUS",
            ["용용피해보너스"] = "FUSION_DMG_BONUS", // 실제 Tesseract 샘플에서 '융'을 '용'으로 자주 오인식
            ["전도피해보너스"] = "ELECTRO_DMG_BONUS",
            ["기류피해보너스"] = "AERO_DMG_BONUS",
            ["회절피해보너스"] = "SPECTRO_DMG_BONUS",
            ["인멸피해보너스"] = "HAVOC_DMG_BONUS",
        };

    /// <summary>
    /// Stat keys produced by the exact OCR label mappings above. This is a
    /// label-mapping catalog, not a claim about the complete in-game substat
    /// pool or its probability table.
    /// </summary>
    public static IReadOnlyCollection<string> KnownStatKeys { get; } = UnitDependent.Values
        .SelectMany(pair => new[] { pair.Flat, pair.Percent })
        .Concat(PercentOnly.Values)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    /// <summary>
    /// 매핑할 수 없으면 null. 백분율 전용 스탯에 % 단위가 없으면 OCR 누락 가능성이 있어 null을 반환한다.
    /// 실제 화면에서는 스탯 아이콘이 "© HP", "※ 공격력", "9 HP", "슈 크리티컬"처럼 라벨 앞 잡음으로 읽히므로,
    /// 앞쪽의 기호와 2글자 이하 토큰(최대 2개)을 제거한 뒤에도 정확히 일치해야 매핑한다.
    /// </summary>
    public static string? TryMapStatKey(string? label, string? unit)
    {
        if (string.IsNullOrWhiteSpace(label))
            return null;

        var tokens = label.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        for (var dropped = 0; dropped <= 2 && tokens.Count > 0; dropped++)
        {
            var key = string.Concat(tokens).TrimStart(c => !char.IsLetter(c));
            var mapped = MapExact(key, unit == "%");
            if (mapped is not null)
                return mapped;
            // 3글자 이상 토큰은 실제 단어일 수 있으므로 버리지 않는다("크리티컬 피해" → "피해" 오매핑 방지).
            if (tokens.Count == 1 || tokens[0].Length > 2)
                break;
            tokens.RemoveAt(0);
        }

        return null;
    }

    private static string? MapExact(string key, bool isPercent)
    {
        if (key.Length == 0)
            return null;
        if (UnitDependent.TryGetValue(key, out var pair))
            return isPercent ? pair.Percent : pair.Flat;
        if (PercentOnly.TryGetValue(key, out var statKey))
            return isPercent ? statKey : null;
        return null;
    }

    private static string TrimStart(this string value, Func<char, bool> predicate)
    {
        var index = 0;
        while (index < value.Length && predicate(value[index]))
            index++;
        return value[index..];
    }
}
