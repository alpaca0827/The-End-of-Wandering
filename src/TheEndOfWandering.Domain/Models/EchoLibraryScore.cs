using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Models;

public sealed record EchoLibraryScore(
    EchoLibraryRecord Echo,
    EchoStatScoreResult Score);
