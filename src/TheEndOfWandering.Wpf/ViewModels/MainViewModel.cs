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
    private ResonatorItem? _selectedResonator;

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

    public ResonatorItem? SelectedResonator
    {
        get => _selectedResonator;
        set
        {
            if (!SetField(ref _selectedResonator, value))
                return;

            if (value is not null)
            {
                NewResonatorName = value.Name;
                NewElement = value.ElementKey ?? "";
                NewWeaponType = value.WeaponTypeKey ?? "";
            }

            OnPropertyChanged(nameof(IsResonatorSelected));
        }
    }

    public bool IsResonatorSelected => SelectedResonator is { IsManual: true };
    public int ResonatorCount => Resonators.Count;

    public MainViewModel(ResonatorRepository repository)
    {
        _repository = repository;
        Resonators.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ResonatorCount));
    }

    public async Task LoadAsync(long? selectId = null)
    {
        try
        {
            var items = await _repository.GetAllAsync();
            Resonators.Clear();

            foreach (var item in items)
                Resonators.Add(item);

            SelectedResonator = selectId.HasValue
                ? Resonators.FirstOrDefault(item => item.Id == selectId.Value)
                : null;

            StatusMessage = $"로컬 데이터베이스 연결됨 · {Resonators.Count}명의 공명자";
        }
        catch (Exception ex)
        {
            StatusMessage = $"데이터를 불러오지 못했습니다: {ex.Message}";
        }
    }

    public async Task AddResonatorAsync()
    {
        if (!ValidateInput())
            return;

        try
        {
            await _repository.AddManualAsync(NewResonatorName, NewElement, NewWeaponType);
            ClearEditor();
            await LoadAsync();
            StatusMessage = "공명자를 추가했습니다.";
        }
        catch (Exception ex)
        {
            ShowError("공명자를 저장하지 못했습니다.", ex);
        }
    }

    public async Task UpdateResonatorAsync()
    {
        if (SelectedResonator is null || !SelectedResonator.IsManual)
        {
            MessageBox.Show("수정할 수 있는 수동 등록 공명자를 선택해 주세요.", "선택 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!ValidateInput())
            return;

        try
        {
            var id = SelectedResonator.Id;
            await _repository.UpdateManualAsync(id, NewResonatorName, NewElement, NewWeaponType);
            await LoadAsync(id);
            StatusMessage = "공명자 정보를 수정했습니다.";
        }
        catch (Exception ex)
        {
            ShowError("공명자 정보를 수정하지 못했습니다.", ex);
        }
    }

    public async Task DeactivateResonatorAsync()
    {
        if (SelectedResonator is null || !SelectedResonator.IsManual)
        {
            MessageBox.Show("비활성화할 수 있는 수동 등록 공명자를 선택해 주세요.", "선택 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(
            $"'{SelectedResonator.Name}' 항목을 목록에서 비활성화할까요?\n데이터베이스에서는 삭제되지 않습니다.",
            "공명자 비활성화",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            await _repository.DeactivateAsync(SelectedResonator.Id);
            ClearEditor();
            await LoadAsync();
            StatusMessage = "공명자를 비활성화했습니다. 데이터는 보존됩니다.";
        }
        catch (Exception ex)
        {
            ShowError("공명자를 비활성화하지 못했습니다.", ex);
        }
    }

    public void ClearEditor()
    {
        SelectedResonator = null;
        NewResonatorName = "";
        NewElement = "";
        NewWeaponType = "";
    }

    private bool ValidateInput()
    {
        if (!string.IsNullOrWhiteSpace(NewResonatorName))
            return true;

        MessageBox.Show("공명자 이름을 입력해 주세요.", "입력 확인",
            MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private static void ShowError(string message, Exception exception)
    {
        MessageBox.Show($"{message}\n{exception.Message}", "저장 오류",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged(string? propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
