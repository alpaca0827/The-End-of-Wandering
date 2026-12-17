using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Application.UseCases;

public sealed class ScanReviewUseCases
{
    private readonly IScanSessionRepository _repository;

    public ScanReviewUseCases(IScanSessionRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public Task<long> SaveAsync(
        long? targetResonatorId,
        ScanScreenType screenType,
        ScanResult result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        var entityType = screenType switch
        {
            ScanScreenType.ResonatorDetails => "Resonator",
            ScanScreenType.EchoDetails or ScanScreenType.EchoLoadout => "Echo",
            _ => throw new ArgumentOutOfRangeException(nameof(screenType), "지원하지 않는 스캔 화면 유형입니다.")
        };
        return _repository.SaveAsync(
            targetResonatorId,
            entityType,
            result.Fields,
            result.Success ? null : result.FailureReason,
            cancellationToken);
    }

    public Task<IReadOnlyList<ScanSessionRecord>> GetRecentAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 500)
            throw new ArgumentOutOfRangeException(nameof(limit));
        return _repository.GetRecentAsync(limit, cancellationToken);
    }

    public Task<IReadOnlyList<ScanFieldRecord>> GetFieldsAsync(
        long sessionId,
        CancellationToken cancellationToken = default)
    {
        if (sessionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(sessionId));
        return _repository.GetFieldsAsync(sessionId, cancellationToken);
    }

    public Task AcceptAsync(long fieldId, CancellationToken cancellationToken = default)
    {
        if (fieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fieldId));
        return _repository.ReviewFieldAsync(fieldId, "Accepted", cancellationToken: cancellationToken);
    }

    public Task CorrectAsync(
        long fieldId,
        string fieldKey,
        string rawValue,
        CancellationToken cancellationToken = default)
    {
        if (fieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fieldId));
        if (string.IsNullOrWhiteSpace(fieldKey))
            throw new ArgumentException("수정할 필드 라벨이 필요합니다.", nameof(fieldKey));
        if (string.IsNullOrWhiteSpace(rawValue))
            throw new ArgumentException("수정할 값을 입력해 주세요.", nameof(rawValue));
        var parsed = OcrValueParsingRules.ParseNumericValue(rawValue);
        if (!parsed.Success || parsed.NumericValue is null)
            throw new ArgumentException(parsed.Error ?? "수정 값은 유효한 숫자여야 합니다.", nameof(rawValue));
        var correctedEntityKey = OcrStatLabelRules.TryMapStatKey(fieldKey, parsed.Unit);
        return _repository.ReviewFieldAsync(
            fieldId, "Corrected", rawValue.Trim(), parsed.NumericValue.Value,
            parsed.Unit, correctedEntityKey, cancellationToken);
    }

    public Task RejectAsync(long fieldId, CancellationToken cancellationToken = default)
    {
        if (fieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fieldId));
        return _repository.ReviewFieldAsync(fieldId, "Rejected", cancellationToken: cancellationToken);
    }
}
