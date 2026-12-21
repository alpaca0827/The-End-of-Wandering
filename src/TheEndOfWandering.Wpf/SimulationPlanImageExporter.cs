using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Wpf;

internal static class SimulationPlanImageExporter
{
    private const double BaseWidth = 1600;
    private const double BaseHeight = 900;

    public static void Save(SimulationPlanRecord plan, IReadOnlyDictionary<long, ResonatorItem> resonators,
        string path, int pixelWidth = 1600, int pixelHeight = 900)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0 || pixelWidth > 7680 || pixelHeight > 4320)
            throw new ArgumentOutOfRangeException(nameof(pixelWidth), "이미지 해상도가 올바르지 않습니다.");
        if (pixelWidth * (long)BaseHeight != pixelHeight * (long)BaseWidth)
            throw new ArgumentException("이미지 해상도는 16:9 비율이어야 합니다.", nameof(pixelHeight));

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(pixelWidth / BaseWidth, pixelHeight / BaseHeight));
            DrawPlan(dc, plan, resonators);
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void DrawPlan(DrawingContext dc, SimulationPlanRecord plan,
        IReadOnlyDictionary<long, ResonatorItem> resonators)
    {
        var background = new LinearGradientBrush(
            Color.FromRgb(12, 17, 38), Color.FromRgb(31, 43, 77), 35);
        dc.DrawRectangle(background, null, new Rect(0, 0, BaseWidth, BaseHeight));

        var glow = new RadialGradientBrush(Color.FromArgb(55, 91, 137, 220), Colors.Transparent);
        dc.DrawEllipse(glow, null, new Point(1390, 90), 380, 300);

        DrawText(dc, "THE END OF WANDERING", 42, 42, 20,
            new SolidColorBrush(Color.FromRgb(144, 184, 255)), true);
        DrawText(dc, "SIMULATION PLAN", 42, 76, 16,
            new SolidColorBrush(Color.FromRgb(164, 177, 207)), true);
        DrawText(dc, plan.Name, 42, 110, 42, Brushes.White, true, 1500);

        var presetLabel = string.IsNullOrWhiteSpace(plan.PartyPresetName)
            ? "파티 프리셋 연결 안 함"
            : $"파티 프리셋: {plan.PartyPresetName}";
        DrawText(dc, presetLabel, 44, 170, 18,
            new SolidColorBrush(Color.FromRgb(190, 201, 225)), maxWidth: 1500);
        if (!string.IsNullOrWhiteSpace(plan.UserNote))
        {
            DrawText(dc, plan.UserNote.Trim(), 44, 198, 15,
                new SolidColorBrush(Color.FromRgb(154, 168, 198)), maxWidth: 1500);
        }

        var enteredScores = plan.Steps.Where(step => step.UserEnteredScore.HasValue)
            .Select(step => step.UserEnteredScore!.Value).ToArray();
        var summary = enteredScores.Length == 0
            ? "사용자 입력 점수 없음"
            : $"입력된 점수 {enteredScores.Length}개 · 사용자 입력 합계 {FormatScore(enteredScores.Sum())}";
        DrawText(dc, summary, 44, 230, 17,
            new SolidColorBrush(Color.FromRgb(143, 181, 255)), true, 1500);

        var steps = plan.Steps.OrderBy(step => step.StepOrder).ToArray();
        if (steps.Length > 0)
        {
            var columns = steps.Length switch
            {
                <= 3 => steps.Length,
                <= 4 => 2,
                <= 9 => 3,
                <= 12 => 4,
                _ => 5
            };
            var rows = (int)Math.Ceiling(steps.Length / (double)columns);
            const double startX = 42;
            const double areaWidth = 1516;
            const double top = 286;
            const double areaHeight = 506;
            const double gap = 14;
            var cardWidth = (areaWidth - gap * (columns - 1)) / columns;
            var cardHeight = Math.Min(240, (areaHeight - gap * (rows - 1)) / rows);

            for (var index = 0; index < steps.Length; index++)
            {
                var step = steps[index];
                var column = index % columns;
                var row = index / columns;
                var x = startX + column * (cardWidth + gap);
                var y = top + row * (cardHeight + gap);
                var rect = new Rect(x, y, cardWidth, cardHeight);
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(Color.FromArgb(225, 20, 29, 57)),
                    new Pen(new SolidColorBrush(Color.FromRgb(66, 82, 125)), 2),
                    rect, 16, 16);

                var padding = cardWidth >= 360 ? 20 : 14;
                var compact = cardHeight < 150;
                DrawText(dc, $"STEP {step.StepOrder:00}", x + padding, y + (compact ? 10 : 14), 14,
                    new SolidColorBrush(Color.FromRgb(143, 181, 255)), true, cardWidth - padding * 2);

                var resonatorName = ResolveResonatorName(step, resonators);
                var nameSize = !compact && cardWidth >= 360 ? 26 : (cardHeight >= 110 ? 20 : 17);
                DrawText(dc, resonatorName, x + padding, y + (compact ? 32 : 42), nameSize,
                    Brushes.White, true, cardWidth - padding * 2);

                var scoreLabel = step.UserEnteredScore is double score
                    ? $"점수: {FormatScore(score)}"
                    : "점수 미입력";
                var scoreY = compact ? y + cardHeight - 30 : y + 86;
                DrawText(dc, scoreLabel, x + padding, scoreY, compact ? 14 : 17,
                    new SolidColorBrush(Color.FromRgb(255, 211, 125)), true, cardWidth - padding * 2);

                if (!string.IsNullOrWhiteSpace(step.UserNote) && !compact)
                {
                    var note = step.UserNote.Trim();
                    if (note.Length > 90)
                        note = note[..90] + "…";
                    DrawText(dc, note, x + padding, y + 116, 14,
                        new SolidColorBrush(Color.FromRgb(174, 187, 214)),
                        maxWidth: cardWidth - padding * 2);
                }
            }
        }

        DrawText(dc, "사용자가 직접 입력한 계획·점수 기록입니다. 실제 전투 결과를 자동 수집하거나 예측하지 않습니다.",
            42, 812, 13, new SolidColorBrush(Color.FromRgb(143, 158, 190)), maxWidth: 1200);
        DrawText(dc, "Generated by The End of Wandering", 42, 842, 13,
            new SolidColorBrush(Color.FromRgb(123, 139, 174)));
        DrawText(dc, plan.UpdatedAt.LocalDateTime.ToString("yyyy.MM.dd HH:mm"),
            1360, 842, 13, new SolidColorBrush(Color.FromRgb(123, 139, 174)), maxWidth: 200);
    }

    private static string ResolveResonatorName(SimulationStep step,
        IReadOnlyDictionary<long, ResonatorItem> resonators)
    {
        if (step.ResonatorId is long resonatorId && resonators.TryGetValue(resonatorId, out var resonator))
            return resonator.Name;
        return string.IsNullOrWhiteSpace(step.ResonatorName) ? "공명자 미지정" : step.ResonatorName;
    }

    private static string FormatScore(double value)
    {
        var culture = CultureInfo.GetCultureInfo("ko-KR");
        return Math.Abs(value - Math.Truncate(value)) < 0.000001
            ? value.ToString("N0", culture)
            : value.ToString("N2", culture);
    }

    private static void DrawText(DrawingContext dc, string value, double x, double y,
        double size, Brush brush, bool bold = false, double maxWidth = 1500)
    {
        var text = new FormattedText(
            value,
            CultureInfo.GetCultureInfo("ko-KR"),
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
            size,
            brush,
            1.0)
        {
            MaxTextWidth = maxWidth,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(text, new Point(x, y));
    }
}
