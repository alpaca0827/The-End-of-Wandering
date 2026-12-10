using System.Diagnostics;
using System.Text;
using WuwaScanner.App.Controls;
using WuwaScanner.Core.Models;

namespace WuwaScanner.App.Pages;

public sealed class DataPage : PageBase
{
    private readonly AppServices _services;
    private readonly MainForm _main;
    private readonly StatTile _sizeTile;
    private readonly StatTile _resonatorTile;
    private readonly StatTile _historyTile;
    private readonly StatTile _portraitTile;
    private readonly Label _pathLabel;
    private readonly Label _statusLabel;

    public DataPage(AppServices services, MainForm main)
        : base("데이터 관리", "모든 기록은 이 PC의 로컬 폴더에만 저장됩니다. 백업과 내보내기를 지원합니다.")
    {
        _services = services;
        _main = main;

        var stack = new VerticalStack();
        Body.Controls.Add(stack);

        var tiles = new TableLayoutPanel
        {
            ColumnCount = 4,
            RowCount = 1,
            Height = 104,
            Margin = new Padding(0, 0, 0, 14)
        };
        for (var i = 0; i < 4; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        _resonatorTile = new StatTile("공명자 기록", "0");
        _historyTile = new StatTile("스캔 이력", "0");
        _portraitTile = new StatTile("초상화", "0");
        _sizeTile = new StatTile("데이터베이스", "0 MB");
        var tileList = new[] { _resonatorTile, _historyTile, _portraitTile, _sizeTile };
        for (var i = 0; i < tileList.Length; i++)
        {
            tileList[i].Dock = DockStyle.Fill;
            tileList[i].Margin = new Padding(0, 0, i == tileList.Length - 1 ? 0 : 12, 0);
            tiles.Controls.Add(tileList[i], i, 0);
        }

        stack.Controls.Add(tiles);

        var pathCard = new CardPanel { Height = 78, Margin = new Padding(0, 0, 0, 14) };
        var pathTitle = new Label
        {
            Text = "저장 위치",
            AutoSize = true,
            Font = Theme.Font(8.6f, FontStyle.Bold),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 14)
        };
        _pathLabel = new Label
        {
            Text = _services.Paths.Root,
            AutoSize = false,
            Font = Theme.Font(9f),
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Location = new Point(18, 38),
            Size = new Size(700, 22),
            AutoEllipsis = true
        };
        var openFolder = new AccentButton { Text = "폴더 열기", Width = 100, Height = 32 };
        openFolder.Click += (_, _) => OpenFolder(_services.Paths.Root);
        openFolder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        pathCard.Controls.Add(pathTitle);
        pathCard.Controls.Add(_pathLabel);
        pathCard.Controls.Add(openFolder);
        pathCard.Resize += (_, _) =>
        {
            openFolder.Location = new Point(Math.Max(18, pathCard.ClientSize.Width - openFolder.Width - 18), 22);
            _pathLabel.Width = Math.Max(200, pathCard.ClientSize.Width - 160);
            _pathLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        };
        stack.Controls.Add(pathCard);

        var actionCard = new CardPanel { Height = 268, Margin = new Padding(0, 0, 0, 14) };
        var actionTitle = SectionLabel("백업과 내보내기");
        actionTitle.Location = new Point(18, 14);
        var actionHint = new Label
        {
            Text = "백업은 SQLite 데이터베이스를 복사합니다. 초상화와 스크린샷은 폴더에서 함께 보관하세요.",
            AutoSize = true,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Location = new Point(18, 42)
        };

        _statusLabel = new Label
        {
            AutoSize = false,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 216),
            Size = new Size(600, 22)
        };

        var backup = new AccentButton { Text = "데이터베이스 백업", Width = 168, Height = 38, Location = new Point(18, 76) };
        backup.Click += (_, _) => BackupDatabase();
        var export = new AccentButton { Text = "도감 CSV 내보내기", Width = 168, Height = 38, Location = new Point(194, 76) };
        export.Click += (_, _) => ExportCsv();
        var openLogs = new AccentButton { Text = "로그 폴더 열기", Width = 168, Height = 38, Location = new Point(18, 122) };
        openLogs.Click += (_, _) => OpenFolder(_services.Paths.LogsDirectory);
        var openShots = new AccentButton { Text = "스크린샷 폴더 열기", Width = 168, Height = 38, Location = new Point(194, 122) };
        openShots.Click += (_, _) => OpenFolder(_services.Paths.ScreenshotsDirectory);
        var cleanup = new AccentButton { Text = "오래된 스크린샷 정리", Width = 168, Height = 38, Location = new Point(18, 168) };
        cleanup.Click += (_, _) =>
        {
            _services.Images.CleanupOldScreenshots(_services.Settings.Current.ScreenshotRetentionDays);
            _statusLabel.Text = "설정한 보관 기간보다 오래된 스크린샷을 정리했습니다.";
            _statusLabel.ForeColor = Theme.Success;
        };

        actionCard.Controls.Add(actionTitle);
        actionCard.Controls.Add(actionHint);
        actionCard.Controls.Add(backup);
        actionCard.Controls.Add(export);
        actionCard.Controls.Add(openLogs);
        actionCard.Controls.Add(openShots);
        actionCard.Controls.Add(cleanup);
        actionCard.Controls.Add(_statusLabel);
        stack.Controls.Add(actionCard);

        var dangerCard = new CardPanel
        {
            Height = 150,
            Margin = new Padding(0),
            FillColor = Color.FromArgb(35, 24, 27),
            BorderColor = Color.FromArgb(80, 44, 48)
        };
        var dangerTitle = new Label
        {
            Text = "기록 전체 삭제",
            AutoSize = true,
            Font = Theme.Font(10.5f, FontStyle.Bold),
            ForeColor = Theme.Danger,
            BackColor = Color.Transparent,
            Location = new Point(18, 14)
        };
        var dangerHint = new Label
        {
            Text = "공명자 기록, 능력치, 스캔 이력이 모두 삭제됩니다. 초상화와 스크린샷 파일은 삭제되지 않습니다.\n삭제 후에는 되돌릴 수 없습니다. 먼저 백업을 만들어두세요.",
            AutoSize = false,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Location = new Point(18, 42),
            Size = new Size(680, 42)
        };
        var clear = new AccentButton
        {
            Text = "모든 기록 삭제",
            Width = 140,
            Height = 36,
            AccentColor = Theme.Danger,
            Primary = true,
            Location = new Point(18, 96)
        };
        clear.Click += (_, _) => ClearAll();
        dangerCard.Controls.Add(dangerTitle);
        dangerCard.Controls.Add(dangerHint);
        dangerCard.Controls.Add(clear);
        stack.Controls.Add(dangerCard);
    }

    public override void OnActivated()
    {
        try
        {
            var dashboard = _services.Repository.GetDashboard();
            _resonatorTile.SetValue(dashboard.TotalResonators.ToString("N0"), "이 PC에만 저장");
            _historyTile.SetValue(_services.Repository.GetHistoryCount().ToString("N0"), "성공 + 실패");
            _portraitTile.SetValue(dashboard.ScannedWithPortrait.ToString("N0"), "초상화 보유");
            _sizeTile.SetValue(FormatSize(_services.Repository.GetDatabaseSize()), "SQLite");
            _pathLabel.Text = _services.Paths.Root;
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "현황을 불러오지 못했습니다: " + ex.Message;
            _statusLabel.ForeColor = Theme.Danger;
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes / (1024.0 * 1024.0):0.0} MB";
    }

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "폴더 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void BackupDatabase()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "데이터베이스 백업",
            Filter = "SQLite 데이터베이스 (*.db)|*.db|모든 파일 (*.*)|*.*",
            FileName = $"wuwa-scanner-backup-{DateTime.Now:yyyyMMdd-HHmm}.db",
            InitialDirectory = _services.Paths.ExportsDirectory
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            _services.Repository.Backup(dialog.FileName);
            _statusLabel.Text = "백업 완료: " + dialog.FileName;
            _statusLabel.ForeColor = Theme.Success;
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "백업 실패: " + ex.Message;
            _statusLabel.ForeColor = Theme.Danger;
        }
    }

    private void ExportCsv()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "도감 CSV 내보내기",
            Filter = "CSV 파일 (*.csv)|*.csv",
            FileName = $"wuwa-collection-{DateTime.Now:yyyyMMdd}.csv",
            InitialDirectory = _services.Paths.ExportsDirectory
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            var records = _services.Repository.GetAll();
            var builder = new StringBuilder();
            var headers = new List<string> { "이름", "속성", "무기", "레벨", "공명체인", "마지막 스캔" };
            headers.AddRange(StatCatalog.All.Select(s => s.Label));
            builder.AppendLine(string.Join(",", headers.Select(Escape)));

            foreach (var record in records)
            {
                var cells = new List<string>
                {
                    record.Name,
                    record.Element ?? string.Empty,
                    record.WeaponType ?? string.Empty,
                    record.Level?.ToString() ?? string.Empty,
                    record.ResonanceChain?.ToString() ?? string.Empty,
                    record.LastScannedAt?.ToString("yyyy-MM-dd HH:mm") ?? string.Empty
                };
                cells.AddRange(StatCatalog.All.Select(stat => record.GetStatDisplay(stat.Key) ?? string.Empty));
                builder.AppendLine(string.Join(",", cells.Select(Escape)));
            }

            File.WriteAllText(dialog.FileName, builder.ToString(), new UTF8Encoding(true));
            _statusLabel.Text = $"내보내기 완료: {records.Count}명 → {dialog.FileName}";
            _statusLabel.ForeColor = Theme.Success;
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "내보내기 실패: " + ex.Message;
            _statusLabel.ForeColor = Theme.Danger;
        }
    }

    private static string Escape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n')) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private void ClearAll()
    {
        var first = MessageBox.Show(FindForm(),
            "모든 공명자 기록과 스캔 이력을 삭제할까요?\n이 작업은 되돌릴 수 없습니다.",
            "기록 전체 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (first != DialogResult.Yes) return;

        var second = MessageBox.Show(FindForm(),
            "정말로 삭제하시겠습니까?\n\n백업을 만들지 않았다면 취소를 눌러주세요.",
            "마지막 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (second != DialogResult.Yes) return;

        try
        {
            _services.Repository.ClearAll();
            _statusLabel.Text = "모든 기록을 삭제했습니다.";
            _statusLabel.ForeColor = Theme.Warning;
            OnActivated();
            _main.RefreshPageFromScanner();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "삭제 실패: " + ex.Message;
            _statusLabel.ForeColor = Theme.Danger;
        }
    }
}
