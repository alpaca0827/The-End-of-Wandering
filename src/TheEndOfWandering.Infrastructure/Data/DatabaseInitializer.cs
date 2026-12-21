using System.IO;
using Microsoft.Data.Sqlite;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class DatabaseInitializer
{
    public const int CurrentSchemaVersion = 11;

    private static readonly (string Key, string Name, string? ElementKey, int Rarity, string ReleaseDate)[] ResonatorCatalog =
    {
        ("sanhua", "산화", "Glacio", 4, "2024-05-23"),
        ("baizhi", "설지", "Glacio", 4, "2024-05-23"),
        ("lingyang", "능양", "Glacio", 5, "2024-05-23"),
        ("zhezhi", "절지", "Glacio", 5, "2024-08-15"),
        ("youhu", "유호", "Glacio", 4, "2024-09-29"),
        ("carlotta", "카를로타", "Glacio", 5, "2025-01-02"),
        ("lucilla", "루실라", "Glacio", 5, "2026-06-08"),
        ("hiyuki", "히유키", "Glacio", 5, "2026-04-30"),
        ("suisui", "수수", "Glacio", 5, "2026-07-10"),
        ("chixia", "치샤", "Fusion", 4, "2024-05-23"),
        ("encore", "앙코", "Fusion", 5, "2024-05-23"),
        ("mortefi", "모르테피", "Fusion", 4, "2024-05-23"),
        ("changli", "장리", "Fusion", 5, "2024-06-28"),
        ("brant", "브렌트", "Fusion", 5, "2025-02-13"),
        ("lupa", "루파", "Fusion", 5, "2025-06-12"),
        ("galbrena", "갈브레나", "Fusion", 5, "2025-10-09"),
        ("mornye", "모니에", "Fusion", 5, "2025-12-25"),
        ("aemeath", "에이메스", "Fusion", 5, "2026-02-05"),
        ("denia", "데니아", "Fusion", 5, "2026-04-30"),
        ("jingran", "경연", "Fusion", 5, "2026-08-20"),
        ("calcharo", "카카루", "Electro", 5, "2024-05-23"),
        ("yinlin", "음림", "Electro", 5, "2024-05-23"),
        ("yuanwu", "연무", "Electro", 4, "2024-05-23"),
        ("xiangli-yao", "상리요", "Electro", 5, "2024-08-15"),
        ("lumi", "루미", "Electro", 4, "2024-11-14"),
        ("augusta", "아우구스타", "Electro", 5, "2025-08-28"),
        ("buling", "복링", "Electro", 4, "2025-11-20"),
        ("rebecca", "레베카", "Electro", 5, "2026-06-08"),
        ("hsin", "여우의 별자리", "Electro", 5, "2026-09-30"),
        ("suoming", "쇄명", "Electro", 5, "2026-09-30"),
        ("yangyang", "양양", "Aero", 4, "2024-05-23"),
        ("aalto", "알토", "Aero", 4, "2024-05-23"),
        ("jiyan", "기염", "Aero", 5, "2024-05-23"),
        ("jianxin", "감심", "Aero", 5, "2024-05-23"),
        ("ciaccona", "샤콘", "Aero", 5, "2025-04-29"),
        ("cartethyia", "카르티시아", "Aero", 5, "2025-06-12"),
        ("iuno", "유노", "Aero", 5, "2025-08-28"),
        ("qiuyuan", "구원", "Aero", 5, "2025-10-09"),
        ("sigrika", "시그리카", "Aero", 5, "2026-03-19"),
        ("qingxiao", "청초", "Aero", 5, "2026-08-20"),
        ("verina", "벨리나", "Spectro", 5, "2024-05-23"),
        ("rover", "방랑자", null, 5, "2024-05-23"),
        ("jinhsi", "금희", "Spectro", 5, "2024-06-28"),
        ("shorekeeper", "파수인", "Spectro", 5, "2024-09-29"),
        ("phoebe", "페비", "Spectro", 5, "2025-02-13"),
        ("zani", "젠니", "Spectro", 5, "2025-04-29"),
        ("lynae", "린네", "Spectro", 5, "2025-12-25"),
        ("luuk-herssen", "루크 · 헤르센", "Spectro", 5, "2026-02-05"),
        ("lucy", "루시", "Spectro", 5, "2026-06-08"),
        ("lily", "릴리", "Spectro", 5, "2026-11-12"),
        ("taoqi", "도기", "Havoc", 4, "2024-05-23"),
        ("danjin", "단근", "Havoc", 4, "2024-05-23"),
        ("camellya", "카멜리아", "Havoc", 5, "2024-11-14"),
        ("roccia", "로코코", "Havoc", 5, "2025-01-02"),
        ("cantarella", "칸타렐라", "Havoc", 5, "2025-03-27"),
        ("phrolova", "플로로", "Havoc", 5, "2025-07-24"),
        ("chisa", "치사", "Havoc", 5, "2025-11-20"),
        ("yangyang-xuanling", "양양 · 현령", "Havoc", 5, "2026-07-10")
    };


    private readonly string _connectionString;

    public string DatabasePath { get; }

    /// <summary>
    /// Path of the automatic backup created immediately before an existing
    /// database is upgraded, or null when no migration backup was needed
    /// during the most recent <see cref="InitializeAsync"/> call.
    /// </summary>
    public string? LastPreMigrationBackupPath { get; private set; }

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
        LastPreMigrationBackupPath = null;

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

        if (version > CurrentSchemaVersion)
            throw new InvalidOperationException($"지원하지 않는 데이터베이스 버전입니다. 현재 버전: {version}");

        if (version is > 0 and < CurrentSchemaVersion)
        {
            // Snapshot the existing schema/data before applying any migration.
            // If the backup cannot be created or validated, abort the upgrade
            // instead of risking an unrecoverable migration.
            var backupPath = Path.Combine(
                Path.GetDirectoryName(DatabasePath)!,
                $"{Path.GetFileNameWithoutExtension(DatabasePath)}-pre-migration-v{version}-" +
                $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}.db");
            await new DatabaseBackupService(this).CreateBackupAsync(backupPath, cancellationToken);
            LastPreMigrationBackupPath = backupPath;
        }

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
        {
            await ApplyResonatorCatalogMigrationAsync(connection, cancellationToken);
            version = 8;
        }

        if (version == 8)
        {
            await ApplyResonatorReleaseDateMigrationAsync(connection, cancellationToken);
            version = 9;
        }

        if (version == 9)
        {
            await ApplyPartyPresetMigrationAsync(connection, cancellationToken);
            version = 10;
        }

        if (version == 10)
        {
            await ApplySimulationPlanMigrationAsync(connection, cancellationToken);
            version = 11;
        }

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

    private static async Task ApplyResonatorCatalogMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            ALTER TABLE GameResonators
            ADD COLUMN Rarity INTEGER CHECK (Rarity IS NULL OR Rarity IN (4, 5));

            CREATE INDEX IX_GameResonators_Rarity_Name
            ON GameResonators(Rarity, Name COLLATE NOCASE);

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (8, 'Seed released playable resonators', $appliedAt);

            PRAGMA user_version = 8;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);

        command.CommandText = """
            INSERT OR IGNORE INTO GameResonators
                (GameKey, Name, ElementKey, WeaponTypeKey, PortraitAssetKey, IsAvailable, UpdatedAt, Rarity)
            VALUES
                ($gameKey, $name, $elementKey, NULL, NULL, 1, $updatedAt, $rarity);
            """;
        foreach (var resonator in ResonatorCatalog)
        {
            cancellationToken.ThrowIfCancellationRequested();
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$gameKey", $"wuwa:{resonator.Key}");
            command.Parameters.AddWithValue("$name", resonator.Name);
            command.Parameters.AddWithValue("$elementKey", (object?)resonator.ElementKey ?? DBNull.Value);
            command.Parameters.AddWithValue("$updatedAt", DateTimeOffset.UtcNow.ToString("O"));
            command.Parameters.AddWithValue("$rarity", resonator.Rarity);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyResonatorReleaseDateMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            ALTER TABLE GameResonators ADD COLUMN ReleaseDate TEXT;
            CREATE INDEX IX_GameResonators_ReleaseDate_Name ON GameResonators(ReleaseDate, Name COLLATE NOCASE);
            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (9, 'Add resonator release dates', $appliedAt);
            PRAGMA user_version = 9;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        command.CommandText = "UPDATE GameResonators SET ReleaseDate = $releaseDate WHERE GameKey = $gameKey AND ReleaseDate IS NULL;";
        foreach (var resonator in ResonatorCatalog)
        {
            cancellationToken.ThrowIfCancellationRequested();
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$gameKey", $"wuwa:{resonator.Key}");
            command.Parameters.AddWithValue("$releaseDate", resonator.ReleaseDate);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplyPartyPresetMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TABLE PartyPresets (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL CHECK (length(trim(Name)) BETWEEN 1 AND 80),
                Description TEXT,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );

            CREATE INDEX IX_PartyPresets_UpdatedAt
            ON PartyPresets(UpdatedAt DESC, Id DESC);

            CREATE TABLE PartyPresetMembers (
                PresetId INTEGER NOT NULL REFERENCES PartyPresets(Id) ON DELETE CASCADE,
                SlotIndex INTEGER NOT NULL CHECK (SlotIndex BETWEEN 1 AND 3),
                ResonatorId INTEGER REFERENCES GameResonators(Id) ON DELETE RESTRICT,
                BuildId INTEGER REFERENCES ResonatorBuilds(Id) ON DELETE RESTRICT,
                PRIMARY KEY (PresetId, SlotIndex),
                CHECK (BuildId IS NULL OR ResonatorId IS NOT NULL)
            );

            CREATE INDEX IX_PartyPresetMembers_Resonator
            ON PartyPresetMembers(ResonatorId);

            CREATE UNIQUE INDEX IX_PartyPresetMembers_UniqueResonator
            ON PartyPresetMembers(PresetId, ResonatorId)
            WHERE ResonatorId IS NOT NULL;

            CREATE TRIGGER TR_PartyPresetMembers_ValidateBuildInsert
            BEFORE INSERT ON PartyPresetMembers
            WHEN NEW.BuildId IS NOT NULL
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds b
                    WHERE b.Id = NEW.BuildId AND b.ResonatorId = NEW.ResonatorId
                ) THEN RAISE(ABORT, 'Party preset build must belong to the selected resonator') END;
            END;

            CREATE TRIGGER TR_PartyPresetMembers_ValidateBuildUpdate
            BEFORE UPDATE OF ResonatorId, BuildId ON PartyPresetMembers
            WHEN NEW.BuildId IS NOT NULL
            BEGIN
                SELECT CASE WHEN NOT EXISTS (
                    SELECT 1 FROM ResonatorBuilds b
                    WHERE b.Id = NEW.BuildId AND b.ResonatorId = NEW.ResonatorId
                ) THEN RAISE(ABORT, 'Party preset build must belong to the selected resonator') END;
            END;

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (10, 'Add local party presets', $appliedAt);

            PRAGMA user_version = 10;
            """;
        command.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ApplySimulationPlanMigrationAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            CREATE TABLE SimulationPlans (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PartyPresetId INTEGER REFERENCES PartyPresets(Id) ON DELETE SET NULL,
                Name TEXT NOT NULL CHECK (length(trim(Name)) BETWEEN 1 AND 80),
                UserNote TEXT,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );

            CREATE INDEX IX_SimulationPlans_UpdatedAt
            ON SimulationPlans(UpdatedAt DESC, Id DESC);

            CREATE INDEX IX_SimulationPlans_PartyPreset
            ON SimulationPlans(PartyPresetId);

            CREATE TABLE SimulationSteps (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SimulationPlanId INTEGER NOT NULL REFERENCES SimulationPlans(Id) ON DELETE CASCADE,
                StepOrder INTEGER NOT NULL CHECK (StepOrder BETWEEN 1 AND 20),
                ResonatorId INTEGER REFERENCES GameResonators(Id) ON DELETE SET NULL,
                UserEnteredScore REAL,
                UserNote TEXT,
                UNIQUE(SimulationPlanId, StepOrder)
            );

            CREATE INDEX IX_SimulationSteps_Resonator
            ON SimulationSteps(ResonatorId);

            INSERT INTO SchemaMigrations (Version, Name, AppliedAt)
            VALUES (11, 'Add manual simulation plans and scores', $appliedAt);

            PRAGMA user_version = 11;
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
