using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace Tokenizate.Ui;

/// <summary>
/// Avisos del sistema (Avalonia no los trae). Windows: Shell_NotifyIcon con un ícono temporal;
/// macOS: osascript; Linux: notify-send. Título y texto viajan como argumentos, nunca dentro de un script.
/// </summary>
internal static class Notifier
{
    /// <returns>false si el sistema no aceptó el aviso.</returns>
    public static bool Show(Alert a, IntPtr window)
    {
        try
        {
            if (OperatingSystem.IsWindows()) return Windows(a, window);
            return OperatingSystem.IsMacOS()
                ? Run("/usr/bin/osascript", "-e", "on run argv", "-e", "display notification (item 2 of argv) with title (item 1 of argv)",
                    "-e", "end run", a.Title, a.Body)
                : Run("notify-send", "--app-name=Tokenízate-meter", "--urgency=" + (a.Warning ? "critical" : "normal"), "--", a.Title, a.Body);
        }
        catch (Exception) { return false; } // p. ej. Linux sin notify-send
    }

    private static bool Run(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var x in args) psi.ArgumentList.Add(x);
        using var p = Process.Start(psi);
        return p is not null;
    }

    // ---------- Windows ----------

    private const uint NIM_ADD = 0, NIM_DELETE = 2, NIF_ICON = 2, NIF_TIP = 4, NIF_INFO = 0x10;
    private const uint NIIF_INFO = 1, NIIF_WARNING = 2;
    private static uint _next = 0x7A00;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID, uFlags, uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATA data);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);

    private static bool Windows(Alert a, IntPtr window)
    {
        if (window == IntPtr.Zero) return false;
        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = window,
            uID = _next++,
            uFlags = NIF_ICON | NIF_TIP | NIF_INFO,
            hIcon = LoadIconW(IntPtr.Zero, a.Warning ? 32515 : 32516), // advertencia / información del sistema
            szTip = "Tokenízate-meter",
            szInfoTitle = Cut(a.Title, 63),
            szInfo = Cut(a.Body, 255),
            dwInfoFlags = a.Warning ? NIIF_WARNING : NIIF_INFO,
        };
        if (!Shell_NotifyIconW(NIM_ADD, ref data)) return false;
        DispatcherTimer.RunOnce(() => Shell_NotifyIconW(NIM_DELETE, ref data), TimeSpan.FromSeconds(12));
        return true;
    }

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";
}
