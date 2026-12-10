using WuwaScanner.App.Controls;
using WuwaScanner.Core.Services;

namespace WuwaScanner.App.Pages;

public sealed class SettingsPage : PageBase
{
    private readonly AppServices _services;
    private readonly DarkCheck _autoSave;
    private readonly DarkCheck _saveScreenshots;
    private readonly DarkCheck _rosterAssist;
    private readonly DarkCheck _thresholdPass;
    private readonly DarkCheck _notifySave;
    private readonly DarkCheck _debugOcr;
    private readonly InputBox _minConfidence;
    private readonly InputBox _minStats;
    private readonly InputBox _interval;
    private readonly InputBox _changeThreshold;
    private readonly InputBox _stableSamples;
    private readonly InputBox _retentionDays;
    private readonly InputBox _portraitX;
    private readonly InputBox _portraitY;
    private readonly InputBox _portraitWidth;
    private readonly InputBox _portraitHeight;
    private readonly InputBox _processNames;
    private readonly DarkComboBox _languages;
    private readonly Label _status;

    public SettingsPage(AppServices services)
        : base("설정", "캡처 주기, 자동 저장 기준, OCR 언어, 초상화 영역을 조정합니다.")
    {
        _services = services;

        var stack = new VerticalStack();
        Body.Controls.Add(stack);

        _autoSave = new DarkCheck("자동 보조 수집 결과를 자동 저장");
        _minConfidence = Number("");
        _minStats = Number("");
        _interval = Number("");
        _changeThreshold = Number("");
        _stableSamples = Number("");
        _notifySave = new DarkCheck("자동 저장 시 화면 로그에 표시");

        var autoCard = new CardPanel { Height = 252, Margin = new Padding(0, 0, 0, 14) };
        var autoTitle = SectionLabel("자동 저장");
        autoTitle.Location = new Point(18, 14);
        var autoHint = new Label
        {
            Text = "신뢰도나 능력치 수가 기준보다 낮으면 저장하지 않고 실패 기록만 남깁니다. 기존 데이터는 절대 덮어쓰지 않습니다.",
            AutoSize = false,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 42),
            Size = new Size(760, 20)
        };
        _autoSave.Location = new Point(18, 70);
        _notifySave.Location = new Point(280, 70);

        var autoGrid = new TableLayoutPanel
        {
            Location = new Point(18, 102),
            Height = 132,
            ColumnCount = 3,
            RowCount = 2
        };
        for (var i = 0; i < 3; i++) autoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        autoGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        autoGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        autoGrid.Controls.Add(FieldCell("최소 신뢰도 (%)", _minConfidence), 0, 0);
        autoGrid.Controls.Add(FieldCell("최소 능력치 수", _minStats), 1, 0);
        autoGrid.Controls.Add(FieldCell("캡처 주기 (ms)", _interval), 2, 0);
        autoGrid.Controls.Add(FieldCell("화면 변화 임계값 (0–255)", _changeThreshold), 0, 1);
        autoGrid.Controls.Add(FieldCell("안정화 샘플 수", _stableSamples), 1, 1);

        autoCard.Controls.Add(autoTitle);
        autoCard.Controls.Add(autoHint);
        autoCard.Controls.Add(_autoSave);
        autoCard.Controls.Add(_notifySave);
        autoCard.Controls.Add(autoGrid);
        autoCard.Resize += (_, _) => autoGrid.Width = Math.Max(300, autoCard.ClientSize.Width - 36);
        stack.Controls.Add(autoCard);

        _saveScreenshots = new DarkCheck("스캔 성공 시 스크린샷 저장");
        _retentionDays = Number("");
        _portraitX = Number("");
        _portraitY = Number("");
        _portraitWidth = Number("");
        _portraitHeight = Number("");
        _debugOcr = new DarkCheck("디버그 로그에 OCR 상세 기록");

        var captureCard = new CardPanel { Height = 228, Margin = new Padding(0, 0, 0, 14) };
        var captureTitle = SectionLabel("캡처와 초상화");
        captureTitle.Location = new Point(18, 14);
        var captureHint = new Label
        {
            Text = "초상화 영역은 화면 크기 대비 비율(0~1)입니다. 게임 해상도가 달라도 같은 위치를 자릅니다.",
            AutoSize = false,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 42),
            Size = new Size(760, 20)
        };
        _saveScreenshots.Location = new Point(18, 70);
        _debugOcr.Location = new Point(280, 70);

        var captureGrid = new TableLayoutPanel
        {
            Location = new Point(18, 100),
            Height = 112,
            ColumnCount = 5,
            RowCount = 1
        };
        for (var i = 0; i < 5; i++) captureGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        captureGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        captureGrid.Controls.Add(FieldCell("스크린샷 보관 (일)", _retentionDays), 0, 0);
        captureGrid.Controls.Add(FieldCell("초상화 X", _portraitX), 1, 0);
        captureGrid.Controls.Add(FieldCell("초상화 Y", _portraitY), 2, 0);
        captureGrid.Controls.Add(FieldCell("초상화 너비", _portraitWidth), 3, 0);
        captureGrid.Controls.Add(FieldCell("초상화 높이", _portraitHeight), 4, 0);

        captureCard.Controls.Add(captureTitle);
        captureCard.Controls.Add(captureHint);
        captureCard.Controls.Add(_saveScreenshots);
        captureCard.Controls.Add(_debugOcr);
        captureCard.Controls.Add(captureGrid);
        captureCard.Resize += (_, _) => captureGrid.Width = Math.Max(300, captureCard.ClientSize.Width - 36);
        stack.Controls.Add(captureCard);

        _processNames = new InputBox { Height = 38 };
        _languages = new DarkComboBox { Height = 32 };
        _languages.Items.AddRange(new object[] { "kor+eng", "kor", "eng" });
        _rosterAssist = new DarkCheck("도감 이름으로 보정 (이름/속성/무기 참고)");
        _thresholdPass = new DarkCheck("1차 인식이 약할 때 대비 보정 재인식");

        var recognitionCard = new CardPanel { Height = 236, Margin = new Padding(0, 0, 0, 14) };
        var recognitionTitle = SectionLabel("인식");
        recognitionTitle.Location = new Point(18, 14);
        var processLabel = FieldLabel("게임 프로세스 이름 (쉼표로 구분)");
        processLabel.Location = new Point(18, 46);
        var nameField = new Panel { Location = new Point(18, 68), Height = 42 };
        _processNames.Dock = DockStyle.Fill;
        nameField.Controls.Add(_processNames);
        var languageLabel = FieldLabel("OCR 언어");
        languageLabel.Location = new Point(18, 118);
        var languageField = new Panel { Location = new Point(18, 140), Height = 40 };
        languageField.Controls.Add(_languages);
        _rosterAssist.Location = new Point(220, 148);
        _thresholdPass.Location = new Point(480, 148);
        var recognitionHint = new Label
        {
            Text = "프로세스 이름은 게임 업데이트로 바뀔 수 있습니다. 기본값: Client-Win64-Shipping",
            AutoSize = false,
            Font = Theme.Font(8.4f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 194),
            Size = new Size(760, 20)
        };

        recognitionCard.Controls.Add(recognitionTitle);
        recognitionCard.Controls.Add(processLabel);
        recognitionCard.Controls.Add(nameField);
        recognitionCard.Controls.Add(languageLabel);
        recognitionCard.Controls.Add(languageField);
        recognitionCard.Controls.Add(_rosterAssist);
        recognitionCard.Controls.Add(_thresholdPass);
        recognitionCard.Controls.Add(recognitionHint);
        recognitionCard.Resize += (_, _) =>
        {
            var width = Math.Max(300, recognitionCard.ClientSize.Width - 36);
            nameField.Width = width;
            _processNames.Width = width;
            _languages.Width = 180;
            recognitionHint.Width = width;
        };
        stack.Controls.Add(recognitionCard);

        var saveBar = new Panel { Height = 56, BackColor = Theme.Background, Margin = new Padding(0) };
        var save = new AccentButton { Text = "설정 저장", Primary = true, Width = 118, Height = 38, Location = new Point(0, 6) };
        save.Click += (_, _) => SaveSettings();
        var reset = new AccentButton { Text = "기본값으로", Width = 118, Height = 38, Location = new Point(126, 6) };
        reset.Click += (_, _) => ResetDefaults();
        _status = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(258, 18)
        };
        saveBar.Controls.Add(save);
        saveBar.Controls.Add(reset);
        saveBar.Controls.Add(_status);
        stack.Controls.Add(saveBar);

        LoadControls(_services.Settings.Current);
    }

    private static InputBox Number(string text) => new() { Text = text, Height = 34 };

    private static Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.Font(8.5f),
        ForeColor = Theme.TextMuted,
        BackColor = Color.Transparent
    };

    private static Control FieldCell(string caption, InputBox box)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0, 0, 10, 6) };
        var label = new Label
        {
            Text = caption,
            AutoSize = true,
            Font = Theme.Font(8.3f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(0, 0)
        };
        box.Location = new Point(0, 20);
        box.Height = 34;
        box.Width = 180;
        panel.Controls.Add(label);
        panel.Controls.Add(box);
        panel.Resize += (_, _) => box.Width = Math.Max(60, panel.ClientSize.Width - 10);
        return panel;
    }

    public override void OnActivated()
    {
        LoadControls(_services.Settings.Current);
        _status.Text = string.Empty;
    }

    private void LoadControls(AppSettings settings)
    {
        _autoSave.Checked = settings.AutoSaveEnabled;
        _minConfidence.Text = (settings.AutoSaveMinConfidence * 100).ToString("0");
        _minStats.Text = settings.AutoSaveMinStats.ToString();
        _interval.Text = settings.CaptureIntervalMs.ToString();
        _changeThreshold.Text = settings.ChangeThreshold.ToString();
        _stableSamples.Text = settings.StableSamples.ToString();
        _notifySave.Checked = settings.NotifyOnAutoSave;
        _saveScreenshots.Checked = settings.SaveScreenshots;
        _retentionDays.Text = settings.ScreenshotRetentionDays.ToString();
        _portraitX.Text = settings.PortraitX.ToString("0.###");
        _portraitY.Text = settings.PortraitY.ToString("0.###");
        _portraitWidth.Text = settings.PortraitWidth.ToString("0.###");
        _portraitHeight.Text = settings.PortraitHeight.ToString("0.###");
        _processNames.Text = settings.ProcessNames;
        var language = _languages.Items.IndexOf(settings.OcrLanguages);
        _languages.SelectedIndex = language >= 0 ? language : 0;
        _rosterAssist.Checked = settings.RosterAssist;
        _thresholdPass.Checked = settings.UseThresholdPass;
        _debugOcr.Checked = settings.ShowDebugOcrText;
    }

    private void SaveSettings()
    {
        try
        {
            var settings = _services.Settings.Current.Clone();
            settings.AutoSaveEnabled = _autoSave.Checked;
            settings.AutoSaveMinConfidence = Math.Clamp(Number(_minConfidence, 62) / 100.0, 0, 1);
            settings.AutoSaveMinStats = Math.Clamp((int)Number(_minStats, 4), 1, 30);
            settings.CaptureIntervalMs = Math.Clamp((int)Number(_interval, 900), 250, 5000);
            settings.ChangeThreshold = Math.Clamp((int)Number(_changeThreshold, 12), 1, 255);
            settings.StableSamples = Math.Clamp((int)Number(_stableSamples, 2), 1, 10);
            settings.NotifyOnAutoSave = _notifySave.Checked;
            settings.SaveScreenshots = _saveScreenshots.Checked;
            settings.ScreenshotRetentionDays = Math.Clamp((int)Number(_retentionDays, 7), 1, 365);
            settings.PortraitX = Math.Clamp(Number(_portraitX, 0.02), 0, 0.95);
            settings.PortraitY = Math.Clamp(Number(_portraitY, 0.08), 0, 0.95);
            settings.PortraitWidth = Math.Clamp(Number(_portraitWidth, 0.4), 0.05, 1 - settings.PortraitX);
            settings.PortraitHeight = Math.Clamp(Number(_portraitHeight, 0.84), 0.05, 1 - settings.PortraitY);
            settings.ProcessNames = string.IsNullOrWhiteSpace(_processNames.Text)
                ? new AppSettings().ProcessNames
                : _processNames.Text.Trim();
            settings.OcrLanguages = _languages.SelectedItem?.ToString() ?? "kor+eng";
            settings.RosterAssist = _rosterAssist.Checked;
            settings.UseThresholdPass = _thresholdPass.Checked;
            settings.ShowDebugOcrText = _debugOcr.Checked;

            _services.Settings.Save(settings);
            _services.Ocr.Configure(settings.OcrLanguages);
            _services.Scanner.ApplySettings();
            LoadControls(settings);
            _status.Text = "설정을 저장했습니다.";
            _status.ForeColor = Theme.Success;
        }
        catch (Exception ex)
        {
            _status.Text = "저장 실패: " + ex.Message;
            _status.ForeColor = Theme.Danger;
        }
    }

    private void ResetDefaults()
    {
        LoadControls(new AppSettings());
        _status.Text = "기본값을 채웠습니다. '설정 저장'을 눌러 적용하세요.";
        _status.ForeColor = Theme.Warning;
    }

    private static double Number(InputBox box, double fallback) =>
        double.TryParse(box.Text.Trim().Replace(",", ""), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value) &&
        !double.IsNaN(value) && !double.IsInfinity(value)
            ? value
            : fallback;
}
