using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.Abstractions;

public interface IScanFieldParser
{
    IReadOnlyList<ScanFieldCandidate> Parse(
        ScanScreenType screenType,
        IReadOnlyList<OcrTextBlock> textBlocks);
}
