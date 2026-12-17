using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace TheEndOfWandering.Wpf.Converters;

public sealed class ElementIconConverter : IValueConverter
{
    private static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Glacio"] = "M10,0 L10,20 M0,10 L20,10 M3,3 L17,17 M17,3 L3,17",
        ["응결"] = "M10,0 L10,20 M0,10 L20,10 M3,3 L17,17 M17,3 L3,17",
        ["Fusion"] = "M10,0 C12,5 18,7 16,13 C15,18 11,20 8,19 C2,17 2,11 6,7 C6,12 10,13 10,0 Z",
        ["용융"] = "M10,0 C12,5 18,7 16,13 C15,18 11,20 8,19 C2,17 2,11 6,7 C6,12 10,13 10,0 Z",
        ["Electro"] = "M12,0 L4,12 H10 L8,20 L17,8 H11 Z",
        ["전도"] = "M12,0 L4,12 H10 L8,20 L17,8 H11 Z",
        ["Aero"] = "M1,6 C6,2 12,2 19,6 M1,11 C7,7 13,7 19,11 M1,16 C6,12 12,12 19,16",
        ["기류"] = "M1,6 C6,2 12,2 19,6 M1,11 C7,7 13,7 19,11 M1,16 C6,12 12,12 19,16",
        ["Spectro"] = "M10,0 L12.5,7.5 L20,10 L12.5,12.5 L10,20 L7.5,12.5 L0,10 L7.5,7.5 Z",
        ["회절"] = "M10,0 L12.5,7.5 L20,10 L12.5,12.5 L10,20 L7.5,12.5 L0,10 L7.5,7.5 Z",
        ["Havoc"] = "M10,0 L20,10 L10,20 L0,10 Z M10,4 L15,10 L10,16 L5,10 Z",
        ["인멸"] = "M10,0 L20,10 L10,20 L0,10 Z M10,4 L15,10 L10,16 L5,10 Z"
    };

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value?.ToString()?.Trim();
        return key is not null && Icons.TryGetValue(key, out var data) ? Geometry.Parse(data) : Geometry.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class ElementBrushConverter : IValueConverter
{
    private static readonly IReadOnlyDictionary<string, Brush> Brushes = new Dictionary<string, Brush>(StringComparer.OrdinalIgnoreCase)
    {
        ["Glacio"] = Freeze("#79D8FF"),
        ["응결"] = Freeze("#79D8FF"),
        ["Fusion"] = Freeze("#FF9966"),
        ["용융"] = Freeze("#FF9966"),
        ["Electro"] = Freeze("#C58BFF"),
        ["전도"] = Freeze("#C58BFF"),
        ["Aero"] = Freeze("#8BE2B2"),
        ["기류"] = Freeze("#8BE2B2"),
        ["Spectro"] = Freeze("#FFE08A"),
        ["회절"] = Freeze("#FFE08A"),
        ["Havoc"] = Freeze("#E28AC7"),
        ["인멸"] = Freeze("#E28AC7")
    };

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value?.ToString()?.Trim();
        return key is not null && Brushes.TryGetValue(key, out var brush) ? brush : Freeze("#AAB2C8");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static Brush Freeze(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
