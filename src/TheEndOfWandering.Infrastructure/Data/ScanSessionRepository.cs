using Microsoft.Data.Sqlite;
using System.Globalization;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class ScanSessionRepository : IScanSessionRepository
{
    private readonly DatabaseInitializer _database;

    public ScanSessionRepository(DatabaseInitializer database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public async Task<long> SaveAsync(
        long? targetResonatorId,
        ScanScreenType screenType,
        IReadOnlyCollection<ScanFieldResult> fields,
        string? errorMessage = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (!Enum.IsDefined(screenType) || screenType == ScanScreenType.Unknown)
            throw new ArgumentOutOfRangeException(nameof(screenType), "지원하지 않는 스캔 화면입니다.");
        var entityType = screenType == ScanScreenType.ResonatorDetails ? "Resonator" : "Echo";

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        await using var sessionCommand = connection.CreateCommand();
        sessionCommand.Transaction = (SqliteTransaction)transaction;
        sessionCommand.CommandText = """
            INSERT INTO ScanSessions
                (StartedAt, CompletedAt, Mode, Provider, Status, TargetResonatorId, ErrorMessage, ScreenType)
            VALUES
                ($startedAt, $completedAt, 'Assisted', 'Ocr', $status, $targetResonatorId, $errorMessage, $screenType)
            RETURNING Id;
            """;
        sessionCommand.Parameters.AddWithValue("$startedAt", now.ToString("O"));
        sessionCommand.Parameters.AddWithValue("$completedAt", now.ToString("O"));
        sessionCommand.Parameters.AddWithValue("$status", string.IsNullOrWhiteSpace(errorMessage) ? "Completed" : "Failed");
        sessionCommand.Parameters.AddWithValue("$targetResonatorId", (object?)targetResonatorId ?? DBNull.Value);
        sessionCommand.Parameters.AddWithValue("$errorMessage", (object?)Normalize(errorMessage) ?? DBNull.Value);
        sessionCommand.Parameters.AddWithValue("$screenType", screenType.ToString());
        var sessionId = Convert.ToInt64(await sessionCommand.ExecuteScalarAsync(cancellationToken));

        foreach (var field in fields)
        {
            var candidate = field.Candidate;
            await using var fieldCommand = connection.CreateCommand();
            fieldCommand.Transaction = (SqliteTransaction)transaction;
            fieldCommand.CommandText = """
                INSERT INTO ScanFieldResults
                    (ScanSessionId, EntityType, EntityKey, FieldKey, RawValue, ParsedValue,
                     Confidence, Source, ReviewStatus, Unit)
                VALUES
                    ($sessionId, $entityType, $entityKey, $fieldKey, $rawValue, $parsedValue,
                     $confidence, 'Ocr', 'Pending', $unit);
                """;
            fieldCommand.Parameters.AddWithValue("$sessionId", sessionId);
            fieldCommand.Parameters.AddWithValue("$entityType", entityType);
            fieldCommand.Parameters.AddWithValue("$entityKey", (object?)Normalize(field.StatKey) ?? DBNull.Value);
            fieldCommand.Parameters.AddWithValue("$fieldKey", candidate.FieldKey);
            fieldCommand.Parameters.AddWithValue("$rawValue", candidate.RawValue);
            fieldCommand.Parameters.AddWithValue("$parsedValue", candidate.ParsedValue.HasValue
                ? candidate.ParsedValue.Value.ToString("R", CultureInfo.InvariantCulture)
                : DBNull.Value);
            fieldCommand.Parameters.AddWithValue("$confidence", (object?)candidate.Confidence ?? DBNull.Value);
            fieldCommand.Parameters.AddWithValue("$unit", (object?)Normalize(candidate.Unit) ?? DBNull.Value);
            await fieldCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return sessionId;
    }

    public async Task<IReadOnlyList<ScanSessionRecord>> GetRecentAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 500)
            throw new ArgumentOutOfRangeException(nameof(limit));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Id, s.StartedAt, s.CompletedAt, s.Provider, s.Status,
                   s.TargetResonatorId, COUNT(f.Id),
                   SUM(CASE WHEN f.ReviewStatus = 'Pending' THEN 1 ELSE 0 END),
                   s.ErrorMessage, s.ScreenType
            FROM ScanSessions s
            LEFT JOIN ScanFieldResults f ON f.ScanSessionId = s.Id
            GROUP BY s.Id
            ORDER BY s.StartedAt DESC, s.Id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);
        var records = new List<ScanSessionRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(new ScanSessionRecord(
                reader.GetInt64(0),
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture),
                reader.IsDBNull(2) ? null : DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt64(5),
                reader.GetInt32(6),
                reader.IsDBNull(7) ? 0 : reader.GetInt32(7),
                reader.IsDBNull(8) ? null : reader.GetString(8))
            {
                ScreenType = Enum.TryParse<ScanScreenType>(reader.GetString(9), out var screenType)
                    ? screenType
                    : ScanScreenType.Unknown
            });
        }
        return records;
    }

    public async Task<IReadOnlyList<ScanFieldRecord>> GetFieldsAsync(
        long sessionId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.Id, f.ScanSessionId, f.EntityType, f.EntityKey, f.FieldKey, f.RawValue,
                   f.ParsedValue, f.Confidence, f.Source, f.ReviewStatus, f.ReviewedAt, f.Unit,
                   s.ScreenType
            FROM ScanFieldResults f
            INNER JOIN ScanSessions s ON s.Id = f.ScanSessionId
            WHERE f.ScanSessionId = $sessionId
            ORDER BY f.Id;
            """;
        command.Parameters.AddWithValue("$sessionId", sessionId);
        var records = new List<ScanFieldRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            double? parsed = null;
            if (!reader.IsDBNull(6) && double.TryParse(reader.GetString(6), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var value))
                parsed = value;
            records.Add(new ScanFieldRecord(
                reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetString(4),
                reader.IsDBNull(5) ? "" : reader.GetString(5), parsed,
                reader.IsDBNull(7) ? null : reader.GetDouble(7), reader.GetString(8),
                reader.GetString(9), reader.IsDBNull(10) ? null :
                    DateTimeOffset.Parse(reader.GetString(10), CultureInfo.InvariantCulture), reader.IsDBNull(11) ? null : reader.GetString(11))
            {
                ScreenType = Enum.TryParse<ScanScreenType>(reader.GetString(12), out var screenType)
                    ? screenType
                    : ScanScreenType.Unknown
            });
        }
        return records;
    }

    public async Task ReviewFieldAsync(
        long fieldId,
        string reviewStatus,
        string? correctedRawValue = null,
        double? correctedValue = null,
        CancellationToken cancellationToken = default)
    {
        if (fieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fieldId));
        if (reviewStatus is not ("Accepted" or "Corrected" or "Rejected"))
            throw new ArgumentException("지원하지 않는 검토 상태입니다.", nameof(reviewStatus));
        if (reviewStatus == "Accepted" && correctedValue is not null)
            throw new ArgumentException("승인 작업에는 수정 값을 지정할 수 없습니다.");
        if (reviewStatus == "Corrected" &&
            (string.IsNullOrWhiteSpace(correctedRawValue) || correctedValue is null ||
             double.IsNaN(correctedValue.Value) || double.IsInfinity(correctedValue.Value)))
            throw new ArgumentException("수정 작업에는 유효한 원문과 숫자 값이 필요합니다.");

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE ScanFieldResults
            SET RawValue = CASE WHEN $reviewStatus = 'Corrected' THEN $rawValue ELSE RawValue END,
                ParsedValue = CASE WHEN $reviewStatus = 'Corrected' THEN $parsedValue ELSE ParsedValue END,
                ReviewStatus = $reviewStatus,
                ReviewedAt = $reviewedAt
            WHERE Id = $fieldId AND ReviewStatus = 'Pending'
              AND ($reviewStatus <> 'Accepted' OR ParsedValue IS NOT NULL);
            """;
        command.Parameters.AddWithValue("$reviewStatus", reviewStatus);
        command.Parameters.AddWithValue("$rawValue", (object?)Normalize(correctedRawValue) ?? DBNull.Value);
        command.Parameters.AddWithValue("$parsedValue", correctedValue.HasValue
            ? correctedValue.Value.ToString("R", CultureInfo.InvariantCulture)
            : DBNull.Value);
        command.Parameters.AddWithValue("$reviewedAt", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$fieldId", fieldId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException("검토할 대기 필드를 찾을 수 없거나 승인할 수 없는 값입니다.");
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
