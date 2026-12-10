using System.Globalization;
using WuwaScanner.App.Controls;
using WuwaScanner.Core.Damage;

namespace WuwaScanner.App.Pages;

public sealed class DamageCalculatorPage : PageBase
{
    private readonly InputBox _baseAtk;
    private readonly InputBox _atkPercent;
    private readonly InputBox _flatAtk;
    private readonly InputBox _elementBonus;
    private readonly InputBox _damageBonus;
    private readonly InputBox _skillCorrection;
    private readonly InputBox _critRate;
    private readonly InputBox _critDamage;
    private readonly Label _damageValue;
    private readonly Label _atkValue;
    private readonly Label _critValue;
    private readonly Label _nonCritValue;
    private readonly Label _critDamageValue;
    private readonly Label _critNote;
    private readonly InputBox _echoBefore;
    private readonly InputBox _echoAfter;
    private readonly Label _echoResult;
    private readonly Label _echoDetail;
    private readonly DataGridView _optionGrid;
    private readonly DataGridView _efficiencyGrid;
    private readonly Label _efficiencyNote;

    public DamageCalculatorPage(AppServices services)
        : base("피해 계산기", "제공해주신 계산식으로 기대 피해량과 부옵션 효율을 계산합니다.")
    {
        var stack = new VerticalStack();
        Body.Controls.Add(stack);

        var top = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            Height = 448,
            Margin = new Padding(0, 0, 0, 14)
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
        top.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _baseAtk = Field();
        _atkPercent = Field();
        _flatAtk = Field();
        _elementBonus = Field();
        _damageBonus = Field();
        _skillCorrection = Field("1");
        _critRate = Field();
        _critDamage = Field();

        var inputCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0) };
        var inputTitle = SectionLabel("계산 입력");
        inputTitle.Dock = DockStyle.Top;
        inputTitle.Height = 30;

        var inputGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 272,
            ColumnCount = 2,
            RowCount = 4
        };
        inputGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        inputGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        for (var i = 0; i < 4; i++) inputGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));

        inputGrid.Controls.Add(FieldCell("기초 공격력", _baseAtk), 0, 0);
        inputGrid.Controls.Add(FieldCell("공격력 %", _atkPercent), 1, 0);
        inputGrid.Controls.Add(FieldCell("고정 공격력", _flatAtk), 0, 1);
        inputGrid.Controls.Add(FieldCell("속성 피해 증가 B (%)", _elementBonus), 1, 1);
        inputGrid.Controls.Add(FieldCell("피해 증가 S (%)", _damageBonus), 0, 2);
        inputGrid.Controls.Add(FieldCell("스킬 피해 보정 R (1 = 100%)", _skillCorrection), 1, 2);
        inputGrid.Controls.Add(FieldCell("치명타 확률 (%)", _critRate), 0, 3);
        inputGrid.Controls.Add(FieldCell("치명타 피해 (%)", _critDamage), 1, 3);

        var reset = new AccentButton { Text = "초기화", Width = 88, Height = 38 };
        reset.Click += (_, _) => ResetInputs();
        var calculate = new AccentButton { Text = "계산", Primary = true, Width = 104, Height = 38 };
        calculate.Click += (_, _) => Recalculate();

        var inputButtons = new Panel { Dock = DockStyle.Bottom, Height = 48, BackColor = Theme.Card };
        inputButtons.Controls.Add(calculate);
        inputButtons.Controls.Add(reset);
        calculate.Location = new Point(inputButtons.Width - 104, 8);
        reset.Location = new Point(inputButtons.Width - 200, 8);
        inputButtons.Resize += (_, _) =>
        {
            calculate.Location = new Point(Math.Max(0, inputButtons.ClientSize.Width - calculate.Width), 8);
            reset.Location = new Point(Math.Max(0, calculate.Left - reset.Width - 8), 8);
        };

        inputCard.Controls.Add(inputGrid);
        inputCard.Controls.Add(inputButtons);
        inputCard.Controls.Add(inputTitle);
        top.Controls.Add(inputCard, 0, 0);

        var resultCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var resultTitle = SectionLabel("계산 결과");
        resultTitle.Dock = DockStyle.Top;
        resultTitle.Height = 30;

        var damageCaption = new Label
        {
            Text = "기대 피해량 D",
            Dock = DockStyle.Top,
            Height = 22,
            Font = Theme.Font(9f),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Card
        };
        _damageValue = new Label
        {
            Text = "0",
            Dock = DockStyle.Top,
            Height = 56,
            Font = Theme.Font(27f, FontStyle.Bold),
            ForeColor = Theme.Accent,
            BackColor = Theme.Card
        };

        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 152,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(0, 10, 0, 0)
        };
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        for (var i = 0; i < 3; i++) metrics.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));

        _atkValue = MetricValue();
        _critValue = MetricValue();
        _nonCritValue = MetricValue();
        _critDamageValue = MetricValue();
        metrics.Controls.Add(MetricCell("최종 공격력", _atkValue), 0, 0);
        metrics.Controls.Add(MetricCell("치명타 기대값 C", _critValue), 1, 0);
        metrics.Controls.Add(MetricCell("비치명타 피해", _nonCritValue), 0, 1);
        metrics.Controls.Add(MetricCell("치명타 피해", _critDamageValue), 1, 1);
        _critNote = new Label
        {
            Text = string.Empty,
            Dock = DockStyle.Fill,
            Font = Theme.Font(8.3f),
            ForeColor = Theme.Warning,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft
        };
        metrics.Controls.Add(_critNote, 0, 2);
        metrics.SetColumnSpan(_critNote, 2);

        var formula = new Label
        {
            Dock = DockStyle.Fill,
            Text = "D = ATK × (1 + B + S × R) × C / 2\n" +
                   "ATK = 기초공격력 × (1 + 공격력%) + 고정공격력\n" +
                   "C = 치확 × 치피 + (1 − 치확), 치확 > 100%이면 C = 치피",
            Font = Theme.Font(8.4f),
            ForeColor = Theme.TextFaint,
            BackColor = Theme.Card,
            Padding = new Padding(0, 12, 0, 0)
        };

        resultCard.Controls.Add(formula);
        resultCard.Controls.Add(metrics);
        resultCard.Controls.Add(_damageValue);
        resultCard.Controls.Add(damageCaption);
        resultCard.Controls.Add(resultTitle);
        top.Controls.Add(resultCard, 1, 0);

        stack.Controls.Add(top);

        var echoCard = new CardPanel { Height = 168, Margin = new Padding(0, 0, 0, 14) };
        var echoTitle = SectionLabel("에코 교체 전후 비교");
        echoTitle.Location = new Point(18, 14);
        var echoHint = new Label
        {
            Text = "증가율(%) = (교체 후 데미지 − 기존 데미지) / 기존 데미지 × 100",
            AutoSize = true,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 40)
        };
        _echoBefore = new InputBox { Location = new Point(18, 74), Width = 150, Height = 36, PlaceholderText = "기존 데미지" };
        _echoAfter = new InputBox { Location = new Point(180, 74), Width = 150, Height = 36, PlaceholderText = "교체 후 데미지" };
        var echoButton = new AccentButton { Text = "비교", Primary = true, Width = 88, Height = 36, Location = new Point(342, 74) };
        echoButton.Click += (_, _) => RecalculateEcho();
        _echoResult = new Label
        {
            Text = "—",
            AutoSize = true,
            Font = Theme.Font(21f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(456, 70)
        };
        _echoDetail = new Label
        {
            Text = "값을 입력하고 비교를 누르세요.",
            AutoSize = true,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(458, 108)
        };
        var fillEcho = new AccentButton { Text = "기존 값에 현재 D 사용", Width = 168, Height = 30, Location = new Point(18, 122) };
        fillEcho.Click += (_, _) =>
        {
            var result = Current();
            _echoBefore.Text = result.Damage.ToString("0.##", CultureInfo.InvariantCulture);
        };

        echoCard.Controls.Add(echoTitle);
        echoCard.Controls.Add(echoHint);
        echoCard.Controls.Add(_echoBefore);
        echoCard.Controls.Add(_echoAfter);
        echoCard.Controls.Add(echoButton);
        echoCard.Controls.Add(_echoResult);
        echoCard.Controls.Add(_echoDetail);
        echoCard.Controls.Add(fillEcho);
        stack.Controls.Add(echoCard);

        var substatCard = new CardPanel { Height = 560, Margin = new Padding(0, 0, 0, 14) };
        var subTitle = SectionLabel("부옵션 효율");
        subTitle.Location = new Point(18, 14);
        var subHint = new Label
        {
            Text = "옵션 하나를 추가했을 때의 데미지 증가량을 비교합니다. 효율(%) = ΔD(해당) / ΔD(최대) × 100. " +
                   "각 행에는 해당 옵션의 증가량만 입력하세요.",
            AutoSize = false,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 40),
            Size = new Size(760, 34)
        };

        _optionGrid = new DataGridView { Location = new Point(18, 80), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        GridStyle.Apply(_optionGrid);
        _optionGrid.ReadOnly = false;
        _optionGrid.EditMode = DataGridViewEditMode.EditOnEnter;
        _optionGrid.Columns.Add("name", "옵션");
        _optionGrid.Columns.Add("atkp", "공격력 %");
        _optionGrid.Columns.Add("flat", "고정 공격력");
        _optionGrid.Columns.Add("element", "속성 피해 %");
        _optionGrid.Columns.Add("bonus", "피해 증가 %");
        _optionGrid.Columns.Add("skill", "스킬 보정 ΔR");
        _optionGrid.Columns.Add("critrate", "치확 %");
        _optionGrid.Columns.Add("critdmg", "치피 %");
        _optionGrid.Columns["name"]!.ReadOnly = true;
        _optionGrid.Columns["name"]!.FillWeight = 26;
        foreach (DataGridViewColumn column in _optionGrid.Columns)
        {
            if (column.Name != "name") column.FillWeight = 15;
        }

        AddOptionRows(_optionGrid);
        _optionGrid.Height = 198;

        var efficiencyButton = new AccentButton
        {
            Text = "효율 계산",
            Primary = true,
            Width = 106,
            Height = 36,
            Location = new Point(18, 288)
        };
        efficiencyButton.Click += (_, _) => RecalculateEfficiency();
        _efficiencyNote = new Label
        {
            Text = "기본 입력값을 기준으로 계산합니다.",
            AutoSize = true,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(136, 298)
        };

        _efficiencyGrid = new DataGridView
        {
            Location = new Point(18, 338),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        GridStyle.Apply(_efficiencyGrid);
        _efficiencyGrid.Columns.Add("rank", "순위");
        _efficiencyGrid.Columns.Add("name", "옵션");
        _efficiencyGrid.Columns.Add("damage", "데미지");
        _efficiencyGrid.Columns.Add("delta", "ΔD");
        _efficiencyGrid.Columns.Add("efficiency", "효율 %");
        _efficiencyGrid.Columns["rank"]!.FillWeight = 10;
        _efficiencyGrid.Columns["name"]!.FillWeight = 30;
        _efficiencyGrid.Columns["damage"]!.FillWeight = 22;
        _efficiencyGrid.Columns["delta"]!.FillWeight = 18;
        _efficiencyGrid.Columns["efficiency"]!.FillWeight = 20;
        _efficiencyGrid.Height = 172;

        substatCard.Controls.Add(subTitle);
        substatCard.Controls.Add(subHint);
        substatCard.Controls.Add(_optionGrid);
        substatCard.Controls.Add(efficiencyButton);
        substatCard.Controls.Add(_efficiencyNote);
        substatCard.Controls.Add(_efficiencyGrid);
        substatCard.Resize += (_, _) =>
        {
            var width = Math.Max(400, substatCard.ClientSize.Width - 36);
            subHint.Width = width;
            _optionGrid.Width = width;
            _efficiencyGrid.Width = width;
        };
        stack.Controls.Add(substatCard);

        foreach (var box in AllInputs()) box.TextChanged += (_, _) => Recalculate();
        Recalculate();
    }

    private static InputBox Field(string text = "") => new() { Text = text, Height = 36 };

    private static Label MetricValue() => new()
    {
        Dock = DockStyle.Fill,
        Text = "—",
        Font = Theme.Font(12f, FontStyle.Bold),
        ForeColor = Theme.Text,
        BackColor = Color.Transparent,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static Control MetricCell(string caption, Label value)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var label = new Label
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 20,
            Font = Theme.Font(8.3f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent
        };
        value.Dock = DockStyle.Fill;
        panel.Controls.Add(value);
        panel.Controls.Add(label);
        return panel;
    }

    private static Control FieldCell(string caption, InputBox box)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0, 0, 10, 8) };
        var label = new Label
        {
            Text = caption,
            AutoSize = true,
            Font = Theme.Font(8.3f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(0, 0)
        };
        box.Location = new Point(0, 22);
        box.Height = 36;
        box.Width = 180;
        panel.Controls.Add(label);
        panel.Controls.Add(box);
        panel.Resize += (_, _) => box.Width = Math.Max(80, panel.ClientSize.Width - 10);
        return panel;
    }

    private IEnumerable<InputBox> AllInputs()
    {
        yield return _baseAtk;
        yield return _atkPercent;
        yield return _flatAtk;
        yield return _elementBonus;
        yield return _damageBonus;
        yield return _skillCorrection;
        yield return _critRate;
        yield return _critDamage;
    }

    private DamageInputs ReadInputs() => new()
    {
        BaseAtk = Number(_baseAtk),
        AtkPercent = Number(_atkPercent),
        FlatAtk = Number(_flatAtk),
        ElementBonus = Number(_elementBonus),
        DamageBonus = Number(_damageBonus),
        SkillCorrection = _skillCorrection.Text.Trim().Length == 0 ? 1 : Number(_skillCorrection),
        CritRate = Number(_critRate),
        CritDamage = Number(_critDamage)
    };

    private DamageResult Current() => DamageCalculator.Compute(ReadInputs());

    private static double Number(InputBox box) =>
        double.TryParse(box.Text.Trim().Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture,
            out var value) && !double.IsNaN(value) && !double.IsInfinity(value)
            ? value
            : 0;

    private void Recalculate()
    {
        var result = Current();
        _damageValue.Text = result.Damage.ToString("#,0.##", CultureInfo.InvariantCulture);
        _atkValue.Text = result.FinalAtk.ToString("#,0.##", CultureInfo.InvariantCulture);
        _critValue.Text = result.CritExpectation.ToString("0.000##", CultureInfo.InvariantCulture);
        _nonCritValue.Text = result.NonCritDamage.ToString("#,0.##", CultureInfo.InvariantCulture);
        _critDamageValue.Text = result.CritDamage.ToString("#,0.##", CultureInfo.InvariantCulture);
        _critNote.Text = result.CritRateOvercap
            ? "치명타 확률이 100%를 초과해 C = 치피로 계산했습니다."
            : "일반 치명타 기대값 공식을 적용했습니다.";
        _critNote.ForeColor = result.CritRateOvercap ? Theme.Warning : Theme.TextFaint;
    }

    private void RecalculateEcho()
    {
        var before = Number(_echoBefore);
        var after = Number(_echoAfter);
        var result = DamageCalculator.ComputeEchoSwap(before, after);
        if (before <= 0)
        {
            _echoResult.Text = "—";
            _echoResult.ForeColor = Theme.TextMuted;
            _echoDetail.Text = "기존 데미지는 0보다 커야 합니다.";
            return;
        }

        _echoResult.Text = result.IncreaseText;
        _echoResult.ForeColor = result.IsIncrease ? Theme.Success : result.IncreasePercent < 0 ? Theme.Danger : Theme.TextMuted;
        _echoDetail.Text = $"기존 {before:#,0.##} → 교체 후 {after:#,0.##}";
    }

    private void RecalculateEfficiency()
    {
        var options = new List<SubstatOption>();
        foreach (DataGridViewRow row in _optionGrid.Rows)
        {
            if (row.IsNewRow) continue;
            var name = row.Cells["name"].Value?.ToString();
            if (string.IsNullOrWhiteSpace(name)) continue;
            options.Add(new SubstatOption
            {
                Name = name!,
                AtkPercent = CellNumber(row, "atkp"),
                FlatAtk = CellNumber(row, "flat"),
                ElementBonus = CellNumber(row, "element"),
                DamageBonus = CellNumber(row, "bonus"),
                SkillCorrection = CellNumber(row, "skill"),
                CritRate = CellNumber(row, "critrate"),
                CritDamage = CellNumber(row, "critdmg")
            });
        }

        var results = DamageCalculator.ComputeSubstatEfficiency(ReadInputs(), options);
        _efficiencyGrid.Rows.Clear();
        if (results.Count == 0)
        {
            _efficiencyNote.Text = "옵션 값을 입력해주세요.";
            return;
        }

        var rank = 1;
        foreach (var item in results)
        {
            var index = _efficiencyGrid.Rows.Add(
                rank++,
                item.Name,
                item.Damage.ToString("#,0.##", CultureInfo.InvariantCulture),
                (item.Delta >= 0 ? "+" : string.Empty) + item.Delta.ToString("#,0.##", CultureInfo.InvariantCulture),
                item.EfficiencyPercent.ToString("0.0", CultureInfo.InvariantCulture));
            if (item.IsBest)
            {
                _efficiencyGrid.Rows[index].DefaultCellStyle.ForeColor = Theme.Accent;
            }
            else
            {
                _efficiencyGrid.Rows[index].DefaultCellStyle.ForeColor = Theme.Text;
            }
        }

        var best = results[0];
        _efficiencyNote.Text = $"최대 증가 옵션: {best.Name} (+{best.Delta:#,0.##})";
        _efficiencyNote.ForeColor = Theme.TextMuted;
    }

    private static double CellNumber(DataGridViewRow row, string column)
    {
        var text = row.Cells[column].Value?.ToString()?.Trim().Replace(",", "") ?? string.Empty;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
               !double.IsNaN(value) && !double.IsInfinity(value)
            ? value
            : 0;
    }

    private static void AddOptionRows(DataGridView grid)
    {
        string[] names =
        {
            "공격력 %",
            "고정 공격력",
            "속성 피해 %",
            "피해 증가 %",
            "치명타 확률 %",
            "치명타 피해 %"
        };

        foreach (var name in names)
        {
            var index = grid.Rows.Add(name, "0", "0", "0", "0", "0", "0", "0");
            grid.Rows[index].Cells["name"].ReadOnly = true;
        }
    }

    private void ResetInputs()
    {
        foreach (var box in AllInputs()) box.Text = string.Empty;
        _skillCorrection.Text = "1";
        Recalculate();
    }
}
