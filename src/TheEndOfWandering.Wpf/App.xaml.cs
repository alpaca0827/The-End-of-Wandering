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
    public ApplicationDataPaths DataPaths { get; private set; } = null!;
    public string DiagnosticsLogPath => _logger?.LogPath ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TheEndOfWandering", "Logs", "app.log");
    private TesseractOcrProvider? _ocrProvider;
    private RollingFileLogger? _logger;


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
            DataPaths = ApplicationDataPaths.Resolve(e.Args);
            Directory.CreateDirectory(Path.Combine(DataPaths.DataDirectory, "ResonatorImages"));
            Directory.CreateDirectory(Path.Combine(DataPaths.DataDirectory, "EchoImages"));
            Database = new DatabaseInitializer(DataPaths.DatabasePath);
            await Database.InitializeAsync();
            if (!string.IsNullOrWhiteSpace(Database.LastPreMigrationBackupPath))
                _logger?.Info($"Database upgraded with pre-migration backup: {Database.LastPreMigrationBackupPath}");
            var resonatorUseCases = new ResonatorUseCases(new ResonatorRepository(Database));
            var buildUseCases = new BuildUseCases(new BuildRepository(Database));
            var echoUseCases = new EchoUseCases(new EchoRepository(Database));
            var echoLibraryUseCases = new EchoLibraryUseCases(new EchoLibraryRepository(Database), echoUseCases);
            var partyPresetUseCases = new PartyPresetUseCases(new PartyPresetRepository(Database));
            var simulationPlanUseCases = new SimulationPlanUseCases(new SimulationPlanRepository(Database));
            var legacyImportUseCases = new LegacyDatabaseImportUseCases(new LegacyDatabaseImporter(Database));
            var databaseBackupService = new DatabaseBackupService(Database);
            var databaseRestoreService = new DatabaseRestoreService(Database);
            _ocrProvider = new TesseractOcrProvider(Path.Combine(AppContext.BaseDirectory, "tessdata"));
            var screenCapture = new GameWindowScreenCapture();
            var scanUseCases = new ScanUseCases(
                screenCapture,
                _ocrProvider,
                new LabelValueScanFieldParser());
            var autoAssistScanUseCases = new AutoAssistScanUseCases(screenCapture, scanUseCases);
            var scanSessionRepository = new ScanSessionRepository(Database);
            var scanReviewUseCases = new ScanReviewUseCases(scanSessionRepository);
            var echoScanImportUseCases = new EchoScanImportUseCases(scanSessionRepository, echoLibraryUseCases);
            var window = new MainWindow(resonatorUseCases, buildUseCases, echoUseCases, echoLibraryUseCases, partyPresetUseCases,
                simulationPlanUseCases, legacyImportUseCases, databaseBackupService, databaseRestoreService, scanUseCases, autoAssistScanUseCases, scanReviewUseCases, echoScanImportUseCases);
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
