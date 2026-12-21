using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using TheEndOfWandering.Infrastructure.Data;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Rules;
using TheEndOfWandering.Infrastructure.Diagnostics;

const string ResetToVersion4Sql = "DELETE FROM SchemaMigrations WHERE Version IN (5, 6, 7, 8, 9, 10, 11); DROP INDEX IF EXISTS IX_SimulationSteps_Resonator; DROP TABLE IF EXISTS SimulationSteps; DROP INDEX IF EXISTS IX_SimulationPlans_PartyPreset; DROP INDEX IF EXISTS IX_SimulationPlans_UpdatedAt; DROP TABLE IF EXISTS SimulationPlans; DROP TRIGGER IF EXISTS TR_PartyPresetMembers_ValidateBuildInsert; DROP TRIGGER IF EXISTS TR_PartyPresetMembers_ValidateBuildUpdate; DROP INDEX IF EXISTS IX_PartyPresetMembers_UniqueResonator; DROP INDEX IF EXISTS IX_PartyPresetMembers_Resonator; DROP INDEX IF EXISTS IX_PartyPresets_UpdatedAt; DROP TABLE IF EXISTS PartyPresetMembers; DROP TABLE IF EXISTS PartyPresets; DROP INDEX IF EXISTS IX_GameResonators_ReleaseDate_Name; ALTER TABLE GameResonators DROP COLUMN ReleaseDate; DROP INDEX IF EXISTS IX_GameResonators_Rarity_Name; ALTER TABLE GameResonators DROP COLUMN Rarity; ALTER TABLE ScanFieldResults DROP COLUMN Unit; DROP TABLE EchoLibraryStats; DROP TABLE EchoLibrary; DROP TABLE LegacyImportMappings; PRAGMA user_version = 4;";

RunApplicationDataPathTests();
await RunEchoWeightProfileStoreTestsAsync();
RunLoggerTests();
await RunDiagnosticsLogExportTestsAsync();
RunEchoStatNormalizationTests();
RunEchoStatScoringTests();
RunEchoLibraryScoringTests();
RunEchoStatCatalogTests();
RunEchoBuildOptimizationTests();
RunEchoSubstatProbabilityTests();
RunEchoSubstatRerollTests();
RunEchoStatWeightProfileTests();
RunDomainRuleTests();
RunWindowPlacementTests();
RunEchoLibraryBackupTests();
RunResonatorPickerTests();
RunFrameChangeTests();
await RunScanUseCaseTestsAsync();
await RunAutoAssistScanTestsAsync();

var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.IntegrationTests", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var databasePath = Path.Combine(root, "integration.db");
try
{
    var database = new DatabaseInitializer(databasePath);
    await database.InitializeAsync();
    var upgradeDatabasePath = Path.Combine(root, "upgrade.db");
    var upgradeDatabase = new DatabaseInitializer(upgradeDatabasePath);
    await upgradeDatabase.InitializeAsync();
    await using (var upgradeConnection = upgradeDatabase.CreateConnection())
    {
        await upgradeConnection.OpenAsync();
        await using var resetVersion = upgradeConnection.CreateCommand();
        resetVersion.CommandText = ResetToVersion4Sql;
        await resetVersion.ExecuteNonQueryAsync();
    }
    await upgradeDatabase.InitializeAsync();
    await using (var upgradeConnection = upgradeDatabase.CreateConnection())
    {
        await upgradeConnection.OpenAsync();
        await using var upgradedVersion = upgradeConnection.CreateCommand();
        upgradedVersion.CommandText = "PRAGMA user_version;";
        Assert(Convert.ToInt32(await upgradedVersion.ExecuteScalarAsync()) == 11,
            "기존 v4 데이터베이스는 시뮬레이션 계획을 포함한 최신 스키마까지 업그레이드되어야 합니다.");
        await using var catalogCount = upgradeConnection.CreateCommand();
        catalogCount.CommandText = "SELECT COUNT(*) FROM GameResonators WHERE GameKey LIKE 'wuwa:%';";
        Assert(Convert.ToInt32(await catalogCount.ExecuteScalarAsync()) == 58,
            "기존 v4 데이터베이스 업그레이드 시 출시 공명자 58명이 추가되어야 합니다.");
        await using var mappingTable = upgradeConnection.CreateCommand();
        mappingTable.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'LegacyImportMappings';";
        Assert(Convert.ToInt32(await mappingTable.ExecuteScalarAsync()) == 1,
            "v4에서 v5로 업그레이드할 때 이관 매핑 테이블이 생성되어야 합니다.");
        await using var libraryTable = upgradeConnection.CreateCommand();
        libraryTable.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'EchoLibrary';";
        Assert(Convert.ToInt32(await libraryTable.ExecuteScalarAsync()) == 1,
            "기존 DB 업그레이드 시 에코 보관함 테이블이 생성되어야 합니다.");
    }
    await database.InitializeAsync();
    Assert(File.Exists(databasePath), "초기 실행 시 SQLite 파일이 생성되어야 합니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version;";
        Assert(Convert.ToInt32(await version.ExecuteScalarAsync()) == 11, "스키마 버전은 11이어야 합니다.");
        await using var foreignKeys = connection.CreateCommand();
        foreignKeys.CommandText = "PRAGMA foreign_keys;";
        Assert(Convert.ToInt32(await foreignKeys.ExecuteScalarAsync()) == 1, "외래 키가 활성화되어야 합니다.");
    }


    var legacyPath = Path.Combine(root, "legacy-winforms.db");
    await CreateLegacyDatabaseAsync(legacyPath);
    var legacyImporter = new LegacyDatabaseImportUseCases(new LegacyDatabaseImporter(database));
    var importResult = await legacyImporter.ImportAsync(legacyPath);
    Assert(importResult.SourceResonators == 2 && importResult.EligibleResonators == 1 &&
        importResult.IgnoredResonators == 1 && importResult.ImportedResonators == 1 &&
        importResult.ImportedBuilds == 1,
        "원본 공명자 수, 이관 대상, 이름 누락으로 제외된 항목을 구분해야 합니다.");
    Assert(importResult.SourceStats == 2 && importResult.EligibleStats == 2 &&
        importResult.ImportedStats == 2 && importResult.SkippedStats == 0 && importResult.IgnoredStats == 0,
        "원본 스탯 수와 실제 이관한 스탯 수를 구분해야 합니다.");
    var repeatedImport = await legacyImporter.ImportAsync(legacyPath);
    Assert(repeatedImport.ImportedResonators == 0 && repeatedImport.SkippedResonators == 1 &&
        repeatedImport.SkippedStats == 2,
        "같은 원본 데이터베이스를 다시 가져오면 공명자와 스탯을 중복 생성하지 않아야 합니다.");
    await using (var sourceCheck = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = legacyPath,
        Mode = SqliteOpenMode.ReadOnly,
        Pooling = false
    }.ToString()))
    {
        await sourceCheck.OpenAsync();
        await using var sourceRecord = sourceCheck.CreateCommand();
        sourceRecord.CommandText = "SELECT COUNT(*) FROM resonators WHERE id = 7 AND name = 'Legacy Test Resonator';";
        Assert(Convert.ToInt32(await sourceRecord.ExecuteScalarAsync()) == 1,
            "가져오기 후에도 기존 WinForms 원본 데이터가 유지되어야 합니다.");
    }

    var importedResonator = (await new ResonatorUseCases(new ResonatorRepository(database)).GetAllAsync())
        .Single(x => x.Name == "Legacy Test Resonator");
    var importedHistory = await new BuildRepository(database).GetHistoryAsync(importedResonator.Id);
    Assert(importedHistory.Count == 1 && importedHistory[0].CollectionMethod == "Imported" &&
        importedHistory[0].Status == "NeedsReview" && importedHistory[0].Level == 90,
        "가져온 데이터는 Imported 및 NeedsReview 상태의 빌드로 저장되어야 합니다.");
    var importedStats = await new BuildRepository(database).GetStatsAsync(importedHistory[0].Id);
    Assert(importedStats.Count == 2 && importedStats.Any(x => x.StatKey == "ATK" && x.NumericValue == 1500) &&
        importedStats.Any(x => x.StatKey == "CRIT_RATE" && x.NumericValue == 65.5),
        "기존 WinForms 스탯 값이 보존되어야 합니다.");
    var buildUseCasesForImport = new BuildUseCases(new BuildRepository(database));
    await buildUseCasesForImport.UpdateStatsAsync(importedHistory[0].Id, new[]
    {
        new BuildStatInput { StatKey = "ATK", NumericValue = 1550 },
        new BuildStatInput { StatKey = "CRIT_RATE", NumericValue = 66, Unit = "%" },
        new BuildStatInput { StatKey = "HP", NumericValue = 12000 }
    });
    var correctedImportedStats = await buildUseCasesForImport.GetStatsAsync(importedHistory[0].Id);
    Assert(correctedImportedStats.Count == 3 &&
        correctedImportedStats.Any(x => x.StatKey == "ATK" && x.NumericValue == 1550) &&
        correctedImportedStats.Any(x => x.StatKey == "HP" && x.NumericValue == 12000),
        "NeedsReview 이관 빌드의 스탯은 검토 중 수정하고 저장할 수 있어야 합니다.");

    await ExpectThrows<InvalidOperationException>(() => legacyImporter.ImportAsync(databasePath),
        "WPF 데이터베이스 자체를 기존 데이터베이스로 가져오면 안 됩니다.");
    await ExpectThrows<FileNotFoundException>(() => legacyImporter.ImportAsync(Path.Combine(root, "missing.db")),
        "존재하지 않는 기존 데이터베이스 파일은 거부되어야 합니다.");
    using (var cancelled = new CancellationTokenSource())
    {
        cancelled.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => legacyImporter.ImportAsync(legacyPath, cancelled.Token),
            "취소된 데이터 이관은 작업을 중단해야 합니다.");
    }

    var invalidLegacyPath = Path.Combine(root, "invalid-legacy.db");
    await CreateInvalidLegacyDatabaseAsync(invalidLegacyPath);
    var mappingCountBeforeInvalidImport = await ScalarIntAsync(database,
        "SELECT COUNT(*) FROM LegacyImportMappings;");
    await ExpectThrows<InvalidDataException>(() => legacyImporter.ImportAsync(invalidLegacyPath),
        "필수 열이 누락된 기존 데이터베이스는 가져오면 안 됩니다.");
    var mappingCountAfterInvalidImport = await ScalarIntAsync(database,
        "SELECT COUNT(*) FROM LegacyImportMappings;");
    Assert(mappingCountBeforeInvalidImport == mappingCountAfterInvalidImport,
        "잘못된 원본 데이터베이스는 이관 기록을 남기면 안 됩니다.");

    var resonators = new ResonatorRepository(database);
    var resonatorUseCases = new ResonatorUseCases(resonators);
    var seededResonators = (await resonatorUseCases.GetAllAsync())
        .Where(x => x.GameKey.StartsWith("wuwa:", StringComparison.Ordinal)).ToList();
    Assert(seededResonators.Count == 58 && seededResonators.Count(x => x.Rarity == 5) == 46 &&
        seededResonators.Count(x => x.Rarity == 4) == 12,
        "기본 공명자 카탈로그에는 출시된 5성 46명과 4성 12명이 등록되어야 합니다.");
    Assert(seededResonators.Count(x => x.GameKey == "wuwa:rover") == 1 &&
        seededResonators.Single(x => x.GameKey == "wuwa:rover").ElementKey is null,
        "방랑자의 속성 변형은 하나의 공명자로 관리하고 속성 변경 가능 상태로 표시해야 합니다.");
    await database.InitializeAsync();
    Assert((await resonatorUseCases.GetAllAsync()).Count(x => x.GameKey.StartsWith("wuwa:", StringComparison.Ordinal)) == 58,
        "데이터베이스를 재초기화해도 기본 공명자가 중복 등록되면 안 됩니다.");
    await resonatorUseCases.AddManualAsync("Integration Resonator", "Aero", "Sword");
    var resonator = (await resonatorUseCases.GetAllAsync()).Single(x => x.Name == "Integration Resonator");
    Assert(resonator.Name == "Integration Resonator", "Application 유스케이스를 통해 공명자를 등록하고 조회할 수 있어야 합니다.");
    await RunScanPersistenceTestsAsync(database, resonator.Id);

    await resonatorUseCases.AddManualAsync("  Lifecycle Resonator  ", "  Aero  ", "  Sword  ");
    var lifecycleResonator = (await resonatorUseCases.GetAllAsync())
        .Single(x => x.Name == "Lifecycle Resonator");
    Assert(lifecycleResonator.ElementKey == "Aero" && lifecycleResonator.WeaponTypeKey == "Sword",
        "공명자 등록 시 이름과 분류 값의 공백이 정리되어야 합니다.");
    await resonatorUseCases.UpdateManualAsync(lifecycleResonator.Id, "  Updated Resonator  ", "  Glacio  ", "  Broadblade  ");
    var updatedResonator = (await resonatorUseCases.GetAllAsync())
        .Single(x => x.Id == lifecycleResonator.Id);
    Assert(updatedResonator.Name == "Updated Resonator" &&
        updatedResonator.ElementKey == "Glacio" &&
        updatedResonator.WeaponTypeKey == "Broadblade",
        "Application 유스케이스를 통해 수동 공명자 정보를 수정할 수 있어야 합니다.");
    await resonatorUseCases.DeactivateAsync(lifecycleResonator.Id);
    Assert((await resonatorUseCases.GetAllAsync()).All(x => x.Id != lifecycleResonator.Id),
        "비활성화된 공명자는 기본 목록에서 제외되어야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => resonatorUseCases.UpdateManualAsync(lifecycleResonator.Id, "Unavailable", null, null),
        "비활성화된 공명자는 수정할 수 없어야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => resonatorUseCases.DeactivateAsync(lifecycleResonator.Id),
        "이미 비활성화된 공명자는 다시 비활성화할 수 없어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => resonatorUseCases.UpdateManualAsync(0, "Invalid", null, null),
        "Application 계층은 잘못된 공명자 수정 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => resonatorUseCases.DeactivateAsync(0),
        "Application 계층은 잘못된 공명자 비활성화 ID를 거부해야 합니다.");
    var builds = new BuildRepository(database);
    var buildId = await builds.CreateDraftAsync(resonator.Id, gameVersion: "3.0", level: 90, ascension: 6, resonanceChain: 2,
        userNote: "integration test", stats: new[]
        {
            new BuildStatInput { StatKey = "ATK", NumericValue = 1500 },
            new BuildStatInput { StatKey = "CRIT_RATE", NumericValue = 65.5, Unit = "%" }
        });

    await resonatorUseCases.AddManualAsync("Party Preset Other Resonator", "Fusion", "Sword");
    var otherPartyResonator = (await resonatorUseCases.GetAllAsync())
        .Single(x => x.Name == "Party Preset Other Resonator");
    await RunPartyPresetTestsAsync(database, resonator.Id, buildId, otherPartyResonator.Id);
    await RunSimulationPlanTestsAsync(database, resonator.Id, otherPartyResonator.Id);

    var history = await builds.GetHistoryAsync(resonator.Id);
    Assert(history.Count == 1 && history[0].Id == buildId && history[0].Status == "Draft", "Draft 빌드가 이력에 저장되어야 합니다.");
    var stats = await builds.GetStatsAsync(buildId);
    Assert(stats.Count == 2 && stats.Any(x => x.StatKey == "ATK" && x.NumericValue == 1500), "빌드 스탯이 저장되어야 합니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT IsVerified FROM ResonatorStats WHERE BuildId = $id AND StatKey = 'ATK';";
        command.Parameters.AddWithValue("$id", buildId);
        Assert(Convert.ToInt32(await command.ExecuteScalarAsync()) == 0, "Draft 스탯은 확정 전까지 미검증이어야 합니다.");
    }


    var echoes = new EchoRepository(database);
    var echoUseCases = new EchoUseCases(echoes);
    var echoLibraryRepository = new EchoLibraryRepository(database);
    var echoLibrary = new EchoLibraryUseCases(echoLibraryRepository, echoUseCases);
    await RunEchoScanImportTestsAsync(database, echoLibrary);

    var batchItems = new[]
    {
        new EchoLibraryRecord
        {
            NameRaw = "Batch Echo A",
            Cost = 3,
            Level = 20,
            MainStat = new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 30, Unit = "%" },
            SubStats = new List<EchoStatInput> { new() { StatKey = "CRIT_RATE", NumericValue = 5, Unit = "%" } }
        },
        new EchoLibraryRecord
        {
            NameRaw = "Batch Echo B",
            Cost = 4,
            Level = 25,
            MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
            SubStats = new List<EchoStatInput>()
        }
    };
    await echoLibrary.AddManyAsync(batchItems);
    var batchSaved = (await echoLibrary.GetAllAsync()).Where(x => x.NameRaw.StartsWith("Batch Echo")).ToList();
    Assert(batchSaved.Count == 2 && batchSaved.All(x => x.MainStat.StatKey.Length > 0),
        "에코 보관함 일괄 복원은 여러 에코와 옵션을 함께 저장해야 합니다.");

    var optimizerFixtureId = await echoLibrary.AddAsync(
        "Optimizer use case fixture", 1, "optimizer-usecase-test", 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 17 });
    var optimizedBuild = await echoLibrary.OptimizeBuildAsync(
        new EchoBuildOptimizationRequest(
            1, 1,
            new Dictionary<string, double> { ["ATK"] = 1 },
            "optimizer-usecase-test", 1));
    Assert(optimizedBuild is not null &&
        optimizedBuild.SelectedEchoes.Count == 1 &&
        optimizedBuild.SelectedEchoes[0].Echo.Id == optimizerFixtureId,
        "에코 보관함 유스케이스는 저장소 데이터를 읽어 최적화 결과를 반환해야 합니다.");
    await echoLibrary.DeleteAsync(optimizerFixtureId);
    var beforeInvalidBatch = (await echoLibrary.GetAllAsync()).Count;
    await ExpectThrows<ArgumentException>(() => echoLibrary.AddManyAsync(new[]
    {
        batchItems[0],
        new EchoLibraryRecord { NameRaw = "", MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 1 } }
    }), "일괄 복원에 잘못된 에코가 있으면 전체 입력을 거부해야 합니다.");
    Assert((await echoLibrary.GetAllAsync()).Count == beforeInvalidBatch,
        "일괄 복원 검증 실패 시 보관함 데이터가 일부만 추가되면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => echoLibrary.AddManyAsync(new EchoLibraryRecord[] { null! }),
        "Application 유스케이스는 null 에코 항목을 저장 전에 명시적으로 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoLibrary.AddManyAsync(Enumerable.Repeat(batchItems[0], 5001).ToArray()),
        "Application 유스케이스는 최대 일괄 추가 개수를 초과한 입력을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoLibraryRepository.AddManyAsync(Enumerable.Repeat(batchItems[0], 5001).ToArray()),
        "Repository도 Application 유스케이스를 우회한 과도한 일괄 추가를 거부해야 합니다.");
    using (var cancelledBatch = new System.Threading.CancellationTokenSource())
    {
        cancelledBatch.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => echoLibrary.AddManyAsync(batchItems, cancelledBatch.Token),
            "이미 취소된 일괄 추가는 입력 검증과 저장 전에 중단되어야 합니다.");
    }
    Assert((await echoLibrary.GetAllAsync()).Count == beforeInvalidBatch,
        "null/과도한/취소된 일괄 추가는 보관함 데이터를 변경하면 안 됩니다.");

    var beforeFailedTransaction = (await echoLibrary.GetAllAsync()).Count;
    await using (var triggerConnection = database.CreateConnection())
    {
        await triggerConnection.OpenAsync();
        await using var createTrigger = triggerConnection.CreateCommand();
        createTrigger.CommandText = """
            CREATE TRIGGER FailEchoLibraryStatInsert
            BEFORE INSERT ON EchoLibraryStats
            WHEN NEW.StatKey = 'CRIT_DMG'
            BEGIN
                SELECT RAISE(ABORT, 'Simulated echo library restore failure');
            END;
            """;
        await createTrigger.ExecuteNonQueryAsync();
    }
    await ExpectThrows<SqliteException>(() => echoLibrary.AddManyAsync(new[]
    {
        new EchoLibraryRecord
        {
            NameRaw = "Rollback Echo A",
            MainStat = new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 30, Unit = "%" }
        },
        new EchoLibraryRecord
        {
            NameRaw = "Rollback Echo B",
            MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" }
        }
    }), "복원 도중 DB 오류가 발생하면 예외가 전달되어야 합니다.");
    await using (var triggerConnection = database.CreateConnection())
    {
        await triggerConnection.OpenAsync();
        await using var dropTrigger = triggerConnection.CreateCommand();
        dropTrigger.CommandText = "DROP TRIGGER FailEchoLibraryStatInsert;";
        await dropTrigger.ExecuteNonQueryAsync();
    }
    Assert((await echoLibrary.GetAllAsync()).Count == beforeFailedTransaction,
        "복원 도중 DB 오류가 발생하면 먼저 삽입된 에코까지 모두 롤백되어야 합니다.");
    var archivedEchoId = await echoLibrary.AddAsync("Library Echo", 4, "Sierra Gale", 25,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
        new[] { new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 10, Unit = "%" } });
    var archivedEcho = (await echoLibrary.GetAllAsync()).Single(x => x.Id == archivedEchoId);
    await ExpectThrows<ArgumentException>(() => echoLibraryRepository.AddAsync(
        "Invalid Direct Echo", 4, "Sierra Gale", 25,
        new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
        new[] { new EchoStatInput { StatKey = " atk ", NumericValue = 5 } }),
        "보관함 Repository는 유스케이스를 거치지 않은 주옵션/부옵션 중복 키를 거부해야 합니다.");
    var beforeDirectInvalidBatch = (await echoLibrary.GetAllAsync()).Count;
    await ExpectThrows<ArgumentException>(() => echoLibraryRepository.AddManyAsync(new[]
    {
        new EchoLibraryRecord
        {
            NameRaw = "Valid Direct Batch Echo",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 100 }
        },
        new EchoLibraryRecord
        {
            NameRaw = "Invalid Direct Batch Echo",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
            SubStats = new List<EchoStatInput> { new() { StatKey = " atk ", NumericValue = 5 } }
        }
    }), "보관함 Repository는 일괄 저장 시작 전에 모든 에코를 검증해야 합니다.");
    Assert((await echoLibrary.GetAllAsync()).Count == beforeDirectInvalidBatch,
        "보관함 Repository의 일괄 입력 검증 실패는 어떤 에코도 추가하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(() => echoLibraryRepository.UpdateAsync(archivedEchoId,
        "Invalid Direct Update", 4, "Moonlit Clouds", 24,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 45 },
        new[] { new EchoStatInput { StatKey = " crit_dmg ", NumericValue = 7 } }),
        "보관함 Repository는 유스케이스를 거치지 않은 잘못된 수정 입력을 거부해야 합니다.");
    var afterDirectInvalidUpdate = (await echoLibrary.GetAllAsync()).Single(x => x.Id == archivedEchoId);
    Assert(afterDirectInvalidUpdate.NameRaw == "Library Echo" &&
        afterDirectInvalidUpdate.MainStat.StatKey == "CRIT_DMG" &&
        afterDirectInvalidUpdate.SubStats.Single().StatKey == "ATK_PERCENT",
        "보관함 Repository의 잘못된 수정은 기존 에코와 옵션을 보존해야 합니다.");
    Assert(archivedEcho.NameRaw == "Library Echo" && archivedEcho.MainStat.StatKey == "CRIT_DMG" &&
        archivedEcho.SubStats.Count == 1 && archivedEcho.SubStats[0].StatKey == "ATK_PERCENT",
        "에코 보관함은 에코 정보와 주옵션/부옵션을 저장하고 다시 조회해야 합니다.");
    await echoLibrary.EquipAsync(archivedEchoId, buildId, 2);
    var equippedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(equippedEchoes.Any(x => x.SlotIndex == 2 && x.NameRaw == "Library Echo" &&
        x.SubStats.Any(s => s.StatKey == "ATK_PERCENT")),
        "보관함 에코를 선택한 빌드 슬롯에 옵션과 함께 적용할 수 있어야 합니다.");
    await echoLibrary.UpdateAsync(archivedEchoId, "Updated Library Echo", 4, "Moonlit Clouds", 24,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 45, Unit = "%" },
        new[] { new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 7, Unit = "%" } });
    archivedEcho = (await echoLibrary.GetAllAsync()).Single(x => x.Id == archivedEchoId);
    Assert(archivedEcho.NameRaw == "Updated Library Echo" && archivedEcho.Level == 24 &&
        archivedEcho.MainStat.NumericValue == 45 && archivedEcho.SubStats.Single().StatKey == "CRIT_RATE",
        "보관함 에코 수정은 메타데이터와 주옵션/부옵션을 함께 갱신해야 합니다.");
    await ExpectThrows<ArgumentException>(() => echoLibrary.UpdateAsync(archivedEchoId, "", 4, "Moonlit Clouds", 24,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 45, Unit = "%" },
        new[] { new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 7, Unit = "%" } }),
        "잘못된 보관함 에코 수정은 거부되어야 합니다.");
    var afterInvalidUpdate = (await echoLibrary.GetAllAsync()).Single(x => x.Id == archivedEchoId);
    Assert(afterInvalidUpdate.NameRaw == "Updated Library Echo" && afterInvalidUpdate.MainStat.NumericValue == 45,
        "잘못된 보관함 에코 수정은 기존 데이터를 변경하면 안 됩니다.");
    equippedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(equippedEchoes.Single(x => x.SlotIndex == 2).NameRaw == "Library Echo",
        "보관함의 에코를 수정해도 이미 빌드에 복사된 스냅샷은 변경되면 안 됩니다.");
    await echoLibrary.EquipAsync(archivedEchoId, buildId, 2);
    equippedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(equippedEchoes.Any(x => x.SlotIndex == 2 && x.NameRaw == "Updated Library Echo" &&
        x.SubStats.Any(s => s.StatKey == "CRIT_RATE")),
        "수정된 보관함 에코를 다시 적용하면 최신 옵션이 빌드 슬롯에 복사되어야 합니다.");
    await echoLibrary.DeleteAsync(archivedEchoId);
    Assert((await echoLibrary.GetAllAsync()).All(x => x.Id != archivedEchoId),
        "보관함 에코 삭제는 보관함에서만 해당 항목을 제거해야 합니다.");
    equippedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(equippedEchoes.Single(x => x.SlotIndex == 2).NameRaw == "Updated Library Echo",
        "보관함 에코를 삭제해도 빌드에 저장된 에코 스냅샷은 유지되어야 합니다.");
    await echoes.RemoveSlotAsync(buildId, 2);
    await echoes.SaveSlotAsync(buildId, 1, "Feilian Beringal", 4, "Sierra Gale", 25,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
        new[]
        {
            new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 10, Unit = "%" },
            new EchoStatInput { StatKey = "HP", NumericValue = 100 }
        });
    var savedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(savedEchoes.Count == 1 && savedEchoes[0].SlotIndex == 1, "에코 슬롯이 저장되어야 합니다.");
    Assert(savedEchoes[0].MainStat?.StatKey == "CRIT_DMG" && savedEchoes[0].SubStats.Count == 2,
        "에코 주옵션과 부옵션이 저장되어야 합니다.");
    await ExpectThrows<ArgumentException>(() => echoUseCases.SaveSlotAsync(buildId, 1, "Duplicate Stat Echo", 4,
        "Sierra Gale", 25,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
        new[] { new EchoStatInput { StatKey = " crit_dmg ", NumericValue = 10, Unit = "%" } }),
        "Application 유스케이스는 대소문자와 공백만 다른 주옵션/부옵션 중복 키를 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(() => echoes.SaveSlotAsync(buildId, 1, "Duplicate Stat Echo", 4,
        "Sierra Gale", 25,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
        new[] { new EchoStatInput { StatKey = " crit_dmg ", NumericValue = 10, Unit = "%" } }),
        "SQLite 저장소도 주옵션/부옵션 중복 키를 독립적으로 거부해야 합니다.");
    savedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(savedEchoes.Count == 1 && savedEchoes[0].NameRaw == "Feilian Beringal" &&
        savedEchoes[0].MainStat?.StatKey == "CRIT_DMG" && savedEchoes[0].SubStats.Count == 2,
        "중복 키로 에코 저장이 거부되면 기존 슬롯 데이터가 보존되어야 합니다.");
    await echoes.SaveSlotAsync(buildId, 1, "Another Echo", 3, "Moonlit Clouds", 20,
        new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 30, Unit = "%" },
        new[] { new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 5, Unit = "%" } });
    savedEchoes = await echoes.GetSlotsAsync(buildId);
    Assert(savedEchoes.Count == 1 && savedEchoes[0].NameRaw == "Another Echo",
        "같은 슬롯 저장은 기존 에코를 교체해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => echoes.SaveSlotAsync(buildId, 6, "Invalid", 3, null, 0,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }), "6번 슬롯은 허용되지 않아야 합니다.");

    await builds.ConfirmDraftAsync(buildId);
    history = await builds.GetHistoryAsync(resonator.Id);
    Assert(history.Single().Status == "Confirmed", "확정 후 빌드 상태가 Confirmed여야 합니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var current = connection.CreateCommand();
        current.CommandText = "SELECT BuildId FROM CurrentBuilds WHERE ResonatorId = $resonatorId;";
        current.Parameters.AddWithValue("$resonatorId", resonator.Id);
        Assert(Convert.ToInt64(await current.ExecuteScalarAsync()) == buildId, "확정 빌드가 현재 빌드로 연결되어야 합니다.");
        await using var verified = connection.CreateCommand();
        verified.CommandText = "SELECT COUNT(*) FROM ResonatorStats WHERE BuildId = $id AND IsVerified = 1 AND VerifiedAt IS NOT NULL;";
        verified.Parameters.AddWithValue("$id", buildId);
        Assert(Convert.ToInt32(await verified.ExecuteScalarAsync()) == 2, "확정 시 모든 스탯이 검증 처리되어야 합니다.");
    }

    await ExpectThrows<InvalidOperationException>(() => builds.ConfirmDraftAsync(buildId), "이미 확정된 빌드는 다시 확정할 수 없어야 합니다.");
    await ExpectThrows<InvalidOperationException>(() => echoes.SaveSlotAsync(buildId, 1, "Blocked", 4, null, 25,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }), "확정된 빌드의 에코는 수정할 수 없어야 합니다.");
    await ExpectThrows<SqliteException>(async () =>
    {
        await using var connection = database.CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Echoes SET NameRaw = 'Tampered' WHERE BuildId = $id;";
        command.Parameters.AddWithValue("$id", buildId);
        await command.ExecuteNonQueryAsync();
    }, "SQLite trigger가 확정된 빌드의 에코 직접 수정을 차단해야 합니다.");
    await ExpectThrows<SqliteException>(async () =>
    {
        await using var connection = database.CreateConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM EchoStats WHERE EchoId IN (SELECT Id FROM Echoes WHERE BuildId = $id);";
        command.Parameters.AddWithValue("$id", buildId);
        await command.ExecuteNonQueryAsync();
    }, "SQLite trigger가 확정된 빌드의 에코 옵션 직접 삭제를 차단해야 합니다.");
    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Echoes e INNER JOIN EchoStats s ON s.EchoId = e.Id WHERE e.BuildId = $id AND e.IsVerified = 1 AND s.IsVerified = 1;";
        command.Parameters.AddWithValue("$id", buildId);
        Assert(Convert.ToInt32(await command.ExecuteScalarAsync()) == 2, "확정 시 에코의 주옵션과 부옵션이 검증 처리되어야 합니다.");
    }
    await ExpectThrows<ArgumentException>(() => builds.CreateDraftAsync(resonator.Id, stats: new[]
    {
        new BuildStatInput { StatKey = "ATK", NumericValue = 1 },
        new BuildStatInput { StatKey = "atk", NumericValue = 2 }
    }), "중복 스탯 키는 거부되어야 합니다.");
    await ExpectThrows<InvalidOperationException>(() => builds.CreateDraftAsync(long.MaxValue), "존재하지 않는 공명자의 빌드는 거부되어야 합니다.");
    Assert((await builds.GetHistoryAsync(resonator.Id)).Count == 1, "실패한 저장은 기존 이력을 변경하면 안 됩니다.");

    var buildUseCases = new BuildUseCases(builds);
    var useCaseBuildId = await buildUseCases.CreateDraftAsync(resonator.Id, gameVersion: "3.1",
        stats: new[] { new BuildStatInput { StatKey = "DEF", NumericValue = 500 } });
    Assert((await buildUseCases.GetHistoryAsync(resonator.Id)).Any(x => x.Id == useCaseBuildId),
        "Application 유스케이스를 통해 생성한 빌드가 이력에 표시되어야 합니다.");
    Assert((await buildUseCases.GetStatsAsync(useCaseBuildId)).Single().StatKey == "DEF",
        "Application 유스케이스를 통해 빌드 스탯을 조회할 수 있어야 합니다.");
    await echoUseCases.SaveSlotAsync(useCaseBuildId, 2, "Use Case Echo", 3, "Moonlit Clouds", 20,
        new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 30, Unit = "%" });
    Assert((await echoUseCases.GetSlotsAsync(useCaseBuildId)).Single().NameRaw == "Use Case Echo",
        "Application 유스케이스를 통해 에코 슬롯을 저장하고 조회할 수 있어야 합니다.");
    await echoUseCases.RemoveSlotAsync(useCaseBuildId, 2);
    Assert((await echoUseCases.GetSlotsAsync(useCaseBuildId)).Count == 0,
        "Application 유스케이스를 통해 에코 슬롯을 제거할 수 있어야 합니다.");
    await buildUseCases.UpdateMetadataAsync(useCaseBuildId, "3.1.1", 90, 6, 2, "메타데이터 수정 테스트");
    var editedBuild = (await buildUseCases.GetHistoryAsync(resonator.Id)).Single(x => x.Id == useCaseBuildId);
    Assert(editedBuild.GameVersion == "3.1.1" && editedBuild.Level == 90 && editedBuild.Ascension == 6 &&
        editedBuild.ResonanceChain == 2 && editedBuild.UserNote == "메타데이터 수정 테스트",
        "Draft 빌드의 메타데이터를 수정하고 다시 조회할 수 있어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => buildUseCases.UpdateMetadataAsync(useCaseBuildId, "3.1", 0, null, null, null),
        "Application 계층은 잘못된 빌드 레벨을 거부해야 합니다.");
    await buildUseCases.ConfirmAsync(useCaseBuildId);
    Assert((await buildUseCases.GetHistoryAsync(resonator.Id)).Single(x => x.Id == useCaseBuildId).Status == "Confirmed",
        "Application 유스케이스를 통해 빌드를 확정할 수 있어야 합니다.");

    var clonedBuildId = await buildUseCases.CloneDraftAsync(buildId);
    var clonedBuild = (await buildUseCases.GetHistoryAsync(resonator.Id)).Single(x => x.Id == clonedBuildId);
    Assert(clonedBuild.Status == "Draft" && !clonedBuild.IsCurrent &&
        clonedBuild.GameVersion == "3.0" && clonedBuild.Level == 90 &&
        clonedBuild.Ascension == 6 && clonedBuild.ResonanceChain == 2,
        "기존 빌드 복사는 메타데이터를 유지한 새 Draft를 만들고 현재 빌드를 변경하지 않아야 합니다.");
    var clonedStats = await buildUseCases.GetStatsAsync(clonedBuildId);
    Assert(clonedStats.Count == 2 && clonedStats.Any(x => x.StatKey == "ATK" && x.NumericValue == 1500),
        "기존 빌드 복사 시 공명자 스탯이 복사되어야 합니다.");
    var clonedEchoes = await echoes.GetSlotsAsync(clonedBuildId);
    Assert(clonedEchoes.Count == 1 && clonedEchoes[0].NameRaw == "Another Echo" &&
        clonedEchoes[0].MainStat?.StatKey == "ATK_PERCENT" &&
        clonedEchoes[0].SubStats.Count == 1 && clonedEchoes[0].SubStats[0].StatKey == "CRIT_RATE",
        "기존 빌드 복사 시 에코 슬롯과 주옵션이 복사되어야 합니다.");
    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM ResonatorStats WHERE BuildId = $buildId AND IsVerified = 1) +
                (SELECT COUNT(*) FROM Echoes WHERE BuildId = $buildId AND IsVerified = 1) +
                (SELECT COUNT(*) FROM EchoStats WHERE EchoId IN (SELECT Id FROM Echoes WHERE BuildId = $buildId) AND IsVerified = 1);
            """;
        command.Parameters.AddWithValue("$buildId", clonedBuildId);
        Assert(Convert.ToInt32(await command.ExecuteScalarAsync()) == 0,
            "복사된 스탯과 에코는 모두 미검증 상태로 시작해야 합니다.");
    }
    Assert((await buildUseCases.GetHistoryAsync(resonator.Id)).Single(x => x.Id == buildId).Status == "Confirmed",
        "빌드 복사는 원본 확정 기록을 변경하면 안 됩니다.");
    await ExpectThrows<InvalidOperationException>(
        () => buildUseCases.UpdateStatsAsync(useCaseBuildId, new[] { new BuildStatInput { StatKey = "ATK", NumericValue = 1 } }),
        "확정된 빌드의 스탯은 수정할 수 없어야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => buildUseCases.UpdateMetadataAsync(useCaseBuildId, "3.2", 90, 6, 6, "변경 시도"),
        "확정된 빌드의 메타데이터는 수정할 수 없어야 합니다.");

    await ExpectThrows<ArgumentOutOfRangeException>(() => buildUseCases.CloneDraftAsync(0),
        "Application 계층은 잘못된 원본 빌드 복사 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => buildUseCases.ConfirmAsync(0),
        "Application 계층은 잘못된 빌드 확정 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => buildUseCases.GetHistoryAsync(0),
        "Application 계층은 잘못된 공명자 이력 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => buildUseCases.GetStatsAsync(0),
        "Application 계층은 잘못된 빌드 스탯 조회 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => buildUseCases.UpdateStatsAsync(0, Array.Empty<BuildStatInput>()),
        "Application 계층은 잘못된 빌드 스탯 수정 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => echoUseCases.GetSlotsAsync(0),
        "Application 계층은 잘못된 에코 조회 ID를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => echoUseCases.RemoveSlotAsync(useCaseBuildId, 0),
        "Application 계층은 잘못된 에코 삭제 슬롯을 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(() => resonatorUseCases.AddManualAsync(" ", null, null),
        "공백 공명자 이름은 Application 계층에서 거부되어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => buildUseCases.CreateDraftAsync(resonator.Id, level: 0),
        "잘못된 레벨은 Application 계층에서 거부되어야 합니다.");
    await ExpectThrows<ArgumentException>(() => buildUseCases.CreateDraftAsync(resonator.Id, stats: new[]
    {
        new BuildStatInput { StatKey = "ATK", NumericValue = double.NaN }
    }), "유효하지 않은 숫자 스탯은 Application 계층에서 거부되어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(() => echoUseCases.SaveSlotAsync(useCaseBuildId, 6,
        "Invalid Slot", 3, null, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }),
        "잘못된 에코 슬롯 번호는 Application 계층에서 거부되어야 합니다.");
    await ExpectThrows<ArgumentException>(() => echoUseCases.SaveSlotAsync(useCaseBuildId, 3,
        "Null Substat", 3, null, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 },
        new EchoStatInput[] { null! }),
        "null 부옵션 항목은 Application 계층에서 거부되어야 합니다.");
    await ExpectThrows<ArgumentException>(() => echoUseCases.SaveSlotAsync(useCaseBuildId, 3,
        "Duplicate Substats", 3, null, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 },
        new[]
        {
            new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 5 },
            new EchoStatInput { StatKey = "crit_rate", NumericValue = 6 }
        }),
        "중복 에코 부옵션 키는 Application 계층에서 거부되어야 합니다.");
    await ExpectThrows<ArgumentException>(() => buildUseCases.CreateDraftAsync(resonator.Id,
        collectionMethod: "Unknown"),
        "지원하지 않는 빌드 수집 방식은 Application 계층에서 거부되어야 합니다.");

    await RunEchoOptimizationApplyTestsAsync(
        database, builds, echoes, echoUseCases, echoLibrary, resonator.Id, buildId, importedHistory[0].Id);

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check;";
        await using var reader = await check.ExecuteReaderAsync();
        Assert(!await reader.ReadAsync(), "외래 키 무결성 검사가 통과해야 합니다.");
    }

    var firstCurrentHistory = await builds.GetHistoryAsync(resonator.Id);
    Assert(firstCurrentHistory.Single(x => x.Id == useCaseBuildId).IsCurrent,
        "빌드 이력은 CurrentBuilds에 연결된 확정 빌드를 현재 빌드로 표시해야 합니다.");

    var replacementBuildId = await builds.CreateDraftAsync(resonator.Id, gameVersion: "3.2");
    var historyWithDraft = await builds.GetHistoryAsync(resonator.Id);
    Assert(historyWithDraft.Single(x => x.Id == useCaseBuildId).IsCurrent &&
        !historyWithDraft.Single(x => x.Id == replacementBuildId).IsCurrent,
        "새 Draft는 기존 현재 빌드 상태를 바꾸면 안 됩니다.");
    await builds.ConfirmDraftAsync(replacementBuildId);
    var replacedHistory = await builds.GetHistoryAsync(resonator.Id);
    Assert(replacedHistory.Single(x => x.Id == replacementBuildId).IsCurrent &&
        !replacedHistory.Single(x => x.Id == useCaseBuildId).IsCurrent,
        "같은 공명자의 새 빌드를 확정하면 이전 현재 빌드는 과거 기록으로 남아야 합니다.");

    await resonatorUseCases.AddManualAsync("Independent Current Resonator", "Fusion", "Pistols");
    var independentResonator = (await resonatorUseCases.GetAllAsync())
        .Single(x => x.Name == "Independent Current Resonator");
    var independentBuildId = await builds.CreateDraftAsync(independentResonator.Id);
    await builds.ConfirmDraftAsync(independentBuildId);
    Assert((await builds.GetHistoryAsync(independentResonator.Id)).Single().IsCurrent &&
        (await builds.GetHistoryAsync(resonator.Id)).Single(x => x.Id == replacementBuildId).IsCurrent,
        "서로 다른 공명자의 현재 빌드는 독립적으로 유지되어야 합니다.");

    var backupPath = Path.Combine(root, "backups", "wandering-backup.db");
    var backupService = new DatabaseBackupService(database);
    await backupService.CreateBackupAsync(backupPath);
    Assert(File.Exists(backupPath), "전체 데이터베이스 백업 파일이 생성되어야 합니다.");
    await using (var backupConnection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = backupPath,
        Mode = SqliteOpenMode.ReadOnly,
        Pooling = false
    }.ToString()))
    {
        await backupConnection.OpenAsync();
        await using var backupIntegrity = backupConnection.CreateCommand();
        backupIntegrity.CommandText = "PRAGMA integrity_check;";
        Assert(Convert.ToString(await backupIntegrity.ExecuteScalarAsync()) == "ok",
            "생성된 전체 백업은 SQLite 무결성 검사를 통과해야 합니다.");
        await using var backupVersion = backupConnection.CreateCommand();
        backupVersion.CommandText = "PRAGMA user_version;";
        Assert(Convert.ToInt32(await backupVersion.ExecuteScalarAsync()) == 11,
            "백업에는 현재 데이터베이스 스키마 버전이 보존되어야 합니다.");
        await using var backupEchoCount = backupConnection.CreateCommand();
        backupEchoCount.CommandText = "SELECT COUNT(*) FROM EchoLibrary;";
        Assert(Convert.ToInt32(await backupEchoCount.ExecuteScalarAsync()) > 0,
            "전체 데이터베이스 백업에는 에코 보관함 데이터가 포함되어야 합니다.");
        await using var backupSimulationCount = backupConnection.CreateCommand();
        backupSimulationCount.CommandText = "SELECT COUNT(*) FROM SimulationPlans;";
        Assert(Convert.ToInt32(await backupSimulationCount.ExecuteScalarAsync()) > 0,
            "전체 데이터베이스 백업에는 시뮬레이션 계획이 포함되어야 합니다.");
    }
    await ExpectThrows<InvalidOperationException>(
        () => backupService.CreateBackupAsync(databasePath),
        "현재 사용 중인 데이터베이스를 백업 대상으로 덮어쓰면 안 됩니다.");

    var restoreDatabasePath = Path.Combine(root, "restore-target", "wandering.db");
    var restoreDatabase = new DatabaseInitializer(restoreDatabasePath);
    await restoreDatabase.InitializeAsync();
    var restoreResonators = new ResonatorUseCases(new ResonatorRepository(restoreDatabase));
    await restoreResonators.AddManualAsync("Temporary Target Only", "Aero", "Sword");

    var restoreService = new DatabaseRestoreService(restoreDatabase);
    await restoreService.RestoreAsync(backupPath);
    var restoredResonators = await restoreResonators.GetAllAsync();
    Assert(restoredResonators.Any(x => x.Name == "Independent Current Resonator") &&
        !restoredResonators.Any(x => x.Name == "Temporary Target Only"),
        "복원은 백업의 데이터를 적용하고 기존 대상 데이터베이스 내용을 교체해야 합니다.");
    Assert(await ScalarIntAsync(restoreDatabase, "SELECT COUNT(*) FROM SimulationPlans;") > 0,
        "복원 후 시뮬레이션 계획이 유지되어야 합니다.");
    Assert(Directory.GetFiles(Path.GetDirectoryName(restoreDatabasePath)!, "wandering-before-restore-*.db").Length == 1,
        "복원 전 기존 데이터베이스의 안전 백업을 보존해야 합니다.");

    var invalidBackupPath = Path.Combine(root, "invalid-backup.db");
    await File.WriteAllTextAsync(invalidBackupPath, "not a SQLite database");
    await ExpectThrows<Exception>(
        () => restoreService.RestoreAsync(invalidBackupPath),
        "손상되거나 SQLite가 아닌 백업은 복원 전에 거부해야 합니다.");
    var afterRejectedRestore = await restoreResonators.GetAllAsync();
    Assert(afterRejectedRestore.Any(x => x.Name == "Independent Current Resonator") &&
        !afterRejectedRestore.Any(x => x.Name == "Temporary Target Only"),
        "잘못된 백업을 거부한 뒤 현재 데이터베이스는 변경되지 않아야 합니다.");

    var invalidSchemaBackupPath = Path.Combine(root, "invalid-schema.db");
    await using (var invalidSchemaConnection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = invalidSchemaBackupPath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = false
    }.ToString()))
    {
        await invalidSchemaConnection.OpenAsync();
        await using var invalidSchemaCommand = invalidSchemaConnection.CreateCommand();
        invalidSchemaCommand.CommandText = "CREATE TABLE NotTheApplicationSchema (Id INTEGER PRIMARY KEY); PRAGMA user_version = 6;";
        await invalidSchemaCommand.ExecuteNonQueryAsync();
    }
    await ExpectThrows<InvalidDataException>(
        () => restoreService.RestoreAsync(invalidSchemaBackupPath),
        "스키마 버전만 맞고 필수 테이블이 누락된 백업은 거부해야 합니다.");
    var afterInvalidSchemaRestore = await restoreResonators.GetAllAsync();
    Assert(afterInvalidSchemaRestore.Any(x => x.Name == "Independent Current Resonator"),
        "필수 테이블이 누락된 백업을 거부한 뒤 기존 데이터가 유지되어야 합니다.");

    var migrationFailureBackupPath = Path.Combine(root, "migration-failure.db");
    await using (var migrationFailureConnection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = migrationFailureBackupPath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = false
    }.ToString()))
    {
        await migrationFailureConnection.OpenAsync();
        await using var migrationFailureCommand = migrationFailureConnection.CreateCommand();
        migrationFailureCommand.CommandText = "CREATE TABLE SchemaMigrations (Version INTEGER PRIMARY KEY); CREATE TABLE GameResonators (Id INTEGER PRIMARY KEY); PRAGMA user_version = 1;";
        await migrationFailureCommand.ExecuteNonQueryAsync();
    }
    await ExpectThrows<Exception>(
        () => restoreService.RestoreAsync(migrationFailureBackupPath),
        "복원한 DB의 마이그레이션이 실패하면 전체 복원을 중단해야 합니다.");
    var afterRollback = await restoreResonators.GetAllAsync();
    Assert(afterRollback.Any(x => x.Name == "Independent Current Resonator") &&
        !afterRollback.Any(x => x.Name == "Temporary Target Only"),
        "마이그레이션 실패 후 원래 DB가 롤백되어야 합니다.");

    await RunPreMigrationBackupTestsAsync(root);

    Console.WriteLine("PASS: SQLite initialization, resonator/build/echo application use cases, persistence, confirmation, verification, validation, and foreign keys.");
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
}



static async Task RunPreMigrationBackupTestsAsync(string root)
{
    var directory = Path.Combine(root, "pre-migration-backup");
    Directory.CreateDirectory(directory);
    var databasePath = Path.Combine(directory, "wandering.db");
    var database = new DatabaseInitializer(databasePath);

    await database.InitializeAsync();
    Assert(database.LastPreMigrationBackupPath is null,
        "새 데이터베이스 생성 시 마이그레이션 전 백업을 만들지 않아야 합니다.");
    Assert(Directory.GetFiles(directory, "*-pre-migration-*.db").Length == 0,
        "새 데이터베이스 생성 시 마이그레이션 전 백업 파일이 없어야 합니다.");

    await ResetDatabaseToVersion4Async(database);
    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var marker = connection.CreateCommand();
        marker.CommandText =
            "INSERT INTO GameResonators (GameKey, Name, ElementKey, WeaponTypeKey, PortraitAssetKey, IsAvailable, UpdatedAt) " +
            "VALUES ('marker:pre-migration', 'Pre-Migration Marker', 'Glacio', 'Sword', NULL, 1, '2026-12-21T00:00:00Z');";
        await marker.ExecuteNonQueryAsync();
    }

    await database.InitializeAsync();
    var backupPath = database.LastPreMigrationBackupPath;
    Assert(!string.IsNullOrWhiteSpace(backupPath) && File.Exists(backupPath),
        "기존 스키마를 업그레이드하기 전에 자동 백업 파일을 생성해야 합니다.");
    Assert(Path.GetFileName(backupPath!).Contains("-pre-migration-v4-", StringComparison.Ordinal),
        "마이그레이션 전 백업 파일 이름에는 이전 스키마 버전이 포함되어야 합니다.");
    Assert(string.Equals(Path.GetDirectoryName(Path.GetFullPath(backupPath!)), Path.GetFullPath(directory), StringComparison.OrdinalIgnoreCase),
        "마이그레이션 전 백업은 데이터베이스와 같은 폴더에 생성되어야 합니다.");

    await using (var backupConnection = new SqliteConnection(new SqliteConnectionStringBuilder
    {
        DataSource = backupPath,
        Mode = SqliteOpenMode.ReadOnly,
        Pooling = false
    }.ToString()))
    {
        await backupConnection.OpenAsync();
        await using (var version = backupConnection.CreateCommand())
        {
            version.CommandText = "PRAGMA user_version;";
            Assert(Convert.ToInt32(await version.ExecuteScalarAsync()) == 4,
                "마이그레이션 전 백업은 업그레이드 이전 스키마 버전을 보존해야 합니다.");
        }
        await using (var marker = backupConnection.CreateCommand())
        {
            marker.CommandText = "SELECT COUNT(*) FROM GameResonators WHERE GameKey = 'marker:pre-migration';";
            Assert(Convert.ToInt32(await marker.ExecuteScalarAsync()) == 1,
                "마이그레이션 전 백업에 기존 사용자 데이터가 포함되어야 합니다.");
        }
        await using (var laterTables = backupConnection.CreateCommand())
        {
            laterTables.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('LegacyImportMappings', 'EchoLibrary', 'SimulationPlans');";
            Assert(Convert.ToInt32(await laterTables.ExecuteScalarAsync()) == 0,
                "마이그레이션 전 백업에는 이후 버전에서 추가되는 테이블이 없어야 합니다.");
        }
        await using (var integrity = backupConnection.CreateCommand())
        {
            integrity.CommandText = "PRAGMA integrity_check;";
            Assert(string.Equals(Convert.ToString(await integrity.ExecuteScalarAsync()), "ok", StringComparison.OrdinalIgnoreCase),
                "마이그레이션 전 백업은 SQLite 무결성 검사를 통과해야 합니다.");
        }
    }

    Assert(await ScalarIntAsync(database, "PRAGMA user_version;") == DatabaseInitializer.CurrentSchemaVersion,
        "마이그레이션 전 백업 후 대상 데이터베이스는 최신 스키마로 업그레이드되어야 합니다.");
    Assert(await ScalarIntAsync(database, "SELECT COUNT(*) FROM GameResonators WHERE GameKey = 'marker:pre-migration';") == 1,
        "업그레이드 후 기존 사용자 데이터가 보존되어야 합니다.");
    Assert(await ScalarIntAsync(database, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('LegacyImportMappings', 'EchoLibrary', 'SimulationPlans');") == 3,
        "업그레이드 후 이후 버전 테이블이 생성되어야 합니다.");

    var backupCountAfterUpgrade = Directory.GetFiles(directory, "*-pre-migration-*.db").Length;
    await database.InitializeAsync();
    Assert(database.LastPreMigrationBackupPath is null,
        "이미 최신 스키마인 데이터베이스를 다시 열면 마이그레이션 전 백업을 만들지 않아야 합니다.");
    Assert(Directory.GetFiles(directory, "*-pre-migration-*.db").Length == backupCountAfterUpgrade,
        "이미 최신 스키마인 데이터베이스를 다시 열면 백업 파일 수가 늘어나지 않아야 합니다.");

    var restoreService = new DatabaseRestoreService(database);
    await restoreService.RestoreAsync(backupPath!);
    Assert(await ScalarIntAsync(database, "PRAGMA user_version;") == DatabaseInitializer.CurrentSchemaVersion,
        "마이그레이션 전 백업을 복원하면 최신 스키마까지 다시 업그레이드되어야 합니다.");
    Assert(await ScalarIntAsync(database, "SELECT COUNT(*) FROM GameResonators WHERE GameKey = 'marker:pre-migration';") == 1,
        "마이그레이션 전 백업 복원 시 기존 사용자 데이터가 보존되어야 합니다.");
    Assert(await ScalarIntAsync(database, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'EchoLibrary';") == 1,
        "마이그레이션 전 백업 복원 후 최신 테이블이 생성되어야 합니다.");

    var failingDirectory = Path.Combine(root, "pre-migration-backup-failure");
    Directory.CreateDirectory(failingDirectory);
    var failingPath = Path.Combine(failingDirectory, "wandering.db");
    var failingDatabase = new DatabaseInitializer(failingPath);
    await failingDatabase.InitializeAsync();
    await ResetDatabaseToVersion4Async(failingDatabase);
    await using (var connection = failingDatabase.CreateConnection())
    {
        await connection.OpenAsync();
        await using var orphan = connection.CreateCommand();
        orphan.CommandText =
            "PRAGMA foreign_keys = OFF; " +
            "INSERT INTO ResonatorBuilds (ResonatorId, CapturedAt, CollectionMethod, Status, CreatedAt) " +
            "VALUES (999999, '2026-12-21T00:00:00Z', 'Manual', 'Draft', '2026-12-21T00:00:00Z');";
        await orphan.ExecuteNonQueryAsync();
    }
    await ExpectThrows<InvalidDataException>(
        () => failingDatabase.InitializeAsync(),
        "마이그레이션 전 백업이 무결성 검사를 통과하지 못하면 업그레이드를 중단해야 합니다.");
    Assert(failingDatabase.LastPreMigrationBackupPath is null,
        "백업 생성이 실패하면 마이그레이션 전 백업 경로를 성공으로 기록하지 않아야 합니다.");
    Assert(await ScalarIntAsync(failingDatabase, "PRAGMA user_version;") == 4,
        "백업 생성이 실패하면 데이터베이스 스키마 버전이 변경되지 않아야 합니다.");
    Assert(await ScalarIntAsync(failingDatabase, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('LegacyImportMappings', 'EchoLibrary', 'SimulationPlans');") == 0,
        "백업 생성이 실패하면 이후 마이그레이션이 적용되지 않아야 합니다.");
    Assert(Directory.GetFiles(failingDirectory, "*-pre-migration-*.db").Length == 0,
        "백업 검증 실패 시 불완전한 마이그레이션 전 백업 파일을 남기지 않아야 합니다.");

    Console.WriteLine("PASS: Automatic pre-migration SQLite backup and recovery.");
}

static async Task ResetDatabaseToVersion4Async(DatabaseInitializer database)
{
    await using var connection = database.CreateConnection();
    await connection.OpenAsync();
    await using var resetVersion = connection.CreateCommand();
    resetVersion.CommandText = ResetToVersion4Sql;
    await resetVersion.ExecuteNonQueryAsync();
}

static async Task CreateInvalidLegacyDatabaseAsync(string path)
{
    var builder = new SqliteConnectionStringBuilder { DataSource = path };
    await using var connection = new SqliteConnection(builder.ToString());
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE resonators (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
        CREATE TABLE stats (resonator_id INTEGER NOT NULL, key TEXT NOT NULL);
        """;
    await command.ExecuteNonQueryAsync();
}

static async Task<int> ScalarIntAsync(DatabaseInitializer database, string sql)
{
    await using var connection = database.CreateConnection();
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt32(await command.ExecuteScalarAsync());
}

static async Task CreateLegacyDatabaseAsync(string path)
{
    var builder = new SqliteConnectionStringBuilder { DataSource = path };
    await using var connection = new SqliteConnection(builder.ToString());
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE resonators (
            id INTEGER PRIMARY KEY,
            key TEXT NOT NULL UNIQUE,
            name TEXT NOT NULL,
            element TEXT,
            weapon_type TEXT,
            level INTEGER,
            ascension INTEGER,
            resonance_chain INTEGER,
            portrait_path TEXT,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            last_scanned_at TEXT,
            source TEXT NOT NULL DEFAULT 'ocr'
        );
        CREATE TABLE stats (
            resonator_id INTEGER NOT NULL REFERENCES resonators(id) ON DELETE CASCADE,
            key TEXT NOT NULL,
            label TEXT NOT NULL,
            numeric_value REAL,
            raw_value TEXT,
            unit TEXT NOT NULL DEFAULT '',
            confidence REAL NOT NULL DEFAULT 0,
            source TEXT NOT NULL DEFAULT 'ocr',
            PRIMARY KEY (resonator_id, key)
        );
        INSERT INTO resonators
            (id, key, name, element, weapon_type, level, ascension, resonance_chain,
             created_at, updated_at, last_scanned_at, source)
        VALUES
            (7, 'legacy-test-resonator', 'Legacy Test Resonator', 'Aero', 'Sword', 90, 6, 2,
             '2026-12-01T00:00:00.0000000Z', '2026-12-02T00:00:00.0000000Z',
             '2026-12-02T00:00:00.0000000Z', 'ocr'),
            (8, 'legacy-empty-name', '   ', NULL, NULL, NULL, NULL, NULL,
             '2026-12-01T00:00:00.0000000Z', '2026-12-02T00:00:00.0000000Z', NULL, 'ocr');
        INSERT INTO stats (resonator_id, key, label, numeric_value, raw_value, unit)
        VALUES
            (7, 'ATK', '공격력', 1500, '1500', ''),
            (7, 'CRIT_RATE', '치명타 확률', 65.5, '65.5', '%');
        """;
    await command.ExecuteNonQueryAsync();
}

static async Task RunAutoAssistScanTestsAsync()
{
    var screenA = new FrameSignature(2, 2, new byte[] { 10, 20, 30, 40 });
    var screenAStable = new FrameSignature(2, 2, new byte[] { 11, 19, 31, 39 });
    var screenB = new FrameSignature(2, 2, new byte[] { 200, 210, 220, 230 });

    CapturedFrame Frame(FrameSignature signature) =>
        new(new byte[] { 1, 2, 3 }, 1920, 1080, DateTimeOffset.UtcNow, signature);

    var capture = new SequenceScreenCapture(
        new ScreenCaptureResult(Frame(screenA), null),
        new ScreenCaptureResult(Frame(screenAStable), null),
        new ScreenCaptureResult(Frame(screenAStable), null),
        new ScreenCaptureResult(Frame(screenB), null),
        new ScreenCaptureResult(Frame(screenB), null));
    var ocr = new TestOcrProvider(new[] { new OcrTextBlock { Text = "공격력 100" } });
    var scanUseCases = new ScanUseCases(capture, ocr,
        new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
    var autoAssist = new AutoAssistScanUseCases(capture, scanUseCases);
    var session = new AutoAssistScanSession();

    var first = await autoAssist.PollAsync(session, ScanScreenType.ResonatorDetails, CancellationToken.None);
    var second = await autoAssist.PollAsync(session, ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(first.Decision == AutoAssistDecision.WaitingForStableScreen &&
        second.Decision == AutoAssistDecision.Processed &&
        second.Scan is { Success: true } &&
        ocr.RecognitionCount == 1,
        "화면이 한 번 안정되면 그 화면만 OCR하고 결과를 반환해야 합니다.");

    var third = await autoAssist.PollAsync(session, ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(third.Decision == AutoAssistDecision.AlreadyProcessed && ocr.RecognitionCount == 1,
        "이미 처리한 안정 화면은 다시 OCR하지 않아야 합니다.");

    var fourth = await autoAssist.PollAsync(session, ScanScreenType.ResonatorDetails, CancellationToken.None);
    var fifth = await autoAssist.PollAsync(session, ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(fourth.Decision == AutoAssistDecision.WaitingForStableScreen &&
        fifth.Decision == AutoAssistDecision.Processed &&
        ocr.RecognitionCount == 2,
        "화면이 바뀐 뒤 다시 안정되면 새 화면으로 한 번 더 OCR해야 합니다.");

    session.Reset();
    Assert(!session.HasProcessedScreen && session.RecentSampleCount == 0,
        "세션 초기화는 누적 상태를 비워야 합니다.");

    var failingCapture = new AutoAssistScanUseCases(
        new TestScreenCapture(new ScreenCaptureResult(null, "게임 창을 찾지 못했습니다.")),
        scanUseCases);
    var failed = await failingCapture.PollAsync(new AutoAssistScanSession(),
        ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(failed.Decision == AutoAssistDecision.CaptureFailed &&
        failed.Message.Contains("게임 창") && failed.Scan is null,
        "캡처 실패는 OCR 없이 안내 메시지로 반환해야 합니다.");

    var unsignedCapture = new AutoAssistScanUseCases(
        new TestScreenCapture(new ScreenCaptureResult(
            new CapturedFrame(new byte[] { 1 }, 10, 10, DateTimeOffset.UtcNow), null)),
        scanUseCases);
    var unsigned = await unsignedCapture.PollAsync(new AutoAssistScanSession(),
        ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(unsigned.Decision == AutoAssistDecision.CaptureFailed && unsigned.Scan is null,
        "프레임 서명이 없으면 변화 감지를 진행하지 않아야 합니다.");

    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();
    await ExpectThrows<OperationCanceledException>(
        () => autoAssist.PollAsync(new AutoAssistScanSession(), ScanScreenType.ResonatorDetails, cancellation.Token),
        "취소된 자동 보조 요청은 캡처를 시작하지 않아야 합니다.");

    Console.WriteLine("PASS: Auto-assist screen change detection and OCR gating.");
}

static async Task RunScanUseCaseTestsAsync()
{
    var frame = new CapturedFrame(new byte[] { 1, 2, 3 }, 1920, 1080, DateTimeOffset.UtcNow);
    var capture = new TestScreenCapture(new ScreenCaptureResult(frame, null));
    var ocr = new TestOcrProvider(new[]
    {
        new OcrTextBlock { Text = "공격력 1 500" },
        new OcrTextBlock { Text = "치명타 확률 65.5%" }
    });
    var useCases = new ScanUseCases(capture, ocr, new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
    var result = await useCases.ScanGameWindowAsync(ScanScreenType.ResonatorDetails, CancellationToken.None);

    Assert(result.Success && result.Frame == frame && result.Fields.Count == 2,
        "게임 화면 캡처부터 OCR 필드 후보 생성까지 이어져야 합니다.");
    Assert(result.Fields[0].StatKey == "ATK" && result.Fields[0].Candidate.ParsedValue == 1500 &&
        result.Fields[1].StatKey == "CRIT_RATE" && result.Fields[1].Candidate.ParsedValue == 65.5,
        "스캔 유스케이스는 OCR 후보를 도메인 스탯 키로 매핑해야 합니다.");

    var invalidFrames = new[]
    {
        new CapturedFrame(Array.Empty<byte>(), 1920, 1080, DateTimeOffset.UtcNow),
        new CapturedFrame(null!, 1920, 1080, DateTimeOffset.UtcNow),
        new CapturedFrame(new byte[] { 1, 2, 3 }, 0, 1080, DateTimeOffset.UtcNow),
        new CapturedFrame(new byte[] { 1, 2, 3 }, 1920, -1, DateTimeOffset.UtcNow)
    };
    foreach (var invalidFrame in invalidFrames)
    {
        var invalidFrameOcr = new TestOcrProvider(new[] { new OcrTextBlock { Text = "공격력 100" } });
        var invalidFrameUseCases = new ScanUseCases(capture, invalidFrameOcr,
            new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
        var invalidFrameResult = await invalidFrameUseCases.ScanImageAsync(
            ScanScreenType.ResonatorDetails, invalidFrame, CancellationToken.None);
        Assert(!invalidFrameResult.Success && invalidFrameResult.Frame == invalidFrame &&
            invalidFrameOcr.RecognitionCount == 0,
            "잘못된 캡처 프레임은 OCR 공급자를 호출하지 않고 실패 결과로 반환해야 합니다.");
    }

    using (var cancelledBeforeCapture = new CancellationTokenSource())
    {
        cancelledBeforeCapture.Cancel();
        var cancelledCapture = new TestScreenCapture(new ScreenCaptureResult(frame, null));
        var cancelledOcr = new TestOcrProvider(new[] { new OcrTextBlock { Text = "공격력 100" } });
        var cancelledUseCases = new ScanUseCases(cancelledCapture, cancelledOcr,
            new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
        await ExpectThrows<OperationCanceledException>(
            () => cancelledUseCases.ScanGameWindowAsync(ScanScreenType.ResonatorDetails, cancelledBeforeCapture.Token),
            "취소된 게임 화면 스캔은 캡처를 시작하지 않아야 합니다.");
        Assert(cancelledCapture.CaptureCount == 0 && cancelledOcr.RecognitionCount == 0,
            "캡처 전 취소는 캡처와 OCR 호출을 모두 차단해야 합니다.");
    }

    using (var cancelledBeforeOcr = new CancellationTokenSource())
    {
        cancelledBeforeOcr.Cancel();
        var cancelledOcr = new TestOcrProvider(new[] { new OcrTextBlock { Text = "공격력 100" } });
        var cancelledUseCases = new ScanUseCases(capture, cancelledOcr,
            new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
        await ExpectThrows<OperationCanceledException>(
            () => cancelledUseCases.ScanImageAsync(ScanScreenType.ResonatorDetails, frame, cancelledBeforeOcr.Token),
            "취소된 이미지 스캔은 OCR을 시작하지 않아야 합니다.");
        Assert(cancelledOcr.RecognitionCount == 0,
            "OCR 실행 전 취소는 OCR 공급자를 호출하면 안 됩니다.");
    }

    using (var cancelledDuringOcr = new CancellationTokenSource())
    {
        var cancellationIgnoringOcr = new TestOcrProvider(
            new[] { new OcrTextBlock { Text = "공격력 100" } },
            onRecognize: cancelledDuringOcr.Cancel,
            observeCancellation: false);
        var cancelledUseCases = new ScanUseCases(capture, cancellationIgnoringOcr,
            new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
        await ExpectThrows<OperationCanceledException>(
            () => cancelledUseCases.ScanImageAsync(ScanScreenType.ResonatorDetails, frame, cancelledDuringOcr.Token),
            "OCR 공급자가 정상 반환하더라도 실행 중 취소된 스캔은 파싱 전에 중단해야 합니다.");
        Assert(cancellationIgnoringOcr.RecognitionCount == 1,
            "실행 중 취소 테스트는 OCR 공급자 호출 이후 취소되어야 합니다.");
    }

    var parser = new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser();
    var malformedMetadata = parser.Parse(ScanScreenType.ResonatorDetails, new[]
    {
        new OcrTextBlock
        {
            Text = "공격력",
            Bounds = new TextBounds(10, 10, -5, 20),
            Confidence = 1.5
        },
        new OcrTextBlock
        {
            Text = "1500",
            Bounds = new TextBounds(120, 10, 30, 20),
            Confidence = double.NaN
        }
    });
    Assert(malformedMetadata.Count == 1 &&
        malformedMetadata[0].ParsedValue == 1500 &&
        malformedMetadata[0].Bounds is null &&
        malformedMetadata[0].Confidence is null,
        "잘못된 OCR 좌표와 신뢰도는 공간 매칭에 사용하거나 검토 후보에 보존하면 안 됩니다.");

    var malformedInlineMetadata = parser.Parse(ScanScreenType.ResonatorDetails, new[]
    {
        new OcrTextBlock
        {
            Text = "공격력 1600",
            Bounds = new TextBounds(int.MaxValue - 2, 10, 10, 20),
            Confidence = double.PositiveInfinity
        }
    });
    Assert(malformedInlineMetadata.Count == 1 &&
        malformedInlineMetadata[0].ParsedValue == 1600 &&
        malformedInlineMetadata[0].Bounds is null &&
        malformedInlineMetadata[0].Confidence is null,
        "한 블록 안에서 파싱한 OCR 후보에도 잘못된 메타데이터를 전달하면 안 됩니다.");

    var invalidCaptureProbe = new TestScreenCapture(new ScreenCaptureResult(frame, null));
    var invalidOcrProbe = new TestOcrProvider(new[] { new OcrTextBlock { Text = "공격력 100" } });
    var invalidUseCases = new ScanUseCases(
        invalidCaptureProbe,
        invalidOcrProbe,
        new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => invalidUseCases.ScanGameWindowAsync(ScanScreenType.Unknown, CancellationToken.None),
        "미확인 화면 유형은 게임 창 캡처 전에 거부되어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => invalidUseCases.ScanGameWindowAsync((ScanScreenType)999, CancellationToken.None),
        "정의되지 않은 화면 유형은 게임 창 캡처 전에 거부되어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => invalidUseCases.ScanImageAsync(ScanScreenType.Unknown, frame, CancellationToken.None),
        "미확인 화면 유형은 OCR 실행 전에 거부되어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => invalidUseCases.ScanImageAsync((ScanScreenType)999, frame, CancellationToken.None),
        "정의되지 않은 화면 유형은 OCR 실행 전에 거부되어야 합니다.");
    Assert(invalidCaptureProbe.CaptureCount == 0 && invalidOcrProbe.RecognitionCount == 0,
        "잘못된 화면 유형은 캡처와 OCR 엔진을 실행하면 안 됩니다.");

    var failedCapture = new ScanUseCases(
        new TestScreenCapture(new ScreenCaptureResult(null, "게임 창이 없습니다.")),
        ocr,
        new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
    var failedResult = await failedCapture.ScanGameWindowAsync(ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(!failedResult.Success && failedResult.FailureReason == "게임 창이 없습니다." && failedResult.Fields.Count == 0,
        "게임 창 캡처 실패는 OCR을 실행하지 않고 명확한 오류로 반환해야 합니다.");

    var unavailableOcr = new ScanUseCases(
        capture,
        new TestOcrProvider(Array.Empty<OcrTextBlock>(), isAvailable: false, unavailableReason: "tessdata missing"),
        new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser());
    var unavailableResult = await unavailableOcr.ScanGameWindowAsync(ScanScreenType.ResonatorDetails, CancellationToken.None);
    Assert(!unavailableResult.Success && unavailableResult.FailureReason == "tessdata missing",
        "OCR 엔진을 사용할 수 없으면 사용자에게 원인을 전달해야 합니다.");

    Console.WriteLine("PASS: Scan capture and OCR application use cases.");
}

static async Task RunEchoOptimizationApplyTestsAsync(
    DatabaseInitializer database,
    BuildRepository builds,
    EchoRepository echoRepository,
    EchoUseCases echoUseCases,
    EchoLibraryUseCases echoLibrary,
    long resonatorId,
    long confirmedBuildId,
    long needsReviewBuildId)
{
    var cost1Id = await echoLibrary.AddAsync("Apply Echo Cost 1", 1, "apply-set-a", 18,
        new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
        new[]
        {
            new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 5, Unit = "%", DisplayOrder = 0 },
            new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 8, Unit = "%", DisplayOrder = 1 }
        });
    var cost4Id = await echoLibrary.AddAsync("Apply Echo Cost 4", 4, "apply-set-b", 25,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
        new[]
        {
            new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 7, Unit = "%", DisplayOrder = 0 },
            new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 10, Unit = "%", DisplayOrder = 1 }
        });
    var cost3LowId = await echoLibrary.AddAsync("Apply Echo Cost 3 Low", 3, "apply-set-a", 20,
        new EchoStatInput { StatKey = "ATK_PERCENT", NumericValue = 30, Unit = "%" },
        new[]
        {
            new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 12, Unit = "%", DisplayOrder = 0 },
            new EchoStatInput { StatKey = "HP", NumericValue = 200, DisplayOrder = 1 }
        });
    var cost3HighId = await echoLibrary.AddAsync("Apply Echo Cost 3 High", 3, "apply-set-a", 20,
        new EchoStatInput { StatKey = "HP_PERCENT", NumericValue = 30, Unit = "%" },
        new[] { new EchoStatInput { StatKey = "DEF", NumericValue = 50 } });
    var noCostId = await echoLibrary.AddAsync("Apply Echo No Cost", null, "apply-set-c", 0,
        new EchoStatInput { StatKey = "ATK", NumericValue = 10 });
    Assert(cost3LowId < cost3HighId,
        "테스트 픽스처의 동코스트 에코는 먼저 추가한 항목의 보관함 ID가 더 작아야 합니다.");

    var draftBuildId = await builds.CreateDraftAsync(resonatorId, gameVersion: "3.3", level: 90);
    for (var slot = 1; slot <= 5; slot++)
    {
        await echoUseCases.SaveSlotAsync(draftBuildId, slot, $"Old Echo {slot}", 1, "old-set", 10,
            new EchoStatInput { StatKey = "ATK", NumericValue = slot * 10 },
            new[] { new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = slot, Unit = "%" } });
    }
    var otherBuildId = await builds.CreateDraftAsync(resonatorId, gameVersion: "3.3");
    await echoUseCases.SaveSlotAsync(otherBuildId, 1, "Other Build Echo", 4, "other-set", 25,
        new EchoStatInput { StatKey = "ATK", NumericValue = 999 });

    var oldSlots = await echoUseCases.GetSlotsAsync(draftBuildId);
    Assert(oldSlots.Count == 5, "초기 에코 슬롯 5개가 준비되어야 합니다.");
    var oldEchoIds = oldSlots.Select(slot => slot.Id).ToArray();
    var libraryCountBefore = (await echoLibrary.GetAllAsync()).Count;

    await echoLibrary.ApplyOptimizationToBuildAsync(
        draftBuildId, new[] { cost3HighId, cost1Id, cost4Id, cost3LowId });
    var appliedSlots = await echoUseCases.GetSlotsAsync(draftBuildId);
    Assert(appliedSlots.Count == 4 &&
        appliedSlots.Select(slot => slot.SlotIndex).SequenceEqual(new[] { 1, 2, 3, 4 }) &&
        appliedSlots.Select(slot => slot.NameRaw).SequenceEqual(new[]
        {
            "Apply Echo Cost 4", "Apply Echo Cost 3 Low", "Apply Echo Cost 3 High", "Apply Echo Cost 1"
        }),
        "추천 조합 적용은 기존 슬롯을 모두 교체하고 코스트 높은 순서, 같은 코스트는 보관함 ID순으로 1번부터 배치해야 합니다.");
    Assert(appliedSlots.All(slot => slot.Source == "Manual" && !slot.IsVerified),
        "추천 조합으로 복사된 에코는 수동 출처의 미검증 상태여야 합니다.");
    var firstApplied = appliedSlots[0];
    Assert(firstApplied.Cost == 4 && firstApplied.SetKey == "apply-set-b" && firstApplied.Level == 25 &&
        firstApplied.MainStat is { StatKey: "CRIT_DMG", NumericValue: 44, Unit: "%" } &&
        firstApplied.SubStats.Select(stat => (stat.StatKey, stat.NumericValue)).SequenceEqual(
            new (string, double?)[] { ("CRIT_RATE", 7), ("ATK_PERCENT", 10) }),
        "추천 에코의 세트, 레벨, 주옵션과 부옵션이 슬롯에 복사되어야 합니다.");
    Assert(appliedSlots.All(slot => !oldEchoIds.Contains(slot.Id)),
        "추천 조합 적용 시 기존 슬롯 에코는 새 스냅샷으로 교체되어야 합니다.");
    var oldStatsCount = await ScalarIntAsync(database,
        $"SELECT COUNT(*) FROM EchoStats WHERE EchoId IN ({string.Join(",", oldEchoIds)});");
    Assert(oldStatsCount == 0,
        "기존 슬롯을 교체하면 이전 에코의 스탯도 함께 제거되어야 합니다.");
    var appliedStatsCount = await ScalarIntAsync(database,
        $"SELECT COUNT(*) FROM EchoStats WHERE EchoId IN ({string.Join(",", appliedSlots.Select(slot => slot.Id))});");
    Assert(appliedStatsCount == 11,
        "추천 조합으로 복사된 모든 에코의 주옵션과 부옵션이 저장되어야 합니다.");

    var libraryAfter = await echoLibrary.GetAllAsync();
    var unchangedLibraryEcho = libraryAfter.Single(x => x.Id == cost4Id);
    Assert(libraryAfter.Count == libraryCountBefore &&
        unchangedLibraryEcho.NameRaw == "Apply Echo Cost 4" &&
        unchangedLibraryEcho.MainStat.NumericValue == 44 &&
        unchangedLibraryEcho.SubStats.Count == 2,
        "추천 조합 적용은 보관함 항목을 변경하거나 삭제하면 안 됩니다.");
    var otherSlots = await echoUseCases.GetSlotsAsync(otherBuildId);
    Assert(otherSlots.Count == 1 && otherSlots[0].NameRaw == "Other Build Echo",
        "다른 빌드의 에코 슬롯은 추천 조합 적용의 영향을 받지 않아야 합니다.");

    await echoLibrary.ApplyOptimizationToBuildAsync(needsReviewBuildId, new[] { cost1Id });
    var needsReviewSlots = await echoUseCases.GetSlotsAsync(needsReviewBuildId);
    Assert(needsReviewSlots.Count == 1 && needsReviewSlots[0].SlotIndex == 1 &&
        needsReviewSlots[0].NameRaw == "Apply Echo Cost 1",
        "NeedsReview 빌드에도 추천 조합을 적용할 수 있어야 합니다.");

    await ExpectThrows<InvalidOperationException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { cost4Id, long.MaxValue }),
        "보관함에 없는 에코 ID가 포함되면 적용을 거부해야 합니다.");
    var removedLibraryId = await echoLibrary.AddAsync("Apply Removed Echo", 2, "apply-set-c", 10,
        new EchoStatInput { StatKey = "ATK", NumericValue = 5 });
    await echoLibrary.DeleteAsync(removedLibraryId);
    await ExpectThrows<InvalidOperationException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { cost4Id, removedLibraryId }),
        "적용 직전에 삭제된 보관함 에코가 있으면 다시 최적화하도록 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { noCostId }),
        "코스트가 확인되지 않은 보관함 에코는 빌드에 적용할 수 없어야 합니다.");
    var afterFailedApplies = await echoUseCases.GetSlotsAsync(draftBuildId);
    Assert(afterFailedApplies.Select(slot => (slot.Id, slot.SlotIndex, slot.NameRaw))
            .SequenceEqual(appliedSlots.Select(slot => (slot.Id, slot.SlotIndex, slot.NameRaw))),
        "적용에 실패하면 기존 슬롯 구성이 그대로 보존되어야 합니다.");

    await ExpectThrows<ArgumentNullException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, null!),
        "적용할 에코 ID 목록이 null이면 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, Array.Empty<long>()),
        "적용할 에코가 없으면 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId,
            Enumerable.Range(0, 6).Select(index => cost1Id + index).ToArray()),
        "5개를 초과한 추천 에코는 적용할 수 없어야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { cost4Id, cost4Id }),
        "중복된 추천 에코 ID는 적용할 수 없어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { cost4Id, 0L }),
        "양수가 아닌 추천 에코 ID는 적용할 수 없어야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(0, new[] { cost4Id }),
        "잘못된 빌드 ID에는 추천 조합을 적용할 수 없어야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(long.MaxValue, new[] { cost4Id }),
        "존재하지 않는 빌드에는 추천 조합을 적용할 수 없어야 합니다.");
    using (var cancelled = new System.Threading.CancellationTokenSource())
    {
        cancelled.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { cost4Id }, cancelled.Token),
            "이미 취소된 추천 조합 적용 요청은 중단되어야 합니다.");
    }
    var afterInvalidRequests = await echoUseCases.GetSlotsAsync(draftBuildId);
    Assert(afterInvalidRequests.Select(slot => (slot.Id, slot.SlotIndex, slot.NameRaw))
            .SequenceEqual(appliedSlots.Select(slot => (slot.Id, slot.SlotIndex, slot.NameRaw))),
        "잘못되거나 취소된 적용 요청은 슬롯을 변경하면 안 됩니다.");

    await ExpectThrows<InvalidOperationException>(
        () => echoLibrary.ApplyOptimizationToBuildAsync(confirmedBuildId, new[] { cost4Id, cost1Id }),
        "확정된 빌드에는 추천 조합을 적용할 수 없어야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => echoRepository.ReplaceSlotsAsync(confirmedBuildId, new[]
        {
            new EchoSlotInput
            {
                SlotIndex = 1, NameRaw = "Blocked Replace", Cost = 4, Level = 25,
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 1 }
            }
        }),
        "Repository도 확정된 빌드의 에코 일괄 교체를 거부해야 합니다.");
    var confirmedSlots = await echoUseCases.GetSlotsAsync(confirmedBuildId);
    Assert(confirmedSlots.Count == 1 && confirmedSlots[0].NameRaw == "Another Echo" &&
        confirmedSlots[0].MainStat?.StatKey == "ATK_PERCENT",
        "확정된 빌드는 추천 조합 적용 시도 후에도 원래 스냅샷을 유지해야 합니다.");

    var rollbackSafeId = await echoLibrary.AddAsync("Rollback Safe Echo", 4, "atomic-set", 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 70 });
    var atomicBoomId = await echoLibrary.AddAsync("Atomic Boom Echo", 1, "atomic-set", 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 30 });
    var rollbackBefore = await echoUseCases.GetSlotsAsync(draftBuildId);
    var rollbackBeforeStats = await ScalarIntAsync(database,
        $"SELECT COUNT(*) FROM EchoStats WHERE EchoId IN ({string.Join(",", rollbackBefore.Select(slot => slot.Id))});");
    await using (var triggerConnection = database.CreateConnection())
    {
        await triggerConnection.OpenAsync();
        await using var createTrigger = triggerConnection.CreateCommand();
        createTrigger.CommandText = """
            CREATE TRIGGER FailEchoOptimizationApply
            BEFORE INSERT ON Echoes
            WHEN NEW.NameRaw = 'Atomic Boom Echo'
            BEGIN
                SELECT RAISE(ABORT, 'Simulated echo optimization apply failure');
            END;
            """;
        await createTrigger.ExecuteNonQueryAsync();
    }
    try
    {
        await ExpectThrows<SqliteException>(
            () => echoLibrary.ApplyOptimizationToBuildAsync(draftBuildId, new[] { cost1Id, rollbackSafeId, atomicBoomId }),
            "적용 도중 DB 오류가 발생하면 예외가 전달되어야 합니다.");
    }
    finally
    {
        await using var triggerConnection = database.CreateConnection();
        await triggerConnection.OpenAsync();
        await using var dropTrigger = triggerConnection.CreateCommand();
        dropTrigger.CommandText = "DROP TRIGGER FailEchoOptimizationApply;";
        await dropTrigger.ExecuteNonQueryAsync();
    }
    var rollbackAfter = await echoUseCases.GetSlotsAsync(draftBuildId);
    Assert(rollbackAfter.Select(slot => (slot.Id, slot.SlotIndex, slot.NameRaw))
            .SequenceEqual(rollbackBefore.Select(slot => (slot.Id, slot.SlotIndex, slot.NameRaw))),
        "추천 조합 적용 도중 실패하면 기존 에코 슬롯과 ID가 모두 롤백되어야 합니다.");
    var rollbackAfterStats = await ScalarIntAsync(database,
        $"SELECT COUNT(*) FROM EchoStats WHERE EchoId IN ({string.Join(",", rollbackBefore.Select(slot => slot.Id))});");
    Assert(rollbackAfterStats == rollbackBeforeStats &&
        await ScalarIntAsync(database,
            "SELECT COUNT(*) FROM Echoes WHERE NameRaw IN ('Atomic Boom Echo', 'Rollback Safe Echo');") == 0,
        "추천 조합 적용이 롤백되면 새로 삽입된 에코와 스탯이 남지 않아야 합니다.");

    EchoSlotInput MakeSlot(int slotIndex, string name = "Direct Replace Echo") => new()
    {
        SlotIndex = slotIndex,
        NameRaw = name,
        Cost = 2,
        SetKey = "direct-set",
        Level = 15,
        MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 25 },
        SubStats = new List<EchoStatInput>
        {
            new() { StatKey = "CRIT_RATE", NumericValue = 3, Unit = "%", DisplayOrder = 0 }
        }
    };

    var directBuildId = await builds.CreateDraftAsync(resonatorId, gameVersion: "3.3");
    await echoUseCases.SaveSlotAsync(directBuildId, 1, "Direct Old Echo", 4, "old-set", 25,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 });

    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoUseCases.ReplaceSlotsAsync(0, new[] { MakeSlot(1) }),
        "Application 유스케이스는 잘못된 빌드 ID의 일괄 교체를 거부해야 합니다.");
    await ExpectThrows<ArgumentNullException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId, null!),
        "Application 유스케이스는 null 슬롯 목록을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId, Array.Empty<EchoSlotInput>()),
        "Application 유스케이스는 빈 슬롯 목록을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId,
            Enumerable.Range(1, 6).Select(index => MakeSlot(index)).ToArray()),
        "Application 유스케이스는 5개를 초과한 슬롯 목록을 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId, new EchoSlotInput[] { null! }),
        "Application 유스케이스는 null 슬롯 항목을 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId, new[] { MakeSlot(1), MakeSlot(1) }),
        "Application 유스케이스는 중복된 슬롯 번호를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId, new[] { MakeSlot(6) }),
        "Application 유스케이스는 1~5 범위를 벗어난 슬롯 번호를 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoUseCases.ReplaceSlotsAsync(directBuildId, new[]
        {
            new EchoSlotInput
            {
                SlotIndex = 1, NameRaw = "Use Case Duplicate Substat", Cost = 2, Level = 10,
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 5 },
                SubStats = new List<EchoStatInput>
                {
                    new() { StatKey = "CRIT_RATE", NumericValue = 5 },
                    new() { StatKey = "crit_rate", NumericValue = 6 }
                }
            }
        }),
        "Application 유스케이스는 중복 부옵션 키가 있는 슬롯을 거부해야 합니다.");

    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoRepository.ReplaceSlotsAsync(0, new[] { MakeSlot(1) }),
        "Repository는 잘못된 빌드 ID의 일괄 교체를 거부해야 합니다.");
    await ExpectThrows<ArgumentNullException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, null!),
        "Repository는 null 슬롯 목록을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, Array.Empty<EchoSlotInput>()),
        "Repository는 빈 슬롯 목록을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId,
            Enumerable.Range(1, 6).Select(index => MakeSlot(index)).ToArray()),
        "Repository는 5개를 초과한 슬롯 목록을 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, new EchoSlotInput[] { null! }),
        "Repository는 null 슬롯 항목을 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, new[] { MakeSlot(1), MakeSlot(1) }),
        "Repository는 중복된 슬롯 번호를 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, new[] { MakeSlot(6) }),
        "Repository는 1~5 범위를 벗어난 슬롯 번호를 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, new[] { MakeSlot(1, " ") }),
        "Repository는 공백 에코 이름을 거부해야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => echoRepository.ReplaceSlotsAsync(directBuildId, new[]
        {
            new EchoSlotInput
            {
                SlotIndex = 1, NameRaw = "Direct Duplicate Stat", Cost = 2, Level = 10,
                MainStat = new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 5 },
                SubStats = new List<EchoStatInput> { new() { StatKey = " crit_rate ", NumericValue = 6 } }
            }
        }),
        "Repository는 주옵션/부옵션 중복 키가 있는 슬롯을 거부해야 합니다.");
    var directAfterInvalid = await echoUseCases.GetSlotsAsync(directBuildId);
    Assert(directAfterInvalid.Count == 1 && directAfterInvalid[0].NameRaw == "Direct Old Echo",
        "잘못된 일괄 교체 입력은 기존 슬롯을 변경하면 안 됩니다.");

    await echoRepository.ReplaceSlotsAsync(directBuildId, new[] { MakeSlot(2), MakeSlot(5, "Direct Slot 5") });
    var directReplaced = await echoUseCases.GetSlotsAsync(directBuildId);
    Assert(directReplaced.Count == 2 &&
        directReplaced.Select(slot => slot.SlotIndex).SequenceEqual(new[] { 2, 5 }) &&
        directReplaced[0].NameRaw == "Direct Replace Echo" &&
        directReplaced[0].MainStat?.StatKey == "ATK" &&
        directReplaced[0].SubStats.Single().StatKey == "CRIT_RATE" &&
        directReplaced[1].NameRaw == "Direct Slot 5",
        "Repository 일괄 교체는 기존 슬롯을 모두 지우고 지정한 슬롯에 에코와 옵션을 저장해야 합니다.");

    Console.WriteLine("PASS: Echo build optimization apply (transactional slots, validation and snapshot safety).");
}

static async Task RunScanPersistenceTestsAsync(DatabaseInitializer database, long resonatorId)
{
    var repository = new ScanSessionRepository(database);
    var useCases = new ScanReviewUseCases(repository);
    var fields = new[]
    {
        new ScanFieldResult(new ScanFieldCandidate
        {
            FieldKey = "공격력", RawValue = "1500", ParsedValue = 1500, Unit = "", Confidence = 0.92
        }, "ATK"),
        new ScanFieldResult(new ScanFieldCandidate
        {
            FieldKey = "치명타 확률", RawValue = "오인식", ParsedValue = null, Unit = "%",
            ValidationMessages = new[] { "숫자로 변환할 수 없습니다." }
        }, "CRIT_RATE"),
        new ScanFieldResult(new ScanFieldCandidate
        {
            FieldKey = "방어력", RawValue = "900", ParsedValue = 900, Unit = "", Confidence = null
        }, "DEF"),
        new ScanFieldResult(new ScanFieldCandidate
        {
            FieldKey = "추가 스탯", RawValue = "10%", ParsedValue = 10, Unit = "%"
        }, "EXTRA"),
        new ScanFieldResult(new ScanFieldCandidate
        {
            FieldKey = "공격력", RawValue = "1500", ParsedValue = 1500, Unit = ""
        }, "ATK"),
        new ScanFieldResult(new ScanFieldCandidate
        {
            FieldKey = "공격력", RawValue = "15%", ParsedValue = 15, Unit = "%"
        }, "ATK_PCT")
    };
    var result = new ScanResult(true, null, null, Array.Empty<OcrTextBlock>(), fields);
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.SaveAsync(resonatorId, ScanScreenType.Unknown, result),
        "미확인 화면 유형은 스캔 세션 대상에 매핑하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.SaveAsync(resonatorId, (ScanScreenType)999, result),
        "정의되지 않은 화면 유형은 스캔 세션 대상에 매핑하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.AcceptAsync(0),
        "필드 승인 작업은 양수 ID만 허용해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.CorrectAsync(0, "공격력", "1"),
        "필드 수정 작업은 양수 ID만 허용해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.RejectAsync(0),
        "필드 거부 작업은 양수 ID만 허용해야 합니다.");
    var sessionId = await useCases.SaveAsync(resonatorId, ScanScreenType.ResonatorDetails, result);
    var history = await useCases.GetRecentAsync();
    var session = history.Single(x => x.Id == sessionId);
    Assert(session.Status == "Completed" && session.FieldCount == 6 && session.PendingCount == 6,
        "스캔 세션과 모든 OCR 필드는 Pending 상태로 함께 저장되어야 합니다.");

    var stored = await useCases.GetFieldsAsync(sessionId);
    Assert(stored.Count == 6 && stored[0].ParsedValue == 1500 &&
        stored.Single(x => x.FieldKey == "치명타 확률").ParsedValue is null &&
        stored.Single(x => x.FieldKey == "치명타 확률").Unit == "%",
        "OCR 원문, 정규화 값 및 신뢰도 누락 상태가 데이터베이스에 보존되어야 합니다.");

    await ExpectThrows<InvalidOperationException>(() => useCases.AcceptAsync(stored[1].Id),
        "숫자 파싱에 실패한 필드는 바로 승인할 수 없어야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => repository.ReviewFieldAsync(stored[0].Id, "Accepted", correctedEntityKey: "ATK_PCT"),
        "승인 작업에는 수정 스탯 키를 지정할 수 없어야 합니다.");
    await useCases.AcceptAsync(stored[0].Id);
    await useCases.CorrectAsync(stored[1].Id, stored[1].FieldKey, " 65.5％ ");
    await useCases.RejectAsync(stored[2].Id);
    await useCases.CorrectAsync(stored[3].Id, stored[3].FieldKey, "10");
    await useCases.CorrectAsync(stored[4].Id, stored[4].FieldKey, "15%");
    await useCases.CorrectAsync(stored[5].Id, stored[5].FieldKey, "1500");

    var reviewed = await useCases.GetFieldsAsync(sessionId);
    Assert(reviewed.Single(x => x.Id == stored[0].Id).ReviewStatus == "Accepted" &&
        reviewed.Single(x => x.Id == stored[1].Id).ReviewStatus == "Corrected" &&
        reviewed.Single(x => x.Id == stored[1].Id).ParsedValue == 65.5 &&
        reviewed.Single(x => x.Id == stored[1].Id).RawValue == "65.5％" &&
        reviewed.Single(x => x.Id == stored[1].Id).Unit == "%" &&
        reviewed.Single(x => x.Id == stored[2].Id).ReviewStatus == "Rejected" &&
        reviewed.Single(x => x.Id == stored[3].Id).RawValue == "10" &&
        reviewed.Single(x => x.Id == stored[3].Id).Unit is null or "" &&
        reviewed.Single(x => x.Id == stored[3].Id).EntityKey is null &&
        reviewed.Single(x => x.Id == stored[4].Id).EntityKey == "ATK_PCT" &&
        reviewed.Single(x => x.Id == stored[4].Id).Unit == "%" &&
        reviewed.Single(x => x.Id == stored[5].Id).EntityKey == "ATK" &&
        reviewed.Single(x => x.Id == stored[5].Id).Unit is null or "",
        "필드 수정 시 원문·숫자·단위와 단위에 따른 스탯 키가 함께 갱신되어야 합니다.");

    await ExpectThrows<InvalidOperationException>(() => useCases.RejectAsync(stored[2].Id),
        "이미 검토한 필드는 다시 검토 처리할 수 없어야 합니다.");
    await ExpectThrows<ArgumentException>(() => useCases.CorrectAsync(stored[1].Id, stored[1].FieldKey, "not-a-number"),
        "수정 값이 숫자가 아니면 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(() => useCases.CorrectAsync(stored[2].Id, stored[2].FieldKey, "1,234"),
        "소수점과 천 단위 구분이 모호한 수정 값은 추측해서 저장하면 안 됩니다.");
    var refreshed = (await useCases.GetRecentAsync()).Single(x => x.Id == sessionId);
    Assert(refreshed.PendingCount == 0, "모든 필드 검토가 끝나면 대기 필드 수가 0이어야 합니다.");
    Console.WriteLine("PASS: Scan session persistence and field review.");
}


static async Task RunEchoScanImportTestsAsync(DatabaseInitializer database, EchoLibraryUseCases echoLibrary)
{
    var scanRepository = new ScanSessionRepository(database);
    var review = new ScanReviewUseCases(scanRepository);
    var fields = new[]
    {
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "방어력", RawValue = "41.8%", ParsedValue = 41.8, Unit = "%" }, "DEF_PCT"),
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "공격력", RawValue = "150", ParsedValue = 150 }, "ATK"),
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "크리티컬 피해", RawValue = "12.6%", ParsedValue = 12.6, Unit = "%" }, "CRIT_DMG"),
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "HP", RawValue = "8.6%", ParsedValue = 8.6, Unit = "%" }, "HP_PCT"),
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "방어력 중복", RawValue = "9.0%", ParsedValue = 9.0, Unit = "%" }, "DEF_PCT"),
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "공격력 중복", RawValue = "7.9%", ParsedValue = 7.9, Unit = "%" }, "ATK"),
        new ScanFieldResult(new ScanFieldCandidate { FieldKey = "미확인 옵션", RawValue = "10", ParsedValue = 10 }, "ATK")
    };
    var sessionId = await review.SaveAsync(null, ScanScreenType.EchoDetails,
        new ScanResult(true, null, null, Array.Empty<OcrTextBlock>(), fields));
    var saved = await review.GetFieldsAsync(sessionId);
    await review.AcceptAsync(saved.Single(x => x.FieldKey == "방어력").Id);
    await review.AcceptAsync(saved.Single(x => x.FieldKey == "공격력").Id);
    await review.CorrectAsync(saved.Single(x => x.FieldKey == "크리티컬 피해").Id, "크리티컬 피해", "13.2%");
    await review.RejectAsync(saved.Single(x => x.FieldKey == "HP").Id);
    await review.AcceptAsync(saved.Single(x => x.FieldKey == "방어력 중복").Id);
    await review.AcceptAsync(saved.Single(x => x.FieldKey == "공격력 중복").Id);
    await review.AcceptAsync(saved.Single(x => x.FieldKey == "미확인 옵션").Id);

    var importer = new EchoScanImportUseCases(scanRepository, echoLibrary);
    var mainId = saved.Single(x => x.FieldKey == "방어력").Id;
    var subIds = new[]
    {
        saved.Single(x => x.FieldKey == "공격력").Id,
        saved.Single(x => x.FieldKey == "크리티컬 피해").Id
    };
    var before = (await echoLibrary.GetAllAsync()).Count;
    var importedId = await importer.ImportReviewedAsync(
        sessionId, "Reviewed OCR Echo", 4, "Test Set", 25, mainId, subIds);
    var imported = (await echoLibrary.GetAllAsync()).Single(x => x.Id == importedId);
    Assert((await echoLibrary.GetAllAsync()).Count == before + 1 &&
        imported.NameRaw == "Reviewed OCR Echo" &&
        imported.MainStat.StatKey == "DEF_PCT" &&
        imported.MainStat.NumericValue == 41.8 &&
        imported.SubStats.Count == 2 &&
        imported.SubStats.Any(x => x.StatKey == "ATK" && x.NumericValue == 150) &&
        imported.SubStats.Any(x => x.StatKey == "CRIT_DMG" && x.NumericValue == 13.2 && x.RawValue == "13.2%"),
        "에코 OCR 가져오기는 승인/수정된 필드만 사용자 지정 주옵션·부옵션으로 저장해야 합니다.");

    await ExpectThrows<InvalidOperationException>(
        () => importer.ImportReviewedAsync(sessionId, "Pending Echo", 4, null, 25,
            saved.Single(x => x.FieldKey == "HP").Id, Array.Empty<long>()),
        "거부된 필드는 에코 OCR 가져오기에 사용할 수 없어야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => importer.ImportReviewedAsync(sessionId, "Duplicate Echo", 4, null, 25,
            mainId, new[] { mainId }),
        "주옵션 필드를 부옵션에 중복 지정하면 안 됩니다.");
    var duplicateMainId = saved.Single(x => x.FieldKey == "방어력 중복").Id;
    var duplicateSubId = saved.Single(x => x.FieldKey == "공격력 중복").Id;
    await ExpectThrows<InvalidOperationException>(
        () => importer.ImportReviewedAsync(sessionId, "Unknown Stat Echo", 4, null, 25,
            saved.Single(x => x.FieldKey == "미확인 옵션").Id, Array.Empty<long>()),
        "검토 승인된 필드라도 알 수 없는 라벨은 에코 스탯으로 가져오면 안 됩니다.");
    await ExpectThrows<InvalidOperationException>(
        () => importer.ImportReviewedAsync(sessionId, "Duplicate Main Stat Echo", 4, null, 25,
            mainId, new[] { duplicateMainId }),
        "주옵션과 부옵션에 같은 스탯 키를 지정하면 안 됩니다.");
    await ExpectThrows<InvalidOperationException>(
        () => importer.ImportReviewedAsync(sessionId, "Duplicate Sub Stat Echo", 4, null, 25,
            mainId, new[] { subIds[0], duplicateSubId }),
        "서로 다른 OCR 필드라도 같은 부옵션 키를 중복 지정하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => importer.ImportReviewedAsync(sessionId, "", 4, null, 25, mainId, subIds),
        "에코 OCR 가져오기는 빈 이름을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => importer.ImportReviewedAsync(sessionId, "Invalid Level Echo", 4, null, -1, mainId, subIds),
        "에코 OCR 가져오기는 음수 레벨을 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => importer.ImportReviewedAsync(sessionId, "Invalid Cost Echo", 5, null, 25,
            mainId, subIds),
        "에코 OCR 가져오기는 유효하지 않은 코스트를 거부해야 합니다.");

    var beforeFailedImport = (await echoLibrary.GetAllAsync()).Count;
    await using (var triggerConnection = database.CreateConnection())
    {
        await triggerConnection.OpenAsync();
        await using var createTrigger = triggerConnection.CreateCommand();
        createTrigger.CommandText = """
            CREATE TRIGGER FailReviewedEchoImport
            BEFORE INSERT ON EchoLibraryStats
            WHEN NEW.StatKey = 'CRIT_DMG'
            BEGIN
                SELECT RAISE(ABORT, 'Simulated reviewed Echo import failure');
            END;
            """;
        await createTrigger.ExecuteNonQueryAsync();
    }

    try
    {
        await ExpectThrows<SqliteException>(
            () => importer.ImportReviewedAsync(sessionId, "Rollback Reviewed Echo", 4, null, 25,
                mainId, subIds),
            "에코 옵션 저장 중 DB 오류가 발생하면 가져오기가 실패해야 합니다.");
        var afterFailedImport = await echoLibrary.GetAllAsync();
        Assert(afterFailedImport.Count == beforeFailedImport &&
            afterFailedImport.All(x => x.NameRaw != "Rollback Reviewed Echo"),
            "에코 OCR 가져오기 도중 DB 오류가 발생하면 에코와 옵션이 모두 롤백되어야 합니다.");
    }
    finally
    {
        await using var triggerConnection = database.CreateConnection();
        await triggerConnection.OpenAsync();
        await using var dropTrigger = triggerConnection.CreateCommand();
        dropTrigger.CommandText = "DROP TRIGGER IF EXISTS FailReviewedEchoImport;";
        await dropTrigger.ExecuteNonQueryAsync();
    }

    Console.WriteLine("PASS: Reviewed Echo scan import into the un-equipped library, duplicate-stat validation, and transaction rollback.");
}

static void RunEchoStatCatalogTests()
{
    var candidates = EchoStatCatalogRules.SubstatCandidates;
    Assert(candidates.Count == 20, "OCR 라벨 카탈로그는 확인된 20개 스탯 정의를 포함해야 합니다.");
    Assert(candidates.Select(item => item.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() == candidates.Count,
        "카탈로그 스탯 키는 중복되면 안 됩니다.");
    Assert(candidates.All(item => !string.IsNullOrWhiteSpace(item.DisplayName)),
        "카탈로그 표시 이름은 비어 있으면 안 됩니다.");
    Assert(EchoStatCatalogRules.CatalogVersion == "ocr-label-catalog-v1",
        "스탯 카탈로그 버전이 고정되어야 합니다.");

    var knownKeys = OcrStatLabelRules.KnownStatKeys;
    Assert(knownKeys.Count == candidates.Count &&
           candidates.Select(item => item.Key).OrderBy(key => key, StringComparer.Ordinal)
               .SequenceEqual(knownKeys.OrderBy(key => key, StringComparer.Ordinal)),
        "카탈로그 스탯 키 집합은 OCR 라벨 매핑으로 생성되는 키 집합과 일치해야 합니다.");

    Assert(EchoStatCatalogRules.Format("ATK_PCT") == "공격력 백분율", "ATK_PCT 표시 이름");
    Assert(EchoStatCatalogRules.Format("HEALING_BONUS") == "치유 효과 보너스", "치유 보너스 표시 이름");
    Assert(EchoStatCatalogRules.Format("HEAL_BONUS") == "치유 효과 보너스", "기존 치유 보너스 별칭 표시 이름");
    Assert(EchoStatCatalogRules.Format("BASIC_ATK_DMG_BONUS") == "일반 공격 피해 보너스", "일반 공격 피해 보너스 표시 이름");
    Assert(EchoStatCatalogRules.Format("BASIC_ATTACK_DMG") == "일반 공격 피해 보너스", "기존 일반 공격 별칭 표시 이름");
    Assert(EchoStatCatalogRules.Format("CUSTOM_STAT") == "CUSTOM STAT", "카탈로그에 없는 키는 밑줄을 공백으로 바꿔 표시해야 합니다.");
    Assert(EchoStatCatalogRules.Format("  ") == "" && EchoStatCatalogRules.Format(null) == "",
        "빈 스탯 키는 빈 문자열로 표시해야 합니다.");
    Assert(EchoStatCatalogRules.FormatSelection(new[] { "ATK_PCT", "CRIT_RATE", "ATK_PCT", "", " " }) ==
           "공격력 백분율, 크리티컬",
        "선택한 목표 이름은 중복과 빈 값을 제거해 표시해야 합니다.");
    Assert(EchoStatCatalogRules.FormatSelection(new[] { "HEAL_BONUS", "HEALING_BONUS" }) == "치유 효과 보너스",
        "같은 표시 이름으로 정규화되는 별칭은 한 번만 표시해야 합니다.");
    Assert(EchoStatCatalogRules.FormatSelection(null) == "", "빈 선택은 빈 문자열로 표시해야 합니다.");

    Assert(EchoStatCatalogRules.TryNormalizeKey(" atk_pct ", out var normalizedKey) &&
        normalizedKey == "ATK_PCT",
        "카탈로그 키는 앞뒤 공백과 대소문자를 정규화해야 합니다.");
    Assert(EchoStatCatalogRules.TryNormalizeKey("HEAL_BONUS", out normalizedKey) &&
        normalizedKey == "HEALING_BONUS" &&
        EchoStatCatalogRules.TryNormalizeKey("BASIC_ATTACK_DMG", out normalizedKey) &&
        normalizedKey == "BASIC_ATK_DMG_BONUS",
        "기존 별칭 키는 카탈로그의 정규 키로 정규화해야 합니다.");
    Assert(EchoStatCatalogRules.TryNormalizeKey("공격력 백분율", out normalizedKey) &&
        normalizedKey == "ATK_PCT" &&
        EchoStatCatalogRules.TryNormalizeKey("  공격력   백분율  ", out normalizedKey) &&
        normalizedKey == "ATK_PCT" &&
        EchoStatCatalogRules.TryNormalizeKey("치유효과보너스", out normalizedKey) &&
        normalizedKey == "HEALING_BONUS",
        "한국어 표시 이름은 공백 유무와 관계없이 정규 키로 정규화해야 합니다.");
    Assert(EchoStatCatalogRules.NormalizeKey("크리티컬") == "CRIT_RATE" &&
        EchoStatCatalogRules.NormalizeKey(" BASIC_ATTACK_DMG ") == "BASIC_ATK_DMG_BONUS",
        "NormalizeKey는 표시 이름과 별칭을 정규 키로 변환해야 합니다.");
    Assert(!EchoStatCatalogRules.TryNormalizeKey(" CUSTOM_STAT ", out var unknownKey) &&
        unknownKey == "CUSTOM_STAT" &&
        EchoStatCatalogRules.NormalizeKey(" CUSTOM_STAT ") == "CUSTOM_STAT",
        "카탈로그에 없는 키는 추측하지 않고 앞뒤 공백만 제거해 보존해야 합니다.");
    Assert(!EchoStatCatalogRules.TryNormalizeKey("  ", out var blankKey) && blankKey == "" &&
        !EchoStatCatalogRules.TryNormalizeKey(null, out var nullKey) && nullKey == "" &&
        EchoStatCatalogRules.NormalizeKey(null) == "" && EchoStatCatalogRules.NormalizeKey("  ") == "",
        "빈 키는 정규화할 수 없어야 합니다.");
    Assert(EchoStatCatalogRules.IsKnownKey("공격력") &&
        EchoStatCatalogRules.IsKnownKey("ATK_PCT") &&
        EchoStatCatalogRules.IsKnownKey("HEAL_BONUS") &&
        !EchoStatCatalogRules.IsKnownKey("CUSTOM_STAT") &&
        !EchoStatCatalogRules.IsKnownKey(""),
        "IsKnownKey는 카탈로그 키·별칭·표시 이름만 알려진 키로 판단해야 합니다.");
    Assert(EchoStatCatalogRules.GetKnownAliases("HEALING_BONUS").SequenceEqual(new[] { "HEAL_BONUS" }) &&
        EchoStatCatalogRules.GetKnownAliases("치유 효과 보너스").SequenceEqual(new[] { "HEAL_BONUS" }) &&
        EchoStatCatalogRules.GetKnownAliases("ATK").Count == 0 &&
        EchoStatCatalogRules.GetKnownAliases("CUSTOM_STAT").Count == 0,
        "정규 키에 연결된 기존 별칭만 조회해야 합니다.");

    Console.WriteLine("PASS: OCR label echo stat catalog and named target formatting.");
}

static void RunEchoSubstatProbabilityTests()
{
    var standard = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        AdditionalDrawCount = 3,
        RequiredAdditionalTargetHits = 1
    });
    Assert(standard.ModelVersion == EchoSubstatProbabilityRules.ModelVersion,
        "확률 결과는 적용된 계산 모델 버전을 포함해야 합니다.");
    AssertNear(standard.ProbabilityAtLeastRequired, 1 - 56d / 120d, 1e-9,
        "중복 없는 균등 추첨에서 목표 1개 이상 확률은 초기하분포와 일치해야 합니다.");
    AssertNear(standard.ExpectedAdditionalTargetHits, 0.6, 1e-9,
        "중복 없는 균등 추첨의 기대 목표 적중 수는 추첨 수 × 목표 비율이어야 합니다.");
    Assert(standard.Distribution.Count == 4, "분포는 0~추첨 횟수 구간을 모두 포함해야 합니다.");
    AssertNear(standard.Distribution[0].Probability, 56d / 120d, 1e-9, "정확히 0개 확률");
    AssertNear(standard.Distribution[1].Probability, 56d / 120d, 1e-9, "정확히 1개 확률");
    AssertNear(standard.Distribution[2].Probability, 8d / 120d, 1e-9, "정확히 2개 확률");
    AssertNear(standard.Distribution[3].Probability, 0, 1e-12, "목표 종류 수를 넘는 적중 확률은 0이어야 합니다.");
    AssertNear(standard.Distribution.Sum(x => x.Probability), 1, 1e-9, "분포 확률 합은 1이어야 합니다.");

    var withExisting = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 2,
        ExistingTargetCount = 1,
        AdditionalDrawCount = 2,
        RequiredAdditionalTargetHits = 1
    });
    AssertNear(withExisting.ProbabilityAtLeastRequired, 7d / 28d, 1e-9,
        "기존 확보 부옵션을 제외한 남은 후보 기준으로 확률을 계산해야 합니다.");
    var impossibleAdditional = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 2,
        ExistingTargetCount = 1,
        AdditionalDrawCount = 2,
        RequiredAdditionalTargetHits = 2
    });
    AssertNear(impossibleAdditional.ProbabilityAtLeastRequired, 0, 1e-12,
        "남은 목표 종류보다 많은 적중을 요구하면 확률은 0이어야 합니다.");
    AssertNear(impossibleAdditional.Distribution.Sum(x => x.Probability), 1, 1e-9,
        "달성 불가능한 조건이어도 분포 합은 1이어야 합니다.");

    var withReplacement = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        AdditionalDrawCount = 3,
        RequiredAdditionalTargetHits = 1,
        AllowDuplicateTypes = true
    });
    AssertNear(withReplacement.ProbabilityAtLeastRequired, 1 - Math.Pow(0.8, 3), 1e-9,
        "중복 허용 균등 추첨은 독립 이항분포와 일치해야 합니다.");
    AssertNear(withReplacement.ExpectedAdditionalTargetHits, 0.6, 1e-9,
        "중복 허용 추첨의 기대 적중 수");
    var withIgnoredExisting = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 3,
        ExistingTargetCount = 2,
        AdditionalDrawCount = 3,
        RequiredAdditionalTargetHits = 1,
        AllowDuplicateTypes = true
    });
    AssertNear(withIgnoredExisting.ProbabilityAtLeastRequired, withReplacement.ProbabilityAtLeastRequired, 1e-12,
        "중복 허용 모드에서는 기존 확보 상태가 추가 추첨 확률에 영향을 주면 안 됩니다.");

    var weightedReplacement = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 4,
        TargetTypeCount = 1,
        AdditionalDrawCount = 2,
        RequiredAdditionalTargetHits = 1,
        AllowDuplicateTypes = true,
        TargetTypeWeight = 3,
        OtherTypeWeight = 1
    });
    AssertNear(weightedReplacement.ProbabilityAtLeastRequired, 0.75, 1e-9,
        "중복 허용 가중치 추첨은 목표/비목표 가중치 비율을 반영해야 합니다.");
    AssertNear(weightedReplacement.ExpectedAdditionalTargetHits, 1, 1e-9, "가중치 기대 적중 수");

    var weightedWithoutReplacement = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 3,
        TargetTypeCount = 1,
        AdditionalDrawCount = 2,
        RequiredAdditionalTargetHits = 1,
        TargetTypeWeight = 2,
        OtherTypeWeight = 1
    });
    AssertNear(weightedWithoutReplacement.ProbabilityAtLeastRequired, 5d / 6d, 1e-9,
        "중복 없는 가중치 추첨은 상태별 잔여 가중치로 정확히 계산해야 합니다.");
    var allTargets = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 3,
        TargetTypeCount = 3,
        AdditionalDrawCount = 3,
        RequiredAdditionalTargetHits = 3
    });
    AssertNear(allTargets.ProbabilityAtLeastRequired, 1, 1e-12,
        "모든 후보가 목표이면 조건을 항상 만족해야 합니다.");
    var largeReplacement = EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 1,
        AdditionalDrawCount = 100,
        RequiredAdditionalTargetHits = 1,
        AllowDuplicateTypes = true
    });
    AssertNear(largeReplacement.ProbabilityAtLeastRequired, 1 - Math.Pow(0.9, 100), 1e-9,
        "최대 추첨 횟수의 독립 추첨 확률이 유한하고 안정적으로 계산되어야 합니다.");
    AssertNear(largeReplacement.Distribution.Sum(x => x.Probability), 1, 1e-9,
        "대규모 분포 합도 1을 유지해야 합니다.");

    ExpectThrowsSync<ArgumentNullException>(
        () => EchoSubstatProbabilityRules.Calculate(null!),
        "확률 요청이 null이면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 0, TargetTypeCount = 1, AdditionalDrawCount = 1, RequiredAdditionalTargetHits = 1
        }), "후보 종류 수가 0이면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 6, AdditionalDrawCount = 1, RequiredAdditionalTargetHits = 1
        }), "목표 종류 수가 후보 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 1,
            AdditionalDrawCount = 1, RequiredAdditionalTargetHits = 1
        }), "확보한 비목표 수가 비목표 후보 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 0, ExistingTargetCount = 1,
            AdditionalDrawCount = 1, RequiredAdditionalTargetHits = 1
        }), "확보한 부옵션 수보다 많은 목표 수는 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 4, ExistingTargetCount = 1,
            AdditionalDrawCount = 2, RequiredAdditionalTargetHits = 1
        }), "중복 없는 추첨에서 남은 후보 수보다 많은 추첨은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, AdditionalDrawCount = 101, RequiredAdditionalTargetHits = 1,
            AllowDuplicateTypes = true
        }), "최대 추첨 횟수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, AdditionalDrawCount = 2, RequiredAdditionalTargetHits = 3
        }), "추첨 횟수보다 많은 목표 적중 요구는 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, AdditionalDrawCount = 2, RequiredAdditionalTargetHits = 0
        }), "목표 적중 요구는 1개 이상이어야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, AdditionalDrawCount = 2, RequiredAdditionalTargetHits = 1,
            TargetTypeWeight = 0
        }), "가중치는 0보다 커야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, AdditionalDrawCount = 2, RequiredAdditionalTargetHits = 1,
            OtherTypeWeight = double.NaN
        }), "가중치는 유한한 숫자여야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatProbabilityRules.Calculate(new EchoSubstatProbabilityRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, AdditionalDrawCount = 2, RequiredAdditionalTargetHits = 1,
            OtherTypeWeight = EchoSubstatProbabilityRules.MaximumTypeWeight + 1
        }), "가중치 최대값을 넘으면 거부해야 합니다.");

    Console.WriteLine("PASS: User-supplied echo substat probability model and validation.");
}

static void AssertNear(double actual, double expected, double tolerance, string message)
{
    Assert(double.IsFinite(actual) && Math.Abs(actual - expected) <= tolerance,
        $"{message} (actual={actual:G17}, expected={expected:G17})");
}

static void RunEchoSubstatRerollTests()
{
    var standard = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 5,
        ExistingTargetCount = 2,
        KeptTargetCount = 1,
        KeptOtherCount = 2,
        RequiredFinalTargetCount = 2
    });
    Assert(standard.ModelVersion == EchoSubstatRerollRules.ModelVersion,
        "가상 조정 결과는 적용된 계산 모델 버전을 포함해야 합니다.");
    Assert(standard.RerollCount == 2 && standard.KeptTargetCount == 1,
        "가상 조정 결과는 유지/교체 수를 요약해야 합니다.");
    AssertNear(standard.ProbabilityAtLeastRequiredFinalTargets, 2d / 7d, 1e-9,
        "유지 후 남은 후보 기준 비복원 확률을 계산해야 합니다.");
    AssertNear(standard.ExpectedFinalTargetCount, 9d / 7d, 1e-9,
        "가상 조정 후 기대 최종 목표 수");
    AssertNear(standard.ExpectedNetTargetChange, -5d / 7d, 1e-9,
        "현재 목표 수 대비 기대 변화량");
    Assert(standard.FinalTargetDistribution.Count == 6,
        "최종 목표 수 분포는 0~현재 부옵션 수 구간을 모두 포함해야 합니다.");
    AssertNear(standard.FinalTargetDistribution[0].Probability, 0, 1e-12, "최종 목표 0개 확률");
    AssertNear(standard.FinalTargetDistribution[1].Probability, 5d / 7d, 1e-9, "최종 목표 1개 확률");
    AssertNear(standard.FinalTargetDistribution[2].Probability, 2d / 7d, 1e-9, "최종 목표 2개 확률");
    AssertNear(standard.FinalTargetDistribution[3].Probability, 0, 1e-12, "최종 목표 3개 확률");
    AssertNear(standard.FinalTargetDistribution.Sum(x => x.Probability), 1, 1e-9,
        "가상 조정 분포의 합은 1이어야 합니다.");

    var alreadyMet = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 5,
        ExistingTargetCount = 2,
        KeptTargetCount = 1,
        KeptOtherCount = 2,
        RequiredFinalTargetCount = 1
    });
    AssertNear(alreadyMet.ProbabilityAtLeastRequiredFinalTargets, 1, 1e-12,
        "유지한 목표만으로 도달 조건을 만족하면 확률은 1이어야 합니다.");
    AssertNear(alreadyMet.ExpectedFinalTargetCount, 9d / 7d, 1e-9,
        "도달 조건과 무관하게 기대 최종 목표 수는 같아야 합니다.");

    var weighted = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 3,
        TargetTypeCount = 1,
        ExistingSubstatCount = 2,
        ExistingTargetCount = 1,
        KeptTargetCount = 0,
        KeptOtherCount = 1,
        RequiredFinalTargetCount = 1,
        TargetTypeWeight = 2,
        OtherTypeWeight = 1
    });
    Assert(weighted.RerollCount == 1, "가중치 시나리오의 교체 수");
    AssertNear(weighted.ProbabilityAtLeastRequiredFinalTargets, 2d / 3d, 1e-9,
        "가상 조정의 가중 비복원 확률은 남은 후보 가중치를 반영해야 합니다.");
    AssertNear(weighted.ExpectedFinalTargetCount, 2d / 3d, 1e-9, "가중치 기대 최종 목표 수");
    AssertNear(weighted.ExpectedNetTargetChange, -1d / 3d, 1e-9, "가중치 기대 변화량");
    AssertNear(weighted.FinalTargetDistribution[0].Probability, 1d / 3d, 1e-9, "가중치 최종 0개");
    AssertNear(weighted.FinalTargetDistribution[1].Probability, 2d / 3d, 1e-9, "가중치 최종 1개");
    AssertNear(weighted.FinalTargetDistribution[2].Probability, 0, 1e-12, "가중치 최종 2개");

    var duplicate = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 5,
        ExistingTargetCount = 2,
        KeptTargetCount = 1,
        KeptOtherCount = 2,
        RequiredFinalTargetCount = 2,
        AllowDuplicateTypes = true
    });
    AssertNear(duplicate.ProbabilityAtLeastRequiredFinalTargets, 0.36, 1e-9,
        "중복 허용 가상 조정은 독립 이항분포와 일치해야 합니다.");
    AssertNear(duplicate.ExpectedFinalTargetCount, 1.4, 1e-9, "중복 허용 기대 최종 목표 수");
    AssertNear(duplicate.ExpectedNetTargetChange, -0.6, 1e-9, "중복 허용 기대 변화량");
    AssertNear(duplicate.FinalTargetDistribution[0].Probability, 0, 1e-12, "중복 허용 최종 0개");
    AssertNear(duplicate.FinalTargetDistribution[1].Probability, 0.64, 1e-9, "중복 허용 최종 1개");
    AssertNear(duplicate.FinalTargetDistribution[2].Probability, 0.32, 1e-9, "중복 허용 최종 2개");
    AssertNear(duplicate.FinalTargetDistribution[3].Probability, 0.04, 1e-9, "중복 허용 최종 3개");
    AssertNear(duplicate.FinalTargetDistribution.Sum(x => x.Probability), 1, 1e-9,
        "중복 허용 분포의 합");

    var duplicateNoKeptTarget = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 5,
        ExistingTargetCount = 2,
        KeptTargetCount = 0,
        KeptOtherCount = 3,
        RequiredFinalTargetCount = 2,
        AllowDuplicateTypes = true
    });
    AssertNear(duplicateNoKeptTarget.FinalTargetDistribution[0].Probability, 0.64, 1e-9,
        "새 추첨의 적중 분포는 유지 목표 수와 무관하게 같아야 합니다.");
    AssertNear(duplicateNoKeptTarget.FinalTargetDistribution[1].Probability, 0.32, 1e-9,
        "새 추첨의 적중 분포(1개)는 유지 목표 수와 무관해야 합니다.");
    AssertNear(duplicateNoKeptTarget.FinalTargetDistribution[2].Probability, 0.04, 1e-9,
        "새 추첨의 적중 분포(2개)는 유지 목표 수와 무관해야 합니다.");
    AssertNear(duplicateNoKeptTarget.ProbabilityAtLeastRequiredFinalTargets, 0.04, 1e-9,
        "유지 목표가 없으면 최소 2개 적중 확률만 반영해야 합니다.");

    var rerollAll = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 10,
        TargetTypeCount = 2,
        ExistingSubstatCount = 5,
        ExistingTargetCount = 2,
        KeptTargetCount = 0,
        KeptOtherCount = 0,
        RequiredFinalTargetCount = 2
    });
    Assert(rerollAll.RerollCount == 5, "전체 교체 시 교체 수");
    AssertNear(rerollAll.ProbabilityAtLeastRequiredFinalTargets, 2d / 9d, 1e-9,
        "전체 교체 비복원 확률이 초기하분포와 일치해야 합니다.");
    AssertNear(rerollAll.ExpectedFinalTargetCount, 1, 1e-9, "전체 교체 기대 최종 목표 수");
    AssertNear(rerollAll.ExpectedNetTargetChange, -1, 1e-9, "전체 교체 기대 변화량");
    AssertNear(rerollAll.FinalTargetDistribution.Sum(x => x.Probability), 1, 1e-9,
        "전체 교체 분포의 합");

    var allTargetSingleSlot = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 1,
        TargetTypeCount = 1,
        ExistingSubstatCount = 1,
        ExistingTargetCount = 1,
        KeptTargetCount = 0,
        KeptOtherCount = 0,
        RequiredFinalTargetCount = 1
    });
    AssertNear(allTargetSingleSlot.ProbabilityAtLeastRequiredFinalTargets, 1, 1e-12,
        "유일한 후보가 목표이면 항상 목표에 도달해야 합니다.");
    AssertNear(allTargetSingleSlot.ExpectedFinalTargetCount, 1, 1e-12, "단일 후보 기대값");
    AssertNear(allTargetSingleSlot.ExpectedNetTargetChange, 0, 1e-12, "단일 후보 변화량");

    var large = EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
    {
        CandidateTypeCount = 100,
        TargetTypeCount = 10,
        ExistingSubstatCount = 100,
        ExistingTargetCount = 10,
        KeptTargetCount = 0,
        KeptOtherCount = 0,
        RequiredFinalTargetCount = 10
    });
    Assert(large.FinalTargetDistribution.Count == 101,
        "최대 규모 가상 조정 분포 크기");
    AssertNear(large.ProbabilityAtLeastRequiredFinalTargets, 1, 1e-9,
        "모든 후보를 비복원으로 뽑으면 목표 수가 확정되어야 합니다.");
    AssertNear(large.ExpectedFinalTargetCount, 10, 1e-9,
        "최대 규모 분포의 기대 최종 목표 수");
    AssertNear(large.FinalTargetDistribution[10].Probability, 1, 1e-9,
        "최대 규모 분포의 확정 목표 수");
    AssertNear(large.FinalTargetDistribution.Sum(x => x.Probability), 1, 1e-9,
        "최대 규모 분포의 합");

    ExpectThrowsSync<ArgumentNullException>(
        () => EchoSubstatRerollRules.Calculate(null!),
        "가상 조정 요청이 null이면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 0, TargetTypeCount = 1, ExistingSubstatCount = 1, ExistingTargetCount = 0,
            KeptTargetCount = 0, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "후보 종류 수가 잘못되면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 6, ExistingSubstatCount = 5, ExistingTargetCount = 1,
            KeptTargetCount = 0, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "목표 종류 수가 후보 종류 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 0, ExistingTargetCount = 0,
            KeptTargetCount = 0, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "현재 부옵션 수가 0이면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 6, ExistingTargetCount = 1,
            KeptTargetCount = 0, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "현재 부옵션 수가 후보 종류 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 1, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 0, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "현재 목표 수가 목표 종류 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 1,
            KeptTargetCount = 0, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "현재 비목표 수가 비목표 후보 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = -1, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "유지할 목표 수가 음수면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 3, KeptOtherCount = 0, RequiredFinalTargetCount = 1
        }), "유지할 목표 수가 현재 목표 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 0, KeptOtherCount = -1, RequiredFinalTargetCount = 1
        }), "유지할 비목표 수가 음수면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 0, KeptOtherCount = 4, RequiredFinalTargetCount = 1
        }), "유지할 비목표 수가 현재 비목표 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 2, KeptOtherCount = 3, RequiredFinalTargetCount = 1
        }), "교체 대상이 하나도 없으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 1, KeptOtherCount = 2, RequiredFinalTargetCount = 0
        }), "최소 도달 목표 수가 0이면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 1, KeptOtherCount = 2, RequiredFinalTargetCount = 6
        }), "최소 도달 목표 수가 현재 부옵션 수를 넘으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 1, KeptOtherCount = 2, RequiredFinalTargetCount = 1, TargetTypeWeight = 0
        }), "가상 조정 가중치는 0보다 커야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 1, KeptOtherCount = 2, RequiredFinalTargetCount = 1, OtherTypeWeight = double.NaN
        }), "가상 조정 가중치는 유한한 숫자여야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoSubstatRerollRules.Calculate(new EchoSubstatRerollRequest
        {
            CandidateTypeCount = 5, TargetTypeCount = 2, ExistingSubstatCount = 5, ExistingTargetCount = 2,
            KeptTargetCount = 1, KeptOtherCount = 2, RequiredFinalTargetCount = 1,
            OtherTypeWeight = EchoSubstatProbabilityRules.MaximumTypeWeight + 1
        }), "가상 조정 가중치 최대값을 넘으면 거부해야 합니다.");

    Console.WriteLine("PASS: User-supplied echo substat reroll simulation and validation.");
}

static void RunEchoStatWeightProfileTests()
{
    var parsed = EchoStatWeightProfileRules.Parse("CRIT_RATE = 2\nCRIT_DMG=1.25; ATK_PCT=-0.5");
    Assert(parsed.Count == 3 && parsed["crit_rate"] == 2 &&
        parsed["CRIT_DMG"] == 1.25 && parsed["atk_pct"] == -0.5,
        "가중치 프로필은 줄바꿈/세미콜론 구분, 공백 제거, 소수 및 음수 값을 지원해야 합니다.");

    var originalCulture = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        var invariantParsed = EchoStatWeightProfileRules.Parse("ATK=1.25");
        Assert(invariantParsed["ATK"] == 1.25,
            "가중치 소수점은 운영체제의 현재 문화권과 관계없이 점(.)으로 해석해야 합니다.");
        ExpectThrowsSync<FormatException>(
            () => EchoStatWeightProfileRules.Parse("ATK=1,25"),
            "문화권에 따라 달라지는 쉼표 소수점은 프로필에서 허용하면 안 됩니다.");
    }
    finally
    {
        CultureInfo.CurrentCulture = originalCulture;
    }

    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("ATK=1\natk=2"),
        "대소문자 무시 중복 가중치 키를 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("공격력=1\nATK=2"),
        "한국어 표시 이름과 정규 키가 같은 스탯이면 중복 가중치로 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("HEAL_BONUS=1\nHEALING_BONUS=2"),
        "기존 별칭 키와 정규 키가 같은 스탯이면 중복 가중치로 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("치유 효과 보너스=1\nheal_bonus=2"),
        "표시 이름과 별칭이 같은 스탯이면 중복 가중치로 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("CUSTOM_STAT=1\ncustom_stat=2"),
        "카탈로그에 없는 키도 대소문자 무시 중복 가중치를 거부해야 합니다.");

    var named = EchoStatWeightProfileRules.Parse(
        "크리티컬=2\n공격력 백분율 = 1.5; BASIC_ATTACK_DMG=0.5\nCUSTOM_STAT=3");
    Assert(named.Count == 4 &&
        named["CRIT_RATE"] == 2 &&
        named["ATK_PCT"] == 1.5 &&
        named["BASIC_ATK_DMG_BONUS"] == 0.5 &&
        named["custom_stat"] == 3,
        "가중치 프로필은 한국어 표시 이름과 기존 별칭을 정규 키로 변환하고 알 수 없는 키는 보존해야 합니다.");
    var compactNamed = EchoStatWeightProfileRules.Parse("치유효과보너스=0.5");
    Assert(compactNamed.Count == 1 && compactNamed["HEALING_BONUS"] == 0.5,
        "공백을 제거한 한국어 표시 이름도 가중치 키로 사용할 수 있어야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("ATK=NaN"),
        "NaN 가중치를 프로필에서 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("ATK=Infinity"),
        "무한대 가중치를 프로필에서 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("ATK=one"),
        "숫자가 아닌 가중치를 거부해야 합니다.");
    ExpectThrowsSync<FormatException>(
        () => EchoStatWeightProfileRules.Parse("ATK=1=2"),
        "구분자가 여러 개인 잘못된 항목을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoStatWeightProfileRules.Parse("  "),
        "빈 가중치 프로필을 거부해야 합니다.");

    Console.WriteLine("PASS: Echo stat weight profile parsing.");
}

static void RunEchoLibraryScoringTests()
{
    var echoes = new[]
    {
        new EchoLibraryRecord
        {
            Id = 2,
            NameRaw = "Zeta",
            MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
            SubStats = new List<EchoStatInput>
            {
                new() { StatKey = "CRIT_RATE", NumericValue = 8.6, Unit = "%" },
                new() { StatKey = "ATK_PCT", NumericValue = 10.1, Unit = "%" }
            }
        },
        new EchoLibraryRecord
        {
            Id = 1,
            NameRaw = "Alpha",
            MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
            SubStats = new List<EchoStatInput>
            {
                new() { StatKey = "CRIT_RATE", NumericValue = 5, Unit = "%" }
            }
        },
        new EchoLibraryRecord
        {
            Id = 3,
            NameRaw = "No values",
            MainStat = new EchoStatInput { StatKey = "CRIT_DMG", RawValue = "44%" },
            SubStats = new List<EchoStatInput>()
        }
    };

    var ranked = EchoLibraryScoringRules.Rank(
        echoes,
        new Dictionary<string, double>
        {
            ["CRIT_DMG"] = 1,
            ["CRIT_RATE"] = 2,
            ["ATK_PCT"] = 1
        });

    Assert(ranked.Count == 3 &&
        ranked[0].Echo.NameRaw == "Zeta" &&
        ranked[1].Echo.NameRaw == "Alpha" &&
        ranked[2].Echo.NameRaw == "No values",
        "에코 보관함은 가중 점수가 높은 순서로 정렬해야 합니다.");
    Assert(Math.Abs(ranked[0].Score.TotalScore - 71.3) < 0.000001 &&
        Math.Abs(ranked[1].Score.TotalScore - 54) < 0.000001 &&
        ranked[2].Score.UnscoredStatKeys.SequenceEqual(new[] { "CRIT_DMG" }),
        "에코별 주옵션과 부옵션을 함께 점수화하고 원본 숫자가 없는 항목은 점수에서 제외해야 합니다.");

    var ties = EchoLibraryScoringRules.Rank(
        new[]
        {
            new EchoLibraryRecord
            {
                Id = 10,
                NameRaw = "Beta",
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 10 }
            },
            new EchoLibraryRecord
            {
                Id = 11,
                NameRaw = "Alpha",
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 10 }
            }
        },
        new Dictionary<string, double> { ["ATK"] = 1 });
    Assert(ties[0].Echo.NameRaw == "Alpha" && ties[1].Echo.NameRaw == "Beta",
        "동점 에코는 이름순으로 안정적으로 정렬해야 합니다.");

    Console.WriteLine("PASS: Echo library weighted ranking.");
}

static void RunEchoBuildOptimizationTests()
{
    var echoes = new[]
    {
        new EchoLibraryRecord
        {
            Id = 1, NameRaw = "High cost", Cost = 4, SetKey = "set-a",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 10 }
        },
        new EchoLibraryRecord
        {
            Id = 2, NameRaw = "Mid A", Cost = 3, SetKey = "SET-A",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 9 }
        },
        new EchoLibraryRecord
        {
            Id = 3, NameRaw = "Mid B", Cost = 3, SetKey = "set-b",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 8 }
        },
        new EchoLibraryRecord
        {
            Id = 4, NameRaw = "Low cost", Cost = 2, SetKey = "set-a",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 6 }
        },
        new EchoLibraryRecord
        {
            Id = 5, NameRaw = "Unknown cost", Cost = null, SetKey = "set-a",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 100 }
        }
    };
    var weights = new Dictionary<string, double> { ["ATK"] = 1 };

    var best = EchoBuildOptimizationRules.Optimize(
        echoes,
        new EchoBuildOptimizationRequest(2, 6, weights));
    Assert(best is not null &&
        best.SelectedEchoes.Select(item => item.Echo.Id).SequenceEqual(new long[] { 2, 3 }) &&
        best.TotalScore == 17 &&
        best.TotalCost == 6 &&
        best.ExcludedUnknownCostCount == 1,
        "최적화는 코스트 제한 안에서 중복 없이 총 가중 점수가 가장 높은 조합을 선택하고 미확인 코스트 수를 알려야 합니다.");

    var setConstrained = EchoBuildOptimizationRules.Optimize(
        echoes,
        new EchoBuildOptimizationRequest(2, 7, weights, " set-a ", 2));
    Assert(setConstrained is not null &&
        setConstrained.SelectedEchoes.Select(item => item.Echo.Id).SequenceEqual(new long[] { 1, 2 }) &&
        setConstrained.TotalScore == 19 &&
        setConstrained.TotalCost == 7 &&
        setConstrained.RequiredSetPieceCount == 2 &&
        setConstrained.RequiredSetKey == "set-a",
        "세트 키 대소문자와 공백을 정규화하고 최소 세트 개수 조건을 만족해야 합니다.");

    var impossible = EchoBuildOptimizationRules.Optimize(
        echoes,
        new EchoBuildOptimizationRequest(3, 2, weights, "set-a", 3));
    Assert(impossible is null,
        "요구 에코 수·코스트·세트 조건을 만족하는 조합이 없으면 결과를 만들면 안 됩니다.");

    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes, new EchoBuildOptimizationRequest(6, 12, weights)),
        "5개를 초과하는 에코 조합 요청을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes, new EchoBuildOptimizationRequest(2, 6, weights, null, 1)),
        "세트 키가 없으면 최소 세트 개수 조건을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes, new EchoBuildOptimizationRequest(0, 6, weights)),
        "에코 개수가 0인 최적화 요청을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes, new EchoBuildOptimizationRequest(2, 21, weights)),
        "최대 코스트를 초과하는 최적화 요청을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes, new EchoBuildOptimizationRequest(3, 6, weights, "set-a", 4)),
        "선택 에코 개수보다 큰 최소 세트 개수를 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes.Append(new EchoLibraryRecord
            {
                Id = 2, NameRaw = "Duplicate ID", Cost = 1,
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 1 }
            }).ToArray(),
            new EchoBuildOptimizationRequest(2, 6, weights)),
        "중복된 에코 ID가 포함된 최적화 요청을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes.Append(new EchoLibraryRecord
            {
                Id = 0, NameRaw = "Unsaved", Cost = 1,
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 1 }
            }).ToArray(),
            new EchoBuildOptimizationRequest(2, 6, weights)),
        "저장되지 않은 에코 ID가 포함된 최적화 요청을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes.Append(new EchoLibraryRecord
            {
                Id = 6, NameRaw = "Invalid cost", Cost = 5,
                MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 1 }
            }).ToArray(),
            new EchoBuildOptimizationRequest(2, 6, weights)),
        "유효 범위를 벗어난 에코 코스트를 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.Optimize(
            echoes,
            new EchoBuildOptimizationRequest(2, 6,
                new Dictionary<string, double> { ["ATK"] = double.NaN })),
        "NaN 가중치가 포함된 최적화 요청을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.Optimize(
            new[]
            {
                new EchoLibraryRecord
                {
                    Id = 101, NameRaw = "Overflow", Cost = 1,
                    MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = double.MaxValue }
                }
            },
            new EchoBuildOptimizationRequest(1, 1,
                new Dictionary<string, double> { ["ATK"] = 2 })),
        "가중치 계산 결과가 무한대가 되는 최적화 요청을 거부해야 합니다.");

    var slotOrderCandidates = new[]
    {
        new EchoLibraryRecord { Id = 10, NameRaw = "Low", Cost = 1 },
        new EchoLibraryRecord { Id = 5, NameRaw = "Top", Cost = 4 },
        new EchoLibraryRecord { Id = 3, NameRaw = "Mid B", Cost = 3 },
        new EchoLibraryRecord { Id = 1, NameRaw = "Mid A", Cost = 3 },
        new EchoLibraryRecord { Id = 20, NameRaw = "Zero", Cost = 0 }
    };
    var orderedForSlots = EchoBuildOptimizationRules.OrderForSlots(slotOrderCandidates);
    Assert(orderedForSlots.Select(echo => echo.Id).SequenceEqual(new long[] { 5, 1, 3, 10, 20 }),
        "빌드 슬롯 배치는 코스트 높은 순서, 같은 코스트는 보관함 ID 오름차순으로 정렬해야 합니다.");
    ExpectThrowsSync<ArgumentNullException>(
        () => EchoBuildOptimizationRules.OrderForSlots(null!),
        "적용할 에코 목록이 null이면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.OrderForSlots(Array.Empty<EchoLibraryRecord>()),
        "적용할 에코가 없으면 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.OrderForSlots(Enumerable.Range(1, 6)
            .Select(id => new EchoLibraryRecord { Id = id, NameRaw = $"Echo {id}", Cost = 1 })
            .ToArray()),
        "5개를 초과한 에코 조합은 슬롯에 배치할 수 없어야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.OrderForSlots(new[]
        {
            new EchoLibraryRecord { Id = 1, NameRaw = "A", Cost = 1 },
            new EchoLibraryRecord { Id = 1, NameRaw = "B", Cost = 2 }
        }),
        "중복된 에코 ID는 슬롯에 배치할 수 없어야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.OrderForSlots(new[]
        {
            new EchoLibraryRecord { Id = 0, NameRaw = "Invalid", Cost = 1 }
        }),
        "저장되지 않은 에코 ID는 슬롯에 배치할 수 없어야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.OrderForSlots(new[]
        {
            new EchoLibraryRecord { Id = 1, NameRaw = "Unknown cost", Cost = null }
        }),
        "코스트가 확인되지 않은 에코는 빌드 슬롯에 배치할 수 없어야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoBuildOptimizationRules.OrderForSlots(new[]
        {
            new EchoLibraryRecord { Id = 1, NameRaw = "Bad cost", Cost = 5 }
        }),
        "코스트 범위를 벗어난 에코는 빌드 슬롯에 배치할 수 없어야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => EchoBuildOptimizationRules.OrderForSlots(new EchoLibraryRecord[] { null! }),
        "에코 목록에 null 항목이 있으면 슬롯 배치를 거부해야 합니다.");

    Console.WriteLine("PASS: Echo build optimization constraints and ranking.");
}

static void RunEchoStatScoringTests()
{
    var result = EchoStatScoringRules.Calculate(
        new[]
        {
            new EchoStatInput { StatKey = " CRIT_RATE ", NumericValue = 8.6, Unit = "%" },
            new EchoStatInput { StatKey = "ATK_PCT", NumericValue = 10.1, Unit = "%" },
            new EchoStatInput { StatKey = "CRIT_DMG", RawValue = "44.0%" }
        },
        new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["crit_rate"] = 2,
            ["ATK_PCT"] = 1.5,
            ["DEF_PCT"] = 0.5
        });

    Assert(Math.Abs(result.TotalScore - 32.35) < 0.000001 &&
        result.Contributions.Count == 2 &&
        result.Contributions[0].StatKey == "CRIT_RATE" &&
        Math.Abs(result.Contributions[0].WeightedValue - 17.2) < 0.000001 &&
        Math.Abs(result.Contributions[1].WeightedValue - 15.15) < 0.000001,
        "사용자 가중치로 스탯별 기여도와 총점을 계산해야 합니다.");
    Assert(result.UnscoredStatKeys.SequenceEqual(new[] { "CRIT_DMG" }) &&
        result.UnweightedStatKeys.Count == 0 &&
        result.UnusedWeightKeys.SequenceEqual(new[] { "DEF_PCT" }),
        "숫자 미확인, 가중치 누락, 사용되지 않은 가중치를 서로 구분해야 합니다.");

    var negativeWeight = EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = "DEF", NumericValue = 100 } },
        new Dictionary<string, double> { ["DEF"] = -0.25 });
    Assert(negativeWeight.TotalScore == -25,
        "사용자 지정 가중치는 특정 스탯을 감점하는 음수도 허용해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[]
        {
            new EchoStatInput { StatKey = "ATK", NumericValue = 10 },
            new EchoStatInput { StatKey = " atk ", NumericValue = 20 }
        },
        new Dictionary<string, double>()),
        "공백 및 대소문자 정규화 후 중복 스탯 키를 거부해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = "ATK", NumericValue = 10 } },
        new Dictionary<string, double>
        {
            ["ATK"] = 1,
            [" atk "] = 2
        }),
        "정규화 후 중복 가중치 키를 거부해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = "ATK", NumericValue = 10 } },
        new Dictionary<string, double> { ["ATK"] = double.NaN }),
        "NaN 가중치를 거부해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = "ATK", NumericValue = double.PositiveInfinity } },
        new Dictionary<string, double> { ["ATK"] = 1 }),
        "무한대 스탯 값을 거부해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = "ATK", NumericValue = double.MaxValue } },
        new Dictionary<string, double> { ["ATK"] = 2 }),
        "가중치 적용 결과가 숫자 범위를 넘으면 거부해야 합니다.");

    var namedWeights = EchoStatScoringRules.Calculate(
        new[]
        {
            new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 10 },
            new EchoStatInput { StatKey = "HEAL_BONUS", NumericValue = 5 },
            new EchoStatInput { StatKey = "BASIC_ATTACK_DMG", NumericValue = 4 },
            new EchoStatInput { StatKey = "CUSTOM_STAT", NumericValue = 2 }
        },
        new Dictionary<string, double>
        {
            ["크리티컬"] = 2,
            ["치유 효과 보너스"] = 1,
            ["BASIC_ATK_DMG_BONUS"] = 3,
            ["custom_stat"] = 0.5,
            ["DEF_PCT"] = 1
        });
    Assert(Math.Abs(namedWeights.TotalScore - 38) < 0.000001 &&
        namedWeights.Contributions.Select(item => item.StatKey)
            .SequenceEqual(new[] { "CRIT_RATE", "HEALING_BONUS", "BASIC_ATK_DMG_BONUS", "CUSTOM_STAT" }) &&
        namedWeights.UnusedWeightKeys.SequenceEqual(new[] { "DEF_PCT" }),
        "한국어 표시 이름과 기존 별칭 키 가중치를 정규 키·별칭 스탯에 동일하게 적용하고 기여도 키도 정규화해야 합니다.");

    var displayStatKey = EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = " 공격력 백분율 ", NumericValue = 10 } },
        new Dictionary<string, double> { ["ATK_PCT"] = 2 });
    Assert(displayStatKey.TotalScore == 20 &&
        displayStatKey.Contributions.Count == 1 &&
        displayStatKey.Contributions[0].StatKey == "ATK_PCT",
        "스탯 키에 한국어 표시 이름이 들어와도 정규 키로 계산해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[] { new EchoStatInput { StatKey = "ATK", NumericValue = 10 } },
        new Dictionary<string, double>
        {
            ["ATK"] = 1,
            ["공격력"] = 2
        }),
        "정규 키와 표시 이름이 같은 스탯을 가리키면 중복 가중치로 거부해야 합니다.");

    ExpectThrowsSync<ArgumentException>(() => EchoStatScoringRules.Calculate(
        new[]
        {
            new EchoStatInput { StatKey = "HEAL_BONUS", NumericValue = 10 },
            new EchoStatInput { StatKey = "HEALING_BONUS", NumericValue = 20 }
        },
        new Dictionary<string, double> { ["HEALING_BONUS"] = 1 }),
        "정규화 후 같은 스탯이 되는 별칭 스탯 키가 중복되면 거부해야 합니다.");

    Console.WriteLine("PASS: Configurable echo stat scoring.");
}

static void RunEchoStatNormalizationTests()
{
    var flatAttack = EchoStatNormalizationRules.Normalize("공격력", "150", 2);
    Assert(flatAttack.Success && flatAttack.NumericValueParsed &&
        flatAttack.Stat!.StatKey == "ATK" && flatAttack.Stat.NumericValue == 150 &&
        flatAttack.Stat.Unit == "" && flatAttack.Stat.DisplayOrder == 2,
        "에코 공격력 고정값은 ATK 키와 숫자 값으로 정규화해야 합니다.");

    var percentAttack = EchoStatNormalizationRules.Normalize("공격력", "10.1%");
    Assert(percentAttack.Success && percentAttack.NumericValueParsed &&
        percentAttack.Stat!.StatKey == "ATK_PCT" && percentAttack.Stat.NumericValue == 10.1 &&
        percentAttack.Stat.Unit == "%",
        "에코 공격력 백분율은 ATK_PCT 키로 정규화해야 합니다.");

    var critRate = EchoStatNormalizationRules.Normalize("치명타확률", "8.6％");
    Assert(critRate.Success && critRate.NumericValueParsed &&
        critRate.Stat!.StatKey == "CRIT_RATE" && critRate.Stat.NumericValue == 8.6 &&
        critRate.Stat.RawValue == "8.6％",
        "백분율 전용 스탯은 전각 퍼센트 기호를 파싱하면서 원본 문자열을 보존해야 합니다.");

    var malformed = EchoStatNormalizationRules.Normalize("치명타확률", "8.6%%");
    Assert(malformed.Success && !malformed.NumericValueParsed &&
        malformed.Stat!.StatKey == "CRIT_RATE" && malformed.Stat.NumericValue is null &&
        malformed.Stat.RawValue == "8.6%%" && !string.IsNullOrWhiteSpace(malformed.Error),
        "숫자를 해석할 수 없으면 원본과 스탯 키를 보존하고 숫자를 추측하지 않아야 합니다.");

    var unknown = EchoStatNormalizationRules.Normalize("미확인 옵션", "12%");
    Assert(!unknown.Success && unknown.Stat is null,
        "알 수 없는 스탯 라벨은 추측해서 정규화하면 안 됩니다.");

    var missingValue = EchoStatNormalizationRules.Normalize("공격력", " ");
    Assert(!missingValue.Success && missingValue.Stat is null,
        "원본 값이 비어 있으면 정규화 결과를 만들면 안 됩니다.");

    var invalidOrder = EchoStatNormalizationRules.Normalize("공격력", "150", -1);
    Assert(!invalidOrder.Success && invalidOrder.Stat is null,
        "음수 표시 순서는 거부해야 합니다.");

    Console.WriteLine("PASS: Echo stat label and value normalization.");
}

static void RunWindowPlacementTests()
{
    var virtualScreen = new WindowArea(0, 0, 3840, 1080);
    var primaryWorkArea = new WindowArea(0, 0, 1920, 1040);

    var centered = WindowPlacementRules.Resolve(null, virtualScreen, primaryWorkArea);
    Assert(centered == new WindowPlacement(240, 70, 1440, 900, false),
        "저장된 위치가 없으면 기본 크기로 기본 작업 영역 중앙에 배치해야 합니다.");

    var keptOnSecondMonitor = WindowPlacementRules.Resolve(
        new WindowPlacement(2000, 50, 1200, 800, false), virtualScreen, primaryWorkArea);
    Assert(keptOnSecondMonitor == new WindowPlacement(2000, 50, 1200, 800, false),
        "가상 화면 안의 보조 모니터 위치는 그대로 유지해야 합니다.");

    var offScreen = WindowPlacementRules.Resolve(
        new WindowPlacement(-5000, -5000, 1200, 800, true), virtualScreen, primaryWorkArea);
    Assert(offScreen == new WindowPlacement(240, 70, 1440, 900, true),
        "화면 밖에 있는 저장 위치는 기본 영역으로 복구하고 최대화 상태는 유지해야 합니다.");

    var oversized = WindowPlacementRules.Resolve(
        new WindowPlacement(10, 10, 20000, 20000, false), virtualScreen, primaryWorkArea);
    Assert(oversized == new WindowPlacement(0, 0, 3840, 1080, false),
        "가상 화면보다 큰 저장 크기는 화면 크기로 제한해야 합니다.");

    var tiny = WindowPlacementRules.Resolve(
        new WindowPlacement(100, 100, 1, 1, false), virtualScreen, primaryWorkArea);
    Assert(tiny == new WindowPlacement(100, 100, 960, 640, false),
        "너무 작은 저장 크기는 최소 크기로 보정해야 합니다.");

    var partiallyOffScreen = WindowPlacementRules.Resolve(
        new WindowPlacement(1800, 500, 1200, 800, false), virtualScreen, primaryWorkArea);
    Assert(partiallyOffScreen == new WindowPlacement(1800, 280, 1200, 800, false),
        "화면 일부만 벗어난 창은 충분히 보이도록 화면 안으로 밀어 넣어야 합니다.");

    var invalidSaved = WindowPlacementRules.Resolve(
        new WindowPlacement(double.NaN, 10, 1200, 800, false), virtualScreen, primaryWorkArea);
    Assert(invalidSaved == new WindowPlacement(240, 70, 1440, 900, false),
        "숫자가 아닌 저장 값은 기본 배치로 대체해야 합니다.");

    ExpectThrowsSync<ArgumentException>(
        () => WindowPlacementRules.Resolve(null, new WindowArea(0, 0, 0, 1080), primaryWorkArea),
        "크기가 없는 화면 영역은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => WindowPlacementRules.Resolve(null, virtualScreen, new WindowArea(double.PositiveInfinity, 0, 1920, 1040)),
        "무한대 화면 좌표는 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => WindowPlacementRules.Validate(new WindowPlacement(0, 0, double.PositiveInfinity, 800, false)),
        "무한대 창 크기는 저장할 수 없습니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => WindowPlacementRules.Validate(new WindowPlacement(0, 0, 10, 800, false)),
        "최소 크기 미만의 창 크기는 저장할 수 없습니다.");
    ExpectThrowsSync<ArgumentNullException>(
        () => WindowPlacementRules.Validate(null!),
        "null 창 위치는 저장할 수 없습니다.");

    var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.WindowPlacementTests", Guid.NewGuid().ToString("N"));
    try
    {
        var store = new WindowPlacementStore(root);
        Assert(store.Load() is null,
            "저장된 창 위치 파일이 없으면 null을 반환해야 합니다.");

        var saved = new WindowPlacement(100.5, 80.25, 1280, 720, true);
        store.Save(saved);
        Assert(store.Load() == saved,
            "창 위치는 저장 후 그대로 복원되어야 합니다.");
        Assert(store.PlacementPath == Path.Combine(root, WindowPlacementStore.FileName),
            "창 위치는 애플리케이션 데이터 폴더의 JSON 파일에 저장해야 합니다.");

        ExpectThrowsSync<ArgumentOutOfRangeException>(
            () => store.Save(new WindowPlacement(double.NaN, 0, 1280, 720, false)),
            "유효하지 않은 창 위치는 저장하면 안 됩니다.");
        Assert(store.Load() == saved,
            "잘못된 저장 요청은 기존의 유효한 파일을 보존해야 합니다.");

        File.WriteAllText(store.PlacementPath, "{ broken");
        ExpectThrowsSync<InvalidDataException>(
            () => store.Load(),
            "손상된 JSON 창 위치 파일은 거부해야 합니다.");

        File.WriteAllText(store.PlacementPath,
            "{\"Left\":0,\"Top\":0,\"Width\":1,\"Height\":1,\"IsMaximized\":false}");
        ExpectThrowsSync<InvalidDataException>(
            () => store.Load(),
            "허용 범위를 벗어난 저장 값은 거부해야 합니다.");

        File.WriteAllText(store.PlacementPath, new string('x', WindowPlacementStore.MaximumFileLength + 1));
        ExpectThrowsSync<InvalidDataException>(
            () => store.Load(),
            "크기 제한을 초과한 창 위치 파일은 읽지 않아야 합니다.");

        Console.WriteLine("PASS: Window placement restore, clamping and persistence.");
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void RunEchoLibraryBackupTests()
{
    var records = new[]
    {
        new EchoLibraryRecord
        {
            NameRaw = "Tempest Mephis", Cost = 4, SetKey = "Sierra Gale", Level = 25,
            MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, RawValue = "44%", Unit = "%" },
            SubStats = new List<EchoStatInput>
            {
                new() { StatKey = "ATK_PCT", NumericValue = 10.1, Unit = "%" }
            }
        },
        new EchoLibraryRecord
        {
            NameRaw = "Echo Two", Cost = 3, SetKey = "Molten Rift", Level = 10,
            MainStat = new EchoStatInput { StatKey = "HEAL_BONUS", NumericValue = 26, Unit = "%" },
            SubStats = new List<EchoStatInput>()
        }
    };

    var exportedAt = new DateTimeOffset(2026, 12, 21, 10, 30, 0, TimeSpan.Zero);
    var document = EchoLibraryBackupRules.CreateDocument(records, exportedAt);
    Assert(document.SchemaVersion == EchoLibraryBackupRules.CurrentSchemaVersion &&
        document.DataVersion == EchoLibraryBackupRules.DataVersion &&
        document.Source == EchoLibraryBackupRules.Source &&
        document.ExportedAt == exportedAt &&
        document.Echoes.Count == 2,
        "내보내기 문서는 현재 스키마/데이터 버전, 출처, 내보낸 시각을 포함해야 합니다.");

    var preview = EchoLibraryBackupRules.CreatePreview(document);
    Assert(preview.EchoCount == 2 &&
        preview.SetKeys.SequenceEqual(new[] { "Molten Rift", "Sierra Gale" }) &&
        preview.MainStats.SequenceEqual(new[]
        {
            new EchoLibraryBackupPreviewStat("CRIT_DMG", 1),
            new EchoLibraryBackupPreviewStat("HEALING_BONUS", 1)
        }),
        "미리보기는 개수, 세트 목록, 정규화된 주옵션 집계를 제공해야 합니다.");

    var json = EchoLibraryBackupSerializer.Serialize(document);
    var roundTrip = EchoLibraryBackupSerializer.Deserialize(json);
    Assert(roundTrip.SchemaVersion == document.SchemaVersion &&
        roundTrip.DataVersion == document.DataVersion &&
        roundTrip.Source == document.Source &&
        roundTrip.ExportedAt == document.ExportedAt &&
        roundTrip.Echoes.Count == 2 &&
        roundTrip.Echoes[0].Name == "Tempest Mephis" &&
        roundTrip.Echoes[0].Cost == 4 &&
        roundTrip.Echoes[0].SetKey == "Sierra Gale" &&
        roundTrip.Echoes[0].MainStat.StatKey == "CRIT_DMG" &&
        roundTrip.Echoes[0].SubStats.Count == 1,
        "백업 문서는 JSON 왕복 후에도 모든 필드를 보존해야 합니다.");

    const string legacyJson = """
        {
          "Version": 1,
          "ExportedAt": "2026-12-20T09:00:00+00:00",
          "Echoes": [
            {
              "Name": "Legacy Echo",
              "Cost": 1,
              "SetKey": "Sierra Gale",
              "Level": 5,
              "MainStat": { "StatKey": "ATK", "NumericValue": 40, "RawValue": "40", "Unit": "", "DisplayOrder": 0 },
              "SubStats": []
            }
          ]
        }
        """;
    var legacy = EchoLibraryBackupSerializer.Deserialize(legacyJson);
    Assert(legacy.SchemaVersion == EchoLibraryBackupRules.LegacySchemaVersion &&
        legacy.DataVersion == EchoLibraryBackupRules.LegacyDataVersion &&
        legacy.Source == EchoLibraryBackupRules.LegacySource &&
        legacy.Echoes.Count == 1 &&
        legacy.Echoes[0].Name == "Legacy Echo",
        "이전 Version 1 백업은 스키마/데이터 버전과 출처를 채워 읽어야 합니다.");

    var imported = EchoLibraryBackupRules.ToLibraryRecords(legacy);
    Assert(imported.Count == 1 &&
        imported[0].NameRaw == "Legacy Echo" &&
        imported[0].Cost == 1 &&
        imported[0].SetKey == "Sierra Gale" &&
        imported[0].MainStat.StatKey == "ATK",
        "백업 에코는 보관함 입력 레코드로 변환해야 합니다.");

    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize("{ broken"),
        "손상된 백업 JSON은 거부해야 합니다.");
    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize("{}"),
        "스키마 버전과 에코 목록이 없는 백업은 거부해야 합니다.");
    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize(
            """{"SchemaVersion":99,"DataVersion":"echo-library-v1","Source":"x","ExportedAt":"2026-12-21T00:00:00+00:00","Echoes":[]}"""),
        "지원하지 않는 스키마 버전은 거부해야 합니다.");
    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize(
            """{"SchemaVersion":2,"DataVersion":"","Source":"x","ExportedAt":"2026-12-21T00:00:00+00:00","Echoes":[]}"""),
        "데이터 버전이 비어 있는 백업은 거부해야 합니다.");
    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize(
            """{"SchemaVersion":2,"DataVersion":"echo-library-v1","Source":"x","ExportedAt":"2026-12-21T00:00:00+00:00","Echoes":[{"Name":"","Cost":4,"MainStat":{"StatKey":"ATK"},"SubStats":[]}]}"""),
        "이름이 없는 에코 항목은 거부해야 합니다.");
    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize(
            """{"SchemaVersion":2,"DataVersion":"echo-library-v1","Source":"x","ExportedAt":"2026-12-21T00:00:00+00:00","Echoes":[{"Name":"No main","Cost":4,"SubStats":[]}]}"""),
        "주옵션이 없는 에코 항목은 거부해야 합니다.");
    ExpectThrowsSync<InvalidDataException>(
        () => EchoLibraryBackupSerializer.Deserialize(new string('x', EchoLibraryBackupSerializer.MaximumJsonLength + 1)),
        "허용 크기를 넘는 백업 내용은 거부해야 합니다.");

    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => EchoLibraryBackupRules.CreateDocument(
            Enumerable.Range(0, EchoLibraryBackupRules.MaximumEchoCount + 1)
                .Select(index => new EchoLibraryRecord
                {
                    NameRaw = $"Echo {index}",
                    MainStat = new EchoStatInput { StatKey = "ATK" }
                })
                .ToArray(),
            exportedAt),
        "최대 개수를 넘는 백업은 만들 수 없습니다.");

    Console.WriteLine("PASS: Echo library exchange format, preview and legacy import.");
}

static void RunResonatorPickerTests()
{
    var resonators = new[]
    {
        new ResonatorItem { Id = 3, Name = "다음", ElementKey = "Glacio", Rarity = 5, ReleaseDate = "2025-06-12" },
        new ResonatorItem { Id = 1, Name = "가나", ElementKey = "Fusion", Rarity = 4, ReleaseDate = null },
        new ResonatorItem
        {
            Id = 2, Name = "나다", ElementKey = "Glacio", Rarity = 5,
            ReleaseDate = "2024-05-23", WeaponTypeKey = "Sword"
        }
    };

    Assert(ResonatorPickerRules.Apply(resonators, null).Select(item => item.Id)
            .SequenceEqual(new long[] { 1, 2, 3 }),
        "저장된 설정이 없으면 이름순으로 정렬해야 합니다.");
    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences(ResonatorPickerRules.SortByReleaseDate, ResonatorPickerRules.FilterAll, ResonatorPickerRules.FilterAll))
            .Select(item => item.Id).SequenceEqual(new long[] { 2, 3, 1 }),
        "출시순은 출시일 오름차순이고 출시일 미정은 마지막이어야 합니다.");
    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences(ResonatorPickerRules.SortByRarity, ResonatorPickerRules.FilterAll, ResonatorPickerRules.FilterAll))
            .Select(item => item.Id).SequenceEqual(new long[] { 2, 3, 1 }),
        "희귀도순은 희귀도 내림차순이고 같으면 이름순이어야 합니다.");
    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences("unknown", "", " "))
            .Select(item => item.Id).SequenceEqual(new long[] { 1, 2, 3 }),
        "알 수 없는 정렬 키와 빈 필터는 기본값으로 처리해야 합니다.");

    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences(ResonatorPickerRules.SortByName, "응결", ResonatorPickerRules.FilterAll))
            .Select(item => item.Id).SequenceEqual(new long[] { 2, 3 }),
        "속성 필터는 표시 이름으로 일치해야 합니다.");
    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences(ResonatorPickerRules.SortByName, ResonatorPickerRules.FilterAll, "sword"))
            .Select(item => item.Id).SequenceEqual(new long[] { 2 }),
        "무기 필터는 대소문자를 무시해야 합니다.");
    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences(ResonatorPickerRules.SortByName, ResonatorPickerRules.FilterAll, "Bow"))
            .Count == 0,
        "무기가 없는 항목은 무기 필터에서 제외해야 합니다.");
    Assert(ResonatorPickerRules.Apply(resonators,
                new ResonatorPickerPreferences(ResonatorPickerRules.SortByName, "없는 속성", ResonatorPickerRules.FilterAll))
            .Count == 0,
        "일치하는 속성이 없으면 빈 목록이어야 합니다.");

    var elementOptions = ResonatorPickerRules.GetElementOptions(resonators);
    Assert(elementOptions[0] == ResonatorPickerRules.FilterAll &&
        elementOptions.Contains("응결") && elementOptions.Contains("용융"),
        "속성 옵션은 전체와 데이터에 있는 표시 이름을 포함해야 합니다.");
    Assert(ResonatorPickerRules.GetWeaponOptions(resonators)
            .SequenceEqual(new[] { ResonatorPickerRules.FilterAll, "Sword" }),
        "무기 옵션은 전체와 데이터에 있는 무기 종류를 포함해야 합니다.");

    Assert(ResonatorPickerRules.Normalize(null) == ResonatorPickerRules.Default &&
        ResonatorPickerRules.Normalize(new ResonatorPickerPreferences("unknown", "", "  ")) ==
            ResonatorPickerRules.Default,
        "null이거나 알 수 없는 값은 기본 설정으로 정규화해야 합니다.");
    Assert(ResonatorPickerRules.GetSortLabel(ResonatorPickerRules.SortByReleaseDate) == "출시순" &&
        ResonatorPickerRules.GetSortLabel("unknown") == "이름순",
        "정렬 키의 표시 이름을 반환하고 알 수 없는 키는 기본값이어야 합니다.");

    ExpectThrowsSync<ArgumentException>(
        () => ResonatorPickerRules.Apply(new ResonatorItem[] { null! }, null),
        "공명자 목록에 null 항목이 있으면 거부해야 합니다.");

    var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.PartyPickerTests", Guid.NewGuid().ToString("N"));
    try
    {
        var store = new PartyPickerPreferenceStore(root);
        Assert(store.Load() is null,
            "저장된 정렬/필터 설정이 없으면 null을 반환해야 합니다.");

        var preferences = new ResonatorPickerPreferences(
            ResonatorPickerRules.SortByReleaseDate, "응결", "Sword");
        store.Save(preferences);
        Assert(store.Load() == preferences,
            "정렬/필터 설정은 저장 후 그대로 복원되어야 합니다.");
        Assert(store.PreferencePath == Path.Combine(root, PartyPickerPreferenceStore.FileName),
            "정렬/필터 설정은 애플리케이션 데이터 폴더의 JSON 파일에 저장해야 합니다.");

        store.Save(new ResonatorPickerPreferences("unknown", "", ""));
        Assert(store.Load() == ResonatorPickerRules.Default,
            "알 수 없는 값은 저장 시 기본 설정으로 정규화해야 합니다.");

        File.WriteAllText(store.PreferencePath, "{ broken");
        ExpectThrowsSync<InvalidDataException>(
            () => store.Load(),
            "손상된 설정 JSON은 거부해야 합니다.");

        File.WriteAllText(store.PreferencePath, new string('x', PartyPickerPreferenceStore.MaximumFileLength + 1));
        ExpectThrowsSync<InvalidDataException>(
            () => store.Load(),
            "크기 제한을 초과한 설정 파일은 읽지 않아야 합니다.");

        Console.WriteLine("PASS: Resonator picker sort/filter and preference persistence.");
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void RunFrameChangeTests()
{
    var stableA = new FrameSignature(2, 2, new byte[] { 10, 20, 30, 40 });
    var stableB = new FrameSignature(2, 2, new byte[] { 11, 19, 31, 39 });
    var changed = new FrameSignature(2, 2, new byte[] { 200, 200, 200, 200 });

    Assert(Math.Abs(FrameChangeRules.Difference(stableA, stableB) - 1) < 1e-9,
        "프레임 차이는 셀 절대 차이의 평균이어야 합니다.");
    Assert(FrameChangeRules.IsStable(new[] { stableA, stableB }, 12) &&
        !FrameChangeRules.IsStable(new[] { stableA, changed }, 12) &&
        !FrameChangeRules.IsStable(new[] { stableA }, 12),
        "안정 판정은 두 개 이상 프레임의 연속 차이가 임계값 이하일 때만 참이어야 합니다.");
    Assert(FrameChangeRules.IsNewScreen(stableA, null, 12) &&
        !FrameChangeRules.IsNewScreen(stableB, stableA, 12) &&
        FrameChangeRules.IsNewScreen(changed, stableA, 12),
        "마지막 처리 화면과 충분히 다를 때만 새 화면으로 판단해야 합니다.");

    ExpectThrowsSync<ArgumentException>(
        () => FrameChangeRules.Difference(stableA, new FrameSignature(3, 1, new byte[] { 1, 2, 3 })),
        "크기가 다른 프레임 서명은 비교할 수 없습니다.");
    ExpectThrowsSync<ArgumentException>(
        () => FrameChangeRules.Validate(new FrameSignature(2, 2, new byte[] { 1, 2, 3 })),
        "셀 수가 크기와 다른 서명은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => FrameChangeRules.Validate(new FrameSignature(0, 1, Array.Empty<byte>())),
        "0 크기 서명은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => FrameChangeRules.ValidateThreshold(-1),
        "음수 임계값은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => FrameChangeRules.ValidateThreshold(double.NaN),
        "NaN 임계값은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => FrameChangeRules.ValidateStableSamples(1),
        "안정 샘플 수는 2 이상이어야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => new AutoAssistScanSession(new AutoAssistSettings(StableSamples: 1)),
        "자동 보조 설정은 잘못된 안정 샘플 수를 거부해야 합니다.");

    Console.WriteLine("PASS: Frame change detection rules.");
}

static void RunDomainRuleTests()
{    var searchableEcho = new EchoLibraryRecord
    {
        NameRaw = "Tempest Mephis",
        SetKey = "Sierra Gale",
        MainStat = new EchoStatInput { StatKey = "CRIT_DMG", RawValue = "44.0%", NumericValue = 44.0, Unit = "%" },
        SubStats = new List<EchoStatInput>
        {
            new() { StatKey = "ATK_PERCENT", RawValue = "7.9%", NumericValue = 7.9, Unit = "%" },
            new() { StatKey = "ENERGY_REGEN", RawValue = "12.4%", NumericValue = 12.4, Unit = "%" },
            new() { StatKey = "HEAL_BONUS", RawValue = "10.0%", NumericValue = 10.0, Unit = "%" },
            new() { StatKey = "BASIC_ATK_DMG_BONUS", RawValue = "6.0%", NumericValue = 6.0, Unit = "%" }
        }
    };
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "Tempest") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "sierra gale"),
        "에코 이름과 세트 이름을 대소문자 구분 없이 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "CRIT_DMG") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "44.0%") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "44"),
        "주옵션의 키, 원본 문자열, 숫자 값을 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "ATK_PERCENT") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "7.9%") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "7.9"),
        "부옵션의 키, 원본 문자열, 숫자 값을 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "energy_regen") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "%"),
        "부옵션 키와 단위를 대소문자 구분 없이 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "크리티컬 피해") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "크리티컬피해") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "공명 효율") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "공명효율") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "치유 효과 보너스") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "치유효과보너스"),
        "주옵션·부옵션의 카탈로그 한국어 표시 이름을 공백 유무와 관계없이 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "HEALING_BONUS") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "heal_bonus") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "basic_attack_dmg"),
        "정규 키와 기존 별칭 키를 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "tempestmephis") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "sierragale"),
        "에코 이름과 세트 이름도 공백을 무시하고 검색해야 합니다.");
    Assert(EchoLibrarySearchRules.Matches(searchableEcho, "  Tempest  ") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "") &&
        EchoLibrarySearchRules.Matches(searchableEcho, "   "),
        "검색어 앞뒤 공백은 제거하고 빈 검색어는 전체 항목과 일치해야 합니다.");
    Assert(!EchoLibrarySearchRules.Matches(searchableEcho, "없는 검색어"),
        "검색 대상에 없는 문자열은 일치하지 않아야 합니다.");
    Assert(!EchoLibrarySearchRules.Matches(new EchoLibraryRecord
    {
        NameRaw = "Empty Echo",
        MainStat = new EchoStatInput(),
        SubStats = new List<EchoStatInput>()
    }, "12.4"),
        "다른 에코의 스탯 값이 검색 결과에 섞이면 안 됩니다.");
    var ocrBlock = new OcrTextBlock
    {
        Text = "공격력 1,500",
        Bounds = new TextBounds(10, 20, 120, 24)
    };
    var scanCandidate = new ScanFieldCandidate
    {
        FieldKey = "ATK",
        RawValue = "1,500",
        Bounds = ocrBlock.Bounds,
        Confidence = ocrBlock.Confidence
    };
    Assert(ocrBlock.Confidence is null && scanCandidate.Confidence is null &&
        scanCandidate.Bounds == new TextBounds(10, 20, 120, 24),
        "OCR 엔진이 신뢰도를 제공하지 않으면 모델에서 임의의 점수나 영역 정보를 만들어내면 안 됩니다.");
    Assert((int)ScanScreenType.Unknown == 0 &&
        Enum.IsDefined(ScanScreenType.ResonatorDetails) &&
        Enum.IsDefined(ScanScreenType.EchoDetails) &&
        Enum.IsDefined(ScanScreenType.EchoLoadout),
        "스캔 화면 유형은 미확인 화면을 포함한 명시적인 값으로 구분되어야 합니다.");
    var integerValue = OcrValueParsingRules.ParseNumericValue("1 500");
    Assert(integerValue.Success && integerValue.NumericValue == 1500,
        "OCR 숫자 파서는 공백이 포함된 정수 값을 정규화해야 합니다.");
    var percentValue = OcrValueParsingRules.ParseNumericValue("65.5％");
    Assert(percentValue.Success && percentValue.NumericValue == 65.5 && percentValue.Unit == "%",
        "OCR 숫자 파서는 전각 퍼센트 기호를 정규화해야 합니다.");
    var internationalValue = OcrValueParsingRules.ParseNumericValue("1.234,5");
    Assert(internationalValue.Success && internationalValue.NumericValue == 1234.5,
        "OCR 숫자 파서는 쉼표 소수점과 점 천 단위 형식을 지원해야 합니다.");
    var invariantValue = OcrValueParsingRules.ParseNumericValue("1,234.5");
    Assert(invariantValue.Success && invariantValue.NumericValue == 1234.5,
        "OCR 숫자 파서는 점 소수점과 쉼표 천 단위 형식을 지원해야 합니다.");
    var ambiguousValue = OcrValueParsingRules.ParseNumericValue("1,234");
    Assert(!ambiguousValue.Success && ambiguousValue.NumericValue is null,
        "OCR 숫자 파서는 소수점과 천 단위 구분이 모호한 값을 추측하면 안 됩니다.");
    var invalidValue = OcrValueParsingRules.ParseNumericValue("65..5%");
    Assert(!invalidValue.Success && invalidValue.Error is not null,
        "OCR 숫자 파서는 잘못된 숫자 형식을 오류로 반환해야 합니다.");

    var labelParser = new TheEndOfWandering.Infrastructure.Ocr.LabelValueScanFieldParser();
    var parsedFields = labelParser.Parse(ScanScreenType.ResonatorDetails, new[]
    {
        new OcrTextBlock { Text = "공격력 1 500", Bounds = new TextBounds(0, 0, 100, 20), Confidence = 0.9 },
        new OcrTextBlock { Text = "치명타  확률" , Bounds = new TextBounds(0, 30, 80, 20), Confidence = 0.8 },
        new OcrTextBlock { Text = "65.5％", Bounds = new TextBounds(90, 30, 40, 20), Confidence = 0.95 },
        new OcrTextBlock { Text = "방어력 1,234" },
        new OcrTextBlock { Text = "공명자 정보" },
        new OcrTextBlock { Text = "  " }
    });
    Assert(parsedFields.Count == 3, "라벨-값 파서는 숫자 값이 있는 라벨만 후보로 만들어야 합니다.");
    Assert(parsedFields[0].FieldKey == "공격력" && parsedFields[0].ParsedValue == 1500 &&
        parsedFields[0].Confidence == 0.9 && parsedFields[0].ValidationMessages.Count == 0,
        "한 블록의 라벨과 값을 분리해야 합니다.");
    Assert(parsedFields[1].FieldKey == "치명타 확률" && parsedFields[1].ParsedValue == 65.5 &&
        parsedFields[1].Unit == "%" && parsedFields[1].Bounds == new TextBounds(0, 30, 130, 20) &&
        parsedFields[1].Confidence == 0.8,
        "인접한 라벨/값 블록을 합치고 영역은 합집합, 신뢰도는 최솟값을 사용해야 합니다.");
    Assert(parsedFields[2].ParsedValue is null && parsedFields[2].RawValue == "1,234" &&
        parsedFields[2].ValidationMessages.Count == 1 && parsedFields[2].Confidence is null,
        "모호한 숫자는 원문을 보존하고 값 없이 검증 메시지를 남겨야 합니다.");
    Assert(labelParser.Parse(ScanScreenType.Unknown, new[] { new OcrTextBlock { Text = "공격력 100" } }).Count == 0,
        "미확인 화면에서는 후보를 만들면 안 됩니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(
        () => labelParser.Parse((ScanScreenType)999, new[] { new OcrTextBlock { Text = "공격력 100" } }),
        "정의되지 않은 화면 유형은 OCR 파서에서 거부해야 합니다.");

    var mixedGeometryFields = labelParser.Parse(ScanScreenType.EchoDetails, new[]
    {
        new OcrTextBlock { Text = "공격력", Bounds = new TextBounds(0, 0, 40, 12) },
        new OcrTextBlock { Text = "레벨 80" },
        new OcrTextBlock { Text = "1500", Bounds = new TextBounds(100, 0, 30, 12) },
        new OcrTextBlock { Text = "방어력" },
        new OcrTextBlock { Text = "60" }
    });
    Assert(mixedGeometryFields.Single(x => x.FieldKey == "공격력").ParsedValue == 1500 &&
        mixedGeometryFields.Single(x => x.FieldKey == "방어력").ParsedValue == 60,
        "일부 OCR 블록에만 좌표가 있어도 좌표가 있는 쌍은 기하 정보로, 나머지는 인접 순서로 짝지어야 합니다.");

    var separatedRows = labelParser.Parse(ScanScreenType.EchoDetails, new[]
    {
        new OcrTextBlock { Text = "공격력", Bounds = new TextBounds(0, 0, 40, 12) },
        new OcrTextBlock { Text = "1500", Bounds = new TextBounds(100, 40, 30, 12) }
    });
    Assert(separatedRows.Count == 0,
        "좌표가 모두 있는 라벨과 값이 서로 다른 행이면 입력 순서가 인접해도 짝지으면 안 됩니다.");

    // 샘플: 속성 상세정보 화면 (영상 자막 줄 포함)
    var detailFields = labelParser.Parse(ScanScreenType.ResonatorDetails, new[]
    {
        new OcrTextBlock { Text = "속성 상세정보" },
        new OcrTextBlock { Text = "Lv. 80/80" },
        new OcrTextBlock { Text = "HP 17218" },
        new OcrTextBlock { Text = "공격력 1683" },
        new OcrTextBlock { Text = "방어력 1379" },
        new OcrTextBlock { Text = "공명 효율 100.0%" },
        new OcrTextBlock { Text = "크리티컬 65.8%" },
        new OcrTextBlock { Text = "크리티컬 피해 242.6%" },
        new OcrTextBlock { Text = "어떤 에코 세트가 필요한지" }
    });
    var detailKeys = detailFields.Select(f => OcrStatLabelRules.TryMapStatKey(f.FieldKey, f.Unit)).ToArray();
    Assert(detailKeys.SequenceEqual(new[] { "HP", "ATK", "DEF", "ENERGY_REGEN", "CRIT_RATE", "CRIT_DMG" }),
        "속성 상세정보 샘플의 6개 스탯을 매핑하고 자막/레벨 줄은 무시해야 합니다.");
    Assert(detailFields[5].ParsedValue == 242.6, "크리티컬 피해 값 파싱 실패");

    // 샘플: 에코 상세 (주옵션/부옵션)
    var echoFields = labelParser.Parse(ScanScreenType.EchoDetails, new[]
    {
        new OcrTextBlock { Text = "COST 4" },
        new OcrTextBlock { Text = "+25" },
        new OcrTextBlock { Text = "크리티컬 피해 44.0%" },
        new OcrTextBlock { Text = "공격력 150" },
        new OcrTextBlock { Text = "방어력 60" },
        new OcrTextBlock { Text = "크리티컬 9.3%" },
        new OcrTextBlock { Text = "HP 10.1%" },
        new OcrTextBlock { Text = "방어력 12.8%" },
        new OcrTextBlock { Text = "강공격 피해 보너스 8.6%" }
    });
    var echoKeys = echoFields.Select(f => OcrStatLabelRules.TryMapStatKey(f.FieldKey, f.Unit)).ToArray();
    Assert(echoKeys.SequenceEqual(new string?[] { null, "CRIT_DMG", "ATK", "DEF", "CRIT_RATE", "HP_PCT", "DEF_PCT", "HEAVY_ATK_DMG_BONUS" }),
        "에코 샘플에서 고정값/백분율 키를 구분하고 COST는 스탯으로 매핑하지 않아야 합니다.");
    Assert(OcrStatLabelRules.TryMapStatKey("용융 피해 보너스", "%") == "FUSION_DMG_BONUS" &&
        OcrStatLabelRules.TryMapStatKey("크리티컬", "") is null &&
        OcrStatLabelRules.TryMapStatKey("크리티컬 피해 증가", "%") is null,
        "백분율 누락 및 부분 일치 라벨은 매핑하지 않아야 합니다.");

    // 실제 Tesseract 출력(에코 화면 샘플)의 텍스트와 좌표: 라벨/값이 별도 블록이고 순서가 섞여 있으며 아이콘 잡음이 붙는다.
    var realOcrFields = labelParser.Parse(ScanScreenType.EchoDetails, new[]
    {
        new OcrTextBlock { Text = "9 HP", Bounds = new TextBounds(151, 87, 41, 13) },
        new OcrTextBlock { Text = "※ 공격력", Bounds = new TextBounds(150, 111, 60, 15) },
        new OcrTextBlock { Text = "슈 크리티컬", Bounds = new TextBounds(151, 185, 73, 16) },
        new OcrTextBlock { Text = "36.3%", Bounds = new TextBounds(370, 187, 48, 13) },
        new OcrTextBlock { Text = "@", Bounds = new TextBounds(531, 418, 13, 13) },
        new OcrTextBlock { Text = "공명효율", Bounds = new TextBounds(555, 419, 51, 13) },
        new OcrTextBlock { Text = "47.9%", Bounds = new TextBounds(753, 420, 38, 10) },
        new OcrTextBlock { Text = "7525", Bounds = new TextBounds(380, 87, 38, 13) },
        new OcrTextBlock { Text = "756", Bounds = new TextBounds(388, 111, 30, 13) },
        new OcrTextBlock { Text = "12/12", Bounds = new TextBounds(1000, 140, 40, 13) }
    });
    var realMapped = realOcrFields.ToDictionary(f => OcrStatLabelRules.TryMapStatKey(f.FieldKey, f.Unit) ?? f.FieldKey, f => f.ParsedValue);
    Assert(realMapped.GetValueOrDefault("HP") == 7525 && realMapped.GetValueOrDefault("ATK") == 756 &&
        realMapped.GetValueOrDefault("CRIT_RATE") == 36.3 && realMapped.GetValueOrDefault("ENERGY_REGEN") == 47.9,
        "좌표 기준으로 같은 행의 라벨/값을 짝짓고, 아이콘 블록보다 가까운 실제 라벨에 값을 붙여야 합니다.");
    // 사용자 제공 919x513 에코 장착 화면 캡처의 오른쪽 스탯 패널(2026-12-14).
    // 라벨과 값은 서로 떨어진 OCR 블록으로 들어오며, 메인 옵션과 부옵션이 세로로 이어진다.
    var equippedEchoPanel = labelParser.Parse(ScanScreenType.EchoDetails, new[]
    {
        new OcrTextBlock { Text = "COST 4", Bounds = new TextBounds(716, 100, 48, 14) },
        new OcrTextBlock { Text = "+25", Bounds = new TextBounds(716, 109, 20, 13) },
        new OcrTextBlock { Text = "방어력", Bounds = new TextBounds(716, 118, 30, 14) },
        new OcrTextBlock { Text = "41.8%", Bounds = new TextBounds(856, 120, 34, 11) },
        new OcrTextBlock { Text = "공격력", Bounds = new TextBounds(716, 137, 30, 12) },
        new OcrTextBlock { Text = "150", Bounds = new TextBounds(870, 138, 20, 11) },
        new OcrTextBlock { Text = "크리티컬 피해", Bounds = new TextBounds(709, 157, 80, 13) },
        new OcrTextBlock { Text = "12.6%", Bounds = new TextBounds(858, 158, 32, 10) },
        new OcrTextBlock { Text = "HP", Bounds = new TextBounds(710, 174, 20, 10) },
        new OcrTextBlock { Text = "8.6%", Bounds = new TextBounds(863, 174, 27, 10) },
        new OcrTextBlock { Text = "공격력", Bounds = new TextBounds(709, 190, 29, 11) },
        new OcrTextBlock { Text = "7.9%", Bounds = new TextBounds(864, 190, 26, 10) },
        new OcrTextBlock { Text = "방어력", Bounds = new TextBounds(709, 205, 29, 11) },
        new OcrTextBlock { Text = "9.0%", Bounds = new TextBounds(862, 205, 28, 10) },
        new OcrTextBlock { Text = "공명 효율", Bounds = new TextBounds(709, 221, 42, 12) },
        new OcrTextBlock { Text = "12.4%", Bounds = new TextBounds(858, 221, 32, 10) },
        new OcrTextBlock { Text = "에코 어빌리티", Bounds = new TextBounds(709, 245, 70, 14) }
    });
    var equippedEchoKeys = equippedEchoPanel
        .Select(f => (Key: OcrStatLabelRules.TryMapStatKey(f.FieldKey, f.Unit), f.ParsedValue))
        .Where(f => f.Key is not null)
        .ToArray();
    Assert(equippedEchoKeys.Length == 7 &&
        equippedEchoKeys[0] == ("DEF_PCT", 41.8) &&
        equippedEchoKeys[1] == ("ATK", 150) &&
        equippedEchoKeys[2] == ("CRIT_DMG", 12.6) &&
        equippedEchoKeys[3] == ("HP_PCT", 8.6) &&
        equippedEchoKeys[4] == ("ATK_PCT", 7.9) &&
        equippedEchoKeys[5] == ("DEF_PCT", 9.0) &&
        equippedEchoKeys[6] == ("ENERGY_REGEN", 12.4),
        "사용자 제공 에코 장착 화면의 메인 옵션 1개와 부옵션 6개를 각각 올바른 값으로 파싱해야 합니다.");
    var competingPairs = labelParser.Parse(ScanScreenType.EchoDetails, new[]
    {
        new OcrTextBlock { Text = "첫 번째 라벨", Bounds = new TextBounds(0, 0, 10, 10) },
        new OcrTextBlock { Text = "두 번째 라벨", Bounds = new TextBounds(15, 0, 10, 10) },
        new OcrTextBlock { Text = "100", Bounds = new TextBounds(25, 0, 5, 10) },
        new OcrTextBlock { Text = "200", Bounds = new TextBounds(40, 0, 5, 10) }
    });
    Assert(competingPairs.Count == 2 &&
        competingPairs.Single(x => x.FieldKey == "첫 번째 라벨").RawValue == "200" &&
        competingPairs.Single(x => x.FieldKey == "두 번째 라벨").RawValue == "100",
        "OCR 라벨/값 짝짓기에서 이미 사용된 값 후보를 건너뛰어도 라벨이 소모되지 않아야 합니다.");
    Assert(OcrStatLabelRules.TryMapStatKey("© HP", "") == "HP" &&
        OcrStatLabelRules.TryMapStatKey("& 용용피해보너스", "%") == "FUSION_DMG_BONUS" &&
        OcrStatLabelRules.TryMapStatKey("크리티컬 피해", "") is null &&
        OcrStatLabelRules.TryMapStatKey("공명 해방 피해 보너스", "%") == "LIBERATION_DMG_BONUS",
        "아이콘 잡음은 제거하되 실제 단어를 버려 다른 스탯으로 매핑하면 안 됩니다.");

    Assert(BuildRules.ValidateDraft(1, 90, 6, 2, "Manual",
        new[] { new BuildStatInput { StatKey = "ATK", NumericValue = 100 } }).Count == 1,
        "BuildRules 정상 입력 검증 실패");
    Assert(BuildRules.ValidateDraft(1, null, null, null, "Imported", null).Count == 0,
        "BuildRules 빈 스탯 검증 실패");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => BuildRules.ValidateDraft(0, 90, 6, 2, "Manual", null), "공명자 ID 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => BuildRules.ValidateDraft(1, 90, 6, 2, "Unknown", null), "수집 방식 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => BuildRules.ValidateDraft(1, 90, 6, 2, "Manual", new[]
    {
        new BuildStatInput { StatKey = "ATK", NumericValue = 1 },
        new BuildStatInput { StatKey = "atk", NumericValue = 2 }
    }), "중복 빌드 스탯 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => BuildRules.ValidateDraft(1, 90, 6, 2, "Manual",
        new[] { new BuildStatInput { StatKey = "ATK", NumericValue = double.NaN } }), "NaN 빌드 스탯 검증 실패");

    Assert(EchoRules.ValidateSlot(1, 1, "  Echo  ", 4, 25,
        new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44 }, null) == "Echo",
        "EchoRules 이름 정리 검증 실패");
    Assert(EchoRules.ValidateSlot(1, 5, "Last", 0, 0,
        new EchoStatInput { StatKey = "ATK", RawValue = "100" }, null) == "Last",
        "EchoRules 경계 슬롯 검증 실패");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => EchoRules.ValidateSlot(1, 0, "Echo", 3, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }, null), "슬롯 하한 검증 실패");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => EchoRules.ValidateSlot(1, 6, "Echo", 3, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }, null), "슬롯 상한 검증 실패");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => EchoRules.ValidateSlot(1, 1, "Echo", 5, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }, null), "코스트 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => EchoRules.ValidateSlot(1, 1, "Echo", 3, 20, null!, null), "주옵션 null 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => EchoRules.ValidateSlot(1, 1, "Echo", 3, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }, new EchoStatInput[] { null! }), "부옵션 null 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => EchoRules.ValidateSlot(1, 1, "Echo", 3, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 }, new[]
        {
            new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = 5 },
            new EchoStatInput { StatKey = "crit_rate", NumericValue = 6 }
        }), "중복 부옵션 검증 실패");
    ExpectThrowsSync<ArgumentException>(() => EchoRules.ValidateSlot(1, 1, "Echo", 3, 20,
        new EchoStatInput { StatKey = "ATK", NumericValue = 1 },
        new[] { new EchoStatInput { StatKey = "CRIT_RATE", NumericValue = double.PositiveInfinity } }), "무한대 부옵션 검증 실패");
    var metadataComparison = BuildMetadataComparisonRules.Compare(
        new BuildRecord { GameVersion = "3.1", Level = 90, Ascension = 6, ResonanceChain = 2 },
        new BuildRecord { GameVersion = "3.0", Level = 90, Ascension = 5, ResonanceChain = 2 });
    Assert(metadataComparison.Count == 4, "빌드 메타데이터 비교는 네 항목을 모두 포함해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => BuildMetadataComparisonRules.Compare(
        new BuildRecord { Level = 0 },
        new BuildRecord()), "빌드 메타데이터 비교는 잘못된 레벨을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => BuildMetadataComparisonRules.Compare(
        new BuildRecord(),
        new BuildRecord { ResonanceChain = -1 }), "빌드 메타데이터 비교는 음수 공명 체인을 거부해야 합니다.");
    Assert(metadataComparison.Single(x => x.Field == "게임 버전").Result == "값 차이" &&
        metadataComparison.Single(x => x.Field == "레벨").Result == "일치" &&
        metadataComparison.Single(x => x.Field == "돌파").Result == "값 차이" &&
        metadataComparison.Single(x => x.Field == "공명 체인").Result == "일치",
        "빌드 메타데이터 비교 결과가 올바르지 않습니다.");

    var echoComparison = BuildEchoComparisonRules.Compare(
        new[]
        {
            new EchoSlotRecord
            {
                SlotIndex = 1, NameRaw = "Echo A", Cost = 4, SetKey = "Sierra", Level = 25,
                MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
                SubStats = new List<EchoStatInput> { new() { StatKey = "ATK", NumericValue = 10, DisplayOrder = 0 } }
            }
        },
        new[]
        {
            new EchoSlotRecord
            {
                SlotIndex = 1, NameRaw = "Echo A", Cost = 4, SetKey = "Sierra", Level = 25,
                MainStat = new EchoStatInput { StatKey = "CRIT_DMG", NumericValue = 44, Unit = "%" },
                SubStats = new List<EchoStatInput> { new() { StatKey = "ATK", NumericValue = 10, DisplayOrder = 0 } }
            },
            new EchoSlotRecord { SlotIndex = 2, NameRaw = "Echo B", Cost = 3 }
        });
    Assert(echoComparison.Count == 5 && echoComparison[0].Result == "일치" &&
        echoComparison[1].Result == "비교 빌드에만 존재" &&
        echoComparison[2].Result == "비어 있음",
        "에코 비교는 5개 슬롯의 일치/한쪽 존재/빈 슬롯을 구분해야 합니다.");
    var changedEchoComparison = BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 1, NameRaw = "Echo A", Cost = 4 } },
        new[] { new EchoSlotRecord { SlotIndex = 1, NameRaw = "Echo A", Cost = 3 } });
    Assert(changedEchoComparison[0].Result == "값 차이",
        "에코의 코스트가 다르면 값 차이로 표시해야 합니다.");
    var whitespaceEchoKeyComparison = BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord
        {
            SlotIndex = 1, NameRaw = "Echo A",
            MainStat = new EchoStatInput { StatKey = " ATK ", NumericValue = 100 },
            SubStats = new List<EchoStatInput> { new() { StatKey = " CRIT_RATE ", NumericValue = 5 } }
        } },
        new[] { new EchoSlotRecord
        {
            SlotIndex = 1, NameRaw = "Echo A",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
            SubStats = new List<EchoStatInput> { new() { StatKey = "CRIT_RATE", NumericValue = 5 } }
        } });
    Assert(whitespaceEchoKeyComparison[0].Result == "일치",
        "에코 스탯 키 앞뒤 공백은 비교 결과에 영향을 주지 않아야 합니다.");

    var comparison = BuildStatComparisonRules.Compare(
        new[]
        {
            new BuildStatInput { StatKey = "ATK", NumericValue = 1500 },
            new BuildStatInput { StatKey = "CRIT_RATE", NumericValue = 65.5, Unit = "%" },
            new BuildStatInput { StatKey = "HP", NumericValue = 1000 }
        },
        new[]
        {
            new BuildStatInput { StatKey = "ATK", NumericValue = 1600 },
            new BuildStatInput { StatKey = "CRIT_RATE", NumericValue = 65.5, Unit = "%" },
            new BuildStatInput { StatKey = "DEF", NumericValue = 500 }
        });
    Assert(comparison.Count == 4, "스탯 비교는 양쪽 기록의 모든 키를 포함해야 합니다.");
    Assert(comparison.Single(x => x.StatKey == "ATK").Result == "값 차이",
        "서로 다른 숫자 스탯은 값 차이로 표시해야 합니다.");
    Assert(comparison.Single(x => x.StatKey == "CRIT_RATE").Result == "일치",
        "같은 숫자와 단위의 스탯은 일치로 표시해야 합니다.");
    var whitespaceKeyComparison = BuildStatComparisonRules.Compare(
        new[] { new BuildStatInput { StatKey = " ATK ", NumericValue = 1500 } },
        new[] { new BuildStatInput { StatKey = "ATK", NumericValue = 1500 } });
    Assert(whitespaceKeyComparison.Count == 1 &&
        whitespaceKeyComparison[0].StatKey == "ATK" &&
        whitespaceKeyComparison[0].Result == "일치",
        "스탯 키 앞뒤 공백은 비교 결과에 영향을 주지 않아야 합니다.");
    Assert(comparison.Single(x => x.StatKey == "HP").Result == "확정 빌드에 없음" &&
        comparison.Single(x => x.StatKey == "DEF").Result == "가져온 기록에 없음",
        "한쪽에만 존재하는 스탯은 각각 구분해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildStatComparisonRules.Compare(
        new[] { new BuildStatInput { StatKey = "ATK" }, new BuildStatInput { StatKey = "atk" } },
        Array.Empty<BuildStatInput>()), "비교 입력의 중복 스탯 키는 명확한 검증 오류로 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildStatComparisonRules.Compare(
        new[] { new BuildStatInput { StatKey = " " } },
        Array.Empty<BuildStatInput>()), "비교 입력의 빈 스탯 키는 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildStatComparisonRules.Compare(
        new[] { new BuildStatInput { StatKey = "ATK", NumericValue = double.NaN } },
        Array.Empty<BuildStatInput>()), "비교 입력의 비정상 숫자는 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 6, NameRaw = "Invalid" } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 1~5 범위 밖의 슬롯을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 1, NameRaw = " " } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 빈 이름을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 1, NameRaw = "Echo", Cost = 5 } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 잘못된 코스트를 거부해야 합니다.");
    ExpectThrowsSync<ArgumentOutOfRangeException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 1, NameRaw = "Echo", Level = -1 } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 음수 레벨을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 1 }, new EchoSlotRecord { SlotIndex = 1 } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 중복 슬롯을 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord { SlotIndex = 1, NameRaw = "Echo", MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = double.PositiveInfinity } } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 비정상 스탯 숫자를 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord
        {
            SlotIndex = 1, NameRaw = "Echo",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
            SubStats = new List<EchoStatInput>
            {
                new() { StatKey = "CRIT_RATE", NumericValue = 5 },
                new() { StatKey = "crit_rate", NumericValue = 6 }
            }
        } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 중복 부옵션 키를 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => BuildEchoComparisonRules.Compare(
        new[] { new EchoSlotRecord
        {
            SlotIndex = 1, NameRaw = "Echo",
            MainStat = new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
            SubStats = new List<EchoStatInput> { new() { StatKey = "atk", NumericValue = 5 } }
        } },
        Array.Empty<EchoSlotRecord>()), "에코 비교는 주옵션과 부옵션의 중복 키를 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(() => EchoRules.ValidateSlot(
        1, 1, "Echo", 4, 25,
        new EchoStatInput { StatKey = "ATK", NumericValue = 100 },
        new[] { new EchoStatInput { StatKey = " atk ", NumericValue = 5 } }),
        "에코 도메인 규칙은 대소문자와 공백만 다른 주옵션/부옵션 중복 키를 거부해야 합니다.");
    Console.WriteLine("PASS: Domain BuildRules and EchoRules validation.");
}

static void RunApplicationDataPathTests()
{
    var localRoot = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.DataPathTests", "local");
    var expectedDefaultDirectory = Path.GetFullPath(Path.Combine(localRoot, "TheEndOfWandering"));
    var defaults = ApplicationDataPaths.Resolve(Array.Empty<string>(), localRoot);
    Assert(defaults.DataDirectory == expectedDefaultDirectory &&
        defaults.DatabasePath == Path.Combine(expectedDefaultDirectory, "wandering.db"),
        "기본 데이터 경로는 실행 파일 폴더가 아닌 LocalAppData 아래에 있어야 합니다.");

    var customDirectory = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.DataPathTests", "custom");
    var custom = ApplicationDataPaths.Resolve(new[] { "--data-directory", customDirectory }, localRoot);
    Assert(custom.DataDirectory == Path.GetFullPath(customDirectory) &&
        custom.DatabasePath == Path.Combine(Path.GetFullPath(customDirectory), "wandering.db"),
        "--data-directory는 데이터 루트와 기본 DB 경로를 함께 변경해야 합니다.");

    var customDatabase = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.DataPathTests", "isolated.db");
    var databaseOnly = ApplicationDataPaths.Resolve(new[] { "--database", customDatabase }, localRoot);
    Assert(databaseOnly.DataDirectory == expectedDefaultDirectory &&
        databaseOnly.DatabasePath == Path.GetFullPath(customDatabase),
        "기존 --database 옵션은 데이터 루트와 독립적으로 DB 파일만 변경해야 합니다.");

    var both = ApplicationDataPaths.Resolve(
        new[] { "--data-directory", customDirectory, $"--database={customDatabase}" }, localRoot);
    Assert(both.DataDirectory == Path.GetFullPath(customDirectory) &&
        both.DatabasePath == Path.GetFullPath(customDatabase),
        "--data-directory와 --database를 함께 지정하면 명시적 DB 파일 경로가 우선해야 합니다.");

    var relative = ApplicationDataPaths.Resolve(new[] { "--data-directory=relative-data" }, localRoot);
    Assert(relative.DataDirectory == Path.GetFullPath("relative-data"),
        "상대 경로 옵션은 현재 작업 디렉터리를 기준으로 절대 경로로 정규화해야 합니다.");

    ExpectThrowsSync<ArgumentException>(
        () => ApplicationDataPaths.Resolve(new[] { "--data-directory" }, localRoot),
        "데이터 디렉터리 경로가 빠진 옵션은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => ApplicationDataPaths.Resolve(new[] { "--database=" }, localRoot),
        "빈 DB 경로는 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => ApplicationDataPaths.Resolve(new[] { "--data-directory", "one", "--data-directory=two" }, localRoot),
        "중복 데이터 디렉터리 옵션은 거부해야 합니다.");
    ExpectThrowsSync<ArgumentException>(
        () => ApplicationDataPaths.Resolve(new[] { "--database", "one.db", "--database=two.db" }, localRoot),
        "중복 DB 경로 옵션은 거부해야 합니다.");

    Console.WriteLine("PASS: WPF application data path resolution and startup options.");
}

static async Task RunEchoWeightProfileStoreTestsAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.WeightProfileTests", Guid.NewGuid().ToString("N"));
    var profile = "CRIT_RATE=2\nCRIT_DMG=1.25;ATK_PCT=-0.5";
    try
    {
        var store = new EchoWeightProfileStore(root);
        Assert(await store.LoadAsync() is null,
            "저장된 가중치 프로필이 없으면 null을 반환해야 합니다.");

        await store.SaveAsync(profile);
        Assert(await store.LoadAsync() == profile,
            "가중치 프로필은 저장 후 원문 형식 그대로 복원되어야 합니다.");
        Assert(File.Exists(Path.Combine(root, "echo-weight-profile.txt")),
            "가중치 프로필은 애플리케이션 데이터 폴더에 저장해야 합니다.");

        await ExpectThrows<FormatException>(
            () => store.SaveAsync("ATK=NaN"),
            "유효하지 않은 가중치 프로필은 저장하면 안 됩니다.");
        Assert(await store.LoadAsync() == profile,
            "잘못된 프로필 저장 시 기존의 유효한 프로필을 보존해야 합니다.");

        await ExpectThrows<ArgumentOutOfRangeException>(
            () => store.SaveAsync(new string('x', EchoWeightProfileStore.MaximumProfileLength + 1)),
            "최대 크기를 초과하는 가중치 프로필은 저장하면 안 됩니다.");

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => store.SaveAsync("ATK=1", cancellation.Token),
            "취소된 저장 요청은 파일을 변경하면 안 됩니다.");
        Assert(await store.LoadAsync() == profile,
            "취소된 저장 요청은 기존 프로필을 보존해야 합니다.");

        await File.WriteAllTextAsync(Path.Combine(root, "echo-weight-profile.txt"), "ATK=NaN");
        await ExpectThrows<FormatException>(
            () => store.LoadAsync(),
            "손상되거나 잘못된 저장 프로필은 불러오지 않아야 합니다.");

        await File.WriteAllBytesAsync(
            Path.Combine(root, "echo-weight-profile.txt"),
            new byte[] { 0x41, 0xC3, 0x28 });
        await ExpectThrows<System.Text.DecoderFallbackException>(
            () => store.LoadAsync(),
            "잘못된 UTF-8 바이트가 포함된 저장 파일은 거부해야 합니다.");

        await ExpectThrows<System.Text.EncoderFallbackException>(
            () => store.SaveAsync("ATK=\uD800"),
            "잘못된 UTF-16 문자가 포함된 프로필은 저장하면 안 됩니다.");

        await File.WriteAllTextAsync(
            Path.Combine(root, "echo-weight-profile.txt"),
            new string('x', EchoWeightProfileStore.MaximumProfileLength + 1));
        await ExpectThrows<InvalidDataException>(
            () => store.LoadAsync(),
            "크기 제한을 초과한 저장 파일은 읽지 않아야 합니다.");

        Console.WriteLine("PASS: Echo weight profile persistence and validation.");
    }
    finally
    {
        try { Directory.Delete(root, true); } catch { }
    }
}

static async Task RunPartyPresetTestsAsync(
    DatabaseInitializer database, long resonatorId, long buildId, long otherResonatorId)
{
    var useCases = new PartyPresetUseCases(new PartyPresetRepository(database));
    var members = new[]
    {
        new PartyPresetMember { SlotIndex = 1, ResonatorId = resonatorId, BuildId = buildId },
        new PartyPresetMember { SlotIndex = 2 },
        new PartyPresetMember { SlotIndex = 3 }
    };

    var presetId = await useCases.CreateAsync("  테스트 파티  ", "  첫 번째 설명  ", members);
    var saved = (await useCases.GetAllAsync()).Single(x => x.Id == presetId);
    Assert(saved.Name == "테스트 파티" && saved.Description == "첫 번째 설명" &&
        saved.Members.Count == 3 && saved.Members[0].SlotIndex == 1 &&
        saved.Members[0].ResonatorId == resonatorId && saved.Members[0].BuildId == buildId &&
        saved.Members[0].ResonatorName == "Integration Resonator" &&
        saved.Members[1].ResonatorId is null && saved.Members[2].ResonatorId is null,
        "파티 프리셋은 이름, 설명, 순서가 있는 세 슬롯과 빈 슬롯을 함께 저장해야 합니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var crossBuild = connection.CreateCommand();
        crossBuild.CommandText = """
            UPDATE PartyPresetMembers
            SET ResonatorId = $otherResonatorId, BuildId = $buildId
            WHERE PresetId = $presetId AND SlotIndex = 2;
            """;
        crossBuild.Parameters.AddWithValue("$otherResonatorId", otherResonatorId);
        crossBuild.Parameters.AddWithValue("$buildId", buildId);
        crossBuild.Parameters.AddWithValue("$presetId", presetId);
        await ExpectThrows<SqliteException>(() => crossBuild.ExecuteNonQueryAsync(),
            "SQLite 트리거도 다른 공명자의 빌드 연결을 차단해야 합니다.");

        await using var duplicateResonator = connection.CreateCommand();
        duplicateResonator.CommandText = """
            UPDATE PartyPresetMembers
            SET ResonatorId = $resonatorId
            WHERE PresetId = $presetId AND SlotIndex = 2;
            """;
        duplicateResonator.Parameters.AddWithValue("$resonatorId", resonatorId);
        duplicateResonator.Parameters.AddWithValue("$presetId", presetId);
        await ExpectThrows<SqliteException>(() => duplicateResonator.ExecuteNonQueryAsync(),
            "SQLite 고유 인덱스도 파티 내 공명자 중복을 차단해야 합니다.");
    }

    await useCases.UpdateAsync(presetId, "수정된 파티", null, members);
    var updated = (await useCases.GetAllAsync()).Single(x => x.Id == presetId);
    Assert(updated.Name == "수정된 파티" && updated.Description is null,
        "파티 프리셋을 기존 ID로 수정하고 선택적 설명을 비울 수 있어야 합니다.");

    var invalidBuildMembers = new[]
    {
        new PartyPresetMember { SlotIndex = 1, ResonatorId = otherResonatorId, BuildId = buildId },
        new PartyPresetMember { SlotIndex = 2 },
        new PartyPresetMember { SlotIndex = 3 }
    };
    await ExpectThrows<InvalidOperationException>(
        () => useCases.UpdateAsync(presetId, "저장되면 안 되는 이름", "invalid", invalidBuildMembers),
        "다른 공명자의 빌드를 파티 슬롯에 연결하면 거부해야 합니다.");
    var afterRejectedUpdate = (await useCases.GetAllAsync()).Single(x => x.Id == presetId);
    Assert(afterRejectedUpdate.Name == "수정된 파티" && afterRejectedUpdate.Description is null &&
        afterRejectedUpdate.Members[0].ResonatorId == resonatorId,
        "잘못된 빌드 참조로 업데이트가 실패하면 기존 프리셋과 슬롯을 보존해야 합니다.");

    var duplicateMembers = new[]
    {
        new PartyPresetMember { SlotIndex = 1, ResonatorId = resonatorId },
        new PartyPresetMember { SlotIndex = 2, ResonatorId = resonatorId },
        new PartyPresetMember { SlotIndex = 3 }
    };
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("중복 파티", null, duplicateMembers),
        "같은 공명자를 한 파티에 중복 배치하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("잘못된 슬롯", null, members.Take(2).ToArray()),
        "파티 슬롯 세 개가 모두 전달되지 않으면 저장하면 안 됩니다.");

    using (var cancelledCreate = new System.Threading.CancellationTokenSource())
    {
        cancelledCreate.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => useCases.CreateAsync("취소된 파티", null, members, cancelledCreate.Token),
            "취소된 파티 생성은 데이터베이스를 변경하지 않아야 합니다.");
    }
    Assert((await useCases.GetAllAsync()).All(x => x.Name != "취소된 파티"),
        "취소된 파티 생성은 새 프리셋을 남기면 안 됩니다.");

    using (var cancelledUpdate = new System.Threading.CancellationTokenSource())
    {
        cancelledUpdate.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => useCases.UpdateAsync(presetId, "취소된 수정", null, members, cancelledUpdate.Token),
            "취소된 파티 수정은 기존 데이터를 보존해야 합니다.");
    }
    Assert((await useCases.GetAllAsync()).Single(x => x.Id == presetId).Name == "수정된 파티",
        "취소된 파티 수정은 기존 이름을 변경하면 안 됩니다.");

    using (var cancelledDelete = new System.Threading.CancellationTokenSource())
    {
        cancelledDelete.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => useCases.DeleteAsync(presetId, cancelledDelete.Token),
            "취소된 파티 삭제는 기존 데이터를 보존해야 합니다.");
    }
    Assert((await useCases.GetAllAsync()).Any(x => x.Id == presetId),
        "취소된 파티 삭제는 프리셋을 제거하면 안 됩니다.");

    await useCases.DeleteAsync(presetId);
    Assert((await useCases.GetAllAsync()).All(x => x.Id != presetId),
        "파티 프리셋 삭제는 해당 프리셋을 제거해야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => useCases.DeleteAsync(presetId),
        "존재하지 않는 파티 프리셋을 다시 삭제하면 명시적으로 실패해야 합니다.");

    Console.WriteLine("PASS: Party preset CRUD, three-slot validation, and build ownership.");
}

static async Task RunSimulationPlanTestsAsync(
    DatabaseInitializer database, long resonatorId, long otherResonatorId)
{
    var partyUseCases = new PartyPresetUseCases(new PartyPresetRepository(database));
    var partyPresetId = await partyUseCases.CreateAsync("시뮬레이션 파티", null, new[]
    {
        new PartyPresetMember { SlotIndex = 1, ResonatorId = resonatorId },
        new PartyPresetMember { SlotIndex = 2, ResonatorId = otherResonatorId },
        new PartyPresetMember { SlotIndex = 3 }
    });

    var useCases = new SimulationPlanUseCases(new SimulationPlanRepository(database));
    var planId = await useCases.CreateAsync("  첫 계획  ", "  메모  ", partyPresetId, new[]
    {
        new SimulationStep
        {
            StepOrder = 2, ResonatorId = otherResonatorId, UserEnteredScore = 500, UserNote = "  두 번째  "
        },
        new SimulationStep
        {
            StepOrder = 1, ResonatorId = resonatorId, UserEnteredScore = 1234.5, UserNote = "  첫 단계  "
        }
    });
    var saved = (await useCases.GetAllAsync()).Single(x => x.Id == planId);
    Assert(saved.Name == "첫 계획" && saved.UserNote == "메모" &&
        saved.PartyPresetId == partyPresetId && saved.PartyPresetName == "시뮬레이션 파티" &&
        saved.Steps.Count == 2 && saved.Steps[0].StepOrder == 1 &&
        saved.Steps[0].ResonatorId == resonatorId && saved.Steps[0].ResonatorName == "Integration Resonator" &&
        saved.Steps[0].UserEnteredScore == 1234.5 && saved.Steps[0].UserNote == "첫 단계" &&
        saved.Steps[1].StepOrder == 2 && saved.Steps[1].ResonatorId == otherResonatorId &&
        saved.Steps[1].UserEnteredScore == 500 && saved.Steps[1].UserNote == "두 번째",
        "시뮬레이션 계획은 이름, 메모, 연결 파티, 순서가 정렬된 단계와 직접 입력 점수를 저장해야 합니다.");

    await useCases.UpdateAsync(planId, "수정 계획", null, null, new[]
    {
        new SimulationStep { StepOrder = 1, ResonatorId = otherResonatorId },
        new SimulationStep { StepOrder = 2, ResonatorId = resonatorId, UserEnteredScore = 99.25, UserNote = "갱신" }
    });
    var updated = (await useCases.GetAllAsync()).Single(x => x.Id == planId);
    Assert(updated.Name == "수정 계획" && updated.UserNote is null && updated.PartyPresetId is null &&
        updated.PartyPresetName is null && updated.Steps.Count == 2 &&
        updated.Steps[0].StepOrder == 1 && updated.Steps[0].ResonatorId == otherResonatorId &&
        updated.Steps[0].UserEnteredScore is null &&
        updated.Steps[1].StepOrder == 2 && updated.Steps[1].ResonatorId == resonatorId &&
        updated.Steps[1].UserEnteredScore == 99.25 && updated.Steps[1].UserNote == "갱신",
        "계획 수정은 단계 순서, 점수, 메모와 파티 연결을 함께 교체해야 합니다.");

    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("빈 단계", null, null, Array.Empty<SimulationStep>()),
        "단계가 없는 시뮬레이션 계획은 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("중복 순서", null, null, new[]
        {
            new SimulationStep { StepOrder = 1 }, new SimulationStep { StepOrder = 1 }
        }),
        "같은 단계 순서가 중복된 계획은 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("순서 누락", null, null, new[]
        {
            new SimulationStep { StepOrder = 1 }, new SimulationStep { StepOrder = 3 }
        }),
        "단계 순서는 1번부터 빠짐없이 이어져야 합니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("너무 긴 계획", null, null,
            Enumerable.Range(1, SimulationPlanUseCases.MaxSteps + 1)
                .Select(order => new SimulationStep { StepOrder = order }).ToArray()),
        "최대 단계 수를 넘은 계획은 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("NaN 점수", null, null, new[]
        {
            new SimulationStep { StepOrder = 1, UserEnteredScore = double.NaN }
        }),
        "NaN 점수는 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("무한 점수", null, null, new[]
        {
            new SimulationStep { StepOrder = 1, UserEnteredScore = double.PositiveInfinity }
        }),
        "무한대 점수는 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentException>(
        () => useCases.CreateAsync("   ", null, null, new[] { new SimulationStep { StepOrder = 1 } }),
        "공백 계획 이름은 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.CreateAsync(new string('x', SimulationPlanUseCases.MaxNameLength + 1), null, null,
            new[] { new SimulationStep { StepOrder = 1 } }),
        "80자를 넘는 계획 이름은 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.CreateAsync("긴 메모", new string('x', SimulationPlanUseCases.MaxPlanNoteLength + 1), null,
            new[] { new SimulationStep { StepOrder = 1 } }),
        "최대 길이를 넘는 계획 메모는 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.CreateAsync("긴 단계 메모", null, null, new[]
        {
            new SimulationStep
            {
                StepOrder = 1, UserNote = new string('x', SimulationPlanUseCases.MaxStepNoteLength + 1)
            }
        }),
        "최대 길이를 넘는 단계 메모는 저장하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.CreateAsync("잘못된 파티", null, 0, new[] { new SimulationStep { StepOrder = 1 } }),
        "파티 프리셋 ID가 양수가 아니면 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.CreateAsync("잘못된 공명자", null, null, new[]
        {
            new SimulationStep { StepOrder = 1, ResonatorId = 0 }
        }),
        "공명자 ID가 양수가 아니면 거부해야 합니다.");

    await ExpectThrows<InvalidOperationException>(
        () => useCases.UpdateAsync(planId, "거부된 수정", "실패", null, new[]
        {
            new SimulationStep { StepOrder = 1, ResonatorId = 999_999 }
        }),
        "존재하지 않는 공명자를 참조하는 단계는 저장하면 안 됩니다.");
    await ExpectThrows<InvalidOperationException>(
        () => useCases.UpdateAsync(planId, "거부된 수정", "실패", 999_999,
            new[] { new SimulationStep { StepOrder = 1, ResonatorId = resonatorId } }),
        "존재하지 않는 파티 프리셋을 연결하면 저장하면 안 됩니다.");
    var afterRejected = (await useCases.GetAllAsync()).Single(x => x.Id == planId);
    Assert(afterRejected.Name == "수정 계획" && afterRejected.UserNote is null &&
        afterRejected.Steps.Count == 2 && afterRejected.Steps[1].UserEnteredScore == 99.25,
        "잘못된 참조로 수정이 실패하면 기존 계획과 단계를 보존해야 합니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var duplicateOrder = connection.CreateCommand();
        duplicateOrder.CommandText = """
            INSERT INTO SimulationSteps (SimulationPlanId, StepOrder, ResonatorId, UserEnteredScore, UserNote)
            VALUES ($planId, 1, NULL, NULL, NULL);
            """;
        duplicateOrder.Parameters.AddWithValue("$planId", planId);
        await ExpectThrows<SqliteException>(() => duplicateOrder.ExecuteNonQueryAsync(),
            "SQLite 고유 제약도 계획 내 단계 순서 중복을 차단해야 합니다.");

        await using var invalidOrder = connection.CreateCommand();
        invalidOrder.CommandText = """
            INSERT INTO SimulationSteps (SimulationPlanId, StepOrder, ResonatorId, UserEnteredScore, UserNote)
            VALUES ($planId, 21, NULL, NULL, NULL);
            """;
        invalidOrder.Parameters.AddWithValue("$planId", planId);
        await ExpectThrows<SqliteException>(() => invalidOrder.ExecuteNonQueryAsync(),
            "SQLite CHECK 제약도 허용 범위를 벗어난 단계 순서를 차단해야 합니다.");

        await using var abortTrigger = connection.CreateCommand();
        abortTrigger.CommandText = """
            CREATE TRIGGER TR_Test_SimulationSteps_Abort
            BEFORE INSERT ON SimulationSteps
            WHEN NEW.StepOrder = 2
            BEGIN
                SELECT RAISE(ABORT, 'simulation trigger rollback');
            END;
            """;
        await abortTrigger.ExecuteNonQueryAsync();
    }

    await ExpectThrows<SqliteException>(
        () => useCases.UpdateAsync(planId, "롤백되면 안 되는 이름", "롤백", null, new[]
        {
            new SimulationStep { StepOrder = 1, ResonatorId = resonatorId, UserEnteredScore = 10 },
            new SimulationStep { StepOrder = 2, ResonatorId = otherResonatorId, UserEnteredScore = 20 }
        }),
        "단계 저장 중 오류가 발생하면 전체 트랜잭션을 롤백해야 합니다.");
    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var dropTrigger = connection.CreateCommand();
        dropTrigger.CommandText = "DROP TRIGGER IF EXISTS TR_Test_SimulationSteps_Abort;";
        await dropTrigger.ExecuteNonQueryAsync();
    }
    var afterRollback = (await useCases.GetAllAsync()).Single(x => x.Id == planId);
    Assert(afterRollback.Name == "수정 계획" && afterRollback.UserNote is null &&
        afterRollback.Steps.Count == 2 && afterRollback.Steps[0].ResonatorId == otherResonatorId &&
        afterRollback.Steps[1].UserEnteredScore == 99.25,
        "트랜잭션 롤백 후 기존 계획과 단계가 그대로 유지되어야 합니다.");

    var linkedPlanId = await useCases.CreateAsync("파티 연결 계획", "프리셋 삭제 확인", partyPresetId, new[]
    {
        new SimulationStep { StepOrder = 1, ResonatorId = resonatorId }
    });
    await partyUseCases.DeleteAsync(partyPresetId);
    var afterPresetDelete = (await useCases.GetAllAsync()).Single(x => x.Id == linkedPlanId);
    Assert(afterPresetDelete.PartyPresetId is null && afterPresetDelete.PartyPresetName is null &&
        afterPresetDelete.Steps.Single().ResonatorId == resonatorId,
        "파티 프리셋이 삭제되어도 시뮬레이션 계획은 유지되고 연결만 해제해야 합니다.");

    using (var cancelledCreate = new System.Threading.CancellationTokenSource())
    {
        cancelledCreate.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => useCases.CreateAsync("취소된 시뮬레이션", null, null,
                new[] { new SimulationStep { StepOrder = 1 } }, cancelledCreate.Token),
            "취소된 시뮬레이션 계획 생성은 저장하면 안 됩니다.");
    }
    Assert((await useCases.GetAllAsync()).All(x => x.Name != "취소된 시뮬레이션"),
        "취소된 계획 생성은 새 계획을 남기면 안 됩니다.");
    using (var cancelledUpdate = new System.Threading.CancellationTokenSource())
    {
        cancelledUpdate.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => useCases.UpdateAsync(planId, "취소된 수정", null, null,
                new[] { new SimulationStep { StepOrder = 1, ResonatorId = resonatorId } }, cancelledUpdate.Token),
            "취소된 시뮬레이션 계획 수정은 기존 데이터를 보존해야 합니다.");
    }
    Assert((await useCases.GetAllAsync()).Single(x => x.Id == planId).Name == "수정 계획",
        "취소된 계획 수정은 기존 내용을 변경하면 안 됩니다.");
    using (var cancelledDelete = new System.Threading.CancellationTokenSource())
    {
        cancelledDelete.Cancel();
        await ExpectThrows<OperationCanceledException>(
            () => useCases.DeleteAsync(linkedPlanId, cancelledDelete.Token),
            "취소된 시뮬레이션 계획 삭제는 기존 계획을 보존해야 합니다.");
    }
    Assert((await useCases.GetAllAsync()).Any(x => x.Id == linkedPlanId),
        "취소된 계획 삭제는 계획을 제거하면 안 됩니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.UpdateAsync(0, "잘못된 ID", null, null,
            new[] { new SimulationStep { StepOrder = 1 } }),
        "잘못된 계획 ID 수정은 거부해야 합니다.");
    await ExpectThrows<ArgumentOutOfRangeException>(
        () => useCases.DeleteAsync(0),
        "잘못된 계획 ID 삭제는 거부해야 합니다.");

    await useCases.DeleteAsync(linkedPlanId);
    Assert((await useCases.GetAllAsync()).All(x => x.Id != linkedPlanId) &&
        await ScalarIntAsync(database,
            $"SELECT COUNT(*) FROM SimulationSteps WHERE SimulationPlanId = {linkedPlanId};") == 0,
        "계획 삭제는 소속 단계를 함께 삭제해야 합니다.");
    await ExpectThrows<InvalidOperationException>(
        () => useCases.DeleteAsync(linkedPlanId),
        "존재하지 않는 계획을 다시 삭제하면 명시적으로 실패해야 합니다.");

    var resonatorUseCases = new ResonatorUseCases(new ResonatorRepository(database));
    await resonatorUseCases.AddManualAsync("Simulation Deleted Resonator", "Aero", "Sword");
    var temporaryResonator = (await resonatorUseCases.GetAllAsync())
        .Single(x => x.Name == "Simulation Deleted Resonator");
    var nullReferencePlanId = await useCases.CreateAsync("삭제 참조 확인", null, null, new[]
    {
        new SimulationStep
        {
            StepOrder = 1, ResonatorId = temporaryResonator.Id, UserEnteredScore = 77, UserNote = "유지"
        }
    });
    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var deleteResonator = connection.CreateCommand();
        deleteResonator.CommandText = "DELETE FROM GameResonators WHERE Id = $id;";
        deleteResonator.Parameters.AddWithValue("$id", temporaryResonator.Id);
        Assert(await deleteResonator.ExecuteNonQueryAsync() == 1,
            "계획 단계가 참조하는 공명자를 삭제할 때 외래 키가 SET NULL로 동작해야 합니다.");
    }
    var nullReferencePlan = (await useCases.GetAllAsync()).Single(x => x.Id == nullReferencePlanId);
    Assert(nullReferencePlan.Steps.Single().ResonatorId is null &&
        nullReferencePlan.Steps.Single().ResonatorName is null &&
        nullReferencePlan.Steps.Single().UserEnteredScore == 77 &&
        nullReferencePlan.Steps.Single().UserNote == "유지",
        "공명자가 삭제되어도 단계 순서, 점수와 메모는 보존되어야 합니다.");

    Console.WriteLine("PASS: Simulation plan CRUD, ordered steps, manual scores, validation, rollback, and cascades.");
}

static async Task RunDiagnosticsLogExportTestsAsync()
{
    var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.LogExportTests", Guid.NewGuid().ToString("N"));
    var logDirectory = Path.Combine(root, "logs");
    Directory.CreateDirectory(logDirectory);
    var activeLog = Path.Combine(logDirectory, "app.log");
    var archivePath = Path.Combine(root, "support", "diagnostics.zip");
    try
    {
        await File.WriteAllTextAsync(activeLog, "current log");
        await File.WriteAllTextAsync(activeLog + ".1", "rotated log one");
        await File.WriteAllTextAsync(activeLog + ".10", "rotated log ten");
        await File.WriteAllTextAsync(Path.Combine(logDirectory, "unrelated-secret.txt"), "must not be exported");

        var service = new DiagnosticsLogExportService();
        var exportedCount = await service.ExportAsync(activeLog, archivePath);
        Assert(exportedCount == 3 && File.Exists(archivePath),
            "현재 로그와 번호가 붙은 순환 로그를 ZIP으로 내보내야 합니다.");

        using (var archive = ZipFile.OpenRead(archivePath))
        {
            var names = archive.Entries.Select(x => x.FullName).OrderBy(x => x).ToArray();
            Assert(names.SequenceEqual(new[] { "app.log", "app.log.1", "app.log.10" }),
                "내보내기에는 알려진 app.log 파일만 포함하고 다른 폴더 파일은 제외해야 합니다.");
            using var reader = new StreamReader(archive.GetEntry("app.log")!.Open());
            Assert(await reader.ReadToEndAsync() == "current log",
                "내보낸 로그 파일의 내용이 원본과 일치해야 합니다.");
        }

        await ExpectThrows<InvalidOperationException>(
            () => service.ExportAsync(activeLog, activeLog),
            "활성 로그 원본을 내보내기 결과로 덮어쓰면 안 됩니다.");
        await ExpectThrows<InvalidOperationException>(
            () => service.ExportAsync(activeLog, activeLog + ".5"),
            "아직 생성되지 않은 순환 로그 파일 이름도 내보내기 결과 경로로 예약하면 안 됩니다.");
        await ExpectThrows<FileNotFoundException>(
            () => service.ExportAsync(Path.Combine(root, "missing", "app.log"), Path.Combine(root, "missing.zip")),
            "로그 파일이 하나도 없으면 내보내기를 거부해야 합니다.");
        await ExpectThrows<ArgumentException>(
            () => service.ExportAsync(Path.Combine(logDirectory, "unrelated-secret.txt"), Path.Combine(root, "invalid.zip")),
            "app.log가 아닌 파일을 로그 원본으로 지정하면 안 됩니다.");

        Console.WriteLine("PASS: Safe rolling diagnostics log export.");
    }
    finally
    {
        try { Directory.Delete(root, true); } catch { }
    }
}

static void RunLoggerTests()
{
    var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.LoggerTests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        var appendLogger = new RollingFileLogger(Path.Combine(root, "append"), 4096, 2);
        appendLogger.Info("startup");
        appendLogger.Error("handled failure", new InvalidOperationException("sample"));
        var appended = File.ReadAllText(appendLogger.LogPath);
        Assert(appended.Contains("startup") && appended.Contains("handled failure") &&
            appended.Contains("InvalidOperationException"),
            "로그는 일반 이벤트와 예외 정보를 파일에 추가해야 합니다.");

        var rollingLogger = new RollingFileLogger(Path.Combine(root, "rolling"), 180, 2);
        for (var index = 0; index < 6; index++)
            rollingLogger.Info($"rotation-entry-{index}-" + new string('x', 45));

        Assert(File.Exists(rollingLogger.LogPath) &&
            File.Exists(rollingLogger.LogPath + ".1") &&
            File.Exists(rollingLogger.LogPath + ".2") &&
            !File.Exists(rollingLogger.LogPath + ".3"),
            "로그는 설정된 보관 개수만큼만 순환 보관해야 합니다.");

        var oversizedLogger = new RollingFileLogger(Path.Combine(root, "oversized"), 128, 1);
        oversizedLogger.Error("large diagnostic entry", new InvalidOperationException(new string('z', 2000)));
        Assert(new FileInfo(oversizedLogger.LogPath).Length <= 128 &&
            File.ReadAllText(oversizedLogger.LogPath).Contains("[entry truncated]"),
            "하나의 예외 항목이 로그 파일의 최대 크기를 초과하지 않도록 잘라야 합니다.");

        var blockedPath = Path.Combine(root, "not-a-directory");
        File.WriteAllText(blockedPath, "file");
        var resilientLogger = new RollingFileLogger(blockedPath);
        resilientLogger.Error("logging failure must not escape");
        Console.WriteLine("PASS: Rolling application diagnostics and failure isolation.");
    }
    finally
    {
        try { Directory.Delete(root, true); } catch { }
    }
}

static void ExpectThrowsSync<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}


static async Task ExpectThrows<TException>(Func<Task> action, string message) where TException : Exception
{
    try { await action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

sealed class TestScreenCapture(ScreenCaptureResult result) : IScreenCapture
{
    public int CaptureCount { get; private set; }

    public ScreenCaptureResult CaptureGameWindow()
    {
        CaptureCount++;
        return result;
    }
}

sealed class SequenceScreenCapture(params ScreenCaptureResult[] results) : IScreenCapture
{
    private int _index;

    public int CaptureCount { get; private set; }

    public ScreenCaptureResult CaptureGameWindow()
    {
        if (results.Length == 0)
            throw new InvalidOperationException("준비된 캡처 결과가 없습니다.");
        CaptureCount++;
        var result = results[Math.Min(_index, results.Length - 1)];
        _index++;
        return result;
    }
}

sealed class TestOcrProvider(
    IReadOnlyList<OcrTextBlock> blocks,
    bool isAvailable = true,
    string? unavailableReason = null,
    Action? onRecognize = null,
    bool observeCancellation = true) : IOcrProvider
{
    public bool IsAvailable => isAvailable;
    public string? UnavailableReason => unavailableReason;
    public int RecognitionCount { get; private set; }

    public Task<IReadOnlyList<OcrTextBlock>> RecognizeAsync(byte[] pngBytes, CancellationToken cancellationToken)
    {
        RecognitionCount++;
        onRecognize?.Invoke();
        if (observeCancellation)
            cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(blocks);
    }
}
