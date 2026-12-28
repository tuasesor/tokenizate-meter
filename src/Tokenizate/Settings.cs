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

    /// <summary>Widget fijado al frente (encima de las ventanas) en lugar de vivir al fondo.</summary>
    public bool WidgetPinned { get; set; }

    /// <summary>Aviso de Windows (uno por día) si el uso semanal va arriba del ritmo de 100/7 % por día.</summary>
    public bool PaceAlert { get; set; } = true;

    /// <summary>Semana y día del último aviso de ritmo, para no repetirlo al reiniciar la app.</summary>
    public string? LastPaceAlert { get; set; }

    /// <summary>Idioma de la interfaz: "es" o "en". Vacío = el de Windows.</summary>
    public string? Language { get; set; }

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
                L.Lang = L.Normalize(s.Language);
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
    public static string Tag(string metric) => L.T(metric == Weekly ? "tag.weekly" : "tag.session");

    public static string Label(string metric) => L.T(metric == Weekly ? "label.weekly" : "label.session");

    public static string OfWhat(string metric) => L.T(metric == Weekly ? "of.weekly" : "of.session");
}
