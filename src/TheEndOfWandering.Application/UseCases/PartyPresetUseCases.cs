using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class PartyPresetUseCases
{
    public const int PartySize = 3;
    private readonly IPartyPresetRepository _repository;

    public PartyPresetUseCases(IPartyPresetRepository repository) =>
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public Task<IReadOnlyList<PartyPresetRecord>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    public Task<long> CreateAsync(string name, string? description,
        IReadOnlyCollection<PartyPresetMember> members, CancellationToken cancellationToken = default)
    {
        Validate(name, members);
        return _repository.SaveAsync(null, name.Trim(), Normalize(description), NormalizeMembers(members), cancellationToken);
    }

    public Task UpdateAsync(long presetId, string name, string? description,
        IReadOnlyCollection<PartyPresetMember> members, CancellationToken cancellationToken = default)
    {
        if (presetId <= 0)
            throw new ArgumentOutOfRangeException(nameof(presetId));
        Validate(name, members);
        return SaveExistingAsync(presetId, name.Trim(), Normalize(description), NormalizeMembers(members), cancellationToken);
    }

    public Task DeleteAsync(long presetId, CancellationToken cancellationToken = default)
    {
        if (presetId <= 0)
            throw new ArgumentOutOfRangeException(nameof(presetId));
        return _repository.DeleteAsync(presetId, cancellationToken);
    }

    private Task SaveExistingAsync(long id, string name, string? description,
        IReadOnlyCollection<PartyPresetMember> members, CancellationToken cancellationToken) =>
        _repository.SaveAsync(id, name, description, members, cancellationToken);

    private static void Validate(string name, IReadOnlyCollection<PartyPresetMember> members)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("파티 이름을 입력해 주세요.", nameof(name));
        if (name.Trim().Length > 80)
            throw new ArgumentOutOfRangeException(nameof(name), "파티 이름은 80자 이하여야 합니다.");
        ArgumentNullException.ThrowIfNull(members);
        if (members.Count != PartySize || members.Any(x => x is null))
            throw new ArgumentException("파티 구성원은 1~3번 슬롯을 모두 지정해야 합니다.", nameof(members));
        if (members.Select(x => x.SlotIndex).OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 }) is false)
            throw new ArgumentException("파티 슬롯은 1, 2, 3번을 각각 한 번씩 지정해야 합니다.", nameof(members));
        if (members.Any(x => x.ResonatorId is <= 0 || x.BuildId is <= 0))
            throw new ArgumentOutOfRangeException(nameof(members), "공명자와 빌드 ID는 양수여야 합니다.");
        if (members.Any(x => x.BuildId.HasValue && !x.ResonatorId.HasValue))
            throw new ArgumentException("빌드를 지정하려면 해당 슬롯의 공명자도 지정해야 합니다.", nameof(members));
        var resonatorIds = members.Where(x => x.ResonatorId.HasValue).Select(x => x.ResonatorId!.Value).ToList();
        if (resonatorIds.Count != resonatorIds.Distinct().Count())
            throw new ArgumentException("같은 공명자를 한 파티에 중복 배치할 수 없습니다.", nameof(members));
    }

    private static IReadOnlyCollection<PartyPresetMember> NormalizeMembers(IReadOnlyCollection<PartyPresetMember> members) =>
        members.OrderBy(x => x.SlotIndex).Select(x => new PartyPresetMember
        {
            SlotIndex = x.SlotIndex,
            ResonatorId = x.ResonatorId,
            BuildId = x.BuildId
        }).ToArray();

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
