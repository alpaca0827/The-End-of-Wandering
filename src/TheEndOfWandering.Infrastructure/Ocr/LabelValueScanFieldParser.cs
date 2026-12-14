using System.Text.RegularExpressions;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Ocr;

/// <summary>
/// 화면 좌표나 게임별 StatKey 매핑을 추측하지 않는 보수적인 "라벨 값" 파서.
/// FieldKey에는 OCR로 읽은 라벨 원문(공백 정리)만 담고, 실제 스탯 키 매핑은 이후 단계에서 수행한다.
/// </summary>
public sealed partial class LabelValueScanFieldParser : IScanFieldParser
{
    // 라벨 뒤에 오는 숫자 토큰(공백 포함 숫자, 구분 기호, 부호, 퍼센트)을 분리한다.
    [GeneratedRegex(@"^(?<label>.*?[^\d\s.,+\-%％/])\s*(?<value>[+\-]?\d[\d\s.,]*\s*[%％]?)$")]
    private static partial Regex LabelValuePattern();

    [GeneratedRegex(@"^[+\-]?\d[\d\s.,]*\s*[%％]?$")]
    private static partial Regex ValueOnlyPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    public IReadOnlyList<ScanFieldCandidate> Parse(
        ScanScreenType screenType,
        IReadOnlyList<OcrTextBlock> textBlocks)
    {
        ArgumentNullException.ThrowIfNull(textBlocks);
        if (screenType == ScanScreenType.Unknown)
            return Array.Empty<ScanFieldCandidate>();

        var candidates = new List<ScanFieldCandidate>();
        for (var i = 0; i < textBlocks.Count; i++)
        {
            var block = textBlocks[i];
            var text = block?.Text?.Trim() ?? string.Empty;
            if (text.Length == 0)
                continue;

            var match = LabelValuePattern().Match(text);
            if (match.Success)
            {
                candidates.Add(CreateCandidate(match.Groups["label"].Value, match.Groups["value"].Value,
                    block!.Bounds, block.Confidence));
                continue;
            }

            // 라벨만 있는 블록 바로 뒤에 값만 있는 블록이 오면 한 쌍으로 본다.
            if (!ValueOnlyPattern().IsMatch(text) && i + 1 < textBlocks.Count)
            {
                var next = textBlocks[i + 1];
                var nextText = next?.Text?.Trim() ?? string.Empty;
                if (ValueOnlyPattern().IsMatch(nextText))
                {
                    candidates.Add(CreateCandidate(text, nextText, Union(block!.Bounds, next!.Bounds),
                        MinConfidence(block.Confidence, next.Confidence)));
                    i++;
                }
            }
        }

        return candidates;
    }

    private static ScanFieldCandidate CreateCandidate(string label, string rawValue, TextBounds? bounds, double? confidence)
    {
        var trimmedValue = rawValue.Trim();
        var parsed = OcrValueParsingRules.ParseNumericValue(trimmedValue);
        return new ScanFieldCandidate
        {
            FieldKey = Whitespace().Replace(label.Trim(), " "),
            RawValue = trimmedValue,
            ParsedValue = parsed.NumericValue,
            Unit = parsed.Unit,
            Bounds = bounds,
            Confidence = confidence,
            ValidationMessages = parsed.Error is null ? Array.Empty<string>() : new[] { parsed.Error }
        };
    }

    private static TextBounds? Union(TextBounds? a, TextBounds? b)
    {
        if (a is null || b is null)
            return null;
        var left = Math.Min(a.Value.X, b.Value.X);
        var top = Math.Min(a.Value.Y, b.Value.Y);
        var right = Math.Max(a.Value.X + a.Value.Width, b.Value.X + b.Value.Width);
        var bottom = Math.Max(a.Value.Y + a.Value.Height, b.Value.Y + b.Value.Height);
        return new TextBounds(left, top, right - left, bottom - top);
    }

    private static double? MinConfidence(double? a, double? b) =>
        a is null || b is null ? null : Math.Min(a.Value, b.Value);
}
