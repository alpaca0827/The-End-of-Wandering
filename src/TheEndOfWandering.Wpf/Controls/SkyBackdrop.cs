using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TheEndOfWandering.Wpf.Controls;

/// <summary>
/// Procedurally painted, living backdrop: a night sky that melts into a dawn seam on the horizon,
/// drowned monoliths standing in still water, a frost-lilac flower field and dark petals drifting on the wind.
/// Nothing here is a bitmap: every layer is generated so it scales to any window and never reuses source art.
/// </summary>
public sealed class SkyBackdrop : FrameworkElement
{
    public static readonly DependencyProperty ParallaxProperty = DependencyProperty.Register(
        nameof(Parallax), typeof(double), typeof(SkyBackdrop), new FrameworkPropertyMetadata(0d));

    public static readonly DependencyProperty SurgeProperty = DependencyProperty.Register(
        nameof(Surge), typeof(double), typeof(SkyBackdrop), new FrameworkPropertyMetadata(0d));

    public static readonly DependencyProperty DawnProperty = DependencyProperty.Register(
        nameof(Dawn), typeof(double), typeof(SkyBackdrop), new FrameworkPropertyMetadata(1d));

    /// <summary>Camera pan, in "pages". Animated during navigation so the world glides with the UI.</summary>
    public double Parallax { get => (double)GetValue(ParallaxProperty); set => SetValue(ParallaxProperty, value); }

    /// <summary>0..1 transient energy: brightens the sun and gusts the petals during a transition.</summary>
    public double Surge { get => (double)GetValue(SurgeProperty); set => SetValue(SurgeProperty, value); }

    /// <summary>0..1 sunrise strength. Animated from 0 at start-up for the opening shot.</summary>
    public double Dawn { get => (double)GetValue(DawnProperty); set => SetValue(DawnProperty, value); }

    private const double HorizonRatio = 0.60;
    private const int AlphaLevels = 24;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Random _random = new(1729);
    private readonly List<Star> _stars = new();
    private readonly List<Petal> _petals = new();
    private readonly List<Glint> _glints = new();
    private readonly List<Monolith> _monoliths = new();
    private readonly SolidColorBrush[] _starBrushes;
    private readonly SolidColorBrush[] _frostBrushes;
    private readonly SolidColorBrush[] _glintBrushes;
    private readonly SolidColorBrush[] _petalBrushes;
    private ImageBrush[]? _sunBrushes;
    private readonly Brush _skyBrush;
    private readonly Brush _waterBrush;
    private readonly Brush _fieldBrush;
    private readonly Brush _vignetteBrush;
    private readonly Brush _sunBrush;
    private readonly Brush _sunCoreBrush;
    private readonly Brush _rayBrush;
    private readonly Brush _nebulaA;
    private readonly Brush _nebulaB;
    private readonly Brush _monolithBrush;
    private readonly Brush _reflectionBrush;
    private readonly Brush _petalBrush;
    private readonly Brush _petalRimBrush;
    private readonly Pen _petalPen;
    private readonly Pen _shootingPen;
    private readonly Geometry _petalGeometry;
    private readonly Geometry _rayGeometry;
    private double _lastSeconds;
    private bool _rendering;
    private ShootingStar? _shootingStar;
    private double _nextShootingStar = 6;

    public SkyBackdrop()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);

        _starBrushes = BuildAlphaRamp(Color.FromRgb(0xDC, 0xF0, 0xFF));
        _frostBrushes = BuildAlphaRamp(Color.FromRgb(0xF4, 0xF0, 0xFF));
        _glintBrushes = BuildAlphaRamp(Color.FromRgb(0xFF, 0xE6, 0xC4));
        _petalBrushes = BuildAlphaRamp(Color.FromRgb(0x1A, 0x16, 0x34));

        _skyBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromRgb(0x04, 0x06, 0x16), 0.00),
            new(Color.FromRgb(0x0B, 0x10, 0x34), 0.36),
            new(Color.FromRgb(0x1C, 0x22, 0x5E), 0.66),
            new(Color.FromRgb(0x3E, 0x33, 0x7C), 0.83),
            new(Color.FromRgb(0x8A, 0x67, 0xA8), 0.93),
            new(Color.FromRgb(0xE2, 0xA9, 0xAE), 1.00),
        }, new Point(0, 0), new Point(0, 1)));

        _waterBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromRgb(0x9C, 0x86, 0xC4), 0.0),
            new(Color.FromRgb(0x44, 0x3E, 0x8C), 0.30),
            new(Color.FromRgb(0x22, 0x26, 0x66), 1.0),
        }, 90));

        _fieldBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x00, 0xC8, 0xC0, 0xF4), 0.0),
            new(Color.FromArgb(0xB0, 0x9A, 0x92, 0xD8), 0.18),
            new(Color.FromArgb(0xE0, 0x5C, 0x5A, 0xA8), 0.6),
            new(Color.FromArgb(0xFF, 0x26, 0x28, 0x62), 1.0),
        }, 90));

        _vignetteBrush = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x00, 0, 0, 0), 0.55),
            new(Color.FromArgb(0x90, 0x02, 0x03, 0x10), 1.0),
        }) { RadiusX = 0.75, RadiusY = 0.85 });

        _sunBrush = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0xFF, 0xFF, 0xF1, 0xD6), 0.0),
            new(Color.FromArgb(0xA0, 0xFF, 0xC8, 0x9C), 0.18),
            new(Color.FromArgb(0x40, 0xE6, 0x9A, 0xC0), 0.48),
            new(Color.FromArgb(0x00, 0x9A, 0x74, 0xB8), 1.0),
        }));

        _sunCoreBrush = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xF6), 0.0),
            new(Color.FromArgb(0x90, 0xFF, 0xE8, 0xC8), 0.35),
            new(Color.FromArgb(0x00, 0xFF, 0xD9, 0xA6), 1.0),
        }));

        _rayBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x38, 0xFF, 0xE9, 0xC8), 0.0),
            new(Color.FromArgb(0x00, 0xFF, 0xE9, 0xC8), 1.0),
        }, new Point(0, 0.5), new Point(1, 0.5)));

        _nebulaA = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x4A, 0x6C, 0xB8, 0xFF), 0.0),
            new(Color.FromArgb(0x18, 0x5A, 0x6C, 0xE0), 0.5),
            new(Color.FromArgb(0x00, 0x3A, 0x40, 0xA0), 1.0),
        }));
        _nebulaB = Freeze(new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x40, 0xB4, 0x86, 0xFF), 0.0),
            new(Color.FromArgb(0x10, 0x8A, 0x5C, 0xD8), 0.55),
            new(Color.FromArgb(0x00, 0x40, 0x30, 0x90), 1.0),
        }));

        _monolithBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromRgb(0x2A, 0x24, 0x52), 0.0),
            new(Color.FromRgb(0x3C, 0x2E, 0x5E), 0.75),
            new(Color.FromRgb(0x6A, 0x4C, 0x78), 1.0),
        }, 90));
        _reflectionBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x70, 0x30, 0x28, 0x60), 0.0),
            new(Color.FromArgb(0x00, 0x30, 0x28, 0x60), 1.0),
        }, 90));

        _petalBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x1A, 0x16, 0x34)));
        _petalRimBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x70, 0xB8, 0xA9, 0xFF)));
        _petalPen = Freeze(new Pen(_petalRimBrush, 0.6));
        _shootingPen = Freeze(new Pen(Freeze(new LinearGradientBrush(
            Color.FromArgb(0x00, 0xDC, 0xF0, 0xFF), Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF), 0)), 1.4)
        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

        // An irregular four-point shard: reads as a scorched petal / torn leaf at small sizes.
        _petalGeometry = Freeze(Geometry.Parse("M0,-1 C0.55,-0.7 0.9,-0.15 0.55,0.35 L0,1 C-0.35,0.55 -0.8,0.2 -0.6,-0.25 Z"));
        _rayGeometry = Freeze(Geometry.Parse("M0,0 L1,-0.018 L1,0.018 Z"));

        Seed();

        IsVisibleChanged += (_, _) => UpdateRendering();
        Loaded += (_, _) => UpdateRendering();
        Unloaded += (_, _) => StopRendering();
    }

    private void Seed()
    {
        for (var i = 0; i < 190; i++)
        {
            // denser towards the zenith, thinning near the glowing horizon
            var y = Math.Pow(_random.NextDouble(), 1.6) * (HorizonRatio - 0.06);
            _stars.Add(new Star(
                X: _random.NextDouble() * 1.3 - 0.15,
                Y: y,
                Radius: 0.4 + Math.Pow(_random.NextDouble(), 3) * 1.5,
                Brightness: 0.25 + _random.NextDouble() * 0.75,
                Speed: 0.4 + _random.NextDouble() * 2.2,
                Phase: _random.NextDouble() * Math.Tau,
                Depth: 0.15 + _random.NextDouble() * 0.35));
        }

        for (var i = 0; i < 70; i++)
        {
            _glints.Add(new Glint(
                X: _random.NextDouble() * 1.2 - 0.1,
                Y: HorizonRatio + 0.12 + Math.Pow(_random.NextDouble(), 0.7) * (1 - HorizonRatio - 0.12),
                Size: 0.6 + _random.NextDouble() * 1.6,
                Speed: 0.6 + _random.NextDouble() * 2.5,
                Phase: _random.NextDouble() * Math.Tau));
        }

        // Ruined towers standing in the shallows, kept away from the sun's centre so the light reads.
        double[] anchors = { -0.06, 0.07, 0.16, 0.27, 0.66, 0.75, 0.86, 1.02 };
        foreach (var anchor in anchors)
        {
            var width = 0.028 + _random.NextDouble() * 0.04;
            var height = 0.06 + _random.NextDouble() * 0.11;
            var depth = 0.35 + _random.NextDouble() * 0.5;
            // broken roofline: each of the tower's columns is shaved down by a random amount
            var notches = new double[6];
            for (var n = 0; n < notches.Length; n++)
                notches[n] = _random.NextDouble() < 0.45 ? 0.03 + _random.NextDouble() * 0.2 : 0;
            var windows = new List<(double X, double Y)>();
            var windowCount = _random.Next(1, 4);
            for (var w = 0; w < windowCount; w++)
                windows.Add((0.15 + _random.NextDouble() * 0.6, 0.25 + _random.NextDouble() * 0.6));
            _monoliths.Add(new Monolith(anchor, width, height, depth, notches, windows));
        }

        for (var i = 0; i < 46; i++)
            _petals.Add(SpawnPetal(scatter: true));
    }

    private Petal SpawnPetal(bool scatter)
    {
        var depth = 0.3 + _random.NextDouble() * 0.9;
        return new Petal
        {
            X = scatter ? _random.NextDouble() : -0.05 - _random.NextDouble() * 0.2,
            Y = scatter ? _random.NextDouble() * 0.95 : 0.35 + _random.NextDouble() * 0.65,
            VelocityX = 0.012 + _random.NextDouble() * 0.03,
            VelocityY = -0.006 - _random.NextDouble() * 0.016,
            Rotation = _random.NextDouble() * 360,
            Spin = -90 + _random.NextDouble() * 180,
            Size = (2.2 + _random.NextDouble() * 5.2) * depth,
            Depth = depth,
            Sway = _random.NextDouble() * Math.Tau,
            Flip = _random.NextDouble() * Math.Tau,
        };
    }

    private void UpdateRendering()
    {
        if (IsVisible && IsLoaded && !_paused) StartRendering();
        else StopRendering();
    }

    private void StartRendering()
    {
        if (_rendering) return;
        _rendering = true;
        _lastSeconds = _clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering += OnFrame;
    }

    private void StopRendering()
    {
        if (!_rendering) return;
        _rendering = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    /// <summary>Target frames per second for the ambient animation. Lowered while the window is in the background.</summary>
    public double FrameRate { get; set; } = 30;

    /// <summary>Stops all drawing (e.g. while the window is minimised).</summary>
    public bool Paused
    {
        get => _paused;
        set { _paused = value; UpdateRendering(); }
    }

    private bool _paused;

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed.TotalSeconds;
        if (now - _lastSeconds < 1.0 / Math.Max(1, FrameRate) - 0.002) return;
        var dt = Math.Clamp(now - _lastSeconds, 0, 0.1);
        _lastSeconds = now;
        Step(now, dt);
        InvalidateVisual();
    }

    private void Step(double t, double dt)
    {
        var gust = 1 + Surge * 3.2;
        foreach (var p in _petals)
        {
            p.X += (p.VelocityX * gust + Math.Sin(t * 0.7 + p.Sway) * 0.004) * dt * (0.6 + p.Depth);
            p.Y += (p.VelocityY * gust + Math.Cos(t * 0.9 + p.Sway) * 0.003) * dt * (0.6 + p.Depth);
            p.Rotation += p.Spin * dt * (1 + Surge);
            p.Flip += dt * (1.2 + p.Depth);
            if (p.X > 1.12 || p.Y < -0.08)
            {
                var fresh = SpawnPetal(scatter: false);
                p.CopyFrom(fresh);
            }
        }

        if (_shootingStar is null && t > _nextShootingStar)
        {
            _shootingStar = new ShootingStar(
                StartX: 0.25 + _random.NextDouble() * 0.6,
                StartY: 0.03 + _random.NextDouble() * 0.22,
                Born: t,
                Angle: (155 + _random.NextDouble() * 20) * Math.PI / 180);
            _nextShootingStar = t + 9 + _random.NextDouble() * 14;
        }
        else if (_shootingStar is not null && t - _shootingStar.Born > 1.1)
        {
            _shootingStar = null;
        }
    }

    // ------------------------------------------------------------------ cached layers
    // Large, slow-changing layers are baked into bitmaps and only re-baked when the size, the camera
    // pan or the dawn level actually moves them. Per frame we only blit those textures and draw the
    // small moving pieces (stars, petals, glints), which keeps GPU fill-rate low.

    private RenderTargetBitmap? _skyLayer;     // sky gradient + nebula veils
    private RenderTargetBitmap? _sunLayer;     // bloom + rays + core (opacity pulses per frame)
    private RenderTargetBitmap? _worldLayer;   // water, monoliths, reflections, horizon seam, field
    private RenderTargetBitmap? _vignetteLayer;
    private Size _bakedSize;
    private double _bakedPan = double.NaN;

    private double _previousPan = double.NaN;

    // Layers that move with the camera are baked wider than the window. While the camera pans they are only
    // slid on the GPU; they are re-baked once the pan comes to rest, never mid-animation (that caused lag).
    private const double BleedRatio = 0.12;

    private void EnsureLayers(double w, double h, double pan)
    {
        var size = new Size(w, h);
        var dpi = VisualTreeHelper.GetDpi(this);
        var resized = size != _bakedSize;
        var bleed = w * BleedRatio;
        if (resized)
        {
            _bakedSize = size;
            _skyLayer = Bake(w, h, dpi, dc => DrawSky(dc, w, h));
            _vignetteLayer = Bake(w, h, dpi, dc => dc.DrawRectangle(_vignetteBrush, null, new Rect(0, 0, w, h)));
        }

        var settled = !double.IsNaN(_previousPan) && Math.Abs(pan - _previousPan) < 1e-4;
        _previousPan = pan;

        if (resized || double.IsNaN(_bakedPan) || (settled && Math.Abs(pan - _bakedPan) * w * 0.03 > 0.5))
        {
            _bakedPan = pan;
            _worldLayer = Bake(w + bleed * 2, h, dpi, dc =>
            {
                dc.PushTransform(new TranslateTransform(bleed, 0));
                DrawWorld(dc, w, h, pan, bleed);
                dc.Pop();
            });
            _sunLayer = Bake(w + bleed * 2, h, dpi, dc =>
            {
                dc.PushTransform(new TranslateTransform(bleed, 0));
                DrawSun(dc, w, h, pan);
                dc.Pop();
            });
            _sunBrushes = new ImageBrush[AlphaLevels];
            for (var i = 0; i < AlphaLevels; i++)
            {
                var brush = new ImageBrush(_sunLayer) { Opacity = (double)i / (AlphaLevels - 1), Stretch = Stretch.Fill };
                brush.Freeze();
                _sunBrushes[i] = brush;
            }
        }
    }

    private static RenderTargetBitmap Bake(double w, double h, DpiScale dpi, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var px = (int)Math.Max(1, Math.Ceiling(w * dpi.DpiScaleX));
        var py = (int)Math.Max(1, Math.Ceiling(h * dpi.DpiScaleY));
        var bitmap = new RenderTargetBitmap(px, py, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private void DrawSky(DrawingContext dc, double w, double h)
    {
        var horizon = h * HorizonRatio;
        dc.DrawRectangle(_skyBrush, null, new Rect(0, 0, w, horizon + 1));
        dc.PushOpacity(0.85);
        dc.DrawEllipse(_nebulaA, null, new Point(w * 0.22, h * 0.12), w * 0.42, h * 0.18);
        dc.DrawEllipse(_nebulaB, null, new Point(w * 0.78, h * 0.2), w * 0.36, h * 0.16);
        dc.DrawEllipse(_nebulaA, null, new Point(w * 0.58, h * 0.05), w * 0.3, h * 0.1);
        dc.Pop();
    }

    private void DrawSun(DrawingContext dc, double w, double h, double pan)
    {
        var horizon = h * HorizonRatio;
        var sunX = w * (0.5 - pan * 0.03);
        dc.DrawEllipse(_sunBrush, null, new Point(sunX, horizon), w * 0.46, h * 0.34);
        dc.PushOpacity(0.6);
        for (var i = 0; i < 14; i++)
        {
            var angle = -180 + (i + 0.5) * (180.0 / 14) + Math.Sin(i * 1.7) * 3.5;
            var reach = h * (0.32 + 0.14 * Math.Sin(i * 2.3));
            dc.PushTransform(new TranslateTransform(sunX, horizon));
            dc.PushTransform(new RotateTransform(angle));
            dc.PushTransform(new ScaleTransform(reach, reach * (0.6 + (i % 3) * 0.35)));
            dc.DrawGeometry(_rayBrush, null, _rayGeometry);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
        dc.Pop();
        dc.DrawEllipse(_sunCoreBrush, null, new Point(sunX, horizon), w * 0.05, h * 0.045);
    }

    private void DrawWorld(DrawingContext dc, double w, double h, double pan, double bleed)
    {
        var horizon = h * HorizonRatio;
        var sunX = w * (0.5 - pan * 0.03);
        var waterBottom = h * 0.78;
        dc.DrawRectangle(_waterBrush, null, new Rect(-bleed, horizon, w + bleed * 2, waterBottom - horizon + 1));

        foreach (var m in _monoliths)
        {
            var cx = Wrap((m.X - pan * 0.045 * m.Depth) * w, -w * 0.2, w * 1.2);
            var mw = m.Width * w;
            var mh = m.Height * h;
            var left = cx - mw / 2;
            var top = horizon - mh;
            var shade = 0.55 + 0.45 * m.Depth;
            dc.PushOpacity(shade);
            var columnWidth = mw / m.Notches.Length;
            for (var c = 0; c < m.Notches.Length; c++)
            {
                var cut = m.Notches[c] * mh;
                dc.DrawRectangle(_monolithBrush, null, new Rect(left + c * columnWidth, top + cut, columnWidth + 0.6, mh - cut + 1));
            }
            foreach (var (wx, wy) in m.Windows)
                dc.DrawRectangle(Ramp(_glintBrushes, 0.3), null, new Rect(left + wx * mw, top + wy * mh, mw * 0.16, mh * 0.08));
            var rimLeft = cx < sunX;
            dc.DrawRectangle(Ramp(_glintBrushes, 0.35), null,
                new Rect(rimLeft ? left + mw - 1.2 : left, top + mh * 0.1, 1.2, mh * 0.9));
            dc.Pop();

            dc.PushOpacity(shade * 0.8);
            dc.DrawRectangle(_reflectionBrush, null, new Rect(left, horizon, mw, mh * 0.85));
            dc.Pop();
        }

        var fieldTop = h * 0.70;
        dc.DrawRectangle(_fieldBrush, null, new Rect(-bleed, fieldTop, w + bleed * 2, h - fieldTop));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        var t = _clock.Elapsed.TotalSeconds;
        var horizon = h * HorizonRatio;
        var pan = Parallax;
        var dawn = Math.Clamp(Dawn, 0, 1);
        var surge = Math.Clamp(Surge, 0, 1);
        var full = new Rect(0, 0, w, h);

        EnsureLayers(w, h, pan);
        var bleed = w * BleedRatio;
        var worldRect = new Rect(-bleed - (pan - _bakedPan) * w * 0.03, 0, w + bleed * 2, h);

        dc.DrawImage(_skyLayer, full);

        // ---- stars (small, cheap)
        var starFade = 1 - dawn * 0.35;
        foreach (var s in _stars)
        {
            var x = Wrap((s.X - pan * 0.02 * s.Depth) * w, -20, w + 20);
            var y = s.Y * h;
            var horizonFade = Math.Clamp((horizon - y) / (h * 0.18), 0, 1);
            var a = s.Brightness * (0.55 + 0.45 * Math.Sin(t * s.Speed + s.Phase)) * horizonFade * starFade;
            if (a < 0.03) continue;
            dc.DrawEllipse(Ramp(_starBrushes, a), null, new Point(x, y), s.Radius, s.Radius);
            if (s.Radius > 1.4 && a > 0.6)
            {
                var flare = Ramp(_starBrushes, a * 0.4);
                dc.DrawRectangle(flare, null, new Rect(x - s.Radius * 4, y - 0.4, s.Radius * 8, 0.8));
                dc.DrawRectangle(flare, null, new Rect(x - 0.4, y - s.Radius * 4, 0.8, s.Radius * 8));
            }
        }

        if (_shootingStar is { } shoot)
        {
            var life = (t - shoot.Born) / 1.1;
            var len = w * 0.16;
            var head = new Point(
                shoot.StartX * w + Math.Cos(shoot.Angle) * len * 2 * life,
                shoot.StartY * h + Math.Sin(shoot.Angle) * -len * 0.9 * life + len * 0.5 * life);
            var tail = new Point(head.X - Math.Cos(shoot.Angle) * len * 0.5, head.Y - len * 0.22);
            dc.PushOpacity(Math.Sin(life * Math.PI));
            dc.DrawLine(_shootingPen, tail, head);
            dc.Pop();
        }

        // ---- sun: one textured blit whose opacity breathes
        var pulse = 0.88 + 0.12 * Math.Sin(t * 0.55);
        var sunAlpha = Math.Clamp((0.25 + 0.75 * dawn) * pulse + surge * 0.35, 0, 1);
        dc.DrawRectangle(_sunBrushes![(int)Math.Round(sunAlpha * (AlphaLevels - 1))], null, worldRect);

        dc.DrawImage(_worldLayer, worldRect);
        dc.DrawRectangle(Ramp(_glintBrushes, 0.25 + 0.5 * dawn), null, new Rect(0, horizon - 0.5, w, 1));

        // ---- sun's path on the water
        var sunX = w * (0.5 - pan * 0.03);
        var waterBottom = h * 0.78;
        for (var i = 0; i < 26; i++)
        {
            var row = i / 26.0;
            var y = horizon + 3 + row * (waterBottom - horizon) * 0.95;
            var spread = 8 + row * w * 0.09;
            var jitter = Math.Sin(t * (1.3 + i * 0.17) + i * 1.9);
            var len = spread * (0.5 + 0.5 * Math.Abs(jitter));
            var a = (0.65 - row * 0.5) * (0.6 + 0.4 * jitter) * (0.3 + 0.7 * dawn);
            if (a <= 0.02) continue;
            dc.DrawRectangle(Ramp(_glintBrushes, a), null,
                new Rect(sunX - len / 2 + jitter * spread * 0.3, y, len, 1 + row * 1.5));
        }

        foreach (var g in _glints)
        {
            var x = Wrap((g.X - pan * 0.08) * w, -10, w + 10);
            var a = Math.Pow(Math.Max(0, Math.Sin(t * g.Speed + g.Phase)), 3) * 0.9;
            if (a < 0.04) continue;
            dc.DrawEllipse(Ramp(_frostBrushes, a), null, new Point(x, g.Y * h), g.Size, g.Size);
        }

        foreach (var p in _petals)
        {
            var x = Wrap((p.X - pan * 0.06 * p.Depth) * w, -20, w + 20);
            dc.PushTransform(new MatrixTransform(PetalMatrix(x, p.Y * h, p)));
            dc.DrawGeometry(Ramp(_petalBrushes, 0.55 + 0.45 * Math.Min(1, p.Depth)), p.Depth > 0.8 ? _petalPen : null, _petalGeometry);
            dc.Pop();
        }

        dc.DrawImage(_vignetteLayer, full);
    }

    private static Matrix PetalMatrix(double x, double y, Petal p)
    {
        var m = Matrix.Identity;
        m.Scale(p.Size, p.Size * (0.35 + 0.65 * Math.Abs(Math.Cos(p.Flip))));
        m.Rotate(p.Rotation);
        m.Translate(x, y);
        return m;
    }

    private static double Wrap(double value, double min, double max)
    {
        var range = max - min;
        if (range <= 0) return value;
        value = (value - min) % range;
        if (value < 0) value += range;
        return value + min;
    }

    private static SolidColorBrush Ramp(SolidColorBrush[] ramp, double alpha)
    {
        var index = (int)Math.Round(Math.Clamp(alpha, 0, 1) * (AlphaLevels - 1));
        return ramp[index];
    }

    private static SolidColorBrush[] BuildAlphaRamp(Color color)
    {
        var ramp = new SolidColorBrush[AlphaLevels];
        for (var i = 0; i < AlphaLevels; i++)
        {
            var alpha = (byte)Math.Round(255.0 * i / (AlphaLevels - 1));
            ramp[i] = Freeze(new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)));
        }
        return ramp;
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private sealed record Star(double X, double Y, double Radius, double Brightness, double Speed, double Phase, double Depth);
    private sealed record Glint(double X, double Y, double Size, double Speed, double Phase);
    private sealed record ShootingStar(double StartX, double StartY, double Born, double Angle);
    private sealed record Monolith(double X, double Width, double Height, double Depth,
        double[] Notches, List<(double X, double Y)> Windows);

    private sealed class Petal
    {
        public double X, Y, VelocityX, VelocityY, Rotation, Spin, Size, Depth, Sway, Flip;

        public void CopyFrom(Petal other)
        {
            X = other.X; Y = other.Y; VelocityX = other.VelocityX; VelocityY = other.VelocityY;
            Rotation = other.Rotation; Spin = other.Spin; Size = other.Size; Depth = other.Depth;
            Sway = other.Sway; Flip = other.Flip;
        }
    }
}
