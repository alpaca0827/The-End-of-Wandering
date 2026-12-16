using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace TheEndOfWandering.Wpf.Converters;

public sealed class ResonatorPortraitConverter : IValueConverter
{
    private static readonly string[] SupportedExtensions = [".png", ".jpg", ".jpeg"];

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string gameKey ||
            !gameKey.StartsWith("wuwa:", StringComparison.OrdinalIgnoreCase))
            return null;

        var fileKey = gameKey["wuwa:".Length..];
        if (string.IsNullOrWhiteSpace(fileKey) ||
            fileKey.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not '-' and not '_'))
            return null;

        try
        {
            if (System.Windows.Application.Current is not App app || app.DataPaths is null)
                return null;

            var imageDirectory = Path.Combine(app.DataPaths.DataDirectory, "ResonatorImages");
            foreach (var extension in SupportedExtensions)
            {
                var imagePath = Path.Combine(imageDirectory, fileKey + extension);
                if (!File.Exists(imagePath))
                    continue;

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                image.UriSource = new Uri(imagePath, UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
