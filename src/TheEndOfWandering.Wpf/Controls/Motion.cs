using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace TheEndOfWandering.Wpf.Controls;

/// <summary>
/// Motion-graphics helpers: page hand-offs and staggered "rise from the horizon" reveals.
/// Every element marked <c>Motion.Reveal="True"</c> floats up out of a soft blur in document order.
/// </summary>
public static class Motion
{
    public static readonly DependencyProperty RevealProperty = DependencyProperty.RegisterAttached(
        "Reveal", typeof(bool), typeof(Motion), new PropertyMetadata(false));

    public static bool GetReveal(DependencyObject element) => (bool)element.GetValue(RevealProperty);
    public static void SetReveal(DependencyObject element, bool value) => element.SetValue(RevealProperty, value);

    public static readonly IEasingFunction Glide = new QuinticEase { EasingMode = EasingMode.EaseOut };
    public static readonly IEasingFunction Settle = new CubicEase { EasingMode = EasingMode.EaseOut };
    public static readonly IEasingFunction Sway = new SineEase { EasingMode = EasingMode.EaseInOut };
    public static readonly IEasingFunction Leave = new CubicEase { EasingMode = EasingMode.EaseIn };

    private static readonly TimeSpan StaggerStep = TimeSpan.FromMilliseconds(55);
    private static readonly TimeSpan MaxStagger = TimeSpan.FromMilliseconds(520);

    /// <summary>Cross-dissolves two pages: the old one drifts away into haze, the new one glides in from the opposite side.</summary>
    public static void HandOff(FrameworkElement? outgoing, FrameworkElement incoming, int direction)
    {
        direction = direction == 0 ? 1 : Math.Sign(direction);

        if (outgoing is not null && !ReferenceEquals(outgoing, incoming))
        {
            var outShift = EnsureTranslate(outgoing);
            var outBlur = new BlurEffect { Radius = 0, KernelType = KernelType.Gaussian };
            outgoing.Effect = outBlur;
            outgoing.IsHitTestVisible = false;

            var duration = TimeSpan.FromMilliseconds(380);
            var fade = Animate(0, duration, TimeSpan.Zero, Leave);
            fade.Completed += (_, _) =>
            {
                // only collapse if nobody brought this page back mid-flight
                if (outgoing.Tag as string != "active")
                {
                    outgoing.Visibility = Visibility.Collapsed;
                }
                outgoing.Effect = null;
                outgoing.IsHitTestVisible = true;
            };
            outgoing.BeginAnimation(UIElement.OpacityProperty, fade);
            outShift.BeginAnimation(TranslateTransform.XProperty, Animate(-70 * direction, duration, TimeSpan.Zero, Leave));
            outShift.BeginAnimation(TranslateTransform.YProperty, Animate(-8, duration, TimeSpan.Zero, Leave));
            outBlur.BeginAnimation(BlurEffect.RadiusProperty, Animate(14, duration, TimeSpan.Zero, Leave));
            outgoing.Tag = "leaving";
        }

        incoming.Tag = "active";
        incoming.Visibility = Visibility.Visible;
        Panel.SetZIndex(incoming, 2);
        if (outgoing is not null) Panel.SetZIndex(outgoing, 1);

        var inShift = EnsureTranslate(incoming);
        var inBlur = new BlurEffect { Radius = 12, KernelType = KernelType.Gaussian };
        incoming.Effect = inBlur;

        var delay = TimeSpan.FromMilliseconds(140);
        var inDuration = TimeSpan.FromMilliseconds(820);
        var appear = Animate(1, inDuration, delay, Glide, from: 0);
        appear.Completed += (_, _) => { if (incoming.Tag as string == "active") incoming.Effect = null; };
        incoming.BeginAnimation(UIElement.OpacityProperty, appear);
        inShift.BeginAnimation(TranslateTransform.XProperty, Animate(0, inDuration, delay, Glide, from: 90 * direction));
        inShift.BeginAnimation(TranslateTransform.YProperty, Animate(0, inDuration, delay, Glide, from: 0));
        inBlur.BeginAnimation(BlurEffect.RadiusProperty, Animate(0, TimeSpan.FromMilliseconds(560), delay, Settle, from: 12));

        PlayReveal(incoming, delay + TimeSpan.FromMilliseconds(80));
    }

    /// <summary>Raises each <c>Reveal</c> element in turn: opacity, a short upward drift and a settling scale.</summary>
    public static void PlayReveal(DependencyObject root, TimeSpan startDelay)
    {
        var index = 0;
        foreach (var element in FindRevealTargets(root))
        {
            var stagger = TimeSpan.FromTicks(Math.Min(StaggerStep.Ticks * index, MaxStagger.Ticks));
            var delay = startDelay + stagger;
            index++;

            var (shift, scale) = EnsureRevealTransforms(element);
            var duration = TimeSpan.FromMilliseconds(900);
            element.BeginAnimation(UIElement.OpacityProperty, Animate(1, duration, delay, Glide, from: 0));
            shift.BeginAnimation(TranslateTransform.YProperty, Animate(0, duration, delay, Glide, from: 28));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Animate(1, duration, delay, Glide, from: 0.975));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Animate(1, duration, delay, Glide, from: 0.975));
        }
    }

    public static DoubleAnimation Animate(double to, TimeSpan duration, TimeSpan delay, IEasingFunction ease, double? from = null)
    {
        var animation = new DoubleAnimation
        {
            To = to,
            Duration = duration,
            BeginTime = delay,
            EasingFunction = ease,
            FillBehavior = FillBehavior.HoldEnd,
        };
        if (from.HasValue) animation.From = from.Value;
        return animation;
    }

    private static IEnumerable<FrameworkElement> FindRevealTargets(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is FrameworkElement fe && GetReveal(fe))
            {
                yield return fe;
                // a revealed element carries its own children with it
                continue;
            }
            foreach (var nested in FindRevealTargets(child))
                yield return nested;
        }
    }

    private static TranslateTransform EnsureTranslate(FrameworkElement element)
    {
        if (element.RenderTransform is TranslateTransform existing && !existing.IsFrozen)
            return existing;
        var translate = new TranslateTransform();
        element.RenderTransform = translate;
        return translate;
    }

    private static (TranslateTransform Shift, ScaleTransform Scale) EnsureRevealTransforms(FrameworkElement element)
    {
        if (element.RenderTransform is TransformGroup { Children.Count: 2 } group &&
            group.Children[0] is ScaleTransform s && group.Children[1] is TranslateTransform t && !group.IsFrozen)
            return (t, s);

        var scale = new ScaleTransform(1, 1);
        var shift = new TranslateTransform();
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = new TransformGroup { Children = { scale, shift } };
        return (shift, scale);
    }
}
