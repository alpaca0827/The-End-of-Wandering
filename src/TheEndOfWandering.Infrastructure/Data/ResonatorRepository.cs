using Microsoft.Data.Sqlite;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Application.Abstractions;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class ResonatorRepository : IResonatorRepository
{
    private readonly DatabaseInitializer _database;

    public ResonatorRepository(DatabaseInitializer database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<ResonatorItem>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var items = new List<ResonatorItem>();

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, GameKey, Name, ElementKey, WeaponTypeKey, Rarity, ReleaseDate, UpdatedAt
            FROM GameResonators
            WHERE IsAvailable = 1
            ORDER BY CASE WHEN ReleaseDate IS NULL THEN 1 ELSE 0 END, ReleaseDate, Name COLLATE NOCASE;
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new ResonatorItem
            {
                Id = reader.GetInt64(0),
                GameKey = reader.GetString(1),
                Name = reader.GetString(2),
                ElementKey = reader.IsDBNull(3) ? null : reader.GetString(3),
                WeaponTypeKey = reader.IsDBNull(4) ? null : reader.GetString(4),
                Rarity = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                ReleaseDate = reader.IsDBNull(6) ? null : reader.GetString(6),
                UpdatedAt = DateTimeOffset.Parse(reader.GetString(7))
            });
        }

        return items;
    }

    public async Task AddManualAsync(
        string name,
        string? elementKey,
        string? weaponTypeKey,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO GameResonators
                (GameKey, Name, ElementKey, WeaponTypeKey, UpdatedAt)
            VALUES
                ($gameKey, $name, $elementKey, $weaponTypeKey, $updatedAt);
            """;
        command.Parameters.AddWithValue("$gameKey", $"manual:{Guid.NewGuid():N}");
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$elementKey", (object?)Normalize(elementKey) ?? DBNull.Value);
        command.Parameters.AddWithValue("$weaponTypeKey", (object?)Normalize(weaponTypeKey) ?? DBNull.Value);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task UpdateManualAsync(
        long id,
        string name,
        string? elementKey,
        string? weaponTypeKey,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE GameResonators
            SET Name = $name,
                ElementKey = $elementKey,
                WeaponTypeKey = $weaponTypeKey,
                UpdatedAt = $updatedAt
            WHERE Id = $id AND IsAvailable = 1 AND GameKey LIKE 'manual:%';
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name.Trim());
        command.Parameters.AddWithValue("$elementKey", (object?)Normalize(elementKey) ?? DBNull.Value);
        command.Parameters.AddWithValue("$weaponTypeKey", (object?)Normalize(weaponTypeKey) ?? DBNull.Value);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
            throw new InvalidOperationException("수정할 수 있는 수동 등록 공명자를 찾을 수 없습니다.");
    }

    public async Task DeactivateAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE GameResonators
            SET IsAvailable = 0,
                UpdatedAt = $updatedAt
            WHERE Id = $id AND IsAvailable = 1 AND GameKey LIKE 'manual:%';
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));

        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
            throw new InvalidOperationException("비활성화할 수 있는 수동 등록 공명자를 찾을 수 없습니다.");
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
