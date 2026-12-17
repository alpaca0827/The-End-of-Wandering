using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Application.UseCases;

/// <summary>
/// Imports only explicitly selected and reviewed Echo scan fields into the un-equipped Echo Library.
/// Echo identity metadata and main/sub-stat assignment are supplied by the user, never inferred.
/// </summary>
public sealed class EchoScanImportUseCases
{
    private readonly IScanSessionRepository _scanRepository;
    private readonly EchoLibraryUseCases _echoLibrary;

    public EchoScanImportUseCases(
        IScanSessionRepository scanRepository,
        EchoLibraryUseCases echoLibrary)
    {
        _scanRepository = scanRepository ?? throw new ArgumentNullException(nameof(scanRepository));
        _echoLibrary = echoLibrary ?? throw new ArgumentNullException(nameof(echoLibrary));
    }

    public async Task<long> ImportReviewedAsync(
        long sessionId,
        string name,
        int? cost,
        string? setKey,
        int? level,
        long mainStatFieldId,
        IReadOnlyCollection<long> subStatFieldIds,
        CancellationToken cancellationToken = default)
    {
        if (sessionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(sessionId));
        if (mainStatFieldId <= 0)
            throw new ArgumentOutOfRangeException(nameof(mainStatFieldId));
        ArgumentNullException.ThrowIfNull(subStatFieldIds);

        var selectedIds = new HashSet<long> { mainStatFieldId };
        foreach (var fieldId in subStatFieldIds)
        {
            if (fieldId <= 0)
                throw new ArgumentOutOfRangeException(nameof(subStatFieldIds), "스탯 필드 ID는 양수여야 합니다.");
            if (!selectedIds.Add(fieldId))
                throw new ArgumentException("주옵션과 부옵션 필드 ID는 중복될 수 없습니다.", nameof(subStatFieldIds));
        }

        var fields = await _scanRepository.GetFieldsAsync(sessionId, cancellationToken);
        var selected = fields.Where(field => selectedIds.Contains(field.Id)).ToDictionary(field => field.Id);
        if (selected.Count != selectedIds.Count)
            throw new InvalidOperationException("선택한 스탯 필드 중 스캔 세션에서 찾을 수 없는 항목이 있습니다.");

        var ordered = new List<ScanFieldRecord> { selected[mainStatFieldId] };
        ordered.AddRange(subStatFieldIds.Select(id => selected[id]));

        foreach (var field in ordered)
        {
            if (field.ScanSessionId != sessionId || !string.Equals(field.EntityType, "Echo", StringComparison.Ordinal))
                throw new InvalidOperationException("에코 스캔에서 생성된 필드만 가져올 수 있습니다.");
            if (field.ReviewStatus is not ("Accepted" or "Corrected"))
                throw new InvalidOperationException("승인 또는 수정 완료된 필드만 에코 보관함에 가져올 수 있습니다.");
            if (string.IsNullOrWhiteSpace(field.EntityKey))
                throw new InvalidOperationException($"'{field.FieldKey}' 필드의 스탯 종류를 확인할 수 없습니다.");

            var normalized = EchoStatNormalizationRules.Normalize(field.FieldKey, field.RawValue);
            if (!normalized.Success || normalized.Stat is null)
                throw new InvalidOperationException($"'{field.FieldKey}' 필드를 에코 스탯으로 정규화할 수 없습니다. {normalized.Error}");
            if (!normalized.NumericValueParsed || normalized.Stat.NumericValue is null ||
                double.IsNaN(normalized.Stat.NumericValue.Value) || double.IsInfinity(normalized.Stat.NumericValue.Value))
                throw new InvalidOperationException($"'{field.FieldKey}' 필드에 유효한 숫자 값이 없습니다.");
            if (!string.Equals(field.EntityKey, normalized.Stat.StatKey, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"'{field.FieldKey}' 필드의 저장된 스탯 키와 정규화 결과가 일치하지 않습니다.");
        }

        var duplicateStatKey = ordered
            .Select(field => field.EntityKey!.Trim())
            .GroupBy(key => key, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateStatKey is not null)
            throw new InvalidOperationException($"에코 주옵션과 부옵션에 '{duplicateStatKey.Key}' 스탯을 중복 지정할 수 없습니다.");

        var main = NormalizeEchoStat(ordered[0], 0);
        var subStats = ordered.Skip(1).Select((field, index) => NormalizeEchoStat(field, index)).ToArray();

        return await _echoLibrary.AddAsync(
            name,
            cost,
            setKey,
            level,
            main,
            subStats,
            cancellationToken);
    }

    private static EchoStatInput NormalizeEchoStat(ScanFieldRecord field, int displayOrder)
    {
        var normalized = EchoStatNormalizationRules.Normalize(field.FieldKey, field.RawValue, displayOrder);
        return normalized.Stat ?? throw new InvalidOperationException(
            $"'{field.FieldKey}' 필드를 에코 스탯으로 정규화할 수 없습니다. {normalized.Error}");
    }
}
