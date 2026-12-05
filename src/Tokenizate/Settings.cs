using System.Text.Json;

namespace Tokenizate;

/// <summary>Preferencias en %APPDATA%\Tokenizate\settings.json (posición y visibilidad del widget).</summary>
public sealed class Settings
{
    public bool WidgetVisible { get; set; } = true;
    public int? WidgetX { get; set; }
    public int? WidgetY { get; set; }

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tokenizate", "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch (Exception) { /* archivo dañado: se usan valores por defecto */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { /* no es crítico */ }
    }
}
