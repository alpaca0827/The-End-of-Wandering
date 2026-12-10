using WuwaScanner.App.Controls;
using WuwaScanner.Core.Models;
using WuwaScanner.Data;

namespace WuwaScanner.App;

/// <summary>Manual add/edit form. Only values the user enters are stored; empty rows are skipped.</summary>
public sealed class ResonatorDetailForm : Form
{
    private readonly AppServices _services;
    private readonly long? _resonatorId;
    private readonly ResonatorRecord? _original;
    private readonly PortraitView _portrait;
    private readonly InputBox _name;
    private readonly DarkComboBox _element;
    private readonly DarkComboBox _weapon;
    private readonly InputBox _level;
    private readonly InputBox _ascension;
    private readonly InputBox _chain;
    private readonly DataGridView _grid;
    private readonly Label _status;
    private readonly Dictionary<string, (string Key, bool Percent, string Label)> _rows = new();
    private readonly AccentButton _save;

    public ResonatorDetailForm(AppServices services, long? resonatorId)
    {
        _services = services;
        _resonatorId = resonatorId;
        _original = resonatorId is null ? null : services.Repository.GetById(resonatorId.Value);

        Text = resonatorId is null ? "공명자 추가" : "공명자 상세";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(820, 840);
        MinimumSize = new Size(720, 700);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;

        var header = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Theme.Background, Padding = new Padding(24, 14, 24, 0) };
        var title = new Label
        {
            Text = resonatorId is null ? "공명자 추가" : "공명자 상세",
            AutoSize = true,
            Font = Theme.Font(17f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(24, 12)
        };
        var subtitle = new Label
        {
            Text = "스캔하지 않은 값은 비워두세요. 빈 값은 저장되지 않습니다.",
            AutoSize = true,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(26, 44)
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);

        var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Padding = new Padding(24, 0, 24, 0), AutoScroll = true };

        var basic = new CardPanel { Dock = DockStyle.Top, Height = 218, Margin = new Padding(0, 0, 0, 14) };
        _portrait = new PortraitView { Location = new Point(18, 20), Size = new Size(150, 150), Radius = 16 };
        _portrait.SetContent(_services.Paths.ResolveStoredPath(_original?.PortraitPath),
            _original?.Name ?? "?", ElementInfo.ColorFor(_original?.Element));

        var nameLabel = FieldLabel("이름");
        nameLabel.Location = new Point(190, 18);
        _name = new InputBox { Location = new Point(190, 40), Height = 36, Width = 400, PlaceholderText = "공명자 이름" };

        var elementLabel = FieldLabel("속성");
        elementLabel.Location = new Point(190, 88);
        _element = new DarkComboBox { Location = new Point(190, 108), Width = 150, Height = 30 };
        _element.Items.AddRange(new object[] { "미지정", "응결", "용융", "전도", "기류", "회절", "인멸" });

        var weaponLabel = FieldLabel("무기");
        weaponLabel.Location = new Point(354, 88);
        _weapon = new DarkComboBox { Location = new Point(354, 108), Width = 145, Height = 30 };
        _weapon.Items.AddRange(new object[] { "미지정", "대검", "직검", "권총", "권갑", "증폭기" });

        var levelLabel = FieldLabel("레벨");
        levelLabel.Location = new Point(190, 148);
        _level = new InputBox { Location = new Point(190, 168), Width = 90, Height = 34, PlaceholderText = "90" };

        var ascensionLabel = FieldLabel("돌파");
        ascensionLabel.Location = new Point(294, 148);
        _ascension = new InputBox { Location = new Point(294, 168), Width = 80, Height = 34, PlaceholderText = "0" };

        var chainLabel = FieldLabel("공명 체인");
        chainLabel.Location = new Point(388, 148);
        _chain = new InputBox { Location = new Point(388, 168), Width = 90, Height = 34, PlaceholderText = "0" };

        basic.Controls.Add(_portrait);
        basic.Controls.Add(nameLabel);
        basic.Controls.Add(_name);
        basic.Controls.Add(elementLabel);
        basic.Controls.Add(_element);
        basic.Controls.Add(weaponLabel);
        basic.Controls.Add(_weapon);
        basic.Controls.Add(levelLabel);
        basic.Controls.Add(_level);
        basic.Controls.Add(ascensionLabel);
        basic.Controls.Add(_ascension);
        basic.Controls.Add(chainLabel);
        basic.Controls.Add(_chain);
        basic.Resize += (_, _) =>
        {
            var width = Math.Max(240, basic.ClientSize.Width - 210);
            _name.Width = width;
        };
        var statsCard = new CardPanel { Dock = DockStyle.Top, Height = 430, Margin = new Padding(0, 0, 0, 14) };
        var statsTitle = new Label
        {
            Text = "능력치",
            AutoSize = true,
            Font = Theme.Font(11f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(18, 14)
        };
        var statsHint = new Label
        {
            Text = "값을 직접 입력할 수 있습니다. 퍼센트 항목은 % 없이 숫자만 입력해도 됩니다.",
            AutoSize = true,
            Font = Theme.Font(8.4f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 42)
        };

        _grid = new DataGridView { Location = new Point(18, 70), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
        GridStyle.Apply(_grid);
        _grid.ReadOnly = false;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;
        _grid.Columns.Add("label", "능력치");
        _grid.Columns.Add("value", "값");
        _grid.Columns.Add("unit", "단위");
        _grid.Columns["label"]!.ReadOnly = true;
        _grid.Columns["unit"]!.ReadOnly = true;
        _grid.Columns["label"]!.FillWeight = 58;
        _grid.Columns["value"]!.FillWeight = 30;
        _grid.Columns["unit"]!.FillWeight = 12;

        statsCard.Controls.Add(statsTitle);
        statsCard.Controls.Add(statsHint);
        statsCard.Controls.Add(_grid);
        statsCard.Resize += (_, _) =>
        {
            _grid.Width = Math.Max(300, statsCard.ClientSize.Width - 36);
            _grid.Height = Math.Max(120, statsCard.ClientSize.Height - 88);
        };
        content.Controls.Add(statsCard);
        content.Controls.Add(basic);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Theme.Background, Padding = new Padding(24, 8, 24, 8) };
        var delete = new AccentButton { Text = "기록 삭제", Width = 108, Height = 38, AccentColor = Theme.Danger, Location = new Point(24, 10) };
        delete.Enabled = _original is not null;
        delete.Click += (_, _) => DeleteRecord();
        var cancel = new AccentButton { Text = "취소", Width = 94, Height = 38 };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _save = new AccentButton { Text = "저장", Primary = true, Width = 108, Height = 38 };
        _save.Click += (_, _) => SaveRecord();
        _status = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(146, 20)
        };
        footer.Controls.Add(delete);
        footer.Controls.Add(_status);
        footer.Controls.Add(cancel);
        footer.Controls.Add(_save);
        footer.Resize += (_, _) =>
        {
            _save.Location = new Point(Math.Max(300, footer.ClientSize.Width - _save.Width - 24), 10);
            cancel.Location = new Point(Math.Max(200, _save.Left - cancel.Width - 8), 10);
            _status.Location = new Point(146, 20);
        };

        Controls.Add(content);
        Controls.Add(footer);
        Controls.Add(header);

        LoadRecord();
        Shown += (_, _) => Theme.ApplyDarkTitleBar(this);
    }

    public bool Saved { get; private set; }

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.Font(8.4f),
        ForeColor = Theme.TextMuted,
        BackColor = Color.Transparent
    };

    private void LoadRecord()
    {
        _grid.Rows.Clear();
        _rows.Clear();

        foreach (var definition in StatCatalog.All)
        {
            var value = _original?.Stats.TryGetValue(definition.Key, out var stat) == true ? stat.DisplayValue : string.Empty;
            var index = _grid.Rows.Add(definition.Label, value, definition.IsPercent ? "%" : string.Empty);
            _rows[(string)_grid.Rows[index].Cells["label"].Value] = (definition.Key, definition.IsPercent, definition.Label);
        }

        if (_original is not null)
        {
            foreach (var stat in _original.Stats.Values.Where(s => StatCatalog.Find(s.Key) is null))
            {
                var index = _grid.Rows.Add(stat.Label, stat.DisplayValue, stat.IsPercent ? "%" : string.Empty);
                _rows[(string)_grid.Rows[index].Cells["label"].Value] = (stat.Key, stat.IsPercent, stat.Label);
            }
        }

        if (_original is null)
        {
            _element.SelectedIndex = 0;
            _weapon.SelectedIndex = 0;
            return;
        }

        _name.Text = _original.Name;
        SelectCombo(_element, _original.Element);
        SelectCombo(_weapon, _original.WeaponType);
        _level.Text = _original.Level?.ToString() ?? string.Empty;
        _ascension.Text = _original.Ascension?.ToString() ?? string.Empty;
        _chain.Text = _original.ResonanceChain?.ToString() ?? string.Empty;
    }

    private static void SelectCombo(DarkComboBox combo, string? value)
    {
        var index = string.IsNullOrWhiteSpace(value) ? 0 : combo.Items.IndexOf(value);
        combo.SelectedIndex = index >= 0 ? index : 0;
    }

    private void SaveRecord()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0)
        {
            SetStatus("이름을 입력해주세요.", Theme.Warning);
            _name.Focus();
            return;
        }

        var draft = new ResonatorDraft
        {
            Id = _resonatorId,
            Name = name,
            Element = _element.SelectedIndex <= 0 ? null : _element.SelectedItem?.ToString(),
            WeaponType = _weapon.SelectedIndex <= 0 ? null : _weapon.SelectedItem?.ToString(),
            Level = ParseInt(_level.Text),
            Ascension = ParseInt(_ascension.Text),
            ResonanceChain = ParseInt(_chain.Text)
        };

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.IsNewRow) continue;
            var label = row.Cells["label"].Value?.ToString() ?? string.Empty;
            if (!_rows.TryGetValue(label, out var meta)) continue;
            var text = row.Cells["value"].Value?.ToString()?.Trim() ?? string.Empty;
            if (text.Length == 0) continue;

            if (!TextUtil.TryParseStatNumber(text, meta.Percent, out var numeric, out var unit, out var raw))
            {
                SetStatus($"{meta.Label} 값을 숫자로 읽지 못했습니다.", Theme.Warning);
                _grid.CurrentCell = row.Cells["value"];
                return;
            }

            draft.Stats[meta.Key] = new StatValue
            {
                Key = meta.Key,
                Label = meta.Label,
                NumericValue = numeric,
                RawValue = string.IsNullOrWhiteSpace(raw) ? text : raw,
                Unit = unit,
                Confidence = 1.0,
                Source = "manual"
            };
        }

        try
        {
            _services.Repository.SaveManual(draft);
            Saved = true;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (DuplicateResonatorException ex)
        {
            SetStatus(ex.Message, Theme.Danger);
        }
        catch (Exception ex)
        {
            SetStatus("저장 실패: " + ex.Message, Theme.Danger);
        }
    }

    private void DeleteRecord()
    {
        if (_original is null) return;
        var confirm = MessageBox.Show(this,
            $"{_original.Name} 기록을 삭제할까요?\n스캔 이력은 남지만 연결이 해제됩니다.",
            "기록 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        try
        {
            _services.Repository.Delete(_original.Id);
            if (_original.PortraitPath is not null) _services.Images.DeleteStoredFile(_original.PortraitPath);
            Saved = true;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            SetStatus("삭제 실패: " + ex.Message, Theme.Danger);
        }
    }

    private static int? ParseInt(string text) =>
        int.TryParse(text.Trim(), out var value) ? value : null;

    private void SetStatus(string message, Color color)
    {
        _status.Text = message;
        _status.ForeColor = color;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyDarkTitleBar(this);
    }
}
