using System.Text.Json;
using System.Text.Json.Serialization;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Models;

namespace WuwaScanner.Core.Services;

public sealed class RosterEntry
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? EnglishName { get; init; }
    public string? Element { get; init; }
    public required string Weapon { get; init; }
    public int Rarity { get; init; }
    public List<string> Aliases { get; init; } = new();

    [JsonIgnore]
    public string Key => TextUtil.NameKey(Name);

    public IEnumerable<string> AllNames
    {
        get
        {
            yield return Name;
            if (!string.IsNullOrWhiteSpace(EnglishName)) yield return EnglishName!;
            foreach (var alias in Aliases) yield return alias;
        }
    }
}

public sealed class RosterFile
{
    public string? Version { get; set; }
    public string? Source { get; set; }
    public List<RosterEntry> Resonators { get; set; } = new();
}

public sealed class RosterMatch
{
    public required RosterEntry Entry { get; init; }
    public required double Score { get; init; }
    public required string MatchedText { get; init; }
}

/// <summary>
/// Optional name → element/weapon metadata. It is only used to normalise a recognised name and to
/// assist with icon-only fields. Every value remains editable by the user.
/// </summary>
public sealed class RosterService
{
    private readonly List<RosterEntry> _entries = new();

    public IReadOnlyList<RosterEntry> Entries => _entries;
    public string? Version { get; private set; }
    public bool IsLoaded { get; private set; }

    public void Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                AppLog.Warn($"공명자 도감 파일을 찾지 못했습니다: {path}");
                return;
            }

            var json = File.ReadAllText(path);
            var file = JsonSerializer.Deserialize<RosterFile>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            _entries.Clear();
            if (file?.Resonators is not null)
            {
                _entries.AddRange(file.Resonators.Where(r => !string.IsNullOrWhiteSpace(r.Name)));
            }

            Version = file?.Version;
            IsLoaded = _entries.Count > 0;
            AppLog.Info($"공명자 도감 {_entries.Count}명을 불러왔습니다. (버전 {Version ?? "알 수 없음"})");
        }
        catch (Exception ex)
        {
            AppLog.Exception("공명자 도감을 불러오지 못했습니다.", ex);
        }
    }

    public RosterEntry? FindByName(string? name)
    {
        var key = TextUtil.NameKey(name);
        if (key.Length == 0) return null;
        return _entries.FirstOrDefault(e =>
            e.AllNames.Any(n => TextUtil.NameKey(n) == key));
    }

    /// <summary>Fuzzy match against a single OCR line. Short Korean names must match the whole line.</summary>
    public RosterMatch? MatchLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var normalizedLine = TextUtil.NormalizeLabel(line);
        if (normalizedLine.Length < 2) return null;

        RosterMatch? best = null;
        foreach (var entry in _entries)
        {
            foreach (var candidate in entry.AllNames)
            {
                var normalizedCandidate = TextUtil.NormalizeLabel(candidate);
                if (normalizedCandidate.Length < 2) continue;

                double score;
                if (normalizedLine == normalizedCandidate)
                {
                    score = 1.0;
                }
                else if (normalizedLine.StartsWith(normalizedCandidate, StringComparison.Ordinal) ||
                         normalizedLine.EndsWith(normalizedCandidate, StringComparison.Ordinal))
                {
                    score = 0.94;
                }
                else if (normalizedCandidate.Length >= 3 && normalizedLine.Contains(normalizedCandidate, StringComparison.Ordinal))
                {
                    score = 0.9;
                }
                else
                {
                    score = TextUtil.Similarity(normalizedLine, normalizedCandidate);
                    // A long line should not fuzzy-match a short name.
                    if (normalizedLine.Length > normalizedCandidate.Length + 4) score -= 0.15;
                }

                if (score < 0.72) continue;
                if (best is null || score > best.Score + 0.001 ||
                    (Math.Abs(score - best.Score) < 0.001 && entry.Name.Length > best.Entry.Name.Length))
                {
                    best = new RosterMatch { Entry = entry, Score = score, MatchedText = line };
                }
            }
        }

        return best;
    }

    public RosterMatch? MatchText(string fullText)
    {
        RosterMatch? best = null;
        foreach (var rawLine in fullText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = MatchLine(rawLine);
            if (match is null) continue;
            if (best is null || match.Score > best.Score) best = match;
        }

        return best;
    }
}
