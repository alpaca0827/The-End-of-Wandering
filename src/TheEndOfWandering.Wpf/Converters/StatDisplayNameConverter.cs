using System.Globalization;
using System.Windows.Data;

namespace TheEndOfWandering.Wpf.Converters;

public sealed class StatDisplayNameConverter : IValueConverter
{
    private static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["HP"] = "HP",
        ["ATK"] = "공격력",
        ["DEF"] = "방어력",
        ["ENERGY_REGEN"] = "공명 효율",
        ["CRIT_RATE"] = "크리티컬",
        ["CRIT_DMG"] = "크리티컬 피해",
        ["HEAL_BONUS"] = "치유 효과 보너스",
        ["BASIC_ATTACK_DMG"] = "일반 공격 피해 보너스",
        ["HEAVY_ATTACK_DMG"] = "강공격 피해 보너스",
        ["SKILL_DMG"] = "공명 스킬 피해 보너스",
        ["LIBERATION_DMG"] = "공명 해방 피해 보너스",
        ["AERO_DMG"] = "기류 피해 보너스",
        ["GLACIO_DMG"] = "응결 피해 보너스",
        ["FUSION_DMG"] = "용융 피해 보너스",
        ["ELECTRO_DMG"] = "전도 피해 보너스",
        ["SPECTRO_DMG"] = "회절 피해 보너스",
        ["HAVOC_DMG"] = "인멸 피해 보너스"
    };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value?.ToString();
        if (key is null)
            return "";

        return Names.TryGetValue(key, out var name) ? name : key.Replace('_', ' ');
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
