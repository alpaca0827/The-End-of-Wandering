namespace TheEndOfWandering.Domain.Models;

/// <summary>
/// A stat key and its Korean display label from the OCR label catalog.
/// This is presentation metadata only, not an official game data table.
/// </summary>
public sealed record EchoStatDefinition(string Key, string DisplayName);
