using System.Security;
using Microsoft.Win32;

namespace Tokenizate.Ui;

/// <summary>
/// Iniciar con el sistema, solo para el usuario actual y apagado por defecto. Windows: HKCU\...\Run (con nombre propio:
/// no toca el de la 1.x); macOS: LaunchAgent; Linux: ~/.config/autostart.
/// </summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Tokenizate-meter-2";
    private const string MacLabel = "com.tecnologiasinformaticas.tokenizate-meter";

    // En un AppImage la ruta real es la del archivo, no la del montaje temporal.
    private static string? Exe => Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } image && OperatingSystem.IsLinux()
        ? image : Environment.ProcessPath;

    private static string FilePath => OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", MacLabel + ".plist")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "autostart", "tokenizate-meter.desktop");

    public static bool IsEnabled()
    {
        try
        {
            if (!OperatingSystem.IsWindows()) return File.Exists(FilePath);
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
        catch (Exception) { return false; }
    }

    /// <returns>false si el sistema no lo permitió.</returns>
    public static bool Set(bool enabled)
    {
        try
        {
            if (Exe is not { } exe) return false;
            if (OperatingSystem.IsWindows())
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (enabled) key.SetValue(ValueName, $"\"{exe}\"");
                else key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            else if (!enabled) File.Delete(FilePath);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, OperatingSystem.IsMacOS() ? Plist(exe) : Desktop(exe));
            }
            return IsEnabled() == enabled;
        }
        catch (Exception) { return false; }
    }

    /// <summary>Si está activado, que apunte a este ejecutable (por si se movió de carpeta).</summary>
    public static void RefreshPath()
    {
        if (IsEnabled()) Set(true);
    }

    internal static string Desktop(string exe)
    {
        // Reglas de Exec: entre comillas se escapan \ " ` $, el valor vuelve a escapar \ y % se duplica.
        var quoted = exe.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$");
        return $"[Desktop Entry]\nType=Application\nName=Tokenízate-meter\nExec=\"{quoted.Replace("\\", "\\\\").Replace("%", "%%")}\"\nTerminal=false\n";
    }

    internal static string Plist(string exe) =>
        $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>Label</key><string>{MacLabel}</string>
          <key>ProgramArguments</key><array><string>{SecurityElement.Escape(exe)}</string></array>
          <key>RunAtLoad</key><true/>
        </dict>
        </plist>

        """;
}
