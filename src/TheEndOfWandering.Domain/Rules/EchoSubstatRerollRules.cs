using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Simulates a hypothetical substat reroll from caller-supplied assumptions.
/// Kept substats stay fixed; the remaining substats are redrawn using the same
/// user-assumption model as <see cref="EchoSubstatProbabilityRules"/>. No
/// official game tuner rule or probability table is embedded, and nothing is
/// persisted or applied to game state.
/// </summary>
public static class EchoSubstatRerollRules
{
    public const string ModelVersion = "user-assumption-reroll-v1";

    public static EchoSubstatRerollResult Calculate(EchoSubstatRerollRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(request);

        var keptTotal = request.KeptTargetCount + request.KeptOtherCount;
        var rerollCount = request.ExistingSubstatCount - keptTotal;
        var drawRequest = new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = request.CandidateTypeCount,
            TargetTypeCount = request.TargetTypeCount,
            ExistingSubstatCount = keptTotal,
            ExistingTargetCount = request.KeptTargetCount,
            AdditionalDrawCount = rerollCount,
            RequiredAdditionalTargetHits = 1,
            AllowDuplicateTypes = request.AllowDuplicateTypes,
            TargetTypeWeight = request.TargetTypeWeight,
            OtherTypeWeight = request.OtherTypeWeight
        };
        var drawResult = EchoSubstatProbabilityRules.Calculate(drawRequest);

        var finalProbabilities = new double[request.ExistingSubstatCount + 1];
        foreach (var outcome in drawResult.Distribution)
        {
            var finalTargets = request.KeptTargetCount + outcome.TargetHits;
            if (finalTargets < 0 || finalTargets >= finalProbabilities.Length)
                continue;
            finalProbabilities[finalTargets] += outcome.Probability;
        }

        var outcomes = new List<EchoSubstatRerollOutcome>(finalProbabilities.Length);
        double expectedFinal = 0;
        double atLeastRequired = 0;
        for (var finalTargets = 0; finalTargets < finalProbabilities.Length; finalTargets++)
        {
            var probability = Math.Clamp(finalProbabilities[finalTargets], 0, 1);
            if (probability < 1e-15)
                probability = 0;
            outcomes.Add(new EchoSubstatRerollOutcome(finalTargets, probability));
            expectedFinal += finalTargets * probability;
            if (finalTargets >= request.RequiredFinalTargetCount)
                atLeastRequired += probability;
        }

        return new EchoSubstatRerollResult
        {
            ModelVersion = ModelVersion,
            KeptTargetCount = request.KeptTargetCount,
            RerollCount = rerollCount,
            ProbabilityAtLeastRequiredFinalTargets = Math.Clamp(atLeastRequired, 0, 1),
            ExpectedFinalTargetCount = expectedFinal,
            ExpectedNetTargetChange = expectedFinal - request.ExistingTargetCount,
            FinalTargetDistribution = outcomes
        };
    }

    private static void Validate(EchoSubstatRerollRequest request)
    {
        if (request.CandidateTypeCount is < 1 or > EchoSubstatProbabilityRules.MaximumCandidateTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                $"후보 부옵션 종류 수는 1~{EchoSubstatProbabilityRules.MaximumCandidateTypeCount} 범위여야 합니다.");
        if (request.TargetTypeCount < 1 || request.TargetTypeCount > request.CandidateTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "목표 부옵션 종류 수는 1 이상, 전체 후보 종류 수 이하여야 합니다.");
        if (request.ExistingSubstatCount < 1 || request.ExistingSubstatCount > request.CandidateTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "현재 확보한 부옵션 수는 1 이상, 전체 후보 종류 수 이하여야 합니다.");
        if (request.ExistingTargetCount < 0 || request.ExistingTargetCount > request.TargetTypeCount ||
            request.ExistingTargetCount > request.ExistingSubstatCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "현재 목표 부옵션 수는 0 이상이며 목표 종류 수와 현재 부옵션 수 이하여야 합니다.");
        if (request.ExistingSubstatCount - request.ExistingTargetCount >
            request.CandidateTypeCount - request.TargetTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "현재 비목표 부옵션 수가 전체 비목표 후보 종류 수를 초과합니다.");

        if (request.KeptTargetCount < 0 || request.KeptTargetCount > request.ExistingTargetCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "유지할 목표 부옵션 수는 0 이상, 현재 목표 부옵션 수 이하여야 합니다.");
        var existingOtherCount = request.ExistingSubstatCount - request.ExistingTargetCount;
        if (request.KeptOtherCount < 0 || request.KeptOtherCount > existingOtherCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "유지할 비목표 부옵션 수는 0 이상, 현재 비목표 부옵션 수 이하여야 합니다.");
        var keptTotal = request.KeptTargetCount + request.KeptOtherCount;
        var rerollCount = request.ExistingSubstatCount - keptTotal;
        if (rerollCount < 1)
            throw new ArgumentOutOfRangeException(nameof(request),
                "가상 재추첨을 하려면 최소 1개의 부옵션을 교체 대상으로 남겨야 합니다.");
        if (rerollCount > EchoSubstatProbabilityRules.MaximumAdditionalDrawCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                $"가상 재추첨 수는 1~{EchoSubstatProbabilityRules.MaximumAdditionalDrawCount} 범위여야 합니다.");

        if (request.RequiredFinalTargetCount < 1 ||
            request.RequiredFinalTargetCount > request.ExistingSubstatCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "최소 도달 목표 부옵션 수는 1 이상, 현재 부옵션 수 이하여야 합니다.");

        ValidateWeight(request.TargetTypeWeight, nameof(request.TargetTypeWeight), "목표 가중치");
        ValidateWeight(request.OtherTypeWeight, nameof(request.OtherTypeWeight), "비목표 가중치");
    }

    private static void ValidateWeight(double value, string parameterName, string label)
    {
        if (!double.IsFinite(value) || value <= 0 || value > EchoSubstatProbabilityRules.MaximumTypeWeight)
            throw new ArgumentOutOfRangeException(parameterName,
                $"{label}는 0보다 크고 {EchoSubstatProbabilityRules.MaximumTypeWeight:G0} 이하인 유한한 숫자여야 합니다.");
    }
}
