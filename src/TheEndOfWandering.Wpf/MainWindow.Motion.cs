using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TheEndOfWandering.Wpf.Controls;

namespace TheEndOfWandering.Wpf;

/// <summary>Navigation, page hand-offs and the opening sequence.</summary>
public partial class MainWindow
{
    private readonly FrameworkElement[] _pages;
    private readonly RadioButton[] _navItems;
    private int _currentPage;

    // ------------------------------------------------------------ opening shot

    private void PlayOpening()
    {
        // 1. night: the veil lifts and the sun climbs to the horizon
        IntroVeil.BeginAnimation(OpacityProperty,
            Motion.Animate(0, TimeSpan.FromMilliseconds(1600), TimeSpan.FromMilliseconds(100), Motion.Sway, from: 1));
        IntroVeil.IsHitTestVisible = false;
        Sky.BeginAnimation(SkyBackdrop.DawnProperty,
            Motion.Animate(1, TimeSpan.FromMilliseconds(3200), TimeSpan.FromMilliseconds(200), Motion.Glide, from: 0));
        Sky.BeginAnimation(SkyBackdrop.SurgeProperty, SurgePulse(TimeSpan.FromMilliseconds(600)));

        // 2. the rail slides in from the dark edge
        if (Sidebar.RenderTransform is TranslateTransform railShift)
        {
            railShift.BeginAnimation(TranslateTransform.XProperty,
                Motion.Animate(0, TimeSpan.FromMilliseconds(1100), TimeSpan.FromMilliseconds(450), Motion.Glide, from: -60));
        }
        Sidebar.BeginAnimation(OpacityProperty,
            Motion.Animate(1, TimeSpan.FromMilliseconds(900), TimeSpan.FromMilliseconds(450), Motion.Glide, from: 0));
        TopBar.BeginAnimation(OpacityProperty,
            Motion.Animate(1, TimeSpan.FromMilliseconds(900), TimeSpan.FromMilliseconds(900), Motion.Glide, from: 0));

        // 3. the first page rises out of the horizon, card by card
        PlaceNavIndicator(0, animate: false);
        NavIndicator.BeginAnimation(OpacityProperty,
            Motion.Animate(1, TimeSpan.FromMilliseconds(700), TimeSpan.FromMilliseconds(1100), Motion.Glide, from: 0));
        Motion.PlayReveal(DashboardPage, TimeSpan.FromMilliseconds(750));
        ReplayCounters(TimeSpan.FromMilliseconds(900));
        RunSweep(TimeSpan.FromMilliseconds(1200));
    }

    // ------------------------------------------------------------ navigation

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (_pages is null || sender is not RadioButton nav) return;
        var target = Array.IndexOf(_navItems, nav);
        if (target >= 0) NavigateTo(target);
    }

    private void GoResonators_Click(object sender, RoutedEventArgs e) => NavResonator.IsChecked = true;
    private void GoBuilds_Click(object sender, RoutedEventArgs e) => NavBuild.IsChecked = true;
    private void GoEchoes_Click(object sender, RoutedEventArgs e) => NavEcho.IsChecked = true;
    private void GoScan_Click(object sender, RoutedEventArgs e) => NavScan.IsChecked = true;
    private void GoSettings_Click(object sender, RoutedEventArgs e) => NavSettings.IsChecked = true;

    private void NavigateTo(int target)
    {
        if (target == _currentPage) return;

        var direction = target > _currentPage ? 1 : -1;
        var outgoing = _pages[_currentPage];
        var incoming = _pages[target];
        _currentPage = target;

        Motion.HandOff(outgoing, incoming, direction);
        PlaceNavIndicator(target, animate: true);
        RunSweep(TimeSpan.FromMilliseconds(60));

        // the world pans with the interface: the camera drifts along the shore and the sun flares
        Sky.BeginAnimation(SkyBackdrop.ParallaxProperty,
            Motion.Animate(target, TimeSpan.FromMilliseconds(1500), TimeSpan.Zero, Motion.Sway));
        Sky.BeginAnimation(SkyBackdrop.SurgeProperty, SurgePulse(TimeSpan.Zero));

        if (target == 0) ReplayCounters(TimeSpan.FromMilliseconds(200));
    }

    private void PlaceNavIndicator(int index, bool animate)
    {
        if (_navItems is null || index < 0 || index >= _navItems.Length) return;
        var item = _navItems[index];
        if (!item.IsLoaded && animate) return;

        var y = item.TranslatePoint(new Point(0, 0), NavRail).Y;
        if (!animate)
        {
            NavIndicatorShift.BeginAnimation(TranslateTransform.YProperty, null);
            NavIndicatorShift.Y = y;
            return;
        }

        var distance = Math.Abs(NavIndicatorShift.Y - y);
        var duration = TimeSpan.FromMilliseconds(Math.Clamp(420 + distance * 1.4, 480, 820));
        NavIndicatorShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation { To = y, Duration = duration, EasingFunction = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut } });

        // a stretch mid-flight, like a streak of light, then settles
        NavIndicatorScale.CenterY = 22;
        var stretch = new DoubleAnimationUsingKeyFrames { Duration = duration };
        stretch.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0)));
        stretch.KeyFrames.Add(new EasingDoubleKeyFrame(1 + Math.Min(distance / 140, 0.9), KeyTime.FromPercent(0.35), Motion.Settle));
        stretch.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1), Motion.Glide));
        NavIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, stretch);

        var squeeze = new DoubleAnimationUsingKeyFrames { Duration = duration };
        squeeze.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0)));
        squeeze.KeyFrames.Add(new EasingDoubleKeyFrame(0.94, KeyTime.FromPercent(0.35), Motion.Settle));
        squeeze.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1), Motion.Glide));
        NavIndicatorScale.BeginAnimation(ScaleTransform.ScaleXProperty, squeeze);
    }

    private void RunSweep(TimeSpan delay)
    {
        var travel = Math.Max(PageHost.ActualWidth, 800);
        var duration = TimeSpan.FromMilliseconds(1100);
        SweepShift.BeginAnimation(TranslateTransform.XProperty,
            Motion.Animate(travel, duration, delay, Motion.Sway, from: -Sweep.Width));

        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = delay, Duration = duration };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0.25), Motion.Settle));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), Motion.Sway));
        Sweep.BeginAnimation(OpacityProperty, fade);
    }

    private static DoubleAnimationUsingKeyFrames SurgePulse(TimeSpan delay)
    {
        var pulse = new DoubleAnimationUsingKeyFrames { BeginTime = delay, Duration = TimeSpan.FromMilliseconds(1800) };
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0.22), new CubicEase { EasingMode = EasingMode.EaseOut }));
        pulse.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), new SineEase { EasingMode = EasingMode.EaseInOut }));
        return pulse;
    }

    private void ReplayCounters(TimeSpan delay)
    {
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = delay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            StatResonators.Replay();
            StatBuilds.Replay();
            StatScans.Replay();
        };
        timer.Start();
    }

    // ------------------------------------------------------------ status line

    private void StatusText_TargetUpdated(object? sender, DataTransferEventArgs e)
    {
        // new status: the text surfaces from below and the pill glints once
        var shift = StatusText.RenderTransform as TranslateTransform;
        if (shift is null || shift.IsFrozen)
        {
            shift = new TranslateTransform();
            StatusText.RenderTransform = shift;
        }
        shift.BeginAnimation(TranslateTransform.YProperty,
            Motion.Animate(0, TimeSpan.FromMilliseconds(520), TimeSpan.Zero, Motion.Glide, from: 8));
        StatusText.BeginAnimation(OpacityProperty,
            Motion.Animate(1, TimeSpan.FromMilliseconds(520), TimeSpan.Zero, Motion.Glide, from: 0));
    }

    // ------------------------------------------------------------ window chrome

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void UpdateMaximizeState()
    {
        // a chromeless maximised window overhangs the screen by the resize border; pull content back in
        Sky.Paused = WindowState == WindowState.Minimized;
        Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        MaximizeButton.Content = WindowState == WindowState.Maximized ? "" : "";
    }
}
