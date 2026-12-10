using System.Drawing;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Models;
using WuwaScanner.Core.Services;

namespace WuwaScanner.Ocr;

public interface IResonatorAnalyzer
{
    Task<ScanAnalysis> AnalyzeAsync(Bitmap screenshot, CancellationToken cancellationToken);
}

/// <summary>
/// Runs OCR, parses conservatively, and retries with a binarized pass only when the first pass is
/// weak. The two results are merged without inventing values.
/// </summary>
public sealed class ResonatorAnalyzer : IResonatorAnalyzer
{
    private readonly IOcrEngine _ocr;
    private readonly ResonatorParser _parser;
    private readonly AppSettings _settings;

    public ResonatorAnalyzer(IOcrEngine ocr, ResonatorParser parser, AppSettings settings)
    {
        _ocr = ocr;
        _parser = parser;
        _settings = settings;
    }

    public void UpdateSettings(AppSettings settings)
    {
        // Kept as a snapshot; callers replace the analyzer when settings change.
    }

    public async Task<ScanAnalysis> AnalyzeAsync(Bitmap screenshot, CancellationToken cancellationToken)
    {
        if (!_ocr.IsAvailable)
        {
            return new ScanAnalysis
            {
                CapturedAt = DateTime.Now,
                FailureReason = _ocr.UnavailableReason ?? "OCR 엔진을 사용할 수 없습니다.",
                IsResonatorScreen = false
            };
        }

        var primaryPage = await _ocr.ReadAsync(screenshot, false, cancellationToken).ConfigureAwait(false);
        var primary = _parser.Parse(primaryPage, _settings.RosterAssist);
        primary.CapturedAt = DateTime.Now;

        if (!_settings.UseThresholdPass ||
            (primary.IsResonatorScreen && primary.Stats.Count >= 6 && !string.IsNullOrWhiteSpace(primary.Name)))
        {
            return primary;
        }

        OcrPage secondaryPage;
        try
        {
            secondaryPage = await _ocr.ReadAsync(screenshot, true, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Exception("이진화 OCR 재시도에 실패했습니다.", ex);
            return primary;
        }

        var secondary = _parser.Parse(secondaryPage, _settings.RosterAssist);
        secondary.CapturedAt = primary.CapturedAt;
        var merged = Merge(primary, secondary);
        merged.Evidence.Add("대비 보정 재인식 결과를 병합했습니다.");
        return merged;
    }

    private static ScanAnalysis Merge(ScanAnalysis primary, ScanAnalysis secondary)
    {
        var baseAnalysis = ChooseBase(primary, secondary);
        var other = ReferenceEquals(baseAnalysis, primary) ? secondary : primary;

        if (!string.IsNullOrWhiteSpace(baseAnalysis.Name) && !string.IsNullOrWhiteSpace(other.Name) &&
            TextUtil.NameKey(baseAnalysis.Name) != TextUtil.NameKey(other.Name))
        {
            return baseAnalysis;
        }

        baseAnalysis.Name ??= other.Name;
        baseAnalysis.RawRecognizedName ??= other.RawRecognizedName;
        baseAnalysis.Element ??= other.Element;
        baseAnalysis.WeaponType ??= other.WeaponType;
        baseAnalysis.Level ??= other.Level;
        baseAnalysis.Ascension ??= other.Ascension;
        baseAnalysis.ResonanceChain ??= other.ResonanceChain;
        baseAnalysis.Rarity ??= other.Rarity;
        baseAnalysis.RosterId ??= other.RosterId;
        baseAnalysis.MatchedRoster |= other.MatchedRoster;

        foreach (var stat in other.Stats.Values)
        {
            if (!baseAnalysis.Stats.TryGetValue(stat.Key, out var existing) || stat.Confidence > existing.Confidence)
            {
                baseAnalysis.Stats[stat.Key] = stat;
            }
        }

        foreach (var warning in other.Warnings)
        {
            if (!baseAnalysis.Warnings.Contains(warning)) baseAnalysis.Warnings.Add(warning);
        }

        baseAnalysis.Confidence = Math.Max(baseAnalysis.Confidence, other.Confidence);
        baseAnalysis.IsResonatorScreen |= other.IsResonatorScreen;
        if (!baseAnalysis.IsResonatorScreen && other.IsResonatorScreen)
        {
            baseAnalysis.FailureReason = null;
        }

        return baseAnalysis;
    }

    private static ScanAnalysis ChooseBase(ScanAnalysis first, ScanAnalysis second)
    {
        if (!first.IsResonatorScreen && second.IsResonatorScreen) return second;
        if (first.IsResonatorScreen && !second.IsResonatorScreen) return first;
        if (second.Stats.Count > first.Stats.Count) return second;
        if (second.Stats.Count == first.Stats.Count && second.Confidence > first.Confidence) return second;
        return first;
    }
}
