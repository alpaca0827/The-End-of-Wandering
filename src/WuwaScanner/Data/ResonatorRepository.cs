using System.Text.Json;
using Microsoft.Data.Sqlite;
using WuwaScanner.Core;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Models;

namespace WuwaScanner.Data;

public sealed class DuplicateResonatorException : Exception
{
    public DuplicateResonatorException(string message) : base(message) { }
}

public sealed class ResonatorRepository
{
    private readonly Database _database;
    private readonly AppPaths _paths;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public ResonatorRepository(Database database, AppPaths paths)
    {
        _database = database;
        _paths = paths;
    }

    private static string UtcNow() => DateTime.UtcNow.ToString("O");

    private static DateTime ParseUtc(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return DateTime.MinValue;
        return DateTime.TryParse(text, null, System.Globalization.DateTimeStyles.RoundtripKind, out var value)
            ? value.ToLocalTime()
            : DateTime.MinValue;
    }

    private static DateTime? ParseUtcNullable(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : ParseUtc(text);

    public IReadOnlyList<ResonatorRecord> GetAll()
    {
        using var connection = _database.Open();
        var result = new List<ResonatorRecord>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT id, key, name, element, weapon_type, level, ascension, resonance_chain,
                       portrait_path, created_at, updated_at, last_scanned_at, source
                FROM resonators
                ORDER BY name COLLATE NOCASE
                """;
            using var reader = command.ExecuteReader();
            while (reader.Read()) result.Add(ReadResonator(reader));
        }

        LoadStats(connection, result);
        return result;
    }

    public ResonatorRecord? GetById(long id)
    {
        using var connection = _database.Open();
        ResonatorRecord? record;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT id, key, name, element, weapon_type, level, ascension, resonance_chain,
                       portrait_path, created_at, updated_at, last_scanned_at, source
                FROM resonators WHERE id=$id
                """;
            command.Parameters.AddWithValue("$id", id);
            using var reader = command.ExecuteReader();
            record = reader.Read() ? ReadResonator(reader) : null;
        }

        if (record is not null) LoadStats(connection, new[] { record });
        return record;
    }

    public ResonatorRecord? GetByKey(string key)
    {
        using var connection = _database.Open();
        ResonatorRecord? record;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT id, key, name, element, weapon_type, level, ascension, resonance_chain,
                       portrait_path, created_at, updated_at, last_scanned_at, source
                FROM resonators WHERE key=$key
                """;
            command.Parameters.AddWithValue("$key", key);
            using var reader = command.ExecuteReader();
            record = reader.Read() ? ReadResonator(reader) : null;
        }

        if (record is not null) LoadStats(connection, new[] { record });
        return record;
    }

    private static ResonatorRecord ReadResonator(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Key = reader.GetString(1),
        Name = reader.GetString(2),
        Element = reader.IsDBNull(3) ? null : reader.GetString(3),
        WeaponType = reader.IsDBNull(4) ? null : reader.GetString(4),
        Level = reader.IsDBNull(5) ? null : reader.GetInt32(5),
        Ascension = reader.IsDBNull(6) ? null : reader.GetInt32(6),
        ResonanceChain = reader.IsDBNull(7) ? null : reader.GetInt32(7),
        PortraitPath = reader.IsDBNull(8) ? null : reader.GetString(8),
        CreatedAt = ParseUtc(reader.IsDBNull(9) ? null : reader.GetString(9)),
        UpdatedAt = ParseUtc(reader.IsDBNull(10) ? null : reader.GetString(10)),
        LastScannedAt = ParseUtcNullable(reader.IsDBNull(11) ? null : reader.GetString(11)),
        Source = reader.IsDBNull(12) ? "ocr" : reader.GetString(12)
    };

    private static void LoadStats(SqliteConnection connection, IReadOnlyCollection<ResonatorRecord> records)
    {
        if (records.Count == 0) return;
        var byId = records.ToDictionary(r => r.Id);
        using var command = connection.CreateCommand();
        var parameterNames = new List<string>();
        var index = 0;
        foreach (var id in byId.Keys)
        {
            var name = "$id" + index++;
            parameterNames.Add(name);
            command.Parameters.AddWithValue(name, id);
        }

        command.CommandText = $"""
            SELECT resonator_id, key, label, numeric_value, raw_value, unit, confidence, source
            FROM stats
            WHERE resonator_id IN ({string.Join(",", parameterNames)})
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt64(0);
            if (!byId.TryGetValue(id, out var record)) continue;
            var stat = new StatValue
            {
                Key = reader.GetString(1),
                Label = reader.GetString(2),
                NumericValue = reader.IsDBNull(3) ? null : reader.GetDouble(3),
                RawValue = reader.IsDBNull(4) ? null : reader.GetString(4),
                Unit = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                Confidence = reader.IsDBNull(6) ? 0 : reader.GetDouble(6),
                Source = reader.IsDBNull(7) ? "ocr" : reader.GetString(7)
            };
            record.Stats[stat.Key] = stat;
        }
    }

    public ScanSaveResult SaveScan(ScanAnalysis analysis, string? portraitStoredPath, string? screenshotStoredPath,
        string mode, string? rawOcr)
    {
        var name = analysis.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("공명자 이름 없이 스캔 결과를 저장할 수 없습니다.");

        var key = TextUtil.NameKey(name);
        _writeLock.Wait();
        try
        {
            using var connection = _database.Open();
            using var transaction = connection.BeginTransaction();

            long id;
            bool created;
            using (var existing = connection.CreateCommand())
            {
                existing.Transaction = transaction;
                existing.CommandText = "SELECT id FROM resonators WHERE key=$key";
                existing.Parameters.AddWithValue("$key", key);
                var existingId = existing.ExecuteScalar();
                created = existingId is null;
                var now = UtcNow();

                if (created)
                {
                    using var insert = connection.CreateCommand();
                    insert.Transaction = transaction;
                    insert.CommandText = """
                        INSERT INTO resonators(key, name, element, weapon_type, level, ascension, resonance_chain,
                                               portrait_path, created_at, updated_at, last_scanned_at, source)
                        VALUES($key, $name, $element, $weapon, $level, $ascension, $chain,
                               $portrait, $now, $now, $now, 'ocr');
                        SELECT last_insert_rowid();
                        """;
                    AddResonatorParameters(insert, key, name, analysis.Element, analysis.WeaponType,
                        analysis.Level, analysis.Ascension, analysis.ResonanceChain, portraitStoredPath, now);
                    id = (long)(insert.ExecuteScalar() ?? 0L);
                }
                else
                {
                    id = Convert.ToInt64(existingId);
                    using var update = connection.CreateCommand();
                    update.Transaction = transaction;
                    update.CommandText = """
                        UPDATE resonators SET
                            name=$name,
                            element=COALESCE($element, element),
                            weapon_type=COALESCE($weapon, weapon_type),
                            level=COALESCE($level, level),
                            ascension=COALESCE($ascension, ascension),
                            resonance_chain=COALESCE($chain, resonance_chain),
                            portrait_path=COALESCE($portrait, portrait_path),
                            updated_at=$now,
                            last_scanned_at=$now,
                            source='ocr'
                        WHERE id=$id
                        """;
                    AddResonatorParameters(update, key, name, analysis.Element, analysis.WeaponType,
                        analysis.Level, analysis.Ascension, analysis.ResonanceChain, portraitStoredPath, now);
                    update.Parameters.AddWithValue("$id", id);
                    update.ExecuteNonQuery();
                }

                foreach (var stat in analysis.Stats.Values)
                {
                    UpsertStat(connection, transaction, id, stat);
                }

                InsertHistory(connection, transaction, id, name, "success", mode,
                    analysis.Stats.Count, analysis.Confidence, analysis.Summary, screenshotStoredPath,
                    rawOcr, SerializeAnalysis(analysis));

                transaction.Commit();
                AppLog.Info($"스캔 결과 저장: {name} ({(created ? "신규" : "갱신")}, 능력치 {analysis.Stats.Count}개)");
                return new ScanSaveResult(id, name, created, analysis.Stats.Count);
            }
        }
        catch (Exception ex)
        {
            AppLog.Exception($"스캔 결과 저장에 실패했습니다: {name}", ex);
            throw;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static void AddResonatorParameters(SqliteCommand command, string key, string name, string? element,
        string? weapon, int? level, int? ascension, int? chain, string? portrait, string now)
    {
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$element", (object?)element ?? DBNull.Value);
        command.Parameters.AddWithValue("$weapon", (object?)weapon ?? DBNull.Value);
        command.Parameters.AddWithValue("$level", (object?)level ?? DBNull.Value);
        command.Parameters.AddWithValue("$ascension", (object?)ascension ?? DBNull.Value);
        command.Parameters.AddWithValue("$chain", (object?)chain ?? DBNull.Value);
        command.Parameters.AddWithValue("$portrait", (object?)portrait ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", now);
    }

    private static void UpsertStat(SqliteConnection connection, SqliteTransaction transaction, long resonatorId, StatValue stat)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO stats(resonator_id, key, label, numeric_value, raw_value, unit, confidence, source)
            VALUES($id, $key, $label, $numeric, $raw, $unit, $confidence, $source)
            ON CONFLICT(resonator_id, key) DO UPDATE SET
                label=excluded.label,
                numeric_value=excluded.numeric_value,
                raw_value=excluded.raw_value,
                unit=excluded.unit,
                confidence=excluded.confidence,
                source=excluded.source
            """;
        command.Parameters.AddWithValue("$id", resonatorId);
        command.Parameters.AddWithValue("$key", stat.Key);
        command.Parameters.AddWithValue("$label", stat.Label);
        command.Parameters.AddWithValue("$numeric", (object?)stat.NumericValue ?? DBNull.Value);
        command.Parameters.AddWithValue("$raw", (object?)stat.RawValue ?? DBNull.Value);
        command.Parameters.AddWithValue("$unit", stat.Unit);
        command.Parameters.AddWithValue("$confidence", stat.Confidence);
        command.Parameters.AddWithValue("$source", stat.Source);
        command.ExecuteNonQuery();
    }

    public ScanSaveResult SaveManual(ResonatorDraft draft)
    {
        var name = draft.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("공명자 이름을 입력해주세요.");

        var key = TextUtil.NameKey(name);
        _writeLock.Wait();
        try
        {
            using var connection = _database.Open();
            using var transaction = connection.BeginTransaction();

            long id;
            bool created;
            using (var check = connection.CreateCommand())
            {
                check.Transaction = transaction;
                check.CommandText = draft.Id is null
                    ? "SELECT id FROM resonators WHERE key=$key"
                    : "SELECT id FROM resonators WHERE key=$key AND id<>$id";
                check.Parameters.AddWithValue("$key", key);
                if (draft.Id is not null) check.Parameters.AddWithValue("$id", draft.Id.Value);
                var conflict = check.ExecuteScalar();
                if (conflict is not null)
                    throw new DuplicateResonatorException("같은 이름의 공명자가 이미 등록되어 있습니다.");
            }

            var now = UtcNow();
            if (draft.Id is null)
            {
                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText = """
                    INSERT INTO resonators(key, name, element, weapon_type, level, ascension, resonance_chain,
                                           created_at, updated_at, source)
                    VALUES($key, $name, $element, $weapon, $level, $ascension, $chain, $now, $now, 'manual');
                    SELECT last_insert_rowid();
                    """;
                AddDraftParameters(insert, draft, key, now);
                id = (long)(insert.ExecuteScalar() ?? 0L);
                created = true;
            }
            else
            {
                id = draft.Id.Value;
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = """
                    UPDATE resonators SET
                        key=$key, name=$name, element=$element, weapon_type=$weapon,
                        level=$level, ascension=$ascension, resonance_chain=$chain,
                        updated_at=$now, source='manual'
                    WHERE id=$id
                    """;
                AddDraftParameters(update, draft, key, now);
                update.Parameters.AddWithValue("$id", id);
                var affected = update.ExecuteNonQuery();
                if (affected == 0) throw new InvalidOperationException("수정할 공명자 기록을 찾지 못했습니다.");
                created = false;
            }

            using (var delete = connection.CreateCommand())
            {
                delete.Transaction = transaction;
                delete.CommandText = "DELETE FROM stats WHERE resonator_id=$id";
                delete.Parameters.AddWithValue("$id", id);
                delete.ExecuteNonQuery();
            }

            foreach (var stat in draft.Stats.Values)
            {
                stat.Source = "manual";
                UpsertStat(connection, transaction, id, stat);
            }

            InsertHistory(connection, transaction, id, name, "success", "edit",
                draft.Stats.Count, 1.0, "수동 입력/수정", null, null, null);
            transaction.Commit();
            AppLog.Info($"수동 기록 저장: {name} ({(created ? "신규" : "수정")})");
            return new ScanSaveResult(id, name, created, draft.Stats.Count);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static void AddDraftParameters(SqliteCommand command, ResonatorDraft draft, string key, string now)
    {
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$name", draft.Name!.Trim());
        command.Parameters.AddWithValue("$element", (object?)draft.Element ?? DBNull.Value);
        command.Parameters.AddWithValue("$weapon", (object?)draft.WeaponType ?? DBNull.Value);
        command.Parameters.AddWithValue("$level", (object?)draft.Level ?? DBNull.Value);
        command.Parameters.AddWithValue("$ascension", (object?)draft.Ascension ?? DBNull.Value);
        command.Parameters.AddWithValue("$chain", (object?)draft.ResonanceChain ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", now);
    }

    public void RecordFailure(string? resonatorName, string mode, string reason, int statsFound,
        double confidence, string? screenshotStoredPath, string? rawOcr, string? extractedJson)
    {
        _writeLock.Wait();
        try
        {
            using var connection = _database.Open();
            using var transaction = connection.BeginTransaction();
            InsertHistory(connection, transaction, null,
                string.IsNullOrWhiteSpace(resonatorName) ? "알 수 없음" : resonatorName!,
                "failed", mode, statsFound, confidence, reason, screenshotStoredPath, rawOcr, extractedJson);
            transaction.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Exception("실패 기록을 저장하지 못했습니다.", ex);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static void InsertHistory(SqliteConnection connection, SqliteTransaction transaction, long? resonatorId,
        string name, string status, string mode, int statsFound, double confidence, string? message,
        string? screenshotPath, string? ocrText, string? extractedJson)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO scan_history(resonator_id, resonator_name, scanned_at, status, mode,
                                     stats_found, confidence, message, screenshot_path, ocr_text, extracted_json)
            VALUES($resonator, $name, $time, $status, $mode, $stats, $confidence, $message, $screenshot, $ocr, $json)
            """;
        command.Parameters.AddWithValue("$resonator", (object?)resonatorId ?? DBNull.Value);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$time", UtcNow());
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$mode", mode);
        command.Parameters.AddWithValue("$stats", statsFound);
        command.Parameters.AddWithValue("$confidence", confidence);
        command.Parameters.AddWithValue("$message", (object?)message ?? DBNull.Value);
        command.Parameters.AddWithValue("$screenshot", (object?)screenshotPath ?? DBNull.Value);
        command.Parameters.AddWithValue("$ocr", (object?)ocrText ?? DBNull.Value);
        command.Parameters.AddWithValue("$json", (object?)extractedJson ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    private static string? SerializeAnalysis(ScanAnalysis analysis)
    {
        try
        {
            return JsonSerializer.Serialize(new
            {
                analysis.Name,
                analysis.RawRecognizedName,
                analysis.Element,
                analysis.WeaponType,
                analysis.Level,
                analysis.Ascension,
                analysis.ResonanceChain,
                analysis.Confidence,
                Stats = analysis.Stats.Values.Select(s => new
                {
                    s.Key, s.Label, s.NumericValue, s.RawValue, s.Unit, s.Confidence
                }),
                analysis.Warnings
            });
        }
        catch
        {
            return null;
        }
    }

    public DashboardSnapshot GetDashboard()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM resonators";
        var total = Convert.ToInt32(command.ExecuteScalar() ?? 0);

        var startUtc = DateTime.Today.ToUniversalTime().ToString("O");
        command.CommandText = "SELECT COUNT(*) FROM resonators WHERE last_scanned_at >= $start";
        command.Parameters.AddWithValue("$start", startUtc);
        var today = Convert.ToInt32(command.ExecuteScalar() ?? 0);

        command.Parameters.Clear();
        command.CommandText = "SELECT COUNT(*) FROM resonators WHERE portrait_path IS NOT NULL AND portrait_path <> ''";
        var portraits = Convert.ToInt32(command.ExecuteScalar() ?? 0);

        command.Parameters.Clear();
        command.CommandText = """
            SELECT name, last_scanned_at FROM resonators
            WHERE last_scanned_at IS NOT NULL
            ORDER BY last_scanned_at DESC LIMIT 1
            """;
        DateTime? lastScan = null;
        string? lastName = null;
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                lastName = reader.IsDBNull(0) ? null : reader.GetString(0);
                lastScan = reader.IsDBNull(1) ? null : ParseUtc(reader.GetString(1));
            }
        }

        command.CommandText = "SELECT COUNT(*) FROM scan_history WHERE status='success'";
        var success = Convert.ToInt32(command.ExecuteScalar() ?? 0);
        command.CommandText = "SELECT COUNT(*) FROM scan_history WHERE status='failed'";
        var failed = Convert.ToInt32(command.ExecuteScalar() ?? 0);

        return new DashboardSnapshot(total, today, portraits, lastScan, lastName, success, failed);
    }

    public IReadOnlyList<ScanHistoryEntry> GetHistory(int limit = 300, string? status = null)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, resonator_id, resonator_name, scanned_at, status, mode, stats_found,
                   confidence, message, screenshot_path, ocr_text, extracted_json
            FROM scan_history
            WHERE ($status IS NULL OR status=$status)
            ORDER BY scanned_at DESC, id DESC
            LIMIT $limit
            """;
        command.Parameters.AddWithValue("$status", (object?)status ?? DBNull.Value);
        command.Parameters.AddWithValue("$limit", limit);
        var result = new List<ScanHistoryEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ScanHistoryEntry
            {
                Id = reader.GetInt64(0),
                ResonatorId = reader.IsDBNull(1) ? null : reader.GetInt64(1),
                ResonatorName = reader.GetString(2),
                ScannedAt = ParseUtc(reader.GetString(3)),
                Status = reader.GetString(4),
                Mode = reader.GetString(5),
                StatsFound = reader.GetInt32(6),
                Confidence = reader.IsDBNull(7) ? 0 : reader.GetDouble(7),
                Message = reader.IsDBNull(8) ? null : reader.GetString(8),
                ScreenshotPath = reader.IsDBNull(9) ? null : reader.GetString(9),
                OcrText = reader.IsDBNull(10) ? null : reader.GetString(10),
                ExtractedJson = reader.IsDBNull(11) ? null : reader.GetString(11)
            });
        }

        return result;
    }

    public void Delete(long id)
    {
        _writeLock.Wait();
        try
        {
            using var connection = _database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM resonators WHERE id=$id";
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
            AppLog.Info($"공명자 기록을 삭제했습니다. id={id}");
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void ClearAll()
    {
        _writeLock.Wait();
        try
        {
            using var connection = _database.Open();
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM stats; DELETE FROM scan_history; DELETE FROM resonators;";
            command.ExecuteNonQuery();
            transaction.Commit();
            AppLog.Warn("모든 공명자 기록과 스캔 기록을 삭제했습니다.");
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public int GetHistoryCount()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM scan_history";
        return Convert.ToInt32(command.ExecuteScalar() ?? 0);
    }

    public long GetDatabaseSize()
    {
        try
        {
            return new FileInfo(_database.Path).Length;
        }
        catch
        {
            return 0;
        }
    }

    public void Backup(string destinationPath)
    {
        _writeLock.Wait();
        try
        {
            using (var connection = _database.Open())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                command.ExecuteNonQuery();
            }

            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.Copy(_database.Path, destinationPath, true);
            AppLog.Info($"데이터베이스를 백업했습니다: {destinationPath}");
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
