using System.Text.RegularExpressions;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Models;
using WuwaScanner.Core.Services;

namespace WuwaScanner.Ocr;

/// <summary>
/// Turns OCR lines into resonator data. Rules are intentionally conservative: a missing stat is
/// better than a confidently wrong one. Only line-shaped "label + one number" rows are accepted.
/// </summary>
public sealed class ResonatorParser
{
    private static readonly Regex LevelRegex = new(
        @"(?<label>Lv\.?|LV\.?|레벨|Level)\s*[:：.]?\s*(?<value>\d{1,3})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex AscensionRegex = new(
        @"(?:돌파|Ascension|Ascended)\s*[:：.]?\s*(?<value>\d{1,2})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ChainRegex = new(
        @"(?:공명\s*체인|공명\s*사슬|공명\s*단계|Resonance\s*Chain|Chain)\s*[:：.]?\s*(?<value>\d{1,2})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ElementRegex = new(
        @"(?:속성|Attribute|Element)\s*[:：]?\s*(?<value>응결|용융|전도|기류|회절|인멸|Glacio|Fusion|Electro|Aero|Spectro|Havoc)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex WeaponRegex = new(
        @"(?:무기|Weapon)\s*[:：]?\s*(?<value>대검|직검|권총|권갑|증폭기|장검|건틀릿|건틀렛|음감\s*장치)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex NumericTokenRegex = new(
        @"(?<number>[-+]?\d(?:[\d,.]*\d)?)\s*(?<percent>%|％)?",
        RegexOptions.Compiled);

    private static readonly string[] MenuWords =
    {
        "캐릭터", "공명자", "스킬", "무기", "공명", "레벨", "상세", "능력치", "특성", "돌파", "체인",
        "설정", "나가기", "지도", "가방", "임무", "메뉴", "정보", "장비", "에코", "보유", "목록",
        "character", "resonator", "skills", "weapon", "stats", "level", "details", "inventory", "map"
    };

    private readonly RosterService _roster;

    public ResonatorParser(RosterService roster)
    {
        _roster = roster;
    }

    public ScanAnalysis Parse(OcrPage page, bool rosterAssist)
    {
        var analysis = new ScanAnalysis
        {
            RawText = page.Text ?? string.Empty,
            CapturedAt = DateTime.Now
        };

        if (page.Lines.Count == 0)
        {
            analysis.FailureReason = "OCR이 화면에서 텍스트를 찾지 못했습니다.";
            return analysis;
        }

        var lines = page.Lines
            .Select(l => new ParsedLine(l, TextUtil.CleanOcrLine(l.Text)))
            .Where(l => l.Text.Length > 0)
            .ToList();

        var statLines = new HashSet<ParsedLine>();
        foreach (var line in lines)
        {
            var stat = TryReadStatLine(line);
            if (stat is null) continue;
            statLines.Add(line);
            if (!analysis.Stats.TryGetValue(stat.Key, out var existing) || stat.Confidence > existing.Confidence)
            {
                analysis.Stats[stat.Key] = stat;
            }
        }

        analysis.Level = ReadLevel(lines);
        analysis.Ascension = ReadAscension(lines);
        analysis.ResonanceChain = ReadChain(lines);
        analysis.RawRecognizedName = ExtractName(analysis, lines, statLines, rosterAssist, out var nameConfidence);
        analysis.Name = analysis.RawRecognizedName;

        if (rosterAssist)
        {
            ApplyRosterMetadata(analysis, lines, statLines, nameConfidence);
        }

        ApplyExplicitElementAndWeapon(analysis, lines);
        analysis.Confidence = CalculateConfidence(page, analysis);

        var coreCount = new[] { StatCatalog.Hp.Key, StatCatalog.Atk.Key, StatCatalog.Def.Key }
            .Count(key => analysis.Stats.ContainsKey(key));
        var hasLevelEvidence = analysis.Level is not null;
        analysis.IsResonatorScreen = (analysis.Stats.Count >= 2 && (hasLevelEvidence || analysis.Stats.Count >= 4)) ||
                                    (analysis.Stats.Count >= 3 && !string.IsNullOrWhiteSpace(analysis.Name));

        if (!analysis.IsResonatorScreen)
        {
            analysis.FailureReason = analysis.Stats.Count == 0
                ? "공명자 능력치 텍스트를 찾지 못했습니다. 게임에서 캐릭터 → 상세 정보 화면을 열어주세요."
                : $"능력치가 충분히 인식되지 않았습니다. (인식 {analysis.Stats.Count}개, 기본 능력치 {coreCount}개)";
        }
        else if (string.IsNullOrWhiteSpace(analysis.Name))
        {
            analysis.Warnings.Add("공명자 이름을 확정하지 못했습니다. 저장 전에 직접 입력해주세요.");
        }

        if (analysis.Stats.Count < 6)
        {
            analysis.Warnings.Add("일부 능력치가 인식되지 않았습니다. 누락된 값은 기존 데이터를 덮어쓰지 않습니다.");
        }

        if (analysis.Level is null) analysis.Warnings.Add("레벨을 인식하지 못했습니다.");
        if (analysis.Stats.Count > 0 && analysis.Stats.Values.Min(s => s.Confidence) < 0.45)
        {
            analysis.Warnings.Add("신뢰도가 낮은 능력치가 있습니다. 저장 전에 값을 확인해주세요.");
        }

        analysis.Evidence.Add($"능력치 {analysis.Stats.Count}개 인식");
        analysis.Evidence.Add($"OCR 평균 신뢰도 {page.Confidence:P0}");
        if (analysis.Level is not null) analysis.Evidence.Add($"레벨 {analysis.Level}");
        if (analysis.MatchedRoster) analysis.Evidence.Add($"도감 일치: {analysis.Name}");
        if (analysis.Stats.Count > 0)
        {
            analysis.Evidence.Add("인식: " + string.Join(", ", analysis.Stats.Values.Select(s => $"{s.Label} {s.DisplayValue}")));
        }

        return analysis;
    }

    private static int? ReadLevel(IEnumerable<ParsedLine> lines)
    {
        foreach (var line in lines)
        {
            var match = LevelRegex.Match(line.Text);
            if (match.Success && int.TryParse(match.Groups["value"].Value, out var value) && value is > 0 and <= 999)
            {
                return value;
            }
        }

        return null;
    }

    private static int? ReadAscension(IEnumerable<ParsedLine> lines)
    {
        foreach (var line in lines)
        {
            var match = AscensionRegex.Match(line.Text);
            if (match.Success && int.TryParse(match.Groups["value"].Value, out var value) && value is >= 0 and <= 9)
            {
                return value;
            }
        }

        return null;
    }

    private static int? ReadChain(IEnumerable<ParsedLine> lines)
    {
        foreach (var line in lines)
        {
            var match = ChainRegex.Match(line.Text);
            if (match.Success && int.TryParse(match.Groups["value"].Value, out var value) && value is >= 0 and <= 9)
            {
                return value;
            }
        }

        return null;
    }

    private string? ExtractName(ScanAnalysis analysis, List<ParsedLine> lines, HashSet<ParsedLine> statLines,
        bool rosterAssist, out double confidence)
    {
        confidence = 0;
        var levelLineIndex = lines.FindIndex(l => LevelRegex.IsMatch(l.Text));

        RosterMatch? bestMatch = null;
        ParsedLine? bestLine = null;
        if (rosterAssist)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (statLines.Contains(line)) continue;
                if (line.Text.Length < 2 || line.Text.Length > 48) continue;
                var match = _roster.MatchLine(line.Text);
                if (match is null) continue;

                var score = match.Score;
                if (levelLineIndex >= 0 && Math.Abs(i - levelLineIndex) <= 1) score += 0.05;
                if (bestLine is not null && line.Line.Box.Y < bestLine.Line.Box.Y &&
                    score >= bestMatch!.Score - 0.02) score += 0.01;
                if (bestMatch is null || score > bestMatch.Score)
                {
                    bestMatch = new RosterMatch { Entry = match.Entry, Score = score, MatchedText = match.MatchedText };
                    bestLine = line;
                }
            }
        }

        if (bestMatch is not null && bestLine is not null)
        {
            confidence = Math.Clamp(bestLine.Line.Confidence * Math.Min(1, bestMatch.Score), 0, 1);
            return bestMatch.Entry.Name;
        }

        // Fallback: harvest the text around "Lv." / "레벨". This keeps unknown/new characters usable.
        if (levelLineIndex >= 0)
        {
            var cleaned = CleanNameCandidate(LevelRegex.Replace(lines[levelLineIndex].Text, " "));
            if (IsPlausibleName(cleaned))
            {
                confidence = Math.Clamp(lines[levelLineIndex].Line.Confidence * 0.6, 0, 1);
                return cleaned;
            }

            if (levelLineIndex > 0)
            {
                cleaned = CleanNameCandidate(lines[levelLineIndex - 1].Text);
                if (IsPlausibleName(cleaned))
                {
                    confidence = Math.Clamp(lines[levelLineIndex - 1].Line.Confidence * 0.55, 0, 1);
                    return cleaned;
                }
            }
        }

        foreach (var line in lines)
        {
            if (statLines.Contains(line)) continue;
            var cleaned = CleanNameCandidate(line.Text);
            if (!IsPlausibleName(cleaned)) continue;
            if (MenuWords.Any(w => TextUtil.NormalizeLabel(cleaned).Contains(TextUtil.NormalizeLabel(w)))) continue;
            if (line.Line.Box.Y > lines.Max(l => l.Line.Box.Y) * 0.45) continue;
            confidence = Math.Clamp(line.Line.Confidence * 0.4, 0, 1);
            return cleaned;
        }

        return null;
    }

    private static bool IsPlausibleName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (name.Length is < 2 or > 24) return false;
        if (!name.Any(char.IsLetter)) return false;
        if (name.Any(char.IsDigit)) return false;
        var normalized = TextUtil.NormalizeLabel(name);
        return normalized.Length >= 2 && !MenuWords.Any(w => normalized == TextUtil.NormalizeLabel(w));
    }

    private static string CleanNameCandidate(string text)
    {
        var cleaned = Regex.Replace(text, @"(?:Lv\.?|LV\.?|레벨|Level)\s*[:：.]?\s*\d*", " ",
            RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\b(?:캐릭터|공명자|Character|Resonator)\b", " ", RegexOptions.IgnoreCase);
        cleaned = cleaned.Trim(' ', ':', '：', '·', '|', '-', '_', '=', '[', ']', '(', ')', '「', '」', '『', '』');
        return TextUtil.CleanOcrLine(cleaned);
    }

    private void ApplyRosterMetadata(ScanAnalysis analysis, List<ParsedLine> lines,
        HashSet<ParsedLine> statLines, double nameConfidence)
    {
        if (string.IsNullOrWhiteSpace(analysis.Name)) return;
        var match = _roster.FindByName(analysis.Name);
        if (match is null)
        {
            analysis.Warnings.Add("도감에 없는 이름입니다. 이름/속성/무기를 직접 확인해주세요.");
            return;
        }

        analysis.MatchedRoster = true;
        analysis.RosterId = match.Id;
        analysis.Rarity = match.Rarity;
        analysis.Name = match.Name;
        analysis.RawRecognizedName ??= match.Name;
        if (string.IsNullOrWhiteSpace(analysis.Element)) analysis.Element = match.Element;
        if (string.IsNullOrWhiteSpace(analysis.WeaponType)) analysis.WeaponType = match.Weapon;
        if (nameConfidence < 0.55)
        {
            analysis.Warnings.Add("이름 인식 신뢰도가 낮습니다. 도감 이름과 비교해 확인해주세요.");
        }
    }

    private static void ApplyExplicitElementAndWeapon(ScanAnalysis analysis, List<ParsedLine> lines)
    {
        var allText = string.Join("\n", lines.Select(l => l.Text));
        var elementMatch = ElementRegex.Match(allText);
        if (elementMatch.Success)
        {
            var element = NormalizeElement(elementMatch.Groups["value"].Value);
            if (element is not null)
            {
                if (!string.IsNullOrWhiteSpace(analysis.Element) &&
                    !string.Equals(analysis.Element, element, StringComparison.OrdinalIgnoreCase))
                {
                    analysis.Warnings.Add($"화면의 속성({element})과 도감 속성({analysis.Element})이 다릅니다. 화면 값을 사용했습니다.");
                }

                analysis.Element = element;
            }
        }

        var weaponMatch = WeaponRegex.Match(allText);
        if (weaponMatch.Success)
        {
            var weapon = WeaponTypes.Normalize(weaponMatch.Groups["value"].Value);
            if (!string.IsNullOrWhiteSpace(weapon)) analysis.WeaponType = weapon;
        }
    }

    private static string? NormalizeElement(string value)
    {
        var trimmed = value.Trim();
        var known = ElementInfo.Find(trimmed);
        if (known is not null) return known.Name;
        return trimmed switch
        {
            "Glacio" => "응결",
            "Fusion" => "용융",
            "Electro" => "전도",
            "Aero" => "기류",
            "Spectro" => "회절",
            "Havoc" => "인멸",
            _ => null
        };
    }

    private static double CalculateConfidence(OcrPage page, ScanAnalysis analysis)
    {
        var statConfidence = analysis.Stats.Count > 0
            ? analysis.Stats.Values.Average(s => s.Confidence)
            : 0;
        var levelScore = analysis.Level is not null ? 1 : 0;
        return Math.Clamp(page.Confidence * 0.20 + statConfidence * 0.55 + levelScore * 0.10 +
                          (analysis.Stats.Count >= 6 ? 0.15 : analysis.Stats.Count * 0.02), 0, 1);
    }

    private static StatValue? TryReadStatLine(ParsedLine line)
    {
        var text = line.Text;
        var matches = NumericTokenRegex.Matches(text);
        if (matches.Count == 0) return null;

        // A real stat row is "label + one number (+ optional %)". Descriptions and menus are skipped.
        var usable = matches
            .Cast<Match>()
            .Where(m => IsTrivialSuffix(text, m.Index + m.Length))
            .ToList();
        if (usable.Count != 1) return null;

        var numberMatch = usable[0];
        var label = text[..numberMatch.Index].Trim(' ', ':', '：', '=', '|', '/', '-', '·');
        var normalizedLabel = TextUtil.NormalizeLabel(label);
        if (normalizedLabel.Length is < 1 or > 40) return null;

        var bestDefinition = default(StatDefinition);
        var bestScore = 0.0;
        foreach (var definition in StatCatalog.OrderedByAliasLength)
        {
            foreach (var alias in definition.Aliases)
            {
                var normalizedAlias = TextUtil.NormalizeLabel(alias);
                if (normalizedAlias.Length < 1) continue;
                double score;
                if (normalizedLabel == normalizedAlias)
                {
                    score = 1.0;
                }
                else if (normalizedLabel.StartsWith(normalizedAlias, StringComparison.Ordinal))
                {
                    score = 0.97;
                }
                else if (normalizedLabel.Length >= 2 && normalizedAlias.Length >= 4 &&
                         TextUtil.Similarity(normalizedLabel, normalizedAlias) >= 0.82)
                {
                    score = TextUtil.Similarity(normalizedLabel, normalizedAlias);
                }
                else
                {
                    continue;
                }

                if (score > bestScore + 0.0001)
                {
                    bestScore = score;
                    bestDefinition = definition;
                }
            }
        }

        if (bestDefinition is null)
        {
            // Capture other visible percentage/stat-like rows into a custom key instead of dropping them.
            if (IsLikelyCustomStat(label))
            {
                var raw = numberMatch.Value.Trim();
                var percent = raw.Contains('%') || raw.Contains('％');
                if (!TextUtil.TryParseStatNumber(raw, percent, out var numeric, out var unit, out var cleaned))
                    return null;
                var key = "custom_" + TextUtil.Slug(label);
                return new StatValue
                {
                    Key = key,
                    Label = label,
                    NumericValue = numeric,
                    RawValue = cleaned,
                    Unit = unit,
                    Confidence = line.Line.Confidence * 0.7,
                    Source = "ocr"
                };
            }

            return null;
        }

        var rawValue = numberMatch.Value.Trim();
        if (!TextUtil.TryParseStatNumber(rawValue, bestDefinition.IsPercent, out var value, out var parsedUnit, out var rawCleaned))
        {
            return null;
        }

        return new StatValue
        {
            Key = bestDefinition.Key,
            Label = bestDefinition.Label,
            NumericValue = value,
            RawValue = rawCleaned,
            Unit = parsedUnit,
            Confidence = Math.Clamp(line.Line.Confidence * bestScore, 0, 1),
            Source = "ocr"
        };
    }

    private static bool IsTrivialSuffix(string text, int index)
    {
        if (index >= text.Length) return true;
        var suffix = text[index..].Trim();
        if (suffix.Length == 0) return true;
        if (suffix is "%" or "％") return true;
        return suffix.All(c => char.IsWhiteSpace(c) || c is ':' or '：' or '=' or '|' or ')' or ']');
    }

    private static bool IsLikelyCustomStat(string label)
    {
        var normalized = TextUtil.NormalizeLabel(label);
        if (normalized.Length is < 2 or > 24) return false;
        if (normalized.All(char.IsDigit)) return false;
        if (MenuWords.Any(w => normalized == TextUtil.NormalizeLabel(w))) return false;
        return normalized.Contains("피해") || normalized.Contains("보너스") || normalized.Contains("효율") ||
               normalized.Contains("확률") || normalized.Contains("회복") || normalized.Contains("치유") ||
               normalized.Contains("증폭") || normalized.Contains("관통") ||
               normalized.Contains("dmg") || normalized.Contains("bonus") || normalized.Contains("rate") ||
               normalized.Contains("regen");
    }

    private sealed class ParsedLine
    {
        public ParsedLine(OcrLine line, string text)
        {
            Line = line;
            Text = text;
        }

        public OcrLine Line { get; }
        public string Text { get; }
    }
}
