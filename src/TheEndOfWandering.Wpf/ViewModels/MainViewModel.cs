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
    private readonly BuildRepository _buildRepository;
    private string _newResonatorName = "";
    private string _newElement = "";
    private string _newWeaponType = "";
    private string _statusMessage = "로컬 데이터베이스에 연결되었습니다.";
    private string _buildGameVersion = "";
    private string _buildLevel = "";
    private string _buildAscension = "";
    private string _buildResonanceChain = "";
    private string _buildNote = "";
    private ResonatorItem? _selectedResonator;
    private BuildRecord? _selectedBuild;
    private IReadOnlyList<BuildStatInput> _selectedBuildStats = Array.Empty<BuildStatInput>();

    public ObservableCollection<ResonatorItem> Resonators { get; } = new();
    public ObservableCollection<BuildStatInput> BuildStats { get; } = new();
    public ObservableCollection<BuildRecord> BuildHistory { get; } = new();
    public IReadOnlyList<BuildStatInput> SelectedBuildStats { get => _selectedBuildStats; private set { _selectedBuildStats = value; OnPropertyChanged(); } }
    public BuildRecord? SelectedBuild { get => _selectedBuild; set { if (SetField(ref _selectedBuild, value)) { OnPropertyChanged(nameof(CanConfirmSelectedBuild)); SelectedBuildStats = Array.Empty<BuildStatInput>(); if (value is not null) _ = LoadSelectedBuildStatsAsync(value); } } }

    public string NewResonatorName { get => _newResonatorName; set => SetField(ref _newResonatorName, value); }
    public string NewElement { get => _newElement; set => SetField(ref _newElement, value); }
    public string NewWeaponType { get => _newWeaponType; set => SetField(ref _newWeaponType, value); }
    public string StatusMessage { get => _statusMessage; private set => SetField(ref _statusMessage, value); }
    public string BuildGameVersion { get => _buildGameVersion; set => SetField(ref _buildGameVersion, value); }
    public string BuildLevel { get => _buildLevel; set => SetField(ref _buildLevel, value); }
    public string BuildAscension { get => _buildAscension; set => SetField(ref _buildAscension, value); }
    public string BuildResonanceChain { get => _buildResonanceChain; set => SetField(ref _buildResonanceChain, value); }
    public string BuildNote { get => _buildNote; set => SetField(ref _buildNote, value); }

    public ResonatorItem? SelectedResonator
    {
        get => _selectedResonator;
        set
        {
            if (!SetField(ref _selectedResonator, value)) return;
            if (value is not null)
            {
                NewResonatorName = value.Name;
                NewElement = value.ElementKey ?? "";
                NewWeaponType = value.WeaponTypeKey ?? "";
                _ = LoadBuildHistoryAsync();
            }
            else { BuildHistory.Clear(); SelectedBuild = null; }
            OnPropertyChanged(nameof(IsResonatorSelected));
            OnPropertyChanged(nameof(CanCreateBuild));
        }
    }

    public bool IsResonatorSelected => SelectedResonator is { IsManual: true };
    public bool CanCreateBuild => SelectedResonator is not null;
    public bool CanConfirmSelectedBuild => SelectedBuild is { Status: "Draft" or "NeedsReview" };
    public int ResonatorCount => Resonators.Count;
    public int BuildHistoryCount => BuildHistory.Count;

    public MainViewModel(ResonatorRepository repository, BuildRepository buildRepository)
    {
        _repository = repository;
        _buildRepository = buildRepository;
        Resonators.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ResonatorCount));
        BuildHistory.CollectionChanged += (_, _) => OnPropertyChanged(nameof(BuildHistoryCount));
        BuildStats.Add(new BuildStatInput { StatKey = "ATK" });
        BuildStats.Add(new BuildStatInput { StatKey = "HP" });
        BuildStats.Add(new BuildStatInput { StatKey = "CRIT_RATE", Unit = "%" });
        BuildStats.Add(new BuildStatInput { StatKey = "CRIT_DMG", Unit = "%" });
    }

    public async Task LoadAsync(long? selectId = null)
    {
        try
        {
            var items = await _repository.GetAllAsync();
            Resonators.Clear();
            foreach (var item in items) Resonators.Add(item);
            SelectedResonator = selectId.HasValue ? Resonators.FirstOrDefault(x => x.Id == selectId.Value) : null;
            StatusMessage = $"로컬 데이터베이스 연결됨 · {Resonators.Count}명의 공명자";
        }
        catch (Exception ex) { StatusMessage = $"데이터를 불러오지 못했습니다: {ex.Message}"; }
    }

    public async Task AddResonatorAsync()
    {
        if (!ValidateInput()) return;
        try
        {
            await _repository.AddManualAsync(NewResonatorName, NewElement, NewWeaponType);
            ClearEditor();
            await LoadAsync();
            StatusMessage = "공명자를 추가했습니다.";
        }
        catch (Exception ex) { ShowError("공명자를 저장하지 못했습니다.", ex); }
    }

    public async Task UpdateResonatorAsync()
    {
        if (SelectedResonator is null || !SelectedResonator.IsManual)
        {
            MessageBox.Show("수정할 수 있는 수동 등록 공명자를 선택해 주세요.", "선택 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!ValidateInput()) return;
        try
        {
            var id = SelectedResonator.Id;
            await _repository.UpdateManualAsync(id, NewResonatorName, NewElement, NewWeaponType);
            await LoadAsync(id);
            StatusMessage = "공명자 정보를 수정했습니다.";
        }
        catch (Exception ex) { ShowError("공명자 정보를 수정하지 못했습니다.", ex); }
    }

    public async Task DeactivateResonatorAsync()
    {
        if (SelectedResonator is null || !SelectedResonator.IsManual)
        {
            MessageBox.Show("비활성화할 수 있는 수동 등록 공명자를 선택해 주세요.", "선택 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var result = MessageBox.Show($"'{SelectedResonator.Name}' 항목을 목록에서 비활성화할까요?\n데이터베이스에서는 삭제되지 않습니다.",
            "공명자 비활성화", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;
        try
        {
            await _repository.DeactivateAsync(SelectedResonator.Id);
            ClearEditor();
            await LoadAsync();
            StatusMessage = "공명자를 비활성화했습니다. 데이터는 보존됩니다.";
        }
        catch (Exception ex) { ShowError("공명자를 비활성화하지 못했습니다.", ex); }
    }

    public void AddBuildStat() => BuildStats.Add(new BuildStatInput());

    public async Task CreateBuildAsync()
    {
        if (SelectedResonator is null)
        {
            MessageBox.Show("먼저 공명자를 선택해 주세요.", "선택 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryParseOptionalInt(BuildLevel, 1, out var level) ||
            !TryParseOptionalInt(BuildAscension, 0, out var ascension) ||
            !TryParseOptionalInt(BuildResonanceChain, 0, out var chain))
        {
            MessageBox.Show("레벨은 1 이상의 정수, 돌파와 공명 체인은 0 이상의 정수로 입력해 주세요.", "입력 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var stats = BuildStats.Select(x => new BuildStatInput
            {
                StatKey = x.StatKey,
                NumericValue = x.NumericValue,
                RawValue = x.RawValue,
                Unit = x.Unit
            }).ToList();

            var id = await _buildRepository.CreateDraftAsync(
                SelectedResonator.Id, gameVersion: BuildGameVersion, level: level,
                ascension: ascension, resonanceChain: chain, userNote: BuildNote, stats: stats);
            await LoadBuildHistoryAsync();
            StatusMessage = $"임시 빌드와 스탯을 저장했습니다. (#{id})";
        }
        catch (Exception ex) { ShowError("빌드를 저장하지 못했습니다.", ex); }
    }

    public async Task LoadBuildHistoryAsync()
    {
        if (SelectedResonator is null) return;
        try
        {
            var resonatorId = SelectedResonator.Id;
            var items = await _buildRepository.GetHistoryAsync(resonatorId);
            if (SelectedResonator?.Id != resonatorId) return;
            BuildHistory.Clear();
            foreach (var item in items) BuildHistory.Add(item);
            SelectedBuild = null;
            SelectedBuildStats = Array.Empty<BuildStatInput>();
        }
        catch (Exception ex) { ShowError("빌드 기록을 불러오지 못했습니다.", ex); }
    }

    private async Task LoadSelectedBuildStatsAsync(BuildRecord selected)
    {
        try
        {
            var stats = await _buildRepository.GetStatsAsync(selected.Id);
            if (SelectedBuild?.Id == selected.Id) SelectedBuildStats = stats;
        }
        catch (Exception ex) { ShowError("빌드 스탯을 불러오지 못했습니다.", ex); }
    }

    public async Task ConfirmSelectedBuildAsync()
    {
        if (SelectedBuild is null) return;
        if (SelectedBuild.Status is not ("Draft" or "NeedsReview"))
        {
            MessageBox.Show("임시 또는 검토 대기 상태의 빌드만 확정할 수 있습니다.", "확정 불가", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var selectedId = SelectedBuild.Id;
        try
        {
            await _buildRepository.ConfirmDraftAsync(selectedId);
            await LoadBuildHistoryAsync();
            StatusMessage = $"빌드 #{selectedId}을(를) 확정하고 현재 빌드로 지정했습니다.";
        }
        catch (Exception ex) { ShowError("빌드를 확정하지 못했습니다.", ex); }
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
        if (!string.IsNullOrWhiteSpace(NewResonatorName)) return true;
        MessageBox.Show("공명자 이름을 입력해 주세요.", "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private static bool TryParseOptionalInt(string value, int minimum, out int? result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = null; return true; }
        if (int.TryParse(value, out var parsed) && parsed >= minimum) { result = parsed; return true; }
        result = null;
        return false;
    }

    private static void ShowError(string message, Exception exception) =>
        MessageBox.Show($"{message}\n{exception.Message}", "저장 오류", MessageBoxButton.OK, MessageBoxImage.Error);

    public event PropertyChangedEventHandler? PropertyChanged;
    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
    private void OnPropertyChanged(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
