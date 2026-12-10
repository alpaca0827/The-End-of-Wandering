using System.Drawing;
using System.Drawing.Imaging;
using WuwaScanner.Core.Services;

namespace WuwaScanner.Core.Services;

public sealed class ImageStorage
{
    private readonly AppPaths _paths;

    public ImageStorage(AppPaths paths)
    {
        _paths = paths;
    }

    public string SavePortrait(Bitmap portrait, string resonatorKey)
    {
        Directory.CreateDirectory(_paths.PortraitsDirectory);
        var fileName = $"{SafeName(resonatorKey)}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
        var path = Path.Combine(_paths.PortraitsDirectory, fileName);
        portrait.Save(path, ImageFormat.Png);
        return _paths.ToStoredPath(path);
    }

    public string? SaveScreenshot(Bitmap screenshot, string resonatorKey)
    {
        Directory.CreateDirectory(_paths.ScreenshotsDirectory);
        var day = Path.Combine(_paths.ScreenshotsDirectory, DateTime.Now.ToString("yyyyMMdd"));
        Directory.CreateDirectory(day);
        var fileName = $"{SafeName(resonatorKey)}_{DateTime.Now:HHmmss_fff}.jpg";
        var path = Path.Combine(day, fileName);
        var encoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(e => e.FormatID == ImageFormat.Jpeg.Guid);
        if (encoder is null)
        {
            screenshot.Save(path, ImageFormat.Jpeg);
        }
        else
        {
            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, 90L);
            screenshot.Save(path, encoder, parameters);
        }

        return _paths.ToStoredPath(path);
    }

    public void DeleteStoredFile(string? storedPath)
    {
        try
        {
            var path = _paths.ResolveStoredPath(storedPath);
            if (path is not null && File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // A missing old portrait is not an application error.
        }
    }

    public void CleanupOldScreenshots(int retentionDays)
    {
        if (retentionDays <= 0) return;
        try
        {
            if (!Directory.Exists(_paths.ScreenshotsDirectory)) return;
            var cutoff = DateTime.Now.AddDays(-retentionDays);
            foreach (var file in Directory.EnumerateFiles(_paths.ScreenshotsDirectory, "*.jpg", SearchOption.AllDirectories))
            {
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
            // Cleanup is best-effort.
        }
    }

    private static string SafeName(string key)
    {
        var clean = new string(key.Where(char.IsLetterOrDigit).Take(32).ToArray());
        return string.IsNullOrWhiteSpace(clean) ? "resonator" : clean;
    }
}

public static class PortraitExtractor
{
    /// <summary>
    /// Crops the character area using user-adjustable ratios. A wrong crop is cosmetic only; the raw
    /// screenshot is still available in scan history when screenshot saving is enabled.
    /// </summary>
    public static Bitmap? Extract(Bitmap screenshot, double x, double y, double width, double height)
    {
        try
        {
            x = Math.Clamp(x, 0, 0.95);
            y = Math.Clamp(y, 0, 0.95);
            width = Math.Clamp(width, 0.05, 1 - x);
            height = Math.Clamp(height, 0.05, 1 - y);

            var rect = new Rectangle(
                (int)Math.Round(screenshot.Width * x),
                (int)Math.Round(screenshot.Height * y),
                (int)Math.Round(screenshot.Width * width),
                (int)Math.Round(screenshot.Height * height));
            if (rect.Width < 8 || rect.Height < 8) return null;
            rect.Intersect(new Rectangle(0, 0, screenshot.Width, screenshot.Height));
            if (rect.Width < 8 || rect.Height < 8) return null;

            var crop = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(crop);
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            graphics.DrawImage(screenshot, new Rectangle(0, 0, crop.Width, crop.Height), rect, GraphicsUnit.Pixel);
            return crop;
        }
        catch
        {
            return null;
        }
    }
}
