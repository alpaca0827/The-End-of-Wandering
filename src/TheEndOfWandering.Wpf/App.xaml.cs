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
            var window = new MainWindow(new ResonatorUseCases(new ResonatorRepository(Database)), new BuildUseCases(new BuildRepository(Database)), new EchoUseCases(new EchoRepository(Database)), new EchoLibraryUseCases(new EchoLibraryRepository(Database), new EchoUseCases(new EchoRepository(Database))), new LegacyDatabaseImportUseCases(new LegacyDatabaseImporter(Database)));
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
