using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class EchoStatNormalizationRules
{
    public static EchoStatNormalizationResult Normalize(
        string? label,
        string? rawValue,
        int displayOrder = 0)
    {
        if (string.IsNullOrWhiteSpace(label))
            return Failure("에코 스탯 라벨이 비어 있습니다.");
        if (string.IsNullOrWhiteSpace(rawValue))
            return Failure("에코 스탯 원본 값이 비어 있습니다.");
        if (displayOrder < 0)
            return Failure("표시 순서는 0 이상이어야 합니다.");

        var parsed = OcrValueParsingRules.ParseNumericValue(rawValue);
        var statKey = OcrStatLabelRules.TryMapStatKey(label, parsed.Unit);
        if (statKey is null)
            return Failure("알려진 에코 스탯 라벨과 일치하지 않습니다.");

        return new EchoStatNormalizationResult(
            new EchoStatInput
            {
                StatKey = statKey,
                NumericValue = parsed.Success ? parsed.NumericValue : null,
                RawValue = rawValue,
                Unit = parsed.Unit,
                DisplayOrder = displayOrder
            },
            parsed.Success,
            parsed.Error);
    }

    private static EchoStatNormalizationResult Failure(string error) =>
        new(null, false, error);
}
