using TheEndOfWandering.Wpf.Data;
using TheEndOfWandering.Wpf.Models;

var root = Path.Combine(Path.GetTempPath(), "TheEndOfWandering.IntegrationTests", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var databasePath = Path.Combine(root, "integration.db");
try
{
    var database = new DatabaseInitializer(databasePath);
    await database.InitializeAsync();
    Assert(File.Exists(databasePath), "초기 실행 시 SQLite 파일이 생성되어야 합니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version;";
        Assert(Convert.ToInt32(await version.ExecuteScalarAsync()) == 2, "스키마 버전은 2여야 합니다.");
        await using var foreignKeys = connection.CreateCommand();
        foreignKeys.CommandText = "PRAGMA foreign_keys;";
        Assert(Convert.ToInt32(await foreignKeys.ExecuteScalarAsync()) == 1, "외래 키가 활성화되어야 합니다.");
    }

    var resonators = new ResonatorRepository(database);
    await resonators.AddManualAsync("Integration Resonator", "Aero", "Sword");
    var resonator = (await resonators.GetAllAsync()).Single();
    var builds = new BuildRepository(database);
    var buildId = await builds.CreateDraftAsync(resonator.Id, gameVersion: "3.0", level: 90, ascension: 6, resonanceChain: 2,
        userNote: "integration test", stats: new[]
        {
            new BuildStatInput { StatKey = "ATK", NumericValue = 1500 },
            new BuildStatInput { StatKey = "CRIT_RATE", NumericValue = 65.5, Unit = "%" }
        });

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
    await ExpectThrows<ArgumentException>(() => builds.CreateDraftAsync(resonator.Id, stats: new[]
    {
        new BuildStatInput { StatKey = "ATK", NumericValue = 1 },
        new BuildStatInput { StatKey = "atk", NumericValue = 2 }
    }), "중복 스탯 키는 거부되어야 합니다.");
    await ExpectThrows<InvalidOperationException>(() => builds.CreateDraftAsync(long.MaxValue), "존재하지 않는 공명자의 빌드는 거부되어야 합니다.");
    Assert((await builds.GetHistoryAsync(resonator.Id)).Count == 1, "실패한 저장은 기존 이력을 변경하면 안 됩니다.");

    await using (var connection = database.CreateConnection())
    {
        await connection.OpenAsync();
        await using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA foreign_key_check;";
        await using var reader = await check.ExecuteReaderAsync();
        Assert(!await reader.ReadAsync(), "외래 키 무결성 검사가 통과해야 합니다.");
    }

    Console.WriteLine("PASS: SQLite initialization, Draft persistence, stat persistence, confirmation, current build pointer, verification, validation, and foreign keys.");
}
finally
{
    try { Directory.Delete(root, recursive: true); } catch { }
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
