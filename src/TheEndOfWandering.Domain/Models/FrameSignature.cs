namespace TheEndOfWandering.Domain.Models;

/// <summary>
/// Low-resolution luminance sample of one captured frame. Each cell is a
/// brightness value 0-255 used only for change detection.
/// </summary>
public sealed record FrameSignature(int Columns, int Rows, IReadOnlyList<byte> Cells);
