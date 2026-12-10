using WuwaScanner.App.Controls;
using WuwaScanner.Core.Models;

namespace WuwaScanner.App.Pages;

public sealed class CollectionPage : PageBase
{
    private readonly AppServices _services;
    private readonly MainForm _main;
    private readonly InputBox _search;
    private readonly DarkComboBox _element;
    private readonly DarkComboBox _sort;
    private readonly Label _countLabel;
    private readonly FlowLayoutPanel _flow;
    private readonly Panel _toolbar;
    private readonly AccentButton _addButton;
    private bool _loading;

    public CollectionPage(AppServices services, MainForm main)
        : base("공명자 도감", "스캔으로 저장된 공명자를 확인하고 직접 수정할 수 있습니다.")
    {
        _services = services;
        _main = main;

        _flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 6, 0, 6),
            Margin = Padding.Empty
        };

        _toolbar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Theme.Background };

        _search = new InputBox
        {
            Width = 250,
            Height = 36,
            Location = new Point(0, 8),
            PlaceholderText = "이름으로 검색"
        };
        _search.TextChanged += (_, _) =>
        {
            if (!_loading) Reload();
        };

        _element = new DarkComboBox { Width = 122, Location = new Point(262, 12) };
        _element.Items.AddRange(new object[] { "모든 속성", "응결", "용융", "전도", "기류", "회절", "인멸" });
        _element.SelectedIndex = 0;
        _element.SelectedIndexChanged += (_, _) => Reload();

        _sort = new DarkComboBox { Width = 132, Location = new Point(394, 12) };
        _sort.Items.AddRange(new object[] { "이름순", "최근 스캔순", "레벨 높은순" });
        _sort.SelectedIndex = 0;
        _sort.SelectedIndexChanged += (_, _) => Reload();

        _countLabel = new Label
        {
            AutoSize = true,
            Font = Theme.Font(9f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(538, 19)
        };

        _addButton = new AccentButton { Text = "직접 추가", Width = 110, Height = 36, Primary = true };
        _addButton.Click += (_, _) => _main.OpenResonator(null);

        _toolbar.Controls.Add(_search);
        _toolbar.Controls.Add(_element);
        _toolbar.Controls.Add(_sort);
        _toolbar.Controls.Add(_countLabel);
        _toolbar.Controls.Add(_addButton);
        _toolbar.Resize += (_, _) =>
        {
            _addButton.Location = new Point(Math.Max(540, _toolbar.ClientSize.Width - _addButton.Width), 8);
            _countLabel.Location = new Point(538, 19);
        };

        Body.Controls.Add(_flow);
        Body.Controls.Add(_toolbar);
        Body.Resize += (_, _) => ResizeFlow();
    }

    private void ResizeFlow()
    {
        var scrollbar = Body.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + 4 : 0;
        _flow.Width = Math.Max(200, Body.ClientSize.Width - scrollbar - 2);
    }

    public override void OnActivated()
    {
        Reload();
    }

    private void Reload()
    {
        try
        {
            _loading = true;
            ResizeFlow();
            _flow.SuspendLayout();
            _flow.Controls.Clear();

            var records = _services.Repository.GetAll();
            var query = TextUtil.NameKey(_search.Text);
            var element = _element.SelectedIndex <= 0 ? null : _element.SelectedItem?.ToString();

            IEnumerable<ResonatorRecord> filtered = records;
            if (query.Length > 0)
            {
                filtered = filtered.Where(r =>
                    TextUtil.NameKey(r.Name).Contains(query, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(element))
            {
                filtered = filtered.Where(r =>
                    string.Equals(r.Element, element, StringComparison.OrdinalIgnoreCase));
            }

            filtered = _sort.SelectedIndex switch
            {
                1 => filtered.OrderByDescending(r => r.LastScannedAt ?? DateTime.MinValue),
                2 => filtered.OrderByDescending(r => r.Level ?? 0).ThenBy(r => r.Name),
                _ => filtered.OrderBy(r => r.Name, StringComparer.CurrentCulture)
            };

            var list = filtered.ToList();
            _countLabel.Text = $"총 {list.Count}명";

            if (list.Count == 0)
            {
                _flow.Controls.Add(BuildEmptyState(records.Count == 0));
            }
            else
            {
                foreach (var record in list) _flow.Controls.Add(BuildCard(record));
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(FindForm(), ex.Message, "공명자 목록", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _flow.ResumeLayout();
            _loading = false;
        }
    }

    private Control BuildEmptyState(bool completelyEmpty)
    {
        var panel = new Panel
        {
            Width = Math.Max(420, _flow.Width - 20),
            Height = 220,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 30, 0, 0)
        };
        var title = new Label
        {
            Text = completelyEmpty ? "아직 보관된 공명자가 없습니다" : "조건에 맞는 공명자가 없습니다",
            AutoSize = true,
            Font = Theme.Font(13f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(4, 40)
        };
        var detail = new Label
        {
            Text = completelyEmpty
                ? "스캔 화면에서 캐릭터 상세 정보를 인식하거나,\n오른쪽 위의 '직접 추가'로 기록을 만들 수 있습니다."
                : "검색어나 속성 필터를 바꿔보세요.",
            AutoSize = true,
            Font = Theme.Font(9.5f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(6, 78)
        };
        panel.Controls.Add(title);
        panel.Controls.Add(detail);
        return panel;
    }

    private Control BuildCard(ResonatorRecord record)
    {
        var card = new CardPanel
        {
            Width = 248,
            Height = 152,
            Margin = new Padding(0, 0, 14, 14),
            Padding = new Padding(0),
            Cursor = Cursors.Hand
        };

        var accent = ElementInfo.ColorFor(record.Element);
        var portrait = new PortraitView
        {
            Location = new Point(16, 16),
            Size = new Size(64, 64),
            Radius = 14
        };
        portrait.SetContent(_services.Paths.ResolveStoredPath(record.PortraitPath), record.Name, accent);

        var name = new Label
        {
            Text = record.Name,
            AutoSize = false,
            Font = Theme.Font(11f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(92, 16),
            Size = new Size(140, 24),
            AutoEllipsis = true
        };

        var pill = new Pill(record.Element ?? "미지정", accent) { Location = new Point(92, 42) };

        var level = new Label
        {
            Text = record.Level is null ? "레벨 미확인" : $"Lv. {record.Level}",
            AutoSize = true,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(92, 72)
        };

        var weapon = new Label
        {
            Text = $"{record.WeaponType ?? "무기 미지정"} · 공명 {record.ResonanceChain?.ToString() ?? "-"}",
            AutoSize = true,
            Font = Theme.Font(8.3f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(92, 92)
        };

        var atk = record.GetStatDisplay(StatCatalog.Atk.Key) ?? "—";
        var critRate = record.GetStatDisplay(StatCatalog.CritRate.Key) ?? "—";
        var critDmg = record.GetStatDisplay(StatCatalog.CritDmg.Key) ?? "—";
        var stats = new Label
        {
            Text = $"공격력 {atk}   치확 {critRate}\n치피 {critDmg}",
            AutoSize = false,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(16, 96),
            Size = new Size(212, 42)
        };

        card.Controls.Add(portrait);
        card.Controls.Add(name);
        card.Controls.Add(pill);
        card.Controls.Add(level);
        card.Controls.Add(weapon);
        card.Controls.Add(stats);

        void Open(object? sender, EventArgs e) => _main.OpenResonator(record.Id);
        card.Click += Open;
        foreach (Control child in card.Controls)
        {
            child.Cursor = Cursors.Hand;
            child.Click += Open;
        }

        card.MouseEnter += (_, _) => { card.FillColor = Theme.CardHover; card.Invalidate(); };
        card.MouseLeave += (_, _) => { card.FillColor = Theme.Card; card.Invalidate(); };
        return card;
    }
}
