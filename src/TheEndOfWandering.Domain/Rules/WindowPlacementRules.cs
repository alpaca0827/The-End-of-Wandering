using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Keeps a saved window placement usable when the screen layout changed.
/// All values are device-independent units and no UI framework types are used.
/// </summary>
public static class WindowPlacementRules
{
    public const double MinimumWidth = 960;
    public const double MinimumHeight = 640;
    public const double DefaultWidth = 1440;
    public const double DefaultHeight = 900;
    public const double MaximumWidth = 10000;
    public const double MaximumHeight = 10000;

    /// <summary>
    /// Minimum visible part of the saved window that must remain on screen
    /// before the placement is kept instead of being re-centered.
    /// </summary>
    public const double MinimumVisibleWidth = 200;
    public const double MinimumVisibleHeight = 100;

    public static WindowPlacement Resolve(
        WindowPlacement? saved,
        WindowArea virtualScreen,
        WindowArea primaryWorkArea)
    {
        ValidateArea(virtualScreen, nameof(virtualScreen));
        ValidateArea(primaryWorkArea, nameof(primaryWorkArea));

        var fallback = CenterIn(primaryWorkArea);
        if (saved is null || !IsFinite(saved) || saved.Width <= 0 || saved.Height <= 0)
            return fallback;

        var width = Clamp(
            saved.Width,
            MinimumWidth,
            Math.Min(MaximumWidth, Math.Max(MinimumWidth, virtualScreen.Width)));
        var height = Clamp(
            saved.Height,
            MinimumHeight,
            Math.Min(MaximumHeight, Math.Max(MinimumHeight, virtualScreen.Height)));

        var visibleWidth = Math.Min(saved.Left + width, virtualScreen.Right) - Math.Max(saved.Left, virtualScreen.Left);
        var visibleHeight = Math.Min(saved.Top + height, virtualScreen.Bottom) - Math.Max(saved.Top, virtualScreen.Top);
        if (visibleWidth < Math.Min(MinimumVisibleWidth, width) ||
            visibleHeight < Math.Min(MinimumVisibleHeight, height))
            return fallback with { IsMaximized = saved.IsMaximized };

        var left = Clamp(saved.Left, virtualScreen.Left, Math.Max(virtualScreen.Left, virtualScreen.Right - width));
        var top = Clamp(saved.Top, virtualScreen.Top, Math.Max(virtualScreen.Top, virtualScreen.Bottom - height));
        return new WindowPlacement(left, top, width, height, saved.IsMaximized);
    }

    public static void Validate(WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (!IsFinite(placement) ||
            placement.Width is < MinimumWidth or > MaximumWidth ||
            placement.Height is < MinimumHeight or > MaximumHeight)
            throw new ArgumentOutOfRangeException(
                nameof(placement),
                "창 위치 값은 유한한 숫자여야 하고 크기는 허용 범위 안이어야 합니다.");
    }

    private static WindowPlacement CenterIn(WindowArea area)
    {
        var width = Clamp(DefaultWidth, MinimumWidth, Math.Min(MaximumWidth, Math.Max(MinimumWidth, area.Width)));
        var height = Clamp(DefaultHeight, MinimumHeight, Math.Min(MaximumHeight, Math.Max(MinimumHeight, area.Height)));
        var left = area.Left + Math.Max(0, (area.Width - width) / 2);
        var top = area.Top + Math.Max(0, (area.Height - height) / 2);
        return new WindowPlacement(left, top, width, height, false);
    }

    private static void ValidateArea(WindowArea area, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(area, parameterName);
        if (!double.IsFinite(area.Left) || !double.IsFinite(area.Top) ||
            !double.IsFinite(area.Width) || !double.IsFinite(area.Height) ||
            area.Width <= 0 || area.Height <= 0)
            throw new ArgumentException("화면 영역은 유한한 좌표와 양수 크기여야 합니다.", parameterName);
    }

    private static bool IsFinite(WindowPlacement placement) =>
        double.IsFinite(placement.Left) &&
        double.IsFinite(placement.Top) &&
        double.IsFinite(placement.Width) &&
        double.IsFinite(placement.Height);

    private static double Clamp(double value, double minimum, double maximum) =>
        Math.Min(Math.Max(value, minimum), maximum);
}
