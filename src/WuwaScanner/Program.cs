using WuwaScanner.App;
using WuwaScanner.Core;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Services;
using WuwaScanner.Data;
using WuwaScanner.Ocr;
using WuwaScanner.App.Pages;

namespace WuwaScanner;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.ThreadException += (_, e) => ReportUnhandled(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportUnhandled(e.ExceptionObject as Exception);

        var paths = new AppPaths();
        paths.EnsureCreated();
        AppLog.Initialize(paths.LogsDirectory);
        AppLog.Info("The End of Wandering을 시작합니다.");

        var database = new Database(paths.DatabasePath);
        database.Initialize();

        var settings = new SettingsService(database);
        settings.Load();

        var roster = new RosterService();
        roster.Load(paths.RosterFile);

        var images = new ImageStorage(paths);
        var repository = new ResonatorRepository(database, paths);
        var ocr = new TesseractOcrEngine(paths.TessdataDirectory, settings.Current.OcrLanguages);
        var scanner = new ScannerService(paths, settings, repository, images, roster, ocr);
        var services = new AppServices(paths, database, settings, roster, repository, images, ocr, scanner);

        try
        {
            Application.Run(new MainForm(services));
        }
        finally
        {
            services.Dispose();
            AppLog.Info("The End of Wandering을 종료합니다.");
        }
    }

    private static void ReportUnhandled(Exception? exception)
    {
        if (exception is null) return;
        AppLog.Exception("처리되지 않은 오류", exception);
        try
        {
            MessageBox.Show(
                "예상하지 못한 오류가 발생했습니다.\n로그를 확인해주세요.\n\n" + exception.Message,
                "The End of Wandering", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch
        {
            // Nothing else can be done here.
        }
    }
}
