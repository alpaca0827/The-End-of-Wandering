using System.Globalization;
using Microsoft.Data.Sqlite;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class LegacyDatabaseImporter : ILegacyDatabaseImporter
{
    private readonly DatabaseInitializer _targetDatabase;

    public LegacyDatabaseImporter(DatabaseInitializer targetDatabase)
    {
        _targetDatabase = targetDatabase;
    }

    public async Task<LegacyImportSummary> ImportAsync(
        string sourceDatabasePath,
        CancellationToken cancellationToken = default)
    {
        var sourcePath = Path.GetFullPath(sourceDatabasePath);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("기존 WinForms 데이터베이스 파일을 찾을 수 없습니다.", sourcePath);
        if (string.Equals(sourcePath, Path.GetFullPath(_targetDatabase.DatabasePath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("WPF 데이터베이스 자체는 가져올 수 없습니다.");

        var sourceBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 5
        };

        await using var source = new SqliteConnection(sourceBuilder.ToString());
        await source.OpenAsync(cancellationToken);
        await using (var pragma = source.CreateCommand())
        {
            pragma.CommandText = "PRAGMA query_only = ON; PRAGMA busy_timeout = 5000;";
            await pragma.ExecuteNonQueryAsync(cancellationToken);
        }

        await ValidateSourceAsync(source, cancellationToken);
        var sourceResonators = await CountRowsAsync(source, "resonators", cancellationToken);
        var sourceStats = await CountRowsAsync(source, "stats", cancellationToken);
        var records = await ReadSourceAsync(source, cancellationToken);
        var eligibleResonators = records.Count;
        var ignoredResonators = sourceResonators - eligibleResonators;
        var eligibleStats = records.Sum(x => x.Stats.Count);
        var ignoredStats = sourceStats - eligibleStats;

        await using var target = _targetDatabase.CreateConnection();
        await target.OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await target.BeginTransactionAsync(cancellationToken);

        var importedResonators = 0;
        var skippedResonators = 0;
        var importedBuilds = 0;
        var importedStats = 0;
        var normalizedSourcePath = sourcePath.ToUpperInvariant();

        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await HasMappingAsync(target, transaction, normalizedSourcePath, record.Id, cancellationToken))
            {
                skippedResonators++;
                continue;
            }

            var resonatorId = await FindOrCreateResonatorAsync(target, transaction, record, cancellationToken);
            var buildId = await InsertBuildAsync(target, transaction, resonatorId, record, cancellationToken);
            var statCount = await InsertStatsAsync(target, transaction, buildId, record.Stats, cancellationToken);
            await InsertMappingAsync(target, transaction, normalizedSourcePath, record.Id, resonatorId, buildId, cancellationToken);

            importedResonators++;
            importedBuilds++;
            importedStats += statCount;
        }

        await transaction.CommitAsync(cancellationToken);
        return new LegacyImportSummary(sourceResonators, eligibleResonators, ignoredResonators,
            importedResonators, skippedResonators, sourceStats, eligibleStats, ignoredStats,
            importedBuilds, importedStats, eligibleStats - importedStats);
    }

    private static async Task<int> CountRowsAsync(
        SqliteConnection connection,
        string table,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM \"{table}\";";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    private static async Task ValidateSourceAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using (var check = connection.CreateCommand())
        {
            check.CommandText = "PRAGMA quick_check;";
            var result = Convert.ToString(await check.ExecuteScalarAsync(cancellationToken));
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"WinForms 데이터베이스 무결성 검사에 실패했습니다: {result}");
        }

        await RequireColumnsAsync(connection, "resonators",
            new[] { "id", "key", "name", "element", "weapon_type", "level", "ascension", "resonance_chain", "created_at", "updated_at", "last_scanned_at" },
            cancellationToken);
        await RequireColumnsAsync(connection, "stats",
            new[] { "resonator_id", "key", "label", "numeric_value", "raw_value", "unit" },
            cancellationToken);
    }

    private static async Task RequireColumnsAsync(
        SqliteConnection connection,
        string table,
        IEnumerable<string> required,
        CancellationToken cancellationToken)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info(\"{table}\");";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            columns.Add(reader.GetString(1));

        var missing = required.Where(x => !columns.Contains(x)).ToArray();
        if (missing.Length > 0)
            throw new InvalidDataException($"지원하지 않는 WinForms 데이터베이스 구조입니다. {table} 테이블에 필요한 열이 없습니다: {string.Join(", ", missing)}");
    }

    private static async Task<List<LegacyResonator>> ReadSourceAsync(
        SqliteConnection source,
        CancellationToken cancellationToken)
    {
        var records = new List<LegacyResonator>();
        await using (var command = source.CreateCommand())
        {
            command.CommandText = """
                SELECT id, key, name, element, weapon_type, level, ascension, resonance_chain,
                       created_at, updated_at, last_scanned_at
                FROM resonators
                ORDER BY id;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var name = reader.IsDBNull(2) ? "" : reader.GetString(2).Trim();
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                records.Add(new LegacyResonator
                {
                    Id = reader.GetInt64(0),
                    Key = reader.IsDBNull(1) ? "" : reader.GetString(1).Trim(),
                    Name = name,
                    Element = ReadNullableString(reader, 3),
                    WeaponType = ReadNullableString(reader, 4),
                    Level = ReadNullableInt(reader, 5),
                    Ascension = ReadNullableInt(reader, 6),
                    ResonanceChain = ReadNullableInt(reader, 7),
                    CreatedAt = ReadDate(reader, 8),
                    UpdatedAt = ReadDate(reader, 9),
                    LastScannedAt = ReadNullableDate(reader, 10)
                });
            }
        }

        var byId = records.ToDictionary(x => x.Id);
        await using (var command = source.CreateCommand())
        {
            command.CommandText = """
                SELECT resonator_id, key, numeric_value, raw_value, unit
                FROM stats
                ORDER BY resonator_id, key;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = reader.GetInt64(0);
                if (!byId.TryGetValue(id, out var record))
                    continue;
                var key = reader.IsDBNull(1) ? "" : reader.GetString(1).Trim();
                if (string.IsNullOrWhiteSpace(key) || record.Stats.ContainsKey(key))
                    continue;
                double? numeric = reader.IsDBNull(2) ? null : reader.GetDouble(2);
                if (numeric.HasValue && (double.IsNaN(numeric.Value) || double.IsInfinity(numeric.Value)))
                    numeric = null;
                var raw = ReadNullableString(reader, 3);
                if (!numeric.HasValue && string.IsNullOrWhiteSpace(raw))
                    continue;
                record.Stats.Add(key, new LegacyStat
                {
                    Key = key.ToUpperInvariant(),
                    NumericValue = numeric,
                    RawValue = raw,
                    Unit = ReadNullableString(reader, 4)
                });
            }
        }

        return records;
    }

    private static async Task<bool> HasMappingAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sourcePath,
        long sourceId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1 FROM LegacyImportMappings
            WHERE SourceDatabasePath = $path AND LegacyResonatorId = $id;
            """;
        command.Parameters.AddWithValue("$path", sourcePath);
        command.Parameters.AddWithValue("$id", sourceId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    private static async Task<long> FindOrCreateResonatorAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        LegacyResonator record,
        CancellationToken cancellationToken)
    {
        var gameKey = "legacy:" + (string.IsNullOrWhiteSpace(record.Key) ? record.Id.ToString(CultureInfo.InvariantCulture) : record.Key);
        await using (var find = connection.CreateCommand())
        {
            find.Transaction = transaction;
            find.CommandText = """
                SELECT Id FROM GameResonators
                WHERE GameKey = $gameKey OR (Name = $name COLLATE NOCASE AND IsAvailable = 1)
                ORDER BY CASE WHEN GameKey = $gameKey THEN 0 ELSE 1 END
                LIMIT 1;
                """;
            find.Parameters.AddWithValue("$gameKey", gameKey);
            find.Parameters.AddWithValue("$name", record.Name);
            var existing = await find.ExecuteScalarAsync(cancellationToken);
            if (existing is not null)
                return Convert.ToInt64(existing);
        }

        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO GameResonators
                (GameKey, Name, ElementKey, WeaponTypeKey, IsAvailable, UpdatedAt)
            VALUES
                ($gameKey, $name, $element, $weapon, 1, $updatedAt)
            RETURNING Id;
            """;
        insert.Parameters.AddWithValue("$gameKey", gameKey);
        insert.Parameters.AddWithValue("$name", record.Name);
        insert.Parameters.AddWithValue("$element", (object?)Normalize(record.Element) ?? DBNull.Value);
        insert.Parameters.AddWithValue("$weapon", (object?)Normalize(record.WeaponType) ?? DBNull.Value);
        insert.Parameters.AddWithValue("$updatedAt", record.UpdatedAt.ToUniversalTime().ToString("O"));
        return Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<long> InsertBuildAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long resonatorId,
        LegacyResonator record,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ResonatorBuilds
                (ResonatorId, CapturedAt, Level, Ascension, ResonanceChain,
                 CollectionMethod, Status, UserNote, CreatedAt)
            VALUES
                ($resonatorId, $capturedAt, $level, $ascension, $chain,
                 'Imported', 'NeedsReview', $note, $createdAt)
            RETURNING Id;
            """;
        command.Parameters.AddWithValue("$resonatorId", resonatorId);
        command.Parameters.AddWithValue("$capturedAt", (record.LastScannedAt ?? record.UpdatedAt).ToUniversalTime().ToString("O"));
        command.Parameters.AddWithValue("$level", (object?)(record.Level is >= 1 ? record.Level : null) ?? DBNull.Value);
        command.Parameters.AddWithValue("$ascension", (object?)(record.Ascension is >= 0 ? record.Ascension : null) ?? DBNull.Value);
        command.Parameters.AddWithValue("$chain", (object?)(record.ResonanceChain is >= 0 ? record.ResonanceChain : null) ?? DBNull.Value);
        command.Parameters.AddWithValue("$note", $"기존 WinForms 데이터 가져오기 (원본 공명자 ID: {record.Id})");
        command.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O"));
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<int> InsertStatsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long buildId,
        IReadOnlyDictionary<string, LegacyStat> stats,
        CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var stat in stats.Values)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO ResonatorStats
                    (BuildId, StatKey, NumericValue, RawValue, Unit, Source, IsVerified)
                VALUES
                    ($buildId, $key, $numeric, $raw, $unit, 'Imported', 0);
                """;
            command.Parameters.AddWithValue("$buildId", buildId);
            command.Parameters.AddWithValue("$key", stat.Key);
            command.Parameters.AddWithValue("$numeric", (object?)stat.NumericValue ?? DBNull.Value);
            command.Parameters.AddWithValue("$raw", (object?)Normalize(stat.RawValue) ?? DBNull.Value);
            command.Parameters.AddWithValue("$unit", (object?)Normalize(stat.Unit) ?? DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellationToken);
            count++;
        }
        return count;
    }

    private static async Task InsertMappingAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sourcePath,
        long sourceId,
        long targetResonatorId,
        long targetBuildId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO LegacyImportMappings
                (SourceDatabasePath, LegacyResonatorId, TargetResonatorId, TargetBuildId, ImportedAt)
            VALUES ($path, $sourceId, $resonatorId, $buildId, $importedAt);
            """;
        command.Parameters.AddWithValue("$path", sourcePath);
        command.Parameters.AddWithValue("$sourceId", sourceId);
        command.Parameters.AddWithValue("$resonatorId", targetResonatorId);
        command.Parameters.AddWithValue("$buildId", targetBuildId);
        command.Parameters.AddWithValue("$importedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string? ReadNullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int? ReadNullableInt(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static DateTimeOffset ReadDate(SqliteDataReader reader, int ordinal) =>
        ParseDate(ReadNullableString(reader, ordinal)) ?? DateTimeOffset.UtcNow;

    private static DateTimeOffset? ReadNullableDate(SqliteDataReader reader, int ordinal) =>
        ParseDate(ReadNullableString(reader, ordinal));

    private static DateTimeOffset? ParseDate(string? value) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : null;

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed class LegacyResonator
    {
        public long Id { get; init; }
        public string Key { get; init; } = "";
        public string Name { get; init; } = "";
        public string? Element { get; init; }
        public string? WeaponType { get; init; }
        public int? Level { get; init; }
        public int? Ascension { get; init; }
        public int? ResonanceChain { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public DateTimeOffset UpdatedAt { get; init; }
        public DateTimeOffset? LastScannedAt { get; init; }
        public Dictionary<string, LegacyStat> Stats { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class LegacyStat
    {
        public string Key { get; init; } = "";
        public double? NumericValue { get; init; }
        public string? RawValue { get; init; }
        public string? Unit { get; init; }
    }
}
