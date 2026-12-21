using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IEchoRepository
{
    Task SaveSlotAsync(
        long buildId,
        int slotIndex,
        string name,
        int? cost,
        string? setKey,
        int? level,
        EchoStatInput mainStat,
        IReadOnlyCollection<EchoStatInput>? subStats = null,
        CancellationToken cancellationToken = default);

    Task ReplaceSlotsAsync(
        long buildId,
        IReadOnlyCollection<EchoSlotInput> slots,
        CancellationToken cancellationToken = default);

    Task RemoveSlotAsync(long buildId, int slotIndex, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EchoSlotRecord>> GetSlotsAsync(long buildId, CancellationToken cancellationToken = default);
}
