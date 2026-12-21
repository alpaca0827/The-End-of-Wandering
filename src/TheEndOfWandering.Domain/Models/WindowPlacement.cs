namespace TheEndOfWandering.Domain.Models;

/// <summary>Saved window bounds in device-independent units.</summary>
public sealed record WindowPlacement(
    double Left,
    double Top,
    double Width,
    double Height,
    bool IsMaximized);

/// <summary>Axis-aligned screen area in device-independent units.</summary>
public sealed record WindowArea(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}
