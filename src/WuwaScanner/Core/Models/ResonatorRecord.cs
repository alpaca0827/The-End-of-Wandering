using WuwaScanner.Core;

namespace WuwaScanner.Core.Models;

public sealed class ResonatorRecord
{
    public long Id { get; set; }
    public required string Key { get; set; }
    public required string Name { get; set; }
    public string? Element { get; set; }
    public string? WeaponType { get; set; }
    public int? Level { get; set; }
    public int? Ascension { get; set; }
    public int? ResonanceChain { get; set; }
    public string? PortraitPath { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? LastScannedAt { get; set; }
    public string Source { get; set; } = "ocr";
    public Dictionary<string, StatValue> Stats { get; } = new(StringComparer.OrdinalIgnoreCase);

    public StatValue? GetStat(string key) => Stats.TryGetValue(key, out var value) ? value : null;
    public string? GetStatDisplay(string key) => GetStat(key)?.DisplayValue;

    public ResonatorRecord Clone()
    {
        var clone = new ResonatorRecord
        {
            Id = Id,
            Key = Key,
            Name = Name,
            Element = Element,
            WeaponType = WeaponType,
            Level = Level,
            Ascension = Ascension,
            ResonanceChain = ResonanceChain,
            PortraitPath = PortraitPath,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt,
            LastScannedAt = LastScannedAt,
            Source = Source
        };
        foreach (var pair in Stats) clone.Stats[pair.Key] = pair.Value.Clone();
        return clone;
    }
}

public sealed class ScanAnalysis
{
    public string? Name { get; set; }
    public string? RawRecognizedName { get; set; }
    public string? Element { get; set; }
    public string? WeaponType { get; set; }
    public int? Level { get; set; }
    public int? Ascension { get; set; }
    public int? ResonanceChain { get; set; }
    public Dictionary<string, StatValue> Stats { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Warnings { get; } = new();
    public List<string> Evidence { get; } = new();
    public double Confidence { get; set; }
    public bool IsResonatorScreen { get; set; }
    public string? FailureReason { get; set; }
    public string RawText { get; set; } = string.Empty;
    public DateTime CapturedAt { get; set; } = DateTime.Now;
    public bool MatchedRoster { get; set; }
    public string? RosterId { get; set; }
    public int? Rarity { get; set; }

    public bool HasUsableData =>
        IsResonatorScreen &&
        !string.IsNullOrWhiteSpace(Name) &&
        (Stats.Count >= 2 || (Level is not null && Stats.Count >= 1));

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? "알 수 없는 공명자" : Name!;

    public string Summary
    {
        get
        {
            if (!IsResonatorScreen) return FailureReason ?? "공명자 정보 화면이 아닙니다.";
            var count = Stats.Count;
            return $"{DisplayName} · 능력치 {count}개 인식";
        }
    }
}

public sealed class ScanHistoryEntry
{
    public long Id { get; set; }
    public long? ResonatorId { get; set; }
    public required string ResonatorName { get; set; }
    public DateTime ScannedAt { get; set; }
    public required string Status { get; set; } // success / failed
    public required string Mode { get; set; } // manual / automatic
    public int StatsFound { get; set; }
    public double Confidence { get; set; }
    public string? Message { get; set; }
    public string? ScreenshotPath { get; set; }
    public string? OcrText { get; set; }
    public string? ExtractedJson { get; set; }

    public bool IsSuccess => string.Equals(Status, "success", StringComparison.OrdinalIgnoreCase);
}

public sealed record DashboardSnapshot(
    int TotalResonators,
    int ScannedToday,
    int ScannedWithPortrait,
    DateTime? LastScanAt,
    string? LastScanName,
    int SuccessCount,
    int FailedCount);

public sealed record ScanSaveResult(long ResonatorId, string Name, bool Created, int StatsSaved);
