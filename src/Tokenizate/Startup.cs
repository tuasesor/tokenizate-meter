using Microsoft.Win32;

namespace Tokenizate;

/// <summary>"Iniciar con Windows" (HKCU\...\Run) y acceso directo en el menú Inicio.</summary>
public static class Startup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Tokenizate-meter";

    private static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, $"\"{ExePath}\"");
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>Si está activado, que apunte a este .exe (por si se movió de carpeta).</summary>
    public static void RefreshPath()
    {
        if (IsEnabled()) SetEnabled(true);
    }

    /// <summary>Crea o actualiza el acceso directo "Tokenízate-meter" en el menú Inicio del usuario.</summary>
    public static void EnsureStartMenuShortcut(bool onlyIfExists = false)
    {
        try
        {
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            var lnk = Path.Combine(dir, "Tokenízate-meter.lnk");
            if (onlyIfExists && !File.Exists(lnk)) return;
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic sc = shell.CreateShortcut(lnk);
            sc.TargetPath = ExePath;
            sc.WorkingDirectory = Path.GetDirectoryName(ExePath);
            sc.Description = "Medidor de uso de Claude";
            sc.Save();
        }
        catch (Exception) { /* no es crítico */ }
    }
}
