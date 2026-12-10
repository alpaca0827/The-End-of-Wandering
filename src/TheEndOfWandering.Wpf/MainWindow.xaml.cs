using System.Windows;
using TheEndOfWandering.Wpf.Data;
using TheEndOfWandering.Wpf.ViewModels;

namespace TheEndOfWandering.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(ResonatorRepository repository)
    {
        InitializeComponent();
        _viewModel = new MainViewModel(repository);
        DataContext = _viewModel;
        Loaded += async (_, _) => await _viewModel.LoadAsync();
    }

    private async void AddResonator_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.AddResonatorAsync();
    }
}
