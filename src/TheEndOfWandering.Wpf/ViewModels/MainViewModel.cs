using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Wpf.ViewModels;

public sealed record ScanScreenOption(string DisplayName, ScanScreenType Value);

public sealed class EchoScanFieldOption
{
    public long Id { get; init; }
    public string DisplayText { get; init; } = "";
    public string StatKey { get; init; } = "";
    public bool IsSelected { get; set; }
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ResonatorUseCases _resonatorUseCases;
    private readonly BuildUseCases _buildUseCases;
    private readonly EchoUseCases _echoUseCases;
    private readonly EchoLibraryUseCases _echoLibraryUseCases;
    private string _newResonatorName = "";
    private string _newElement = "";
    private string _newWeaponType = "";
    private string _statusMessage = "로컬 데이터베이스에 연결되었습니다.";
    private string _buildGameVersion = "";
    private string _buildLevel = "";
    private string _buildAscension = "";
    private string _buildResonanceChain = "";
    private string _buildNote = "";
    private string _selectedBuildGameVersion = "";
    private string _selectedBuildLevel = "";
    private string _selectedBuildAscension = "";
    private string _selectedBuildResonanceChain = "";
    private string _selectedBuildNote = "";
    private ResonatorItem? _selectedResonator;
    private BuildRecord? _selectedBuild;
    private IReadOnlyList<EchoSlotRecord> _selectedBuildEchoes = Array.Empty<EchoSlotRecord>();
    private string _reviewComparisonMessage = "가져온 빌드를 선택하면 최근 확정 빌드와 스탯을 비교합니다.";
    private string _selectedBuildHistoryStatus = "전체";
    private BuildRecord? _comparisonBuild;
    private int _selectedEchoSlotIndex = 1;
    private string _echoName = "";
    private string _echoCost = "";
    private string _echoSetKey = "";
    private string _echoLevel = "";
    private string _echoMainStatKey = "";
    private string _echoMainStatValue = "";
    private string _echoMainStatRawValue = "";
    private string _echoMainStatUnit = "";
    private EchoLibraryRecord? _selectedLibraryEcho;
    private string _echoLibrarySearchText = "";
    private string _selectedEchoLibraryCost = "전체";
    private string _selectedEchoLibrarySet = "전체";
    private string _selectedEchoLibrarySort = "최근 저장순";
    private string _echoLibraryWeightsText = "";
    private string _echoLibraryScoreMessage = "사용자 지정 가중치를 입력하면 에코를 점수순으로 정렬합니다.";
    private IReadOnlyDictionary<long, double> _echoLibraryScores = new Dictionary<long, double>();
    private string _echoOptimizationEchoCount = "5";
    private string _echoOptimizationMaximumCost = "12";
    private string _echoOptimizationRequiredSetKey = "";
    private string _echoOptimizationMinimumSetPieces = "2";
    private string _echoBuildOptimizationMessage = "현재 보관함과 사용자 지정 가중치로 에코 조합을 계산합니다.";
    private long _echoBuildOptimizationVersion;
    private readonly ScanUseCases _scanUseCases;
    private readonly AutoAssistScanUseCases _autoAssistUseCases;
    private readonly ScanReviewUseCases _scanReviewUseCases;
    private readonly EchoScanImportUseCases _echoScanImportUseCases;
    private EchoScanFieldOption? _selectedEchoMainScanField;
    private string _echoScanName = "";
    private string _echoScanCost = "";
    private string _echoScanSetKey = "";
    private string _echoScanLevel = "";
    private ScanSessionRecord? _selectedScanSession;
    private ScanFieldRecord? _selectedScanReviewField;
    private string _scanCorrectionValue = "";
    private ScanScreenType _selectedScanScreenType = ScanScreenType.ResonatorDetails;
    private string _scanResultMessage = "게임을 실행하고 공명자 속성 상세 화면을 연 뒤 캡처를 시작하세요.";
    private bool _isScanning;
    private CancellationTokenSource? _autoAssistCancellation;
    private bool _isAutoAssistRunning;
    private string _autoAssistMessage = "자동 보조는 화면 변화를 감지해 안정된 화면만 한 번 인식합니다.";
    private bool _isLoadingScanHistory;
    private long _scanHistoryLoadVersion;
    private long _scanReviewFieldsLoadVersion;
    private bool _isUpdatingBuildComparisonSelection;
    private long _echoLibraryLoadVersion;
    private long _echoLibraryScoreLoadVersion;
    private long _buildHistoryLoadVersion;
    private long _buildComparisonLoadVersion;
    private long _selectedBuildStatsLoadVersion;
    private long _selectedBuildEchoesLoadVersion;
    private long _resonatorLoadVersion;
    private long _resonatorSelectionVersion;
    private bool _isLoadingResonators;

    public ObservableCollection<ResonatorItem> Resonators { get; } = new();
    public ObservableCollection<ScanFieldResult> ScanFields { get; } = new();
    public ObservableCollection<ScanSessionRecord> ScanSessions { get; } = new();
    public ObservableCollection<ScanFieldRecord> ScanReviewFields { get; } = new();
    public ObservableCollection<EchoScanFieldOption> EchoScanImportFields { get; } = new();
    public EchoScanFieldOption? SelectedEchoMainScanField
    {
        get => _selectedEchoMainScanField;
        set
        {
            if (SetField(ref _selectedEchoMainScanField, value))
                OnPropertyChanged(nameof(CanImportEchoScan));
        }
    }
    public string EchoScanName { get => _echoScanName; set => SetField(ref _echoScanName, value); }
    public string EchoScanCost { get => _echoScanCost; set => SetField(ref _echoScanCost, value); }
    public string EchoScanSetKey { get => _echoScanSetKey; set => SetField(ref _echoScanSetKey, value); }
    public string EchoScanLevel { get => _echoScanLevel; set => SetField(ref _echoScanLevel, value); }
    public bool CanImportEchoScan =>
        SelectedScanSession is not null &&
        SelectedEchoMainScanField is not null &&
        EchoScanImportFields.Any(x => x.Id == SelectedEchoMainScanField.Id);
    public ScanSessionRecord? SelectedScanSession
    {
        get => _selectedScanSession;
        set
        {
            if (!SetField(ref _selectedScanSession, value)) return;
            _scanReviewFieldsLoadVersion++;
            if (!_isLoadingScanHistory)
                _scanHistoryLoadVersion++;
            OnPropertyChanged(nameof(CanApplyScanResults));
            if (value is not null && !_isLoadingScanHistory) _ = LoadScanReviewFieldsSafelyAsync(value.Id);
            else
            {
                ScanReviewFields.Clear();
                EchoScanImportFields.Clear();
                SelectedEchoMainScanField = null;
            }
        }
    }
    public ScanFieldRecord? SelectedScanReviewField
    {
        get => _selectedScanReviewField;
        set { if (SetField(ref _selectedScanReviewField, value)) { ScanCorrectionValue = value?.ParsedValue?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? ""; OnPropertyChanged(nameof(CanReviewScanField)); } }
    }
    public string ScanCorrectionValue { get => _scanCorrectionValue; set => SetField(ref _scanCorrectionValue, value); }
    public bool CanReviewScanField => SelectedScanReviewField?.ReviewStatus == "Pending";
    public ObservableCollection<ScanScreenOption> ScanScreenOptions { get; } = new()
    {
        new("공명자 속성 상세", ScanScreenType.ResonatorDetails),
        new("에코 상세", ScanScreenType.EchoDetails),
        new("에코 장착 화면", ScanScreenType.EchoLoadout)
    };
    public ObservableCollection<BuildStatInput> BuildStats { get; } = new();
    public ObservableCollection<BuildRecord> BuildHistory { get; } = new();
    public ICollectionView BuildHistoryView { get; }
    public ObservableCollection<string> BuildHistoryStatusOptions { get; } = new() { "전체", "Draft", "NeedsReview", "Confirmed" };
    public string SelectedBuildHistoryStatus
    {
        get => _selectedBuildHistoryStatus;
        set
        {
            if (SetField(ref _selectedBuildHistoryStatus, value))
                BuildHistoryView.Refresh();
        }
    }
    public ObservableCollection<int> EchoSlotOptions { get; } = new() { 1, 2, 3, 4, 5 };
    public ObservableCollection<EchoStatInput> EchoSubStats { get; } = new();
    public ObservableCollection<EchoLibraryRecord> EchoLibrary { get; } = new();
    public ObservableCollection<EchoLibraryScore> EchoBuildOptimizationResults { get; } = new();
    public ICollectionView EchoLibraryView { get; }
    public ObservableCollection<string> EchoLibraryCostOptions { get; } = new() { "전체", "0", "1", "2", "3", "4" };
    public ObservableCollection<string> EchoLibrarySetOptions { get; } = new() { "전체" };
    public ObservableCollection<string> EchoLibrarySortOptions { get; } = new() { "최근 저장순", "이름순", "코스트 높은순", "코스트 낮은순", "가중 점수순" };
    public string EchoLibrarySearchText { get => _echoLibrarySearchText; set { if (SetField(ref _echoLibrarySearchText, value)) EchoLibraryView.Refresh(); } }
    public string SelectedEchoLibraryCost { get => _selectedEchoLibraryCost; set { if (SetField(ref _selectedEchoLibraryCost, value)) EchoLibraryView.Refresh(); } }
    public string SelectedEchoLibrarySet { get => _selectedEchoLibrarySet; set { if (SetField(ref _selectedEchoLibrarySet, value)) EchoLibraryView.Refresh(); } }
    public string SelectedEchoLibrarySort
    {
        get => _selectedEchoLibrarySort;
        set
        {
            if (!SetField(ref _selectedEchoLibrarySort, value)) return;
            if (value != "가중 점수순")
                _echoLibraryScoreLoadVersion++;
            ApplyEchoLibrarySort();
        }
    }
    public string EchoLibraryWeightsText
    {
        get => _echoLibraryWeightsText;
        set { if (SetField(ref _echoLibraryWeightsText, value)) InvalidateEchoBuildOptimization(); }
    }
    public string EchoLibraryScoreMessage { get => _echoLibraryScoreMessage; private set => SetField(ref _echoLibraryScoreMessage, value); }
    public string EchoOptimizationEchoCount
    {
        get => _echoOptimizationEchoCount;
        set { if (SetField(ref _echoOptimizationEchoCount, value)) InvalidateEchoBuildOptimization(); }
    }
    public string EchoOptimizationMaximumCost
    {
        get => _echoOptimizationMaximumCost;
        set { if (SetField(ref _echoOptimizationMaximumCost, value)) InvalidateEchoBuildOptimization(); }
    }
    public string EchoOptimizationRequiredSetKey
    {
        get => _echoOptimizationRequiredSetKey;
        set { if (SetField(ref _echoOptimizationRequiredSetKey, value)) InvalidateEchoBuildOptimization(); }
    }
    public string EchoOptimizationMinimumSetPieces
    {
        get => _echoOptimizationMinimumSetPieces;
        set { if (SetField(ref _echoOptimizationMinimumSetPieces, value)) InvalidateEchoBuildOptimization(); }
    }
    public string EchoBuildOptimizationMessage
    {
        get => _echoBuildOptimizationMessage;
        private set => SetField(ref _echoBuildOptimizationMessage, value);
    }
    public bool CanApplyEchoBuildOptimization =>
        EchoBuildOptimizationResults.Count > 0 && CanEditSelectedBuild;
    public ScanScreenType SelectedScanScreenType
    {
        get => _selectedScanScreenType;
        set
        {
            if (SetField(ref _selectedScanScreenType, value))
                OnPropertyChanged(nameof(CanApplyScanResults));
        }
    }
    public string ScanResultMessage { get => _scanResultMessage; private set => SetField(ref _scanResultMessage, value); }
    public bool IsScanning { get => _isScanning; private set { if (SetField(ref _isScanning, value)) OnPropertyChanged(nameof(CanApplyScanResults)); } }
    public bool IsAutoAssistRunning
    {
        get => _isAutoAssistRunning;
        private set
        {
            if (SetField(ref _isAutoAssistRunning, value))
                OnPropertyChanged(nameof(AutoAssistButtonText));
        }
    }
    public string AutoAssistButtonText => IsAutoAssistRunning ? "자동 보조 감지 중지" : "자동 보조 감지 시작";
    public string AutoAssistMessage { get => _autoAssistMessage; private set => SetField(ref _autoAssistMessage, value); }
    public bool CanApplyScanResults => !IsScanning &&
        SelectedResonator is not null &&
        SelectedScanSession?.TargetResonatorId == SelectedResonator.Id &&
        SelectedScanScreenType == ScanScreenType.ResonatorDetails &&
        ScanReviewFields.Any(x => x.EntityType == "Resonator" &&
            !string.IsNullOrWhiteSpace(x.EntityKey) &&
            x.ParsedValue is not null &&
            x.ReviewStatus is "Accepted" or "Corrected");
    public EchoLibraryRecord? SelectedLibraryEcho
    {
        get => _selectedLibraryEcho;
        set
        {
            if (!SetField(ref _selectedLibraryEcho, value)) return;
            if (value is null) ClearEchoEditor();
            else LoadLibraryEchoIntoEditor(value);
        }
    }
    public ObservableCollection<BuildStatComparison> BuildStatComparisons { get; } = new();
    public ObservableCollection<BuildMetadataComparison> BuildMetadataComparisons { get; } = new();
    public ObservableCollection<TheEndOfWandering.Domain.Models.BuildEchoComparison> BuildEchoComparisons { get; } = new();
    public string ReviewComparisonMessage { get => _reviewComparisonMessage; private set => SetField(ref _reviewComparisonMessage, value); }
    public IReadOnlyList<EchoSlotRecord> SelectedBuildEchoes { get => _selectedBuildEchoes; private set { _selectedBuildEchoes = value; OnPropertyChanged(nameof(SelectedBuildEchoes)); } }
    public ObservableCollection<BuildStatInput> SelectedBuildStats { get; } = new();
    public BuildRecord? ComparisonBuild
    {
        get => _comparisonBuild;
        set
        {
            if (SetField(ref _comparisonBuild, value) &&
                SelectedBuild is not null &&
                !_isUpdatingBuildComparisonSelection)
                _ = LoadBuildComparisonAsync(SelectedBuild, value);
        }
    }

    public BuildRecord? SelectedBuild
    {
        get => _selectedBuild;
        set
        {
            if (!SetField(ref _selectedBuild, value)) return;
            _selectedBuildStatsLoadVersion++;
            _selectedBuildEchoesLoadVersion++;
            OnPropertyChanged(nameof(CanConfirmSelectedBuild));
            OnPropertyChanged(nameof(CanCloneSelectedBuild));
            OnPropertyChanged(nameof(CanEditSelectedBuild));
            OnPropertyChanged(nameof(CanApplyEchoBuildOptimization));
            OnPropertyChanged(nameof(SelectedBuildReviewMessage));
            SelectedBuildGameVersion = value?.GameVersion ?? "";
            SelectedBuildLevel = value?.Level?.ToString() ?? "";
            SelectedBuildAscension = value?.Ascension?.ToString() ?? "";
            SelectedBuildResonanceChain = value?.ResonanceChain?.ToString() ?? "";
            SelectedBuildNote = value?.UserNote ?? "";
            SelectedBuildStats.Clear();
            SelectedBuildEchoes = Array.Empty<EchoSlotRecord>();
            BuildStatComparisons.Clear();
            BuildMetadataComparisons.Clear();
            BuildEchoComparisons.Clear();
            ReviewComparisonMessage = "비교할 다른 빌드를 선택하면 스탯과 에코 구성을 비교합니다.";
            _isUpdatingBuildComparisonSelection = true;
            try
            {
                ComparisonBuild = value is null ? null : BuildHistory
                    .Where(x => x.Id != value.Id)
                    .OrderByDescending(x => x.CapturedAt)
                    .ThenByDescending(x => x.Id)
                    .FirstOrDefault();
            }
            finally
            {
                _isUpdatingBuildComparisonSelection = false;
            }

            if (value is not null)
            {
                _ = LoadBuildComparisonAsync(value, ComparisonBuild);
            }
            else ClearEchoEditor();
        }
    }

    public string NewResonatorName { get => _newResonatorName; set => SetField(ref _newResonatorName, value); }
    public string NewElement { get => _newElement; set => SetField(ref _newElement, value); }
    public string NewWeaponType { get => _newWeaponType; set => SetField(ref _newWeaponType, value); }
    public string StatusMessage { get => _statusMessage; private set => SetField(ref _statusMessage, value); }
    public string BuildGameVersion { get => _buildGameVersion; set => SetField(ref _buildGameVersion, value); }
    public string BuildLevel { get => _buildLevel; set => SetField(ref _buildLevel, value); }
    public string BuildAscension { get => _buildAscension; set => SetField(ref _buildAscension, value); }
    public string BuildResonanceChain { get => _buildResonanceChain; set => SetField(ref _buildResonanceChain, value); }
    public string BuildNote { get => _buildNote; set => SetField(ref _buildNote, value); }
    public string SelectedBuildGameVersion { get => _selectedBuildGameVersion; set => SetField(ref _selectedBuildGameVersion, value); }
    public string SelectedBuildLevel { get => _selectedBuildLevel; set => SetField(ref _selectedBuildLevel, value); }
    public string SelectedBuildAscension { get => _selectedBuildAscension; set => SetField(ref _selectedBuildAscension, value); }
    public string SelectedBuildResonanceChain { get => _selectedBuildResonanceChain; set => SetField(ref _selectedBuildResonanceChain, value); }
    public string SelectedBuildNote { get => _selectedBuildNote; set => SetField(ref _selectedBuildNote, value); }
    public int SelectedEchoSlotIndex
    {
        get => _selectedEchoSlotIndex;
        set { if (SetField(ref _selectedEchoSlotIndex, value)) LoadEchoEditor(); }
    }
    public string EchoName { get => _echoName; set => SetField(ref _echoName, value); }
    public string EchoCost { get => _echoCost; set => SetField(ref _echoCost, value); }
    public string EchoSetKey { get => _echoSetKey; set => SetField(ref _echoSetKey, value); }
    public string EchoLevel { get => _echoLevel; set => SetField(ref _echoLevel, value); }
    public string EchoMainStatKey { get => _echoMainStatKey; set => SetField(ref _echoMainStatKey, value); }
    public string EchoMainStatValue { get => _echoMainStatValue; set => SetField(ref _echoMainStatValue, value); }
    public string EchoMainStatRawValue { get => _echoMainStatRawValue; set => SetField(ref _echoMainStatRawValue, value); }
    public string EchoMainStatUnit { get => _echoMainStatUnit; set => SetField(ref _echoMainStatUnit, value); }

    public ResonatorItem? SelectedResonator
    {
        get => _selectedResonator;
        set
        {
            if (!SetField(ref _selectedResonator, value)) return;
            if (!_isLoadingResonators)
                _resonatorSelectionVersion++;
            if (value is not null)
            {
                NewResonatorName = value.Name;
                NewElement = value.ElementDisplayName == "미지정" ? "" : value.ElementDisplayName;
                NewWeaponType = value.WeaponTypeKey ?? "";
                _ = LoadBuildHistoryAsync();
            }
            else { BuildHistory.Clear(); SelectedBuild = null; }
            OnPropertyChanged(nameof(IsResonatorSelected));
            OnPropertyChanged(nameof(CanCreateBuild));
            OnPropertyChanged(nameof(CanApplyScanResults));
        }
    }

    public bool IsResonatorSelected => SelectedResonator is { IsManual: true };
    public bool CanCreateBuild => SelectedResonator is not null;
    public bool CanConfirmSelectedBuild => SelectedBuild is { Status: "Draft" or "NeedsReview" };
    public bool CanCloneSelectedBuild => SelectedBuild is not null and not { Status: "Rejected" };
    public string SelectedBuildReviewMessage => SelectedBuild?.Status switch
    {
        "NeedsReview" => "이 기록은 기존 WinForms에서 가져온 데이터입니다. 스탯을 확인한 뒤 확정해 주세요. 확정 전까지 현재 빌드로 적용되지 않습니다.",
        "Draft" => "임시 빌드입니다. 내용을 확인한 뒤 확정하면 현재 빌드로 지정됩니다.",
        "Confirmed" => "확정된 빌드입니다. 저장된 스냅샷은 수정할 수 없습니다.",
        _ => "빌드 기록을 선택하면 상세 정보와 검토 안내가 표시됩니다."
    };
    public bool CanEditSelectedBuild => CanConfirmSelectedBuild;
    public int ResonatorCount => Resonators.Count;
    public int BuildHistoryCount => BuildHistory.Count;
    public int ScanSessionCount => ScanSessions.Count;
    public string RecentScanCaption => ScanSessions.FirstOrDefault() is { } session
        ? $"마지막 {session.StartedAt:MM-dd HH:mm} · 최근 50건 기준"
        : "아직 스캔 기록이 없습니다";

    public MainViewModel(ResonatorUseCases resonatorUseCases, BuildUseCases buildUseCases, EchoUseCases echoUseCases, EchoLibraryUseCases echoLibraryUseCases, ScanUseCases scanUseCases, AutoAssistScanUseCases autoAssistUseCases, ScanReviewUseCases scanReviewUseCases, EchoScanImportUseCases echoScanImportUseCases)
    {
        _resonatorUseCases = resonatorUseCases;
        _buildUseCases = buildUseCases;
        _echoUseCases = echoUseCases;
        _echoLibraryUseCases = echoLibraryUseCases;
        _scanUseCases = scanUseCases;
        _autoAssistUseCases = autoAssistUseCases;
        _scanReviewUseCases = scanReviewUseCases;
        _echoScanImportUseCases = echoScanImportUseCases;
        Resonators.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ResonatorCount));
        BuildHistory.CollectionChanged += (_, _) => OnPropertyChanged(nameof(BuildHistoryCount));
        ScanSessions.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ScanSessionCount));
            OnPropertyChanged(nameof(RecentScanCaption));
        };
        BuildHistoryView = CollectionViewSource.GetDefaultView(BuildHistory);
        BuildHistoryView.Filter = FilterBuildHistory;
        EchoLibraryView = CollectionViewSource.GetDefaultView(EchoLibrary);
        EchoLibraryView.Filter = FilterEchoLibrary;
        EchoLibrary.CollectionChanged += (_, _) => EchoLibraryView.Refresh();
        ApplyEchoLibrarySort();
        BuildHistoryView.SortDescriptions.Add(new SortDescription(nameof(BuildRecord.CapturedAt), ListSortDirection.Descending));
        BuildStats.Add(new BuildStatInput { StatKey = "ATK" });
        BuildStats.Add(new BuildStatInput { StatKey = "HP" });
        BuildStats.Add(new BuildStatInput { StatKey = "CRIT_RATE", Unit = "%" });
        BuildStats.Add(new BuildStatInput { StatKey = "CRIT_DMG", Unit = "%" });
    }

    public async Task ScanGameWindowAsync()
    {
        if (IsScanning || IsAutoAssistRunning)
            return;

        var scanScreenType = SelectedScanScreenType;
        var targetResonatorId = SelectedResonator?.Id;
        var initialScanSessionId = SelectedScanSession?.Id;
        IsScanning = true;
        ScanFields.Clear();
        ScanResultMessage = "게임 창을 캡처하고 텍스트를 인식하고 있습니다.";
        try
        {
            var result = await _scanUseCases.ScanGameWindowAsync(scanScreenType, CancellationToken.None);
            var sessionId = await _scanReviewUseCases.SaveAsync(targetResonatorId, scanScreenType, result);
            var currentScanSessionId = SelectedScanSession?.Id;
            var selectionContextUnchanged = SelectedResonator?.Id == targetResonatorId &&
                currentScanSessionId == initialScanSessionId;
            if (selectionContextUnchanged)
                await LoadScanHistoryAsync(sessionId);
            else if (currentScanSessionId is not null)
                await LoadScanHistoryAsync(currentScanSessionId);
            foreach (var field in result.Fields)
                ScanFields.Add(field);

            ScanResultMessage = result.Success
                ? $"인식 완료 · 세션 #{sessionId} · {ScanFields.Count}개 후보 · 매핑된 스탯 {ScanFields.Count(x => x.StatKey is not null)}개"
                : result.FailureReason ?? "인식된 스탯이 없습니다.";
            OnPropertyChanged(nameof(CanApplyScanResults));
            StatusMessage = ScanResultMessage;
        }
        catch (Exception ex)
        {
            ScanResultMessage = $"스캔에 실패했습니다: {ex.Message}";
            StatusMessage = ScanResultMessage;
        }
        finally
        {
            IsScanning = false;
            OnPropertyChanged(nameof(CanApplyScanResults));
        }
    }


    public async Task ToggleAutoAssistAsync()
    {
        if (IsAutoAssistRunning)
        {
            StopAutoAssist();
            return;
        }
        if (IsScanning)
            return;

        var cancellation = new CancellationTokenSource();
        _autoAssistCancellation = cancellation;
        IsAutoAssistRunning = true;
        AutoAssistMessage = "자동 보조 감지를 시작했습니다. 게임 창이 맨 앞에 있을 때 화면 변화와 안정화를 확인합니다.";
        try
        {
            await RunAutoAssistAsync(cancellation.Token);
        }
        finally
        {
            IsAutoAssistRunning = false;
            if (cancellation.IsCancellationRequested)
                AutoAssistMessage = "자동 보조 감지를 중지했습니다.";
            if (ReferenceEquals(_autoAssistCancellation, cancellation))
                _autoAssistCancellation = null;
            cancellation.Dispose();
        }
    }

    public void StopAutoAssist() => _autoAssistCancellation?.Cancel();

    private async Task RunAutoAssistAsync(CancellationToken cancellationToken)
    {
        var session = new AutoAssistScanSession();
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var scanScreenType = SelectedScanScreenType;
                var poll = await _autoAssistUseCases.PollAsync(session, scanScreenType, cancellationToken);
                AutoAssistMessage = poll.Message;

                if (poll.Scan is { } scan)
                {
                    var targetResonatorId = SelectedResonator?.Id;
                    var sessionId = await _scanReviewUseCases.SaveAsync(targetResonatorId, scanScreenType, scan);
                    await LoadScanHistoryAsync(sessionId);
                    ScanFields.Clear();
                    foreach (var field in scan.Fields)
                        ScanFields.Add(field);
                    ScanResultMessage = $"{poll.Message} · 세션 #{sessionId}";
                    OnPropertyChanged(nameof(CanApplyScanResults));
                }

                await Task.Delay(900, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            AutoAssistMessage = $"자동 보조 감지가 중단되었습니다: {ex.Message}";
        }
    }


    public async Task LoadScanHistoryAsync(long? selectSessionId = null)
    {
        var loadVersion = ++_scanHistoryLoadVersion;
        IReadOnlyList<ScanSessionRecord> sessions;
        try
        {
            sessions = await _scanReviewUseCases.GetRecentAsync();
        }
        catch
        {
            if (loadVersion != _scanHistoryLoadVersion) return;
            throw;
        }

        if (loadVersion != _scanHistoryLoadVersion)
            return;

        ScanSessions.Clear();
        foreach (var session in sessions) ScanSessions.Add(session);

        _isLoadingScanHistory = true;
        try
        {
            SelectedScanSession = selectSessionId.HasValue
                ? ScanSessions.FirstOrDefault(x => x.Id == selectSessionId.Value)
                : ScanSessions.FirstOrDefault();
        }
        finally
        {
            _isLoadingScanHistory = false;
        }

        var selectedSessionId = SelectedScanSession?.Id;
        if (selectedSessionId is null) return;

        try
        {
            await LoadScanReviewFieldsAsync(selectedSessionId.Value);
        }
        catch
        {
            if (loadVersion != _scanHistoryLoadVersion || SelectedScanSession?.Id != selectedSessionId)
                return;
            throw;
        }
    }

    private async Task LoadScanReviewFieldsSafelyAsync(long sessionId)
    {
        var loadTask = LoadScanReviewFieldsAsync(sessionId);
        var loadVersion = _scanReviewFieldsLoadVersion;
        try
        {
            await loadTask;
        }
        catch (Exception ex)
        {
            if (loadVersion == _scanReviewFieldsLoadVersion && SelectedScanSession?.Id == sessionId)
                ShowError("스캔 검토 필드를 불러오지 못했습니다.", ex);
        }
    }

    private async Task LoadScanReviewFieldsAsync(long sessionId)
    {
        var loadVersion = ++_scanReviewFieldsLoadVersion;
        IReadOnlyList<ScanFieldRecord> fields;
        try
        {
            fields = await _scanReviewUseCases.GetFieldsAsync(sessionId);
        }
        catch
        {
            if (loadVersion != _scanReviewFieldsLoadVersion || SelectedScanSession?.Id != sessionId)
                return;
            throw;
        }

        if (loadVersion != _scanReviewFieldsLoadVersion || SelectedScanSession?.Id != sessionId) return;
        ScanReviewFields.Clear();
        foreach (var field in fields) ScanReviewFields.Add(field);
        SelectedScanReviewField = null;
        RefreshEchoScanImportFields();
        OnPropertyChanged(nameof(CanApplyScanResults));
    }

    private void RefreshEchoScanImportFields()
    {
        EchoScanImportFields.Clear();
        foreach (var field in ScanReviewFields.Where(x =>
            x.EntityType == "Echo" &&
            !string.IsNullOrWhiteSpace(x.EntityKey) &&
            x.ParsedValue is not null &&
            !double.IsNaN(x.ParsedValue.Value) &&
            !double.IsInfinity(x.ParsedValue.Value) &&
            x.ReviewStatus is "Accepted" or "Corrected"))
        {
            EchoScanImportFields.Add(new EchoScanFieldOption
            {
                Id = field.Id,
                StatKey = field.EntityKey!,
                DisplayText = $"{field.FieldKey} · {field.RawValue} → {field.ParsedValue} {field.Unit}".Trim()
            });
        }

        SelectedEchoMainScanField = EchoScanImportFields.FirstOrDefault();
        OnPropertyChanged(nameof(CanImportEchoScan));
    }

    public async Task ImportReviewedEchoScanAsync()
    {
        if (!CanImportEchoScan || SelectedScanSession is null || SelectedEchoMainScanField is null)
            return;
        if (string.IsNullOrWhiteSpace(EchoScanName))
        {
            MessageBox.Show("에코 이름을 입력해 주세요. OCR은 에코 이름이나 세트를 추측하지 않습니다.",
                "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryParseOptionalInt(EchoScanCost, 0, out var cost) || cost > 4 ||
            !TryParseOptionalInt(EchoScanLevel, 0, out var level))
        {
            MessageBox.Show("코스트는 0~4, 레벨은 0 이상의 정수로 입력해 주세요.",
                "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var sessionId = SelectedScanSession.Id;
        var selectedLibraryEchoId = SelectedLibraryEcho?.Id;
        var echoName = EchoScanName;
        var echoSetKey = EchoScanSetKey;
        try
        {
            var mainId = SelectedEchoMainScanField.Id;
            var subIds = EchoScanImportFields
                .Where(x => x.IsSelected && x.Id != mainId)
                .Select(x => x.Id)
                .ToArray();
            var id = await _echoScanImportUseCases.ImportReviewedAsync(
                sessionId, echoName, cost, echoSetKey, level, mainId, subIds);
            await LoadEchoLibraryAsync();
            if (SelectedScanSession?.Id != sessionId || SelectedLibraryEcho?.Id != selectedLibraryEchoId)
                return;
            SelectedLibraryEcho = EchoLibrary.FirstOrDefault(x => x.Id == id);
            StatusMessage = $"검토한 에코 OCR 결과를 보관함에 저장했습니다. (#{id})";
            ScanResultMessage = StatusMessage;
        }
        catch (Exception ex)
        {
            ShowError("검토한 에코 OCR 결과를 보관함에 저장하지 못했습니다.", ex);
        }
    }

    public async Task AcceptSelectedScanFieldAsync()
    {
        if (!CanReviewScanField || SelectedScanReviewField is null || SelectedScanSession is null) return;
        var fieldId = SelectedScanReviewField.Id;
        var sessionId = SelectedScanSession.Id;
        try
        {
            await _scanReviewUseCases.AcceptAsync(fieldId);
            if (SelectedScanSession?.Id != sessionId) return;
            await LoadScanHistoryAsync(sessionId);
        }
        catch (Exception ex) { ShowError("OCR 필드를 승인하지 못했습니다.", ex); }
    }

    public async Task CorrectSelectedScanFieldAsync()
    {
        if (!CanReviewScanField || SelectedScanReviewField is null || SelectedScanSession is null) return;
        var fieldId = SelectedScanReviewField.Id;
        var fieldKey = SelectedScanReviewField.FieldKey;
        var sessionId = SelectedScanSession.Id;
        var correctionValue = ScanCorrectionValue;
        try
        {
            await _scanReviewUseCases.CorrectAsync(fieldId, fieldKey, correctionValue);
            if (SelectedScanSession?.Id != sessionId) return;
            await LoadScanHistoryAsync(sessionId);
        }
        catch (Exception ex) { ShowError("OCR 필드를 수정하지 못했습니다.", ex); }
    }

    public async Task RejectSelectedScanFieldAsync()
    {
        if (!CanReviewScanField || SelectedScanReviewField is null || SelectedScanSession is null) return;
        var fieldId = SelectedScanReviewField.Id;
        var sessionId = SelectedScanSession.Id;
        try
        {
            await _scanReviewUseCases.RejectAsync(fieldId);
            if (SelectedScanSession?.Id != sessionId) return;
            await LoadScanHistoryAsync(sessionId);
        }
        catch (Exception ex) { ShowError("OCR 필드를 거부하지 못했습니다.", ex); }
    }

    public async Task ApplyScanResultsToDraftAsync()
    {
        if (!CanApplyScanResults || SelectedResonator is null)
            return;

        var resonatorId = SelectedResonator.Id;
        var stats = ScanReviewFields
            .Where(x => x.EntityType == "Resonator" &&
                !string.IsNullOrWhiteSpace(x.EntityKey) &&
                x.ParsedValue is not null &&
                x.ReviewStatus is "Accepted" or "Corrected")
            .GroupBy(x => x.EntityKey!, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Select(x => new BuildStatInput
            {
                StatKey = x.EntityKey!,
                NumericValue = x.ParsedValue,
                RawValue = x.RawValue,
                Unit = x.Unit ?? ""
            })
            .ToArray();

        if (stats.Length == 0)
            return;

        try
        {
            var id = await _buildUseCases.CreateDraftAsync(
                resonatorId,
                collectionMethod: "Ocr",
                userNote: "OCR 스캔에서 가져온 값 · 확정 전 사용자 검토 필요",
                stats: stats);
            if (SelectedResonator?.Id != resonatorId) return;
            await LoadBuildHistoryAsync(resonatorId);
            if (SelectedResonator?.Id != resonatorId) return;
            SelectedBuild = BuildHistory.FirstOrDefault(x => x.Id == id);
            StatusMessage = $"OCR 결과 {stats.Length}개 스탯을 검토용 Draft 빌드로 저장했습니다.";
            ScanResultMessage = "Draft 빌드에 복사했습니다. 빌드 기록에서 값을 확인한 뒤 직접 확정해 주세요.";
        }
        catch (Exception ex)
        {
            ShowError("OCR 결과를 Draft 빌드로 저장하지 못했습니다.", ex);
        }
    }

    public async Task LoadAsync(long? selectId = null)
    {
        var loadVersion = ++_resonatorLoadVersion;
        var selectionVersion = _resonatorSelectionVersion;
        try
        {
            await LoadEchoLibraryAsync();
            if (loadVersion != _resonatorLoadVersion) return;
            await LoadScanHistoryAsync();
            if (loadVersion != _resonatorLoadVersion) return;
            await LoadResonatorsAsync(selectId, loadVersion, selectionVersion);
        }
        catch (Exception ex)
        {
            if (loadVersion == _resonatorLoadVersion)
                StatusMessage = $"데이터를 불러오지 못했습니다: {ex.Message}";
        }
    }

    public Task RefreshResonatorImagesAsync() =>
        LoadResonatorsAsync(SelectedResonator?.Id);

    public void RefreshEchoImages()
    {
        SelectedBuildEchoes = SelectedBuildEchoes.ToArray();
    }

    private async Task<bool> LoadResonatorsAsync(
        long? selectId,
        long? requestVersion = null,
        long? selectionVersion = null)
    {
        var loadVersion = requestVersion ?? ++_resonatorLoadVersion;
        var initialSelectionVersion = selectionVersion ?? _resonatorSelectionVersion;
        if (loadVersion != _resonatorLoadVersion) return false;

        try
        {
            var items = await _resonatorUseCases.GetAllAsync();
            if (loadVersion != _resonatorLoadVersion) return false;

            var effectiveSelectId = initialSelectionVersion == _resonatorSelectionVersion
                ? selectId
                : SelectedResonator?.Id;

            Resonators.Clear();
            foreach (var item in items) Resonators.Add(item);
            _isLoadingResonators = true;
            try
            {
                SelectedResonator = effectiveSelectId.HasValue
                    ? Resonators.FirstOrDefault(x => x.Id == effectiveSelectId.Value)
                    : null;
            }
            finally
            {
                _isLoadingResonators = false;
            }

            StatusMessage = $"로컬 데이터베이스 연결됨 · {Resonators.Count}명의 공명자";
            return true;
        }
        catch (Exception ex)
        {
            if (loadVersion == _resonatorLoadVersion)
                StatusMessage = $"공명자 목록을 불러오지 못했습니다: {ex.Message}";
            return false;
        }
    }

    public async Task AddResonatorAsync()
    {
        if (!ValidateInput()) return;
        var name = NewResonatorName;
        var elementInput = NewElement;
        var element = NormalizeElementKey(elementInput);
        var weaponType = NewWeaponType;
        var initialSelectionId = SelectedResonator?.Id;
        try
        {
            await _resonatorUseCases.AddManualAsync(name, element, weaponType);
            var selectionChanged = SelectedResonator?.Id != initialSelectionId;
            var currentName = NewResonatorName;
            var currentElement = NewElement;
            var currentWeaponType = NewWeaponType;
            var editorChanged = currentName != name || currentElement != elementInput || currentWeaponType != weaponType;

            if (!selectionChanged && !editorChanged)
                ClearEditor();

            var refreshed = await LoadResonatorsAsync(!selectionChanged && !editorChanged ? null : SelectedResonator?.Id);
            if (!refreshed) return;

            if (editorChanged)
            {
                NewResonatorName = currentName;
                NewElement = currentElement;
                NewWeaponType = currentWeaponType;
            }

            if (!selectionChanged && !editorChanged)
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
        var id = SelectedResonator.Id;
        var name = NewResonatorName;
        var elementInput = NewElement;
        var element = NormalizeElementKey(elementInput);
        var weaponType = NewWeaponType;
        try
        {
            await _resonatorUseCases.UpdateManualAsync(id, name, element, weaponType);
            var currentSelectionId = SelectedResonator?.Id;
            var currentName = NewResonatorName;
            var currentElement = NewElement;
            var currentWeaponType = NewWeaponType;
            var editorChanged = currentName != name || currentElement != elementInput || currentWeaponType != weaponType;

            var refreshed = await LoadResonatorsAsync(currentSelectionId);
            if (!refreshed) return;

            if (editorChanged)
            {
                NewResonatorName = currentName;
                NewElement = currentElement;
                NewWeaponType = currentWeaponType;
            }

            if (currentSelectionId == id)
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
        var resonator = SelectedResonator;
        var result = MessageBox.Show($"'{resonator.Name}' 항목을 목록에서 비활성화할까요?\n데이터베이스에서는 삭제되지 않습니다.",
            "공명자 비활성화", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;
        try
        {
            await _resonatorUseCases.DeactivateAsync(resonator.Id);
            var currentSelectionId = SelectedResonator?.Id;
            var currentName = NewResonatorName;
            var currentElement = NewElement;
            var currentWeaponType = NewWeaponType;

            if (currentSelectionId == resonator.Id)
                ClearEditor();

            var refreshed = await LoadResonatorsAsync(currentSelectionId == resonator.Id ? null : currentSelectionId);
            if (!refreshed) return;

            if (currentSelectionId != resonator.Id)
            {
                NewResonatorName = currentName;
                NewElement = currentElement;
                NewWeaponType = currentWeaponType;
            }

            if (currentSelectionId == resonator.Id)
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

        var resonatorId = SelectedResonator.Id;
        try
        {
            var stats = BuildStats.Select(x => new BuildStatInput
            {
                StatKey = x.StatKey,
                NumericValue = x.NumericValue,
                RawValue = x.RawValue,
                Unit = x.Unit
            }).ToList();

            var id = await _buildUseCases.CreateDraftAsync(
                resonatorId, gameVersion: BuildGameVersion, level: level,
                ascension: ascension, resonanceChain: chain, userNote: BuildNote, stats: stats);
            if (SelectedResonator?.Id != resonatorId) return;
            await LoadBuildHistoryAsync(resonatorId);
            if (SelectedResonator?.Id == resonatorId)
                StatusMessage = $"임시 빌드와 스탯을 저장했습니다. (#{id})";
        }
        catch (Exception ex) { ShowError("빌드를 저장하지 못했습니다.", ex); }
    }

    private bool FilterBuildHistory(object item)
    {
        if (item is not BuildRecord build) return false;
        return SelectedBuildHistoryStatus == "전체" || build.Status == SelectedBuildHistoryStatus;
    }

    public async Task LoadBuildHistoryAsync(long? targetResonatorId = null)
    {
        var resonatorId = targetResonatorId ?? SelectedResonator?.Id;
        if (resonatorId is null || SelectedResonator?.Id != resonatorId.Value) return;
        var loadVersion = ++_buildHistoryLoadVersion;
        try
        {
            var items = await _buildUseCases.GetHistoryAsync(resonatorId.Value);
            if (loadVersion != _buildHistoryLoadVersion || SelectedResonator?.Id != resonatorId) return;
            BuildHistory.Clear();
            foreach (var item in items) BuildHistory.Add(item);
            SelectedBuild = null;
            SelectedBuildStats.Clear();
        }
        catch (Exception ex)
        {
            if (loadVersion == _buildHistoryLoadVersion && SelectedResonator?.Id == resonatorId)
                ShowError("빌드 기록을 불러오지 못했습니다.", ex);
        }
    }


    private async Task LoadSelectedBuildStatsAsync(BuildRecord selected)
    {
        var loadVersion = ++_selectedBuildStatsLoadVersion;
        try
        {
            var stats = await _buildUseCases.GetStatsAsync(selected.Id);
            if (loadVersion != _selectedBuildStatsLoadVersion || SelectedBuild?.Id != selected.Id) return;

            SelectedBuildStats.Clear();
            foreach (var stat in stats)
                SelectedBuildStats.Add(new BuildStatInput
                {
                    StatKey = stat.StatKey,
                    NumericValue = stat.NumericValue,
                    RawValue = stat.RawValue,
                    Unit = stat.Unit
                });
            BuildStatComparisons.Clear();
        }
        catch (Exception ex)
        {
            if (loadVersion == _selectedBuildStatsLoadVersion && SelectedBuild?.Id == selected.Id)
                ShowError("빌드 스탯을 불러오지 못했습니다.", ex);
        }
    }

    private async Task LoadSelectedBuildEchoesAsync(BuildRecord selected)
    {
        var loadVersion = ++_selectedBuildEchoesLoadVersion;
        try
        {
            var echoes = await _echoUseCases.GetSlotsAsync(selected.Id);
            if (loadVersion == _selectedBuildEchoesLoadVersion && SelectedBuild?.Id == selected.Id)
            {
                SelectedBuildEchoes = echoes;
                LoadEchoEditor();
            }
        }
        catch (Exception ex)
        {
            if (loadVersion == _selectedBuildEchoesLoadVersion && SelectedBuild?.Id == selected.Id)
                ShowError("에코 구성을 불러오지 못했습니다.", ex);
        }
    }

    private void LoadEchoEditor()
    {
        var echo = SelectedBuildEchoes.FirstOrDefault(x => x.SlotIndex == SelectedEchoSlotIndex);
        EchoName = echo?.NameRaw ?? "";
        EchoCost = echo?.Cost?.ToString() ?? "";
        EchoSetKey = echo?.SetKey ?? "";
        EchoLevel = echo?.Level?.ToString() ?? "";
        EchoMainStatKey = echo?.MainStat?.StatKey ?? "";
        EchoMainStatValue = echo?.MainStat?.NumericValue?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        EchoMainStatRawValue = echo?.MainStat?.RawValue ?? "";
        EchoMainStatUnit = echo?.MainStat?.Unit ?? "";
        EchoSubStats.Clear();
        if (echo is not null)
            foreach (var stat in echo.SubStats)
                EchoSubStats.Add(new EchoStatInput { StatKey = stat.StatKey, NumericValue = stat.NumericValue, RawValue = stat.RawValue, Unit = stat.Unit, DisplayOrder = stat.DisplayOrder });
        if (EchoSubStats.Count == 0)
            for (var i = 0; i < 4; i++) EchoSubStats.Add(new EchoStatInput { DisplayOrder = i });
    }

    private void ClearEchoEditor()
    {
        EchoName = "";
        EchoCost = "";
        EchoSetKey = "";
        EchoLevel = "";
        EchoMainStatKey = "";
        EchoMainStatValue = "";
        EchoMainStatRawValue = "";
        EchoMainStatUnit = "";
        EchoSubStats.Clear();
        for (var i = 0; i < 4; i++) EchoSubStats.Add(new EchoStatInput { DisplayOrder = i });
    }

    public void AddEchoSubStat() => EchoSubStats.Add(new EchoStatInput { DisplayOrder = EchoSubStats.Count });

    private void ApplyEchoLibrarySort()
    {
        if (EchoLibraryView is not ListCollectionView listView)
            return;

        listView.CustomSort = null;
        listView.SortDescriptions.Clear();

        if (SelectedEchoLibrarySort == "가중 점수순")
        {
            listView.CustomSort = Comparer<EchoLibraryRecord>.Create((left, right) =>
            {
                var leftScore = _echoLibraryScores.TryGetValue(left.Id, out var leftValue)
                    ? leftValue : double.NegativeInfinity;
                var rightScore = _echoLibraryScores.TryGetValue(right.Id, out var rightValue)
                    ? rightValue : double.NegativeInfinity;
                var scoreOrder = rightScore.CompareTo(leftScore);
                if (scoreOrder != 0)
                    return scoreOrder;

                var nameOrder = StringComparer.OrdinalIgnoreCase.Compare(left.NameRaw, right.NameRaw);
                return nameOrder != 0 ? nameOrder : left.Id.CompareTo(right.Id);
            });
        }
        else
        {
            var sort = SelectedEchoLibrarySort switch
            {
                "이름순" => new SortDescription(nameof(EchoLibraryRecord.NameRaw), ListSortDirection.Ascending),
                "코스트 높은순" => new SortDescription(nameof(EchoLibraryRecord.Cost), ListSortDirection.Descending),
                "코스트 낮은순" => new SortDescription(nameof(EchoLibraryRecord.Cost), ListSortDirection.Ascending),
                _ => new SortDescription(nameof(EchoLibraryRecord.SavedAt), ListSortDirection.Descending)
            };
            listView.SortDescriptions.Add(sort);
        }

        EchoLibraryView.Refresh();
    }

    public async Task ApplyEchoLibraryScoreSortAsync()
    {
        var scoreVersion = ++_echoLibraryScoreLoadVersion;
        var libraryVersion = _echoLibraryLoadVersion;
        try
        {
            var weights = EchoStatWeightProfileRules.Parse(EchoLibraryWeightsText);
            var ranked = await _echoLibraryUseCases.GetRankedByScoreAsync(weights);
            if (scoreVersion != _echoLibraryScoreLoadVersion ||
                libraryVersion != _echoLibraryLoadVersion)
                return;

            _echoLibraryScores = ranked.ToDictionary(item => item.Echo.Id, item => item.Score.TotalScore);
            SelectedEchoLibrarySort = "가중 점수순";
            UpdateEchoLibraryScoreMessage(ranked);
        }
        catch (Exception ex)
        {
            if (scoreVersion != _echoLibraryScoreLoadVersion ||
                libraryVersion != _echoLibraryLoadVersion)
                return;

            EchoLibraryScoreMessage = $"점수를 계산하지 못했습니다: {ex.Message}";
            if (SelectedEchoLibrarySort == "가중 점수순")
            {
                _echoLibraryScores = new Dictionary<long, double>();
                SelectedEchoLibrarySort = "최근 저장순";
            }
        }
    }

    public async Task OptimizeEchoBuildAsync()
    {
        var optimizationVersion = ++_echoBuildOptimizationVersion;
        var libraryVersion = _echoLibraryLoadVersion;
        try
        {
            if (!int.TryParse(EchoOptimizationEchoCount, out var echoCount) || echoCount is < 1 or > 5)
                throw new ArgumentException("에코 개수는 1~5 범위로 입력해 주세요.");
            if (!int.TryParse(EchoOptimizationMaximumCost, out var maximumCost) || maximumCost is < 0 or > 20)
                throw new ArgumentException("총 코스트 제한은 0~20 범위로 입력해 주세요.");

            var weights = EchoStatWeightProfileRules.Parse(EchoLibraryWeightsText);
            var requiredSetKey = string.IsNullOrWhiteSpace(EchoOptimizationRequiredSetKey)
                ? null
                : EchoOptimizationRequiredSetKey.Trim();
            var minimumSetPieces = 0;
            if (requiredSetKey is not null &&
                (!int.TryParse(EchoOptimizationMinimumSetPieces, out minimumSetPieces) ||
                 minimumSetPieces < 1 || minimumSetPieces > echoCount))
                throw new ArgumentException("최소 세트 개수는 1부터 선택 에코 개수까지 입력해 주세요.");

            var result = await _echoLibraryUseCases.OptimizeBuildAsync(
                new EchoBuildOptimizationRequest(
                    echoCount, maximumCost, weights, requiredSetKey, minimumSetPieces));

            if (optimizationVersion != _echoBuildOptimizationVersion ||
                libraryVersion != _echoLibraryLoadVersion)
                return;

            EchoBuildOptimizationResults.Clear();
            OnPropertyChanged(nameof(CanApplyEchoBuildOptimization));
            if (result is null)
            {
                EchoBuildOptimizationMessage = "조건을 만족하는 조합을 찾지 못했습니다. 에코 수, 코스트, 세트 조건을 확인해 주세요.";
                return;
            }

            foreach (var item in result.SelectedEchoes)
                EchoBuildOptimizationResults.Add(item);
            OnPropertyChanged(nameof(CanApplyEchoBuildOptimization));

            var setSummary = result.RequiredSetKey is null
                ? "세트 조건 없음"
                : $"{result.RequiredSetKey} {result.RequiredSetPieceCount}개";
            EchoBuildOptimizationMessage =
                $"추천 점수 {result.TotalScore:0.##} · 총 코스트 {result.TotalCost} · {setSummary}" +
                (result.ExcludedUnknownCostCount > 0
                    ? $" · 코스트 미확인 {result.ExcludedUnknownCostCount}개 제외"
                    : "") +
                $" · 모델 {EchoBuildOptimizationRules.ModelVersion}";
        }
        catch (Exception ex)
        {
            if (optimizationVersion != _echoBuildOptimizationVersion ||
                libraryVersion != _echoLibraryLoadVersion)
                return;

            EchoBuildOptimizationResults.Clear();
            OnPropertyChanged(nameof(CanApplyEchoBuildOptimization));
            EchoBuildOptimizationMessage = $"최적화할 수 없습니다: {ex.Message}";
        }
    }

    public async Task ApplyEchoBuildOptimizationAsync()
    {
        if (SelectedBuild is null || !CanEditSelectedBuild)
        {
            MessageBox.Show("추천 조합을 적용할 수정 가능한 Draft 또는 NeedsReview 빌드를 선택해 주세요.", "선택 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (EchoBuildOptimizationResults.Count == 0)
        {
            MessageBox.Show("먼저 보관함에서 적용할 추천 조합을 계산해 주세요.", "선택 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var build = SelectedBuild;
        var selectedEchoIds = EchoBuildOptimizationResults.Select(item => item.Echo.Id).ToArray();
        try
        {
            var orderedEchoes = EchoBuildOptimizationRules.OrderForSlots(
                EchoBuildOptimizationResults.Select(item => item.Echo).ToArray());
            var assignment = string.Join(", ", orderedEchoes.Select((echo, index) =>
                $"{index + 1}번 슬롯 {echo.NameRaw}"));
            var confirmation = MessageBox.Show(
                $"빌드 #{build.Id}의 기존 에코 슬롯을 추천 조합으로 교체할까요?\n\n" +
                $"추천 에코 {orderedEchoes.Count}개를 코스트 높은 순서(같은 코스트는 보관함 ID순)로 " +
                $"1~{orderedEchoes.Count}번 슬롯에 배치하고 나머지 슬롯은 비웁니다.\n{assignment}\n\n" +
                "기존 슬롯의 에코와 옵션은 모두 삭제되며 되돌릴 수 없습니다.",
                "추천 조합 적용", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirmation != MessageBoxResult.Yes) return;

            await _echoLibraryUseCases.ApplyOptimizationToBuildAsync(build.Id, selectedEchoIds);
            if (SelectedBuild?.Id == build.Id)
                await LoadSelectedBuildEchoesAsync(build);
            StatusMessage = $"빌드 #{build.Id}에 추천 에코 {orderedEchoes.Count}개를 1~{orderedEchoes.Count}번 슬롯에 적용했습니다.";
        }
        catch (Exception ex) { ShowError("추천 조합을 빌드에 적용하지 못했습니다.", ex); }
    }

    private void InvalidateEchoBuildOptimization()
    {
        _echoBuildOptimizationVersion++;
        EchoBuildOptimizationResults.Clear();
        OnPropertyChanged(nameof(CanApplyEchoBuildOptimization));
        EchoBuildOptimizationMessage = "입력값이 변경되었습니다. 다시 계산해 주세요.";
    }

    private async Task RefreshEchoLibraryScoresAsync(long libraryVersion)
    {
        var scoreVersion = ++_echoLibraryScoreLoadVersion;
        try
        {
            var weights = EchoStatWeightProfileRules.Parse(EchoLibraryWeightsText);
            var ranked = await _echoLibraryUseCases.GetRankedByScoreAsync(weights);
            if (scoreVersion != _echoLibraryScoreLoadVersion ||
                libraryVersion != _echoLibraryLoadVersion ||
                SelectedEchoLibrarySort != "가중 점수순")
                return;

            _echoLibraryScores = ranked.ToDictionary(item => item.Echo.Id, item => item.Score.TotalScore);
            UpdateEchoLibraryScoreMessage(ranked);
            EchoLibraryView.Refresh();
        }
        catch (Exception ex)
        {
            if (scoreVersion != _echoLibraryScoreLoadVersion ||
                libraryVersion != _echoLibraryLoadVersion ||
                SelectedEchoLibrarySort != "가중 점수순")
                return;

            _echoLibraryScores = new Dictionary<long, double>();
            EchoLibraryScoreMessage = $"에코 목록 갱신 후 점수를 다시 계산하지 못했습니다: {ex.Message}";
            SelectedEchoLibrarySort = "최근 저장순";
        }
    }

    private void UpdateEchoLibraryScoreMessage(IReadOnlyCollection<EchoLibraryScore> ranked)
    {
        var unweightedCount = ranked.Sum(item =>
            item.Score.UnweightedStatKeys.Count + item.Score.UnscoredStatKeys.Count);
        EchoLibraryScoreMessage = $"에코 {ranked.Count}개 점수 계산 완료 · 가중치 미적용/숫자 미확인 스탯 {unweightedCount}개";
    }

    public void ResetEchoLibraryFilters()
    {
        EchoLibrarySearchText = "";
        SelectedEchoLibraryCost = "전체";
        SelectedEchoLibrarySet = "전체";
        SelectedEchoLibrarySort = "최근 저장순";
        EchoLibraryScoreMessage = "사용자 지정 가중치를 입력하면 에코를 점수순으로 정렬합니다.";
        SelectedLibraryEcho = null;
        ClearEchoEditor();
    }

    private bool FilterEchoLibrary(object item)
    {
        if (item is not EchoLibraryRecord echo) return false;
        if (!string.IsNullOrEmpty(SelectedEchoLibraryCost) && SelectedEchoLibraryCost != "전체" &&
            echo.Cost?.ToString() != SelectedEchoLibraryCost) return false;
        if (!string.IsNullOrEmpty(SelectedEchoLibrarySet) && SelectedEchoLibrarySet != "전체" &&
            !string.Equals(echo.SetKey, SelectedEchoLibrarySet, StringComparison.OrdinalIgnoreCase)) return false;
        return EchoLibrarySearchRules.Matches(echo, EchoLibrarySearchText);
    }

    public Task<IReadOnlyList<EchoLibraryRecord>> GetEchoLibraryForBackupAsync() =>
        _echoLibraryUseCases.GetAllAsync();

    public Task RefreshEchoLibraryAsync() => LoadEchoLibraryAsync();

    public Task ImportEchoLibraryItemsAsync(IReadOnlyCollection<EchoLibraryRecord> echoes) =>
        _echoLibraryUseCases.AddManyAsync(echoes);

    private async Task LoadEchoLibraryAsync()
    {
        var loadVersion = ++_echoLibraryLoadVersion;
        _echoLibraryScoreLoadVersion++;
        _echoBuildOptimizationVersion++;
        EchoBuildOptimizationResults.Clear();
        OnPropertyChanged(nameof(CanApplyEchoBuildOptimization));
        EchoBuildOptimizationMessage = "보관함이 갱신되었습니다. 최적화를 다시 실행해 주세요.";
        IReadOnlyList<EchoLibraryRecord> items;
        try
        {
            items = await _echoLibraryUseCases.GetAllAsync();
        }
        catch
        {
            if (loadVersion != _echoLibraryLoadVersion) return;
            throw;
        }

        if (loadVersion != _echoLibraryLoadVersion)
            return;

        EchoLibrary.Clear();
        foreach (var item in items) EchoLibrary.Add(item);
        // Rebuilding the option list makes the bound ComboBox push a null selection
        // back into SelectedEchoLibrarySet, which would filter out every echo.
        var previousSetKey = SelectedEchoLibrarySet;
        EchoLibrarySetOptions.Clear();
        EchoLibrarySetOptions.Add("전체");
        foreach (var setKey in items.Select(x => x.SetKey).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            EchoLibrarySetOptions.Add(setKey!);
        SelectedEchoLibrarySet = !string.IsNullOrWhiteSpace(previousSetKey) &&
            EchoLibrarySetOptions.Any(option => string.Equals(option, previousSetKey, StringComparison.OrdinalIgnoreCase))
                ? previousSetKey
                : "전체";
        EchoLibraryView.Refresh();

        if (SelectedEchoLibrarySort == "가중 점수순")
            await RefreshEchoLibraryScoresAsync(loadVersion);
    }

    
    private void LoadLibraryEchoIntoEditor(EchoLibraryRecord echo)
    {
        EchoName = echo.NameRaw;
        EchoCost = echo.Cost?.ToString() ?? "";
        EchoSetKey = echo.SetKey ?? "";
        EchoLevel = echo.Level?.ToString() ?? "";
        EchoMainStatKey = echo.MainStat.StatKey;
        EchoMainStatValue = echo.MainStat.NumericValue?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        EchoMainStatRawValue = echo.MainStat.RawValue;
        EchoMainStatUnit = echo.MainStat.Unit;
        EchoSubStats.Clear();
        foreach (var stat in echo.SubStats)
            EchoSubStats.Add(new EchoStatInput
            {
                StatKey = stat.StatKey, NumericValue = stat.NumericValue,
                RawValue = stat.RawValue, Unit = stat.Unit, DisplayOrder = stat.DisplayOrder
            });
        while (EchoSubStats.Count < 4)
            EchoSubStats.Add(new EchoStatInput { DisplayOrder = EchoSubStats.Count });
    }

    public async Task SaveCurrentEchoToLibraryAsync()
    {
        if (!TryParseOptionalInt(EchoCost, 0, out var cost) || cost > 4 ||
            !TryParseOptionalInt(EchoLevel, 0, out var level) ||
            !TryParseOptionalDouble(EchoMainStatValue, out var mainValue))
        {
            MessageBox.Show("코스트·레벨·주옵션 값을 확인해 주세요.", "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var echoName = EchoName;
        var echoSetKey = EchoSetKey;
        var selectedLibraryEchoId = SelectedLibraryEcho?.Id;
        try
        {
            var main = new EchoStatInput
            {
                StatKey = EchoMainStatKey, NumericValue = mainValue,
                RawValue = EchoMainStatRawValue, Unit = EchoMainStatUnit
            };
            var sub = EchoSubStats.Select((x, i) => new EchoStatInput
            {
                StatKey = x.StatKey, NumericValue = x.NumericValue,
                RawValue = x.RawValue, Unit = x.Unit, DisplayOrder = i
            }).ToList();
            var id = await _echoLibraryUseCases.AddAsync(echoName, cost, echoSetKey, level, main, sub);
            await LoadEchoLibraryAsync();
            if (SelectedLibraryEcho?.Id == selectedLibraryEchoId)
                SelectedLibraryEcho = EchoLibrary.FirstOrDefault(x => x.Id == id);
            StatusMessage = $"'{echoName}' 에코를 보관함에 저장했습니다.";
        }
        catch (Exception ex) { ShowError("에코를 보관함에 저장하지 못했습니다.", ex); }
    }

    public async Task UpdateSelectedLibraryEchoAsync()
    {
        if (SelectedLibraryEcho is null)
        {
            MessageBox.Show("수정할 보관함 에코를 선택해 주세요.", "선택 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryParseOptionalInt(EchoCost, 0, out var cost) || cost > 4 ||
            !TryParseOptionalInt(EchoLevel, 0, out var level) ||
            !TryParseOptionalDouble(EchoMainStatValue, out var mainValue))
        {
            MessageBox.Show("코스트·레벨·주옵션 값을 확인해 주세요.", "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var echo = SelectedLibraryEcho;
        var echoName = EchoName;
        var echoSetKey = EchoSetKey;
        try
        {
            var main = new EchoStatInput
            {
                StatKey = EchoMainStatKey, NumericValue = mainValue,
                RawValue = EchoMainStatRawValue, Unit = EchoMainStatUnit
            };
            var sub = EchoSubStats.Select((x, i) => new EchoStatInput
            {
                StatKey = x.StatKey, NumericValue = x.NumericValue,
                RawValue = x.RawValue, Unit = x.Unit, DisplayOrder = i
            }).ToList();
            await _echoLibraryUseCases.UpdateAsync(echo.Id, echoName, cost, echoSetKey, level, main, sub);
            await LoadEchoLibraryAsync();
            if (SelectedLibraryEcho?.Id == echo.Id)
                SelectedLibraryEcho = EchoLibrary.FirstOrDefault(x => x.Id == echo.Id);
            StatusMessage = $"보관함의 '{echoName}' 에코 정보를 수정했습니다.";
        }
        catch (Exception ex) { ShowError("보관함 에코를 수정하지 못했습니다.", ex); }
    }

    public async Task EquipSelectedLibraryEchoAsync()
    {
        if (SelectedLibraryEcho is null || SelectedBuild is null || !CanEditSelectedBuild)
        {
            MessageBox.Show("보관함 에코와 수정 가능한 Draft 빌드를 선택해 주세요.", "선택 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var echo = SelectedLibraryEcho;
            var build = SelectedBuild;
            var slot = SelectedEchoSlotIndex;
            await _echoLibraryUseCases.EquipAsync(echo.Id, build.Id, slot);
            await LoadSelectedBuildEchoesAsync(build);
            StatusMessage = $"보관함의 '{echo.NameRaw}' 에코를 {slot}번 슬롯에 적용했습니다.";
        }
        catch (Exception ex) { ShowError("보관함 에코를 적용하지 못했습니다.", ex); }
    }

    public async Task DeleteSelectedLibraryEchoAsync()
    {
        if (SelectedLibraryEcho is null) return;
        var echo = SelectedLibraryEcho;
        if (MessageBox.Show($"보관함에서 '{echo.NameRaw}' 에코를 삭제할까요?",
            "에코 삭제", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await _echoLibraryUseCases.DeleteAsync(echo.Id);
            if (SelectedLibraryEcho?.Id == echo.Id)
                SelectedLibraryEcho = null;
            await LoadEchoLibraryAsync();
            StatusMessage = $"'{echo.NameRaw}' 에코를 보관함에서 삭제했습니다.";
        }
        catch (Exception ex) { ShowError("보관함 에코를 삭제하지 못했습니다.", ex); }
    }

    public async Task SaveEchoSlotAsync()
    {
        if (SelectedBuild is null)
        {
            MessageBox.Show("먼저 Draft 빌드를 선택해 주세요.", "선택 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!CanEditSelectedBuild)
        {
            MessageBox.Show("확정된 빌드의 에코는 수정할 수 없습니다.", "수정 불가", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryParseOptionalInt(EchoCost, 0, out var cost) || cost > 4 ||
            !TryParseOptionalInt(EchoLevel, 0, out var level))
        {
            MessageBox.Show("코스트는 0~4, 레벨은 0 이상의 정수로 입력해 주세요.", "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryParseOptionalDouble(EchoMainStatValue, out var mainValue))
        {
            MessageBox.Show("주옵션 숫자 값이 올바르지 않습니다.", "입력 확인", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var mainStat = new EchoStatInput
            {
                StatKey = EchoMainStatKey,
                NumericValue = mainValue,
                RawValue = EchoMainStatRawValue,
                Unit = EchoMainStatUnit
            };
            var subStats = EchoSubStats.Select((x, i) => new EchoStatInput
            {
                StatKey = x.StatKey,
                NumericValue = x.NumericValue,
                RawValue = x.RawValue,
                Unit = x.Unit,
                DisplayOrder = i
            }).ToList();
            var build = SelectedBuild;
            var slot = SelectedEchoSlotIndex;
            await _echoUseCases.SaveSlotAsync(build.Id, slot, EchoName, cost, EchoSetKey, level, mainStat, subStats);
            await LoadSelectedBuildEchoesAsync(build);
            StatusMessage = $"빌드 #{build.Id}의 에코 {slot}번 슬롯을 저장했습니다.";
        }
        catch (Exception ex) { ShowError("에코를 저장하지 못했습니다.", ex); }
    }

    public async Task RemoveEchoSlotAsync()
    {
        if (SelectedBuild is null || !CanEditSelectedBuild) return;
        var build = SelectedBuild;
        var slot = SelectedEchoSlotIndex;
        var result = MessageBox.Show($"{slot}번 슬롯의 에코를 제거할까요?", "에코 제거", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;
        try
        {
            await _echoUseCases.RemoveSlotAsync(build.Id, slot);
            await LoadSelectedBuildEchoesAsync(build);
            StatusMessage = $"{slot}번 슬롯의 에코를 제거했습니다.";
        }
        catch (Exception ex) { ShowError("에코를 제거하지 못했습니다.", ex); }
    }

    private static bool TryParseOptionalDouble(string value, out double? result)
    {
        if (string.IsNullOrWhiteSpace(value)) { result = null; return true; }
        if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed) &&
            !double.IsNaN(parsed) && !double.IsInfinity(parsed))
        {
            result = parsed;
            return true;
        }
        result = null;
        return false;
    }

    private async Task LoadBuildComparisonAsync(BuildRecord selected, BuildRecord? comparison)
    {
        var loadVersion = ++_buildComparisonLoadVersion;
        _selectedBuildStatsLoadVersion++;
        _selectedBuildEchoesLoadVersion++;
        BuildStatComparisons.Clear();
        BuildMetadataComparisons.Clear();
        BuildEchoComparisons.Clear();

        try
        {
            var selectedStats = await _buildUseCases.GetStatsAsync(selected.Id);
            var selectedEchoes = await _echoUseCases.GetSlotsAsync(selected.Id);

            if (loadVersion != _buildComparisonLoadVersion ||
                SelectedBuild?.Id != selected.Id || ComparisonBuild?.Id != comparison?.Id)
                return;

            SelectedBuildStats.Clear();
            foreach (var stat in selectedStats)
                SelectedBuildStats.Add(new BuildStatInput
                {
                    StatKey = stat.StatKey,
                    NumericValue = stat.NumericValue,
                    RawValue = stat.RawValue,
                    Unit = stat.Unit
                });
            SelectedBuildEchoes = selectedEchoes;
            LoadEchoEditor();

            if (comparison is null)
            {
                ReviewComparisonMessage = "비교할 다른 빌드 기록이 없습니다.";
                return;
            }

            var comparisonStats = await _buildUseCases.GetStatsAsync(comparison.Id);
            var comparisonEchoes = await _echoUseCases.GetSlotsAsync(comparison.Id);

            if (loadVersion != _buildComparisonLoadVersion ||
                SelectedBuild?.Id != selected.Id || ComparisonBuild?.Id != comparison.Id)
                return;

            foreach (var item in BuildMetadataComparisonRules.Compare(selected, comparison))
                BuildMetadataComparisons.Add(item);
            foreach (var item in BuildStatComparisonRules.Compare(selectedStats, comparisonStats))
            {
                var result = item.Result switch
                {
                    "가져온 기록에 없음" => "선택 빌드에 없음",
                    "확정 빌드에 없음" => "비교 빌드에 없음",
                    _ => item.Result
                };
                BuildStatComparisons.Add(new BuildStatComparison(item.StatKey, item.ImportedValue, item.ConfirmedValue, result));
            }
            foreach (var item in BuildEchoComparisonRules.Compare(selectedEchoes, comparisonEchoes))
                BuildEchoComparisons.Add(item);

            ReviewComparisonMessage = $"빌드 #{selected.Id}와 #{comparison.Id}의 메타데이터, 스탯, 에코 5슬롯을 비교한 결과입니다.";
        }
        catch (Exception ex)
        {
            if (loadVersion == _buildComparisonLoadVersion &&
                SelectedBuild?.Id == selected.Id && ComparisonBuild?.Id == comparison?.Id)
                ShowError("빌드 비교 정보를 불러오지 못했습니다.", ex);
        }
    }

    public async Task SaveSelectedBuildMetadataAsync()
    {
        if (SelectedBuild is null || !CanEditSelectedBuild)
        {
            MessageBox.Show("Draft 또는 NeedsReview 빌드만 메타데이터를 수정할 수 있습니다.", "수정 불가",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryParseOptionalInt(SelectedBuildLevel, 1, out var level) ||
            !TryParseOptionalInt(SelectedBuildAscension, 0, out var ascension) ||
            !TryParseOptionalInt(SelectedBuildResonanceChain, 0, out var chain))
        {
            MessageBox.Show("레벨은 1 이상의 정수, 돌파와 공명 체인은 0 이상의 정수로 입력해 주세요.", "입력 확인",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var build = SelectedBuild;
        var resonatorId = SelectedResonator?.Id;
        try
        {
            await _buildUseCases.UpdateMetadataAsync(build.Id, SelectedBuildGameVersion, level, ascension, chain, SelectedBuildNote);
            if (resonatorId is null || SelectedResonator?.Id != resonatorId) return;
            await LoadBuildHistoryAsync(resonatorId);
            if (SelectedResonator?.Id != resonatorId) return;
            SelectedBuild = BuildHistory.FirstOrDefault(x => x.Id == build.Id);
            StatusMessage = $"빌드 #{build.Id}의 메타데이터를 저장했습니다.";
        }
        catch (Exception ex) { ShowError("빌드 메타데이터를 저장하지 못했습니다.", ex); }
    }

    public async Task SaveSelectedBuildStatsAsync()
    {
        if (SelectedBuild is null || !CanEditSelectedBuild)
        {
            MessageBox.Show("Draft 또는 NeedsReview 빌드만 스탯을 수정할 수 있습니다.", "수정 불가",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var build = SelectedBuild;
            var stats = SelectedBuildStats.Select(x => new BuildStatInput
            {
                StatKey = x.StatKey,
                NumericValue = x.NumericValue,
                RawValue = x.RawValue,
                Unit = x.Unit
            }).ToList();

            await _buildUseCases.UpdateStatsAsync(build.Id, stats);
            await LoadSelectedBuildStatsAsync(build);
            StatusMessage = $"빌드 #{build.Id}의 스탯을 저장했습니다. 확인 후 빌드를 확정해 주세요.";
        }
        catch (Exception ex) { ShowError("빌드 스탯을 저장하지 못했습니다.", ex); }
    }

    public async Task CloneSelectedBuildAsync()
    {
        if (SelectedBuild is null || !CanCloneSelectedBuild) return;

        var source = SelectedBuild;
        var resonatorId = SelectedResonator?.Id;
        var confirmation = MessageBox.Show(
            $"'{source.ResonatorName}'의 선택한 빌드를 새 임시 빌드로 복사할까요?\n스탯과 에코 구성이 복사되며, 원본 기록은 변경되지 않습니다.",
            "빌드 복사", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (confirmation != MessageBoxResult.Yes) return;

        try
        {
            var newBuildId = await _buildUseCases.CloneDraftAsync(source.Id);
            if (resonatorId is null || SelectedResonator?.Id != resonatorId) return;
            await LoadBuildHistoryAsync(resonatorId);
            if (SelectedResonator?.Id != resonatorId) return;
            SelectedBuild = BuildHistory.FirstOrDefault(x => x.Id == newBuildId);
            StatusMessage = $"빌드 #{source.Id}의 구성을 새 Draft #{newBuildId}(으)로 복사했습니다.";
        }
        catch (Exception ex) { ShowError("빌드를 복사하지 못했습니다.", ex); }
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
        var resonatorId = SelectedResonator?.Id;
        try
        {
            await _buildUseCases.ConfirmAsync(selectedId);
            if (resonatorId is null || SelectedResonator?.Id != resonatorId) return;
            await LoadBuildHistoryAsync(resonatorId);
            if (SelectedResonator?.Id == resonatorId)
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

    private static string? NormalizeElementKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim() switch
        {
            "응결" => "Glacio",
            "용융" => "Fusion",
            "전도" => "Electro",
            "기류" => "Aero",
            "회절" => "Spectro",
            "인멸" => "Havoc",
            "미지정" or "속성 변경 가능" => null,
            var key => key
        };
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
