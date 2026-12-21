using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Wpf;

public sealed class SubstatProbabilityWindow : Window
{
    private readonly TextBox _candidateBox = new();
    private readonly TextBox _targetBox = new();
    private readonly TextBox _existingBox = new();
    private readonly TextBox _existingTargetBox = new();
    private readonly TextBox _drawBox = new();
    private readonly TextBox _requiredBox = new();
    private readonly TextBox _targetWeightBox = new();
    private readonly TextBox _otherWeightBox = new();
    private readonly ComboBox _modeBox = new();
    private readonly TextBlock _modeHint = new();
    private readonly TextBlock _probabilityText = new();
    private readonly TextBlock _ratioText = new();
    private readonly TextBlock _expectedText = new();
    private readonly TextBlock _modelText = new();
    private readonly StackPanel _distributionPanel = new();
    private readonly SubstatTargetSelector _targetSelector =
        new(EchoStatCatalogRules.SubstatCandidates);
    private bool _isSyncingTargetCount;

    public SubstatProbabilityWindow()
    {
        Title = "부옵션 확률 계산기";
        Width = 1040;
        Height = 780;
        MinWidth = 900;
        MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(12, 16, 36));
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI");
        Content = BuildLayout();
        SetDefaultInputs();
        Loaded += (_, _) => Calculate();
    }

    private UIElement BuildLayout()
    {
        var root = new Grid { Margin = new Thickness(24) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var inputs = new StackPanel();
        Grid.SetColumn(inputs, 0);
        inputs.Children.Add(Text("ECHO ANALYSIS · PROBABILITY", 11, Brushes.LightSkyBlue));
        inputs.Children.Add(Text("부옵션 확률 계산기", 25, Brushes.White, true));

        var warning = new Border
        {
            Margin = new Thickness(0, 4, 0, 12),
            Padding = new Thickness(12, 10, 12, 10),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(124, 95, 48)),
            Background = new SolidColorBrush(Color.FromRgb(42, 35, 26))
        };
        var warningText = Text(
            "아래 기본 숫자는 계산 예시이며 게임 공식 확률표가 아닙니다. 실제 후보 종류 수, 목표, 확률 규칙은 사용자가 확인해 입력하세요.",
            11.5, new SolidColorBrush(Color.FromRgb(255, 211, 125)));
        warningText.TextWrapping = TextWrapping.Wrap;
        warningText.Margin = new Thickness(0);
        warning.Child = warningText;
        inputs.Children.Add(warning);

        inputs.Children.Add(FieldRow("후보 부옵션 종류 수", _candidateBox, "1~100 (중복 없는 후보 종류 수)"));
        _targetSelector.SelectionChanged += (_, _) => ApplyTargetSelectionCount();
        _targetBox.TextChanged += (_, _) => OnTargetCountTextChanged();
        inputs.Children.Add(_targetSelector);
        inputs.Children.Add(FieldRow("목표 부옵션 종류 수", _targetBox, "후보 중 원하는 부옵션 종류 수. 이름을 선택하면 선택 수로 자동 반영됩니다."));
        inputs.Children.Add(FieldRow("이미 확보한 부옵션 수", _existingBox, "현재 에코에 이미 붙은 부옵션 수"));
        inputs.Children.Add(FieldRow("확보한 것 중 목표 수", _existingTargetBox, "이미 확보한 부옵션 중 목표에 해당하는 수"));
        inputs.Children.Add(FieldRow("추가로 뽑을 부옵션 수", _drawBox, "앞으로 추가로 확인할 부옵션 칸 수"));
        inputs.Children.Add(FieldRow("필요한 추가 목표 적중 수", _requiredBox, "추가 추첨에서 최소 몇 개가 목표여야 하는지"));

        var modeLabel = FieldLabel("추첨 방식 (가정)");
        inputs.Children.Add(modeLabel);
        StyleCombo(_modeBox);
        _modeBox.ItemsSource = new[]
        {
            "중복 없음 (비복원 추첨)",
            "중복 허용 (매 추첨 독립)"
        };
        _modeBox.SelectedIndex = 0;
        _modeBox.SelectionChanged += (_, _) => UpdateModeHint();
        inputs.Children.Add(_modeBox);
        _modeHint.FontSize = 10.5;
        _modeHint.Foreground = new SolidColorBrush(Color.FromRgb(154, 168, 198));
        _modeHint.TextWrapping = TextWrapping.Wrap;
        _modeHint.Margin = new Thickness(0, 5, 0, 2);
        inputs.Children.Add(_modeHint);
        UpdateModeHint();

        inputs.Children.Add(FieldRow("목표 종류당 가중치", _targetWeightBox, "목표 부옵션 종류 하나당 상대 가중치 (기본 1)"));
        inputs.Children.Add(FieldRow("비목표 종류당 가중치", _otherWeightBox, "비목표 부옵션 종류 하나당 상대 가중치 (기본 1)"));

        var actions = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
        actions.Children.Add(Button("확률 계산", (_, _) => Calculate(), true));
        actions.Children.Add(Button("예시 값 초기화", (_, _) => ResetInputs(), false));
        actions.Children.Add(Button("닫기", (_, _) => Close(), false));
        inputs.Children.Add(actions);

        var assumptions = Text(
            $"계산 모델: {EchoSubstatProbabilityRules.ModelVersion}. 같은 그룹 안의 후보 종류는 동일한 가중치를 가진다고 가정합니다. 실제 게임의 확률표, 강화 규칙, 가중치, 독립성 여부는 공식적으로 확인되지 않았으므로 이 결과는 실제 게임 확률을 보장하지 않습니다.",
            10.5, new SolidColorBrush(Color.FromRgb(143, 158, 190)));
        assumptions.TextWrapping = TextWrapping.Wrap;
        assumptions.Margin = new Thickness(0, 14, 0, 0);
        inputs.Children.Add(assumptions);

        var results = new StackPanel();
        Grid.SetColumn(results, 2);
        results.Children.Add(Text("RESULT", 11, Brushes.LightSkyBlue));
        results.Children.Add(Text("조건 충족 확률", 23, Brushes.White, true));
        _probabilityText.FontSize = 38;
        _probabilityText.FontWeight = FontWeights.SemiBold;
        _probabilityText.Foreground = new SolidColorBrush(Color.FromRgb(143, 181, 255));
        _probabilityText.Margin = new Thickness(0, 8, 0, 2);
        results.Children.Add(_probabilityText);
        _ratioText.FontSize = 12;
        _ratioText.Foreground = new SolidColorBrush(Color.FromRgb(174, 187, 214));
        results.Children.Add(_ratioText);
        _expectedText.FontSize = 15;
        _expectedText.Foreground = new SolidColorBrush(Color.FromRgb(255, 211, 125));
        _expectedText.Margin = new Thickness(0, 14, 0, 0);
        results.Children.Add(_expectedText);

        _modelText.FontSize = 11.5;
        _modelText.Foreground = new SolidColorBrush(Color.FromRgb(174, 187, 214));
        _modelText.TextWrapping = TextWrapping.Wrap;
        _modelText.Margin = new Thickness(0, 12, 0, 0);
        results.Children.Add(_modelText);

        var divider = new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.FromRgb(55, 65, 100)),
            Margin = new Thickness(0, 16, 0, 14)
        };
        results.Children.Add(divider);
        results.Children.Add(Text("추가 목표 적중 수별 확률", 14, Brushes.White, true));

        var header = DistributionRow("추가 적중 수", "정확히", "이상", true);
        results.Children.Add(header);
        _distributionPanel.Margin = new Thickness(0, 4, 0, 0);
        results.Children.Add(_distributionPanel);

        var footer = Text(
            "이 계산은 사용자가 입력한 가정에 대한 조합 확률만 계산하며, 게임 상태를 변경하거나 게임에서 데이터를 수집하지 않습니다.",
            10.5, new SolidColorBrush(Color.FromRgb(143, 158, 190)));
        footer.TextWrapping = TextWrapping.Wrap;
        footer.Margin = new Thickness(0, 16, 0, 0);
        results.Children.Add(footer);

        var rightScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = results
        };
        Grid.SetColumn(rightScroll, 2);
        var leftScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = inputs
        };
        root.Children.Add(leftScroll);
        root.Children.Add(rightScroll);
        return root;
    }

    private void UpdateModeHint()
    {
        _modeHint.Text = _modeBox.SelectedIndex == 1
            ? "매 추첨이 독립이며 같은 부옵션이 다시 나올 수 있다고 가정합니다. 기존 확보 상태는 추가 추첨 확률에 영향을 주지 않습니다."
            : "이미 확보한 부옵션 종류는 후보에서 제외되고, 남은 후보 중에서 추가 부옵션을 뽑는다고 가정합니다.";
    }

    private void ResetInputs()
    {
        SetDefaultInputs();
        Calculate();
    }

    private void ApplyTargetSelectionCount()
    {
        _isSyncingTargetCount = true;
        try
        {
            _targetBox.Text = _targetSelector.SelectedKeys.Count.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _isSyncingTargetCount = false;
        }
    }

    private void OnTargetCountTextChanged()
    {
        if (_isSyncingTargetCount)
            return;

        _targetSelector.ClearSelection();
    }

    private void SetDefaultInputs()
    {
        _isSyncingTargetCount = true;
        try
        {
            _candidateBox.Text = "10";
            _targetBox.Text = "2";
            _existingBox.Text = "0";
            _existingTargetBox.Text = "0";
            _drawBox.Text = "5";
            _requiredBox.Text = "1";
            _targetWeightBox.Text = "1";
            _otherWeightBox.Text = "1";
            _modeBox.SelectedIndex = 0;
        }
        finally
        {
            _isSyncingTargetCount = false;
        }

        _targetSelector.ClearSelection();
    }

    private void Calculate()
    {
        try
        {
            var candidateCount = ParseInt(_candidateBox, "후보 부옵션 종류 수");
            var targetCount = ParseInt(_targetBox, "목표 부옵션 종류 수");
            var existingCount = ParseInt(_existingBox, "이미 확보한 부옵션 수");
            var existingTargetCount = ParseInt(_existingTargetBox, "확보한 것 중 목표 수");
            var drawCount = ParseInt(_drawBox, "추가로 뽑을 부옵션 수");
            var requiredCount = ParseInt(_requiredBox, "필요한 추가 목표 적중 수");
            var targetWeight = ParseDouble(_targetWeightBox, "목표 가중치");
            var otherWeight = ParseDouble(_otherWeightBox, "비목표 가중치");
            var allowDuplicates = _modeBox.SelectedIndex == 1;

            var request = new EchoSubstatProbabilityRequest
            {
                CandidateTypeCount = candidateCount,
                TargetTypeCount = targetCount,
                ExistingSubstatCount = existingCount,
                ExistingTargetCount = existingTargetCount,
                AdditionalDrawCount = drawCount,
                RequiredAdditionalTargetHits = requiredCount,
                AllowDuplicateTypes = allowDuplicates,
                TargetTypeWeight = targetWeight,
                OtherTypeWeight = otherWeight
            };
            var result = EchoSubstatProbabilityRules.Calculate(request);

            var culture = CultureInfo.GetCultureInfo("ko-KR");
            _probabilityText.Foreground = new SolidColorBrush(Color.FromRgb(143, 181, 255));
            _probabilityText.Text = FormatPercent(result.ProbabilityAtLeastRequired);
            _ratioText.Text = $"0~1 확률값: {result.ProbabilityAtLeastRequired.ToString("0.########", culture)}";
            _expectedText.Text = $"추가 목표 적중 기대값: {result.ExpectedAdditionalTargetHits.ToString("0.####", culture)}개";
            _modelText.Foreground = new SolidColorBrush(Color.FromRgb(174, 187, 214));
            var mode = allowDuplicates ? "중복 허용(매 추첨 독립)" : "중복 없음(비복원)";
            var selectedTargetNames = EchoStatCatalogRules.FormatSelection(_targetSelector.SelectedKeys);
            _modelText.Text =
                $"입력 가정: 후보 {candidateCount}종 · 목표 {targetCount}종 · 기존 확보 {existingCount}종(목표 {existingTargetCount}종) · " +
                $"추가 추첨 {drawCount}회 · {mode} · 목표/비목표 가중치 {targetWeight.ToString("0.####", culture)}/" +
                $"{otherWeight.ToString("0.####", culture)} · 필요한 추가 목표 적중 {requiredCount}개 이상" +
                (selectedTargetNames.Length > 0 ? $" · 선택한 목표 이름: {selectedTargetNames}" : "") +
                $". · 모델 {result.ModelVersion}" +
                (allowDuplicates
                    ? " 복원 추첨에서는 기존 확보 상태가 추가 추첨 확률에 영향을 주지 않습니다."
                    : " 남은 후보는 기존 확보 상태를 제외하고 계산합니다.");

            BuildDistribution(result, culture);
        }
        catch (Exception ex)
        {
            _probabilityText.Foreground = new SolidColorBrush(Color.FromRgb(255, 170, 130));
            _probabilityText.Text = "입력 오류";
            _ratioText.Text = "";
            _expectedText.Text = "";
            _modelText.Foreground = new SolidColorBrush(Color.FromRgb(255, 170, 130));
            _modelText.Text = ex.Message;
            _distributionPanel.Children.Clear();
        }
    }

    private void BuildDistribution(EchoSubstatProbabilityResult result, CultureInfo culture)
    {
        _distributionPanel.Children.Clear();
        var cumulative = new double[result.Distribution.Count];
        double running = 0;
        for (var index = result.Distribution.Count - 1; index >= 0; index--)
        {
            running += result.Distribution[index].Probability;
            cumulative[index] = Math.Clamp(running, 0, 1);
        }
        foreach (var outcome in result.Distribution)
        {
            var exact = FormatPercent(outcome.Probability);
            var atLeast = FormatPercent(cumulative[outcome.TargetHits]);
            _distributionPanel.Children.Add(DistributionRow($"{outcome.TargetHits}개", exact, atLeast, false));
        }
    }

    private static string FormatPercent(double value)
    {
        if (value <= 0)
            return "0%";
        if (value >= 1)
            return "100%";
        return value.ToString("0.######%", CultureInfo.GetCultureInfo("ko-KR"));
    }

    private static int ParseInt(TextBox box, string label)
    {
        if (!int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            throw new ArgumentException($"{label}을(를) 정수로 입력해 주세요.");
        return value;
    }

    private static double ParseDouble(TextBox box, string label)
    {
        var text = box.Text.Trim();
        if (!(double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) ||
              double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) ||
            !double.IsFinite(value))
            throw new ArgumentException($"{label}을(를) 숫자로 입력해 주세요.");
        return value;
    }

    private static StackPanel FieldRow(string label, TextBox box, string toolTip)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
        panel.Children.Add(FieldLabel(label));
        StyleTextBox(box);
        box.ToolTip = toolTip;
        panel.Children.Add(box);
        return panel;
    }

    private static Grid DistributionRow(string hits, string exact, string atLeast, bool header)
    {
        var row = new Grid { Margin = new Thickness(0, header ? 8 : 3, 0, header ? 4 : 3) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        var brush = header
            ? new SolidColorBrush(Color.FromRgb(143, 158, 190))
            : new SolidColorBrush(Color.FromRgb(190, 205, 230));
        row.Children.Add(Cell(hits, brush, header ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment.Left));
        var exactCell = Cell(exact, brush, header ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment.Right);
        Grid.SetColumn(exactCell, 1);
        row.Children.Add(exactCell);
        var atLeastCell = Cell(atLeast, brush, header ? FontWeights.SemiBold : FontWeights.Normal, TextAlignment.Right);
        Grid.SetColumn(atLeastCell, 2);
        row.Children.Add(atLeastCell);
        return row;
    }

    private static TextBlock Cell(string value, Brush brush, FontWeight weight, TextAlignment alignment) =>
        new()
        {
            Text = value,
            FontSize = 12,
            Foreground = brush,
            FontWeight = weight,
            TextAlignment = alignment,
            Margin = new Thickness(4, 2, 4, 2)
        };

    private static TextBlock Text(string value, double size, Brush brush, bool bold = false) =>
        new() { Text = value, FontSize = size, Foreground = brush, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, 5) };

    private static TextBlock FieldLabel(string value) =>
        new() { Text = value, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(174, 184, 210)), Margin = new Thickness(0, 0, 0, 4) };

    private static void StyleTextBox(TextBox box)
    {
        box.Height = 34;
        box.FontSize = 13;
        box.Padding = new Thickness(10, 6, 10, 6);
        box.Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));
        box.Foreground = Brushes.White;
        box.BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 130));
        box.CaretBrush = Brushes.White;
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
}
