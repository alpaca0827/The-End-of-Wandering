using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using WuwaScanner.App;
using WuwaScanner.Core;
using WuwaScanner.Core.Damage;
using WuwaScanner.Core.Logging;
using WuwaScanner.Core.Models;
using WuwaScanner.Core.Services;
using WuwaScanner.Data;
using WuwaScanner.Ocr;

namespace WuwaScanner.SelfTest;

/// <summary>
/// Deterministic verification for the formulas, parser, database and UI. It is intentionally a plain
/// console app so the repository needs no test framework packages.
///
///   dotnet run --project tests/WuwaScanner.SelfTest
///   dotnet run --project tests/WuwaScanner.SelfTest -- --with-ocr
///   dotnet run --project tests/WuwaScanner.SelfTest -- --snapshots &lt;folder&gt;
/// </summary>
internal static class Program
{
    private static int _passed;
    private static int _failed;
    private static readonly List<string> Failures = new();

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var baseDirectory = AppContext.BaseDirectory;
        var rosterPath = Path.Combine(baseDirectory, "Assets", "resonators.json");
        var tessdataPath = Path.Combine(baseDirectory, "tessdata");
        var withOcr = args.Any(a => string.Equals(a, "--with-ocr", StringComparison.OrdinalIgnoreCase));
        var snapshotDirectory = ArgumentValue(args, "--snapshots");

        var logRoot = Path.Combine(Path.GetTempPath(), "wuwa-selftest-logs");
        AppLog.Initialize(logRoot);

        Console.WriteLine("The End of Wandering · 자체 검증");
        Console.WriteLine($"기준 폴더: {baseDirectory}");
        Console.WriteLine();

        Run("피해 계산식", TestDamageCalculator);
        Run("숫자/문자 처리", TestTextUtil);
        Run("OCR 파서", () => TestParser(rosterPath));
        Run("SQLite 저장소", TestRepository);
        Run("설정 저장", TestSettings);
        Run("이미지 저장", TestImageStorage);

        if (withOcr)
        {
            Run("합성 이미지 OCR", () => TestSyntheticOcr(tessdataPath, rosterPath));
        }
        else
        {
            Console.WriteLine("[건너뜀] 합성 이미지 OCR (--with-ocr 로 실행)");
        }

        if (snapshotDirectory is not null)
        {
            Run("UI 스냅샷", () => CreateSnapshots(snapshotDirectory, rosterPath, tessdataPath));
        }
        else
        {
            Console.WriteLine("[건너뜀] UI 스냅샷 (--snapshots <폴더> 로 실행)");
        }

        Console.WriteLine();
        Console.WriteLine($"결과: 통과 {_passed}개, 실패 {_failed}개");
        foreach (var failure in Failures)
        {
            Console.WriteLine("  실패 · " + failure);
        }

        return _failed == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------- tests

    private static void TestDamageCalculator()
    {
        var atk = DamageCalculator.ComputeAtk(1000, 40, 200);
        Check(Math.Abs(atk - 1600) < 1e-9, $"ATK 계산이 1600이어야 합니다. 실제 {atk}");

        var crit = DamageCalculator.ComputeCritExpectation(40, 150, out var overcap);
        Check(!overcap, "치확 40%는 초과가 아닙니다.");
        Check(Math.Abs(crit - 1.2) < 1e-9, $"C는 1.2여야 합니다. 실제 {crit}");

        var overCrit = DamageCalculator.ComputeCritExpectation(120, 200, out var overcap2);
        Check(overcap2, "치확 120%는 초과로 판정해야 합니다.");
        Check(Math.Abs(overCrit - 2.0) < 1e-9, $"초과 시 C는 치피 2.0이어야 합니다. 실제 {overCrit}");

        var result = DamageCalculator.Compute(new DamageInputs
        {
            BaseAtk = 1000,
            AtkPercent = 40,
            FlatAtk = 200,
            ElementBonus = 40,
            DamageBonus = 20,
            SkillCorrection = 1,
            CritRate = 40,
            CritDamage = 150
        });
        Check(Math.Abs(result.FinalAtk - 1600) < 1e-9, $"최종 ATK 1600, 실제 {result.FinalAtk}");
        Check(Math.Abs(result.CritExpectation - 1.2) < 1e-9, $"C 1.2, 실제 {result.CritExpectation}");
        Check(Math.Abs(result.Damage - 1536) < 1e-9, $"D는 1536이어야 합니다. 실제 {result.Damage}");
        Check(Math.Abs(result.NonCritDamage - 1280) < 1e-9, $"비치명타 1280, 실제 {result.NonCritDamage}");
        Check(Math.Abs(result.CritDamage - 1920) < 1e-9, $"치명타 1920, 실제 {result.CritDamage}");

        var swapped = DamageCalculator.ComputeEchoSwap(1000, 1100);
        Check(Math.Abs(swapped.IncreasePercent - 10) < 1e-9, $"교체 증가율 10%, 실제 {swapped.IncreasePercent}");
        Check(swapped.IsIncrease, "1000 → 1100은 증가입니다.");
        var decreased = DamageCalculator.ComputeEchoSwap(1000, 900);
        Check(Math.Abs(decreased.IncreasePercent + 10) < 1e-9, $"교체 감소율 -10%, 실제 {decreased.IncreasePercent}");

        var baseInputs = new DamageInputs
        {
            BaseAtk = 1000,
            AtkPercent = 0,
            CritRate = 50,
            CritDamage = 100
        };
        var efficiency = DamageCalculator.ComputeSubstatEfficiency(baseInputs, new[]
        {
            new SubstatOption { Name = "공격력 10%", AtkPercent = 10 },
            new SubstatOption { Name = "공격력 5%", AtkPercent = 5 },
            new SubstatOption { Name = "변화 없음" }
        });
        var best = efficiency.Single(r => r.Name == "공격력 10%");
        var half = efficiency.Single(r => r.Name == "공격력 5%");
        var none = efficiency.Single(r => r.Name == "변화 없음");
        Check(Math.Abs(best.EfficiencyPercent - 100) < 1e-6, $"최고 옵션 효율 100, 실제 {best.EfficiencyPercent}");
        Check(Math.Abs(half.EfficiencyPercent - 50) < 1e-6, $"절반 옵션 효율 50, 실제 {half.EfficiencyPercent}");
        Check(Math.Abs(none.EfficiencyPercent) < 1e-9, "변화 없는 옵션 효율 0");
        Check(best.IsBest && !half.IsBest, "최고 옵션 표시가 하나여야 합니다.");
        Check(efficiency[0].Name == "공격력 10%", "효율 내림차순 정렬");
    }

    private static void TestTextUtil()
    {
        Check(TextUtil.NormalizeLabel("공격력 %") == "공격력", "라벨 정규화");
        Check(TextUtil.NormalizeLabel("치명타 확률") == "치명타확률", "치명타 확률 정규화");
        Check(TextUtil.NameKey(" 카멜리아 ") == TextUtil.NameKey("카멜리아"), "이름 키 공백 무시");
        Check(TextUtil.Similarity("공격력", "공격력") == 1, "동일 문자열 유사도 1");

        Check(TextUtil.TryParseStatNumber("1,048", false, out var hp, out var hpUnit, out _) && hp == 1048,
            "1,048 → 1048");
        Check(hpUnit.Length == 0, "정수형 단위 없음");
        Check(TextUtil.TryParseStatNumber("14.300", false, out var hp2, out _, out _) && hp2 == 14300,
            "14.300 → 14300 (OCR 천 단위점)");
        Check(TextUtil.TryParseStatNumber("40.5%", true, out var crit, out var critUnit, out _) &&
              Math.Abs(crit!.Value - 40.5) < 1e-9 && critUnit == "%",
            "40.5% → 40.5 %");
        Check(TextUtil.TryParseStatNumber("40", true, out var plain, out var plainUnit, out _) &&
              plain == 40 && plainUnit == "%",
            "퍼센트 항목의 40 → 40 %");
        Check(TextUtil.TryParseStatNumber("증가", false, out _, out _, out _) == false,
            "숫자가 없는 값은 실패해야 합니다.");
    }

    private static void TestParser(string rosterPath)
    {
        var roster = new RosterService();
        roster.Load(rosterPath);
        Check(roster.IsLoaded && roster.Entries.Count >= 50, $"도감 로드 ({roster.Entries.Count}명)");
        var entry = roster.Entries[0];

        var page = new OcrPage
        {
            Text = string.Join('\n', entry.Name, "Lv. 90", "공격력 1,048", "생명력 14,300",
                "방어력 620", "치명타 확률 40.5%", "치명타 피해 80.0%", "에너지 회복 효율 120.0%"),
            Confidence = 0.9,
            ImageWidth = 1600,
            ImageHeight = 900,
            Lines = new List<OcrLine>
            {
                Line(entry.Name, 120, 0.95),
                Line("Lv. 90", 176, 0.93),
                Line("공격력 1,048", 260, 0.92),
                Line("생명력 14,300", 306, 0.92),
                Line("방어력 620", 352, 0.92),
                Line("치명타 확률 40.5%", 398, 0.9),
                Line("치명타 피해 80.0%", 444, 0.9),
                Line("에너지 회복 효율 120.0%", 490, 0.9)
            }
        };

        var parser = new ResonatorParser(roster);
        var analysis = parser.Parse(page, rosterAssist: true);

        Check(analysis.IsResonatorScreen, "공명자 화면으로 판정해야 합니다.");
        Check(analysis.MatchedRoster, "도감 이름과 일치해야 합니다.");
        Check(analysis.Name == entry.Name, $"이름 {entry.Name}, 실제 {analysis.Name}");
        Check(analysis.Level == 90, $"레벨 90, 실제 {analysis.Level}");
        Check(analysis.Stats.Count == 6, $"능력치 6개, 실제 {analysis.Stats.Count}");
        Check(StatNumber(analysis, StatCatalog.Atk.Key) == 1048, "공격력 1048");
        Check(StatNumber(analysis, StatCatalog.Hp.Key) == 14300, "생명력 14300");
        Check(Math.Abs((StatNumber(analysis, StatCatalog.CritRate.Key) ?? 0) - 40.5) < 1e-9, "치확 40.5");
        Check(Math.Abs((StatNumber(analysis, StatCatalog.CritDmg.Key) ?? 0) - 80) < 1e-9, "치피 80");
        Check(analysis.Stats[StatCatalog.CritRate.Key].Unit == "%", "치확 단위 %");
        Check(analysis.Confidence > 0.5, $"신뢰도 0.5 이상, 실제 {analysis.Confidence:0.00}");

        // Description rows with more than one number must not become stats.
        var descriptionPage = new OcrPage
        {
            Text = "공격력 100 증가하고 2초 동안 지속됩니다.",
            Confidence = 0.7,
            Lines = new List<OcrLine>
            {
                Line("공격력 100 증가하고 2초 동안 지속됩니다.", 300, 0.7)
            }
        };
        var described = parser.Parse(descriptionPage, rosterAssist: true);
        Check(described.Stats.Count == 0, $"설명문은 능력치가 아닙니다. 실제 {described.Stats.Count}개");
        Check(!described.IsResonatorScreen, "설명문만으로는 공명자 화면이 아닙니다.");

        // Empty page → failure reason, but no invented values.
        var empty = parser.Parse(OcrPage.Empty, rosterAssist: true);
        Check(!empty.IsResonatorScreen && !string.IsNullOrWhiteSpace(empty.FailureReason), "빈 화면 실패 사유");
        Check(empty.Stats.Count == 0, "빈 화면에 능력치 없음");

        // Roster aliases and fuzzy line matching.
        var match = roster.MatchLine("  " + entry.Name + "  ");
        Check(match is not null && match.Entry.Id == entry.Id, "도감 줄 매칭");
    }

    private static void TestRepository()
    {
        var root = NewTempRoot();
        try
        {
            var paths = new AppPaths(root);
            paths.EnsureCreated();
            var database = new Database(paths.DatabasePath);
            database.Initialize();
            var repository = new ResonatorRepository(database, paths);

            Check(database.IntegrityCheck() == "ok", "DB 무결성 검사");

            var first = new ScanAnalysis
            {
                Name = "테스트공명자",
                Element = "응결",
                WeaponType = "직검",
                Level = 90,
                IsResonatorScreen = true,
                Confidence = 0.9
            };
            first.Stats[StatCatalog.Atk.Key] = Stat(StatCatalog.Atk, 1048, "1,048", 0.9);
            first.Stats[StatCatalog.CritRate.Key] = Stat(StatCatalog.CritRate, 40.5, "40.5", 0.9);

            var saved = repository.SaveScan(first, null, null, "manual", "ocr text");
            Check(saved.Created && saved.StatsSaved == 2, "신규 저장");
            var key = TextUtil.NameKey("테스트공명자");
            var loaded = repository.GetByKey(key);
            Check(loaded is not null, "저장된 기록 조회");
            Check(loaded!.Element == "응결" && loaded.Level == 90, "기본 정보 저장");
            Check(loaded.GetStat(StatCatalog.Atk.Key)?.NumericValue == 1048, "공격력 저장");
            Check(loaded.GetStat(StatCatalog.CritRate.Key)?.DisplayValue == "40.5%", "퍼센트 표시");

            // A partial scan must merge, never erase existing stats or nullable metadata.
            var second = new ScanAnalysis
            {
                Name = "테스트공명자",
                Level = 91,
                WeaponType = null,
                Element = null,
                IsResonatorScreen = true,
                Confidence = 0.7
            };
            second.Stats[StatCatalog.CritDmg.Key] = Stat(StatCatalog.CritDmg, 80, "80.0", 0.8);
            repository.SaveScan(second, null, null, "automatic", null);

            var merged = repository.GetByKey(key)!;
            Check(merged.Level == 91, "레벨 갱신");
            Check(merged.Stats.ContainsKey(StatCatalog.Atk.Key), "부분 스캔이 기존 공격력을 지우지 않음");
            Check(merged.Stats.ContainsKey(StatCatalog.CritDmg.Key), "부분 스캔의 새 능력치 추가");
            Check(merged.Element == "응결" && merged.WeaponType == "직검", "부분 스캔이 기존 속성/무기를 지우지 않음");

            repository.RecordFailure("테스트공명자", "automatic", "인식 실패", 1, 0.2, null, "raw", null);
            var afterFailure = repository.GetByKey(key)!;
            Check(afterFailure.GetStat(StatCatalog.Atk.Key)?.NumericValue == 1048, "실패 기록이 기존 데이터를 덮어쓰지 않음");

            var history = repository.GetHistory(20);
            Check(history.Count == 3, $"이력 3건, 실제 {history.Count}");
            Check(history.Count(h => h.IsSuccess) == 2 && history.Count(h => !h.IsSuccess) == 1, "성공/실패 이력");
            Check(history.Any(h => h.Status == "failed" && h.Message == "인식 실패"), "실패 사유 저장");

            var dashboard = repository.GetDashboard();
            Check(dashboard.TotalResonators == 1, "대시보드 공명자 1");
            Check(dashboard.SuccessCount == 2 && dashboard.FailedCount == 1, "대시보드 성공/실패");
            Check(dashboard.LastScanAt is not null && dashboard.LastScanName == "테스트공명자", "마지막 스캔");

            var duplicate = false;
            try
            {
                repository.SaveManual(new ResonatorDraft { Name = "테스트공명자" });
            }
            catch (DuplicateResonatorException)
            {
                duplicate = true;
            }

            Check(duplicate, "중복 수동 등록 거부");

            var manualDraft = new ResonatorDraft
            {
                Name = "수동공명자",
                Element = "용융",
                WeaponType = "대검",
                Level = 80
            };
            manualDraft.Stats[StatCatalog.Atk.Key] = Stat(StatCatalog.Atk, 900, "900", 1.0);
            var manualSaved = repository.SaveManual(manualDraft);
            Check(manualSaved.Created, "수동 신규 저장");
            Check(repository.GetAll().Count == 2, "도감 2명");

            repository.Delete(manualSaved.ResonatorId);
            Check(repository.GetAll().Count == 1, "기록 삭제");

            var backup = Path.Combine(root, "backup.db");
            repository.Backup(backup);
            Check(File.Exists(backup) && new FileInfo(backup).Length > 0, "백업 파일 생성");

            repository.ClearAll();
            Check(repository.GetAll().Count == 0 && repository.GetHistoryCount() == 0, "전체 삭제");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDelete(root);
        }
    }

    private static void TestSettings()
    {
        var root = NewTempRoot();
        try
        {
            var paths = new AppPaths(root);
            paths.EnsureCreated();
            var database = new Database(paths.DatabasePath);
            database.Initialize();

            var settings = new SettingsService(database);
            settings.Load();
            Check(settings.Current.OcrLanguages == "kor+eng", "기본 OCR 언어");
            Check(settings.Current.ProcessNames.Contains("Client-Win64-Shipping"), "기본 프로세스 이름");

            var changed = settings.Current.Clone();
            changed.AutoSaveMinStats = 7;
            changed.PortraitX = 0.11;
            changed.SaveScreenshots = true;
            settings.Save(changed);

            var reloaded = new SettingsService(database);
            reloaded.Load();
            Check(reloaded.Current.AutoSaveMinStats == 7, "설정 최소 능력치 재로드");
            Check(Math.Abs(reloaded.Current.PortraitX - 0.11) < 1e-9, "설정 초상화 X 재로드");
            Check(reloaded.Current.SaveScreenshots, "설정 스크린샷 재로드");
            Check(reloaded.Current.GetProcessNames().Length >= 1, "프로세스 이름 분리");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            TryDelete(root);
        }
    }

    private static void TestImageStorage()
    {
        var root = NewTempRoot();
        try
        {
            var paths = new AppPaths(root);
            paths.EnsureCreated();
            var images = new ImageStorage(paths);

            using var portrait = new Bitmap(64, 64);
            using (var graphics = Graphics.FromImage(portrait)) graphics.Clear(Color.CadetBlue);
            var stored = images.SavePortrait(portrait, "test_key");
            Check(!Path.IsPathRooted(stored), "초상화는 상대 경로로 저장");
            var absolute = paths.ResolveStoredPath(stored);
            Check(absolute is not null && File.Exists(absolute), "초상화 파일 존재");

            var crop = PortraitExtractor.Extract(portrait, 0.1, 0.1, 0.5, 0.5);
            Check(crop is not null && crop.Width == 32 && crop.Height == 32, "초상화 영역 자르기");
            crop!.Dispose();

            images.DeleteStoredFile(stored);
            Check(!File.Exists(absolute), "초상화 삭제");
        }
        finally
        {
            TryDelete(root);
        }
    }

    private static void TestSyntheticOcr(string tessdataPath, string rosterPath)
    {
        var roster = new RosterService();
        roster.Load(rosterPath);
        var entry = roster.Entries[0];

        using var engine = new TesseractOcrEngine(tessdataPath, "kor+eng");
        Check(engine.IsAvailable, "Tesseract 엔진 사용 가능: " + engine.UnavailableReason);

        using var dark = RenderSynthetic(entry.Name, dark: true);
        var syntheticDirectory = Path.Combine(Path.GetTempPath(), "wuwa-selftest-ocr");
        Directory.CreateDirectory(syntheticDirectory);
        dark.Save(Path.Combine(syntheticDirectory, "synthetic-dark.png"), System.Drawing.Imaging.ImageFormat.Png);
        var darkPage = engine.ReadAsync(dark, false, CancellationToken.None).GetAwaiter().GetResult();
        var darkBinarized = engine.ReadAsync(dark, true, CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine($"    어두운 배경 OCR: 신뢰도 {darkPage.Confidence:P0}, 줄 {darkPage.Lines.Count}개");
        Console.WriteLine($"    원문: {darkPage.Text.Replace('\n', '|')}");
        foreach (var line in darkPage.Lines.Take(8)) Console.WriteLine($"      · {line.Text} ({line.Confidence:P0})");
        Console.WriteLine($"    어두운 배경 이진화: 신뢰도 {darkBinarized.Confidence:P0}, 줄 {darkBinarized.Lines.Count}개");
        foreach (var line in darkBinarized.Lines.Take(8)) Console.WriteLine($"      · {line.Text} ({line.Confidence:P0})");
        Check(darkPage.Lines.Count > 0 || darkBinarized.Lines.Count > 0, "어두운 배경에서 텍스트 줄을 찾아야 합니다.");

        using var light = RenderSynthetic(entry.Name, dark: false);
        light.Save(Path.Combine(syntheticDirectory, "synthetic-light.png"), System.Drawing.Imaging.ImageFormat.Png);
        var lightPage = engine.ReadAsync(light, false, CancellationToken.None).GetAwaiter().GetResult();
        var lightBinarized = engine.ReadAsync(light, true, CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine($"    밝은 배경 OCR: 신뢰도 {lightPage.Confidence:P0}, 줄 {lightPage.Lines.Count}개");
        Console.WriteLine($"    원문: {lightPage.Text.Replace('\n', '|')}");
        foreach (var line in lightPage.Lines.Take(8)) Console.WriteLine($"      · {line.Text} ({line.Confidence:P0})");
        Console.WriteLine($"    밝은 배경 이진화: 신뢰도 {lightBinarized.Confidence:P0}, 줄 {lightBinarized.Lines.Count}개");
        foreach (var line in lightBinarized.Lines.Take(8)) Console.WriteLine($"      · {line.Text} ({line.Confidence:P0})");
        Console.WriteLine("    이미지: " + syntheticDirectory);

        var parser = new ResonatorParser(roster);
        var candidates = new[] { darkPage, darkBinarized, lightPage, lightBinarized }
            .Select(page => parser.Parse(page, rosterAssist: true))
            .ToList();
        var best = candidates.OrderByDescending(a => a.Stats.Count).ThenByDescending(a => a.Confidence).First();
        Console.WriteLine($"    파서 결과: {string.Join(", ", candidates.Select(a => a.Stats.Count + "개"))}");
        Check(best.Stats.Count >= 2, $"합성 이미지에서 능력치 2개 이상 인식 (실제 {best.Stats.Count}개)");
        Check(best.Name == entry.Name || best.MatchedRoster,
            $"합성 이미지에서 이름 인식 (실제 {best.Name ?? "없음"})");
    }

    private static void CreateSnapshots(string directory, string rosterPath, string tessdataPath)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Directory.CreateDirectory(directory);

        var root = NewTempRoot();
        try
        {
            var paths = new AppPaths(root);
            paths.EnsureCreated();
            var database = new Database(paths.DatabasePath);
            database.Initialize();
            var settings = new SettingsService(database);
            settings.Load();
            settings.Save(new AppSettings
            {
                SaveScreenshots = false,
                AutoSaveEnabled = true,
                RosterAssist = true,
                UseThresholdPass = true
            });

            var roster = new RosterService();
            roster.Load(rosterPath);
            var repository = new ResonatorRepository(database, paths);
            SeedSnapshots(repository, roster);
            var images = new ImageStorage(paths);
            using var ocr = new TesseractOcrEngine(tessdataPath, "kor+eng");
            using var scanner = new ScannerService(paths, settings, repository, images, roster, ocr);
            using var services = new AppServices(paths, database, settings, roster, repository, images, ocr, scanner);

            using var form = new MainForm(services)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(60, 60),
                Size = new Size(1380, 880)
            };

            form.Show();
            Application.DoEvents();
            Thread.Sleep(150);
            Application.DoEvents();

            var pages = new[] { "dashboard", "collection", "scanner", "calculator", "history", "data", "settings" };
            foreach (var key in pages)
            {
                form.NavigateTo(key);
                Application.DoEvents();
                Thread.Sleep(120);
                Application.DoEvents();

                using var bitmap = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                var fileName = Path.Combine(directory, $"snapshot-{key}.png");
                bitmap.Save(fileName, System.Drawing.Imaging.ImageFormat.Png);
                Console.WriteLine("    저장: " + fileName);
            }

            // The detail form is a separate window; render it too.
            using (var detail = new ResonatorDetailForm(services, repository.GetAll().FirstOrDefault()?.Id))
            {
                detail.Show();
                Application.DoEvents();
                Thread.Sleep(120);
                Application.DoEvents();
                using var bitmap = new Bitmap(detail.Width, detail.Height);
                detail.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                var fileName = Path.Combine(directory, "snapshot-detail.png");
                bitmap.Save(fileName, System.Drawing.Imaging.ImageFormat.Png);
                Console.WriteLine("    저장: " + fileName);
                detail.Close();
            }

            form.Close();
            Application.DoEvents();
        }
        finally
        {
            scannerPoolCleanup();
            TryDelete(root);
        }

        void scannerPoolCleanup() => SqliteConnection.ClearAllPools();
    }

    private static void SeedSnapshots(ResonatorRepository repository, RosterService roster)
    {
        var picks = new[]
        {
            ("카멜리아", "인멸", "직검", 90, "치명타 피해"),
            ("지엔", "기류", "대검", 90, "공격력"),
            ("음림", "전도", "증폭기", 90, "치명타 확률"),
            ("파수인", "회절", "증폭기", 80, "에너지 회복 효율"),
            ("산화", "응결", "직검", 70, "공격력")
        };

        foreach (var (name, element, weapon, level, focus) in picks)
        {
            var analysis = new ScanAnalysis
            {
                Name = name,
                Element = element,
                WeaponType = weapon,
                Level = level,
                IsResonatorScreen = true,
                Confidence = 0.86
            };
            analysis.Stats[StatCatalog.Hp.Key] = Stat(StatCatalog.Hp, 12480, "12,480", 0.9);
            analysis.Stats[StatCatalog.Atk.Key] = Stat(StatCatalog.Atk, 1048, "1,048", 0.9);
            analysis.Stats[StatCatalog.Def.Key] = Stat(StatCatalog.Def, 620, "620", 0.9);
            var critRate = focus == "치명타 확률" ? 62.4 : 41.2;
            var critDmg = focus == "치명타 피해" ? 286.5 : 148.8;
            analysis.Stats[StatCatalog.CritRate.Key] = Stat(StatCatalog.CritRate, critRate, critRate.ToString("0.0", CultureInfo.InvariantCulture), 0.88);
            analysis.Stats[StatCatalog.CritDmg.Key] = Stat(StatCatalog.CritDmg, critDmg, critDmg.ToString("0.0", CultureInfo.InvariantCulture), 0.88);
            analysis.Stats[StatCatalog.EnergyRegen.Key] = Stat(StatCatalog.EnergyRegen, 128.4, "128.4", 0.86);
            repository.SaveScan(analysis, null, null, "automatic", null);
        }

        repository.RecordFailure("알 수 없음", "automatic", "공명자 상세 화면이 아니어서 저장하지 않았습니다.", 0, 0.18,
            null, null, null);
    }

    // ---------------------------------------------------------------- helpers

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[통과] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Failures.Add($"{name}: {ex.Message}");
            Console.WriteLine($"[실패] {name}: {ex.Message}");
            if (ex is not SelfTestException)
            {
                Console.WriteLine(ex.StackTrace);
            }
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new SelfTestException(message);
    }

    private static OcrLine Line(string text, int y, double confidence) => new()
    {
        Text = text,
        Box = new Rectangle(100, y, Math.Max(120, text.Length * 24), 44),
        Confidence = confidence
    };

    private static StatValue Stat(StatDefinition definition, double? value, string raw, double confidence) => new()
    {
        Key = definition.Key,
        Label = definition.Label,
        NumericValue = value,
        RawValue = raw,
        Unit = definition.IsPercent ? "%" : string.Empty,
        Confidence = confidence,
        Source = "ocr"
    };

    private static double? StatNumber(ScanAnalysis analysis, string key) =>
        analysis.Stats.TryGetValue(key, out var stat) ? stat.NumericValue : null;

    private static string NewTempRoot() =>
        Path.Combine(Path.GetTempPath(), "wuwa-selftest-" + Guid.NewGuid().ToString("N")[..10]);

    private static void TryDelete(string root)
    {
        try
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
        catch
        {
            // Leftover temp data is harmless; the test result is what matters.
        }
    }

    private static Bitmap RenderSynthetic(string name, bool dark)
    {
        var bitmap = new Bitmap(1600, 900);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var background = dark ? Color.FromArgb(18, 22, 28) : Color.FromArgb(244, 246, 248);
        var foreground = dark ? Color.FromArgb(245, 248, 252) : Color.FromArgb(22, 26, 32);
        graphics.Clear(background);

        using var titleFont = new Font("Malgun Gothic", 52, FontStyle.Bold, GraphicsUnit.Pixel);
        using var bodyFont = new Font("Malgun Gothic", 46, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(foreground);

        graphics.DrawString(name, titleFont, brush, 120, 100);
        graphics.DrawString("Lv. 90", bodyFont, brush, 120, 180);

        var rows = new[]
        {
            "공격력 1,048",
            "생명력 14,300",
            "방어력 620",
            "치명타 확률 40.5%",
            "치명타 피해 80.0%",
            "에너지 회복 효율 120.0%"
        };

        var y = 280;
        foreach (var row in rows)
        {
            graphics.DrawString(row, bodyFont, brush, 720, y);
            y += 82;
        }

        return bitmap;
    }

    private static string? ArgumentValue(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    return Path.GetFullPath(args[i + 1]);
                }

                return Path.Combine(Environment.CurrentDirectory, "snapshots");
            }
        }

        return null;
    }

    private sealed class SelfTestException : Exception
    {
        public SelfTestException(string message) : base(message)
        {
        }
    }
}
