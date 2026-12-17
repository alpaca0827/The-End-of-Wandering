using System.Windows;
using System.IO;
using System.Windows.Threading;
using TheEndOfWandering.Infrastructure.Data;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Infrastructure.Ocr;
using TheEndOfWandering.Wpf.Services;
using TheEndOfWandering.Infrastructure.Diagnostics;

namespace TheEndOfWandering.Wpf;

public partial class App : System.Windows.Application
{
    public DatabaseInitializer Database { get; private set; } = null!;
    private TesseractOcrProvider? _ocrProvider;
    private RollingFileLogger? _logger;

    private static string? ResolveDatabasePath(string[] args)
    {
        string? databasePath = null;

        for (var index = 0; index < args.Length; index++)
        {
            string? value = null;
            if (string.Equals(args[index], "--database", StringComparison.OrdinalIgnoreCase))
            {
                if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                    throw new ArgumentException("--database 옵션 뒤에 DB 파일 경로를 지정해야 합니다.");
                value = args[++index];
            }
            else if (args[index].StartsWith("--database=", StringComparison.OrdinalIgnoreCase))
            {
                value = args[index]["--database=".Length..];
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("--database 옵션 뒤에 DB 파일 경로를 지정해야 합니다.");
            }

            if (value is null)
                continue;

            if (databasePath is not null)
                throw new ArgumentException("--database 옵션은 한 번만 지정할 수 있습니다.");

            databasePath = Path.GetFullPath(value);
        }

        return databasePath;
    }

    static App()
    {
        // Cap every WPF animation clock. Each animation tick forces a re-composite of whatever sits under it
        // (including the full-window backdrop), so an uncapped 60fps timeline is the main GPU cost.
        System.Windows.Media.Animation.Timeline.DesiredFrameRateProperty.OverrideMetadata(
            typeof(System.Windows.Media.Animation.Timeline),
            new FrameworkPropertyMetadata { DefaultValue = 40 });
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logger = new RollingFileLogger();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        _logger.Info("Application startup.");

        try
        {
            Database = new DatabaseInitializer(ResolveDatabasePath(e.Args));
            await Database.InitializeAsync();
            var resonatorUseCases = new ResonatorUseCases(new ResonatorRepository(Database));
            var buildUseCases = new BuildUseCases(new BuildRepository(Database));
            var echoUseCases = new EchoUseCases(new EchoRepository(Database));
            var echoLibraryUseCases = new EchoLibraryUseCases(new EchoLibraryRepository(Database), echoUseCases);
            var legacyImportUseCases = new LegacyDatabaseImportUseCases(new LegacyDatabaseImporter(Database));
            var databaseBackupService = new DatabaseBackupService(Database);
            var databaseRestoreService = new DatabaseRestoreService(Database);
            _ocrProvider = new TesseractOcrProvider(Path.Combine(AppContext.BaseDirectory, "tessdata"));
            var scanUseCases = new ScanUseCases(
                new GameWindowScreenCapture(),
                _ocrProvider,
                new LabelValueScanFieldParser());
            var scanSessionRepository = new ScanSessionRepository(Database);
            var scanReviewUseCases = new ScanReviewUseCases(scanSessionRepository);
            var echoScanImportUseCases = new EchoScanImportUseCases(scanSessionRepository, echoLibraryUseCases);
            var window = new MainWindow(resonatorUseCases, buildUseCases, echoUseCases, echoLibraryUseCases,
                legacyImportUseCases, databaseBackupService, databaseRestoreService, scanUseCases, scanReviewUseCases, echoScanImportUseCases);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            _logger?.Error("Application startup failed.", ex);
            MessageBox.Show(
                $"앱 초기화에 실패했습니다.\n{ex.Message}",
                "The End of Wandering",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e) =>
        _logger?.Error("Unhandled WPF dispatcher exception.", e.Exception);

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        _logger?.Error($"Unhandled process exception. IsTerminating={e.IsTerminating}.", e.ExceptionObject as Exception);

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e) =>
        _logger?.Error("Unobserved task exception.", e.Exception);

    protected override void OnExit(ExitEventArgs e)
    {
        _logger?.Info("Application shutdown.");
        _ocrProvider?.Dispose();
        base.OnExit(e);
    }
}
