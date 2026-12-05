using System.Text.Json;

namespace Tokenizate;

/// <summary>Preferencias en %APPDATA%\Tokenizate\settings.json.</summary>
public sealed class Settings
{
    public bool WidgetVisible { get; set; } = true;
    public int? WidgetX { get; set; }
    public int? WidgetY { get; set; }

    /// <summary>Qué límite se mide en el ícono, el widget y el popup: "session" o "weekly".</summary>
    public string Metric { get; set; } = Metrics.Session;

    /// <summary>Widget con todo el texto, íconos y barras en blanco.</summary>
    public bool WidgetWhite { get; set; }

    /// <summary>Transparencia del fondo del widget, 0–90 %.</summary>
    public int WidgetTransparency { get; set; } = 15;

    /// <summary>Equipo remoto para el uso por proyecto (p. ej. usuario@100.x.y.z por Tailscale). Vacío = desactivado.</summary>
    public string? RemoteHost { get; set; }

    /// <summary>Cómo se llama el equipo remoto en la lista.</summary>
    public string RemoteName { get; set; } = "Ubuntu";

    /// <summary>Ya se hizo la configuración de la primera ejecución (inicio con Windows y menú Inicio).</summary>
    public bool FirstRunDone { get; set; }

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tokenizate", "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
                if (s.Metric is not (Metrics.Session or Metrics.Weekly)) s.Metric = Metrics.Session;
                s.WidgetTransparency = Math.Clamp(s.WidgetTransparency, 0, 90);
                return s;
            }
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

/// <summary>Cuál de los dos límites se está midiendo y cómo se rotula.</summary>
public static class Metrics
{
    public const string Session = "session";
    public const string Weekly = "weekly";

    public static UsageLimit? Selected(UsageSnapshot s, string metric) =>
        metric == Weekly ? s.SevenDay ?? s.FiveHour : s.FiveHour ?? s.SevenDay;

    public static UsageLimit? Other(UsageSnapshot s, string metric) =>
        metric == Weekly ? s.FiveHour : s.SevenDay;

    /// <summary>Rótulo corto junto a los dígitos.</summary>
    public static string Tag(string metric) => metric == Weekly ? "SEMANA" : "5 H";

    public static string Label(string metric) => metric == Weekly ? "Semanal" : "Sesión 5 h";

    public static string OfWhat(string metric) => metric == Weekly ? "de la semana" : "de la sesión actual";
}
