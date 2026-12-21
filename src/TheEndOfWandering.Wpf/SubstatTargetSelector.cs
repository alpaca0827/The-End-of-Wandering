using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Wpf;

/// <summary>
/// Optional named target selector for the assumption-based probability and
/// reroll windows. The catalog only supplies OCR-verified stat labels as input
/// helpers; it does not represent the complete official substat pool.
/// </summary>
public sealed class SubstatTargetSelector : Border
{
    private readonly List<CheckBox> _checkBoxes = new();
    private readonly TextBlock _summaryText = new();
    private bool _suppressEvents;

    public SubstatTargetSelector(IReadOnlyList<EchoStatDefinition> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        Margin = new Thickness(0, 0, 0, 10);
        Padding = new Thickness(12, 10, 12, 10);
        CornerRadius = new CornerRadius(10);
        BorderThickness = new Thickness(1);
        BorderBrush = new SolidColorBrush(Color.FromRgb(65, 78, 118));
        Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "목표 부옵션 이름 선택 (선택 사항)",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(174, 184, 210)),
            Margin = new Thickness(0, 0, 0, 4)
        });

        var hint = new TextBlock
        {
            Text =
                $"OCR 라벨 매핑 카탈로그 {EchoStatCatalogRules.CatalogVersion} 기준 후보 이름입니다. " +
                "실제 게임의 전체 부옵션 후보/확률표는 확인되지 않았으므로 이름 선택은 입력 보조용이며, " +
                "목표 종류 수는 선택 수로 자동 반영되고 직접 숫자로 수정할 수 있습니다. 후보 종류 수는 별도로 입력합니다.",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromRgb(154, 168, 198)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        panel.Children.Add(hint);

        var options = new WrapPanel();
        foreach (var candidate in candidates)
        {
            var checkBox = new CheckBox
            {
                Content = candidate.DisplayName,
                Tag = candidate.Key,
                Foreground = Brushes.White,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 12, 6),
                ToolTip = $"{candidate.DisplayName} ({candidate.Key})"
            };
            checkBox.Checked += HandleToggle;
            checkBox.Unchecked += HandleToggle;
            _checkBoxes.Add(checkBox);
            options.Children.Add(checkBox);
        }
        panel.Children.Add(options);

        _summaryText.FontSize = 10.5;
        _summaryText.Foreground = new SolidColorBrush(Color.FromRgb(174, 187, 214));
        _summaryText.TextWrapping = TextWrapping.Wrap;
        _summaryText.Margin = new Thickness(0, 2, 0, 0);
        panel.Children.Add(_summaryText);

        Child = panel;
        UpdateSummary();
    }

    public event EventHandler? SelectionChanged;

    public IReadOnlyList<string> SelectedKeys => _checkBoxes
        .Where(box => box.IsChecked == true)
        .Select(box => (string)box.Tag)
        .ToArray();

    public void ClearSelection()
    {
        _suppressEvents = true;
        try
        {
            foreach (var checkBox in _checkBoxes)
                checkBox.IsChecked = false;
        }
        finally
        {
            _suppressEvents = false;
        }

        UpdateSummary();
    }

    private void HandleToggle(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents)
            return;

        UpdateSummary();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateSummary()
    {
        var selected = SelectedKeys;
        if (selected.Count == 0)
        {
            _summaryText.Text = "선택한 목표 없음 · 목표 종류 수는 직접 입력한 값을 사용합니다.";
            return;
        }

        var names = EchoStatCatalogRules.FormatSelection(selected);
        _summaryText.Text = $"선택한 목표 {selected.Count}종: {names}";
    }
}
