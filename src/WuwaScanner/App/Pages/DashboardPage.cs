using WuwaScanner.App.Controls;
using WuwaScanner.Capture;
using WuwaScanner.Core.Models;

namespace WuwaScanner.App.Pages;

public sealed class DashboardPage : PageBase
{
    private readonly AppServices _services;
    private readonly MainForm _main;
    private readonly Label _statusTitle;
    private readonly Label _statusDetail;
    private readonly Label _lastScanLabel;
    private readonly StatusDot _statusDot;
    private readonly StatTile _totalTile;
    private readonly StatTile _todayTile;
    private readonly StatTile _successTile;
    private readonly StatTile _failedTile;
    private readonly DataGridView _recentGrid;

    public DashboardPage(AppServices services, MainForm main)
        : base("대시보드", "보관된 공명자와 최근 스캔 현황을 한눈에 확인합니다.")
    {
        _services = services;
        _main = main;

        var stack = new VerticalStack();
        Body.Controls.Add(stack);

        var banner = new CardPanel { Height = 108, Margin = new Padding(0, 0, 0, 14) };
        _statusDot = new StatusDot { Location = new Point(20, 24), Size = new Size(12, 12) };
        _statusTitle = new Label
        {
            AutoSize = true,
            Font = Theme.Font(11.5f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(42, 18)
        };
        _statusDetail = new Label
        {
            AutoSize = true,
            Font = Theme.Font(9f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(42, 46)
        };
        _lastScanLabel = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(42, 70)
        };

        var scanButton = new AccentButton
        {
            Text = "스캔 화면 열기",
            Primary = true,
            Width = 148,
            Height = 38
        };
        scanButton.Click += (_, _) => _main.NavigateTo("scanner");

        var collectionButton = new AccentButton
        {
            Text = "도감 보기",
            Width = 104,
            Height = 38
        };
        collectionButton.Click += (_, _) => _main.NavigateTo("collection");

        banner.Resize += (_, _) =>
        {
            scanButton.Location = new Point(Math.Max(20, banner.ClientSize.Width - 360), 33);
            collectionButton.Location = new Point(Math.Max(20, banner.ClientSize.Width - 196), 33);
        };

        banner.Controls.Add(_statusDot);
        banner.Controls.Add(_statusTitle);
        banner.Controls.Add(_statusDetail);
        banner.Controls.Add(_lastScanLabel);
        banner.Controls.Add(scanButton);
        banner.Controls.Add(collectionButton);
        stack.Controls.Add(banner);

        var kpiRow = new TableLayoutPanel
        {
            ColumnCount = 4,
            RowCount = 1,
            Height = 108,
            Margin = new Padding(0, 0, 0, 14)
        };
        for (var i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        kpiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _totalTile = new StatTile("보관된 공명자", "0", "이 PC에만 저장");
        _todayTile = new StatTile("오늘 스캔", "0", "마지막 스캔 기준");
        _successTile = new StatTile("누적 성공", "0", "저장 완료된 스캔");
        _failedTile = new StatTile("누적 실패", "0", "기존 데이터는 보존");
        _failedTile.ValueColor = Theme.TextMuted;
        var tiles = new[] { _totalTile, _todayTile, _successTile, _failedTile };
        for (var i = 0; i < tiles.Length; i++)
        {
            tiles[i].Dock = DockStyle.Fill;
            tiles[i].Margin = new Padding(0, 0, i == tiles.Length - 1 ? 0 : 12, 0);
            kpiRow.Controls.Add(tiles[i], i, 0);
        }

        stack.Controls.Add(kpiRow);

        var lower = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            Height = 336,
            Margin = new Padding(0, 0, 0, 14)
        };
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64f));
        lower.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
        lower.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var recentCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0) };
        var recentTitle = SectionLabel("최근 스캔");
        recentTitle.Location = new Point(18, 14);
        _recentGrid = new DataGridView { Location = new Point(18, 50), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
        GridStyle.Apply(_recentGrid);
        _recentGrid.Columns.Add("time", "시간");
        _recentGrid.Columns.Add("name", "공명자");
        _recentGrid.Columns.Add("mode", "모드");
        _recentGrid.Columns.Add("status", "상태");
        _recentGrid.Columns.Add("stats", "능력치");
        _recentGrid.Columns["time"]!.FillWeight = 24;
        _recentGrid.Columns["name"]!.FillWeight = 26;
        _recentGrid.Columns["mode"]!.FillWeight = 16;
        _recentGrid.Columns["status"]!.FillWeight = 14;
        _recentGrid.Columns["stats"]!.FillWeight = 12;
        recentCard.Controls.Add(recentTitle);
        recentCard.Controls.Add(_recentGrid);
        recentCard.Resize += (_, _) => LayoutRecent(recentCard);
        lower.Controls.Add(recentCard, 0, 0);

        var actionsCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var actionsTitle = SectionLabel("빠른 작업");
        actionsTitle.Location = new Point(18, 14);
        var actionsText = new Label
        {
            Text = "게임에서 캐릭터 → 상세 정보 화면을 연 뒤 스캔하세요.",
            AutoSize = false,
            Font = Theme.Font(9f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 48),
            Size = new Size(250, 44)
        };

        var manual = new AccentButton
        {
            Text = "수동 스캔",
            Primary = true,
            Height = 40,
            Location = new Point(18, 100),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        manual.Click += (_, _) => _main.NavigateTo("scanner");

        var calculator = new AccentButton
        {
            Text = "피해 계산기",
            Height = 40,
            Location = new Point(18, 148),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        calculator.Click += (_, _) => _main.NavigateTo("calculator");

        var history = new AccentButton
        {
            Text = "기록 자세히 보기",
            Height = 40,
            Location = new Point(18, 196),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        history.Click += (_, _) => _main.NavigateTo("history");

        var note = new Label
        {
            Text = "자동 보조 수집은 사용자가 직접\n공명자를 전환할 때만 동작합니다.",
            AutoSize = false,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 250),
            Size = new Size(250, 44)
        };

        actionsCard.Controls.Add(actionsTitle);
        actionsCard.Controls.Add(actionsText);
        actionsCard.Controls.Add(manual);
        actionsCard.Controls.Add(calculator);
        actionsCard.Controls.Add(history);
        actionsCard.Controls.Add(note);
        actionsCard.Resize += (_, _) =>
        {
            var width = actionsCard.ClientSize.Width - 36;
            manual.Width = calculator.Width = history.Width = Math.Max(80, width);
            actionsText.Width = Math.Max(100, width);
            note.Width = Math.Max(100, width);
        };
        lower.Controls.Add(actionsCard, 1, 0);

        stack.Controls.Add(lower);
    }

    private static void LayoutRecent(CardPanel card)
    {
        foreach (Control child in card.Controls)
        {
            if (child is DataGridView grid)
            {
                grid.SetBounds(18, 50, Math.Max(100, card.ClientSize.Width - 36),
                    Math.Max(100, card.ClientSize.Height - 68));
            }
        }
    }

    public override void OnActivated()
    {
        try
        {
            var dashboard = _services.Repository.GetDashboard();
            _totalTile.SetValue(dashboard.TotalResonators.ToString("N0"));
            _todayTile.SetValue(dashboard.ScannedToday.ToString("N0"));
            _successTile.SetValue(dashboard.SuccessCount.ToString("N0"));
            _failedTile.SetValue(dashboard.FailedCount.ToString("N0"));

            var status = _services.Scanner.GetGameStatus();
            _statusDot.DotColor = status.State switch
            {
                GameConnectionState.RunningForeground => Theme.Success,
                GameConnectionState.RunningBackground or GameConnectionState.Minimized => Theme.Warning,
                _ => Theme.TextFaint
            };
            _statusTitle.Text = status.State switch
            {
                GameConnectionState.RunningForeground => "명조가 연결되어 있습니다",
                GameConnectionState.RunningBackground => "명조가 실행 중입니다",
                GameConnectionState.Minimized => "명조 창이 최소화되어 있습니다",
                _ => "명조 실행을 기다리는 중입니다"
            };
            _statusDetail.Text = status.Message;
            _lastScanLabel.Text = dashboard.LastScanAt is null
                ? "아직 저장된 스캔이 없습니다."
                : $"마지막 스캔: {dashboard.LastScanName ?? "알 수 없음"} · {dashboard.LastScanAt.Value:yyyy-MM-dd HH:mm}";

            _recentGrid.Rows.Clear();
            foreach (var entry in _services.Repository.GetHistory(7))
            {
                var index = _recentGrid.Rows.Add(
                    entry.ScannedAt.ToString("MM-dd HH:mm"),
                    entry.ResonatorName,
                    entry.Mode switch { "automatic" => "자동", "manual" => "수동", "edit" => "편집", _ => entry.Mode },
                    entry.IsSuccess ? "성공" : "실패",
                    entry.IsSuccess ? $"{entry.StatsFound}개" : "-");
                _recentGrid.Rows[index].DefaultCellStyle.ForeColor =
                    entry.IsSuccess ? Theme.Text : Theme.Danger;
            }
        }
        catch (Exception ex)
        {
            _statusTitle.Text = "현황을 불러오지 못했습니다";
            _statusDetail.Text = ex.Message;
        }
    }
}
