using Microsoft.Data.Sqlite;
using TheEndOfWandering.Wpf.Models;

namespace TheEndOfWandering.Wpf.Data;

public sealed class BuildRepository
{
    private readonly DatabaseInitializer _database;

    public BuildRepository(DatabaseInitializer database)
    {
        _database = database;
    }

    public async Task<long> CreateDraftAsync(
        long resonatorId,
        DateTimeOffset? capturedAt = null,
        string? gameVersion = null,
        int? level = null,
        int? ascension = null,
        int? resonanceChain = null,
        string collectionMethod = "Manual",
        string? userNote = null,
        CancellationToken cancellationToken = default)
    {
        if (level is < 1)
            throw new ArgumentOutOfRangeException(nameof(level));
        if (ascension is < 0)
            throw new ArgumentOutOfRangeException(nameof(ascension));
        if (resonanceChain is < 0)
            throw new ArgumentOutOfRangeException(nameof(resonanceChain));

        var allowedMethods = new[] { "OfficialApi", "Ocr", "Manual", "Mixed", "Imported" };
        if (!allowedMethods.Contains(collectionMethod, StringComparer.Ordinal))
            throw new ArgumentException("지원하지 않는 수집 방식입니다.", nameof(collectionMethod));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            INSERT INTO ResonatorBuilds
                (ResonatorId, CapturedAt, GameVersion, Level, Ascension,
                 ResonanceChain, CollectionMethod, Status, UserNote, CreatedAt)
            SELECT
                Id, $capturedAt, $gameVersion, $level, $ascension,
                $resonanceChain, $collectionMethod, 'Draft', $userNote, $createdAt
            FROM GameResonators
            WHERE Id = $resonatorId;
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$resonatorId", resonatorId);
        command.Parameters.AddWithValue("$capturedAt", (capturedAt ?? DateTimeOffset.UtcNow).ToUniversalTime().ToString("O"));
        command.Parameters.AddWithValue("$gameVersion", (object?)Normalize(gameVersion) ?? DBNull.Value);
        command.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
        command.Parameters.AddWithValue("$ascension", (object?)ascension ?? DBNull.Value);
        command.Parameters.AddWithValue("$resonanceChain", (object?)resonanceChain ?? DBNull.Value);
        command.Parameters.AddWithValue("$collectionMethod", collectionMethod);
        command.Parameters.AddWithValue("$userNote", (object?)Normalize(userNote) ?? DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O"));

        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null || result is DBNull)
            throw new InvalidOperationException("선택한 공명자를 찾을 수 없습니다.");

        var id = Convert.ToInt64(result);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    public async Task<IReadOnlyList<BuildRecord>> GetHistoryAsync(
        long resonatorId,
        CancellationToken cancellationToken = default)
    {
        var records = new List<BuildRecord>();

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT b.Id, b.ResonatorId, r.Name, b.CapturedAt, b.GameVersion,
                   b.Level, b.Ascension, b.ResonanceChain, b.CollectionMethod,
                   b.Status, b.UserNote
            FROM ResonatorBuilds b
            INNER JOIN GameResonators r ON r.Id = b.ResonatorId
            WHERE b.ResonatorId = $resonatorId
            ORDER BY b.CapturedAt DESC, b.Id DESC;
            """;
        command.Parameters.AddWithValue("$resonatorId", resonatorId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(new BuildRecord
            {
                Id = reader.GetInt64(0),
                ResonatorId = reader.GetInt64(1),
                ResonatorName = reader.GetString(2),
                CapturedAt = DateTimeOffset.Parse(reader.GetString(3)),
                GameVersion = reader.IsDBNull(4) ? null : reader.GetString(4),
                Level = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                Ascension = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                ResonanceChain = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                CollectionMethod = reader.GetString(8),
                Status = reader.GetString(9),
                UserNote = reader.IsDBNull(10) ? null : reader.GetString(10)
            });
        }

        return records;
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
