using Microsoft.Data.Sqlite;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class SimulationPlanRepository : ISimulationPlanRepository
{
    private readonly DatabaseInitializer _database;

    public SimulationPlanRepository(DatabaseInitializer database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<IReadOnlyList<SimulationPlanRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var plans = new List<SimulationPlanRecord>();
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT p.Id, p.PartyPresetId, pp.Name, p.Name, p.UserNote, p.CreatedAt, p.UpdatedAt
                FROM SimulationPlans p
                LEFT JOIN PartyPresets pp ON pp.Id = p.PartyPresetId
                ORDER BY p.UpdatedAt DESC, p.Id DESC;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                plans.Add(new SimulationPlanRecord
                {
                    Id = reader.GetInt64(0),
                    PartyPresetId = reader.IsDBNull(1) ? null : reader.GetInt64(1),
                    PartyPresetName = reader.IsDBNull(2) ? null : reader.GetString(2),
                    Name = reader.GetString(3),
                    UserNote = reader.IsDBNull(4) ? null : reader.GetString(4),
                    CreatedAt = DateTimeOffset.Parse(reader.GetString(5)),
                    UpdatedAt = DateTimeOffset.Parse(reader.GetString(6))
                });
            }
        }

        for (var planIndex = 0; planIndex < plans.Count; planIndex++)
        {
            var plan = plans[planIndex];
            var steps = new List<SimulationStep>();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT s.StepOrder, s.ResonatorId, r.Name, s.UserEnteredScore, s.UserNote
                FROM SimulationSteps s
                LEFT JOIN GameResonators r ON r.Id = s.ResonatorId
                WHERE s.SimulationPlanId = $planId
                ORDER BY s.StepOrder;
                """;
            command.Parameters.AddWithValue("$planId", plan.Id);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                steps.Add(new SimulationStep
                {
                    StepOrder = reader.GetInt32(0),
                    ResonatorId = reader.IsDBNull(1) ? null : reader.GetInt64(1),
                    ResonatorName = reader.IsDBNull(2) ? null : reader.GetString(2),
                    UserEnteredScore = reader.IsDBNull(3) ? null : reader.GetDouble(3),
                    UserNote = reader.IsDBNull(4) ? null : reader.GetString(4)
                });
            }
            plans[planIndex] = new SimulationPlanRecord
            {
                Id = plan.Id,
                PartyPresetId = plan.PartyPresetId,
                PartyPresetName = plan.PartyPresetName,
                Name = plan.Name,
                UserNote = plan.UserNote,
                CreatedAt = plan.CreatedAt,
                UpdatedAt = plan.UpdatedAt,
                Steps = steps
            };
        }

        return plans;
    }

    public async Task<long> SaveAsync(
        long? planId,
        long? partyPresetId,
        string name,
        string? userNote,
        IReadOnlyCollection<SimulationStep> steps,
        CancellationToken cancellationToken = default)
    {
        if (planId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(planId));
        if (partyPresetId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(partyPresetId));
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > SimulationPlanUseCases.MaxNameLength)
            throw new ArgumentException($"계획 이름은 1~{SimulationPlanUseCases.MaxNameLength}자로 입력해야 합니다.", nameof(name));
        if (userNote is not null && userNote.Trim().Length > SimulationPlanUseCases.MaxPlanNoteLength)
            throw new ArgumentOutOfRangeException(nameof(userNote));
        ValidateSteps(steps);

        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (partyPresetId is long presetId)
        {
            await using var presetCheck = connection.CreateCommand();
            presetCheck.Transaction = (SqliteTransaction)transaction;
            presetCheck.CommandText = "SELECT COUNT(*) FROM PartyPresets WHERE Id = $id;";
            presetCheck.Parameters.AddWithValue("$id", presetId);
            if (Convert.ToInt32(await presetCheck.ExecuteScalarAsync(cancellationToken)) != 1)
                throw new InvalidOperationException("연결할 파티 프리셋을 찾을 수 없습니다.");
        }

        foreach (var resonatorId in steps.Where(x => x.ResonatorId.HasValue)
                     .Select(x => x.ResonatorId!.Value).Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var resonatorCheck = connection.CreateCommand();
            resonatorCheck.Transaction = (SqliteTransaction)transaction;
            resonatorCheck.CommandText = """
                SELECT COUNT(*) FROM GameResonators
                WHERE Id = $id AND IsAvailable = 1;
                """;
            resonatorCheck.Parameters.AddWithValue("$id", resonatorId);
            if (Convert.ToInt32(await resonatorCheck.ExecuteScalarAsync(cancellationToken)) != 1)
                throw new InvalidOperationException($"공명자 ID {resonatorId}를 찾을 수 없거나 사용할 수 없습니다.");
        }

        var now = DateTimeOffset.UtcNow.ToString("O");
        long savedId;
        if (planId is long existingId)
        {
            await using var update = connection.CreateCommand();
            update.Transaction = (SqliteTransaction)transaction;
            update.CommandText = """
                UPDATE SimulationPlans
                SET PartyPresetId = $partyPresetId, Name = $name, UserNote = $userNote, UpdatedAt = $updatedAt
                WHERE Id = $id;
                """;
            update.Parameters.AddWithValue("$id", existingId);
            update.Parameters.AddWithValue("$partyPresetId", (object?)partyPresetId ?? DBNull.Value);
            update.Parameters.AddWithValue("$name", name.Trim());
            update.Parameters.AddWithValue("$userNote", string.IsNullOrWhiteSpace(userNote) ? DBNull.Value : userNote.Trim());
            update.Parameters.AddWithValue("$updatedAt", now);
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
                throw new InvalidOperationException("수정할 시뮬레이션 계획을 찾을 수 없습니다.");
            savedId = existingId;
        }
        else
        {
            await using var insert = connection.CreateCommand();
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = """
                INSERT INTO SimulationPlans (PartyPresetId, Name, UserNote, CreatedAt, UpdatedAt)
                VALUES ($partyPresetId, $name, $userNote, $createdAt, $updatedAt)
                RETURNING Id;
                """;
            insert.Parameters.AddWithValue("$partyPresetId", (object?)partyPresetId ?? DBNull.Value);
            insert.Parameters.AddWithValue("$name", name.Trim());
            insert.Parameters.AddWithValue("$userNote", string.IsNullOrWhiteSpace(userNote) ? DBNull.Value : userNote.Trim());
            insert.Parameters.AddWithValue("$createdAt", now);
            insert.Parameters.AddWithValue("$updatedAt", now);
            savedId = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken));
        }

        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = (SqliteTransaction)transaction;
            delete.CommandText = "DELETE FROM SimulationSteps WHERE SimulationPlanId = $id;";
            delete.Parameters.AddWithValue("$id", savedId);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var step in steps.OrderBy(x => x.StepOrder))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var insertStep = connection.CreateCommand();
            insertStep.Transaction = (SqliteTransaction)transaction;
            insertStep.CommandText = """
                INSERT INTO SimulationSteps (SimulationPlanId, StepOrder, ResonatorId, UserEnteredScore, UserNote)
                VALUES ($planId, $stepOrder, $resonatorId, $score, $note);
                """;
            insertStep.Parameters.AddWithValue("$planId", savedId);
            insertStep.Parameters.AddWithValue("$stepOrder", step.StepOrder);
            insertStep.Parameters.AddWithValue("$resonatorId", (object?)step.ResonatorId ?? DBNull.Value);
            insertStep.Parameters.AddWithValue("$score", step.UserEnteredScore is double score ? score : DBNull.Value);
            insertStep.Parameters.AddWithValue("$note", string.IsNullOrWhiteSpace(step.UserNote) ? DBNull.Value : step.UserNote.Trim());
            await insertStep.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return savedId;
    }

    private static void ValidateSteps(IReadOnlyCollection<SimulationStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count is < 1 or > SimulationPlanUseCases.MaxSteps || steps.Any(x => x is null))
            throw new ArgumentException($"시뮬레이션 단계는 1~{SimulationPlanUseCases.MaxSteps}개여야 합니다.", nameof(steps));
        if (!steps.Select(x => x.StepOrder).OrderBy(x => x).SequenceEqual(Enumerable.Range(1, steps.Count)))
            throw new ArgumentException("단계 순서는 1번부터 빠짐없이 각각 한 번씩 지정해야 합니다.", nameof(steps));
        if (steps.Any(x => x.ResonatorId is <= 0))
            throw new ArgumentOutOfRangeException(nameof(steps), "공명자 ID는 양수여야 합니다.");
        if (steps.Any(x => x.UserEnteredScore is double score && !double.IsFinite(score)))
            throw new ArgumentException("점수는 유한한 숫자여야 합니다.", nameof(steps));
        if (steps.Any(x => x.UserNote is not null && x.UserNote.Trim().Length > SimulationPlanUseCases.MaxStepNoteLength))
            throw new ArgumentOutOfRangeException(nameof(steps), $"단계 메모는 {SimulationPlanUseCases.MaxStepNoteLength}자 이하여야 합니다.");
    }

    public async Task DeleteAsync(long planId, CancellationToken cancellationToken = default)
    {
        if (planId <= 0)
            throw new ArgumentOutOfRangeException(nameof(planId));
        await using var connection = _database.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SimulationPlans WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", planId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new InvalidOperationException("삭제할 시뮬레이션 계획을 찾을 수 없습니다.");
    }
}
