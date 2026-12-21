using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Application.UseCases;

public sealed class EchoLibraryUseCases
{
    private const int MaximumBatchSize = 5000;
    private readonly IEchoLibraryRepository _repository;
    private readonly EchoUseCases _echoUseCases;

    public EchoLibraryUseCases(IEchoLibraryRepository repository, EchoUseCases echoUseCases)
    {
        _repository = repository;
        _echoUseCases = echoUseCases;
    }

    public Task<long> AddAsync(
        string name, int? cost, string? setKey, int? level,
        EchoStatInput mainStat, IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedName = EchoRules.ValidateSlot(1, 1, name, cost, level, mainStat, subStats);
        return _repository.AddAsync(normalizedName, cost, setKey, level, mainStat, subStats, cancellationToken);
    }

    public Task UpdateAsync(
        long echoId, string name, int? cost, string? setKey, int? level,
        EchoStatInput mainStat, IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default)
    {
        if (echoId <= 0) throw new ArgumentOutOfRangeException(nameof(echoId));
        var normalizedName = EchoRules.ValidateSlot(1, 1, name, cost, level, mainStat, subStats);
        return _repository.UpdateAsync(echoId, normalizedName, cost, setKey, level, mainStat, subStats, cancellationToken);
    }

    public Task AddManyAsync(IReadOnlyCollection<EchoLibraryRecord> echoes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(echoes);
        cancellationToken.ThrowIfCancellationRequested();
        if (echoes.Count > MaximumBatchSize)
            throw new ArgumentOutOfRangeException(nameof(echoes), $"한 번에 최대 {MaximumBatchSize}개의 에코만 추가할 수 있습니다.");

        var validated = echoes.Select(echo =>
        {
            ArgumentNullException.ThrowIfNull(echo);
            var name = EchoRules.ValidateSlot(1, 1, echo.NameRaw, echo.Cost, echo.Level, echo.MainStat, echo.SubStats);
            return new EchoLibraryRecord
            {
                NameRaw = name,
                Cost = echo.Cost,
                SetKey = echo.SetKey,
                Level = echo.Level,
                MainStat = echo.MainStat,
                SubStats = echo.SubStats
            };
        }).ToList();
        return _repository.AddManyAsync(validated, cancellationToken);
    }

    public Task DeleteAsync(long echoId, CancellationToken cancellationToken = default)
    {
        if (echoId <= 0) throw new ArgumentOutOfRangeException(nameof(echoId));
        return _repository.DeleteAsync(echoId, cancellationToken);
    }

    public Task<IReadOnlyList<EchoLibraryRecord>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    public async Task<IReadOnlyList<EchoLibraryScore>> GetRankedByScoreAsync(
        IReadOnlyDictionary<string, double> weights,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(weights);
        var echoes = await _repository.GetAllAsync(cancellationToken);
        return EchoLibraryScoringRules.Rank(echoes, weights);
    }

    public async Task<EchoBuildOptimizationResult?> OptimizeBuildAsync(
        EchoBuildOptimizationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var echoes = await _repository.GetAllAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return EchoBuildOptimizationRules.Optimize(echoes, request);
    }

    public async Task EquipAsync(long echoId, long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        if (echoId <= 0) throw new ArgumentOutOfRangeException(nameof(echoId));
        var echo = (await _repository.GetAllAsync(cancellationToken)).FirstOrDefault(x => x.Id == echoId)
            ?? throw new InvalidOperationException("보관함에서 에코를 찾을 수 없습니다.");
        await _echoUseCases.SaveSlotAsync(buildId, slotIndex, echo.NameRaw, echo.Cost, echo.SetKey,
            echo.Level, echo.MainStat, echo.SubStats, cancellationToken);
    }

    public async Task ApplyOptimizationToBuildAsync(
        long buildId,
        IReadOnlyCollection<long> echoIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(echoIds);
        EchoRules.ValidateBuildId(buildId);
        if (echoIds.Count is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(echoIds), "적용할 추천 에코는 1~5개여야 합니다.");
        if (echoIds.Any(id => id <= 0))
            throw new ArgumentOutOfRangeException(nameof(echoIds), "추천 에코 ID는 양수여야 합니다.");
        if (echoIds.Distinct().Count() != echoIds.Count)
            throw new ArgumentException("추천 에코 ID는 중복될 수 없습니다.", nameof(echoIds));

        cancellationToken.ThrowIfCancellationRequested();
        var library = await _repository.GetAllAsync(cancellationToken);
        var echoesById = library.ToDictionary(echo => echo.Id);
        var selected = new List<EchoLibraryRecord>(echoIds.Count);
        foreach (var echoId in echoIds)
        {
            if (!echoesById.TryGetValue(echoId, out var echo))
                throw new InvalidOperationException(
                    "보관함에서 추천 에코를 찾을 수 없습니다. 보관함이 변경되었으면 최적화를 다시 실행해 주세요.");
            selected.Add(echo);
        }

        var orderedEchoes = EchoBuildOptimizationRules.OrderForSlots(selected);
        var slots = orderedEchoes
            .Select((echo, index) => new EchoSlotInput
            {
                SlotIndex = index + 1,
                NameRaw = echo.NameRaw,
                Cost = echo.Cost,
                SetKey = echo.SetKey,
                Level = echo.Level,
                MainStat = echo.MainStat,
                SubStats = echo.SubStats
            })
            .ToList();

        await _echoUseCases.ReplaceSlotsAsync(buildId, slots, cancellationToken);
    }
}
