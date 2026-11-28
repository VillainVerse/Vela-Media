using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace VelaMedia.App.Interop;

internal static class TitleBarTheme
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    public static void Apply(Window window, bool dark)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        var enabled = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
