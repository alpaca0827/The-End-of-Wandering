using System.Windows;
using System.IO;
using System.Diagnostics;
using Microsoft.Win32;
using TheEndOfWandering.Application.UseCases;
using System.Text.Json;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;
using TheEndOfWandering.Wpf.ViewModels;
using TheEndOfWandering.Infrastructure.Data;
using TheEndOfWandering.Infrastructure.Diagnostics;

namespace TheEndOfWandering.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly LegacyDatabaseImportUseCases _legacyImportUseCases;
    private readonly DatabaseBackupService _databaseBackupService;
    private readonly DatabaseRestoreService _databaseRestoreService;
    private readonly EchoWeightProfileStore _echoWeightProfileStore;
    private readonly WindowPlacementStore _windowPlacementStore;
    private readonly PartyPresetUseCases _partyPresetUseCases;
    private readonly SimulationPlanUseCases _simulationPlanUseCases;
    private readonly ResonatorUseCases _resonatorUseCases;
    private readonly BuildUseCases _buildUseCases;

    public MainWindow(ResonatorUseCases resonatorUseCases, BuildUseCases buildUseCases, EchoUseCases echoUseCases,
        EchoLibraryUseCases echoLibraryUseCases, PartyPresetUseCases partyPresetUseCases, SimulationPlanUseCases simulationPlanUseCases,
        LegacyDatabaseImportUseCases legacyImportUseCases,
        DatabaseBackupService databaseBackupService, DatabaseRestoreService databaseRestoreService, ScanUseCases scanUseCases, ScanReviewUseCases scanReviewUseCases, EchoScanImportUseCases echoScanImportUseCases)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(resonatorUseCases, buildUseCases, echoUseCases, echoLibraryUseCases, scanUseCases, scanReviewUseCases, echoScanImportUseCases);
        _partyPresetUseCases = partyPresetUseCases;
        _simulationPlanUseCases = simulationPlanUseCases;
        _resonatorUseCases = resonatorUseCases;
        _buildUseCases = buildUseCases;
        _legacyImportUseCases = legacyImportUseCases;
        _databaseBackupService = databaseBackupService;
        _databaseRestoreService = databaseRestoreService;
        DataContext = _viewModel;
        _pages = new FrameworkElement[] { DashboardPage, ResonatorPage, BuildPage, EchoPage, ScanPage, SettingsPage };
        _navItems = new[] { NavDashboard, NavResonator, NavBuild, NavEcho, NavScan, NavSettings };
        var app = (App)System.Windows.Application.Current;
        _echoWeightProfileStore = new EchoWeightProfileStore(app.DataPaths.DataDirectory);
        _windowPlacementStore = new WindowPlacementStore(app.DataPaths.DataDirectory);
        ApplySavedWindowPlacement();
        DataDirectoryPathText.Text = app.DataPaths.DataDirectory;
        DatabasePathText.Text = app.DataPaths.DatabasePath;
        LogPathText.Text = app.DiagnosticsLogPath;
        Loaded += async (_, _) =>
        {
            PlayOpening();
            try
            {
                _viewModel.EchoLibraryWeightsText = await _echoWeightProfileStore.LoadAsync() ?? "";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"저장된 에코 가중치를 불러오지 못했습니다.\n{ex.Message}",
                    "가중치 불러오기 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            await _viewModel.LoadAsync();
        };
        StateChanged += (_, _) => UpdateMaximizeState();
        Closing += (_, _) => SaveWindowPlacement();
        // Keep the expensive procedural backdrop at a steady half-refresh rate while active.
        // Interactive WPF storyboards are not globally capped and follow the display compositor.
        Activated += (_, _) => Sky.FrameRate = 30;
        Deactivated += (_, _) => Sky.FrameRate = 12;
        NavRail.SizeChanged += (_, _) => PlaceNavIndicator(_currentPage, animate: false);
    }

    private void ApplySavedWindowPlacement()
    {
        try
        {
            var placement = WindowPlacementRules.Resolve(
                _windowPlacementStore.Load(),
                new WindowArea(
                    SystemParameters.VirtualScreenLeft,
                    SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth,
                    SystemParameters.VirtualScreenHeight),
                new WindowArea(
                    SystemParameters.WorkArea.Left,
                    SystemParameters.WorkArea.Top,
                    SystemParameters.WorkArea.Width,
                    SystemParameters.WorkArea.Height));

            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = placement.Left;
            Top = placement.Top;
            Width = placement.Width;
            Height = placement.Height;
            if (placement.IsMaximized)
                WindowState = WindowState.Maximized;
        }
        catch (Exception ex)
        {
            // A broken or unreadable placement file must not block startup.
            Debug.WriteLine($"창 위치 정보를 적용하지 못했습니다: {ex.Message}");
        }
    }

    private void SaveWindowPlacement()
    {
        try
        {
            var bounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height)
                : RestoreBounds;
            if (bounds.IsEmpty ||
                !double.IsFinite(bounds.Left) || !double.IsFinite(bounds.Top) ||
                !double.IsFinite(bounds.Width) || !double.IsFinite(bounds.Height))
                return;

            _windowPlacementStore.Save(new WindowPlacement(
                bounds.Left,
                bounds.Top,
                bounds.Width,
                bounds.Height,
                WindowState == WindowState.Maximized));
        }
        catch (Exception ex)
        {
            // Closing must continue even when the placement cannot be saved.
            Debug.WriteLine($"창 위치 정보를 저장하지 못했습니다: {ex.Message}");
        }
    }

    private void OpenPartyPresets_Click(object sender, RoutedEventArgs e)
    {
        var window = new PartyPresetWindow(_partyPresetUseCases, _resonatorUseCases, _buildUseCases)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void OpenSimulationPlans_Click(object sender, RoutedEventArgs e)
    {
        var window = new SimulationPlanWindow(_simulationPlanUseCases, _partyPresetUseCases, _resonatorUseCases)
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void OpenSubstatProbability_Click(object sender, RoutedEventArgs e)
    {
        var window = new SubstatProbabilityWindow
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private void OpenSubstatReroll_Click(object sender, RoutedEventArgs e)
    {
        var window = new SubstatRerollWindow
        {
            Owner = this
        };
        window.ShowDialog();
    }

    private async void AcceptScanField_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.AcceptSelectedScanFieldAsync();

    private async void CorrectScanField_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.CorrectSelectedScanFieldAsync();

    private async void RejectScanField_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.RejectSelectedScanFieldAsync();

    private async void ImportReviewedEchoScan_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.ImportReviewedEchoScanAsync();

    private async void ExportDiagnosticsLogs_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "진단 로그 ZIP 저장",
            Filter = "ZIP 파일 (*.zip)|*.zip",
            DefaultExt = ".zip",
            AddExtension = true,
            FileName = $"the-end-of-wandering-logs-{DateTime.Now:yyyyMMdd-HHmmss}.zip"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        var confirmation = MessageBox.Show(
            "진단 로그에는 예외 정보와 PC의 로컬 파일 경로가 포함될 수 있습니다.\n" +
            "다른 사람에게 전달하기 전에 ZIP 내용을 확인하세요.\n" +
            "내보내기는 이 PC에서 파일을 생성할 뿐, 데이터를 전송하지 않습니다. 계속할까요?",
            "진단 로그 개인정보 안내", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
            return;

        try
        {
            var app = (App)System.Windows.Application.Current;
            var count = await new DiagnosticsLogExportService().ExportAsync(app.DiagnosticsLogPath, dialog.FileName);
            MessageBox.Show($"진단 로그 {count}개 파일을 ZIP으로 내보냈습니다.",
                "로그 내보내기 완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"진단 로그를 내보내지 못했습니다.\n{ex.Message}",
                "로그 내보내기 오류", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CopyDataDirectory_Click(object sender, RoutedEventArgs e) => CopyPath(DataDirectoryPathText.Text);
    private void CopyDatabasePath_Click(object sender, RoutedEventArgs e) => CopyPath(DatabasePathText.Text);
    private void CopyLogPath_Click(object sender, RoutedEventArgs e) => CopyPath(LogPathText.Text);

    private static void CopyPath(string path)
    {
        try
        {
            Clipboard.SetText(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"경로를 클립보드에 복사하지 못했습니다.\n{ex.Message}",
                "경로 복사 오류", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenDataDirectory_Click(object sender, RoutedEventArgs e) => OpenDirectory(DataDirectoryPathText.Text);
    private void OpenLogDirectory_Click(object sender, RoutedEventArgs e) =>
        OpenDirectory(Path.GetDirectoryName(LogPathText.Text) ?? "");

    private static void OpenDirectory(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidOperationException("폴더 경로가 비어 있습니다.");
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"폴더를 열지 못했습니다.\n{ex.Message}",
                "폴더 열기 오류", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BackupDatabase_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "전체 데이터베이스 백업 저장",
            Filter = "SQLite 데이터베이스 (*.db)|*.db|모든 파일 (*.*)|*.*",
            DefaultExt = ".db",
            AddExtension = true,
            FileName = $"wandering-backup-{DateTime.Now:yyyyMMdd-HHmmss}.db"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            await _databaseBackupService.CreateBackupAsync(dialog.FileName);
            MessageBox.Show(
                "공명자, 빌드 이력, 스탯, 에코 슬롯 및 에코 보관함을 포함한 전체 데이터베이스를 백업했습니다.",
                "데이터베이스 백업",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"데이터베이스 백업에 실패했습니다.\n{ex.Message}",
                "백업 오류",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void RestoreDatabase_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "전체 데이터베이스 백업 선택",
            Filter = "SQLite 데이터베이스 (*.db)|*.db|모든 파일 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
            return;

        var confirmation = MessageBox.Show(
            "선택한 백업으로 현재 데이터베이스 전체를 교체합니다.\n" +
            "복원 전에 현재 데이터베이스의 안전 백업을 자동으로 생성합니다.\n" +
            "복원이 완료되면 앱이 종료되며, 다시 실행해야 합니다. 계속할까요?",
            "전체 데이터베이스 복원",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirmation != MessageBoxResult.Yes)
            return;

        try
        {
            await _databaseRestoreService.RestoreAsync(dialog.FileName);
            MessageBox.Show(
                "데이터베이스 복원이 완료되었습니다.\n앱을 다시 실행하면 복원된 데이터가 적용됩니다.",
                "복원 완료",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            System.Windows.Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"데이터베이스 복원에 실패했습니다. 기존 데이터베이스를 롤백하도록 시도했습니다.\n{ex.Message}",
                "복원 오류",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void ImportLegacyDatabase_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "기존 WinForms 데이터베이스 선택",
            Filter = "SQLite 데이터베이스 (*.db;*.sqlite)|*.db;*.sqlite|모든 파일 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TheEndOfWandering"),
            FileName = "wuwa-scanner.db"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        var confirmation = MessageBox.Show(
            "선택한 파일에서 공명자 정보와 현재 스탯만 가져옵니다.\n" +
            "원본 파일은 읽기 전용으로 열며 수정하거나 삭제하지 않습니다.\n" +
            "가져온 빌드는 검토 필요 상태로 저장됩니다. 계속할까요?",
            "WinForms 데이터 가져오기",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirmation != MessageBoxResult.Yes)
            return;

        try
        {
            var result = await _legacyImportUseCases.ImportAsync(dialog.FileName);
            await _viewModel.LoadAsync();
            MessageBox.Show(
                $"가져오기 결과\n\n" +
                $"[공명자]\n원본: {result.SourceResonators}명\n" +
                $"가져오기 대상: {result.EligibleResonators}명\n" +
                $"이번에 가져옴: {result.ImportedResonators}명\n" +
                $"이미 가져온 항목: {result.SkippedResonators}명\n" +
                $"이름이 비어 제외됨: {result.IgnoredResonators}명\n\n" +
                $"[스탯]\n원본: {result.SourceStats}개\n" +
                $"유효한 스탯: {result.EligibleStats}개\n" +
                $"이번에 가져옴: {result.ImportedStats}개\n" +
                $"중복 이관 대상: {result.SkippedStats}개\n" +
                $"유효하지 않아 제외됨: {result.IgnoredStats}개\n\n" +
                $"생성된 빌드: {result.ImportedBuilds}개\n" +
                "가져온 빌드는 검토 필요 상태로 저장되었습니다.",
                "WinForms 데이터 가져오기",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"데이터를 가져오지 못했습니다.\n{ex.Message}",
                "WinForms 데이터 가져오기",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void ExportEchoLibrary_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "에코 보관함 백업 저장",
            Filter = "JSON 파일 (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = $"echo-library-{DateTime.Now:yyyyMMdd-HHmmss}.json"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var echoes = await _viewModel.GetEchoLibraryForBackupAsync();
            var backup = new EchoLibraryBackup
            {
                Version = 1,
                ExportedAt = DateTimeOffset.Now,
                Echoes = echoes.Select(echo => new EchoLibraryBackupItem
                {
                    Name = echo.NameRaw,
                    Cost = echo.Cost,
                    SetKey = echo.SetKey,
                    Level = echo.Level,
                    MainStat = echo.MainStat,
                    SubStats = echo.SubStats
                }).ToList()
            };
            var json = JsonSerializer.Serialize(backup, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(dialog.FileName, json);
            MessageBox.Show($"에코 {backup.Echoes.Count}개를 백업했습니다.", "에코 보관함 백업",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"백업 파일을 저장하지 못했습니다.\n{ex.Message}", "백업 오류",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ImportEchoLibrary_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "에코 보관함 백업 선택",
            Filter = "JSON 파일 (*.json)|*.json|모든 파일 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var json = await File.ReadAllTextAsync(dialog.FileName);
            var backup = JsonSerializer.Deserialize<EchoLibraryBackup>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (backup is null || backup.Version != 1 || backup.Echoes is null ||
                backup.Echoes.Count > 5000)
                throw new InvalidDataException("지원하지 않는 백업 형식이거나 에코 개수가 올바르지 않습니다.");

            foreach (var echo in backup.Echoes)
            {
                if (echo.MainStat is null || echo.SubStats is null)
                    throw new InvalidDataException("주옵션 또는 부옵션 데이터가 누락된 항목이 있습니다.");

                EchoRules.ValidateSlot(1, 1, echo.Name, echo.Cost, echo.Level, echo.MainStat, echo.SubStats);
            }

            var confirmation = MessageBox.Show(
                $"백업에서 에코 {backup.Echoes.Count}개를 가져옵니다.\n" +
                "기존 보관함 항목은 삭제하거나 덮어쓰지 않으며, 동일한 에코도 새 항목으로 추가됩니다. 계속할까요?",
                "에코 보관함 복원", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (confirmation != MessageBoxResult.Yes)
                return;

            var importItems = backup.Echoes.Select(echo => new EchoLibraryRecord
            {
                NameRaw = echo.Name,
                Cost = echo.Cost,
                SetKey = echo.SetKey,
                Level = echo.Level,
                MainStat = echo.MainStat!,
                SubStats = echo.SubStats!
            }).ToList();

            await _viewModel.ImportEchoLibraryItemsAsync(importItems);
            await _viewModel.RefreshEchoLibraryAsync();
            MessageBox.Show($"에코 {backup.Echoes.Count}개를 보관함에 복원했습니다.",
                "에코 보관함 복원", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"백업을 복원하지 못했습니다.\n{ex.Message}", "복원 오류",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private sealed class EchoLibraryBackup
    {
        public EchoLibraryBackup() { }

        public int Version { get; set; }
        public DateTimeOffset ExportedAt { get; set; }
        public List<EchoLibraryBackupItem> Echoes { get; set; } = new();
    }

    private sealed class EchoLibraryBackupItem
    {
        public EchoLibraryBackupItem() { }

        public string Name { get; set; } = "";
        public int? Cost { get; set; }
        public string? SetKey { get; set; }
        public int? Level { get; set; }
        public EchoStatInput? MainStat { get; set; }
        public List<EchoStatInput>? SubStats { get; set; }
    }

    private void OpenResonatorImages_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)System.Windows.Application.Current;
        var directory = Path.Combine(app.DataPaths.DataDirectory, "ResonatorImages");
        Directory.CreateDirectory(directory);
        Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
    }

    private async void RefreshResonatorImages_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.RefreshResonatorImagesAsync();
        MessageBox.Show("공명자 이미지 목록을 새로고침했습니다.", "이미지 새로고침",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OpenEchoImages_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)System.Windows.Application.Current;
        var directory = Path.Combine(app.DataPaths.DataDirectory, "EchoImages");
        Directory.CreateDirectory(directory);
        Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
    }

    private void RefreshEchoImages_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshEchoImages();
        MessageBox.Show("에코 이미지 목록을 새로고침했습니다.", "이미지 새로고침",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void AddResonator_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.AddResonatorAsync();
    }

    private async void UpdateResonator_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.UpdateResonatorAsync();
    }

    private async void DeactivateResonator_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.DeactivateResonatorAsync();
    }

    private void ClearEditor_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ClearEditor();
    }

    private void AddEchoSubStat_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddEchoSubStat();
    }

    private async void SaveEchoSlot_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SaveEchoSlotAsync();
    }

    private async void RemoveEchoSlot_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.RemoveEchoSlotAsync();
    }

    private async void ApplyEchoLibraryScoreSort_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ApplyEchoLibraryScoreSortAsync();
    }

    private async void OptimizeEchoBuild_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.OptimizeEchoBuildAsync();
    }

    private async void ApplyEchoBuildOptimization_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ApplyEchoBuildOptimizationAsync();
    }

    private async void SaveEchoLibraryWeights_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _echoWeightProfileStore.SaveAsync(_viewModel.EchoLibraryWeightsText);
            MessageBox.Show("에코 가중치 프로필을 저장했습니다. 다음 실행에도 유지됩니다.",
                "가중치 저장", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"에코 가중치 프로필을 저장하지 못했습니다.\n{ex.Message}",
                "가중치 저장 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ResetEchoLibraryFilters_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ResetEchoLibraryFilters();
    }

    private async void SaveEchoToLibrary_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SaveCurrentEchoToLibraryAsync();
    }

    private async void UpdateLibraryEcho_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.UpdateSelectedLibraryEchoAsync();
    }

    private async void EquipLibraryEcho_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.EquipSelectedLibraryEchoAsync();
    }

    private async void DeleteLibraryEcho_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.DeleteSelectedLibraryEchoAsync();
    }

    private async void SaveBuildMetadata_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SaveSelectedBuildMetadataAsync();
    }

    private async void SaveBuildStats_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.SaveSelectedBuildStatsAsync();
    }

    private async void CloneBuild_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.CloneSelectedBuildAsync();
    }

    private async void ConfirmBuild_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ConfirmSelectedBuildAsync();
    }

    private void AddBuildStat_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.AddBuildStat();
    }

    private async void CreateBuild_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.CreateBuildAsync();
    }

    private async void ScanGameWindow_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ScanGameWindowAsync();
    }

    private async void ApplyScanResults_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ApplyScanResultsToDraftAsync();
    }
}
