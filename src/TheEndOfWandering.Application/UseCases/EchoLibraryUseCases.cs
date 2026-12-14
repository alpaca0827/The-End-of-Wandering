using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Application.UseCases;

public sealed class EchoLibraryUseCases
{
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

    public Task DeleteAsync(long echoId, CancellationToken cancellationToken = default)
    {
        if (echoId <= 0) throw new ArgumentOutOfRangeException(nameof(echoId));
        return _repository.DeleteAsync(echoId, cancellationToken);
    }

    public Task<IReadOnlyList<EchoLibraryRecord>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    public async Task EquipAsync(long echoId, long buildId, int slotIndex, CancellationToken cancellationToken = default)
    {
        if (echoId <= 0) throw new ArgumentOutOfRangeException(nameof(echoId));
        var echo = (await _repository.GetAllAsync(cancellationToken)).FirstOrDefault(x => x.Id == echoId)
            ?? throw new InvalidOperationException("보관함에서 에코를 찾을 수 없습니다.");
        await _echoUseCases.SaveSlotAsync(buildId, slotIndex, echo.NameRaw, echo.Cost, echo.SetKey,
            echo.Level, echo.MainStat, echo.SubStats, cancellationToken);
    }
}
