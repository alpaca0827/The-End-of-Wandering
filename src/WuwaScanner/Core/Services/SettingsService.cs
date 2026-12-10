using System.Text.Json;
using WuwaScanner.Core.Logging;

namespace WuwaScanner.Core.Services;

public sealed class AppSettings
{
    public bool AutoSaveEnabled { get; set; } = true;
    public double AutoSaveMinConfidence { get; set; } = 0.62;
    public int AutoSaveMinStats { get; set; } = 4;
    public int CaptureIntervalMs { get; set; } = 900;
    public int ChangeThreshold { get; set; } = 12;
    public int StableSamples { get; set; } = 2;
    public bool SaveScreenshots { get; set; }
    public int ScreenshotRetentionDays { get; set; } = 7;
    public int HistoryLimit { get; set; } = 500;
    public string ProcessNames { get; set; } = "Client-Win64-Shipping,Wuthering Waves,WutheringWaves";
    public string OcrLanguages { get; set; } = "kor+eng";
    public bool RosterAssist { get; set; } = true;
    public bool UseThresholdPass { get; set; } = true;
    public double PortraitX { get; set; } = 0.02;
    public double PortraitY { get; set; } = 0.08;
    public double PortraitWidth { get; set; } = 0.40;
    public double PortraitHeight { get; set; } = 0.84;
    public bool ShowDebugOcrText { get; set; }
    public bool NotifyOnAutoSave { get; set; } = true;

    public string[] GetProcessNames() => ProcessNames
        .Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

public sealed class SettingsService
{
    private const string SettingsKey = "app_settings";
    private readonly Data.Database _database;

    public SettingsService(Data.Database database)
    {
        _database = database;
    }

    public AppSettings Current { get; private set; } = new();

    public void Load()
    {
        try
        {
            using var connection = _database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM settings WHERE key=$key";
            command.Parameters.AddWithValue("$key", SettingsKey);
            var value = command.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(value))
            {
                Current = new AppSettings();
                Save(Current);
                return;
            }

            Current = JsonSerializer.Deserialize<AppSettings>(value) ?? new AppSettings();
            AppLog.Info("설정을 불러왔습니다.");
        }
        catch (Exception ex)
        {
            AppLog.Exception("설정을 불러오지 못해 기본값을 사용합니다.", ex);
            Current = new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            using var connection = _database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO settings(key, value) VALUES($key, $value)
                ON CONFLICT(key) DO UPDATE SET value=excluded.value
                """;
            command.Parameters.AddWithValue("$key", SettingsKey);
            command.Parameters.AddWithValue("$value", JsonSerializer.Serialize(settings));
            command.ExecuteNonQuery();
            Current = settings.Clone();
        }
        catch (Exception ex)
        {
            AppLog.Exception("설정을 저장하지 못했습니다.", ex);
            throw;
        }
    }
}
