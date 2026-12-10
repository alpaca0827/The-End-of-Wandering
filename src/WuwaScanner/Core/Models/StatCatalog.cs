namespace WuwaScanner.Core.Models;

public enum StatCategory
{
    Basic,
    Combat,
    DamageBonus,
    Other
}

/// <summary>
/// A single numeric value read from the game. RawValue is kept verbatim so a value is never
/// re-invented from a rounded number. NumericValue stays null when the raw text cannot be parsed.
/// </summary>
public sealed class StatValue
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public double? NumericValue { get; set; }
    public string? RawValue { get; set; }
    public string Unit { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Source { get; set; } = "ocr";

    public bool IsPercent => Unit == "%";

    public string DisplayValue
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(RawValue))
            {
                var raw = RawValue!;
                if (IsPercent && !raw.TrimEnd().EndsWith('%') && !raw.Contains('％'))
                {
                    return raw.TrimEnd() + "%";
                }

                return raw;
            }

            if (NumericValue is null) return "—";
            return NumericValue.Value.ToString(IsPercent ? "0.0##" : "0.##") + Unit;
        }
    }

    public StatValue Clone() => new()
    {
        Key = Key,
        Label = Label,
        NumericValue = NumericValue,
        RawValue = RawValue,
        Unit = Unit,
        Confidence = Confidence,
        Source = Source
    };
}

public sealed record StatDefinition(
    string Key,
    string Label,
    StatCategory Category,
    bool IsPercent,
    string[] Aliases);

/// <summary>
/// Canonical keys and Korean labels. Aliases include both Korean and English UI variants.
/// </summary>
public static class StatCatalog
{
    public static readonly StatDefinition Hp = new(
        "hp", "생명력", StatCategory.Basic, false,
        new[] { "HP", "생명력", "최대생명력", "체력", "MaxHP" });

    public static readonly StatDefinition Atk = new(
        "atk", "공격력", StatCategory.Basic, false,
        new[] { "공격력", "ATK", "Attack" });

    public static readonly StatDefinition Def = new(
        "def", "방어력", StatCategory.Basic, false,
        new[] { "방어력", "DEF", "Defense" });

    public static readonly StatDefinition CritRate = new(
        "crit_rate", "치명타 확률", StatCategory.Combat, true,
        new[] { "치명타확률", "치명타율", "크리티컬확률", "크리티컬", "치명확률", "CritRate", "Crit Rate", "Critical Rate" });

    public static readonly StatDefinition CritDmg = new(
        "crit_dmg", "치명타 피해", StatCategory.Combat, true,
        new[] { "치명타피해", "치명피해", "크리티컬피해", "CritDMG", "Crit DMG", "Critical DMG", "Crit Damage" });

    public static readonly StatDefinition EnergyRegen = new(
        "energy_regen", "에너지 회복 효율", StatCategory.Combat, true,
        new[] { "에너지회복효율", "에너지회복", "공명효율", "EnergyRegen", "Energy Regen", "Energy Recharge" });

    public static readonly StatDefinition HealingBonus = new(
        "healing_bonus", "치유 보너스", StatCategory.Combat, true,
        new[] { "치유보너스", "치료보너스", "HealingBonus", "Healing Bonus" });

    public static readonly StatDefinition BasicAtkBonus = new(
        "basic_atk_bonus", "일반 공격 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "일반공격피해보너스", "일반공격피해", "BasicAttackDMGBonus", "Basic Attack DMG Bonus", "Basic ATK DMG Bonus" });

    public static readonly StatDefinition HeavyAtkBonus = new(
        "heavy_atk_bonus", "강공격 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "강공격피해보너스", "강공격피해", "HeavyAttackDMGBonus", "Heavy Attack DMG Bonus", "Heavy ATK DMG Bonus" });

    public static readonly StatDefinition SkillBonus = new(
        "skill_bonus", "공명 스킬 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "공명스킬피해보너스", "스킬피해보너스", "공명스킬피해", "ResonanceSkillDMGBonus", "Resonance Skill DMG Bonus" });

    public static readonly StatDefinition LiberationBonus = new(
        "liberation_bonus", "공명 해방 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "공명해방피해보너스", "해방피해보너스", "공명해방피해", "ResonanceLiberationDMGBonus", "Resonance Liberation DMG Bonus" });

    public static readonly StatDefinition GlacioBonus = new(
        "glacio_bonus", "응결 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "응결피해보너스", "응결피해", "GlacioDMGBonus", "Glacio DMG Bonus" });

    public static readonly StatDefinition FusionBonus = new(
        "fusion_bonus", "용융 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "용융피해보너스", "용융피해", "FusionDMGBonus", "Fusion DMG Bonus" });

    public static readonly StatDefinition ElectroBonus = new(
        "electro_bonus", "전도 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "전도피해보너스", "전도피해", "ElectroDMGBonus", "Electro DMG Bonus" });

    public static readonly StatDefinition AeroBonus = new(
        "aero_bonus", "기류 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "기류피해보너스", "기류피해", "AeroDMGBonus", "Aero DMG Bonus" });

    public static readonly StatDefinition SpectroBonus = new(
        "spectro_bonus", "회절 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "회절피해보너스", "회절피해", "SpectroDMGBonus", "Spectro DMG Bonus" });

    public static readonly StatDefinition HavocBonus = new(
        "havoc_bonus", "인멸 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "인멸피해보너스", "인멸피해", "HavocDMGBonus", "Havoc DMG Bonus" });

    public static readonly StatDefinition ElementBonus = new(
        "element_bonus", "속성 피해 보너스", StatCategory.DamageBonus, true,
        new[] { "속성피해보너스", "속성피해", "ElementDMGBonus", "Elemental DMG Bonus" });

    public static IReadOnlyList<StatDefinition> All { get; } = new[]
    {
        Hp, Atk, Def, CritRate, CritDmg, EnergyRegen, HealingBonus,
        BasicAtkBonus, HeavyAtkBonus, SkillBonus, LiberationBonus,
        GlacioBonus, FusionBonus, ElectroBonus, AeroBonus, SpectroBonus, HavocBonus,
        ElementBonus
    };

    /// <summary>Aliases are checked longest-first so "일반 공격 피해 보너스" is not seen as a plain attack stat.</summary>
    public static IReadOnlyList<StatDefinition> OrderedByAliasLength { get; } = All
        .OrderByDescending(d => d.Aliases.Max(a => a.Length))
        .ToArray();

    public static StatDefinition? Find(string key) =>
        All.FirstOrDefault(d => string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase));

    public static string CategoryLabel(StatCategory category) => category switch
    {
        StatCategory.Basic => "기본 능력치",
        StatCategory.Combat => "전투 능력치",
        StatCategory.DamageBonus => "피해 보너스",
        _ => "기타 능력치"
    };
}
