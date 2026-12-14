using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace TheEndOfWandering.Wpf.Controls;

/// <summary>A number that rolls up to its value instead of snapping, like a counter in a title sequence.</summary>
public sealed class CountUpText : TextBlock
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(CountUpText),
        new PropertyMetadata(0d, (d, _) => ((CountUpText)d).Roll()));

    private static readonly DependencyProperty DisplayProperty = DependencyProperty.Register(
        "Display", typeof(double), typeof(CountUpText),
        new PropertyMetadata(0d, (d, e) => ((CountUpText)d).Text = Math.Round((double)e.NewValue).ToString("N0")));

    public CountUpText()
    {
        Text = "0";
    }

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    /// <summary>Replays the roll from zero (used when its page is revealed).</summary>
    public void Replay()
    {
        BeginAnimation(DisplayProperty, null);
        SetValue(DisplayProperty, 0d);
        Roll(TimeSpan.FromMilliseconds(260));
    }

    private void Roll() => Roll(TimeSpan.Zero);

    private void Roll(TimeSpan delay)
    {
        BeginAnimation(DisplayProperty, new DoubleAnimation
        {
            To = Value,
            Duration = TimeSpan.FromMilliseconds(1300),
            BeginTime = delay,
            EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut },
        });
    }
}
