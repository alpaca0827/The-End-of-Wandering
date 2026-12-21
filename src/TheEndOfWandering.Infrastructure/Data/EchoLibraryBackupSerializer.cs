using System.Text.Json;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Data;

/// <summary>
/// Reads and writes the echo library exchange JSON. Schema 1 files written by
/// the earlier WPF dialog ("Version": 1) stay importable; new files carry the
/// schema version, data version and source from <see cref="EchoLibraryBackupRules"/>.
/// </summary>
public static class EchoLibraryBackupSerializer
{
    public const int MaximumJsonLength = 4 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string Serialize(EchoLibraryBackupDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        EchoLibraryBackupRules.Validate(document);

        var file = new BackupFile
        {
            SchemaVersion = document.SchemaVersion,
            DataVersion = document.DataVersion,
            Source = document.Source,
            ExportedAt = document.ExportedAt,
            Echoes = document.Echoes.Select(echo => new BackupEcho
            {
                Name = echo.Name,
                Cost = echo.Cost,
                SetKey = echo.SetKey,
                Level = echo.Level,
                MainStat = echo.MainStat,
                SubStats = echo.SubStats.ToList()
            }).ToList()
        };

        var json = JsonSerializer.Serialize(file, JsonOptions);
        if (json.Length > MaximumJsonLength)
            throw new ArgumentOutOfRangeException(nameof(document), "백업 JSON이 허용 크기를 초과합니다.");
        return json;
    }

    public static EchoLibraryBackupDocument Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException("백업 내용이 비어 있습니다.");
        if (json.Length > MaximumJsonLength)
            throw new InvalidDataException("백업 파일이 허용 크기를 초과합니다.");

        BackupFile? file;
        try
        {
            file = JsonSerializer.Deserialize<BackupFile>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("백업 JSON을 읽을 수 없습니다.", ex);
        }

        if (file is null)
            throw new InvalidDataException("백업 JSON이 비어 있습니다.");

        var schemaVersion = file.SchemaVersion
            ?? (file.Version == EchoLibraryBackupRules.LegacySchemaVersion
                ? EchoLibraryBackupRules.LegacySchemaVersion
                : throw new InvalidDataException("백업 스키마 버전이 없거나 지원하지 않는 형식입니다."));
        if (schemaVersion is < EchoLibraryBackupRules.LegacySchemaVersion or > EchoLibraryBackupRules.CurrentSchemaVersion)
            throw new InvalidDataException($"지원하지 않는 백업 스키마 버전입니다: {schemaVersion}");
        if (file.Echoes is null)
            throw new InvalidDataException("백업에 에코 목록이 없습니다.");

        var isLegacy = schemaVersion == EchoLibraryBackupRules.LegacySchemaVersion;
        var dataVersion = isLegacy ? EchoLibraryBackupRules.LegacyDataVersion : file.DataVersion;
        if (string.IsNullOrWhiteSpace(dataVersion))
            throw new InvalidDataException("백업 데이터 버전이 없습니다.");
        var source = isLegacy ? EchoLibraryBackupRules.LegacySource : file.Source;
        if (string.IsNullOrWhiteSpace(source))
            throw new InvalidDataException("백업 출처가 없습니다.");

        var echoes = new List<EchoLibraryBackupEcho>(file.Echoes.Count);
        foreach (var echo in file.Echoes)
        {
            if (echo is null || string.IsNullOrWhiteSpace(echo.Name))
                throw new InvalidDataException("이름이 없는 에코 항목이 있습니다.");
            if (echo.MainStat is null)
                throw new InvalidDataException($"'{echo.Name}' 에코의 주옵션이 없습니다.");

            echoes.Add(new EchoLibraryBackupEcho(
                echo.Name,
                echo.Cost,
                echo.SetKey,
                echo.Level,
                echo.MainStat,
                echo.SubStats ?? new List<EchoStatInput>()));
        }

        var document = new EchoLibraryBackupDocument(
            schemaVersion,
            dataVersion,
            source,
            file.ExportedAt ?? DateTimeOffset.UnixEpoch,
            echoes);
        try
        {
            EchoLibraryBackupRules.Validate(document);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException($"백업 내용이 올바르지 않습니다: {ex.Message}", ex);
        }

        return document;
    }

    private sealed class BackupFile
    {
        public int? SchemaVersion { get; set; }
        public int? Version { get; set; }
        public string? DataVersion { get; set; }
        public string? Source { get; set; }
        public DateTimeOffset? ExportedAt { get; set; }
        public List<BackupEcho>? Echoes { get; set; }
    }

    private sealed class BackupEcho
    {
        public string? Name { get; set; }
        public int? Cost { get; set; }
        public string? SetKey { get; set; }
        public int? Level { get; set; }
        public EchoStatInput? MainStat { get; set; }
        public List<EchoStatInput>? SubStats { get; set; }
    }
}
