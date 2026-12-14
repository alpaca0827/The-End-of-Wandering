using Microsoft.Data.Sqlite;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Application.Abstractions;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class BuildRepository : IBuildRepository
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
        IReadOnlyCollection<BuildStatInput>? stats = null,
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

        var suppliedStats = (stats ?? Array.Empty<BuildStatInput>()).ToList();
        if (suppliedStats.Any(x => string.IsNullOrWhiteSpace(x.StatKey) &&
            (x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))))
            throw new ArgumentException("값을 입력한 스탯에는 스탯 키가 필요합니다.", nameof(stats));

        var validStats = suppliedStats
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) &&
                (x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue)))
            .ToList();
        if (validStats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new ArgumentException("같은 스탯 키를 중복 입력할 수 없습니다.", nameof(stats));
        if (validStats.Any(x => x.NumericValue.HasValue && (double.IsNaN(x.NumericValue.Value) || double.IsInfinity(x.NumericValue.Value))))
            throw new ArgumentException("스탯 값은 유효한 숫자여야 합니다.", nameof(stats));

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
            WHERE Id = $resonatorId
            RETURNING Id;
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

        var buildId = Convert.ToInt64(result);

        foreach (var stat in validStats)
        {
            await using var statCommand = connection.CreateCommand();
            statCommand.Transaction = (SqliteTransaction)transaction;
            statCommand.CommandText = """
                INSERT INTO ResonatorStats
                    (BuildId, StatKey, NumericValue, RawValue, Unit, Source, IsVerified)
                VALUES
                    ($buildId, $statKey, $numericValue, $rawValue, $unit, 'Manual', 0);
                """;
            statCommand.Parameters.AddWithValue("$buildId", buildId);
            statCommand.Parameters.AddWithValue("$statKey", stat.StatKey.Trim().ToUpperInvariant());
            statCommand.Parameters.AddWithValue("$numericValue", (object?)stat.NumericValue ?? DBNull.Value);
            statCommand.Parameters.AddWithValue("$rawValue", (object?)Normalize(stat.RawValue) ?? DBNull.Value);
            statCommand.Parameters.AddWithValue("$unit", (object?)Normalize(stat.Unit) ?? DBNull.Value);
            await statCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return buildId;
    }

    public async Task<long> CloneDraftAsync(long sourceBuildId, CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long resonatorId;
        string? gameVersion;
        int? level;
        int? ascension;
        int? resonanceChain;
        string? userNote;
        string status;

        await using (var source = connection.CreateCommand())
        {
            source.Transaction = (SqliteTransaction)transaction;
            source.CommandText = """
                SELECT ResonatorId, GameVersion, Level, Ascension, ResonanceChain, UserNote, Status
                FROM ResonatorBuilds
                WHERE Id = $sourceBuildId;
                """;
            source.Parameters.AddWithValue("$sourceBuildId", sourceBuildId);
            await using var reader = await source.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidOperationException("복사할 빌드를 찾을 수 없습니다.");

            resonatorId = reader.GetInt64(0);
            gameVersion = reader.IsDBNull(1) ? null : reader.GetString(1);
            level = reader.IsDBNull(2) ? null : reader.GetInt32(2);
            ascension = reader.IsDBNull(3) ? null : reader.GetInt32(3);
            resonanceChain = reader.IsDBNull(4) ? null : reader.GetInt32(4);
            userNote = reader.IsDBNull(5) ? null : reader.GetString(5);
            status = reader.GetString(6);
        }

        if (status == "Rejected")
            throw new InvalidOperationException("거부된 빌드는 새 Draft로 복사할 수 없습니다.");

        long newBuildId;
        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT INTO ResonatorBuilds
                    (ResonatorId, CapturedAt, GameVersion, Level, Ascension, ResonanceChain,
                     CollectionMethod, Status, UserNote, CreatedAt)
                VALUES
                    ($resonatorId, $capturedAt, $gameVersion, $level, $ascension, $resonanceChain,
                     'Manual', 'Draft', $userNote, $createdAt)
                RETURNING Id;
                """;
            var now = DateTimeOffset.UtcNow.ToString("O");
            insert.Parameters.AddWithValue("$resonatorId", resonatorId);
            insert.Parameters.AddWithValue("$capturedAt", now);
            insert.Parameters.AddWithValue("$gameVersion", (object?)gameVersion ?? DBNull.Value);
            insert.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
            insert.Parameters.AddWithValue("$ascension", (object?)ascension ?? DBNull.Value);
            insert.Parameters.AddWithValue("$resonanceChain", (object?)resonanceChain ?? DBNull.Value);
            insert.Parameters.AddWithValue("$userNote", (object?)userNote ?? DBNull.Value);
            insert.Parameters.AddWithValue("$createdAt", now);
            newBuildId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
        }

        await using (var stats = connection.CreateCommand())
        {
            stats.Transaction = (SqliteTransaction)transaction;
            stats.CommandText = """
                INSERT INTO ResonatorStats
                    (BuildId, StatKey, NumericValue, RawValue, Unit, Source, Confidence, IsVerified, VerifiedAt)
                SELECT $newBuildId, StatKey, NumericValue, RawValue, Unit, 'Manual', NULL, 0, NULL
                FROM ResonatorStats
                WHERE BuildId = $sourceBuildId;
                """;
            stats.Parameters.AddWithValue("$newBuildId", newBuildId);
            stats.Parameters.AddWithValue("$sourceBuildId", sourceBuildId);
            await stats.ExecuteNonQueryAsync(cancellationToken);
        }

        var sourceEchoes = new List<(long Id, int SlotIndex, long? GameEchoId, string? NameRaw, int? Cost, string? SetKey, int? Level)>();
        await using (var echoes = connection.CreateCommand())
        {
            echoes.Transaction = (SqliteTransaction)transaction;
            echoes.CommandText = """
                SELECT Id, SlotIndex, GameEchoId, NameRaw, Cost, SetKey, Level
                FROM Echoes
                WHERE BuildId = $sourceBuildId
                ORDER BY SlotIndex;
                """;
            echoes.Parameters.AddWithValue("$sourceBuildId", sourceBuildId);
            await using var reader = await echoes.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                sourceEchoes.Add((
                    reader.GetInt64(0),
                    reader.GetInt32(1),
                    reader.IsDBNull(2) ? null : reader.GetInt64(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetInt32(6)));
            }
        }

        foreach (var echo in sourceEchoes)
        {
            long newEchoId;
            await using (var insertEcho = connection.CreateCommand())
            {
                insertEcho.Transaction = (SqliteTransaction)transaction;
                insertEcho.CommandText = """
                    INSERT INTO Echoes
                        (BuildId, SlotIndex, GameEchoId, NameRaw, Cost, SetKey, Level, Source, Confidence, IsVerified)
                    VALUES
                        ($buildId, $slotIndex, $gameEchoId, $nameRaw, $cost, $setKey, $level, 'Manual', NULL, 0)
                    RETURNING Id;
                    """;
                insertEcho.Parameters.AddWithValue("$buildId", newBuildId);
                insertEcho.Parameters.AddWithValue("$slotIndex", echo.SlotIndex);
                insertEcho.Parameters.AddWithValue("$gameEchoId", (object?)echo.GameEchoId ?? DBNull.Value);
                insertEcho.Parameters.AddWithValue("$nameRaw", (object?)echo.NameRaw ?? DBNull.Value);
                insertEcho.Parameters.AddWithValue("$cost", (object?)echo.Cost ?? DBNull.Value);
                insertEcho.Parameters.AddWithValue("$setKey", (object?)echo.SetKey ?? DBNull.Value);
                insertEcho.Parameters.AddWithValue("$level", (object?)echo.Level ?? DBNull.Value);
                newEchoId = Convert.ToInt64(await insertEcho.ExecuteScalarAsync(cancellationToken));
            }

            await using var copyStats = connection.CreateCommand();
            copyStats.Transaction = (SqliteTransaction)transaction;
            copyStats.CommandText = """
                INSERT INTO EchoStats
                    (EchoId, StatType, StatKey, NumericValue, RawValue, Unit, DisplayOrder, Source, Confidence, IsVerified)
                SELECT $newEchoId, StatType, StatKey, NumericValue, RawValue, Unit, DisplayOrder, 'Manual', NULL, 0
                FROM EchoStats
                WHERE EchoId = $sourceEchoId;
                """;
            copyStats.Parameters.AddWithValue("$newEchoId", newEchoId);
            copyStats.Parameters.AddWithValue("$sourceEchoId", echo.Id);
            await copyStats.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return newBuildId;
    }

    public async Task ConfirmDraftAsync(long buildId, CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using var find = connection.CreateCommand();
        find.Transaction = (SqliteTransaction)transaction;
        find.CommandText = "SELECT ResonatorId, Status FROM ResonatorBuilds WHERE Id = $buildId;";
        find.Parameters.AddWithValue("$buildId", buildId);
        await using var reader = await find.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            throw new InvalidOperationException("확정할 빌드를 찾을 수 없습니다.");
        var resonatorId = reader.GetInt64(0);
        var status = reader.GetString(1);
        await reader.DisposeAsync();
        if (status is not ("Draft" or "NeedsReview"))
            throw new InvalidOperationException("Draft 또는 NeedsReview 상태의 빌드만 확정할 수 있습니다.");

        var verifiedAt = DateTimeOffset.UtcNow.ToString("O");
        await using (var stats = connection.CreateCommand())
        {
            stats.Transaction = (SqliteTransaction)transaction;
            stats.CommandText = "UPDATE ResonatorStats SET IsVerified = 1, VerifiedAt = $verifiedAt WHERE BuildId = $buildId;";
            stats.Parameters.AddWithValue("$verifiedAt", verifiedAt);
            stats.Parameters.AddWithValue("$buildId", buildId);
            await stats.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var echoes = connection.CreateCommand())
        {
            echoes.Transaction = (SqliteTransaction)transaction;
            echoes.CommandText = "UPDATE Echoes SET IsVerified = 1 WHERE BuildId = $buildId;";
            echoes.Parameters.AddWithValue("$buildId", buildId);
            await echoes.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var echoStats = connection.CreateCommand())
        {
            echoStats.Transaction = (SqliteTransaction)transaction;
            echoStats.CommandText = """
                UPDATE EchoStats SET IsVerified = 1
                WHERE EchoId IN (SELECT Id FROM Echoes WHERE BuildId = $buildId);
                """;
            echoStats.Parameters.AddWithValue("$buildId", buildId);
            await echoStats.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var update = connection.CreateCommand())
        {
            update.Transaction = (SqliteTransaction)transaction;
            update.CommandText = "UPDATE ResonatorBuilds SET Status = 'Confirmed' WHERE Id = $buildId AND Status IN ('Draft', 'NeedsReview');";
            update.Parameters.AddWithValue("$buildId", buildId);
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                throw new InvalidOperationException("빌드 상태가 변경되어 확정할 수 없습니다.");
        }

        await using (var current = connection.CreateCommand())
        {
            current.Transaction = (SqliteTransaction)transaction;
            current.CommandText = """
                INSERT INTO CurrentBuilds (ResonatorId, BuildId, UpdatedAt)
                VALUES ($resonatorId, $buildId, $updatedAt)
                ON CONFLICT(ResonatorId) DO UPDATE SET
                    BuildId = excluded.BuildId,
                    UpdatedAt = excluded.UpdatedAt;
                """;
            current.Parameters.AddWithValue("$resonatorId", resonatorId);
            current.Parameters.AddWithValue("$buildId", buildId);
            current.Parameters.AddWithValue("$updatedAt", verifiedAt);
            await current.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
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
                   b.Status, b.UserNote,
                   CASE WHEN cb.BuildId = b.Id THEN 1 ELSE 0 END AS IsCurrent
            FROM ResonatorBuilds b
            INNER JOIN GameResonators r ON r.Id = b.ResonatorId
            LEFT JOIN CurrentBuilds cb ON cb.ResonatorId = b.ResonatorId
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
                UserNote = reader.IsDBNull(10) ? null : reader.GetString(10),
                IsCurrent = reader.GetInt32(11) == 1
            });
        }

        return records;
    }

    public async Task<IReadOnlyList<BuildStatInput>> GetStatsAsync(
        long buildId,
        CancellationToken cancellationToken = default)
    {
        var stats = new List<BuildStatInput>();
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT StatKey, NumericValue, RawValue, Unit
            FROM ResonatorStats
            WHERE BuildId = $buildId
            ORDER BY StatKey;
            """;
        command.Parameters.AddWithValue("$buildId", buildId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            stats.Add(new BuildStatInput
            {
                StatKey = reader.GetString(0),
                NumericValue = reader.IsDBNull(1) ? null : reader.GetDouble(1),
                RawValue = reader.IsDBNull(2) ? "" : reader.GetString(2),
                Unit = reader.IsDBNull(3) ? "" : reader.GetString(3)
            });
        }
        return stats;
    }

    public async Task UpdateStatsAsync(
        long buildId,
        IReadOnlyCollection<BuildStatInput> stats,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var find = connection.CreateCommand())
        {
            find.Transaction = (SqliteTransaction)transaction;
            find.CommandText = "SELECT Status FROM ResonatorBuilds WHERE Id = $buildId;";
            find.Parameters.AddWithValue("$buildId", buildId);
            var status = await find.ExecuteScalarAsync(cancellationToken) as string;
            if (status is null)
                throw new InvalidOperationException("수정할 빌드를 찾을 수 없습니다.");
            if (status is not ("Draft" or "NeedsReview"))
                throw new InvalidOperationException("Draft 또는 NeedsReview 상태의 빌드 스탯만 수정할 수 있습니다.");
        }

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = (SqliteTransaction)transaction;
            delete.CommandText = "DELETE FROM ResonatorStats WHERE BuildId = $buildId;";
            delete.Parameters.AddWithValue("$buildId", buildId);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var stat in stats)
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT INTO ResonatorStats
                    (BuildId, StatKey, NumericValue, RawValue, Unit, Source, IsVerified)
                VALUES
                    ($buildId, $statKey, $numericValue, $rawValue, $unit, 'Manual', 0);
                """;
            insert.Parameters.AddWithValue("$buildId", buildId);
            insert.Parameters.AddWithValue("$statKey", stat.StatKey.Trim().ToUpperInvariant());
            insert.Parameters.AddWithValue("$numericValue", (object?)stat.NumericValue ?? DBNull.Value);
            insert.Parameters.AddWithValue("$rawValue", (object?)Normalize(stat.RawValue) ?? DBNull.Value);
            insert.Parameters.AddWithValue("$unit", (object?)Normalize(stat.Unit) ?? DBNull.Value);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task UpdateMetadataAsync(
        long buildId, string? gameVersion, int? level, int? ascension, int? resonanceChain,
        string? userNote, CancellationToken cancellationToken = default)
    {
        if (level is < 1) throw new ArgumentOutOfRangeException(nameof(level));
        if (ascension is < 0) throw new ArgumentOutOfRangeException(nameof(ascension));
        if (resonanceChain is < 0) throw new ArgumentOutOfRangeException(nameof(resonanceChain));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            UPDATE ResonatorBuilds
            SET GameVersion = $gameVersion, Level = $level, Ascension = $ascension,
                ResonanceChain = $resonanceChain, UserNote = $userNote
            WHERE Id = $buildId AND Status IN ('Draft', 'NeedsReview');
            """;
        command.Parameters.AddWithValue("$buildId", buildId);
        command.Parameters.AddWithValue("$gameVersion", (object?)Normalize(gameVersion) ?? DBNull.Value);
        command.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
        command.Parameters.AddWithValue("$ascension", (object?)ascension ?? DBNull.Value);
        command.Parameters.AddWithValue("$resonanceChain", (object?)resonanceChain ?? DBNull.Value);
        command.Parameters.AddWithValue("$userNote", (object?)Normalize(userNote) ?? DBNull.Value);
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            await using var find = connection.CreateCommand();
            find.Transaction = (SqliteTransaction)transaction;
            find.CommandText = "SELECT Status FROM ResonatorBuilds WHERE Id = $buildId;";
            find.Parameters.AddWithValue("$buildId", buildId);
            var status = await find.ExecuteScalarAsync(cancellationToken) as string;
            if (status is null) throw new InvalidOperationException("수정할 빌드를 찾을 수 없습니다.");
            throw new InvalidOperationException("Draft 또는 NeedsReview 상태의 빌드 메타데이터만 수정할 수 있습니다.");
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
