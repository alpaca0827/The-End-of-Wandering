using WuwaScanner.App.Controls;
using WuwaScanner.App.Pages;
using WuwaScanner.Capture;
using WuwaScanner.Core.Logging;

namespace WuwaScanner.App;

public sealed class MainForm : Form
{
    private readonly AppServices _services;
    private readonly Panel _content;
    private readonly Dictionary<string, Control> _pages = new();
    private readonly Dictionary<string, NavButton> _navButtons = new();
    private readonly StatusDot _gameDot;
    private readonly Label _gameStatusLabel;
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _statusTimer;
    private string _currentPage = "dashboard";

    private static readonly (string Key, string Title)[] Navigation =
    {
        ("dashboard", "대시보드"),
        ("collection", "공명자 도감"),
        ("scanner", "스캔"),
        ("calculator", "피해 계산기"),
        ("history", "스캔 기록"),
        ("data", "데이터 관리"),
        ("settings", "설정")
    };

    public MainForm(AppServices services)
    {
        _services = services;
        Text = "The End of Wandering";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1380, 880);
        MinimumSize = new Size(1120, 720);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        DoubleBuffered = true;
        KeyPreview = true;

        _content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            Padding = new Padding(30, 18, 30, 20)
        };

        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 224,
            BackColor = Theme.Sidebar
        };

        Controls.Add(_content);
        Controls.Add(sidebar);

        var logoPanel = new Panel { Dock = DockStyle.Top, Height = 118, BackColor = Theme.Sidebar };
        var logo = new Label
        {
            Text = "THE END",
            AutoSize = true,
            Font = Theme.Font(16f, FontStyle.Bold),
            ForeColor = Theme.Accent,
            BackColor = Color.Transparent,
            Location = new Point(20, 26)
        };
        var logo2 = new Label
        {
            Text = "OF WANDERING",
            AutoSize = true,
            Font = Theme.Font(13f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(20, 52)
        };
        var logoSub = new Label
        {
            Text = "명조 공명자 아카이브",
            AutoSize = true,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(21, 82)
        };
        logoPanel.Controls.Add(logo);
        logoPanel.Controls.Add(logo2);
        logoPanel.Controls.Add(logoSub);

        var navFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = Navigation.Length * 46 + 6,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(14, 0, 14, 0)
        };

        foreach (var (key, title) in Navigation)
        {
            var button = new NavButton(title)
            {
                Width = 196,
                Height = 40,
                Margin = new Padding(0, 2, 0, 2),
                Tag = key
            };
            button.Click += (_, _) => NavigateTo(key);
            _navButtons[key] = button;
            navFlow.Controls.Add(button);
        }

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 148, BackColor = Theme.Sidebar };
        var safety = new CardPanel
        {
            Location = new Point(14, 4),
            Size = new Size(196, 92),
            Padding = new Padding(12),
            FillColor = Theme.Surface,
            BorderColor = Theme.BorderSoft,
            Radius = 10
        };
        var safetyTitle = new Label
        {
            Text = "읽기 전용 도우미",
            AutoSize = true,
            Font = Theme.Font(9f, FontStyle.Bold),
            ForeColor = Theme.Accent,
            BackColor = Color.Transparent,
            Location = new Point(12, 10)
        };
        var safetyText = new Label
        {
            Text = "게임 파일과 메모리를\n수정하지 않습니다.",
            AutoSize = true,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(12, 34)
        };
        safety.Controls.Add(safetyTitle);
        safety.Controls.Add(safetyText);

        _gameDot = new StatusDot { Location = new Point(18, 118) };
        _gameStatusLabel = new Label
        {
            Text = "게임 상태 확인 중",
            AutoSize = true,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(36, 112)
        };
        bottom.Controls.Add(safety);
        bottom.Controls.Add(_gameDot);
        bottom.Controls.Add(_gameStatusLabel);

        sidebar.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar });
        sidebar.Controls.Add(bottom);
        sidebar.Controls.Add(navFlow);
        sidebar.Controls.Add(logoPanel);

        _statusTimer = new System.Windows.Forms.Timer { Interval = 3500 };
        _statusTimer.Tick += (_, _) => RefreshGameStatus();
        _statusTimer.Start();

        Shown += (_, _) =>
        {
            RefreshGameStatus();
            NavigateTo(_currentPage);
        };

        FormClosing += (_, _) =>
        {
            _statusTimer.Stop();
            _services.Scanner.StopMonitoring();
        };
    }

    public AppServices Services => _services;

    public void NavigateTo(string key)
    {
        if (!_pages.TryGetValue(key, out var page))
        {
            page = CreatePage(key);
            page.Dock = DockStyle.Fill;
            _pages[key] = page;
            _content.Controls.Add(page);
        }

        _currentPage = key;
        foreach (var pair in _pages) pair.Value.Visible = pair.Key == key;
        page.Visible = true;
        page.BringToFront();

        foreach (var pair in _navButtons) pair.Value.Active = pair.Key == key;
        foreach (var pair in _navButtons) pair.Value.Invalidate();

        if (page is PageBase pageBase) pageBase.OnActivated();
        AppLog.Debug($"페이지 전환: {key}");
    }

    public void RefreshCurrentPage()
    {
        if (_pages.TryGetValue(_currentPage, out var page) && page is PageBase pageBase)
        {
            pageBase.OnActivated();
        }
    }

    public void OpenResonator(long? resonatorId)
    {
        using var form = new ResonatorDetailForm(_services, resonatorId);
        form.ShowDialog(this);
        if (form.Saved)
        {
            RefreshPage("collection");
            RefreshPage("dashboard");
            RefreshPage("history");
        }
    }

    public void RefreshPageFromScanner()
    {
        RefreshPage("dashboard");
        RefreshPage("collection");
    }

    private void RefreshPage(string key)
    {
        if (_pages.TryGetValue(key, out var page) && page is PageBase pageBase)
        {
            pageBase.OnActivated();
        }
    }

    private Control CreatePage(string key) => key switch
    {
        "dashboard" => new DashboardPage(_services, this),
        "collection" => new CollectionPage(_services, this),
        "scanner" => new ScannerPage(_services, this),
        "calculator" => new DamageCalculatorPage(_services),
        "history" => new HistoryPage(_services),
        "data" => new DataPage(_services, this),
        "settings" => new SettingsPage(_services),
        _ => new DashboardPage(_services, this)
    };

    private void RefreshGameStatus()
    {
        try
        {
            var status = _services.Scanner.GetGameStatus();
            var (color, text) = status.State switch
            {
                GameConnectionState.RunningForeground => (Theme.Success, "게임 연결됨 · 캡처 가능"),
                GameConnectionState.RunningBackground => (Theme.Warning, "게임 실행 중 · 창 전환 필요"),
                GameConnectionState.Minimized => (Theme.Warning, "게임 창 최소화됨"),
                _ => (Theme.TextFaint, "게임 실행 대기 중")
            };
            _gameDot.DotColor = color;
            _gameStatusLabel.Text = text;
            _toolTip.SetToolTip(_gameStatusLabel, status.Message);
        }
        catch
        {
            _gameDot.DotColor = Theme.TextFaint;
            _gameStatusLabel.Text = "게임 상태 확인 불가";
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyDarkTitleBar(this);
    }
}
