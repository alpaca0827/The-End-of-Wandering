using WuwaScanner.App.Controls;
using WuwaScanner.Capture;
using WuwaScanner.Core.Models;
using WuwaScanner.Core.Services;

namespace WuwaScanner.App.Pages;

public sealed class ScannerPage : PageBase
{
    private readonly AppServices _services;
    private readonly MainForm _main;
    private readonly PictureBox _preview;
    private readonly Label _previewHint;
    private readonly StatusDot _gameDot;
    private readonly Label _gameLabel;
    private readonly Label _statusLabel;
    private readonly AccentButton _scanButton;
    private readonly AccentButton _activateButton;
    private readonly AccentButton _saveButton;
    private readonly AccentButton _clearButton;
    private readonly InputBox _nameInput;
    private readonly InputBox _levelInput;
    private readonly DarkComboBox _elementCombo;
    private readonly DarkComboBox _weaponCombo;
    private readonly Label _resultSummary;
    private readonly Label _resultConfidence;
    private readonly FlowLayoutPanel _statsFlow;
    private readonly Label _statsEmpty;
    private readonly Label _autoMessage;
    private readonly Label _autoCounters;
    private readonly TextBox _autoLog;
    private readonly AccentButton _autoStart;
    private readonly AccentButton _autoPause;
    private readonly AccentButton _autoStop;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Dictionary<string, (StatValue Stat, InputBox Box)> _editors = new(StringComparer.OrdinalIgnoreCase);
    private ScanResult? _result;
    private int _scanGeneration;
    private AutoScanState _autoState = AutoScanState.Stopped;

    public ScannerPage(AppServices services, MainForm main)
        : base("스캔", "게임 화면을 읽기 전용으로 캡처해 공명자 정보를 기록합니다.")
    {
        _services = services;
        _main = main;
        Body.AutoScroll = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Background,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 14, 0),
            BackColor = Theme.Background
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 238f));

        var previewCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
        var previewHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(7, 9, 12) };

        _preview = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(7, 9, 12)
        };
        _previewHint = new Label
        {
            Text = "게임 화면을 앞으로 가져오면\n미리보기가 표시됩니다.",
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill,
            Font = Theme.Font(9.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent
        };
        previewHost.Controls.Add(_preview);
        previewHost.Controls.Add(_previewHint);
        _previewHint.BringToFront();

        var previewHeader = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Card };
        _gameDot = new StatusDot { Location = new Point(2, 16), Size = new Size(10, 10) };
        _gameLabel = new Label
        {
            AutoSize = true,
            Font = Theme.Font(9f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 11)
        };
        _statusLabel = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 27)
        };

        _activateButton = new AccentButton { Text = "게임 창 앞으로", Width = 118, Height = 32 };
        _activateButton.Click += (_, _) =>
        {
            if (!_services.Scanner.ActivateGameWindow())
            {
                SetStatus("게임 창을 찾지 못했습니다.", Theme.Warning);
            }
        };

        _scanButton = new AccentButton { Text = "지금 스캔", Primary = true, Width = 104, Height = 32 };
        _scanButton.Click += ScanClicked;

        previewHeader.Controls.Add(_gameDot);
        previewHeader.Controls.Add(_gameLabel);
        previewHeader.Controls.Add(_statusLabel);
        previewHeader.Controls.Add(_activateButton);
        previewHeader.Controls.Add(_scanButton);
        previewCard.Resize += (_, _) =>
        {
            _scanButton.Location = new Point(Math.Max(120, previewCard.ClientSize.Width - 122), 6);
            _activateButton.Location = new Point(Math.Max(10, previewCard.ClientSize.Width - 252), 6);
            _gameLabel.MaximumSize = new Size(Math.Max(80, previewCard.ClientSize.Width - 280), 0);
        };
        previewCard.Controls.Add(previewHost);
        previewCard.Controls.Add(previewHeader);
        left.Controls.Add(previewCard, 0, 0);

        var autoCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var autoTitle = SectionLabel("자동 보조 수집");
        autoTitle.Location = new Point(18, 14);
        var autoDesc = new Label
        {
            Text = "게임을 직접 조작해 공명자를 전환하면, 화면이 멈춘 뒤 자동으로 인식합니다.\n입력 자동화나 게임 조작은 하지 않습니다.",
            AutoSize = false,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 40),
            Size = new Size(420, 38)
        };

        var autoButtons = new FlowLayoutPanel
        {
            Location = new Point(16, 82),
            Height = 34,
            Width = 360,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };
        _autoStart = new AccentButton { Text = "시작", Primary = true, Width = 78, Height = 32, Margin = new Padding(0, 0, 8, 0) };
        _autoPause = new AccentButton { Text = "일시정지", Width = 88, Height = 32, Enabled = false, Margin = new Padding(0, 0, 8, 0) };
        _autoStop = new AccentButton { Text = "중지", Width = 78, Height = 32, Enabled = false, Margin = new Padding(0) };
        _autoStart.Click += (_, _) =>
        {
            _services.Scanner.StartAutoScan();
            _services.Scanner.AllowRetryCurrentScreen();
            _autoState = AutoScanState.Watching;
            UpdateAutoButtons();
            AppendLog("자동 보조 수집을 시작했습니다.");
        };
        _autoPause.Click += (_, _) =>
        {
            if (_autoState == AutoScanState.Paused)
            {
                _services.Scanner.ResumeAutoScan();
                AppendLog("자동 보조 수집을 재개했습니다.");
            }
            else
            {
                _services.Scanner.PauseAutoScan();
                AppendLog("자동 보조 수집을 일시정지했습니다.");
            }

            UpdateAutoButtons();
        };
        _autoStop.Click += (_, _) =>
        {
            _services.Scanner.StopAutoScan();
            _autoState = AutoScanState.Stopped;
            UpdateAutoButtons();
            AppendLog("자동 보조 수집을 중지했습니다.");
        };
        autoButtons.Controls.Add(_autoStart);
        autoButtons.Controls.Add(_autoPause);
        autoButtons.Controls.Add(_autoStop);

        _autoMessage = new Label
        {
            AutoSize = false,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.Accent,
            BackColor = Color.Transparent,
            Location = new Point(18, 122),
            Size = new Size(420, 20)
        };
        _autoCounters = new Label
        {
            AutoSize = false,
            Font = Theme.Font(8.4f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 144),
            Size = new Size(420, 18)
        };
        _autoLog = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextMuted,
            Font = Theme.Font(8.3f),
            Location = new Point(18, 168),
            Size = new Size(420, 54)
        };

        autoCard.Controls.Add(autoTitle);
        autoCard.Controls.Add(autoDesc);
        autoCard.Controls.Add(autoButtons);
        autoCard.Controls.Add(_autoMessage);
        autoCard.Controls.Add(_autoCounters);
        autoCard.Controls.Add(_autoLog);
        autoCard.Resize += (_, _) =>
        {
            var width = Math.Max(160, autoCard.ClientSize.Width - 36);
            autoDesc.Width = width;
            _autoMessage.Width = width;
            _autoCounters.Width = width;
            _autoLog.Width = width;
            _autoLog.Height = Math.Max(40, autoCard.ClientSize.Height - 186);
            autoCard.Invalidate();
        };
        left.Controls.Add(autoCard, 0, 1);

        var resultCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };

        var resultHeader = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Card };
        var resultTitle = SectionLabel("스캔 결과");
        resultTitle.Location = new Point(0, 2);
        _resultConfidence = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(0, 4)
        };
        resultHeader.Controls.Add(resultTitle);
        resultHeader.Controls.Add(_resultConfidence);
        resultHeader.Resize += (_, _) =>
        {
            _resultConfidence.Location = new Point(Math.Max(0, resultHeader.ClientSize.Width - _resultConfidence.Width), 4);
        };

        var fields = new Panel { Dock = DockStyle.Top, Height = 128, BackColor = Theme.Card };

        var nameLabel = FieldLabel("공명자 이름");
        nameLabel.Location = new Point(0, 2);
        _nameInput = new InputBox { Location = new Point(0, 22), Height = 36, PlaceholderText = "이름" };
        _nameInput.TextChanged += (_, _) => UpdateSaveState();

        var elementLabel = FieldLabel("속성");
        elementLabel.Location = new Point(0, 66);
        _elementCombo = new DarkComboBox { Location = new Point(0, 86), Height = 30 };
        _elementCombo.Items.AddRange(new object[] { "미지정", "응결", "용융", "전도", "기류", "회절", "인멸" });
        _elementCombo.SelectedIndex = 0;

        var weaponLabel = FieldLabel("무기");
        weaponLabel.Location = new Point(120, 66);
        _weaponCombo = new DarkComboBox { Location = new Point(120, 86), Height = 30 };
        _weaponCombo.Items.AddRange(new object[] { "미지정", "대검", "직검", "권총", "권갑", "증폭기" });
        _weaponCombo.SelectedIndex = 0;

        var levelLabel = FieldLabel("레벨");
        levelLabel.Location = new Point(258, 66);
        _levelInput = new InputBox { Location = new Point(258, 86), Width = 74, Height = 32, PlaceholderText = "90" };

        fields.Controls.Add(nameLabel);
        fields.Controls.Add(_nameInput);
        fields.Controls.Add(elementLabel);
        fields.Controls.Add(_elementCombo);
        fields.Controls.Add(weaponLabel);
        fields.Controls.Add(_weaponCombo);
        fields.Controls.Add(levelLabel);
        fields.Controls.Add(_levelInput);
        fields.Resize += (_, _) =>
        {
            var width = Math.Max(220, fields.ClientSize.Width);
            _nameInput.Width = width;
            _elementCombo.Width = Math.Max(82, (int)(width * 0.30));
            _weaponCombo.Width = Math.Max(82, (int)(width * 0.30));
            _weaponCombo.Left = _elementCombo.Right + 12;
            _levelInput.Left = _weaponCombo.Right + 12;
            _levelInput.Width = Math.Max(54, width - _levelInput.Left);
            weaponLabel.Left = _weaponCombo.Left;
            levelLabel.Left = _levelInput.Left;
        };

        _resultSummary = new Label
        {
            Dock = DockStyle.Top,
            Height = 38,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Card,
            Padding = new Padding(2, 2, 2, 0)
        };

        var statsHeader = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Theme.Card };
        var statsLabel = new Label
        {
            Text = "능력치 (값을 직접 수정할 수 있습니다)",
            AutoSize = true,
            Font = Theme.Font(8.8f, FontStyle.Bold),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(0, 6)
        };
        statsHeader.Controls.Add(statsLabel);

        _statsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Card,
            Padding = new Padding(0, 2, 0, 2)
        };
        _statsFlow.Resize += (_, _) =>
        {
            var width = Math.Max(120, _statsFlow.ClientSize.Width - 22);
            foreach (Control child in _statsFlow.Controls)
            {
                if (child is Panel row) row.Width = width;
            }
        };
        _statsEmpty = new Label
        {
            Text = "왼쪽 위의 '지금 스캔'을 누르면\n인식된 능력치가 여기에 표시됩니다.",
            AutoSize = false,
            Size = new Size(320, 70),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.Font(9f),
            ForeColor = Theme.TextFaint,
            BackColor = Theme.Card
        };
        _statsFlow.Controls.Add(_statsEmpty);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Theme.Card };
        _clearButton = new AccentButton { Text = "결과 비우기", Width = 108, Height = 36, Enabled = false };
        _clearButton.Click += (_, _) => ClearResult();
        _saveButton = new AccentButton { Text = "저장", Primary = true, Width = 104, Height = 36, Enabled = false };
        _saveButton.Click += SaveClicked;
        footer.Controls.Add(_clearButton);
        footer.Controls.Add(_saveButton);
        footer.Resize += (_, _) =>
        {
            _saveButton.Location = new Point(Math.Max(0, footer.ClientSize.Width - _saveButton.Width), 8);
            _clearButton.Location = new Point(Math.Max(0, _saveButton.Left - _clearButton.Width - 8), 8);
        };

        resultCard.Controls.Add(_statsFlow);
        resultCard.Controls.Add(footer);
        resultCard.Controls.Add(statsHeader);
        resultCard.Controls.Add(_resultSummary);
        resultCard.Controls.Add(fields);
        resultCard.Controls.Add(resultHeader);

        layout.Controls.Add(left, 0, 0);
        layout.Controls.Add(resultCard, 1, 0);
        Body.Controls.Add(layout);

        _timer = new System.Windows.Forms.Timer { Interval = 1200 };
        _timer.Tick += (_, _) => UpdateLiveView();
        _services.Scanner.ProgressChanged += OnAutoProgress;
        _services.Scanner.AutoScanUpdated += OnAutoUpdated;
        AppendLog("스캔 화면이 준비되었습니다.");

        SetStatus("게임 화면을 확인하는 중입니다.", Theme.TextFaint);
        ClearResult();
    }

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.Font(8.4f),
        ForeColor = Theme.TextMuted,
        BackColor = Color.Transparent
    };

    public override void OnActivated()
    {
        _timer.Start();
        _services.Scanner.StartMonitoring();
        RefreshGameState();
        UpdateLiveView();
        UpdateAutoButtons();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) _timer.Start();
        else _timer.Stop();
    }

    private void RefreshGameState()
    {
        try
        {
            var status = _services.Scanner.GetGameStatus();
            _gameDot.DotColor = status.State switch
            {
                GameConnectionState.RunningForeground => Theme.Success,
                GameConnectionState.RunningBackground or GameConnectionState.Minimized => Theme.Warning,
                _ => Theme.TextFaint
            };
            _gameLabel.Text = status.State switch
            {
                GameConnectionState.RunningForeground => "게임 연결됨 · 캡처 가능",
                GameConnectionState.RunningBackground => "게임 실행 중 · 창을 앞으로 가져오세요",
                GameConnectionState.Minimized => "게임 창이 최소화되어 있습니다",
                _ => "명조 실행 대기 중"
            };
            _scanButton.Enabled = status.IsRunning;
        }
        catch (Exception ex)
        {
            _gameDot.DotColor = Theme.Danger;
            _gameLabel.Text = "게임 상태를 확인하지 못했습니다";
            SetStatus(ex.Message, Theme.Danger);
        }
    }

    private void UpdateLiveView()
    {
        try
        {
            RefreshGameState();
            var frame = _services.Scanner.GetLatestFrame();
            if (frame is null)
            {
                _previewHint.Visible = true;
                return;
            }

            var old = _preview.Image;
            _preview.Image = frame.Image;
            old?.Dispose();
            _previewHint.Visible = false;
        }
        catch
        {
            // A preview problem must never interrupt scanning.
        }
    }

    private async void ScanClicked(object? sender, EventArgs e)
    {
        var generation = ++_scanGeneration;
        _scanButton.Enabled = false;
        _scanButton.Text = "인식 중...";
        SetStatus("화면을 읽고 있습니다. 잠시만 기다려주세요.", Theme.Accent);

        try
        {
            var result = await _services.Scanner.AnalyzeCurrentAsync(CancellationToken.None);
            if (generation != _scanGeneration) return;
            if (result is null)
            {
                SetStatus("캡처할 게임 화면이 없습니다. 게임을 실행하고 화면을 앞으로 가져와주세요.", Theme.Warning);
                return;
            }

            _result?.Dispose();
            _result = result;
            PopulateResult(result.Analysis);
            SetStatus(result.Analysis.IsResonatorScreen
                ? "인식이 끝났습니다. 값을 확인한 뒤 저장하세요."
                : "공명자 상세 화면이 아닌 것 같습니다. 화면을 확인해주세요.",
                result.Analysis.IsResonatorScreen ? Theme.Success : Theme.Warning);
        }
        catch (Exception ex)
        {
            SetStatus("스캔 중 오류: " + ex.Message, Theme.Danger);
        }
        finally
        {
            _scanButton.Text = "지금 스캔";
            _scanButton.Enabled = true;
            RefreshGameState();
        }
    }

    private void PopulateResult(ScanAnalysis analysis)
    {
        _nameInput.Text = analysis.Name ?? string.Empty;
        SelectCombo(_elementCombo, analysis.Element);
        SelectCombo(_weaponCombo, analysis.WeaponType);
        _levelInput.Text = analysis.Level?.ToString() ?? string.Empty;

        _statsFlow.SuspendLayout();
        DetachStatRows();
        _editors.Clear();

        var stats = analysis.Stats.Values
            .OrderBy(s => StatCatalog.Find(s.Key)?.Category ?? StatCategory.Other)
            .ThenBy(s => s.Label, StringComparer.CurrentCulture)
            .ToList();

        if (stats.Count == 0)
        {
            _statsFlow.Controls.Add(_statsEmpty);
        }
        else
        {
            foreach (var stat in stats) AddStatRow(stat);
        }

        _statsFlow.ResumeLayout();
        _resultSummary.Text = analysis.Warnings.Count > 0
            ? string.Join("  ·  ", analysis.Warnings.Take(2))
            : analysis.Summary;
        _resultSummary.ForeColor = analysis.Warnings.Count > 0 ? Theme.Warning : Theme.TextMuted;
        _resultConfidence.Text = $"신뢰도 {analysis.Confidence:P0}";
        _resultConfidence.ForeColor = analysis.Confidence >= 0.7
            ? Theme.Success
            : analysis.Confidence >= 0.5 ? Theme.Warning : Theme.Danger;
        _clearButton.Enabled = true;

        if (!analysis.IsResonatorScreen)
        {
            _resultSummary.Text = analysis.FailureReason ?? "공명자 정보 화면이 아닙니다.";
            _resultSummary.ForeColor = Theme.Warning;
        }

        UpdateSaveState();
    }

    private void AddStatRow(StatValue stat)
    {
        var row = new Panel
        {
            Width = Math.Max(120, _statsFlow.ClientSize.Width - 20),
            Height = 40,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 2)
        };
        var label = new Label
        {
            Text = stat.Label,
            AutoSize = false,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(0, 10),
            Size = new Size(150, 22),
            AutoEllipsis = true
        };
        var box = new InputBox
        {
            Text = stat.RawValue ?? stat.NumericValue?.ToString("0.####") ?? string.Empty,
            Height = 32,
            Location = new Point(150, 4),
            Width = 96
        };
        var confidence = new Label
        {
            Text = $"{stat.Confidence:P0}",
            AutoSize = false,
            Font = Theme.Font(8.2f),
            ForeColor = stat.Confidence >= 0.62 ? Theme.TextFaint : Theme.Warning,
            BackColor = Color.Transparent,
            Location = new Point(254, 10),
            Size = new Size(52, 20),
            TextAlign = ContentAlignment.MiddleRight
        };

        row.Controls.Add(label);
        row.Controls.Add(box);
        row.Controls.Add(confidence);
        row.Resize += (_, _) =>
        {
            var width = row.ClientSize.Width;
            label.Width = Math.Max(70, (int)(width * 0.42));
            box.Left = label.Right + 6;
            box.Width = Math.Max(64, (int)(width * 0.30));
            confidence.Left = box.Right + 4;
            confidence.Width = Math.Max(36, width - confidence.Left - 2);
        };
        _statsFlow.Controls.Add(row);
        _editors[stat.Key] = (stat, box);
    }

    private async void SaveClicked(object? sender, EventArgs e)
    {
        if (_result is null) return;
        var name = _nameInput.Text.Trim();
        if (name.Length == 0)
        {
            SetStatus("공명자 이름을 입력해주세요.", Theme.Warning);
            _nameInput.Focus();
            return;
        }

        var analysis = _result.Analysis;
        analysis.Name = name;
        analysis.Element = ComboValue(_elementCombo);
        analysis.WeaponType = ComboValue(_weaponCombo);
        if (int.TryParse(_levelInput.Text.Trim(), out var level)) analysis.Level = level;

        var rebuilt = new Dictionary<string, StatValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, editor) in _editors)
        {
            var text = editor.Box.Text.Trim();
            if (text.Length == 0) continue;
            var definition = StatCatalog.Find(key);
            var percent = definition?.IsPercent ?? editor.Stat.Unit == "%";
            if (!TextUtil.TryParseStatNumber(text, percent, out var numeric, out var unit, out var raw))
            {
                SetStatus($"{editor.Stat.Label} 값을 숫자로 읽지 못했습니다. 다시 확인해주세요.", Theme.Warning);
                editor.Box.Focus();
                return;
            }

            rebuilt[key] = new StatValue
            {
                Key = key,
                Label = editor.Stat.Label,
                NumericValue = numeric,
                RawValue = string.IsNullOrWhiteSpace(raw) ? text : raw,
                Unit = unit,
                Confidence = editor.Stat.Confidence,
                Source = "ocr"
            };
        }

        analysis.Stats.Clear();
        foreach (var pair in rebuilt) analysis.Stats[pair.Key] = pair.Value;

        _saveButton.Enabled = false;
        _saveButton.Text = "저장 중...";
        try
        {
            var saved = await _services.Scanner.SaveResultAsync(_result, "manual");
            SetStatus($"{saved.Name} 저장 완료 · 능력치 {saved.StatsSaved}개", Theme.Success);
            _services.Scanner.AllowRetryCurrentScreen();
            AppendLog($"수동 저장: {saved.Name} ({saved.StatsSaved}개)");
            _result.Dispose();
            _result = null;
            ClearResult();
        }
        catch (Exception ex)
        {
            SetStatus("저장에 실패했습니다: " + ex.Message, Theme.Danger);
            _saveButton.Text = "저장";
            UpdateSaveState();
        }
    }

    private void ClearResult()
    {
        _result?.Dispose();
        _result = null;
        _nameInput.Text = string.Empty;
        _levelInput.Text = string.Empty;
        _elementCombo.SelectedIndex = 0;
        _weaponCombo.SelectedIndex = 0;
        _statsFlow.SuspendLayout();
        DetachStatRows();
        _statsFlow.Controls.Add(_statsEmpty);
        _statsFlow.ResumeLayout();
        _editors.Clear();
        _resultSummary.Text = "스캔 결과가 없습니다.";
        _resultSummary.ForeColor = Theme.TextMuted;
        _resultConfidence.Text = string.Empty;
        _clearButton.Enabled = false;
        UpdateSaveState();
    }

    private void DetachStatRows()
    {
        foreach (var control in _statsFlow.Controls.Cast<Control>().ToList())
        {
            if (ReferenceEquals(control, _statsEmpty))
            {
                _statsFlow.Controls.Remove(control);
                continue;
            }

            control.Dispose();
        }

        _statsFlow.Controls.Clear();
    }

    private void UpdateSaveState()
    {
        _saveButton.Enabled = _result is not null && _nameInput.Text.Trim().Length > 0;
        if (_saveButton.Enabled) _saveButton.Text = "저장";
    }

    private void OnAutoProgress(AutoScanProgress progress)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(() => OnAutoProgress(progress))); } catch { }
            return;
        }

        _autoState = progress.State;
        _autoMessage.Text = progress.Message;
        _autoMessage.ForeColor = progress.State switch
        {
            AutoScanState.Watching => Theme.Accent,
            AutoScanState.Paused => Theme.Warning,
            _ => Theme.TextMuted
        };
        _autoCounters.Text = $"감지 {progress.Detected}  ·  저장 {progress.Success}  ·  실패 {progress.Failed}" +
                             (progress.LastSavedAt is null ? string.Empty : $"  ·  마지막 {progress.LastSavedAt:HH:mm}");
        UpdateAutoButtons();
    }

    private void OnAutoUpdated(AutoScanUpdate update)
    {
        if (update.Saved is not null)
        {
            AppendLog($"자동 저장: {update.Saved.Name} ({update.Saved.StatsSaved}개)");
            _main.RefreshPageFromScanner();
        }
        else if (!string.IsNullOrWhiteSpace(update.Error) &&
                 update.Analysis.Stats.Count > 0)
        {
            AppendLog($"자동 인식 실패: {update.Error}");
        }
    }

    private void UpdateAutoButtons()
    {
        _autoStart.Enabled = _autoState == AutoScanState.Stopped;
        _autoStop.Enabled = _autoState != AutoScanState.Stopped;
        _autoPause.Enabled = _autoState != AutoScanState.Stopped;
        _autoPause.Text = _autoState == AutoScanState.Paused ? "재개" : "일시정지";
    }

    private void SetStatus(string text, Color color)
    {
        _statusLabel.Text = text;
        _statusLabel.ForeColor = color;
    }

    private void AppendLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        var lines = _autoLog.Lines.ToList();
        lines.Add(line);
        if (lines.Count > 60) lines.RemoveRange(0, lines.Count - 60);
        _autoLog.Lines = lines.ToArray();
        _autoLog.SelectionStart = _autoLog.TextLength;
        _autoLog.ScrollToCaret();
    }

    private static string? ComboValue(DarkComboBox combo) =>
        combo.SelectedIndex <= 0 ? null : combo.SelectedItem?.ToString();

    private static void SelectCombo(DarkComboBox combo, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            combo.SelectedIndex = 0;
            return;
        }

        var index = combo.Items.IndexOf(value);
        combo.SelectedIndex = index >= 0 ? index : 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _services.Scanner.ProgressChanged -= OnAutoProgress;
            _services.Scanner.AutoScanUpdated -= OnAutoUpdated;
            _result?.Dispose();
            var image = _preview.Image;
            _preview.Image = null;
            image?.Dispose();
        }

        base.Dispose(disposing);
    }
}
