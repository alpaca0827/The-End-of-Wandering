using System.IO;
using Microsoft.Data.Sqlite;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class DatabaseBackupService
{
    private readonly DatabaseInitializer _database;

    public DatabaseBackupService(DatabaseInitializer database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
    }

    public async Task CreateBackupAsync(
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("백업 파일 경로가 필요합니다.", nameof(destinationPath));

        var fullDestinationPath = Path.GetFullPath(destinationPath);
        if (string.Equals(fullDestinationPath, _database.DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("현재 사용 중인 데이터베이스 파일에는 백업할 수 없습니다.");

        var directory = Path.GetDirectoryName(fullDestinationPath)
            ?? throw new InvalidOperationException("백업 폴더를 확인할 수 없습니다.");
        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(fullDestinationPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using (var source = _database.CreateConnection())
            await using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = temporaryPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false,
                ForeignKeys = true
            }.ToString()))
            {
                await source.OpenAsync(cancellationToken);
                await destination.OpenAsync(cancellationToken);
                source.BackupDatabase(destination);

                await using var integrity = destination.CreateCommand();
                integrity.CommandText = "PRAGMA integrity_check;";
                var integrityResult = Convert.ToString(await integrity.ExecuteScalarAsync(cancellationToken));
                if (!string.Equals(integrityResult, "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"백업 데이터베이스 무결성 검사에 실패했습니다: {integrityResult}");

                await using var foreignKeys = destination.CreateCommand();
                foreignKeys.CommandText = "PRAGMA foreign_key_check;";
                await using var reader = await foreignKeys.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                    throw new InvalidDataException("백업 데이터베이스의 외래 키 무결성 검사에 실패했습니다.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullDestinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
