using System.Text;
using System.Text.Json;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Data;

/// <summary>
/// Persists the main window placement as JSON next to the application data.
/// Callers treat an unreadable file as "no saved placement" so a broken file
/// never blocks startup.
/// </summary>
public sealed class WindowPlacementStore
{
    public const string FileName = "window-placement.json";
    public const int MaximumFileLength = 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _placementPath;

    public WindowPlacementStore(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("데이터 폴더 경로가 필요합니다.", nameof(dataDirectory));

        _placementPath = Path.Combine(Path.GetFullPath(dataDirectory), FileName);
    }

    public string PlacementPath => _placementPath;

    public WindowPlacement? Load()
    {
        if (!File.Exists(_placementPath))
            return null;

        var info = new FileInfo(_placementPath);
        if (info.Length > MaximumFileLength)
            throw new InvalidDataException("저장된 창 위치 정보가 허용 크기를 초과합니다.");

        var json = File.ReadAllText(_placementPath, StrictUtf8);
        if (string.IsNullOrWhiteSpace(json))
            return null;

        WindowPlacement? placement;
        try
        {
            placement = JsonSerializer.Deserialize<WindowPlacement>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("저장된 창 위치 정보를 읽을 수 없습니다.", ex);
        }

        if (placement is null)
            return null;

        try
        {
            WindowPlacementRules.Validate(placement);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("저장된 창 위치 정보가 올바르지 않습니다.", ex);
        }

        return placement;
    }

    public void Save(WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        WindowPlacementRules.Validate(placement);

        var json = JsonSerializer.Serialize(placement, JsonOptions);
        if (StrictUtf8.GetByteCount(json) > MaximumFileLength)
            throw new ArgumentOutOfRangeException(nameof(placement), "창 위치 정보가 허용 크기를 초과합니다.");

        var directory = Path.GetDirectoryName(_placementPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = _placementPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, json, StrictUtf8);
            File.Move(temporaryPath, _placementPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
