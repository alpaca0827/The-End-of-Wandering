using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Detects screen changes from downsampled frame signatures. The rules are
/// deterministic and contain no capture or OCR code.
/// </summary>
public static class FrameChangeRules
{
    public const int MaximumDimension = 64;
    public const double DefaultChangeThreshold = 12;
    public const int DefaultStableSamples = 2;

    public static void Validate(FrameSignature signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        if (signature.Columns is < 1 or > MaximumDimension || signature.Rows is < 1 or > MaximumDimension)
            throw new ArgumentOutOfRangeException(
                nameof(signature), "프레임 서명 크기는 1~64 사이여야 합니다.");
        if (signature.Cells is null || signature.Cells.Count != signature.Columns * signature.Rows)
            throw new ArgumentException("프레임 서명 셀 수가 크기와 일치하지 않습니다.", nameof(signature));
    }

    /// <summary>Mean absolute cell difference (0-255 scale).</summary>
    public static double Difference(FrameSignature previous, FrameSignature current)
    {
        Validate(previous);
        Validate(current);
        if (previous.Columns != current.Columns || previous.Rows != current.Rows)
            throw new ArgumentException("프레임 서명 크기가 서로 같아야 합니다.", nameof(current));

        long total = 0;
        for (var index = 0; index < previous.Cells.Count; index++)
            total += Math.Abs(previous.Cells[index] - current.Cells[index]);
        return (double)total / previous.Cells.Count;
    }

    public static bool IsStable(IReadOnlyList<FrameSignature> recentFrames, double threshold)
    {
        ArgumentNullException.ThrowIfNull(recentFrames);
        ValidateThreshold(threshold);
        if (recentFrames.Count < 2)
            return false;

        for (var index = 1; index < recentFrames.Count; index++)
        {
            if (recentFrames[index - 1] is null || recentFrames[index] is null)
                throw new ArgumentException("프레임 목록에 null 항목이 포함되어 있습니다.", nameof(recentFrames));
            if (Difference(recentFrames[index - 1], recentFrames[index]) > threshold)
                return false;
        }

        return true;
    }

    public static bool IsNewScreen(FrameSignature current, FrameSignature? lastProcessed, double threshold)
    {
        Validate(current);
        ValidateThreshold(threshold);
        return lastProcessed is null || Difference(lastProcessed, current) > threshold;
    }

    public static void ValidateThreshold(double threshold)
    {
        if (!double.IsFinite(threshold) || threshold < 0)
            throw new ArgumentOutOfRangeException(
                nameof(threshold), "변화 임계값은 0 이상의 유한한 숫자여야 합니다.");
    }

    public static void ValidateStableSamples(int stableSamples)
    {
        if (stableSamples is < 2 or > 10)
            throw new ArgumentOutOfRangeException(
                nameof(stableSamples), "안정 판정 샘플 수는 2~10 사이여야 합니다.");
    }
}
