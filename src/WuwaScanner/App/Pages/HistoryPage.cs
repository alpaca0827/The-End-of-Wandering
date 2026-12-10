using WuwaScanner.App.Controls;
using WuwaScanner.Core.Models;

namespace WuwaScanner.App.Pages;

public sealed class HistoryPage : PageBase
{
    private readonly AppServices _services;
    private readonly DarkComboBox _filter;
    private readonly Label _countLabel;
    private readonly DataGridView _grid;
    private readonly Label _detailName;
    private readonly Label _detailMeta;
    private readonly Label _detailMessage;
    private readonly Label _detailConfidence;
    private readonly PictureBox _screenshot;
    private readonly Label _screenshotHint;
    private readonly TextBox _ocrText;
    private readonly AccentButton _openResonator;
    private readonly Dictionary<int, ScanHistoryEntry> _rowMap = new();
    private Image? _screenshotImage;
    private ScanHistoryEntry? _selected;

    public HistoryPage(AppServices services)
        : base("스캔 기록", "성공과 실패를 포함한 모든 스캔 이력을 확인합니다. 실패 기록은 기존 데이터를 덮어쓰지 않습니다.")
    {
        _services = services;
        Body.AutoScroll = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Background
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var listCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0) };
        var listHeader = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Theme.Card };
        var listTitle = SectionLabel("스캔 이력");
        listTitle.Location = new Point(0, 2);
        _filter = new DarkComboBox { Width = 104, Height = 30, Location = new Point(120, 0) };
        _filter.Items.AddRange(new object[] { "전체", "성공", "실패" });
        _filter.SelectedIndex = 0;
        _filter.SelectedIndexChanged += (_, _) => Reload();
        _countLabel = new Label
        {
            AutoSize = true,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(234, 7)
        };
        var refresh = new AccentButton { Text = "새로 고침", Width = 88, Height = 30 };
        refresh.Click += (_, _) => Reload();
        listHeader.Controls.Add(listTitle);
        listHeader.Controls.Add(_filter);
        listHeader.Controls.Add(_countLabel);
        listHeader.Controls.Add(refresh);
        listHeader.Resize += (_, _) =>
        {
            refresh.Location = new Point(Math.Max(240, listHeader.ClientSize.Width - refresh.Width), 2);
        };

        _grid = new DataGridView { Dock = DockStyle.Fill };
        GridStyle.Apply(_grid);
        _grid.Columns.Add("time", "시간");
        _grid.Columns.Add("name", "공명자");
        _grid.Columns.Add("mode", "모드");
        _grid.Columns.Add("status", "상태");
        _grid.Columns.Add("stats", "능력치");
        _grid.Columns.Add("confidence", "신뢰도");
        _grid.Columns["time"]!.FillWeight = 26;
        _grid.Columns["name"]!.FillWeight = 24;
        _grid.Columns["mode"]!.FillWeight = 12;
        _grid.Columns["status"]!.FillWeight = 12;
        _grid.Columns["stats"]!.FillWeight = 12;
        _grid.Columns["confidence"]!.FillWeight = 14;
        _grid.SelectionChanged += (_, _) => ShowSelected();

        listCard.Controls.Add(_grid);
        listCard.Controls.Add(listHeader);
        layout.Controls.Add(listCard, 0, 0);

        var detailCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _detailName = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Font = Theme.Font(13f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Theme.Card,
            Text = "기록을 선택하세요"
        };
        _detailMeta = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Card
        };
        _detailMessage = new Label
        {
            Dock = DockStyle.Top,
            Height = 40,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Card
        };
        _detailConfidence = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Font = Theme.Font(8.5f),
            ForeColor = Theme.TextFaint,
            BackColor = Theme.Card
        };

        _screenshot = new PictureBox
        {
            Dock = DockStyle.Top,
            Height = 170,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Theme.Surface
        };
        _screenshotHint = new Label
        {
            Text = "저장된 스크린샷이 없습니다.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.Font(8.8f),
            ForeColor = Theme.TextFaint,
            BackColor = Theme.Surface
        };

        var screenshotHost = new Panel { Dock = DockStyle.Top, Height = 170, BackColor = Theme.Surface, Padding = new Padding(1) };
        screenshotHost.Controls.Add(_screenshot);
        screenshotHost.Controls.Add(_screenshotHint);
        _screenshotHint.BringToFront();

        var ocrLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            Text = "OCR 원문",
            Font = Theme.Font(8.4f, FontStyle.Bold),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Card,
            Padding = new Padding(0, 6, 0, 0)
        };
        _ocrText = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.TextMuted,
            Font = Theme.Font(8.3f)
        };

        _openResonator = new AccentButton
        {
            Text = "공명자 상세 열기",
            Dock = DockStyle.Bottom,
            Height = 36,
            Enabled = false,
            Margin = new Padding(0, 8, 0, 0)
        };
        _openResonator.Click += (_, _) =>
        {
            if (_selected?.ResonatorId is { } id && FindForm() is MainForm main) main.OpenResonator(id);
        };

        detailCard.Controls.Add(_ocrText);
        detailCard.Controls.Add(ocrLabel);
        detailCard.Controls.Add(screenshotHost);
        detailCard.Controls.Add(_detailConfidence);
        detailCard.Controls.Add(_detailMessage);
        detailCard.Controls.Add(_detailMeta);
        detailCard.Controls.Add(_detailName);
        detailCard.Controls.Add(_openResonator);
        layout.Controls.Add(detailCard, 1, 0);

        Body.Controls.Add(layout);
    }

    public override void OnActivated() => Reload();

    private void Reload()
    {
        try
        {
            var status = _filter.SelectedIndex switch
            {
                1 => "success",
                2 => "failed",
                _ => null
            };

            var entries = _services.Repository.GetHistory(500, status);
            _rowMap.Clear();
            _grid.Rows.Clear();
            foreach (var entry in entries)
            {
                var mode = entry.Mode switch
                {
                    "automatic" => "자동",
                    "manual" => "수동",
                    "edit" => "편집",
                    _ => entry.Mode
                };
                var index = _grid.Rows.Add(
                    entry.ScannedAt.ToString("yyyy-MM-dd HH:mm"),
                    entry.ResonatorName,
                    mode,
                    entry.IsSuccess ? "성공" : "실패",
                    entry.IsSuccess ? $"{entry.StatsFound}개" : "-",
                    $"{entry.Confidence:P0}");
                _rowMap[index] = entry;
                _grid.Rows[index].DefaultCellStyle.ForeColor = entry.IsSuccess ? Theme.Text : Theme.Danger;
            }

            _countLabel.Text = $"{entries.Count}건";
            if (_grid.Rows.Count > 0)
            {
                _grid.Rows[0].Selected = true;
                _grid.CurrentCell = _grid.Rows[0].Cells[0];
                ShowSelected();
            }
            else
            {
                ClearDetail();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(FindForm(), ex.Message, "스캔 기록", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowSelected()
    {
        if (_grid.CurrentRow is null || !_rowMap.TryGetValue(_grid.CurrentRow.Index, out var entry))
        {
            return;
        }

        _selected = entry;
        _detailName.Text = entry.ResonatorName;
        _detailName.ForeColor = entry.IsSuccess ? Theme.Text : Theme.Danger;
        _detailMeta.Text = $"{entry.ScannedAt:yyyy-MM-dd HH:mm:ss}  ·  " +
                           (entry.Mode switch { "automatic" => "자동", "manual" => "수동", "edit" => "편집", _ => entry.Mode }) +
                           (entry.IsSuccess ? "  ·  저장 성공" : "  ·  저장 안 됨");
        _detailMessage.Text = string.IsNullOrWhiteSpace(entry.Message) ? "메시지가 없습니다." : entry.Message;
        _detailConfidence.Text = entry.IsSuccess
            ? $"인식 신뢰도 {entry.Confidence:P0}  ·  능력치 {entry.StatsFound}개"
            : $"인식 신뢰도 {entry.Confidence:P0}  ·  기록만 남기고 기존 데이터는 유지";
        _ocrText.Text = string.IsNullOrWhiteSpace(entry.OcrText)
            ? "OCR 원문이 저장되지 않았습니다."
            : entry.OcrText;
        _openResonator.Enabled = entry.ResonatorId is not null;
        LoadScreenshot(entry.ScreenshotPath);
    }

    private void LoadScreenshot(string? storedPath)
    {
        var image = _screenshot.Image;
        _screenshot.Image = null;
        image?.Dispose();
        _screenshotImage?.Dispose();
        _screenshotImage = null;

        _screenshotHint.Text = "저장된 스크린샷이 없습니다.";
        var path = _services.Paths.ResolveStoredPath(storedPath);
        if (path is null || !File.Exists(path))
        {
            _screenshotHint.Visible = true;
            return;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var source = Image.FromStream(stream);
            _screenshotImage = new Bitmap(source);
            _screenshot.Image = _screenshotImage;
            _screenshotHint.Visible = false;
        }
        catch
        {
            _screenshotHint.Text = "스크린샷을 열지 못했습니다.";
            _screenshotHint.Visible = true;
        }
    }

    private void ClearDetail()
    {
        _selected = null;
        _detailName.Text = "기록이 없습니다";
        _detailMeta.Text = "스캔을 실행하면 이곳에 이력이 쌓입니다.";
        _detailMessage.Text = string.Empty;
        _detailConfidence.Text = string.Empty;
        _ocrText.Text = string.Empty;
        _openResonator.Enabled = false;
        _screenshotHint.Text = "저장된 스크린샷이 없습니다.";
        _screenshotHint.Visible = true;
        var image = _screenshot.Image;
        _screenshot.Image = null;
        image?.Dispose();
        _screenshotImage?.Dispose();
        _screenshotImage = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            var image = _screenshot.Image;
            _screenshot.Image = null;
            image?.Dispose();
            _screenshotImage?.Dispose();
        }

        base.Dispose(disposing);
    }
}
