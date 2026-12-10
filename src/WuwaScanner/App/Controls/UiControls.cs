using System.Drawing.Drawing2D;

namespace WuwaScanner.App.Controls;

/// <summary>Rounded card used for every content block.</summary>
public class CardPanel : Panel
{
    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Background;
        Padding = new Padding(18);
    }

    public int Radius { get; set; } = 12;
    public Color FillColor { get; set; } = Theme.Card;
    public Color BorderColor { get; set; } = Theme.BorderSoft;
    public bool ShowBorder { get; set; } = true;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, Radius);
        using var fill = new SolidBrush(FillColor);
        g.FillPath(fill, path);
        if (ShowBorder)
        {
            using var pen = new Pen(BorderColor, 1f);
            g.DrawPath(pen, path);
        }

        base.OnPaint(e);
    }
}

/// <summary>Flat rounded button; primary uses the cyan accent, secondary an outlined surface.</summary>
public class AccentButton : Control
{
    private bool _hover;
    private bool _pressed;

    public AccentButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Height = 38;
        Radius = 8;
    }

    public bool Primary { get; set; }
    public int Radius { get; set; }
    public Color AccentColor { get; set; } = Theme.Accent;

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }

        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, Radius);

        Color fill;
        Color border;
        Color text;
        if (!Enabled)
        {
            fill = Theme.Surface;
            border = Theme.BorderSoft;
            text = Theme.TextFaint;
        }
        else if (Primary)
        {
            fill = _pressed ? Color.FromArgb(63, 190, 224) : _hover ? Theme.AccentHover : AccentColor;
            border = fill;
            text = Color.FromArgb(7, 18, 23);
        }
        else
        {
            fill = _pressed ? Theme.CardHover : _hover ? Theme.Surface : Color.Transparent;
            border = _hover ? Theme.Accent : Theme.Border;
            text = _hover && Enabled ? Theme.Accent : Theme.Text;
        }

        if (fill.A > 0)
        {
            using var fillBrush = new SolidBrush(fill);
            g.FillPath(fillBrush, path);
        }

        using var pen = new Pen(border, 1f);
        g.DrawPath(pen, path);

        TextRenderer.DrawText(g, Text, Font, rect, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Sidebar navigation button with an accent bar for the active page.</summary>
public class NavButton : Control
{
    private bool _hover;

    public NavButton(string title)
    {
        Text = title;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.Font(10f);
        Cursor = Cursors.Hand;
        Height = 44;
        Margin = new Padding(0, 2, 0, 2);
    }

    public bool Active { get; set; }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, 8);

        if (Active)
        {
            using var fill = new SolidBrush(Theme.AccentDim);
            g.FillPath(fill, path);
        }
        else if (_hover)
        {
            using var fill = new SolidBrush(Theme.Card);
            g.FillPath(fill, path);
        }

        if (Active)
        {
            using var bar = new SolidBrush(Theme.Accent);
            g.FillRectangle(bar, 0, 11, 3, Height - 22);
        }

        var color = Active ? Theme.Accent : _hover ? Theme.Text : Theme.TextMuted;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(20, 0, Width - 24, Height), color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Rounded text field with a focus border.</summary>
public class InputBox : Control
{
    private readonly TextBox _box = new();
    private bool _focused;

    public InputBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 38;
        Padding = new Padding(11, 8, 11, 8);

        _box.BorderStyle = BorderStyle.None;
        _box.BackColor = Theme.Input;
        _box.ForeColor = Theme.Text;
        _box.Font = Theme.Font(9.5f);
        _box.GotFocus += (_, _) => { _focused = true; Invalidate(); };
        _box.LostFocus += (_, _) => { _focused = false; Invalidate(); };
        _box.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
        _box.KeyDown += (_, e) => OnKeyDown(e);
        Controls.Add(_box);
    }

    public int Radius { get; set; } = 8;
    public TextBox InnerTextBox => _box;

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _box.Text;
        set => _box.Text = value ?? string.Empty;
    }

    public string PlaceholderText
    {
        get => _box.PlaceholderText;
        set => _box.PlaceholderText = value;
    }

    public bool ReadOnly
    {
        get => _box.ReadOnly;
        set => _box.ReadOnly = value;
    }

    public bool Multiline
    {
        get => _box.Multiline;
        set
        {
            _box.Multiline = value;
            _box.ScrollBars = value ? ScrollBars.Vertical : ScrollBars.None;
        }
    }

    public double? Number
    {
        get => double.TryParse(Text.Trim().Replace(",", ""), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
        set => Text = value is null ? string.Empty : value.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _box.SetBounds(Padding.Left, Padding.Top, Math.Max(10, Width - Padding.Left - Padding.Right),
            Math.Max(16, Height - Padding.Top - Padding.Bottom));
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        _box.Enabled = Enabled;
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, Radius);
        using var fill = new SolidBrush(Enabled ? Theme.Input : Theme.Surface);
        g.FillPath(fill, path);
        using var pen = new Pen(_focused ? Theme.Accent : Theme.Border, 1f);
        g.DrawPath(pen, path);
    }
}

/// <summary>Owner-drawn dark combo box.</summary>
public class DarkComboBox : ComboBox
{
    public DarkComboBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        ItemHeight = 26;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var selected = (e.State & DrawItemState.Selected) != 0;
        using var back = new SolidBrush(selected ? Theme.AccentDim : Theme.Input);
        e.Graphics.FillRectangle(back, e.Bounds);
        var color = selected ? Theme.Accent : Theme.Text;
        var text = Items[e.Index]?.ToString() ?? string.Empty;
        TextRenderer.DrawText(e.Graphics, text, Font,
            new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Small rounded chip, used for elements and statuses.</summary>
public class Pill : Control
{
    public Pill(string text, Color? color = null)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Text = text;
        AccentColor = color ?? Theme.Accent;
        Font = Theme.Font(8.5f, FontStyle.Bold);
        Height = 24;
        Width = TextRenderer.MeasureText(text, Font).Width + 22;
    }

    public Color AccentColor { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, Height / 2);
        using var fill = new SolidBrush(Color.FromArgb(30, AccentColor));
        g.FillPath(fill, path);
        using var pen = new Pen(Color.FromArgb(90, AccentColor), 1f);
        g.DrawPath(pen, path);
        TextRenderer.DrawText(g, Text, Font, rect, AccentColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

/// <summary>A label that never takes focus and keeps the theme colours.</summary>
public class FlatLabel : Label
{
    public FlatLabel(string text, float size = 10f, Color? color = null, FontStyle style = FontStyle.Regular)
    {
        AutoSize = true;
        BackColor = Color.Transparent;
        ForeColor = color ?? Theme.Text;
        Font = Theme.Font(size, style);
        Text = text;
    }
}

/// <summary>Check box that follows the dark theme.</summary>
public class DarkCheck : CheckBox
{
    public DarkCheck(string text)
    {
        Text = text;
        AutoSize = true;
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
        Font = Theme.Font(9f);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = Theme.Border;
        FlatAppearance.CheckedBackColor = Theme.AccentDim;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 4, 0, 4);
    }
}

/// <summary>Rounded portrait with a graceful initial-only fallback.</summary>
public class PortraitView : Control
{
    private Image? _image;
    private string _initial = "?";
    private Color _accent = Theme.Accent;

    public PortraitView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(86, 86);
    }

    public int Radius { get; set; } = 12;
    public bool ShowBorder { get; set; } = true;

    public void SetContent(string? absolutePath, string initial, Color accent)
    {
        _initial = string.IsNullOrWhiteSpace(initial) ? "?" : initial.Trim()[..1];
        _accent = accent;

        Image? loaded = null;
        if (!string.IsNullOrWhiteSpace(absolutePath))
        {
            try
            {
                if (File.Exists(absolutePath))
                {
                    using var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var source = Image.FromStream(stream);
                    loaded = new Bitmap(source);
                }
            }
            catch
            {
                loaded = null;
            }
        }

        _image?.Dispose();
        _image = loaded;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedRect(rect, Radius);

        using (var brush = new LinearGradientBrush(rect,
                   Color.FromArgb(40, _accent), Color.FromArgb(160, Theme.Surface),
                   LinearGradientMode.ForwardDiagonal))
        {
            g.FillPath(brush, path);
        }

        if (_image is not null)
        {
            var state = g.Save();
            g.SetClip(path);
            var scale = Math.Max((float)Width / _image.Width, (float)Height / _image.Height);
            var w = (int)(_image.Width * scale);
            var h = (int)(_image.Height * scale);
            g.DrawImage(_image, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h));
            g.Restore(state);
        }
        else
        {
            using var font = Theme.Font(Math.Max(14, Height * 0.32f), FontStyle.Bold);
            TextRenderer.DrawText(g, _initial, font, rect, Color.FromArgb(220, _accent),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        if (ShowBorder)
        {
            using var pen = new Pen(Color.FromArgb(70, _accent), 1f);
            g.DrawPath(pen, path);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _image?.Dispose();
            _image = null;
        }

        base.Dispose(disposing);
    }
}

/// <summary>Shared dark styling for data grids.</summary>
public static class GridStyle
{
    public static void Apply(DataGridView grid)
    {
        grid.BackgroundColor = Theme.Card;
        grid.BorderStyle = BorderStyle.None;
        grid.GridColor = Theme.BorderSoft;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Surface;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextMuted;
        grid.ColumnHeadersDefaultCellStyle.Font = Theme.Font(8.8f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Surface;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        grid.ColumnHeadersHeight = 36;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowHeadersVisible = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.RowTemplate.Height = 34;
        grid.DefaultCellStyle.BackColor = Theme.Card;
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.SelectionBackColor = Theme.AccentDim;
        grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.DefaultCellStyle.Font = Theme.Font(9f);
        grid.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(23, 29, 37);
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Theme.AccentDim;
        grid.ScrollBars = ScrollBars.Vertical;
        Theme.EnableDoubleBuffering(grid);
    }
}

/// <summary>Small filled status dot.</summary>
public class StatusDot : Control
{
    private Color _dotColor = Theme.TextFaint;

    public StatusDot()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(10, 10);
    }

    public Color DotColor
    {
        get => _dotColor;
        set { _dotColor = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(_dotColor);
        e.Graphics.FillEllipse(brush, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>Top-down stack that keeps child cards at the full content width.</summary>
public class VerticalStack : FlowLayoutPanel
{
    public VerticalStack()
    {
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Dock = DockStyle.Top;
        BackColor = Color.Transparent;
        Margin = Padding.Empty;
        Padding = new Padding(0, 0, 0, 4);
    }

    public int BottomGap { get; set; } = 14;

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var width = ClientSize.Width - Padding.Horizontal;
        foreach (Control child in Controls)
        {
            if (child is CardPanel or Panel && child.Dock == DockStyle.None)
            {
                child.Width = Math.Max(120, width - child.Margin.Horizontal);
            }
        }
    }
}

/// <summary>Dashboard KPI card.</summary>
public class StatTile : CardPanel
{
    private readonly Label _value;
    private readonly Label _caption;
    private readonly Label _hint;

    public StatTile(string caption, string value, string hint = "")
    {
        Height = 104;
        Margin = new Padding(0, 0, 12, 0);
        _caption = new Label
        {
            Text = caption,
            AutoSize = true,
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Font = Theme.Font(9f),
            Location = new Point(18, 14)
        };
        _value = new Label
        {
            Text = value,
            AutoSize = true,
            ForeColor = Theme.Text,
            BackColor = Color.Transparent,
            Font = Theme.Font(22f, FontStyle.Bold),
            Location = new Point(16, 38)
        };
        _hint = new Label
        {
            Text = hint,
            AutoSize = true,
            ForeColor = Theme.TextFaint,
            BackColor = Color.Transparent,
            Font = Theme.Font(8.5f),
            Location = new Point(18, 78)
        };
        Controls.Add(_caption);
        Controls.Add(_value);
        Controls.Add(_hint);
    }

    public Color ValueColor
    {
        get => _value.ForeColor;
        set => _value.ForeColor = value;
    }

    public void SetValue(string value, string? hint = null)
    {
        _value.Text = value;
        if (hint is not null) _hint.Text = hint;
    }
}

