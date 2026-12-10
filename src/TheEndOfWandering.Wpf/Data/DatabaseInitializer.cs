using System.IO;
using Microsoft.Data.Sqlite;

namespace TheEndOfWandering.Wpf.Data;

public sealed class DatabaseInitializer
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public DatabaseInitializer()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheEndOfWandering");

        Directory.CreateDirectory(folder);
        DatabasePath = Path.Combine(folder, "wandering.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = """
                PRAGMA foreign_keys = ON;
                PRAGMA busy_timeout = 10000;
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                """;
            await pragma.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var versionCommand = connection.CreateCommand();
        versionCommand.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(await versionCommand.ExecuteScalarAsync(cancellationToken));

        if (version > 1)
            throw new InvalidOperationException($"지원하지 않는 데이터베이스 버전입니다. 현재 버전: {version}");

        if (version == 0)
            await ApplyInitialMigrationAsync(connection, cancellationToken);
    }

    private static async Task ApplyInitialMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                Version INTEGER PRIMARY KEY,
                Name TEXT NOT NULL,
                AppliedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS GameResonators (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                GameKey TEXT NOT NULL UNIQUE,
                Name TEXT NOT NULL,
                ElementKey TEXT,
                WeaponTypeKey TEXT,
                PortraitAssetKey TEXT,
                IsAvailable INTEGER NOT NULL DEFAULT 1 CHECK (IsAvailable IN (0, 1)),
                UpdatedAt TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_GameResonators_Name
            ON GameResonators(Name COLLATE NOCASE);

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (1, 'Initial resonator catalog', $appliedAt);

            PRAGMA user_version = 1;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
