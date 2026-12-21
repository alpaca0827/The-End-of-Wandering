using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TheEndOfWandering.Application.UseCases;
using TheEndOfWandering.Domain.Models;
using TheEndOfWandering.Domain.Rules;
using TheEndOfWandering.Infrastructure.Data;

namespace TheEndOfWandering.Wpf;

public sealed class PartyPresetWindow : Window
{
    private readonly PartyPresetUseCases _partyUseCases;
    private readonly ResonatorUseCases _resonatorUseCases;
    private readonly BuildUseCases _buildUseCases;
    private readonly ListBox _presetList = new();
    private readonly TextBox _nameBox = new();
    private readonly TextBox _descriptionBox = new();
    private readonly TextBlock _status = new();
    private readonly ComboBox _sortBox = new();
    private readonly ComboBox _elementBox = new();
    private readonly ComboBox _weaponBox = new();
    private readonly PartyPickerPreferenceStore _preferenceStore;
    private ResonatorPickerPreferences _preferences;
    private readonly List<SlotEditor> _slots = new();
    private IReadOnlyList<ResonatorItem> _resonators = Array.Empty<ResonatorItem>();
    private long? _selectedPresetId;
    private bool _loading;

    public PartyPresetWindow(
        PartyPresetUseCases partyUseCases,
        ResonatorUseCases resonatorUseCases,
        BuildUseCases buildUseCases)
    {
        _partyUseCases = partyUseCases;
        _resonatorUseCases = resonatorUseCases;
        _buildUseCases = buildUseCases;
        var app = (App)System.Windows.Application.Current;
        _preferenceStore = new PartyPickerPreferenceStore(app.DataPaths.DataDirectory);
        _preferences = LoadPreferences();

        Title = "파티 프리셋";
        Width = 1060;
        Height = 720;
        MinWidth = 900;
        MinHeight = 620;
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
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });

        var left = new DockPanel();
        Grid.SetColumn(left, 0);
        var leftTitle = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        leftTitle.Children.Add(Text("PARTY PRESETS", 11, Brushes.LightSkyBlue));
        leftTitle.Children.Add(Text("저장된 파티", 23, Brushes.White, true));
        DockPanel.SetDock(leftTitle, Dock.Top);
        left.Children.Add(leftTitle);

        var newButton = Button("＋ 새 파티", async (_, _) => await StartNewAsync(), true);
        DockPanel.SetDock(newButton, Dock.Bottom);
        left.Children.Add(newButton);
        _presetList.Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));
        _presetList.BorderBrush = new SolidColorBrush(Color.FromRgb(55, 65, 100));
        _presetList.Foreground = Brushes.White;
        _presetList.DisplayMemberPath = "Name";
        _presetList.SelectionChanged += async (_, _) =>
        {
            if (!_loading && _presetList.SelectedItem is PartyPresetRecord preset)
                await SelectPresetAsync(preset);
        };
        left.Children.Add(_presetList);

        var editor = new StackPanel();
        Grid.SetColumn(editor, 1);
        editor.Children.Add(Text("PARTY BUILDER", 11, Brushes.LightSkyBlue));
        editor.Children.Add(Text("세 명의 공명자로 파티 구성", 25, Brushes.White, true));
        editor.Children.Add(Text("각 슬롯에 공명자를 배치하고, 필요하면 해당 공명자의 빌드를 연결하세요.", 12,
            new SolidColorBrush(Color.FromRgb(174, 184, 210))));
        _nameBox.Margin = new Thickness(0, 20, 0, 8);
        _nameBox.Height = 38;
        _nameBox.FontSize = 14;
        _nameBox.Padding = new Thickness(10, 7, 10, 7);
        _nameBox.Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));
        _nameBox.Foreground = Brushes.White;
        _nameBox.BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 130));
        _nameBox.ToolTip = "파티 이름 (최대 80자)";
        editor.Children.Add(_nameBox);

        _descriptionBox.Height = 64;
        _descriptionBox.AcceptsReturn = true;
        _descriptionBox.TextWrapping = TextWrapping.Wrap;
        _descriptionBox.VerticalContentAlignment = VerticalAlignment.Top;
        _descriptionBox.Padding = new Thickness(10, 8, 10, 8);
        _descriptionBox.Background = new SolidColorBrush(Color.FromRgb(22, 28, 54));
        _descriptionBox.Foreground = Brushes.White;
        _descriptionBox.BorderBrush = new SolidColorBrush(Color.FromRgb(75, 88, 130));
        _descriptionBox.ToolTip = "간단한 파티 설명 (선택)";
        editor.Children.Add(_descriptionBox);

        var pickerOptions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        pickerOptions.Children.Add(LabeledCombo("공명자 정렬", _sortBox));
        pickerOptions.Children.Add(LabeledCombo("속성 필터", _elementBox));
        pickerOptions.Children.Add(LabeledCombo("무기 필터", _weaponBox));
        editor.Children.Add(pickerOptions);

        for (var i = 1; i <= PartyPresetUseCases.PartySize; i++)
        {
            var slot = new SlotEditor(i);
            _slots.Add(slot);
            var card = new Border
            {
                Margin = new Thickness(0, 14, 0, 0),
                Padding = new Thickness(14),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(55, 65, 100)),
                Background = new SolidColorBrush(Color.FromRgb(18, 24, 48))
            };
            var panel = new StackPanel();
            panel.Children.Add(Text($"SLOT 0{i}", 10, Brushes.LightSkyBlue, true));
            var resonatorLabel = Text("공명자", 11, new SolidColorBrush(Color.FromRgb(174, 184, 210)));
            resonatorLabel.Margin = new Thickness(0, 8, 0, 4);
            panel.Children.Add(resonatorLabel);
            StyleCombo(slot.ResonatorBox);
            slot.ResonatorBox.DisplayMemberPath = "Name";
            slot.ResonatorBox.SelectionChanged += async (_, _) =>
            {
                if (!_loading) await LoadBuildChoicesAsync(slot, null);
            };
            panel.Children.Add(slot.ResonatorBox);
            var buildLabel = Text("연결할 빌드 (선택)", 11, new SolidColorBrush(Color.FromRgb(174, 184, 210)));
            buildLabel.Margin = new Thickness(0, 8, 0, 4);
            panel.Children.Add(buildLabel);
            StyleCombo(slot.BuildBox);
            panel.Children.Add(slot.BuildBox);
            card.Child = panel;
            editor.Children.Add(card);
        }

        var actions = new WrapPanel { Margin = new Thickness(0, 18, 0, 0) };
        actions.Children.Add(Button("저장", async (_, _) => await SaveAsync(), true));
        actions.Children.Add(Button("이미지 저장", async (_, _) => await ExportImageAsync(), false));
        actions.Children.Add(Button("삭제", async (_, _) => await DeleteAsync(), false));
        actions.Children.Add(Button("닫기", (_, _) => Close(), false));
        editor.Children.Add(actions);
        _status.Margin = new Thickness(0, 12, 0, 0);
        _status.Foreground = new SolidColorBrush(Color.FromRgb(190, 205, 230));
        _status.TextWrapping = TextWrapping.Wrap;
        editor.Children.Add(_status);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = editor };
        Grid.SetColumn(scroll, 1);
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
            ConfigurePickerOptions();
            foreach (var slot in _slots)
            {
                slot.ResonatorBox.ItemsSource = GetPickerItems(null);
                slot.ResonatorBox.SelectedItem = null;
                slot.BuildBox.ItemsSource = new[] { BuildChoice.None };
                slot.BuildBox.SelectedItem = BuildChoice.None;
            }
            _presetList.ItemsSource = await _partyUseCases.GetAllAsync();
            _status.Text = $"공명자 {_resonators.Count}명 · 저장된 파티 {_presetList.Items.Count}개";
        }
        catch (Exception ex)
        {
            _status.Text = $"데이터를 불러오지 못했습니다: {ex.Message}";
        }
        finally { _loading = false; }
    }

    private StackPanel LabeledCombo(string label, ComboBox combo)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 12, 0), MinWidth = 150 };
        var text = Text(label, 11, new SolidColorBrush(Color.FromRgb(174, 184, 210)));
        text.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(text);
        StyleCombo(combo);
        combo.ToolTip = label;
        panel.Children.Add(combo);
        return panel;
    }

    private ResonatorPickerPreferences LoadPreferences()
    {
        try
        {
            return ResonatorPickerRules.Normalize(_preferenceStore.Load());
        }
        catch (Exception ex)
        {
            _status.Text = $"저장된 정렬/필터 설정을 불러오지 못했습니다: {ex.Message}";
            return ResonatorPickerRules.Default;
        }
    }

    private void ConfigurePickerOptions()
    {
        _sortBox.DisplayMemberPath = "Label";
        _sortBox.SelectedValuePath = "Key";
        _sortBox.ItemsSource = ResonatorPickerRules.SortOptions;
        _sortBox.SelectedValue = _preferences.SortKey;
        _sortBox.SelectionChanged += async (_, _) => await PickerPreferenceChangedAsync();

        var elementOptions = ResonatorPickerRules.GetElementOptions(_resonators);
        _elementBox.ItemsSource = elementOptions;
        _elementBox.SelectedItem = elementOptions.FirstOrDefault(option =>
            string.Equals(option, _preferences.ElementFilter, StringComparison.OrdinalIgnoreCase)) ?? ResonatorPickerRules.FilterAll;
        _elementBox.SelectionChanged += async (_, _) => await PickerPreferenceChangedAsync();

        var weaponOptions = ResonatorPickerRules.GetWeaponOptions(_resonators);
        _weaponBox.ItemsSource = weaponOptions;
        _weaponBox.SelectedItem = weaponOptions.FirstOrDefault(option =>
            string.Equals(option, _preferences.WeaponFilter, StringComparison.OrdinalIgnoreCase)) ?? ResonatorPickerRules.FilterAll;
        _weaponBox.SelectionChanged += async (_, _) => await PickerPreferenceChangedAsync();
    }

    private async Task PickerPreferenceChangedAsync()
    {
        if (_loading) return;

        _preferences = new ResonatorPickerPreferences(
            _sortBox.SelectedValue as string ?? ResonatorPickerRules.SortByName,
            _elementBox.SelectedItem as string ?? ResonatorPickerRules.FilterAll,
            _weaponBox.SelectedItem as string ?? ResonatorPickerRules.FilterAll);
        try
        {
            _preferenceStore.Save(_preferences);
        }
        catch (Exception ex)
        {
            _status.Text = $"정렬/필터 설정을 저장하지 못했습니다: {ex.Message}";
        }

        await ApplyPickerPreferencesAsync();
    }

    private async Task ApplyPickerPreferencesAsync()
    {
        _loading = true;
        try
        {
            foreach (var slot in _slots)
            {
                var resonatorId = (slot.ResonatorBox.SelectedItem as ResonatorItem)?.Id;
                var buildId = (slot.BuildBox.SelectedItem as BuildChoice)?.Id;
                var items = GetPickerItems(resonatorId);
                slot.ResonatorBox.ItemsSource = items;
                slot.ResonatorBox.SelectedItem = items.FirstOrDefault(x => x.Id == resonatorId);
                slot.BuildBox.ItemsSource = new[] { BuildChoice.None };
                slot.BuildBox.SelectedItem = BuildChoice.None;
                if (slot.ResonatorBox.SelectedItem is ResonatorItem)
                    await LoadBuildChoicesAsync(slot, buildId);
            }
        }
        finally { _loading = false; }
    }

    private IReadOnlyList<ResonatorItem> GetPickerItems(long? selectedResonatorId)
    {
        var items = ResonatorPickerRules.Apply(_resonators, _preferences).ToList();
        if (selectedResonatorId is long id && items.All(item => item.Id != id))
        {
            var selected = _resonators.FirstOrDefault(item => item.Id == id);
            if (selected is not null) items.Insert(0, selected);
        }
        return items;
    }

    private async Task StartNewAsync()
    {
        _loading = true;
        _selectedPresetId = null;
        _presetList.SelectedItem = null;
        _nameBox.Text = "";
        _descriptionBox.Text = "";
        foreach (var slot in _slots)
        {
            slot.ResonatorBox.SelectedItem = null;
            slot.BuildBox.ItemsSource = new[] { BuildChoice.None };
            slot.BuildBox.SelectedItem = BuildChoice.None;
        }
        _loading = false;
        _status.Text = "새 파티를 구성하세요. 세 슬롯은 비워 두어도 저장할 수 있습니다.";
        await Task.CompletedTask;
    }

    private async Task SelectPresetAsync(PartyPresetRecord preset)
    {
        _loading = true;
        try
        {
            _selectedPresetId = preset.Id;
            _nameBox.Text = preset.Name;
            _descriptionBox.Text = preset.Description ?? "";
            foreach (var slot in _slots)
            {
                var member = preset.Members.FirstOrDefault(x => x.SlotIndex == slot.Index);
                var items = GetPickerItems(member?.ResonatorId);
                slot.ResonatorBox.ItemsSource = items;
                slot.ResonatorBox.SelectedItem = items.FirstOrDefault(x => x.Id == member?.ResonatorId);
                await LoadBuildChoicesAsync(slot, member?.BuildId);
            }
            _status.Text = $"마지막 수정: {preset.UpdatedAt.LocalDateTime:yyyy-MM-dd HH:mm}";
        }
        catch (Exception ex) { _status.Text = $"파티를 불러오지 못했습니다: {ex.Message}"; }
        finally { _loading = false; }
    }

    private async Task LoadBuildChoicesAsync(SlotEditor slot, long? selectedBuildId)
    {
        var resonator = slot.ResonatorBox.SelectedItem as ResonatorItem;
        var choices = new List<BuildChoice> { BuildChoice.None };
        if (resonator is not null)
        {
            var builds = await _buildUseCases.GetHistoryAsync(resonator.Id);
            choices.AddRange(builds.Select(x => new BuildChoice(x)));
        }
        slot.BuildBox.ItemsSource = choices;
        slot.BuildBox.SelectedItem = choices.FirstOrDefault(x => x.Id == selectedBuildId) ?? BuildChoice.None;
    }

    private async Task SaveAsync()
    {
        try
        {
            var members = _slots.Select(slot => new PartyPresetMember
            {
                SlotIndex = slot.Index,
                ResonatorId = (slot.ResonatorBox.SelectedItem as ResonatorItem)?.Id,
                BuildId = (slot.BuildBox.SelectedItem as BuildChoice)?.Id
            }).ToArray();

            if (_selectedPresetId is long id)
                await _partyUseCases.UpdateAsync(id, _nameBox.Text, _descriptionBox.Text, members);
            else
                _selectedPresetId = await _partyUseCases.CreateAsync(_nameBox.Text, _descriptionBox.Text, members);

            var presets = await _partyUseCases.GetAllAsync();
            _loading = true;
            _presetList.ItemsSource = presets;
            _presetList.SelectedItem = presets.FirstOrDefault(x => x.Id == _selectedPresetId);
            _loading = false;
            _status.Text = "파티 프리셋을 저장했습니다.";
        }
        catch (Exception ex)
        {
            _loading = false;
            _status.Text = $"저장하지 못했습니다: {ex.Message}";
            MessageBox.Show(this, ex.Message, "파티 저장 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task ExportImageAsync()
    {
        if (_selectedPresetId is not long id)
        {
            _status.Text = "이미지로 저장할 파티를 먼저 저장하고 선택하세요.";
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "파티 구성 이미지 저장",
            Filter = "PNG 이미지 (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true,
            FileName = $"{CreateSafeFileName(_nameBox.Text)}_party.png"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var preset = (await _partyUseCases.GetAllAsync()).FirstOrDefault(x => x.Id == id);
            if (preset is null)
            {
                _status.Text = "선택한 파티를 찾을 수 없습니다. 목록을 새로고침해 주세요.";
                return;
            }

            var resonators = _resonators.ToDictionary(x => x.Id);
            var buildLabels = new Dictionary<long, string>();
            foreach (var member in preset.Members.Where(x => x.ResonatorId.HasValue && x.BuildId.HasValue))
            {
                var history = await _buildUseCases.GetHistoryAsync(member.ResonatorId!.Value);
                var build = history.FirstOrDefault(x => x.Id == member.BuildId!.Value);
                if (build is not null)
                {
                    buildLabels[build.Id] = $"{build.Status} · {build.CapturedAt.LocalDateTime:yyyy.MM.dd}" +
                                            (build.IsCurrent ? " · 현재" : "");
                }
            }

            PartyPresetImageExporter.Save(preset, resonators, buildLabels, dialog.FileName);
            _status.Text = $"파티 이미지를 저장했습니다: {dialog.FileName}";
            MessageBox.Show(this, "파티 구성 이미지를 PNG 파일로 저장했습니다.",
                "이미지 저장 완료", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _status.Text = $"이미지를 저장하지 못했습니다: {ex.Message}";
            MessageBox.Show(this, ex.Message, "이미지 저장 오류",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
    private static string CreateSafeFileName(string value)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeName = new string(value.Trim()
            .Select(character => invalidCharacters.Contains(character) ? '_' : character)
            .ToArray())
            .Trim('.', ' ');
        return string.IsNullOrWhiteSpace(safeName) ? "party" : safeName;
    }

    private async Task DeleteAsync()
    {
        if (_selectedPresetId is not long id)
        {
            _status.Text = "삭제할 파티를 먼저 선택하세요.";
            return;
        }
        if (MessageBox.Show(this, "선택한 파티 프리셋을 삭제할까요?", "파티 삭제",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        try
        {
            await _partyUseCases.DeleteAsync(id);
            await StartNewAsync();
            _presetList.ItemsSource = await _partyUseCases.GetAllAsync();
            _status.Text = "파티 프리셋을 삭제했습니다.";
        }
        catch (Exception ex) { _status.Text = $"삭제하지 못했습니다: {ex.Message}"; }
    }

    private static TextBlock Text(string value, double size, Brush brush, bool bold = false) =>
        new() { Text = value, FontSize = size, Foreground = brush, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, 5) };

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

    private sealed class SlotEditor(int index)
    {
        public int Index { get; } = index;
        public ComboBox ResonatorBox { get; } = new();
        public ComboBox BuildBox { get; } = new();
    }

    private sealed class BuildChoice
    {
        public static BuildChoice None { get; } = new(null);
        private readonly BuildRecord? _record;
        public long? Id => _record?.Id;
        public string Name => _record is null
            ? "빌드 연결 안 함"
            : $"{_record.Status} · {_record.CapturedAt.LocalDateTime:yyyy-MM-dd HH:mm}" +
              (_record.IsCurrent ? " · 현재" : "");
        public BuildChoice(BuildRecord? record) => _record = record;
        public override string ToString() => Name;
    }
}
