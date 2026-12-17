using System.Text.RegularExpressions;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Ocr;

/// <summary>
/// 보수적인 "라벨 값" 파서. FieldKey에는 OCR 라벨 원문(공백 정리)만 담고 스탯 키 매핑은 별도 규칙에서 한다.
/// Tesseract는 같은 행의 라벨과 값을 별도 블록으로, 순서도 섞어서 돌려주는 경우가 많다(실제 샘플 확인).
/// 그래서 영역 정보가 있으면 "같은 행 + 라벨 오른쪽의 가장 가까운 값"으로 짝을 짓고,
/// 영역 정보가 없을 때만 입력 순서(라벨 바로 다음 값)로 짝을 짓는다.
/// </summary>
public sealed partial class LabelValueScanFieldParser : IScanFieldParser
{
    // 라벨 뒤에 오는 숫자 토큰을 분리한다. 라벨이 '/'로 끝나면("Lv. 80/80") 분리하지 않는다.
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
        if (!Enum.IsDefined(screenType))
            throw new ArgumentOutOfRangeException(nameof(screenType), screenType, "정의되지 않은 스캔 화면 유형입니다.");
        if (screenType == ScanScreenType.Unknown)
            return Array.Empty<ScanFieldCandidate>();

        var blocks = textBlocks
            .Where(b => b is not null && !string.IsNullOrWhiteSpace(b.Text))
            .Select(b => new OcrTextBlock
            {
                Text = b.Text.Trim(),
                Bounds = IsValidBounds(b.Bounds) ? b.Bounds : null,
                Confidence = IsValidConfidence(b.Confidence) ? b.Confidence : null
            })
            .ToList();

        var results = new List<(int Order, ScanFieldCandidate Candidate)>();
        var labels = new List<(int Index, OcrTextBlock Block)>();
        var values = new List<(int Index, OcrTextBlock Block)>();

        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (ValueOnlyPattern().IsMatch(block.Text))
            {
                values.Add((i, block));
                continue;
            }

            var match = LabelValuePattern().Match(block.Text);
            if (match.Success)
                results.Add((i, CreateCandidate(match.Groups["label"].Value, match.Groups["value"].Value, block.Bounds, block.Confidence)));
            else
                labels.Add((i, block));
        }

        // 블록마다 좌표 제공 여부가 다를 수 있으므로 전체 입력이 아닌 각 쌍 단위로 판단한다.
        // 두 블록 모두 좌표가 있으면 같은 행/오른쪽 조건을 적용하고, 좌표가 부족할 때만
        // 바로 다음 입력 블록을 보수적인 대체 규칙으로 사용한다.
        // 짝 후보 전체를 모은 뒤 가장 가까운 쌍부터 확정한다. 라벨 순서대로 고르면
        // 라벨 앞 아이콘 잡음 블록("@")이 진짜 라벨("공명효율")보다 먼저 값을 가져갈 수 있다.
        var pairs = new List<(double Distance, int Label, int Value)>();
        for (var li = 0; li < labels.Count; li++)
        {
            for (var vi = 0; vi < values.Count; vi++)
            {
                var labelBounds = labels[li].Block.Bounds;
                var valueBounds = values[vi].Block.Bounds;
                double? distance = labelBounds is not null && valueBounds is not null
                    ? SameRowGap(labelBounds.Value, valueBounds.Value)
                    : values[vi].Index == labels[li].Index + 1 ? 0 : null;
                if (distance is not null)
                    pairs.Add((distance.Value, li, vi));
            }
        }

        var usedLabels = new HashSet<int>();
        var usedValues = new HashSet<int>();
        foreach (var (_, li, vi) in pairs.OrderBy(p => p.Distance))
        {
            if (usedLabels.Contains(li) || usedValues.Contains(vi))
                continue;

            usedLabels.Add(li);
            usedValues.Add(vi);

            var label = labels[li].Block;
            var value = values[vi].Block;
            results.Add((labels[li].Index, CreateCandidate(label.Text, value.Text,
                Union(label.Bounds, value.Bounds), MinConfidence(label.Confidence, value.Confidence))));
        }

        return results.OrderBy(r => r.Order).Select(r => r.Candidate).ToArray();
    }

    private static bool IsValidBounds(TextBounds? bounds)
    {
        if (bounds is null)
            return false;

        var value = bounds.Value;
        return value.X >= 0 && value.Y >= 0 &&
            value.Width > 0 && value.Height > 0 &&
            (long)value.X + value.Width <= int.MaxValue &&
            (long)value.Y + value.Height <= int.MaxValue;
    }

    private static bool IsValidConfidence(double? confidence) =>
        confidence is not null &&
        double.IsFinite(confidence.Value) &&
        confidence.Value is >= 0 and <= 1;

    /// <summary>같은 행이고 값이 라벨 오른쪽 가까이에 있으면 수평 간격, 아니면 null.</summary>
    private static double? SameRowGap(TextBounds label, TextBounds value)
    {
        var rowTolerance = Math.Max(label.Height, value.Height) * 0.6;
        if (Math.Abs(value.Y + value.Height / 2.0 - (label.Y + label.Height / 2.0)) > rowTolerance)
            return null;
        var gap = value.X - (label.X + label.Width);
        // 값은 라벨 오른쪽에 있어야 하고, 너무 멀면(다른 패널) 짝으로 보지 않는다.
        if (gap < -label.Height || gap > Math.Max(label.Height, value.Height) * 20)
            return null;
        return Math.Max(0, gap);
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
