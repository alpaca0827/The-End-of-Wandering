using System.Text;

namespace WuwaScanner.Core;

/// <summary>
/// Local data locations. Everything stays on this PC; no network access is used by the app.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string? rootOverride = null)
    {
        Root = Path.GetFullPath(rootOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheEndOfWandering"));
        BaseDirectory = AppContext.BaseDirectory;
    }

    public string Root { get; }
    public string BaseDirectory { get; }
    public string DatabasePath => Path.Combine(Root, "wuwa-scanner.db");
    public string PortraitsDirectory => Path.Combine(Root, "portraits");
    public string ScreenshotsDirectory => Path.Combine(Root, "screenshots");
    public string LogsDirectory => Path.Combine(Root, "logs");
    public string ExportsDirectory => Path.Combine(Root, "exports");
    public string TessdataDirectory => Path.Combine(BaseDirectory, "tessdata");
    public string RosterFile => Path.Combine(BaseDirectory, "Assets", "resonators.json");

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(PortraitsDirectory);
        Directory.CreateDirectory(ScreenshotsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ExportsDirectory);
    }

    /// <summary>Returns an absolute path for a path stored relative to the data root.</summary>
    public string? ResolveStoredPath(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return null;
        return Path.IsPathRooted(storedPath) ? storedPath : Path.Combine(Root, storedPath);
    }

    /// <summary>Stores paths relative to the data root when possible, so backups remain portable.</summary>
    public string ToStoredPath(string absolutePath)
    {
        var full = Path.GetFullPath(absolutePath);
        var root = Path.GetFullPath(Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? full[root.Length..]
            : full;
    }
}
