using System.Windows;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Wpf.ViewModels;

namespace TheEndOfWandering.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(ResonatorUseCases resonatorUseCases, BuildUseCases buildUseCases, EchoUseCases echoUseCases)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(resonatorUseCases, buildUseCases, echoUseCases);
        DataContext = _viewModel;
        Loaded += async (_, _) => await _viewModel.LoadAsync();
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
