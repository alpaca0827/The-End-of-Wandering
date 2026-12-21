using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Wpf;

public sealed class SimulationPlanWindow : Window
{
    private readonly SimulationPlanUseCases _simulationUseCases;
    private readonly PartyPresetUseCases _partyUseCases;
    private readonly ResonatorUseCases _resonatorUseCases;
    private readonly ListBox _planList = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _noteBox = new();
    private readonly ComboBox _partyBox = new();
    private readonly ComboBox _resolutionBox = new();
    private readonly StackPanel _stepsPanel = new();
    private readonly TextBlock _summary = new();
    private readonly TextBlock _status = new();
    private readonly List<StepEditor> _steps = new();
    private IReadOnlyList<ResonatorItem> _resonators = Array.Empty<ResonatorItem>();
    private IReadOnlyList<PartyPresetRecord> _presets = Array.Empty<PartyPresetRecord>();
    private IReadOnlyList<ResonatorChoice> _resonatorChoices = Array.Empty<ResonatorChoice>();
    private long? _selectedPlanId;
    private bool _loading;

    public SimulationPlanWindow(
        SimulationPlanUseCases simulationUseCases,
        PartyPresetUseCases partyUseCases,
        ResonatorUseCases resonatorUseCases)
    {
        _simulationUseCases = simulationUseCases;
        _partyUseCases = partyUseCases;
        _resonatorUseCases = resonatorUseCases;

        Title = "시뮬레이션 계획";
        Width = 1100;
        Height = 780;
        MinWidth = 920;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(12, 16, 36));
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildLayout();
        Loaded += async (_, _) => await LoadAsync();
    }

    private UIElement BuildLayout()
    {
        var root = new Grid { Margin = new Thickness(24) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new DockPanel();
        Grid.SetColumn(left, 0);
        var leftTitle = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        leftTitle.Children.Add(Text("SIMULATION PLANS", 11, Brushes.LightSkyBlue));
        leftTitle.Children.Add(Text("저장된 계획", 23, Brushes.White, true));
        DockPanel.SetDock(leftTitle, Dock.Top);
        left.Children.Add(leftTitle);

        var newButton = Button("＋ 새 계획", async (_, _) => await StartNewAsync(), true);
        DockPanel.SetDock(newButton, Dock.Bottom);
        left.Children.Add(newButton);
        _planList.Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));
        _planList.BorderBrush = new SolidColorBrush(Color.FromRgb(55, 65, 100));
        _planList.Foreground = Brushes.White;
        _planList.DisplayMemberPath = "Name";
        _planList.SelectionChanged += async (_, _) =>
        {
            if (!_loading && _planList.SelectedItem is SimulationPlanRecord plan)
                await SelectPlanAsync(plan);
        };
        left.Children.Add(_planList);

        var editor = new StackPanel();
        Grid.SetColumn(editor, 2);
        editor.Children.Add(Text("SIMULATION BUILDER", 11, Brushes.LightSkyBlue));
        editor.Children.Add(Text("파티 투입 순서와 점수 기록", 25, Brushes.White, true));
        var notice = Text("사용자가 직접 작성한 계획과 점수만 저장합니다. 실제 전투 결과를 자동 수집하거나 예측하지 않으며 게임 상태를 변경하지 않습니다.",
            12, new SolidColorBrush(Color.FromRgb(255, 211, 125)));
        notice.Margin = new Thickness(0, 0, 0, 10);
        notice.TextWrapping = TextWrapping.Wrap;
        editor.Children.Add(notice);

        editor.Children.Add(FieldLabel("계획 이름"));
        StyleTextBox(_nameBox, 38);
        _nameBox.MaxLength = SimulationPlanUseCases.MaxNameLength;
        _nameBox.ToolTip = $"계획 이름 (최대 {SimulationPlanUseCases.MaxNameLength}자)";
        editor.Children.Add(_nameBox);

        editor.Children.Add(FieldLabel("파티 프리셋 (선택)"));
        StyleCombo(_partyBox);
        _partyBox.DisplayMemberPath = "Name";
        editor.Children.Add(_partyBox);
        var fillButton = Button("선택한 파티 공명자로 단계 채우기", async (_, _) => await FillFromPresetAsync(), false);
        fillButton.Margin = new Thickness(0, 8, 0, 0);
        editor.Children.Add(fillButton);

        editor.Children.Add(FieldLabel("계획 메모 (선택)"));
        StyleTextBox(_noteBox, 64);
        _noteBox.AcceptsReturn = true;
        _noteBox.TextWrapping = TextWrapping.Wrap;
        _noteBox.VerticalContentAlignment = VerticalAlignment.Top;
        _noteBox.MaxLength = SimulationPlanUseCases.MaxPlanNoteLength;
        _noteBox.ToolTip = $"계획 메모 (최대 {SimulationPlanUseCases.MaxPlanNoteLength}자)";
        editor.Children.Add(_noteBox);

        var stepsHeader = new DockPanel { Margin = new Thickness(0, 20, 0, 8) };
        var stepsTitle = Text($"STEPS · 1~{SimulationPlanUseCases.MaxSteps}단계", 12, Brushes.LightSkyBlue, true);
        stepsTitle.Margin = new Thickness(0);
        DockPanel.SetDock(stepsTitle, Dock.Left);
        stepsHeader.Children.Add(stepsTitle);
        var addStepButton = SmallButton("＋ 단계 추가", (_, _) => AddStep());
        addStepButton.HorizontalAlignment = HorizontalAlignment.Right;
        stepsHeader.Children.Add(addStepButton);
        editor.Children.Add(stepsHeader);
        editor.Children.Add(_stepsPanel);

        editor.Children.Add(FieldLabel("이미지 해상도"));
        StyleCombo(_resolutionBox);
        _resolutionBox.Width = 220;
        _resolutionBox.HorizontalAlignment = HorizontalAlignment.Left;
        _resolutionBox.DisplayMemberPath = "Label";
        _resolutionBox.ItemsSource = ExportResolution.Choices;
        _resolutionBox.SelectedIndex = 0;
        editor.Children.Add(_resolutionBox);

        var actions = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
        actions.Children.Add(Button("저장", async (_, _) => await SaveAsync(), true));
        actions.Children.Add(Button("이미지 저장", async (_, _) => await ExportImageAsync(), false));
        actions.Children.Add(Button("삭제", async (_, _) => await DeleteAsync(), false));
        actions.Children.Add(Button("닫기", (_, _) => Close(), false));
        editor.Children.Add(actions);

        _summary.Margin = new Thickness(0, 12, 0, 0);
        _summary.Foreground = new SolidColorBrush(Color.FromRgb(255, 211, 125));
        _summary.TextWrapping = TextWrapping.Wrap;
        editor.Children.Add(_summary);

        _status.Margin = new Thickness(0, 8, 0, 0);
        _status.Foreground = new SolidColorBrush(Color.FromRgb(190, 205, 230));
        _status.TextWrapping = TextWrapping.Wrap;
        editor.Children.Add(_status);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = editor
        };
        Grid.SetColumn(scroll, 2);
        root.Children.Add(left);
        root.Children.Add(scroll);
        return root;
    }

    private async Task LoadAsync()
    {
        try
        {
            _loading = true;
            _resonators = await _resonatorUseCases.GetAllAsync();
            _resonatorChoices = new[] { ResonatorChoice.None }
                .Concat(_resonators.Select(x => new ResonatorChoice(x)))
                .ToArray();
            _presets = await _partyUseCases.GetAllAsync();
            _partyBox.ItemsSource = new[] { PresetChoice.None }
                .Concat(_presets.Select(x => new PresetChoice(x)))
                .ToArray();
            var plans = await _simulationUseCases.GetAllAsync();
            _planList.ItemsSource = plans;
            _loading = false;
            await StartNewAsync();
            _status.Text = $"공명자 {_resonators.Count}명 · 파티 프리셋 {_presets.Count}개 · 저장된 계획 {plans.Count}개";
        }
        catch (Exception ex)
        {
            _loading = false;
            _status.Text = $"데이터를 불러오지 못했습니다: {ex.Message}";
        }
    }

    private async Task StartNewAsync()
    {
        _loading = true;
        _selectedPlanId = null;
        _planList.SelectedItem = null;
        _nameBox.Text = "";
        _noteBox.Text = "";
        _partyBox.SelectedItem = PresetChoice.None;
        _steps.Clear();
        _steps.Add(CreateStepEditor(null, null, null));
        RefreshSteps();
        _loading = false;
        _status.Text = "새 계획을 작성하세요. 단계별 공명자, 점수, 메모는 직접 입력합니다.";
        await Task.CompletedTask;
    }

    private async Task SelectPlanAsync(SimulationPlanRecord plan)
    {
        _loading = true;
        try
        {
            _selectedPlanId = plan.Id;
            _nameBox.Text = plan.Name;
            _noteBox.Text = plan.UserNote ?? "";
            _partyBox.SelectedItem = ((IEnumerable<PresetChoice>)_partyBox.ItemsSource)
                .FirstOrDefault(x => x.Id == plan.PartyPresetId) ?? PresetChoice.None;
            _steps.Clear();
            foreach (var step in plan.Steps.OrderBy(x => x.StepOrder))
                _steps.Add(CreateStepEditor(step.ResonatorId, step.UserEnteredScore, step.UserNote));
            if (_steps.Count == 0)
                _steps.Add(CreateStepEditor(null, null, null));
            RefreshSteps();
            _status.Text = $"마지막 수정: {plan.UpdatedAt.LocalDateTime:yyyy-MM-dd HH:mm}";
        }
        catch (Exception ex)
        {
            _status.Text = $"계획을 불러오지 못했습니다: {ex.Message}";
        }
        finally
        {
            _loading = false;
        }
        await Task.CompletedTask;
    }

    private StepEditor CreateStepEditor(long? resonatorId, double? score, string? note)
    {
        var step = new StepEditor();
        step.ResonatorBox.ItemsSource = _resonatorChoices;
        step.ResonatorBox.DisplayMemberPath = "Name";
        step.ResonatorBox.SelectedItem = _resonatorChoices.FirstOrDefault(x => x.Id == resonatorId) ?? ResonatorChoice.None;
        step.ScoreBox.Text = score?.ToString(CultureInfo.InvariantCulture) ?? "";
        step.NoteBox.Text = note ?? "";

        var card = new Border
        {
            Margin = new Thickness(0, 0, 0, 10),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(55, 65, 100)),
            Background = new SolidColorBrush(Color.FromRgb(18, 24, 48))
        };
        var panel = new StackPanel();
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        step.OrderLabel.Text = "STEP";
        step.OrderLabel.FontSize = 11;
        step.OrderLabel.FontWeight = FontWeights.SemiBold;
        step.OrderLabel.Foreground = Brushes.LightSkyBlue;
        step.OrderLabel.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(step.OrderLabel);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(SmallButton("▲", (_, _) => MoveStep(step, -1)));
        buttons.Children.Add(SmallButton("▼", (_, _) => MoveStep(step, 1)));
        buttons.Children.Add(SmallButton("삭제", (_, _) => RemoveStep(step)));
        Grid.SetColumn(buttons, 1);
        header.Children.Add(buttons);
        panel.Children.Add(header);

        var fields = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });

        var resonatorPanel = new StackPanel();
        resonatorPanel.Children.Add(FieldLabel("공명자"));
        StyleCombo(step.ResonatorBox);
        resonatorPanel.Children.Add(step.ResonatorBox);
        fields.Children.Add(resonatorPanel);

        var scorePanel = new StackPanel();
        scorePanel.Children.Add(FieldLabel("직접 입력 점수"));
        StyleTextBox(step.ScoreBox, 34);
        step.ScoreBox.ToolTip = "사용자가 직접 입력한 점수 (비워 둘 수 있음)";
        step.ScoreBox.TextChanged += (_, _) =>
        {
            if (!_loading) UpdateSummary();
        };
        scorePanel.Children.Add(step.ScoreBox);
        Grid.SetColumn(scorePanel, 2);
        fields.Children.Add(scorePanel);

        var notePanel = new StackPanel();
        notePanel.Children.Add(FieldLabel("단계 메모 (선택)"));
        StyleTextBox(step.NoteBox, 34);
        step.NoteBox.MaxLength = SimulationPlanUseCases.MaxStepNoteLength;
        notePanel.Children.Add(step.NoteBox);
        Grid.SetColumn(notePanel, 4);
        fields.Children.Add(notePanel);

        panel.Children.Add(fields);
        card.Child = panel;
        step.Card = card;
        return step;
    }

    private void RefreshSteps()
    {
        _stepsPanel.Children.Clear();
        for (var index = 0; index < _steps.Count; index++)
        {
            var step = _steps[index];
            step.OrderLabel.Text = $"STEP {index + 1:00}";
            _stepsPanel.Children.Add(step.Card);
        }
        UpdateSummary();
    }

    private void AddStep()
    {
        if (_steps.Count >= SimulationPlanUseCases.MaxSteps)
        {
            _status.Text = $"시뮬레이션 단계는 최대 {SimulationPlanUseCases.MaxSteps}개까지 추가할 수 있습니다.";
            return;
        }
        _steps.Add(CreateStepEditor(null, null, null));
        RefreshSteps();
        _status.Text = $"STEP {_steps.Count:00}을 추가했습니다.";
    }

    private void MoveStep(StepEditor step, int offset)
    {
        var index = _steps.IndexOf(step);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= _steps.Count)
            return;
        (_steps[index], _steps[target]) = (_steps[target], _steps[index]);
        RefreshSteps();
    }

    private void RemoveStep(StepEditor step)
    {
        if (_steps.Count <= 1)
        {
            _status.Text = "계획에는 최소 한 단계가 필요합니다.";
            return;
        }
        _steps.Remove(step);
        RefreshSteps();
        _status.Text = "단계를 삭제했습니다. 저장하면 순서가 다시 매겨집니다.";
    }

    private async Task FillFromPresetAsync()
    {
        if (_partyBox.SelectedItem is not PresetChoice { Id: long presetId })
        {
            _status.Text = "먼저 파티 프리셋을 선택하세요.";
            return;
        }
        var preset = _presets.FirstOrDefault(x => x.Id == presetId);
        if (preset is null)
        {
            _status.Text = "선택한 파티 프리셋을 찾을 수 없습니다. 목록을 다시 열어 주세요.";
            return;
        }
        var members = preset.Members
            .Where(x => x.ResonatorId.HasValue)
            .OrderBy(x => x.SlotIndex)
            .ToArray();
        if (members.Length == 0)
        {
            _status.Text = "선택한 파티 프리셋에 배치된 공명자가 없습니다.";
            return;
        }
        var hasContent = _steps.Any(step =>
            (step.ResonatorBox.SelectedItem as ResonatorChoice)?.Id is not null ||
            !string.IsNullOrWhiteSpace(step.ScoreBox.Text) ||
            !string.IsNullOrWhiteSpace(step.NoteBox.Text));
        if (hasContent && MessageBox.Show(this, "현재 단계 내용을 선택한 파티의 공명자 순서로 교체할까요?", "단계 채우기 확인",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _steps.Clear();
        foreach (var member in members.Take(SimulationPlanUseCases.MaxSteps))
            _steps.Add(CreateStepEditor(member.ResonatorId, null, null));
        RefreshSteps();
        _status.Text = $"파티 프리셋의 공명자 {_steps.Count}명으로 단계를 채웠습니다. 순서는 ▲/▼로 조정할 수 있습니다.";
        await Task.CompletedTask;
    }

    private void UpdateSummary()
    {
        double sum = 0;
        var count = 0;
        foreach (var step in _steps)
        {
            var text = step.ScoreBox.Text.Trim();
            if (text.Length == 0)
                continue;
            if (!TryParseScore(text, out var score))
            {
                _summary.Text = "점수 입력 형식 확인 필요 · 비워 두거나 숫자만 입력하세요.";
                _summary.Foreground = new SolidColorBrush(Color.FromRgb(255, 170, 130));
                return;
            }
            sum += score;
            count++;
        }
        _summary.Foreground = new SolidColorBrush(Color.FromRgb(255, 211, 125));
        var culture = CultureInfo.GetCultureInfo("ko-KR");
        _summary.Text = count == 0
            ? "사용자 입력 점수 없음 · 점수는 게임에서 자동 수집되지 않습니다."
            : $"입력된 점수 {count}개 · 사용자 입력 합계 {sum.ToString("N2", culture)} (직접 입력값 기준)";
    }

    private async Task SaveAsync()
    {
        try
        {
            var steps = new List<SimulationStep>();
            for (var index = 0; index < _steps.Count; index++)
            {
                var editor = _steps[index];
                double? score = null;
                var scoreText = editor.ScoreBox.Text.Trim();
                if (scoreText.Length > 0)
                {
                    if (!TryParseScore(scoreText, out var parsed))
                        throw new ArgumentException($"STEP {index + 1:00} 점수를 숫자로 입력해 주세요.");
                    score = parsed;
                }
                steps.Add(new SimulationStep
                {
                    StepOrder = index + 1,
                    ResonatorId = (editor.ResonatorBox.SelectedItem as ResonatorChoice)?.Id,
                    UserEnteredScore = score,
                    UserNote = editor.NoteBox.Text
                });
            }
            var presetId = (_partyBox.SelectedItem as PresetChoice)?.Id;
            if (_selectedPlanId is long id)
                await _simulationUseCases.UpdateAsync(id, _nameBox.Text, _noteBox.Text, presetId, steps);
            else
                _selectedPlanId = await _simulationUseCases.CreateAsync(_nameBox.Text, _noteBox.Text, presetId, steps);

            var plans = await _simulationUseCases.GetAllAsync();
            _loading = true;
            _planList.ItemsSource = plans;
            _planList.SelectedItem = plans.FirstOrDefault(x => x.Id == _selectedPlanId);
            _loading = false;
            _status.Text = "시뮬레이션 계획을 저장했습니다.";
        }
        catch (Exception ex)
        {
            _loading = false;
            _status.Text = $"저장하지 못했습니다: {ex.Message}";
            MessageBox.Show(this, ex.Message, "시뮬레이션 계획 저장 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ExportImageAsync()
    {
        if (_selectedPlanId is not long id)
        {
            _status.Text = "이미지로 저장할 계획을 먼저 저장하고 선택하세요.";
            return;
        }
        var resolution = _resolutionBox.SelectedItem as ExportResolution ?? ExportResolution.Choices[0];
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "시뮬레이션 계획 이미지 저장",
            Filter = "PNG 이미지 (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true,
            FileName = $"{CreateSafeFileName(_nameBox.Text)}_simulation.png"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var plan = (await _simulationUseCases.GetAllAsync()).FirstOrDefault(x => x.Id == id);
            if (plan is null)
            {
                _status.Text = "선택한 계획을 찾을 수 없습니다. 목록을 새로고침해 주세요.";
                return;
            }
            var resonators = _resonators.ToDictionary(x => x.Id);
            SimulationPlanImageExporter.Save(plan, resonators, dialog.FileName, resolution.Width, resolution.Height);
            _status.Text = $"시뮬레이션 이미지를 저장했습니다: {dialog.FileName} ({resolution.Label})";
            MessageBox.Show(this, $"시뮬레이션 계획 이미지를 PNG 파일로 저장했습니다.\n해상도: {resolution.Label}",
                "이미지 저장 완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _status.Text = $"이미지를 저장하지 못했습니다: {ex.Message}";
            MessageBox.Show(this, ex.Message, "이미지 저장 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task DeleteAsync()
    {
        if (_selectedPlanId is not long id)
        {
            _status.Text = "삭제할 계획을 먼저 선택하세요.";
            return;
        }
        if (MessageBox.Show(this, "선택한 시뮬레이션 계획과 단계 기록을 삭제할까요?", "계획 삭제",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            await _simulationUseCases.DeleteAsync(id);
            await StartNewAsync();
            _planList.ItemsSource = await _simulationUseCases.GetAllAsync();
            _status.Text = "시뮬레이션 계획을 삭제했습니다.";
        }
        catch (Exception ex)
        {
            _status.Text = $"삭제하지 못했습니다: {ex.Message}";
        }
    }

    private static string CreateSafeFileName(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeName = new string(value.Trim()
            .Select(character => invalidCharacters.Contains(character) ? '_' : character)
            .ToArray())
            .Trim('.', ' ');
        return string.IsNullOrWhiteSpace(safeName) ? "simulation" : safeName;
    }

    private static bool TryParseScore(string text, out double score) =>
        (double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out score) ||
         double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out score)) &&
        double.IsFinite(score);

    private static TextBlock Text(string value, double size, Brush brush, bool bold = false) =>
        new() { Text = value, FontSize = size, Foreground = brush, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, 5) };

    private static TextBlock FieldLabel(string value) =>
        new() { Text = value, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(174, 184, 210)), Margin = new Thickness(0, 12, 0, 4) };

    private static void StyleTextBox(TextBox box, double height)
    {
        box.Height = height;
        box.FontSize = 13;
        box.Padding = new Thickness(10, 7, 10, 7);
        box.Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));
        box.Foreground = Brushes.White;
        box.BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 130));
        box.CaretBrush = Brushes.White;
    }

    private static Button Button(string label, RoutedEventHandler handler, bool primary)
    {
        var button = new Button
        {
            Content = label,
            Padding = new Thickness(18, 9, 18, 9),
            Margin = new Thickness(0, 0, 8, 0),
            MinWidth = 82,
            Background = primary ? new SolidColorBrush(Color.FromRgb(112, 151, 218)) : new SolidColorBrush(Color.FromRgb(35, 43, 75)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(82, 103, 151)),
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        button.Click += handler;
        return button;
    }

    private static Button SmallButton(string label, RoutedEventHandler handler)
    {
        var button = new Button
        {
            Content = label,
            Padding = new Thickness(9, 3, 9, 3),
            Margin = new Thickness(4, 0, 0, 0),
            FontSize = 11,
            MinWidth = 30,
            Background = new SolidColorBrush(Color.FromRgb(35, 43, 75)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 130)),
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        button.Click += handler;
        return button;
    }

    private static void StyleCombo(ComboBox combo)
    {
        combo.Height = 34;
        combo.Margin = new Thickness(0, 0, 0, 2);
        combo.Padding = new Thickness(7, 4, 7, 4);
        combo.FontSize = 12;
        combo.Background = new SolidColorBrush(Color.FromRgb(27, 34, 62));
        combo.Foreground = Brushes.White;
        combo.BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 130));
    }

    private sealed class StepEditor
    {
        public TextBlock OrderLabel { get; } = new();
        public ComboBox ResonatorBox { get; } = new();
        public TextBox ScoreBox { get; } = new();
        public TextBox NoteBox { get; } = new();
        public Border Card { get; set; } = null!;
    }

    private sealed class ResonatorChoice
    {
        public static ResonatorChoice None { get; } = new(null);
        private readonly ResonatorItem? _item;
        public long? Id => _item?.Id;
        public string Name => _item?.Name ?? "공명자 미지정";
        public ResonatorChoice(ResonatorItem? item) => _item = item;
        public override string ToString() => Name;
    }

    private sealed class PresetChoice
    {
        public static PresetChoice None { get; } = new(null);
        private readonly PartyPresetRecord? _preset;
        public long? Id => _preset?.Id;
        public string Name => _preset?.Name ?? "파티 프리셋 연결 안 함";
        public PresetChoice(PartyPresetRecord? preset) => _preset = preset;
        public override string ToString() => Name;
    }

    private sealed class ExportResolution
    {
        public static IReadOnlyList<ExportResolution> Choices { get; } = new[]
        {
            new ExportResolution("1600 × 900 (기본)", 1600, 900),
            new ExportResolution("1920 × 1080", 1920, 1080),
            new ExportResolution("2560 × 1440", 2560, 1440)
        };
        public string Label { get; }
        public int Width { get; }
        public int Height { get; }
        private ExportResolution(string label, int width, int height)
        {
            Label = label;
            Width = width;
            Height = height;
        }
    }
}
