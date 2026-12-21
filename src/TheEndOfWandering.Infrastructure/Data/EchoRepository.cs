using Microsoft.Data.Sqlite;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Application.Abstractions;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class EchoRepository : IEchoRepository
{
    private sealed record ValidatedEchoSlot(
        int SlotIndex,
        string Name,
        int? Cost,
        string? SetKey,
        int? Level,
        EchoStatInput MainStat,
        IReadOnlyList<EchoStatInput> SubStats);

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
        var slot = ValidateSlotInput(slotIndex, name, cost, setKey, level, mainStat, subStats);

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var sqliteTransaction = (SqliteTransaction)transaction;

        await EnsureEditableBuildAsync(connection, sqliteTransaction, buildId,
            "에코는 Draft 또는 NeedsReview 빌드에만 저장할 수 있습니다.", cancellationToken);

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = sqliteTransaction;
            delete.CommandText = "DELETE FROM Echoes WHERE BuildId = $buildId AND SlotIndex = $slotIndex;";
            delete.Parameters.AddWithValue("$buildId", buildId);
            delete.Parameters.AddWithValue("$slotIndex", slot.SlotIndex);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        var echoId = await InsertEchoAsync(connection, sqliteTransaction, buildId, slot, cancellationToken);
        await InsertStatsAsync(connection, sqliteTransaction, echoId, slot, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ReplaceSlotsAsync(
        long buildId,
        IReadOnlyCollection<EchoSlotInput> slots,
        CancellationToken cancellationToken = default)
    {
        if (buildId <= 0)
            throw new ArgumentOutOfRangeException(nameof(buildId));
        if (slots is null)
            throw new ArgumentNullException(nameof(slots));
        if (slots.Count is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slots), "빌드에 저장할 에코는 1~5개여야 합니다.");
        if (slots.Any(slot => slot is null))
            throw new ArgumentException("에코 슬롯 목록에 null 항목이 포함되어 있습니다.", nameof(slots));

        var validatedSlots = slots
            .Select(slot => ValidateSlotInput(
                slot.SlotIndex, slot.NameRaw, slot.Cost, slot.SetKey, slot.Level, slot.MainStat, slot.SubStats))
            .ToList();

        if (validatedSlots.GroupBy(slot => slot.SlotIndex).Any(group => group.Count() > 1))
            throw new ArgumentException("같은 에코 슬롯 번호를 중복 지정할 수 없습니다.", nameof(slots));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var sqliteTransaction = (SqliteTransaction)transaction;

        await EnsureEditableBuildAsync(connection, sqliteTransaction, buildId,
            "에코는 Draft 또는 NeedsReview 빌드에만 저장할 수 있습니다.", cancellationToken);

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = sqliteTransaction;
            delete.CommandText = "DELETE FROM Echoes WHERE BuildId = $buildId;";
            delete.Parameters.AddWithValue("$buildId", buildId);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var slot in validatedSlots)
        {
            var echoId = await InsertEchoAsync(connection, sqliteTransaction, buildId, slot, cancellationToken);
            await InsertStatsAsync(connection, sqliteTransaction, echoId, slot, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveSlotAsync(long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        if (slotIndex is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(slotIndex));

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var sqliteTransaction = (SqliteTransaction)transaction;

        await EnsureEditableBuildAsync(connection, sqliteTransaction, buildId,
            "확정된 빌드의 에코는 제거할 수 없습니다.", cancellationToken);

        await using var command = connection.CreateCommand();
        command.Transaction = sqliteTransaction;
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

    private static ValidatedEchoSlot ValidateSlotInput(
        int slotIndex,
        string name,
        int? cost,
        string? setKey,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats)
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

        if (subStats is not null && subStats.Any(x => x is null))
            throw new ArgumentException("부옵션 항목은 null일 수 없습니다.", nameof(subStats));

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

        return new ValidatedEchoSlot(
            slotIndex, name.Trim(), cost, Normalize(setKey), level, mainStat, suppliedSubStats);
    }

    private static async Task EnsureEditableBuildAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long buildId,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        await using var build = connection.CreateCommand();
        build.Transaction = transaction;
        build.CommandText = "SELECT Status FROM ResonatorBuilds WHERE Id = $buildId;";
        build.Parameters.AddWithValue("$buildId", buildId);
        var status = await build.ExecuteScalarAsync(cancellationToken) as string;
        if (status is not ("Draft" or "NeedsReview"))
            throw new InvalidOperationException(errorMessage);
    }

    private static async Task<long> InsertEchoAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long buildId,
        ValidatedEchoSlot slot,
        CancellationToken cancellationToken)
    {
        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO Echoes
                (BuildId, SlotIndex, NameRaw, Cost, SetKey, Level, Source, IsVerified)
            VALUES
                ($buildId, $slotIndex, $name, $cost, $setKey, $level, 'Manual', 0)
            RETURNING Id;
            """;
        insert.Parameters.AddWithValue("$buildId", buildId);
        insert.Parameters.AddWithValue("$slotIndex", slot.SlotIndex);
        insert.Parameters.AddWithValue("$name", slot.Name);
        insert.Parameters.AddWithValue("$cost", (object?)slot.Cost ?? DBNull.Value);
        insert.Parameters.AddWithValue("$setKey", (object?)slot.SetKey ?? DBNull.Value);
        insert.Parameters.AddWithValue("$level", (object?)slot.Level ?? DBNull.Value);
        return Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task InsertStatsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long echoId,
        ValidatedEchoSlot slot,
        CancellationToken cancellationToken)
    {
        await InsertStatAsync(connection, transaction, echoId, slot.MainStat, "Main", 0, cancellationToken);
        for (var i = 0; i < slot.SubStats.Count; i++)
            await InsertStatAsync(connection, transaction, echoId, slot.SubStats[i], "Sub", i, cancellationToken);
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

    private static void ValidateStat(EchoStatInput? stat, string parameterName)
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
