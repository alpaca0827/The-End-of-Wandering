using System.IO;
using Microsoft.Data.Sqlite;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class DatabaseRestoreService
{
    private readonly DatabaseInitializer _database;
    private readonly DatabaseBackupService _backupService;

    public DatabaseRestoreService(DatabaseInitializer database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _backupService = new DatabaseBackupService(database);
    }

    public async Task RestoreAsync(
        string backupPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(backupPath))
            throw new ArgumentException("복원할 백업 파일 경로가 필요합니다.", nameof(backupPath));

        var sourcePath = Path.GetFullPath(backupPath);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("선택한 백업 파일을 찾을 수 없습니다.", sourcePath);

        if (string.Equals(sourcePath, _database.DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("현재 사용 중인 데이터베이스 파일은 복원 원본으로 선택할 수 없습니다.");

        var directory = Path.GetDirectoryName(_database.DatabasePath)!;
        Directory.CreateDirectory(directory);

        var token = Guid.NewGuid().ToString("N");
        var stagedPath = Path.Combine(directory, $".restore-{token}.db");
        var rollbackPath = Path.Combine(directory, $".rollback-{token}.db");
        var safetyBackupPath = Path.Combine(directory, $"wandering-before-restore-{DateTime.Now:yyyyMMdd-HHmmss}-{token[..8]}.db");
        var originalMoved = false;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await CreateValidatedStagedCopyAsync(sourcePath, stagedPath, cancellationToken);

            if (!File.Exists(_database.DatabasePath))
                throw new FileNotFoundException("현재 데이터베이스 파일을 찾을 수 없습니다.", _database.DatabasePath);

            await _backupService.CreateBackupAsync(safetyBackupPath, cancellationToken);
            await CheckpointCurrentDatabaseAsync(cancellationToken);
            SqliteConnection.ClearAllPools();

            DeleteSidecarFiles(_database.DatabasePath);
            File.Replace(stagedPath, _database.DatabasePath, rollbackPath);
            originalMoved = true;

            try
            {
                await _database.InitializeAsync(cancellationToken);
            }
            catch
            {
                SqliteConnection.ClearAllPools();
                DeleteDatabaseFiles(_database.DatabasePath);
                File.Move(rollbackPath, _database.DatabasePath);
                originalMoved = false;
                await _database.InitializeAsync(CancellationToken.None);
                throw;
            }

            SqliteConnection.ClearAllPools();
            if (File.Exists(rollbackPath))
                File.Delete(rollbackPath);
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            if (originalMoved && File.Exists(rollbackPath))
            {
                DeleteDatabaseFiles(_database.DatabasePath);
                File.Move(rollbackPath, _database.DatabasePath);
                await _database.InitializeAsync(CancellationToken.None);
            }
            throw;
        }
        finally
        {
            if (File.Exists(stagedPath))
                File.Delete(stagedPath);
        }
    }

    private static async Task CreateValidatedStagedCopyAsync(
        string sourcePath,
        string stagedPath,
        CancellationToken cancellationToken)
    {
        var sourceConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = sourcePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            ForeignKeys = true
        }.ToString();

        await using (var source = new SqliteConnection(sourceConnectionString))
        await using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = stagedPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
            ForeignKeys = true
        }.ToString()))
        {
            await source.OpenAsync(cancellationToken);
            await ValidateDatabaseAsync(source, cancellationToken);
            await destination.OpenAsync(cancellationToken);
            source.BackupDatabase(destination);
            await ValidateDatabaseAsync(destination, cancellationToken);
        }
    }

    private async Task CheckpointCurrentDatabaseAsync(CancellationToken cancellationToken)
    {
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (await reader.ReadAsync(cancellationToken) && reader.GetInt32(0) != 0)
            throw new IOException("다른 연결이 데이터베이스를 사용 중이어서 안전하게 복원할 수 없습니다. 다른 프로그램을 닫고 다시 시도해주세요.");
    }

    private static async Task ValidateDatabaseAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using (var integrity = connection.CreateCommand())
        {
            integrity.CommandText = "PRAGMA integrity_check;";
            var result = Convert.ToString(await integrity.ExecuteScalarAsync(cancellationToken));
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"SQLite 무결성 검사에 실패했습니다: {result}");
        }

        await using (var foreignKeys = connection.CreateCommand())
        {
            foreignKeys.CommandText = "PRAGMA foreign_key_check;";
            await using var reader = await foreignKeys.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
                throw new InvalidDataException("SQLite 외래 키 무결성 검사에 실패했습니다.");
        }

        await using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version;";
        var schemaVersion = Convert.ToInt32(await version.ExecuteScalarAsync(cancellationToken));
        if (schemaVersion is < 1 or > DatabaseInitializer.CurrentSchemaVersion)
            throw new InvalidDataException($"지원하지 않는 데이터베이스 스키마 버전입니다: {schemaVersion}");

        var requiredTables = new List<string> { "SchemaMigrations", "GameResonators" };
        if (schemaVersion >= 2)
            requiredTables.AddRange(new[] { "GameEchoes", "ResonatorBuilds", "CurrentBuilds", "ResonatorStats", "Echoes", "EchoStats", "ScanSessions", "ScanFieldResults" });
        if (schemaVersion >= 5)
            requiredTables.Add("LegacyImportMappings");
        if (schemaVersion >= 6)
            requiredTables.AddRange(new[] { "EchoLibrary", "EchoLibraryStats" });
        if (schemaVersion >= 10)
            requiredTables.AddRange(new[] { "PartyPresets", "PartyPresetMembers" });
        if (schemaVersion >= 11)
            requiredTables.AddRange(new[] { "SimulationPlans", "SimulationSteps" });

        foreach (var table in requiredTables)
        {
            await using var tableCheck = connection.CreateCommand();
            tableCheck.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
            tableCheck.Parameters.AddWithValue("$name", table);
            if (Convert.ToInt32(await tableCheck.ExecuteScalarAsync(cancellationToken)) != 1)
                throw new InvalidDataException($"백업 파일에 필수 테이블이 없습니다: {table}");
        }
    }

    private static void DeleteSidecarFiles(string databasePath)
    {
        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            var path = databasePath + suffix;
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static void DeleteDatabaseFiles(string databasePath)
    {
        DeleteSidecarFiles(databasePath);
        if (File.Exists(databasePath))
            File.Delete(databasePath);
    }
}
