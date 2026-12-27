using System.Runtime.InteropServices;

namespace Dofleche;

public static class DarkTitleBar
{
    /// <summary>Barre de titre sombre ; sans effet sur les versions de Windows qui ne la gèrent pas.</summary>
    public static void Apply(IntPtr hwnd)
    {
        const int useImmersiveDarkMode = 20;
        var enabled = 1;
        _ = DwmSetWindowAttribute(hwnd, useImmersiveDarkMode, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
