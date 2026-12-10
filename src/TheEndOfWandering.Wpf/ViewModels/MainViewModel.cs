using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using TheEndOfWandering.Wpf.Data;
using TheEndOfWandering.Wpf.Models;

namespace TheEndOfWandering.Wpf.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ResonatorRepository _repository;
    private string _newResonatorName = "";
    private string _newElement = "";
    private string _newWeaponType = "";
    private string _statusMessage = "로컬 데이터베이스에 연결되었습니다.";

    public ObservableCollection<ResonatorItem> Resonators { get; } = new();

    public string NewResonatorName
    {
        get => _newResonatorName;
        set => SetField(ref _newResonatorName, value);
    }

    public string NewElement
    {
        get => _newElement;
        set => SetField(ref _newElement, value);
    }

    public string NewWeaponType
    {
        get => _newWeaponType;
        set => SetField(ref _newWeaponType, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetField(ref _statusMessage, value);
    }

    public int ResonatorCount => Resonators.Count;

    public MainViewModel(ResonatorRepository repository)
    {
        _repository = repository;
        Resonators.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ResonatorCount));
    }

    public async Task LoadAsync()
    {
        try
        {
            var items = await _repository.GetAllAsync();
            Resonators.Clear();
            foreach (var item in items)
                Resonators.Add(item);

            StatusMessage = $"로컬 데이터베이스 연결됨 · {Resonators.Count}명의 공명자";
        }
        catch (Exception ex)
        {
            StatusMessage = $"데이터를 불러오지 못했습니다: {ex.Message}";
        }
    }

    public async Task AddResonatorAsync()
    {
        if (string.IsNullOrWhiteSpace(NewResonatorName))
        {
            MessageBox.Show("공명자 이름을 입력해 주세요.", "입력 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            await _repository.AddManualAsync(NewResonatorName, NewElement, NewWeaponType);
            NewResonatorName = "";
            NewElement = "";
            NewWeaponType = "";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"공명자를 저장하지 못했습니다.\n{ex.Message}", "저장 오류",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged(string? propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
