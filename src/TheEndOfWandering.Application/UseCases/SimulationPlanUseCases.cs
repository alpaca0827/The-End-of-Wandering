using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class SimulationPlanUseCases
{
    public const int MaxNameLength = 80;
    public const int MaxPlanNoteLength = 2000;
    public const int MaxStepNoteLength = 1000;
    public const int MaxSteps = 20;

    private readonly ISimulationPlanRepository _repository;

    public SimulationPlanUseCases(ISimulationPlanRepository repository) =>
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public Task<IReadOnlyList<SimulationPlanRecord>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    public Task<long> CreateAsync(string name, string? userNote, long? partyPresetId,
        IReadOnlyCollection<SimulationStep> steps, CancellationToken cancellationToken = default)
    {
        Validate(name, userNote, partyPresetId, steps);
        return _repository.SaveAsync(null, partyPresetId, name.Trim(), Normalize(userNote),
            NormalizeSteps(steps), cancellationToken);
    }

    public Task UpdateAsync(long planId, string name, string? userNote, long? partyPresetId,
        IReadOnlyCollection<SimulationStep> steps, CancellationToken cancellationToken = default)
    {
        if (planId <= 0)
            throw new ArgumentOutOfRangeException(nameof(planId));
        Validate(name, userNote, partyPresetId, steps);
        return _repository.SaveAsync(planId, partyPresetId, name.Trim(), Normalize(userNote),
            NormalizeSteps(steps), cancellationToken);
    }

    public Task DeleteAsync(long planId, CancellationToken cancellationToken = default)
    {
        if (planId <= 0)
            throw new ArgumentOutOfRangeException(nameof(planId));
        return _repository.DeleteAsync(planId, cancellationToken);
    }

    private static void Validate(string name, string? userNote, long? partyPresetId,
        IReadOnlyCollection<SimulationStep> steps)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("계획 이름을 입력해 주세요.", nameof(name));
        if (name.Trim().Length > MaxNameLength)
            throw new ArgumentOutOfRangeException(nameof(name), $"계획 이름은 {MaxNameLength}자 이하여야 합니다.");
        if (userNote is not null && userNote.Trim().Length > MaxPlanNoteLength)
            throw new ArgumentOutOfRangeException(nameof(userNote), $"계획 메모는 {MaxPlanNoteLength}자 이하여야 합니다.");
        if (partyPresetId is <= 0)
            throw new ArgumentOutOfRangeException(nameof(partyPresetId), "파티 프리셋 ID는 양수여야 합니다.");
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count is < 1 or > MaxSteps || steps.Any(x => x is null))
            throw new ArgumentException($"시뮬레이션 단계는 1~{MaxSteps}개여야 합니다.", nameof(steps));
        var orders = steps.Select(x => x.StepOrder).OrderBy(x => x).ToArray();
        if (!orders.SequenceEqual(Enumerable.Range(1, steps.Count)))
            throw new ArgumentException("단계 순서는 1번부터 빠짐없이 각각 한 번씩 지정해야 합니다.", nameof(steps));
        if (steps.Any(x => x.ResonatorId is <= 0))
            throw new ArgumentOutOfRangeException(nameof(steps), "공명자 ID는 양수여야 합니다.");
        if (steps.Any(x => x.UserEnteredScore is double score && !double.IsFinite(score)))
            throw new ArgumentException("점수는 유한한 숫자여야 합니다.", nameof(steps));
        if (steps.Any(x => x.UserNote is not null && x.UserNote.Trim().Length > MaxStepNoteLength))
            throw new ArgumentOutOfRangeException(nameof(steps), $"단계 메모는 {MaxStepNoteLength}자 이하여야 합니다.");
    }

    private static IReadOnlyCollection<SimulationStep> NormalizeSteps(IReadOnlyCollection<SimulationStep> steps) =>
        steps.OrderBy(x => x.StepOrder).Select(x => new SimulationStep
        {
            StepOrder = x.StepOrder,
            ResonatorId = x.ResonatorId,
            UserEnteredScore = x.UserEnteredScore,
            UserNote = Normalize(x.UserNote)
        }).ToArray();

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
