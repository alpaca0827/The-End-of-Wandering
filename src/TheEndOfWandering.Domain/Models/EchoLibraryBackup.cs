namespace TheEndOfWandering.Domain.Models;

/// <summary>A portable JSON exchange document for the standalone echo library.</summary>
public sealed record EchoLibraryBackupDocument(
    int SchemaVersion,
    string DataVersion,
    string Source,
    DateTimeOffset ExportedAt,
    IReadOnlyList<EchoLibraryBackupEcho> Echoes);

/// <summary>One echo entry in an exchange document. Ids and save times are assigned on import.</summary>
public sealed record EchoLibraryBackupEcho(
    string Name,
    int? Cost,
    string? SetKey,
    int? Level,
    EchoStatInput MainStat,
    IReadOnlyList<EchoStatInput> SubStats);

/// <summary>Validated summary shown to the user before an import is confirmed.</summary>
public sealed record EchoLibraryBackupPreview(
    int SchemaVersion,
    string DataVersion,
    string Source,
    DateTimeOffset ExportedAt,
    int EchoCount,
    IReadOnlyList<string> SetKeys,
    IReadOnlyList<EchoLibraryBackupPreviewStat> MainStats);

public sealed record EchoLibraryBackupPreviewStat(string StatKey, int Count);
