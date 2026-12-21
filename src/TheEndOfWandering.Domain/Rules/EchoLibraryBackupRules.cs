using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Validates and summarizes the echo library exchange document. The document
/// carries its schema/data version and source so an import can state what it
/// is about to read before touching stored data.
/// </summary>
public static class EchoLibraryBackupRules
{
    public const int CurrentSchemaVersion = 2;
    public const int LegacySchemaVersion = 1;
    public const string DataVersion = "echo-library-v1";
    public const string Source = "The End of Wandering";
    public const string LegacyDataVersion = "legacy-echo-library-v1";
    public const string LegacySource = "이전 형식 백업(출처 미기록)";
    public const int MaximumEchoCount = 5000;

    public static EchoLibraryBackupDocument CreateDocument(
        IReadOnlyCollection<EchoLibraryRecord> echoes,
        DateTimeOffset exportedAt)
    {
        ArgumentNullException.ThrowIfNull(echoes);
        if (echoes.Any(echo => echo is null))
            throw new ArgumentException("에코 목록에 null 항목이 포함되어 있습니다.", nameof(echoes));
        if (echoes.Count > MaximumEchoCount)
            throw new ArgumentOutOfRangeException(
                nameof(echoes), $"백업은 에코 {MaximumEchoCount}개까지만 만들 수 있습니다.");

        var document = new EchoLibraryBackupDocument(
            CurrentSchemaVersion,
            DataVersion,
            Source,
            exportedAt,
            echoes.Select(echo => new EchoLibraryBackupEcho(
                echo.NameRaw,
                echo.Cost,
                echo.SetKey,
                echo.Level,
                echo.MainStat,
                echo.SubStats.ToArray())).ToArray());
        Validate(document);
        return document;
    }

    public static void Validate(EchoLibraryBackupDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.SchemaVersion is < LegacySchemaVersion or > CurrentSchemaVersion)
            throw new ArgumentException($"지원하지 않는 백업 스키마 버전입니다: {document.SchemaVersion}", nameof(document));
        if (string.IsNullOrWhiteSpace(document.DataVersion))
            throw new ArgumentException("백업 데이터 버전이 비어 있습니다.", nameof(document));
        if (string.IsNullOrWhiteSpace(document.Source))
            throw new ArgumentException("백업 출처가 비어 있습니다.", nameof(document));
        if (document.Echoes is null)
            throw new ArgumentException("백업에 에코 목록이 없습니다.", nameof(document));
        if (document.Echoes.Count > MaximumEchoCount)
            throw new ArgumentOutOfRangeException(
                nameof(document), $"백업은 에코 {MaximumEchoCount}개까지만 가져올 수 있습니다.");

        foreach (var echo in document.Echoes)
        {
            if (echo is null)
                throw new ArgumentException("백업 에코 항목은 null일 수 없습니다.", nameof(document));
            if (echo.MainStat is null)
                throw new ArgumentException("백업 에코 주옵션이 누락되었습니다.", nameof(document));
            if (echo.SubStats is null)
                throw new ArgumentException("백업 에코 부옵션 목록이 누락되었습니다.", nameof(document));

            EchoRules.ValidateSlot(1, 1, echo.Name, echo.Cost, echo.Level, echo.MainStat, echo.SubStats);
        }
    }

    public static EchoLibraryBackupPreview CreatePreview(EchoLibraryBackupDocument document)
    {
        Validate(document);

        var setKeys = document.Echoes
            .Select(echo => echo.SetKey)
            .Where(setKey => !string.IsNullOrWhiteSpace(setKey))
            .Select(setKey => setKey!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(setKey => setKey, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var mainStats = document.Echoes
            .GroupBy(echo => EchoStatCatalogRules.NormalizeKey(echo.MainStat.StatKey), StringComparer.OrdinalIgnoreCase)
            .Select(group => new EchoLibraryBackupPreviewStat(group.Key, group.Count()))
            .OrderByDescending(stat => stat.Count)
            .ThenBy(stat => stat.StatKey, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new EchoLibraryBackupPreview(
            document.SchemaVersion,
            document.DataVersion,
            document.Source,
            document.ExportedAt,
            document.Echoes.Count,
            setKeys,
            mainStats);
    }

    public static IReadOnlyList<EchoLibraryRecord> ToLibraryRecords(EchoLibraryBackupDocument document)
    {
        Validate(document);

        return document.Echoes.Select(echo => new EchoLibraryRecord
        {
            NameRaw = echo.Name.Trim(),
            Cost = echo.Cost,
            SetKey = string.IsNullOrWhiteSpace(echo.SetKey) ? null : echo.SetKey.Trim(),
            Level = echo.Level,
            MainStat = echo.MainStat,
            SubStats = echo.SubStats.ToList()
        }).ToArray();
    }
}
