using Microsoft.Data.Sqlite;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Application.Abstractions;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class EchoRepository : IEchoRepository
{
    private readonly DatabaseInitializer _database;

    public EchoRepository(DatabaseInitializer database)
    {
        _database = database;
    }

    public async Task SaveSlotAsync(
        long buildId,
        int slotIndex,
        string name,
        int? cost,
        string? setKey,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default)
    {
        if (slotIndex is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slotIndex), "에코 슬롯은 1~5만 사용할 수 있습니다.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("에코 이름을 입력해 주세요.", nameof(name));
        if (cost is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(cost), "코스트는 0~4 범위로 입력해 주세요.");
        if (level is < 0)
            throw new ArgumentOutOfRangeException(nameof(level));
        ValidateStat(mainStat, nameof(mainStat));

        var suppliedSubStats = (subStats ?? Array.Empty<EchoStatInput>())
            .Where(x => !string.IsNullOrWhiteSpace(x.StatKey) ||
                x.NumericValue.HasValue || !string.IsNullOrWhiteSpace(x.RawValue))
            .OrderBy(x => x.DisplayOrder)
            .ToList();

        foreach (var stat in suppliedSubStats)
            ValidateStat(stat, nameof(subStats));

        if (suppliedSubStats.GroupBy(x => x.StatKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
            throw new ArgumentException("같은 부옵션 키를 중복 입력할 수 없습니다.", nameof(subStats));
        if (suppliedSubStats.Any(x => string.Equals(
            x.StatKey.Trim(), mainStat.StatKey.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("주옵션과 부옵션의 스탯 키는 중복될 수 없습니다.", nameof(subStats));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var build = connection.CreateCommand())
        {
            build.Transaction = (SqliteTransaction)transaction;
            build.CommandText = "SELECT Status FROM ResonatorBuilds WHERE Id = $buildId;";
            build.Parameters.AddWithValue("$buildId", buildId);
            var status = await build.ExecuteScalarAsync(cancellationToken) as string;
            if (status is not ("Draft" or "NeedsReview"))
                throw new InvalidOperationException("에코는 Draft 또는 NeedsReview 빌드에만 저장할 수 있습니다.");
        }

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = (SqliteTransaction)transaction;
            delete.CommandText = "DELETE FROM Echoes WHERE BuildId = $buildId AND SlotIndex = $slotIndex;";
            delete.Parameters.AddWithValue("$buildId", buildId);
            delete.Parameters.AddWithValue("$slotIndex", slotIndex);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        long echoId;
        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT INTO Echoes
                    (BuildId, SlotIndex, NameRaw, Cost, SetKey, Level, Source, IsVerified)
                VALUES
                    ($buildId, $slotIndex, $name, $cost, $setKey, $level, 'Manual', 0)
                RETURNING Id;
                """;
            insert.Parameters.AddWithValue("$buildId", buildId);
            insert.Parameters.AddWithValue("$slotIndex", slotIndex);
            insert.Parameters.AddWithValue("$name", name.Trim());
            insert.Parameters.AddWithValue("$cost", (object?)cost ?? DBNull.Value);
            insert.Parameters.AddWithValue("$setKey", (object?)Normalize(setKey) ?? DBNull.Value);
            insert.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
            echoId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
        }

        await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, mainStat, "Main", 0, cancellationToken);
        for (var i = 0; i < suppliedSubStats.Count; i++)
            await InsertStatAsync(connection, (SqliteTransaction)transaction, echoId, suppliedSubStats[i], "Sub", i, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveSlotAsync(long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        if (slotIndex is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slotIndex));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var build = connection.CreateCommand())
        {
            build.Transaction = (SqliteTransaction)transaction;
            build.CommandText = "SELECT Status FROM ResonatorBuilds WHERE Id = $buildId;";
            build.Parameters.AddWithValue("$buildId", buildId);
            var status = await build.ExecuteScalarAsync(cancellationToken) as string;
            if (status is not ("Draft" or "NeedsReview"))
                throw new InvalidOperationException("확정된 빌드의 에코는 제거할 수 없습니다.");
        }

        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = "DELETE FROM Echoes WHERE BuildId = $buildId AND SlotIndex = $slotIndex;";
        command.Parameters.AddWithValue("$buildId", buildId);
        command.Parameters.AddWithValue("$slotIndex", slotIndex);
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EchoSlotRecord>> GetSlotsAsync(long buildId, CancellationToken cancellationToken = default)
    {
        var slots = new List<EchoSlotRecord>();
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT Id, BuildId, SlotIndex, NameRaw, Cost, SetKey, Level, Source, IsVerified
                FROM Echoes
                WHERE BuildId = $buildId
                ORDER BY SlotIndex;
                """;
            command.Parameters.AddWithValue("$buildId", buildId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                slots.Add(new EchoSlotRecord
                {
                    Id = reader.GetInt64(0),
                    BuildId = reader.GetInt64(1),
                    SlotIndex = reader.GetInt32(2),
                    NameRaw = reader.GetString(3),
                    Cost = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    SetKey = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Level = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    Source = reader.GetString(7),
                    IsVerified = reader.GetInt32(8) == 1
                });
            }
        }

        foreach (var slot in slots)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT StatType, StatKey, NumericValue, RawValue, Unit, DisplayOrder
                FROM EchoStats
                WHERE EchoId = $echoId
                ORDER BY CASE StatType WHEN 'Main' THEN 0 ELSE 1 END, DisplayOrder;
                """;
            command.Parameters.AddWithValue("$echoId", slot.Id);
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
                if (reader.GetString(0) == "Main") slot.MainStat = stat;
                else slot.SubStats.Add(stat);
            }
        }

        return slots;
    }

    private static async Task InsertStatAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long echoId,
        EchoStatInput stat,
        string statType,
        int displayOrder,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO EchoStats
                (EchoId, StatType, StatKey, NumericValue, RawValue, Unit, DisplayOrder, Source, IsVerified)
            VALUES
                ($echoId, $statType, $statKey, $numericValue, $rawValue, $unit, $displayOrder, 'Manual', 0);
            """;
        command.Parameters.AddWithValue("$echoId", echoId);
        command.Parameters.AddWithValue("$statType", statType);
        command.Parameters.AddWithValue("$statKey", stat.StatKey.Trim().ToUpperInvariant());
        command.Parameters.AddWithValue("$numericValue", (object?)stat.NumericValue ?? DBNull.Value);
        command.Parameters.AddWithValue("$rawValue", (object?)Normalize(stat.RawValue) ?? DBNull.Value);
        command.Parameters.AddWithValue("$unit", (object?)Normalize(stat.Unit) ?? DBNull.Value);
        command.Parameters.AddWithValue("$displayOrder", displayOrder);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void ValidateStat(EchoStatInput stat, string parameterName)
    {
        if (stat is null || string.IsNullOrWhiteSpace(stat.StatKey))
            throw new ArgumentException("스탯 키를 입력해 주세요.", parameterName);
        if (!stat.NumericValue.HasValue && string.IsNullOrWhiteSpace(stat.RawValue))
            throw new ArgumentException("스탯 값 또는 원본 값을 입력해 주세요.", parameterName);
        if (stat.NumericValue.HasValue &&
            (double.IsNaN(stat.NumericValue.Value) || double.IsInfinity(stat.NumericValue.Value)))
            throw new ArgumentException("스탯 값은 유효한 숫자여야 합니다.", parameterName);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
