using System.Windows;
using TheEndOfWandering.Infrastructure.Data;
using TheEndOfWandering.Application.UseCases;

namespace TheEndOfWandering.Wpf;

public partial class App : System.Windows.Application
{
    public DatabaseInitializer Database { get; } = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            await Database.InitializeAsync();
            var resonatorUseCases = new ResonatorUseCases(new ResonatorRepository(Database));
            var buildUseCases = new BuildUseCases(new BuildRepository(Database));
            var echoUseCases = new EchoUseCases(new EchoRepository(Database));
            var echoLibraryUseCases = new EchoLibraryUseCases(new EchoLibraryRepository(Database), echoUseCases);
            var legacyImportUseCases = new LegacyDatabaseImportUseCases(new LegacyDatabaseImporter(Database));
            var databaseBackupService = new DatabaseBackupService(Database);
            var databaseRestoreService = new DatabaseRestoreService(Database);
            var window = new MainWindow(resonatorUseCases, buildUseCases, echoUseCases, echoLibraryUseCases, legacyImportUseCases, databaseBackupService, databaseRestoreService);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"앱 초기화에 실패했습니다.\n{ex.Message}",
                "The End of Wandering",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}
