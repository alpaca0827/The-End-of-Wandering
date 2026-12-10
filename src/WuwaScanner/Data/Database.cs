using Microsoft.Data.Sqlite;
using WuwaScanner.Core.Logging;

namespace WuwaScanner.Data;

/// <summary>
/// SQLite schema and connection factory. WAL keeps reads responsive while a scan is being saved.
/// </summary>
public sealed class Database
{
    private readonly string _path;
    private readonly string _connectionString;

    public Database(string path)
    {
        _path = path;
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true,
            DefaultTimeout = 10
        };
        _connectionString = builder.ToString();
    }

    public string Path => _path;

    public void Initialize()
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
        using var connection = Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA foreign_keys=ON;
                PRAGMA busy_timeout=10000;

                CREATE TABLE IF NOT EXISTS resonators (
                    id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    key             TEXT NOT NULL UNIQUE,
                    name            TEXT NOT NULL,
                    element         TEXT,
                    weapon_type     TEXT,
                    level           INTEGER,
                    ascension       INTEGER,
                    resonance_chain INTEGER,
                    portrait_path   TEXT,
                    created_at      TEXT NOT NULL,
                    updated_at      TEXT NOT NULL,
                    last_scanned_at TEXT,
                    source          TEXT NOT NULL DEFAULT 'ocr'
                );

                CREATE TABLE IF NOT EXISTS stats (
                    resonator_id INTEGER NOT NULL REFERENCES resonators(id) ON DELETE CASCADE,
                    key          TEXT NOT NULL,
                    label        TEXT NOT NULL,
                    numeric_value REAL,
                    raw_value    TEXT,
                    unit         TEXT NOT NULL DEFAULT '',
                    confidence   REAL NOT NULL DEFAULT 0,
                    source       TEXT NOT NULL DEFAULT 'ocr',
                    PRIMARY KEY (resonator_id, key)
                );

                CREATE TABLE IF NOT EXISTS scan_history (
                    id              INTEGER PRIMARY KEY AUTOINCREMENT,
                    resonator_id    INTEGER REFERENCES resonators(id) ON DELETE SET NULL,
                    resonator_name  TEXT NOT NULL,
                    scanned_at      TEXT NOT NULL,
                    status          TEXT NOT NULL,
                    mode            TEXT NOT NULL,
                    stats_found     INTEGER NOT NULL DEFAULT 0,
                    confidence      REAL NOT NULL DEFAULT 0,
                    message         TEXT,
                    screenshot_path TEXT,
                    ocr_text        TEXT,
                    extracted_json  TEXT
                );

                CREATE TABLE IF NOT EXISTS settings (
                    key   TEXT PRIMARY KEY,
                    value TEXT NOT NULL
                );

                CREATE INDEX IF NOT EXISTS idx_stats_resonator ON stats(resonator_id);
                CREATE INDEX IF NOT EXISTS idx_history_scanned_at ON scan_history(scanned_at DESC);
                CREATE INDEX IF NOT EXISTS idx_history_status ON scan_history(status);
                PRAGMA user_version=1;
                """;
            command.ExecuteNonQuery();
        }

        AppLog.Info($"데이터베이스를 준비했습니다: {_path}");
    }

    /// <summary>Returns SQLite's own integrity result; "ok" means the file is healthy.</summary>
    public string IntegrityCheck()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        return command.ExecuteScalar() as string ?? "unknown";
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=10000;";
        command.ExecuteNonQuery();
        return connection;
    }
}
