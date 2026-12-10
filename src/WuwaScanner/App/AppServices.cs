using WuwaScanner.Capture;
using WuwaScanner.Core;
using WuwaScanner.Core.Services;
using WuwaScanner.Data;
using WuwaScanner.Ocr;

namespace WuwaScanner.App;

/// <summary>Single composition root; constructed once in Program and passed to pages.</summary>
public sealed class AppServices : IDisposable
{
    public AppServices(AppPaths paths, Database database, SettingsService settings, RosterService roster,
        ResonatorRepository repository, ImageStorage images, IOcrEngine ocr, ScannerService scanner)
    {
        Paths = paths;
        Database = database;
        Settings = settings;
        Roster = roster;
        Repository = repository;
        Images = images;
        Ocr = ocr;
        Scanner = scanner;
    }

    public AppPaths Paths { get; }
    public Database Database { get; }
    public SettingsService Settings { get; }
    public RosterService Roster { get; }
    public ResonatorRepository Repository { get; }
    public ImageStorage Images { get; }
    public IOcrEngine Ocr { get; }
    public ScannerService Scanner { get; }

    public void Dispose() => Scanner.Dispose();
}
