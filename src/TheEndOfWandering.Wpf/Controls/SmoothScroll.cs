using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TheEndOfWandering.Wpf.Controls;

/// <summary>
/// Eased wheel scrolling: each wheel notch moves a target, and the view glides toward it like a slow tide.
/// When a scroller is already at its end the wheel is passed on, so nested scrollers keep working.
/// </summary>
public static class SmoothScroll
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(SmoothScroll), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(GlideState), typeof(SmoothScroll));

    private static readonly List<GlideState> Active = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static double _lastTick;
    private static bool _hooked;

    private const double StepPixels = 110;   // per wheel notch
    private const double Response = 13;      // higher = snappier settle

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer) return;
        viewer.PreviewMouseWheel -= OnWheel;
        if ((bool)e.NewValue) viewer.PreviewMouseWheel += OnWheel;
    }

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var viewer = (ScrollViewer)sender;
        if (viewer.ScrollableHeight <= 0 || viewer.CanContentScroll) return;

        var state = (GlideState?)viewer.GetValue(StateProperty);
        if (state is null)
        {
            state = new GlideState(viewer);
            viewer.SetValue(StateProperty, state);
        }
        if (!state.Running) state.Target = viewer.VerticalOffset;

        var target = Math.Clamp(state.Target - e.Delta / 120.0 * StepPixels, 0, viewer.ScrollableHeight);
        // at the edge in the wheel's direction: let a parent scroller take it
        if (Math.Abs(target - state.Target) < 0.5 && Math.Abs(target - viewer.VerticalOffset) < 0.5) return;

        e.Handled = true;
        state.Target = target;
        if (!state.Running)
        {
            state.Running = true;
            Active.Add(state);
            Hook();
        }
    }

    private static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        _lastTick = Clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering += OnFrame;
    }

    private static void OnFrame(object? sender, EventArgs e)
    {
        var now = Clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastTick, 0, 0.05);
        _lastTick = now;
        var k = 1 - Math.Exp(-Response * dt);

        for (var i = Active.Count - 1; i >= 0; i--)
        {
            var s = Active[i];
            var current = s.Viewer.VerticalOffset;
            var next = current + (s.Target - current) * k;
            if (Math.Abs(s.Target - next) < 0.4 || !s.Viewer.IsVisible)
            {
                next = s.Target;
                s.Running = false;
                Active.RemoveAt(i);
            }
            s.Viewer.ScrollToVerticalOffset(next);
        }

        if (Active.Count == 0)
        {
            CompositionTarget.Rendering -= OnFrame;
            _hooked = false;
        }
    }

    private sealed class GlideState(ScrollViewer viewer)
    {
        public ScrollViewer Viewer { get; } = viewer;
        public double Target { get; set; }
        public bool Running { get; set; }
    }
}
