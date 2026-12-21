using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Computes an exact probability distribution for caller-supplied substat
/// assumptions. The rule intentionally contains no official game rate table;
/// results describe only the configured model and must not be presented as
/// verified in-game probabilities.
/// </summary>
public static class EchoSubstatProbabilityRules
{
    public const string ModelVersion = "user-assumption-v1";
    public const int MaximumCandidateTypeCount = 100;
    public const int MaximumAdditionalDrawCount = 100;
    public const double MaximumTypeWeight = 1_000_000_000;

    public static EchoSubstatProbabilityResult Calculate(EchoSubstatProbabilityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validate(request);

        var targetWeights = request.TargetTypeWeight;
        var otherWeights = request.OtherTypeWeight;
        var drawCount = request.AdditionalDrawCount;
        var probabilities = new double[drawCount + 1];

        if (request.AllowDuplicateTypes)
        {
            var totalWeight = request.TargetTypeCount * targetWeights +
                              (request.CandidateTypeCount - request.TargetTypeCount) * otherWeights;
            if (!double.IsFinite(totalWeight) || totalWeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(request), "가중치 합계가 유효한 범위를 벗어났습니다.");
            var hitProbability = request.TargetTypeCount * targetWeights / totalWeight;
            hitProbability = Math.Clamp(hitProbability, 0, 1);

            probabilities[0] = 1;
            for (var draw = 0; draw < drawCount; draw++)
            {
                for (var hits = draw + 1; hits >= 0; hits--)
                {
                    var stay = hits <= draw ? probabilities[hits] * (1 - hitProbability) : 0;
                    var advance = hits > 0 ? probabilities[hits - 1] * hitProbability : 0;
                    probabilities[hits] = stay + advance;
                }
            }
        }
        else
        {
            var remainingTargets = request.TargetTypeCount - request.ExistingTargetCount;
            var remainingOthers = (request.CandidateTypeCount - request.TargetTypeCount) -
                                  (request.ExistingSubstatCount - request.ExistingTargetCount);

            probabilities[0] = 1;
            for (var draw = 0; draw < drawCount; draw++)
            {
                var next = new double[drawCount + 1];
                for (var hits = 0; hits <= draw; hits++)
                {
                    var probability = probabilities[hits];
                    if (probability <= 0)
                        continue;
                    var others = draw - hits;
                    var remainingTargetWeight = (remainingTargets - hits) * targetWeights;
                    var remainingOtherWeight = (remainingOthers - others) * otherWeights;
                    var totalWeight = remainingTargetWeight + remainingOtherWeight;
                    if (totalWeight <= 0 || !double.IsFinite(totalWeight))
                        throw new InvalidOperationException("추첨 단계의 가중치 합계가 유효하지 않습니다.");

                    if (remainingTargets - hits > 0)
                        next[hits + 1] += probability * (remainingTargetWeight / totalWeight);
                    if (remainingOthers - others > 0)
                        next[hits] += probability * (remainingOtherWeight / totalWeight);
                }
                probabilities = next;
            }
        }

        var outcomes = new List<EchoSubstatProbabilityOutcome>(drawCount + 1);
        double expected = 0;
        double atLeastRequired = 0;
        for (var hits = 0; hits <= drawCount; hits++)
        {
            var probability = Math.Clamp(probabilities[hits], 0, 1);
            if (probability < 1e-15)
                probability = 0;
            outcomes.Add(new EchoSubstatProbabilityOutcome(hits, probability));
            expected += hits * probability;
            if (hits >= request.RequiredAdditionalTargetHits)
                atLeastRequired += probability;
        }

        return new EchoSubstatProbabilityResult
        {
            ModelVersion = ModelVersion,
            ProbabilityAtLeastRequired = Math.Clamp(atLeastRequired, 0, 1),
            ExpectedAdditionalTargetHits = expected,
            Distribution = outcomes
        };
    }

    private static void Validate(EchoSubstatProbabilityRequest request)
    {
        if (request.CandidateTypeCount is < 1 or > MaximumCandidateTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                $"후보 부옵션 종류 수는 1~{MaximumCandidateTypeCount} 범위여야 합니다.");
        if (request.TargetTypeCount < 1 || request.TargetTypeCount > request.CandidateTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "목표 부옵션 종류 수는 1 이상, 전체 후보 종류 수 이하여야 합니다.");
        if (request.ExistingSubstatCount < 0 || request.ExistingSubstatCount > request.CandidateTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "이미 확보한 부옵션 수는 0 이상, 전체 후보 종류 수 이하여야 합니다.");
        if (request.ExistingTargetCount < 0 || request.ExistingTargetCount > request.TargetTypeCount ||
            request.ExistingTargetCount > request.ExistingSubstatCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "확보한 목표 부옵션 수는 0 이상이며 목표 종류 수와 확보한 부옵션 수 이하여야 합니다.");
        if (request.ExistingSubstatCount - request.ExistingTargetCount >
            request.CandidateTypeCount - request.TargetTypeCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "확보한 비목표 부옵션 수가 전체 비목표 후보 종류 수를 초과합니다.");

        if (request.AdditionalDrawCount < 1 || request.AdditionalDrawCount > MaximumAdditionalDrawCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                $"추가로 뽑을 부옵션 수는 1~{MaximumAdditionalDrawCount} 범위여야 합니다.");
        if (!request.AllowDuplicateTypes &&
            request.AdditionalDrawCount > request.CandidateTypeCount - request.ExistingSubstatCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "중복 없는 추첨에서 추가 추첨 횟수는 남은 후보 종류 수를 초과할 수 없습니다.");
        if (request.RequiredAdditionalTargetHits < 1 ||
            request.RequiredAdditionalTargetHits > request.AdditionalDrawCount)
            throw new ArgumentOutOfRangeException(nameof(request),
                "필요한 추가 목표 적중 수는 1 이상, 추가 추첨 횟수 이하여야 합니다.");

        ValidateWeight(request.TargetTypeWeight, nameof(request.TargetTypeWeight), "목표 가중치");
        ValidateWeight(request.OtherTypeWeight, nameof(request.OtherTypeWeight), "비목표 가중치");
    }

    private static void ValidateWeight(double value, string parameterName, string label)
    {
        if (!double.IsFinite(value) || value <= 0 || value > MaximumTypeWeight)
            throw new ArgumentOutOfRangeException(parameterName, $"{label}는 0보다 크고 {MaximumTypeWeight:G0} 이하인 유한한 숫자여야 합니다.");
    }
}
