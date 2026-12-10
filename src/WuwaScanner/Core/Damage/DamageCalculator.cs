using System.Globalization;

namespace WuwaScanner.Core.Damage;

/// <summary>
/// Inputs for the damage formula the user supplied:
///   D = ATK x (1 + B + S x R) x C / 2
///   ATK = baseATK x (1 + ATK%) + flatATK
///   C = critRate x critDMG + (1 - critRate), or critDMG when critRate > 100%
/// Percent values are entered as percentages (40 means 40%) and converted to fractions here.
/// </summary>
public sealed class DamageInputs
{
    public double BaseAtk { get; set; }
    public double AtkPercent { get; set; }
    public double FlatAtk { get; set; }

    /// <summary>B: elemental damage bonus (속성 피해 증가).</summary>
    public double ElementBonus { get; set; }

    /// <summary>S: damage bonus (피해 증가).</summary>
    public double DamageBonus { get; set; }

    /// <summary>R: skill damage correction (스킬 피해 보정값). 1 = 100%.</summary>
    public double SkillCorrection { get; set; } = 1.0;

    public double CritRate { get; set; }
    public double CritDamage { get; set; }

    public DamageInputs Clone() => (DamageInputs)MemberwiseClone();
}

public sealed class DamageResult
{
    public required DamageInputs Inputs { get; init; }
    public double FinalAtk { get; init; }
    public double CritExpectation { get; init; }
    public double Damage { get; init; }
    public double CritRateFraction { get; init; }
    public bool CritRateOvercap { get; init; }
    public double NonCritDamage { get; init; }
    public double CritDamage { get; init; }

    public string FinalAtkText => FinalAtk.ToString("#,0.##", CultureInfo.InvariantCulture);
    public string DamageText => Damage.ToString("#,0.##", CultureInfo.InvariantCulture);
    public string CritExpectationText => CritExpectation.ToString("0.000##", CultureInfo.InvariantCulture);
    public string CritRatePercentText => (CritRateFraction * 100).ToString("0.0##", CultureInfo.InvariantCulture) + "%";
}

public sealed class SubstatOption
{
    public required string Name { get; init; }
    public double AtkPercent { get; set; }
    public double FlatAtk { get; set; }
    public double ElementBonus { get; set; }
    public double DamageBonus { get; set; }
    public double SkillCorrection { get; set; }
    public double CritRate { get; set; }
    public double CritDamage { get; set; }
}

public sealed record SubstatEfficiency(
    string Name,
    double Damage,
    double Delta,
    double EfficiencyPercent,
    bool IsBest);

public sealed record EchoSwapResult(
    double BeforeDamage,
    double AfterDamage,
    double IncreasePercent)
{
    public bool IsIncrease => IncreasePercent > 0;
    public string IncreaseText => (IncreasePercent >= 0 ? "+" : string.Empty) +
                                  IncreasePercent.ToString("0.00", CultureInfo.InvariantCulture) + "%";
}

public static class DamageCalculator
{
    /// <summary>ATK = baseATK x (1 + ATK%) + flatATK. ATK% is a percentage such as 40.</summary>
    public static double ComputeAtk(double baseAtk, double atkPercent, double flatAtk)
    {
        var fraction = SanitizePercent(atkPercent) / 100.0;
        return Math.Max(0, baseAtk) * (1 + fraction) + Math.Max(0, flatAtk);
    }

    /// <summary>C = critRate x critDMG + (1 - critRate). Over 100% crit rate uses critDMG only.</summary>
    public static double ComputeCritExpectation(double critRate, double critDamage, out bool overcap)
    {
        var rate = SanitizePercent(critRate) / 100.0;
        var damage = SanitizePercent(critDamage) / 100.0;
        overcap = rate > 1.0;
        if (overcap) return Math.Max(0, damage);
        return Math.Max(0, rate) * Math.Max(0, damage) + (1 - Math.Clamp(rate, 0, 1));
    }

    public static DamageResult Compute(DamageInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        var atk = ComputeAtk(inputs.BaseAtk, inputs.AtkPercent, inputs.FlatAtk);
        var crit = ComputeCritExpectation(inputs.CritRate, inputs.CritDamage, out var overcap);
        var element = SanitizePercent(inputs.ElementBonus) / 100.0;
        var bonus = SanitizePercent(inputs.DamageBonus) / 100.0;
        var skill = Math.Max(0, inputs.SkillCorrection);
        var multiplier = 1 + element + bonus * skill;
        var damage = atk * multiplier * crit / 2.0;

        return new DamageResult
        {
            Inputs = inputs.Clone(),
            FinalAtk = atk,
            CritExpectation = crit,
            CritRateFraction = Math.Clamp(SanitizePercent(inputs.CritRate) / 100.0, 0, double.MaxValue),
            CritRateOvercap = overcap,
            Damage = damage,
            NonCritDamage = atk * multiplier / 2.0,
            CritDamage = atk * multiplier * (Math.Max(0, SanitizePercent(inputs.CritDamage) / 100.0)) / 2.0
        };
    }

    /// <summary>증가율(%) = (교체 후 데미지 - 기존 데미지) / 기존 데미지 x 100.</summary>
    public static EchoSwapResult ComputeEchoSwap(double beforeDamage, double afterDamage)
    {
        if (beforeDamage <= 0)
        {
            return new EchoSwapResult(beforeDamage, afterDamage, 0);
        }

        var increase = (afterDamage - beforeDamage) / beforeDamage * 100.0;
        return new EchoSwapResult(beforeDamage, afterDamage, increase);
    }

    /// <summary>
    /// Adds one substat at a time to the base inputs and ranks each by
    /// ΔD(option) / ΔD(best option) x 100. Returns an empty list when no option raises damage.
    /// </summary>
    public static IReadOnlyList<SubstatEfficiency> ComputeSubstatEfficiency(
        DamageInputs baseInputs, IEnumerable<SubstatOption> options)
    {
        ArgumentNullException.ThrowIfNull(baseInputs);
        ArgumentNullException.ThrowIfNull(options);

        var baseline = Compute(baseInputs).Damage;
        var rows = options
            .Select(option =>
            {
                var changed = Apply(baseInputs, option);
                var damage = Compute(changed).Damage;
                return new { option.Name, Damage = damage, Delta = damage - baseline };
            })
            .ToList();

        var maxDelta = rows.Count == 0 ? 0 : rows.Max(r => r.Delta);
        if (maxDelta <= 1e-9)
        {
            return rows
                .Select(r => new SubstatEfficiency(r.Name, r.Damage, r.Delta, 0, false))
                .ToList();
        }

        return rows
            .Select(r => new SubstatEfficiency(
                r.Name,
                r.Damage,
                r.Delta,
                r.Delta / maxDelta * 100.0,
                Math.Abs(r.Delta - maxDelta) < 1e-9))
            .OrderByDescending(r => r.EfficiencyPercent)
            .ToList();
    }

    public static DamageInputs Apply(DamageInputs baseInputs, SubstatOption option)
    {
        var changed = baseInputs.Clone();
        changed.AtkPercent += option.AtkPercent;
        changed.FlatAtk += option.FlatAtk;
        changed.ElementBonus += option.ElementBonus;
        changed.DamageBonus += option.DamageBonus;
        changed.SkillCorrection += option.SkillCorrection;
        changed.CritRate += option.CritRate;
        changed.CritDamage += option.CritDamage;
        return changed;
    }

    private static double SanitizePercent(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0 : value;
}
