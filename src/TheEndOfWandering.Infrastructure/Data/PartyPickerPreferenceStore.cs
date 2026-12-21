using System.Text;
using System.Text.Json;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Data;

/// <summary>
/// Persists the party editor's resonator sort/filter choices as JSON.
/// Unknown values are normalized to defaults instead of failing the UI.
/// </summary>
public sealed class PartyPickerPreferenceStore
{
    public const string FileName = "party-picker-preferences.json";
    public const int MaximumFileLength = 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _preferencePath;

    public PartyPickerPreferenceStore(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("데이터 폴더 경로가 필요합니다.", nameof(dataDirectory));

        _preferencePath = Path.Combine(Path.GetFullPath(dataDirectory), FileName);
    }

    public string PreferencePath => _preferencePath;

    public ResonatorPickerPreferences? Load()
    {
        if (!File.Exists(_preferencePath))
            return null;

        var info = new FileInfo(_preferencePath);
        if (info.Length > MaximumFileLength)
            throw new InvalidDataException("저장된 정렬/필터 설정이 허용 크기를 초과합니다.");

        var json = File.ReadAllText(_preferencePath, StrictUtf8);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        ResonatorPickerPreferences? preferences;
        try
        {
            preferences = JsonSerializer.Deserialize<ResonatorPickerPreferences>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("저장된 정렬/필터 설정을 읽을 수 없습니다.", ex);
        }

        return preferences is null ? null : ResonatorPickerRules.Normalize(preferences);
    }

    public void Save(ResonatorPickerPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        var normalized = ResonatorPickerRules.Normalize(preferences);
        if (normalized.ElementFilter.Length > ResonatorPickerRules.MaximumFilterLength ||
            normalized.WeaponFilter.Length > ResonatorPickerRules.MaximumFilterLength)
            throw new ArgumentOutOfRangeException(nameof(preferences), "필터 값이 허용 길이를 초과합니다.");

        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        if (StrictUtf8.GetByteCount(json) > MaximumFileLength)
            throw new ArgumentOutOfRangeException(nameof(preferences), "정렬/필터 설정이 허용 크기를 초과합니다.");

        var directory = Path.GetDirectoryName(_preferencePath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = _preferencePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, json, StrictUtf8);
            File.Move(temporaryPath, _preferencePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
