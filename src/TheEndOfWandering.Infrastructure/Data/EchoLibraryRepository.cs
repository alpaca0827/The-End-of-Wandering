using Microsoft.Data.Sqlite;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class EchoLibraryRepository : IEchoLibraryRepository
{
    private const int MaximumBatchSize = 5000;
    private readonly DatabaseInitializer _database;

    public EchoLibraryRepository(DatabaseInitializer database)
    {
        _database = database;
    }

    public async Task<long> AddAsync(
        string name, int? cost, string? setKey, int? level,
        EchoStatInput mainStat, IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default)
    {
        name = ValidateEchoInput(name, cost, level, mainStat, subStats);
        var suppliedSubStats = (subStats ?? Array.Empty<EchoStatInput>())
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) || x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
            .OrderBy(x => x.DisplayOrder)
            .ToList();

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long echoId;
        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT INTO EchoLibrary (NameRaw, Cost, SetKey, Level, SavedAt)
                VALUES ($name, $cost, $setKey, $level, $savedAt)
                RETURNING Id;
                """;
            insert.Parameters.AddWithValue("$name", name.Trim());
            insert.Parameters.AddWithValue("$cost", (object?)cost ?? DBNull.Value);
            insert.Parameters.AddWithValue("$setKey", (object?)Normalize(setKey) ?? DBNull.Value);
            insert.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
            insert.Parameters.AddWithValue("$savedAt", DateTimeOffset.UtcNow.ToString("O"));
            echoId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
        }

        await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, mainStat, "Main", 0, cancellationToken);
        for (var i = 0; i < suppliedSubStats.Count; i++)
            await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, suppliedSubStats[i], "Sub", i, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return echoId;
    }

    public async Task AddManyAsync(IReadOnlyCollection<EchoLibraryRecord> echoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(echoes);
        cancellationToken.ThrowIfCancellationRequested();
        if (echoes.Count > MaximumBatchSize)
            throw new ArgumentOutOfRangeException(nameof(echoes), $"한 번에 최대 {MaximumBatchSize}개의 에코만 추가할 수 있습니다.");

        var validatedEchoes = echoes.Select(echo =>
        {
            ArgumentNullException.ThrowIfNull(echo);
            var normalizedName = ValidateEchoInput(
                echo.NameRaw, echo.Cost, echo.Level, echo.MainStat, echo.SubStats);
            return new EchoLibraryRecord
            {
                NameRaw = normalizedName,
                Cost = echo.Cost,
                SetKey = echo.SetKey,
                Level = echo.Level,
                MainStat = echo.MainStat,
                SubStats = echo.SubStats
            };
        }).ToList();
        if (validatedEchoes.Count == 0) return;

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var echo in validatedEchoes)
        {
            long echoId;
            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = (SqliteTransaction)transaction;
                insert.CommandText = """
                    INSERT INTO EchoLibrary (NameRaw, Cost, SetKey, Level, SavedAt)
                    VALUES ($name, $cost, $setKey, $level, $savedAt)
                    RETURNING Id;
                    """;
                insert.Parameters.AddWithValue("$name", echo.NameRaw.Trim());
                insert.Parameters.AddWithValue("$cost", (object?)echo.Cost ?? DBNull.Value);
                insert.Parameters.AddWithValue("$setKey", (object?)Normalize(echo.SetKey) ?? DBNull.Value);
                insert.Parameters.AddWithValue("$level", (object?)echo.Level ?? DBNull.Value);
                insert.Parameters.AddWithValue("$savedAt", DateTimeOffset.UtcNow.ToString("O"));
                echoId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
            }

            await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, echo.MainStat, "Main", 0, cancellationToken);
            var subStats = echo.SubStats
                .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) || x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
                .OrderBy(x => x.DisplayOrder)
                .ToList();
            for (var i = 0; i < subStats.Count; i++)
                await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, subStats[i], "Sub", i, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        long echoId, string name, int? cost, string? setKey, int? level,
        EchoStatInput mainStat, IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default)
    {
        if (echoId <= 0) throw new ArgumentOutOfRangeException(nameof(echoId));
        name = ValidateEchoInput(name, cost, level, mainStat, subStats);
        var suppliedSubStats = (subStats ?? Array.Empty<EchoStatInput>())
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) || x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
            .OrderBy(x => x.DisplayOrder)
            .ToList();

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var update = connection.CreateCommand())
        {
            update.Transaction = (SqliteTransaction)transaction;
            update.CommandText = """
                UPDATE EchoLibrary
                SET NameRaw = $name, Cost = $cost, SetKey = $setKey, Level = $level
                WHERE Id = $id;
                """;
            update.Parameters.AddWithValue("$id", echoId);
            update.Parameters.AddWithValue("$name", name.Trim());
            update.Parameters.AddWithValue("$cost", (object?)cost ?? DBNull.Value);
            update.Parameters.AddWithValue("$setKey", (object?)Normalize(setKey) ?? DBNull.Value);
            update.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                throw new InvalidOperationException("수정할 보관함 에코를 찾을 수 없습니다.");
        }

        await using (var deleteStats = connection.CreateCommand())
        {
            deleteStats.Transaction = (SqliteTransaction)transaction;
            deleteStats.CommandText = "DELETE FROM EchoLibraryStats WHERE EchoId = $id;";
            deleteStats.Parameters.AddWithValue("$id", echoId);
            await deleteStats.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, mainStat, "Main", 0, cancellationToken);
        for (var i = 0; i < suppliedSubStats.Count; i++)
            await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, suppliedSubStats[i], "Sub", i, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(long echoId, CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM EchoLibrary WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", echoId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException("삭제할 보관함 에코를 찾을 수 없습니다.");
    }

    public async Task<IReadOnlyList<EchoLibraryRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var records = new List<EchoLibraryRecord>();
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT Id, NameRaw, Cost, SetKey, Level, SavedAt
                FROM EchoLibrary
                ORDER BY SavedAt DESC, Id DESC;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                records.Add(new EchoLibraryRecord
                {
                    Id = reader.GetInt64(0),
                    NameRaw = reader.GetString(1),
                    Cost = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    SetKey = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Level = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    SavedAt = DateTimeOffset.Parse(reader.GetString(5))
                });
            }
        }

        foreach (var record in records)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT StatType, StatKey, NumericValue, RawValue, Unit, DisplayOrder
                FROM EchoLibraryStats
                WHERE EchoId = $echoId
                ORDER BY CASE StatType WHEN 'Main' THEN 0 ELSE 1 END, DisplayOrder;
                """;
            command.Parameters.AddWithValue("$echoId", record.Id);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var stat = new EchoStatInput
                {
                    StatKey = reader.GetString(1),
                    NumericValue = reader.IsDBNull(2) ? null : reader.GetDouble(2),
                    RawValue = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    Unit = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    DisplayOrder = reader.GetInt32(5)
                };
                if (reader.GetString(0) == "Main") record.MainStat = stat;
                else record.SubStats.Add(stat);
            }
        }

        return records;
    }

    private static async Task InsertStatAsync(
        SqliteConnection connection, SqliteTransaction transaction, long echoId,
        EchoStatInput stat, string type, int order, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO EchoLibraryStats
                (EchoId, StatType, StatKey, NumericValue, RawValue, Unit, DisplayOrder)
            VALUES
                ($echoId, $type, $key, $numeric, $raw, $unit, $order);
            """;
        command.Parameters.AddWithValue("$echoId", echoId);
        command.Parameters.AddWithValue("$type", type);
        command.Parameters.AddWithValue("$key", stat.StatKey.Trim().ToUpperInvariant());
        command.Parameters.AddWithValue("$numeric", (object?)stat.NumericValue ?? DBNull.Value);
        command.Parameters.AddWithValue("$raw", (object?)Normalize(stat.RawValue) ?? DBNull.Value);
        command.Parameters.AddWithValue("$unit", (object?)Normalize(stat.Unit) ?? DBNull.Value);
        command.Parameters.AddWithValue("$order", order);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string ValidateEchoInput(
        string name,
        int? cost,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats) =>
        EchoRules.ValidateSlot(1, 1, name, cost, level, mainStat, subStats);

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
