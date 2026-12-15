using System.IO;
using Microsoft.Data.Sqlite;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class DatabaseInitializer
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public DatabaseInitializer(string? databasePath = null)
    {
        DatabasePath = string.IsNullOrWhiteSpace(databasePath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TheEndOfWandering", "wandering.db")
            : Path.GetFullPath(databasePath);
        var folder = Path.GetDirectoryName(DatabasePath)!;
        Directory.CreateDirectory(folder);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true
        }.ToString();
    }

    public SqliteConnection CreateConnection() => new(_connectionString);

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

        var version = await GetVersionAsync(connection, cancellationToken);

        if (version > 8)
            throw new InvalidOperationException($"지원하지 않는 데이터베이스 버전입니다. 현재 버전: {version}");

        if (version == 0)
        {
            await ApplyInitialMigrationAsync(connection, cancellationToken);
            version = 1;
        }

        if (version == 1)
        {
            await ApplyBuildDataMigrationAsync(connection, cancellationToken);
            version = 2;
        }

        if (version == 2)
        {
            await ApplyEchoIntegrityMigrationAsync(connection, cancellationToken);
            version = 3;
        }

        if (version == 3)
        {
            await ApplyEchoDeleteCascadeMigrationAsync(connection, cancellationToken);
            version = 4;
        }

        if (version == 4)
        {
            await ApplyLegacyImportMigrationAsync(connection, cancellationToken);
            version = 5;
        }

        if (version == 5)
        {
            await ApplyEchoLibraryMigrationAsync(connection, cancellationToken);
            version = 6;
        }

        if (version == 6)
        {
            await ApplyScanFieldUnitMigrationAsync(connection, cancellationToken);
            version = 7;
        }

        if (version == 7)
            await ApplyScanScreenTypeMigrationAsync(connection, cancellationToken);

        await using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check;";
        await using var reader = await check.ExecuteReaderAsync(cancellationToken);
        if (await reader.ReadAsync(cancellationToken))
            throw new InvalidOperationException("데이터베이스 외래 키 무결성 검사에 실패했습니다.");
    }

    private static async Task<int> GetVersionAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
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

    private static async Task ApplyBuildDataMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TABLE GameEchoes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                GameKey TEXT NOT NULL UNIQUE,
                Name TEXT NOT NULL,
                Cost INTEGER CHECK (Cost IS NULL OR Cost >= 0),
                SetKey TEXT,
                IconAssetKey TEXT,
                IsAvailable INTEGER NOT NULL DEFAULT 1 CHECK (IsAvailable IN (0, 1)),
                UpdatedAt TEXT NOT NULL
            );

            CREATE TABLE ResonatorBuilds (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ResonatorId INTEGER NOT NULL REFERENCES GameResonators(Id) ON DELETE RESTRICT,
                CapturedAt TEXT NOT NULL,
                GameVersion TEXT,
                Level INTEGER CHECK (Level IS NULL OR Level >= 1),
                Ascension INTEGER CHECK (Ascension IS NULL OR Ascension >= 0),
                ResonanceChain INTEGER CHECK (ResonanceChain IS NULL OR ResonanceChain >= 0),
                CollectionMethod TEXT NOT NULL CHECK (CollectionMethod IN ('OfficialApi','Ocr','Manual','Mixed','Imported')),
                Status TEXT NOT NULL CHECK (Status IN ('Draft','NeedsReview','Confirmed','Rejected')),
                UserNote TEXT,
                CreatedAt TEXT NOT NULL
            );

            CREATE INDEX IX_ResonatorBuilds_Resonator_Captured
            ON ResonatorBuilds(ResonatorId, CapturedAt DESC, Id DESC);

            CREATE TABLE CurrentBuilds (
                ResonatorId INTEGER PRIMARY KEY REFERENCES GameResonators(Id) ON DELETE CASCADE,
                BuildId INTEGER NOT NULL UNIQUE REFERENCES ResonatorBuilds(Id) ON DELETE RESTRICT,
                UpdatedAt TEXT NOT NULL
            );

            CREATE TABLE ResonatorStats (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BuildId INTEGER NOT NULL REFERENCES ResonatorBuilds(Id) ON DELETE CASCADE,
                StatKey TEXT NOT NULL,
                NumericValue REAL,
                RawValue TEXT,
                Unit TEXT,
                Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
                Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
                IsVerified INTEGER NOT NULL DEFAULT 0 CHECK (IsVerified IN (0, 1)),
                VerifiedAt TEXT,
                UNIQUE(BuildId, StatKey)
            );

            CREATE TABLE Echoes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                BuildId INTEGER NOT NULL REFERENCES ResonatorBuilds(Id) ON DELETE CASCADE,
                SlotIndex INTEGER NOT NULL CHECK (SlotIndex BETWEEN 1 AND 5),
                GameEchoId INTEGER REFERENCES GameEchoes(Id) ON DELETE SET NULL,
                NameRaw TEXT,
                Cost INTEGER CHECK (Cost IS NULL OR Cost >= 0),
                SetKey TEXT,
                Level INTEGER CHECK (Level IS NULL OR Level >= 0),
                Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
                Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
                IsVerified INTEGER NOT NULL DEFAULT 0 CHECK (IsVerified IN (0, 1)),
                UNIQUE(BuildId, SlotIndex)
            );

            CREATE TABLE EchoStats (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EchoId INTEGER NOT NULL REFERENCES Echoes(Id) ON DELETE CASCADE,
                StatType TEXT NOT NULL CHECK (StatType IN ('Main','Sub')),
                StatKey TEXT NOT NULL,
                NumericValue REAL,
                RawValue TEXT,
                Unit TEXT,
                DisplayOrder INTEGER NOT NULL DEFAULT 0 CHECK (DisplayOrder >= 0),
                Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
                Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
                IsVerified INTEGER NOT NULL DEFAULT 0 CHECK (IsVerified IN (0, 1))
            );

            CREATE INDEX IX_EchoStats_Echo_Type_Order
            ON EchoStats(EchoId, StatType, DisplayOrder);

            CREATE TABLE ScanSessions (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                StartedAt TEXT NOT NULL,
                CompletedAt TEXT,
                Mode TEXT NOT NULL CHECK (Mode IN ('Manual','Assisted')),
                Provider TEXT NOT NULL CHECK (Provider IN ('OfficialApi','Ocr','Mixed','Manual','Import')),
                Status TEXT NOT NULL CHECK (Status IN ('Running','Completed','Failed','Cancelled')),
                TargetResonatorId INTEGER REFERENCES GameResonators(Id) ON DELETE SET NULL,
                CreatedBuildId INTEGER REFERENCES ResonatorBuilds(Id) ON DELETE SET NULL,
                ErrorCode TEXT,
                ErrorMessage TEXT
            );

            CREATE INDEX IX_ScanSessions_StartedAt
            ON ScanSessions(StartedAt DESC);

            CREATE TABLE ScanFieldResults (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ScanSessionId INTEGER NOT NULL REFERENCES ScanSessions(Id) ON DELETE CASCADE,
                EntityType TEXT NOT NULL CHECK (EntityType IN ('Resonator','Echo')),
                EntityKey TEXT,
                FieldKey TEXT NOT NULL,
                RawValue TEXT,
                ParsedValue TEXT,
                Confidence REAL CHECK (Confidence IS NULL OR (Confidence >= 0 AND Confidence <= 1)),
                Source TEXT NOT NULL CHECK (Source IN ('OfficialApi','Ocr','Manual','Imported')),
                ReviewStatus TEXT NOT NULL CHECK (ReviewStatus IN ('Pending','Accepted','Corrected','Rejected')),
                ReviewedAt TEXT
            );

            CREATE INDEX IX_ScanFieldResults_Session_Review
            ON ScanFieldResults(ScanSessionId, ReviewStatus);

            CREATE TRIGGER TR_CurrentBuilds_ValidateInsert
            BEFORE INSERT ON CurrentBuilds
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds b
                    WHERE b.Id = NEW.BuildId
                      AND b.ResonatorId = NEW.ResonatorId
                      AND b.Status = 'Confirmed'
                ) THEN RAISE(ABORT, 'Current build must reference a confirmed build of the same resonator') END;
            END;

            CREATE TRIGGER TR_CurrentBuilds_ValidateUpdate
            BEFORE UPDATE OF ResonatorId, BuildId ON CurrentBuilds
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds b
                    WHERE b.Id = NEW.BuildId
                      AND b.ResonatorId = NEW.ResonatorId
                      AND b.Status = 'Confirmed'
                ) THEN RAISE(ABORT, 'Current build must reference a confirmed build of the same resonator') END;
            END;

            CREATE TRIGGER TR_ConfirmedBuilds_NoUpdate
            BEFORE UPDATE ON ResonatorBuilds
            WHEN OLD.Status = 'Confirmed'
            BEGIN
                SELECT RAISE(ABORT, 'Confirmed builds are immutable');
            END;

            CREATE TRIGGER TR_ConfirmedBuilds_NoDelete
            BEFORE DELETE ON ResonatorBuilds
            WHEN OLD.Status = 'Confirmed'
            BEGIN
                SELECT RAISE(ABORT, 'Confirmed builds cannot be deleted');
            END;

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (2, 'Build snapshots, echoes and scan sessions', $appliedAt);

            PRAGMA user_version = 2;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
    private static async Task ApplyEchoIntegrityMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TRIGGER TR_Echoes_DraftOnlyInsert
            BEFORE INSERT ON Echoes
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds
                    WHERE Id = NEW.BuildId AND Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echoes can only be added to editable builds') END;
            END;

            CREATE TRIGGER TR_Echoes_DraftOnlyUpdate
            BEFORE UPDATE ON Echoes
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds
                    WHERE Id = OLD.BuildId AND Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echoes in confirmed builds are immutable') END;
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds
                    WHERE Id = NEW.BuildId AND Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echoes can only be moved to editable builds') END;
            END;

            CREATE TRIGGER TR_Echoes_DraftOnlyDelete
            BEFORE DELETE ON Echoes
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds
                    WHERE Id = OLD.BuildId AND Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echoes in confirmed builds are immutable') END;
            END;

            CREATE TRIGGER TR_EchoStats_DraftOnlyInsert
            BEFORE INSERT ON EchoStats
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM Echoes e
                    INNER JOIN ResonatorBuilds b ON b.Id = e.BuildId
                    WHERE e.Id = NEW.EchoId AND b.Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echo stats can only be added to editable builds') END;
            END;

            CREATE TRIGGER TR_EchoStats_DraftOnlyUpdate
            BEFORE UPDATE ON EchoStats
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM Echoes e
                    INNER JOIN ResonatorBuilds b ON b.Id = e.BuildId
                    WHERE e.Id = OLD.EchoId AND b.Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echo stats in confirmed builds are immutable') END;
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM Echoes e
                    INNER JOIN ResonatorBuilds b ON b.Id = e.BuildId
                    WHERE e.Id = NEW.EchoId AND b.Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echo stats can only be moved to editable builds') END;
            END;

            CREATE TRIGGER TR_EchoStats_DraftOnlyDelete
            BEFORE DELETE ON EchoStats
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM Echoes e
                    INNER JOIN ResonatorBuilds b ON b.Id = e.BuildId
                    WHERE e.Id = OLD.EchoId AND b.Status IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echo stats in confirmed builds are immutable') END;
            END;

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (3, 'Protect echo snapshots for confirmed builds', $appliedAt);

            PRAGMA user_version = 3;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyEchoDeleteCascadeMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            DROP TRIGGER IF EXISTS TR_EchoStats_DraftOnlyDelete;

            CREATE TRIGGER TR_EchoStats_DraftOnlyDelete
            BEFORE DELETE ON EchoStats
            BEGIN
                SELECT CASE WHEN EXISTS (
                    SELECT 1
                    FROM EchoStats es
                    INNER JOIN Echoes e ON e.Id = es.EchoId
                    INNER JOIN ResonatorBuilds b ON b.Id = e.BuildId
                    WHERE es.Id = OLD.Id
                      AND b.Status NOT IN ('Draft', 'NeedsReview')
                ) THEN RAISE(ABORT, 'Echo stats in confirmed builds are immutable') END;
            END;

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (4, 'Allow cascade cleanup for editable echo slots', $appliedAt);

            PRAGMA user_version = 4;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyLegacyImportMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TABLE LegacyImportMappings (
                SourceDatabasePath TEXT NOT NULL,
                LegacyResonatorId INTEGER NOT NULL,
                TargetResonatorId INTEGER NOT NULL REFERENCES GameResonators(Id) ON DELETE RESTRICT,
                TargetBuildId INTEGER NOT NULL REFERENCES ResonatorBuilds(Id) ON DELETE RESTRICT,
                ImportedAt TEXT NOT NULL,
                PRIMARY KEY (SourceDatabasePath, LegacyResonatorId)
            );

            CREATE INDEX IX_LegacyImportMappings_TargetBuild
            ON LegacyImportMappings(TargetBuildId);

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (5, 'Track imported WinForms records', $appliedAt);

            PRAGMA user_version = 5;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyScanScreenTypeMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            ALTER TABLE ScanSessions
            ADD COLUMN ScreenType TEXT NOT NULL DEFAULT 'Unknown'
                CHECK (ScreenType IN ('Unknown', 'ResonatorDetails', 'EchoDetails', 'EchoLoadout'));

            UPDATE ScanSessions
            SET ScreenType = 'ResonatorDetails'
            WHERE EXISTS (
                SELECT 1
                FROM ScanFieldResults f
                WHERE f.ScanSessionId = ScanSessions.Id
                  AND f.EntityType = 'Resonator'
            );

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (8, 'Persist exact scan screen type', $appliedAt);

            PRAGMA user_version = 8;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyScanFieldUnitMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            ALTER TABLE ScanFieldResults ADD COLUMN Unit TEXT;

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (7, 'Persist OCR field units for review', $appliedAt);

            PRAGMA user_version = 7;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyEchoLibraryMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TABLE EchoLibrary (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                NameRaw TEXT NOT NULL,
                Cost INTEGER CHECK (Cost IS NULL OR Cost BETWEEN 0 AND 4),
                SetKey TEXT,
                Level INTEGER CHECK (Level IS NULL OR Level >= 0),
                SavedAt TEXT NOT NULL
            );

            CREATE INDEX IX_EchoLibrary_SavedAt
            ON EchoLibrary(SavedAt DESC, Id DESC);

            CREATE TABLE EchoLibraryStats (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                EchoId INTEGER NOT NULL REFERENCES EchoLibrary(Id) ON DELETE CASCADE,
                StatType TEXT NOT NULL CHECK (StatType IN ('Main','Sub')),
                StatKey TEXT NOT NULL,
                NumericValue REAL,
                RawValue TEXT,
                Unit TEXT,
                DisplayOrder INTEGER NOT NULL DEFAULT 0 CHECK (DisplayOrder >= 0)
            );

            CREATE INDEX IX_EchoLibraryStats_Echo_Type_Order
            ON EchoLibraryStats(EchoId, StatType, DisplayOrder);

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (6, 'Add standalone echo library', $appliedAt);

            PRAGMA user_version = 6;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

}
