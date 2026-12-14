using System.Windows;
using System.IO;
using Microsoft.Win32;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Wpf.ViewModels;

namespace TheEndOfWandering.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly LegacyDatabaseImportUseCases _legacyImportUseCases;

    public MainWindow(ResonatorUseCases resonatorUseCases, BuildUseCases buildUseCases, EchoUseCases echoUseCases,
        EchoLibraryUseCases echoLibraryUseCases, LegacyDatabaseImportUseCases legacyImportUseCases)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(resonatorUseCases, buildUseCases, echoUseCases, echoLibraryUseCases);
        _legacyImportUseCases = legacyImportUseCases;
        DataContext = _viewModel;
        Loaded += async (_, _) => await _viewModel.LoadAsync();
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

    private void ResonatorNavigation_Click(object sender, RoutedEventArgs e)
    {
        ResonatorSection.BringIntoView();
    }

    private void BuildHistoryNavigation_Click(object sender, RoutedEventArgs e)
    {
        BuildHistorySection.BringIntoView();
    }

    private void EchoNavigation_Click(object sender, RoutedEventArgs e)
    {
        EchoSection.BringIntoView();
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
}
