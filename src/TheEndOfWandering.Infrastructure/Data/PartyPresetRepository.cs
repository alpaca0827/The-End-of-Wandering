using Microsoft.Data.Sqlite;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class PartyPresetRepository : IPartyPresetRepository
{
    private readonly DatabaseInitializer _database;

    public PartyPresetRepository(DatabaseInitializer database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<IReadOnlyList<PartyPresetRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var presets = new List<PartyPresetRecord>();
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT Id, Name, Description, CreatedAt, UpdatedAt
                FROM PartyPresets
                ORDER BY UpdatedAt DESC, Id DESC;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                presets.Add(new PartyPresetRecord
                {
                    Id = reader.GetInt64(0),
                    Name = reader.GetString(1),
                    Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                    CreatedAt = DateTimeOffset.Parse(reader.GetString(3)),
                    UpdatedAt = DateTimeOffset.Parse(reader.GetString(4))
                });
            }
        }

        for (var presetIndex = 0; presetIndex < presets.Count; presetIndex++)
        {
            var preset = presets[presetIndex];
            var members = new List<PartyPresetMember>();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT m.SlotIndex, m.ResonatorId, m.BuildId, r.Name
                FROM PartyPresetMembers m
                LEFT JOIN GameResonators r ON r.Id = m.ResonatorId
                WHERE m.PresetId = $presetId
                ORDER BY m.SlotIndex;
                """;
            command.Parameters.AddWithValue("$presetId", preset.Id);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                members.Add(new PartyPresetMember
                {
                    SlotIndex = reader.GetInt32(0),
                    ResonatorId = reader.IsDBNull(1) ? null : reader.GetInt64(1),
                    BuildId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                    ResonatorName = reader.IsDBNull(3) ? null : reader.GetString(3)
                });
            }
            presets[presetIndex] = new PartyPresetRecord
            {
                Id = preset.Id,
                Name = preset.Name,
                Description = preset.Description,
                CreatedAt = preset.CreatedAt,
                UpdatedAt = preset.UpdatedAt,
                Members = members
            };
        }

        return presets;
    }

    public async Task<long> SaveAsync(
        long? presetId,
        string name,
        string? description,
        IReadOnlyCollection<PartyPresetMember> members,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80)
            throw new ArgumentException("파티 이름은 1~80자로 입력해야 합니다.", nameof(name));
        ValidateMembers(members);

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var member in members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (member.ResonatorId is not long resonatorId)
                continue;

            await using (var resonatorCheck = connection.CreateCommand())
            {
                resonatorCheck.Transaction = (SqliteTransaction)transaction;
                resonatorCheck.CommandText = """
                    SELECT COUNT(*) FROM GameResonators
                    WHERE Id = $id AND IsAvailable = 1;
                    """;
                resonatorCheck.Parameters.AddWithValue("$id", resonatorId);
                if (Convert.ToInt32(await resonatorCheck.ExecuteScalarAsync(cancellationToken)) != 1)
                    throw new InvalidOperationException($"슬롯 {member.SlotIndex}의 공명자를 찾을 수 없거나 사용할 수 없습니다.");
            }

            if (member.BuildId is long buildId)
            {
                await using var buildCheck = connection.CreateCommand();
                buildCheck.Transaction = (SqliteTransaction)transaction;
                buildCheck.CommandText = """
                    SELECT COUNT(*) FROM ResonatorBuilds
                    WHERE Id = $buildId AND ResonatorId = $resonatorId;
                    """;
                buildCheck.Parameters.AddWithValue("$buildId", buildId);
                buildCheck.Parameters.AddWithValue("$resonatorId", resonatorId);
                if (Convert.ToInt32(await buildCheck.ExecuteScalarAsync(cancellationToken)) != 1)
                    throw new InvalidOperationException($"슬롯 {member.SlotIndex}의 빌드가 선택한 공명자에 속하지 않습니다.");
            }
        }

        var now = DateTimeOffset.UtcNow.ToString("O");
        long savedId;
        if (presetId is long existingId)
        {
            await using var update = connection.CreateCommand();
            update.Transaction = (SqliteTransaction)transaction;
            update.CommandText = """
                UPDATE PartyPresets
                SET Name = $name, Description = $description, UpdatedAt = $updatedAt
                WHERE Id = $id;
                """;
            update.Parameters.AddWithValue("$id", existingId);
            update.Parameters.AddWithValue("$name", name.Trim());
            update.Parameters.AddWithValue("$description", (object?)description ?? DBNull.Value);
            update.Parameters.AddWithValue("$updatedAt", now);
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                throw new InvalidOperationException("수정할 파티 프리셋을 찾을 수 없습니다.");
            savedId = existingId;
        }
        else
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT INTO PartyPresets (Name, Description, CreatedAt, UpdatedAt)
                VALUES ($name, $description, $createdAt, $updatedAt)
                RETURNING Id;
                """;
            insert.Parameters.AddWithValue("$name", name.Trim());
            insert.Parameters.AddWithValue("$description", (object?)description ?? DBNull.Value);
            insert.Parameters.AddWithValue("$createdAt", now);
            insert.Parameters.AddWithValue("$updatedAt", now);
            savedId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
        }

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = (SqliteTransaction)transaction;
            delete.CommandText = "DELETE FROM PartyPresetMembers WHERE PresetId = $id;";
            delete.Parameters.AddWithValue("$id", savedId);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var member in members.OrderBy(x => x.SlotIndex))
        {
            await using var insertMember = connection.CreateCommand();
            insertMember.Transaction = (SqliteTransaction)transaction;
            insertMember.CommandText = """
                INSERT INTO PartyPresetMembers (PresetId, SlotIndex, ResonatorId, BuildId)
                VALUES ($presetId, $slotIndex, $resonatorId, $buildId);
                """;
            insertMember.Parameters.AddWithValue("$presetId", savedId);
            insertMember.Parameters.AddWithValue("$slotIndex", member.SlotIndex);
            insertMember.Parameters.AddWithValue("$resonatorId", (object?)member.ResonatorId ?? DBNull.Value);
            insertMember.Parameters.AddWithValue("$buildId", (object?)member.BuildId ?? DBNull.Value);
            await insertMember.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return savedId;
    }

    private static void ValidateMembers(IReadOnlyCollection<PartyPresetMember> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        if (members.Count != 3 || members.Any(x => x is null) ||
            !members.Select(x => x.SlotIndex).OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 }))
            throw new ArgumentException("파티 슬롯은 1, 2, 3번을 각각 한 번씩 지정해야 합니다.", nameof(members));
        if (members.Any(x => x.ResonatorId is <= 0 || x.BuildId is <= 0 ||
                             (x.BuildId.HasValue && !x.ResonatorId.HasValue)))
            throw new ArgumentException("공명자와 빌드 참조가 올바르지 않습니다.", nameof(members));
        var ids = members.Where(x => x.ResonatorId.HasValue).Select(x => x.ResonatorId!.Value).ToArray();
        if (ids.Length != ids.Distinct().Count())
            throw new ArgumentException("같은 공명자를 한 파티에 중복 배치할 수 없습니다.", nameof(members));
    }

    public async Task DeleteAsync(long presetId, CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM PartyPresets WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", presetId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException("삭제할 파티 프리셋을 찾을 수 없습니다.");
    }
}
