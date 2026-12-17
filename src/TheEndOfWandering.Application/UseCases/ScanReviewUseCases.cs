using System.Globalization;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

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
        if (!Enum.IsDefined(screenType) || screenType == ScanScreenType.Unknown)
            throw new ArgumentOutOfRangeException(nameof(screenType), "스캔 화면 유형을 지정해야 합니다.");
        return _repository.SaveAsync(
            targetResonatorId,
            screenType,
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

    public Task AcceptAsync(long fieldId, CancellationToken cancellationToken = default) =>
        _repository.ReviewFieldAsync(fieldId, "Accepted", cancellationToken: cancellationToken);

    public Task CorrectAsync(
        long fieldId,
        string rawValue,
        CancellationToken cancellationToken = default)
    {
        if (fieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fieldId));
        if (string.IsNullOrWhiteSpace(rawValue))
            throw new ArgumentException("수정할 값을 입력해 주세요.", nameof(rawValue));
        var normalized = rawValue.Trim().Replace("%", "", StringComparison.Ordinal).Trim();
        if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            double.IsNaN(value) || double.IsInfinity(value))
            throw new ArgumentException("수정 값은 유효한 숫자여야 합니다.", nameof(rawValue));
        return _repository.ReviewFieldAsync(fieldId, "Corrected", rawValue.Trim(), value, cancellationToken);
    }

    public Task RejectAsync(long fieldId, CancellationToken cancellationToken = default)
    {
        if (fieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(fieldId));
        return _repository.ReviewFieldAsync(fieldId, "Rejected", cancellationToken: cancellationToken);
    }
}
