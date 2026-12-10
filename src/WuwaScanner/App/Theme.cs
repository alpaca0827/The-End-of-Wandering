using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace WuwaScanner.App;

/// <summary>Dark charcoal theme with a cyan accent, matching the requested look.</summary>
public static class Theme
{
    public static readonly Color Background = Color.FromArgb(11, 13, 16);
    public static readonly Color Sidebar = Color.FromArgb(14, 17, 21);
    public static readonly Color Surface = Color.FromArgb(20, 25, 32);
    public static readonly Color Card = Color.FromArgb(25, 31, 40);
    public static readonly Color CardHover = Color.FromArgb(31, 39, 50);
    public static readonly Color Border = Color.FromArgb(40, 51, 64);
    public static readonly Color BorderSoft = Color.FromArgb(31, 40, 51);
    public static readonly Color Accent = Color.FromArgb(84, 219, 255);
    public static readonly Color AccentHover = Color.FromArgb(133, 231, 255);
    public static readonly Color AccentDim = Color.FromArgb(24, 64, 78);
    public static readonly Color Text = Color.FromArgb(240, 245, 250);
    public static readonly Color TextMuted = Color.FromArgb(138, 152, 168);
    public static readonly Color TextFaint = Color.FromArgb(96, 110, 126);
    public static readonly Color Success = Color.FromArgb(94, 214, 162);
    public static readonly Color Warning = Color.FromArgb(240, 190, 96);
    public static readonly Color Danger = Color.FromArgb(240, 112, 118);
    public static readonly Color Input = Color.FromArgb(15, 19, 25);

    public static readonly string FontFamily = ResolveFont();

    private static string ResolveFont()
    {
        foreach (var name in new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI" })
        {
            try
            {
                using var font = new Font(name, 10f);
                if (string.Equals(font.Name, name, StringComparison.OrdinalIgnoreCase)) return name;
            }
            catch
            {
                // Try the next candidate.
            }
        }

        return SystemFonts.MessageBoxFont?.FontFamily.Name ?? "Segoe UI";
    }

    public static Font Font(float size, FontStyle style = FontStyle.Regular) =>
        new(FontFamily, size, style, GraphicsUnit.Point);

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void EnableDoubleBuffering(Control control)
    {
        typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(control, true);
    }

    public static Color WithAlpha(Color color, int alpha) => Color.FromArgb(alpha, color);

    public static void ApplyDarkTitleBar(Form form)
    {
        try
        {
            var enabled = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE on current Windows 10/11.
            if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
            }
        }
        catch
        {
            // Older Windows builds simply keep the default title bar.
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
