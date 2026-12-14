using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TheEndOfWandering.Wpf;

/// <summary>Asks Windows 11's compositor (DWM) for native rounded window corners.</summary>
public partial class MainWindow
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var preference = DwmwcpRound;
        // Windows 10 and earlier don't know this attribute; the call simply fails and corners stay square.
        _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref preference, sizeof(int));
    }
}
